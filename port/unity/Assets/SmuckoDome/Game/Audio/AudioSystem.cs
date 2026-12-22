using System;
using System.Collections.Generic;
using SmuckoDome.Core.Audio;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.Rendering;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Audio
{
    /// <summary>
    /// P4-S-AUD-02 (pure half): scripts/audio.gd:18-41 GAPS / CAPS / GROUP_CAP / STEADY and the checks that use them
    /// (_ok_rate, _voice_ok, _too_far, the pitch wobble). No UnityEngine: the player passes its clock and voices.
    /// (The card names Core/Audio/SfxRules.cs: port/core is the VM's, so it lives here until they move it.)
    /// </summary>
    public static class SfxRules
    {
        public static readonly GdDict<string, double> Gaps = new GdDict<string, double>
        {
            ["fire"] = 0.35, ["steam"] = 0.35, ["splash"] = 0.15, ["tape"] = 0.1, ["poof"] = 0.08, ["jump"] = 0.1,
            ["dl_groan"] = 0.3, ["dl_shuffle"] = 0.12, ["dl_zdeath"] = 0.05, ["dl_spawn"] = 0.15, ["lw_wall_hit"] = 0.07, ["lw_wall_crack"] = 0.1,
            ["lw_toy_pop"] = 0.05, ["lw_flight"] = 0.08, ["lw_toy_shot"] = 0.05, ["cs_card_deal"] = 0.05, ["cs_chips"] = 0.06,
            ["ltw_water"] = 0.07, ["ltw_impact"] = 0.07, ["ltw_fire"] = 0.1, ["ltw_zap"] = 0.08, ["ltw_toxic"] = 0.09, ["ltw_hit"] = 0.06,
            ["ltw_splash"] = 0.12, ["ltw_chain"] = 0.12, ["ltw_stun"] = 0.15, ["ltw_chill"] = 0.1, ["ltw_boing"] = 0.15, ["ltw_pop"] = 0.05,
            ["ltw_gold"] = 0.06, ["ltw_leak"] = 0.8, ["ltw_flamingo"] = 0.25, ["molotov"] = 0.08,
            ["pnt_reload"] = 0.1, ["pnt_hit"] = 0.04, ["fil_land"] = 0.06, ["fil_climb"] = 0.07, ["fil_mantle"] = 0.08, ["fil_sizzle"] = 0.1,
        };
        public const int Voices = 5;
        public static readonly GdDict<string, int> Caps = new GdDict<string, int>
        {
            ["dl_groan"] = 3, ["dl_shuffle"] = 2, ["dl_zdeath"] = 3, ["dl_smg"] = 4, ["lw_toy_shot"] = 3, ["lw_toy_pop"] = 3, ["lw_flight"] = 3,
            ["lw_wall_hit"] = 3, ["lw_tower_charge"] = 2, ["lw_ult"] = 2, ["cs_roulette"] = 1,
            ["ltw_water"] = 3, ["ltw_impact"] = 3, ["ltw_fire"] = 2, ["ltw_zap"] = 2, ["ltw_toxic"] = 2, ["ltw_hit"] = 2,
            ["ltw_splash"] = 2, ["ltw_chain"] = 2, ["ltw_stun"] = 2, ["ltw_chill"] = 2, ["ltw_boing"] = 2, ["ltw_pop"] = 3, ["molotov"] = 3, ["whoosh"] = 3,
            ["veh_crash_cart"] = 3, ["veh_crash_metal"] = 3,
            ["pnt_marker"] = 4, ["pnt_slugger"] = 3, ["pnt_splatter"] = 3, ["pnt_reload"] = 2, ["pnt_reload_done"] = 2,
            ["fil_land"] = 3, ["fil_climb"] = 3, ["fil_mantle"] = 2, ["fil_sizzle"] = 2, ["fil_hatch"] = 3, ["fil_surge"] = 1, ["fil_roof"] = 2,
        };
        public static readonly GdDict<string, int> GroupCap = new GdDict<string, int> { ["ltw_"] = 9, ["veh_"] = 6, ["st_vo_"] = 3, ["pnt_"] = 8, ["fil_"] = 7 };
        public static readonly string[] Steady = { "st_vo_", "kart_beep", "kart_go", "kart_lock", "kart_rotor", "kart_siren", "bat_phone" };   // (the start lights' two beeps match)
        public const double MaxDist = 72.0;

        /// <summary>audio.gd:251-256 _ok_rate: false inside the event's gap since it last played (and notes the time).</summary>
        public static bool OkRate(Dictionary<string, double> last, string ev, double now, double gap)
        {
            if (now - (last.TryGetValue(ev, out var t) ? t : -10.0) < gap)
                return false;
            last[ev] = now;
            return true;
        }

        public static double GapOf(string ev, double min) => Math.Max(min, Gaps.Get(ev, 0.0));

        /// <summary>audio.gd:260-277 _voice_ok: under the event's cap and its group's (playing = the events of the busy 3D voices).</summary>
        public static bool VoiceOk(string ev, IReadOnlyList<string> playing)
        {
            int cap = Caps.Get(ev, Voices);
            string pre = "";
            foreach (var kv in GroupCap)
                if (ev.StartsWith(kv.Key, StringComparison.Ordinal))
                    pre = kv.Key;
            if (cap <= 0 && pre == "")
                return true;
            int same = 0, grp = 0;
            foreach (var e in playing)
            {
                if (e == ev) same++;
                if (pre != "" && e.StartsWith(pre, StringComparison.Ordinal)) grp++;
            }
            return (cap <= 0 || same < cap) && (pre == "" || grp < GroupCap[pre]);
        }

        /// <summary>audio.gd:296-299: voices keep their pitch (1.5 %), everything else wobbles 8 %.</summary>
        public static double Wobble(string ev)
        {
            foreach (var p in Steady)
                if (ev.StartsWith(p, StringComparison.Ordinal))
                    return 0.015;
            return 0.08;
        }

        /// <summary>audio.gd:182-190 impact: (event, size, pitch) for a bump, or null under 3 m/s.</summary>
        public static (string Ev, double Size, double Pitch)? Impact(double dv, double mass)
        {
            if (dv < 3.0)
                return null;
            bool heavy = mass >= 25.0;
            string ev = heavy && dv > 5.0 ? "impact_heavy" : (mass < 6.0 ? "impact_light" : "impact");
            double size = GdMath.Clamp((dv - 3.0) / 9.0, 0.15, 1.3) * GdMath.Clamp(0.6 + mass / 40.0, 0.6, 1.4);
            double pitch = GdMath.Clamp(1.25 - mass / 120.0, 0.7, 1.3);
            return (ev, size, pitch);
        }

        /// <summary>linear_to_db.</summary>
        public static double Db(double lin) => 20.0 * Math.Log10(Math.Max(lin, 1e-6));
    }

    /// <summary>P4-S-AUD-04: audio.gd:193-219 / settings.gd's audio rows: Master, SFX, UI, Music (0..1), kept in PlayerPrefs
    /// ("audio.&lt;bus&gt;"; Godot: user://settings.cfg [audio]). A bus is a gain each source multiplies in (no .mixer asset:
    /// one can't be made from code; the levels behave the same).</summary>
    public static class Volumes
    {
        public static readonly string[] Buses = { "Master", "SFX", "UI", "Music" };
        static readonly Dictionary<string, double> Defaults = new Dictionary<string, double> { ["Master"] = 0.7, ["SFX"] = 0.7, ["UI"] = 0.55, ["Music"] = 0.35 };
        static readonly Dictionary<string, double> _v = new Dictionary<string, double>();
        public static event Action? Changed;

        public static double Get(string bus)
        {
            if (!_v.TryGetValue(bus, out var v))
                _v[bus] = v = PlayerPrefs.GetFloat("audio." + bus, (float)(Defaults.TryGetValue(bus, out var d) ? d : 1.0));
            return v;
        }

        public static void Set(string bus, double v)
        {
            v = GdMath.Clamp(v, 0.0, 1.0);
            _v[bus] = v;
            PlayerPrefs.SetFloat("audio." + bus, (float)v);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>A source's gain on a bus: the bus times Master (a bus at 0 is muted).</summary>
        public static double Gain(string bus) => Get(bus) <= 0.001 ? 0.0 : Get(bus) * Get("Master");
    }

    /// <summary>
    /// P4-S-AUD-02/03 (engine half): scripts/audio.gd, the one sound player. Events are audio/&lt;event&gt;/*.ogg (any number
    /// of variants: one at random, a pitch wobble), copied in by Editor/AssetSync and loaded through Resources.
    ///   AudioSystem.At("boom", pos, 1.5)  a 3D one-shot (24 pooled sources, inverse-distance, unit 6 m, max 70 m)
    ///   AudioSystem.Ui("click")           a 2D one-shot (8 pooled, the UI bus)
    ///   AudioSystem.Impact(pos, dv, mass) a physics bump
    ///   AudioSystem.Music("racing")       a music set (audio/music.txt via Core MusicPlan: crossfades, gaps, one-shot results)
    ///   AudioSystem.LoopPlayer(go, ev)    a looping 3D source on an object (engines, hoses)
    /// Labs: <see cref="Tally"/> counts every event asked for (always, also with no sound). Test, lab, bot and headless
    /// runs never make a sound (audio.gd mutes --lab / --bot / screenshot runs; a headless one has no player).
    /// </summary>
    public sealed class AudioSystem : MonoBehaviour
    {
        public const int Pool3 = 24, Pool2 = 8;
        public static AudioSystem? I;
        /// <summary>audio.gd tally: event -&gt; how many times it was asked for.</summary>
        public static readonly Dictionary<string, int> Tally = new Dictionary<string, int>();
        public static string Requested = "";
        /// <summary>Never play a sound (labs, tests, bots, batch, --mute).</summary>
        public static bool Silent = Application.isBatchMode;

        static Dictionary<string, List<string>>? _manifest;
        static readonly Dictionary<string, AudioClip?[]> _clips = new Dictionary<string, AudioClip?[]>();

        readonly AudioSource[] _p3 = new AudioSource[Pool3];
        readonly string[] _ev3 = new string[Pool3];
        readonly AudioSource[] _p2 = new AudioSource[Pool2];
        int _n3, _n2;
        readonly Dictionary<string, double> _last = new Dictionary<string, double>();
        readonly System.Random _rng = new System.Random();
        readonly AudioSource[] _mp = new AudioSource[2];
        readonly double[] _mvol = { 0.0, 0.0 };
        readonly double[] _mto = { 0.0, 0.0 };
        readonly double[] _mrate = { 0.0, 0.0 };
        int _mcur;
        string _music = "";
        List<AudioClip> _mtracks = new List<AudioClip>();
        List<int> _morder = new List<int>();
        int _mlast = -1;
        readonly Dictionary<string, int> _mlastBy = new Dictionary<string, int>();
        double _mleft, _mgap = -1.0;
        readonly GodotRng _mrng = new GodotRng(DateTime.Now.Ticks);
        static List<MusicTrack>? _musicManifest;
        /// <summary>Sets that play their playlist in order (a jukebox's: THE LOUNGE's), not shuffled; the song now per set (a
        /// jukebox press anywhere sets it for the room: <see cref="SetSong"/>).</summary>
        public static readonly HashSet<string> Ordered = new HashSet<string> { "lounge", "casino" };
        /// <summary>Ordered sets whose song plays round and round until the jukebox changes it (the casino floor's: "Arroz Con Pollo" is
        /// its own music).</summary>
        public static readonly HashSet<string> Stays = new HashSet<string> { "casino" };
        static readonly Dictionary<string, int> _song = new Dictionary<string, int>();
        /// <summary>Where a set was when another took over (its track, the time in it, when): back in its room within
        /// <see cref="ResumeFor"/> seconds it carries on from there, as if it had played on (the casino and the lounge either side of
        /// the doorway).</summary>
        readonly Dictionary<string, (AudioClip Clip, float Time, float At)> _resume = new Dictionary<string, (AudioClip, float, float)>();
        public const float ResumeFor = 600f;
        /// <summary>The playlist index of each loaded track (ordered sets; a missing clip is skipped).</summary>
        List<int> _mindex = new List<int>();

        // ------------------------------------------------------------------ the bank (event -> clips)

        /// <summary>Audio/manifest.txt: event -&gt; clip names (AssetSync writes it).</summary>
        public static Dictionary<string, List<string>> Manifest()
        {
            if (_manifest != null)
                return _manifest;
            _manifest = new Dictionary<string, List<string>>();
            var ta = Resources.Load<TextAsset>("Audio/manifest");
            if (ta != null)
                foreach (var line in ta.text.Split('\n'))
                {
                    int i = line.IndexOf('|');
                    if (i <= 0)
                        continue;
                    string ev = line.Substring(0, i);
                    if (!_manifest.TryGetValue(ev, out var l))
                        _manifest[ev] = l = new List<string>();
                    l.Add(line.Substring(i + 1).Trim());
                }
            return _manifest;
        }

        /// <summary>audio.gd load_event: the event's clips (lazy; an unknown event has none).</summary>
        public static AudioClip?[] Clips(string ev)
        {
            if (_clips.TryGetValue(ev, out var c))
                return c;
            var names = Manifest().TryGetValue(ev, out var l) ? l : new List<string>();
            c = new AudioClip?[names.Count];
            for (int k = 0; k < names.Count; k++)
                c[k] = Resources.Load<AudioClip>("Audio/" + ev + "/" + names[k]);
            _clips[ev] = c;
            return c;
        }

        public static bool Has(string ev) => Manifest().TryGetValue(ev, out var l) && l.Count > 0;

        static void Count(string ev) => Tally[ev] = (Tally.TryGetValue(ev, out var n) ? n : 0) + 1;

        /// <summary>Sounds that really started here, in order: the event, when (realtime), where (Unity space). (2026-12-22: the labs counted
        /// what was asked for, and never the player's own ears.) Only the last <see cref="StartsKept"/>.</summary>
        public static readonly List<(string Ev, double T, Vector3 At)> Starts = new List<(string, double, Vector3)>();
        const int StartsKept = 400;
        /// <summary>--sound-log: every sound and effect that starts, and who asked for it.</summary>
        public static readonly bool LogStarts = Array.IndexOf(Environment.GetCommandLineArgs(), "--sound-log") >= 0;

        static void Started(string ev, Vector3 at, float vol)
        {
            if (Starts.Count >= StartsKept)
                Starts.RemoveRange(0, StartsKept / 2);
            Starts.Add((ev, Now, at));
            if (LogStarts)
                Debug.Log("sound: " + ev + " at " + at.ToString("0.0") + " vol " + vol.ToString("0.00") + " t " + Now.ToString("0.00") + " by " + Callers());
        }

        /// <summary>The game's own frames up the stack, nearest first (logs).</summary>
        public static string Callers()
        {
            var o = new List<string>();
            foreach (var f in new System.Diagnostics.StackTrace(2, false).GetFrames() ?? new System.Diagnostics.StackFrame[0])
            {
                var m = f.GetMethod();
                string t = m?.DeclaringType?.Name ?? "?";
                if (t == "AudioSystem" || t == "FxTable" || (m?.DeclaringType?.Namespace ?? "").StartsWith("SmuckoDome", StringComparison.Ordinal) == false)
                    continue;
                o.Add(t + "." + m!.Name);
                if (o.Count >= 6)
                    break;
            }
            return string.Join(" < ", o);
        }

        // ------------------------------------------------------------------ the static API (safe anywhere)

        /// <summary>Make the player (a client that draws; never on a headless server).</summary>
        public static AudioSystem Ensure(Transform parent)
        {
            if (I != null)
                return I;
            foreach (var a in Environment.GetCommandLineArgs())   // (audio.gd:96-101: runs opened by tools stay silent)
                if (a == "--mute" || a == "--bot" || a.StartsWith("--lab", StringComparison.Ordinal) || a.StartsWith("--screenshot", StringComparison.Ordinal))
                    Silent = true;
            var go = new GameObject("Audio");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<AudioSystem>();
            return I;
        }

        public static void At(string ev, Vec3 pos, double size = 1.0, double pitch = 1.0)
        {
            Count(ev);
            if (I != null && !Silent)
                I.Play3(ev, pos, size, pitch, 0.03);
        }

        public static void Ui(string ev, double vol = 1.0)
        {
            Count(ev);
            if (I != null && !Silent)
                I.Play2(ev, vol);
        }

        /// <summary>One named clip of a bank (a game's own sounds: "games/big_rick", "x"), 3D. False when the bank has no such clip.</summary>
        public static bool AtNamed(string bank, string clip, Vec3 pos, double size = 1.0, double pitch = 1.0)
        {
            if (!(Manifest().TryGetValue(bank, out var l) && l.Contains(clip)))
                return false;
            Count(bank + "/" + clip);
            if (I != null && !Silent)
            {
                var c = Resources.Load<AudioClip>("Audio/" + bank + "/" + clip);
                if (c != null)
                    I.PlayClip3(bank + "/" + clip, c, pos, size, pitch);
            }
            return true;
        }

        /// <summary>A 2D sound of mine that can be cut (scripts/feel/local_shot.gd: a refused shot's pop stops): the
        /// returned action stops it if that source still plays it. Null without sound.</summary>
        public static Action? UiStop(string ev, double vol = 1.0, double pitch = 1.0)
        {
            Count(ev);
            if (I == null || Silent)
                return null;
            var src = I.Play2(ev, vol, pitch);
            if (src == null)
                return null;
            var clip = src.clip;
            return () =>
            {
                if (src != null && src.clip == clip && src.isPlaying)
                    src.Stop();
            };
        }

        /// <summary>audio.gd:145-150 near: within d metres of the camera (true without a player, so labs count).</summary>
        public static bool Near(Vec3 pos, double d)
        {
            var cam = UnityEngine.Camera.main;
            return I == null || cam == null || (cam.transform.position - pos.ToUnity()).sqrMagnitude < d * d;
        }

        public static void Impact(Vec3 pos, double dv, double mass = 10.0)
        {
            if (!(SfxRules.Impact(dv, mass) is var im) || im == null)
                return;
            Count(im.Value.Ev);
            if (I == null || Silent)
                return;
            I.Play3(im.Value.Ev, pos, im.Value.Size, im.Value.Pitch, 0.06);
        }

        /// <summary>audio.gd:156-173 loop_player: a looping 3D source on go for the event's first clip (null without sound).
        /// The caller sets volume / pitch each frame.</summary>
        public static AudioSource? LoopPlayer(GameObject go, string ev, double volDb = -80.0)
        {
            if (I == null || Silent)
                return null;
            var c = Clips(ev);
            if (c.Length == 0 || c[0] == null)
                return null;
            var s = go.AddComponent<AudioSource>();
            s.clip = c[0];
            s.loop = true;
            I.Spatial(s, 55f);
            s.volume = (float)(Math.Pow(10.0, volDb / 20.0) * Volumes.Gain("SFX"));
            s.time = (float)(I._rng.NextDouble() * Math.Max(0.0, c[0]!.length - 0.05));
            s.Play();
            return s;
        }

        /// <summary>A looping 3D source on go for a clip made in code, silent until the caller sets its volume (null without sound).</summary>
        public static AudioSource? LoopClip(GameObject go, AudioClip clip, float reach)
        {
            if (I == null || Silent)
                return null;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            I.Spatial(s, reach);
            s.volume = 0f;
            s.time = (float)(I._rng.NextDouble() * Math.Max(0.0, clip.length - 0.05));
            s.Play();
            return s;
        }

        /// <summary>The duck on the music and the world's sound effects (0..1, eased), for this client only: Lilith asks for it
        /// while she talks near the local player, so her voice sits over the casino's bed.</summary>
        public static float DuckNow { get; private set; } = 1f;
        static float _duckWant = 1f, _duckUntil;
        readonly float[] _base3 = new float[Pool3];
        readonly AudioLowPassFilter?[] _low3 = new AudioLowPassFilter?[Pool3];

        /// <summary>What walls let through (2026-12-22, the owner heard the casino floor and the derby's bell in LILITH'S lounge): how much of a
        /// sound made there reaches me (1 all of it), asked for every voice every frame. Whoever knows the rooms keeps saying so
        /// (<see cref="KeepWalls"/>, every frame); half a second after the last word there are no walls again.</summary>
        static Func<Vec3, float>? _walls;
        static float _wallsUntil;

        public static void KeepWalls(Func<Vec3, float> through)
        {
            _walls = through;
            _wallsUntil = Time.realtimeSinceStartup + 0.5f;
        }

        /// <summary>How much of a sound at pos comes through to me now.</summary>
        public static float Through(Vec3 pos) => _walls == null || Time.realtimeSinceStartup > _wallsUntil ? 1f : Mathf.Clamp01(_walls(pos));

        /// <summary>A sound through a wall is dull as well as quiet: the low-pass for this much of it (Hz).</summary>
        public static float Dull(float through) => Mathf.Lerp(420f, 22000f, through * through);

        void Wall(int k)
        {
            float t = Through(_p3[k].transform.position.ToGd());
            _p3[k].volume = _base3[k] * DuckNow * t;
            var f = _low3[k];
            if (t > 0.98f)
            {
                if (f != null)
                    f.enabled = false;
                return;
            }
            if (f == null)
                _low3[k] = f = _p3[k].gameObject.AddComponent<AudioLowPassFilter>();
            f.enabled = true;
            f.cutoffFrequency = Dull(t);
        }

        /// <summary>Duck to level (0..1) for the next secs seconds (call it again every frame to hold it).</summary>
        public static void DuckFor(float level, float secs)
        {
            _duckWant = Mathf.Clamp01(level);
            _duckUntil = Time.realtimeSinceStartup + secs;
        }

        /// <summary>audio.gd:175-178 music (the set; "" stops it at once).</summary>
        public static void Music(string name)
        {
            if (MusicPlan.Canon(name) != Requested)
                Debug.Log("music: set " + MusicPlan.Canon(name));   // (playtest logs: which set plays where; the casino's is "casino")
            Requested = MusicPlan.Canon(name);
            if (I != null && !Silent)
                I.PlayMusic(Requested);
        }

        // ------------------------------------------------------------------ the player

        /// <summary>The one AudioListener (Godot: the current camera hears). Unity mixes nothing without one, and no camera
        /// carries one (CameraRig makes a bare Camera), so it lives here and takes Camera.main's place every frame.</summary>
        public Transform Ear { get; private set; } = null!;

        void Awake()
        {
            var ear = new GameObject("listener");
            ear.transform.SetParent(transform, false);
            ear.AddComponent<AudioListener>();
            Ear = ear.transform;
            RenderPipelineManager.endCameraRendering += EarAfter;
            for (int k = 0; k < Pool3; k++)
            {
                var g = new GameObject("sfx3_" + k);
                g.transform.SetParent(transform, false);
                _p3[k] = g.AddComponent<AudioSource>();
                _p3[k].playOnAwake = false;
                Spatial(_p3[k], 70f);
                _ev3[k] = "";
            }
            for (int k = 0; k < Pool2; k++)
            {
                _p2[k] = gameObject.AddComponent<AudioSource>();
                _p2[k].playOnAwake = false;
                _p2[k].spatialBlend = 0f;
            }
            for (int k = 0; k < 2; k++)
            {
                _mp[k] = gameObject.AddComponent<AudioSource>();
                _mp[k].playOnAwake = false;
                _mp[k].spatialBlend = 0f;
            }
            foreach (var s in GetComponentsInChildren<AudioSource>())
                s.Stop();   // (AddComponent fires play-on-awake before it can be switched off: an empty source "playing")
        }

        void OnDestroy()
        {
            RenderPipelineManager.endCameraRendering -= EarAfter;
            if (I == this)
                I = null;
        }

        void LateUpdate() => Follow(UnityEngine.Camera.main);

        /// <summary>Again after the main camera drew: a shot pinned just before rendering (the --lilith-demo director,
        /// ShotCam) is where the frame was seen from, so the ear sits there too.</summary>
        void EarAfter(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (cam == UnityEngine.Camera.main)
                Follow(cam);
        }

        void Follow(UnityEngine.Camera? cam)
        {
            if (cam != null)
                Ear.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
        }

        /// <summary>Godot AudioStreamPlayer3D, ATTENUATION_INVERSE_DISTANCE, unit_size 6: Unity's logarithmic rolloff with
        /// min distance 6 m is the same 1/d curve.</summary>
        void Spatial(AudioSource s, float max)
        {
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = 6f;
            s.maxDistance = max;
            s.dopplerLevel = 0f;
        }

        static double Now => Time.realtimeSinceStartupAsDouble;

        AudioClip? Pick(string ev)
        {
            var c = Clips(ev);
            if (c.Length == 0)
                return null;
            return c[_rng.Next(c.Length)];
        }

        /// <summary>audio.gd:280-302 _play3.</summary>
        void Play3(string ev, Vec3 pos, double size, double pitch, double gap)
        {
            var clip = Pick(ev);
            if (clip == null)
                return;
            PlayClip3(ev, clip, pos, size, pitch, gap);
        }

        void PlayClip3(string ev, AudioClip clip, Vec3 pos, double size, double pitch, double gap = 0.03)
        {
            var cam = UnityEngine.Camera.main;
            if (cam != null && Vector3.Distance(cam.transform.position, pos.ToUnity()) > SfxRules.MaxDist)
                return;
            var playing = new List<string>();
            for (int k = 0; k < Pool3; k++)
                if (_p3[k].isPlaying) playing.Add(_ev3[k]);
            if (!SfxRules.VoiceOk(ev, playing) || !SfxRules.OkRate(_last, ev, Now, SfxRules.GapOf(ev, gap)))
                return;
            int at = _n3;
            for (int j = 0; j < Pool3; j++)
            {
                int c = (_n3 + j) % Pool3;
                if (!_p3[c].isPlaying)
                {
                    at = c;
                    break;
                }
            }
            var p = _p3[at];
            _ev3[at] = ev;
            _n3 = (at + 1) % Pool3;
            p.transform.position = pos.ToUnity();
            p.clip = clip;
            p.volume = (float)(GdMath.Clamp(size, 0.05, 2.0) * Math.Pow(10.0, -2.0 / 20.0) * Volumes.Gain("SFX"));
            _base3[at] = p.volume;
            Wall(at);
            double wob = SfxRules.Wobble(ev);
            p.pitch = (float)(pitch * (1.0 - wob + _rng.NextDouble() * 2.0 * wob));
            p.Play();
            Started(ev, p.transform.position, p.volume);
        }

        /// <summary>audio.gd:310-319 _play2.</summary>
        AudioSource? Play2(string ev, double vol, double pitch = 1.0)
        {
            var clip = Pick(ev);
            if (clip == null || !SfxRules.OkRate(_last, ev, Now, SfxRules.GapOf(ev, 0.04)))
                return null;
            var p = _p2[_n2];
            _n2 = (_n2 + 1) % Pool2;
            p.clip = clip;
            p.volume = (float)(GdMath.Clamp(vol, 0.05, 2.0) * Volumes.Gain("UI"));
            p.pitch = (float)(pitch * (0.97 + _rng.NextDouble() * 0.06));
            p.Play();
            Started(ev, Vector3.zero, p.volume);
            return p;
        }

        // ------------------------------------------------------------------ music (audio.gd:322-432, Core MusicPlan)

        /// <summary>audio/music.txt parsed (Core MusicPlan).</summary>
        public static List<MusicTrack> MusicTracks() => MusicManifest();

        static List<MusicTrack> MusicManifest()
        {
            if (_musicManifest == null)
            {
                var ta = Resources.Load<TextAsset>("Audio/music");   // (music.txt)
                _musicManifest = MusicPlan.ParseManifest(ta != null ? ta.text : "");
            }
            return _musicManifest;
        }

        /// <summary>A set's playlist (track file names without extension), in order: the lines where it is the first set listed
        /// (its own tracks), in the manifest's order, then the tracks it shares with other sets (THE LOUNGE: "Just As Soon" and
        /// its shortlist, the ska, then Blue Ska).</summary>
        public static List<string> Playlist(string set)
        {
            set = MusicPlan.Canon(set);
            var own = new List<string>();
            var shared = new List<string>();
            foreach (var r in MusicManifest())
            {
                if (!r.Sets.Contains(set))
                    continue;
                (r.Sets[0] == set ? own : shared).Add(System.IO.Path.GetFileNameWithoutExtension(r.File));
            }
            own.AddRange(shared);
            return own;
        }

        public static int PlaylistLength(string set) => Playlist(set).Count;

        /// <summary>An ordered set's song now (a playlist index; 0 = its first, the default).</summary>
        public static int SongOf(string set) => _song.TryGetValue(MusicPlan.Canon(set), out var i) ? i : 0;

        /// <summary>The room's jukebox picked this song: it plays now if that set is playing (crossfaded over fade s), else when it
        /// next does.</summary>
        public static void SetSong(string set, int idx, double fade = 1.2)
        {
            set = MusicPlan.Canon(set);
            int n = PlaylistLength(set);
            _song[set] = n > 0 ? ((idx % n) + n) % n : 0;
            if (I != null && !Silent && I._music == set && I._mtracks.Count > 0)
            {
                I._resume.Remove(set);
                I._mgap = -1.0;
                I.NextTrack(fade, false);
            }
        }

        void PlayMusic(string name)
        {
            if (name == _music)
                return;
            if (_music != "")
            {
                _mlastBy[_music] = _mlast;
                var cur = _mp[_mcur];
                if (cur.clip != null && cur.isPlaying && _music != "results")
                    _resume[_music] = (cur.clip, cur.time, Time.realtimeSinceStartup);
            }
            _music = name;
            _mgap = -1.0;
            _mlast = _mlastBy.TryGetValue(name, out var l) ? l : -1;
            _morder.Clear();
            _mtracks = new List<AudioClip>();
            _mindex = new List<int>();
            if (name != "")
            {
                if (Ordered.Contains(name))
                {
                    var pl = Playlist(name);
                    for (int i = 0; i < pl.Count; i++)
                    {
                        var c = Resources.Load<AudioClip>("Audio/music/" + pl[i]);
                        if (c != null)
                        {
                            _mtracks.Add(c);
                            _mindex.Add(i);
                        }
                    }
                }
                else
                    foreach (var path in MusicPlan.Tracks(name, MusicManifest()))
                    {
                        var file = System.IO.Path.GetFileNameWithoutExtension(path);
                        var c = Resources.Load<AudioClip>("Audio/music/" + file);
                        if (c != null) _mtracks.Add(c);
                    }
            }
            if (_mtracks.Count == 0)
            {
                Fade(0, 0.0, 0.0);
                Fade(1, 0.0, 0.0);
                return;
            }
            // back in a room within ResumeFor seconds: its set carries on where it would be now (the same song, played on)
            if (_resume.TryGetValue(name, out var rs) && rs.Clip != null && Time.realtimeSinceStartup - rs.At < ResumeFor)
            {
                int k = _mtracks.IndexOf(rs.Clip);
                bool sameSong = !Ordered.Contains(name) || (k >= 0 && k < _mindex.Count && _mindex[k] == SongOf(name));
                float t = rs.Time + (Time.realtimeSinceStartup - rs.At);
                if (k >= 0 && sameSong && t < rs.Clip.length - MusicPlan.Fade - 1f)
                {
                    StartClip(k, MusicPlan.Fade, t);
                    return;
                }
            }
            NextTrack(name == "results" ? 0.6 : MusicPlan.Fade, false);
        }

        /// <summary>The next track: an ordered set's song now (advance: the one after it), else the shuffle's next.</summary>
        void NextTrack(double fade, bool advance = true)
        {
            int idx;
            if (Ordered.Contains(_music) && _mindex.Count > 0)
            {
                int n = PlaylistLength(_music);
                int want = SongOf(_music);
                if (advance)
                    _song[_music] = want = (want + 1) % Math.Max(1, n);
                idx = _mindex.IndexOf(want);
                for (int k = 1; idx < 0 && k <= n; k++)
                    idx = _mindex.IndexOf((want + k) % n);   // (a missing clip: the next one there is)
                if (idx < 0)
                    idx = 0;
            }
            else
            {
                if (_morder.Count == 0)
                    _morder = MusicPlan.Shuffle(_mtracks.Count, _mlast, _mrng);
                idx = _morder[0];
                _morder.RemoveAt(0);
            }
            StartClip(idx, fade, -1f);
        }

        /// <summary>Crossfades to track idx (at time t; below 0: the set's usual start).</summary>
        void StartClip(int idx, double fade, float t)
        {
            _mlast = idx;
            var clip = _mtracks[idx];
            bool oneShot = _music == "results";
            double len = clip.length;
            bool stays = Stays.Contains(_music);
            _mleft = oneShot || stays || _mtracks.Count == 1 ? double.PositiveInfinity : MusicPlan.PlayTime(len) - Math.Max(0f, t);
            Fade(_mcur, 0.0, fade);
            _mcur = 1 - _mcur;
            var p = _mp[_mcur];
            p.clip = clip;
            p.loop = !oneShot && (stays || _mtracks.Count == 1 || len < MusicPlan.LoopLen);
            _mvol[_mcur] = fade > 0.0 ? Math.Pow(10.0, -30.0 / 20.0) : 1.0;
            p.time = t >= 0f ? Mathf.Clamp(t, 0f, (float)len - 0.1f)
                : (Array.IndexOf(MusicPlan.RandomStart, _music) >= 0 && len > 30.0 ? (float)(_rng.NextDouble() * (len - 15.0)) : 0f);
            p.Play();
            Fade(_mcur, 1.0, fade);
        }

        /// <summary>The song playing now ("" = none, or no sound).</summary>
        public static string NowPlaying => I != null && I._mp[I._mcur].clip != null && I._mp[I._mcur].isPlaying ? I._mp[I._mcur].clip.name : "";

        void Fade(int k, double to, double t)
        {
            _mto[k] = to;
            _mrate[k] = t <= 0.0 ? double.PositiveInfinity : Math.Abs(to - _mvol[k]) / t;
            if (t <= 0.0)
            {
                _mvol[k] = to;
                if (to <= 0.0)
                    _mp[k].Stop();
            }
        }

        void Update()
        {
            double dt = Time.unscaledDeltaTime;
            for (int k = 0; k < 2; k++)
            {
                if (_mvol[k] != _mto[k])
                {
                    double step = _mrate[k] * dt;
                    _mvol[k] = _mvol[k] < _mto[k] ? Math.Min(_mto[k], _mvol[k] + step) : Math.Max(_mto[k], _mvol[k] - step);
                    if (_mvol[k] <= 0.0 && _mto[k] <= 0.0)
                        _mp[k].Stop();
                }
                _mp[k].volume = (float)(_mvol[k] * Volumes.Gain("Music") * DuckNow);
            }
            // the duck: down fast (0.25 s), back up slowly (1 s) when nobody asks for it any more
            float want = Time.realtimeSinceStartup < _duckUntil ? _duckWant : 1f;
            DuckNow = Mathf.MoveTowards(DuckNow, want, (float)dt * (want < DuckNow ? 3f : 0.7f));
            for (int k = 0; k < Pool3; k++)
                if (_p3[k].isPlaying)
                    Wall(k);
            MusicStep(dt);
        }

        /// <summary>audio.gd:414-432 music_step.</summary>
        void MusicStep(double dt)
        {
            if (_music == "" || _mtracks.Count == 0)
                return;
            if (_mgap >= 0.0)
            {
                _mgap -= dt;
                if (_mgap < 0.0)
                    NextTrack(MusicPlan.Fade);
                return;
            }
            if (double.IsPositiveInfinity(_mleft))
                return;
            _mleft -= dt;
            double gap = MusicPlan.Gap.Get(_music, 0.0);
            if (_mleft <= MusicPlan.Fade || !_mp[_mcur].isPlaying)
            {
                if (gap > 0.0)
                {
                    Fade(_mcur, 0.0, MusicPlan.Fade);
                    _mgap = gap + MusicPlan.Fade;
                }
                else
                    NextTrack(MusicPlan.Fade);
            }
        }
    }
}
