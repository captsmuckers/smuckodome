using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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
        /// <summary>A shot: it got them. A line: for everyone to hear (else for Pid alone: she's saying something else to the others).</summary>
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
            r.LilithSays = (group, line, to, open) => SendAll(new KartLilithMsg { What = Array.IndexOf(KartLilithVoice.Groups, group) + 1, Line = line, Pid = to.Pid, Hit = open }, Delivery.Reliable, OnLilith);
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
            bool me = MyKart() is { } mine && KartOf(m.Pid) == mine;
            if (!m.Hit && !me)
                return;   // (in someone else's ear)
            LilithSaid = (name, m.Pid);
            Say(name, m.What == 1, me);
        }

        /// <summary>
        /// How loud she is, and who hears what (the owner, 2026-12-22: "her volume is way too low... everyone should hear the bat phone call and
        /// her response... louder when she's talking to people, but proximity based"):
        /// the ring and her answer: every player, wherever they are, in their own ear; a line on the track: from her kart, by a gentle curve of our own
        /// (<see cref="KartVoiceLevels.Curve"/>: full to 14 m, clear at 30, gone at 70); whoever she says it to: right here, wherever she is by now.
        /// She's a voice, not an effect: on Master alone, never dropped for other sounds, and everything else this player hears (engines, tyres,
        /// weapons, music, crowd: the listener's own volume, which her source ignores) goes down while she talks, by how near she is.
        /// </summary>
        void Say(string name, bool call, bool me)
        {
            if (AudioSystem.I == null || AudioSystem.Silent)
                return;
            var clip = KartLilithVoice.Clip(name);
            if (clip == null)
                return;
            if (!me && !call && _herVoice != null && _herFor > 0.12f)
            {
                // one line at a time. (The server never starts one for all over another, but its word may come early or late: the end of the one before is still
                // let out. A line to me goes on whatever she says to the others.)
                if (!_toMe && _herFor < 1.5f)
                    _next = (clip, call, me);
                return;
            }
            Line(clip, call, me);
        }

        (AudioClip Clip, bool Call, bool Me)? _next;
        bool _toMe;

        void Line(AudioClip clip, bool call, bool me)
        {
            _next = null;
            Speak(clip, !call && !me, 1f);
            _toMe = me;
            if (!call)
                ItemsView?.Things.LilithTalks(clip);
        }

        /// <summary>The phone, in everyone's ear.</summary>
        void Ring()
        {
            if (AudioSystem.I == null || AudioSystem.Silent)
                return;
            var c = AudioSystem.Clips("bat_phone");
            if (c.Length > 0 && c[0] != null)
            {
                Speak(c[0]!, false, 0.8f);
                _toMe = false;
            }
        }

        /// <summary>Her voice is her own, not her kart's: it goes where she goes, and when she's gone it ends where she was.</summary>
        void Speak(AudioClip clip, bool there, float level)
        {
            if (_herVoice != null && _herVoice.isPlaying)
                _going.Add(_herVoice);   // (it fades out under the new one)
            var g = new GameObject("lilith's voice");
            g.transform.SetParent(transform, false);
            var s = _herVoice = g.AddComponent<AudioSource>();
            s.clip = clip;
            s.priority = 0;
            s.dopplerLevel = 0f;
            s.ignoreListenerVolume = true;
            s.spatialBlend = there ? 1f : 0f;
            s.spread = 70f;   // (never in one ear only)
            s.rolloffMode = AudioRolloffMode.Custom;
            s.maxDistance = KartVoiceLevels.Far;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, KartVoiceLevels.Curve);
            _herLevel = level;
            _herFor = clip.length + 0.1f;
            VoiceFrame(0f);
            s.Play();
            Destroy(g, clip.length + 0.5f);
        }
        float _herLevel, _duck = 1f;
        readonly List<AudioSource> _going = new List<AudioSource>();

        /// <summary>--kart-voice=solo (only she is heard) or off (everything but her): to measure one against the other (App/KartFilm).</summary>
        static readonly string VoiceLab = Array.Find(Environment.GetCommandLineArgs(), a => a.StartsWith("--kart-voice=", StringComparison.Ordinal))?.Substring(13) ?? "";

        /// <summary>Every drawn frame: the rest makes room while she talks, fast; slowly back.</summary>
        void VoiceFrame(float dt)
        {
            _herFor = Mathf.Max(0f, _herFor - dt);
            for (int i = _going.Count - 1; i >= 0; i--)
                if (_going[i] == null)
                    _going.RemoveAt(i);
                else if ((_going[i].volume -= dt / 0.2f * (float)Volumes.Get("Master")) <= 0f)
                {
                    Destroy(_going[i].gameObject);
                    _going.RemoveAt(i);
                }
            if (_next is { } n && _herFor <= 0.1f)
                Line(n.Clip, n.Call, n.Me);
            float want = 1f;
            if (_herVoice != null && _herFor > 0f)
            {
                if (ItemsView?.Things.LilithAt is { } her)
                    _herVoice.transform.position = _herAt = her.position + Vector3.up * 1.3f;
                else
                    _herVoice.transform.position = _herAt;
                _herVoice.volume = VoiceLab == "off" ? 0f : _herLevel * (float)Volumes.Get("Master");
                want = _herVoice.spatialBlend < 0.5f || AudioSystem.I == null ? KartVoiceLevels.Duck : KartVoiceLevels.DuckAt(Vector3.Distance(AudioSystem.I.Ear.position, _herVoice.transform.position));
            }
            _duck = Mathf.MoveTowards(_duck, want, dt * (want < _duck ? 6f : 0.8f));
            if (_duck < 1f || _ducked)
                AudioListener.volume = _duck;
            _ducked = _duck < 1f;
            if (VoiceLab == "solo")
                AudioListener.volume = 0f;
        }
        bool _ducked;
        Vector3 _herAt;

        /// <summary>The mode is over: everything as loud as it was.</summary>
        void VoiceCleanup()
        {
            _next = null;
            if (_herVoice != null)
                Destroy(_herVoice.gameObject);
            if (_ducked)
                AudioListener.volume = 1f;
            _ducked = false;
            _duck = 1f;
        }
    }

    /// <summary>Lilith's levels in the race: numbers alone, for the tests.</summary>
    public static class KartVoiceLevels
    {
        public const float Full = 14f, Far = 70f;
        /// <summary>What's left of everything else while she talks beside you (-10 dB).</summary>
        public const float Duck = 0.32f;

        /// <summary>Her level m metres away.</summary>
        public static float At(float m)
        {
            if (m <= Full)
                return 1f;
            float u = Mathf.Clamp01((m - Full) / (Far - Full));
            return (1f - u) * (1f - u * 0.35f);   // (28 m: -3 dB; 45 m: -9; nothing at 70)
        }

        /// <summary>The same as a source's curve (its time runs from 0 at the source to 1 at Far).</summary>
        public static AnimationCurve Curve
        {
            get
            {
                var k = new Keyframe[29];
                for (int i = 0; i < k.Length; i++)
                    k[i] = new Keyframe(i / 28f, At(i / 28f * Far));
                var c = new AnimationCurve(k);
                for (int i = 0; i < k.Length; i++)
                    c.SmoothTangents(i, 0f);
                return c;
            }
        }

        /// <summary>What's left of everything else for a listener m metres from her: all the room beside her, none past 45 m.</summary>
        public static float DuckAt(float m) => Mathf.Lerp(Duck, 1f, Mathf.SmoothStep(0f, 1f, (m - 15f) / 30f));

        /// <summary>A recording brought up to speaking level: its louder half to `target` dB, by one gain for the whole line, the few peaks that would go
        /// over -1 dB eased down round them (looking 6 ms ahead, back over 90 ms). Level only.</summary>
        public static void Raise(float[] x, int rate, float target = -10f)
        {
            int n = rate / 50;
            var r = new List<float>();
            for (int i = 0; i + n <= x.Length; i += n)
            {
                float e = 0f;
                for (int k = 0; k < n; k++)
                    e += x[i + k] * x[i + k];
                r.Add(e / n);
            }
            if (r.Count < 4)
                return;
            r.Sort();
            float loud = 0f;
            for (int i = r.Count / 2; i < r.Count; i++)
                loud += r[i];
            loud = Mathf.Sqrt(loud / (r.Count - r.Count / 2));
            if (loud < 1e-4f)
                return;
            float g = Mathf.Clamp(Mathf.Pow(10f, target / 20f) / loud, 0.5f, 5f), held = 1f, back = 1f - Mathf.Exp(-1f / (0.09f * rate));
            const float Top = 0.89f;
            int ahead = rate * 6 / 1000;
            // the gain each sample may have, then the least of the next 6 ms, eased into and slowly out of
            var may = new float[x.Length];
            for (int i = 0; i < x.Length; i++)
                may[i] = Mathf.Min(1f, Top / Mathf.Max(Mathf.Abs(x[i] * g), 1e-6f));
            var least = new float[x.Length];
            var q = new LinkedList<int>();
            for (int i = x.Length - 1; i >= 0; i--)
            {
                while (q.Count > 0 && may[q.Last!.Value] >= may[i])
                    q.RemoveLast();
                q.AddLast(i);
                while (q.First!.Value > i + ahead)
                    q.RemoveFirst();
                least[i] = may[q.First!.Value];
            }
            for (int i = 0; i < x.Length; i++)
            {
                held = least[i] < held ? Mathf.Max(least[i], held - 1f / ahead) : held + (least[i] - held) * back;
                x[i] = Mathf.Clamp(x[i] * g * Mathf.Min(held, may[i]), -Top, Top);
            }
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

        /// <summary>Lines read and brought to speaking level, waiting to be made clips of.</summary>
        static readonly ConcurrentDictionary<string, (float[] X, int Ch, int Rate)> _read = new ConcurrentDictionary<string, (float[], int, int)>();
        static bool _warm;

        /// <summary>Reads every line on another thread (a line read as she says it costs a frame). Once.</summary>
        public static void Warm()
        {
            if (_warm)
                return;
            _warm = true;
            string dir = Dir;
            var names = new List<string>();
            var counts = new[] { KartLilithLines.AnswerS.Length, KartLilithLines.HitS.Length, KartLilithLines.FirstS.Length };
            for (int g = 0; g < Groups.Length; g++)
                for (int n = 0; n < counts[g]; n++)
                    names.Add(Name(g, n));
            Task.Run(() =>
            {
                foreach (var name in names)
                    try
                    {
                        if (Read(dir, name) is { } r)
                            _read[name] = r;
                    }
                    catch (Exception)
                    {
                        // (Clip says what's wrong with it when she comes to say it)
                    }
            });
        }

        static (float[] X, int Ch, int Rate)? Read(string dir, string name)
        {
            string p = Path.Combine(dir, name + ".wav");
            if (!File.Exists(p))
                return null;
            var (pcm, rate, ch) = SmuckoDome.Core.Bartender.Wav.Read(File.ReadAllBytes(p));
            var x = new float[pcm.Length / 2];
            for (int i = 0; i < x.Length; i++)
                x[i] = (short)(pcm[2 * i] | pcm[2 * i + 1] << 8) / 32768f;
            if (ch == 1)
                KartVoiceLevels.Raise(x, rate);
            return (x, ch, rate);
        }

        public static AudioClip? Clip(string name)
        {
            if (_clips.TryGetValue(name, out var c))
                return c;
            try
            {
                if ((_read.TryRemove(name, out var r) ? r : Read(Dir, name)) is { } l)
                {
                    c = AudioClip.Create(name, l.X.Length / l.Ch, l.Ch, l.Rate, false);
                    c.SetData(l.X, 0);
                }
                else
                    Debug.LogWarning("lilith_kart/" + name + ".wav isn't in " + Dir + ": she says nothing here");
            }
            catch (Exception e)
            {
                Debug.LogWarning("lilith_kart/" + name + ": " + e.Message);
            }
            return _clips[name] = c;
        }
    }
}
