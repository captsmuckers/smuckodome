using System;
using System.Collections.Generic;
using System.IO;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart.Items;
using SmuckoDome.Net;
using UnityEngine;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>Lilith says line Line of a group to Pid, or fires at them (Core KartLilith.cs decides).</summary>
    public sealed class KartLilithMsg : INetMessage
    {
        /// <summary>0 = fires; 1.. = says (1 answer, 2 hit, 3 first).</summary>
        public int What;
        public int Line, Pid;
        public bool Hit;
        public void Write(NetWriter w) { w.Byte((byte)What); w.Byte((byte)Line); w.VarInt(Pid); w.Bool(Hit); }
        public void Read(NetReader r) { What = r.Byte(); Line = r.Byte(); Pid = (int)r.VarInt(); Hit = r.Bool(); }
    }

    /// <summary>THE BAT PHONE on every screen: her shots and her voice. No text: a machine without her recordings only hears the gun.</summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>(tests) the last thing she said here: its file's name and to whom.</summary>
        public (string Line, int Pid) LilithSaid;
        AudioSource? _herVoice;
        float _herFor;

        void LilithSetup(KartRace r)
        {
            r.LilithSays = (group, line, to) => SendAll(new KartLilithMsg { What = Array.IndexOf(KartLilithVoice.Groups, group) + 1, Line = line, Pid = to.Pid }, Delivery.Reliable, OnLilith);
            r.LilithFires = (at, hit) => SendAll(new KartLilithMsg { Pid = at.Pid, Hit = hit }, Delivery.Unreliable, OnLilith);
        }

        KartThing? HerCar()
        {
            foreach (var t in SeenThings.Values)
                if (t.Kind == "lilith")
                    return t;
            return null;
        }

        void OnLilith(KartLilithMsg m)
        {
            Bump("lilith");
            if (m.What == 0)
            {
                var car = HerCar();
                if (car != null && KartOf(m.Pid) is { } at)
                {
                    KartMix.At("dl_magnum", car.Pos, 1.4, 0.82);
                    ItemsView?.Things.LilithFires(at.transform, m.Hit);
                }
                return;
            }
            if (m.What > KartLilithVoice.Groups.Length)
                return;
            string name = KartLilithVoice.Name(m.What - 1, m.Line);
            LilithSaid = (name, m.Pid);
            Say(name, m.What == 1, MyKart() is { } mine && KartOf(m.Pid) == mine);
        }

        /// <summary>To me: right here, over everything. To someone else: from her kart, unless she's still talking to me. The answer to a call is
        /// for the caller alone, down the phone.</summary>
        void Say(string name, bool phone, bool me)
        {
            if (AudioSystem.I == null || AudioSystem.Silent || (phone && !me))
                return;
            bool busy = _herVoice != null && _herVoice.isPlaying;
            if (busy && !me)
                return;
            var her = ItemsView?.Things.LilithAt;
            var clip = KartLilithVoice.Clip(name);
            if (clip == null || (!me && her == null))
                return;
            if (_herVoice != null)
                Destroy(_herVoice.gameObject);
            var g = new GameObject("lilith's voice");
            g.transform.SetParent(me ? transform : her, false);
            _herVoice = g.AddComponent<AudioSource>();
            _herVoice.clip = clip;
            _herVoice.dopplerLevel = 0f;
            _herVoice.spatialBlend = me ? 0f : 1f;
            _herVoice.rolloffMode = AudioRolloffMode.Linear;
            _herVoice.minDistance = 6f;
            _herVoice.maxDistance = 45f;
            _herVoice.volume = (float)Math.Min(1.0, 1.15 * Volumes.Gain("SFX"));
            if (phone)
            {
                g.AddComponent<AudioHighPassFilter>().cutoffFrequency = 420f;
                g.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3300f;
            }
            _herVoice.Play();
            _herFor = clip.length;
            Destroy(g, clip.length + 0.2f);
            if (me)
                AudioSystem.DuckFor(0.45f, clip.length + 0.15f);
            ItemsView?.Things.LilithTalks(clip);
        }
    }

    /// <summary>Her recorded kart lines: StreamingAssets/lilith_kart/&lt;group&gt;_&lt;nn&gt;.wav (24 kHz mono, 16 bit), made by
    /// tools/bartender/kart_lines.py; not in git, so they may not be there: then she says nothing.</summary>
    public static class KartLilithVoice
    {
        public static readonly string[] Groups = { "answer", "hit", "first" };
        static readonly Dictionary<string, AudioClip?> _clips = new Dictionary<string, AudioClip?>();
        public static string Dir => Path.Combine(Application.streamingAssetsPath, "lilith_kart");

        /// <summary>The file of line n (from 0) of a group.</summary>
        public static string Name(int group, int n) => Groups[group] + "_" + (n + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);

        public static AudioClip? Clip(string name)
        {
            if (_clips.TryGetValue(name, out var c))
                return c;
            try
            {
                string p = Path.Combine(Dir, name + ".wav");
                if (File.Exists(p))
                {
                    var (pcm, rate, ch) = SmuckoDome.Core.Bartender.Wav.Read(File.ReadAllBytes(p));
                    var x = new float[pcm.Length / 2];
                    for (int i = 0; i < x.Length; i++)
                        x[i] = (short)(pcm[2 * i] | pcm[2 * i + 1] << 8) / 32768f;
                    c = AudioClip.Create(name, x.Length / ch, ch, rate, false);
                    c.SetData(x, 0);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("lilith_kart/" + name + ": " + e.Message);
            }
            return _clips[name] = c;
        }
    }
}
