using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// scripts/voice.gd's rules (no engine): who hears a frame (relay_targets), the server's loudness per speaker
    /// (relay / level), the 3D fade (_place), the effects table (_fx_poll), the open-mic gate (_gate), the per-peer
    /// frame cap (_s_frame), the drunk / wasted pitch wobble (_wobble) and the speaking bob (_bob_tick). Golden:
    /// port/golden/voice_relay (relay_targets, level, rms) from tools/port_export/voice_relay.gd.
    /// </summary>
    public static class VoiceRules
    {
        public const double Range = 28.0;          // metres: proximity reach (server culls at Range + 2, client fades to 0 here)
        public const double Near = 4.0;            // full volume up to this distance
        public const int JitterFrames = 2;         // frames held before a talk spurt starts playing (80 ms)
        public const double MaxBuffered = 0.3;     // seconds: drop frames beyond this much queued audio
        public const int MaxFpsIn = 40;            // server: frames a second accepted from one peer (25 is normal)
        public const int Prox = 0, Team = 1, Both = 2;
        public const int Flat = 0, Pos = 1;
        public const double FxPoll = 0.2;
        public static readonly string[] Modes = { "proximity", "team", "both" };
        public static readonly string[] Effects = { "helium", "panic", "muffled", "radio", "ghost", "zapped", "tipsy", "drunk", "wasted" };
        /// <summary>voice.gd:51 WOBBLE: pitch range of the drunk / wasted wobble.</summary>
        public static readonly Dictionary<string, (double Lo, double Hi)> Wobble = new Dictionary<string, (double, double)>
            { ["drunk"] = (0.90, 0.98), ["wasted"] = (0.86, 0.97) };

        /// <summary>voice.gd:56-57 DEFAULTS ([voice] in settings).</summary>
        public static readonly GdDict<string, object?> Defaults = new GdDict<string, object?>
        {
            ["mode"] = "proximity", ["input"] = "ptt", ["threshold"] = -42.0, ["device"] = "Default", ["mic_vol"] = 1.0, ["voice_vol"] = 0.8,
            ["chat_on"] = true, ["muted"] = new List<object?>(), ["fx_on"] = true,
        };

        public static int ModeIndex(string name) => Math.Max(0, Array.IndexOf(Modes, name));

        /// <summary>voice.gd:469-496 relay_targets: (listener, Flat / Pos) for a frame from `from` sent in `mode`, in
        /// audience order (players, then spectators). body(pid): where pid's character is (null: no body); team(pid):
        /// -1 for none; results: everyone hears everyone flat; boost: the speaker's extra metres.</summary>
        public static List<(int To, int Flag)> RelayTargets(int from, int mode, IEnumerable<int> audience, Func<int, Vector3?> body,
            Func<int, int> team, bool results, double boost)
        {
            var o = new List<(int, int)>();
            var sb = body(from);
            int st = team(from);
            if (st < 0)
                mode = Prox;
            foreach (int to in audience)
            {
                if (to == from)
                    continue;
                if (results)
                {
                    o.Add((to, Flat));
                    continue;
                }
                var lb = body(to);
                bool mate = st >= 0 && team(to) == st;
                if (mode != Prox && mate)
                {
                    o.Add((to, Flat));
                    continue;
                }
                if (mode == Team)
                    continue;
                if (sb == null)
                {
                    if (lb == null)
                        o.Add((to, Flat));   // spectator to spectator
                }
                else if (lb == null)
                    o.Add((to, Flat));       // spectators hear everyone
                else if (GdVec.DistanceTo(sb.Value, lb.Value) <= Range + 2.0 + boost)
                    o.Add((to, Pos));
            }
            return o;
        }

        /// <summary>voice.gd:500-503 relay: the speaker's loudness after one more frame (the last one counts while it is
        /// under 250 ms old): lerp(prev, the frame's level, 0.6).</summary>
        public static double Smooth(double prev, double prevMs, double nowMs, double frameLevel)
        {
            double p = nowMs - prevMs < 250 ? prev : 0.0;
            return p + (frameLevel - p) * 0.6;
        }

        /// <summary>voice.gd:587-591 level: 0 once 250 ms have passed since the last frame.</summary>
        public static double LevelNow(double level, double atMs, double nowMs) => nowMs - atMs > 250 ? 0.0 : level;

        /// <summary>voice.gd:552-555 _place: the 3D voice's gain at distance d (full to Near, 0 at the range, a 1.6 curve).</summary>
        public static double Gain(double d, double range)
        {
            double x = 1.0 - (d - Near) / (range - Near);
            return Math.Pow(x < 0 ? 0 : x > 1 ? 1 : x, 1.6);
        }

        /// <summary>Godot's linear_to_db.</summary>
        public static double LinearToDb(double v) => Math.Log(v) * 8.6858896380650365530225783783321;

        /// <summary>voice.gd:608-619 _fx_poll's table: per player (in order) [effect, boost] when either is set; an explicit
        /// effect wins over the mode's voice_fx; a name not in Effects counts as none.</summary>
        public static GdDict<int, (string Fx, double Boost)> FxTable(IEnumerable<int> players, IReadOnlyDictionary<int, string> explicitFx,
            IReadOnlyDictionary<int, double> boosts, Func<int, string>? modeFx)
        {
            var st = new GdDict<int, (string, double)>();
            foreach (int pid in players)
            {
                string f = explicitFx.TryGetValue(pid, out var e) ? e : "";
                if (f == "" && modeFx != null)
                {
                    f = modeFx(pid) ?? "";
                    if (Array.IndexOf(Effects, f) < 0)
                        f = "";
                }
                double b = boosts.TryGetValue(pid, out var bb) ? bb : 0.0;
                if (f != "" || b > 0.0)
                    st[pid] = (f, b);
            }
            return st;
        }

        /// <summary>Two tables the same (_fx_poll sends only on a change).</summary>
        public static bool SameTable(GdDict<int, (string Fx, double Boost)> a, GdDict<int, (string Fx, double Boost)> b)
        {
            if (a.Count != b.Count)
                return false;
            foreach (var k in a.Keys())
                if (!b.TryGetValue(k, out var v) || v != a[k])
                    return false;
            return true;
        }

        /// <summary>voice.gd:413-420 the open-mic gate: a frame louder than the threshold (dB) holds the mic open 0.4 s;
        /// each 40 ms frame uses some of it.</summary>
        public static bool OpenMic(ref double hold, double rms, double thresholdDb)
        {
            if (LinearToDb(Math.Max(rms, 0.00001)) > thresholdDb)
                hold = 0.4;
            hold -= (double)VoiceCodec.Frame / VoiceCodec.Rate;
            return hold > 0.0;
        }

        /// <summary>voice.gd:394-404 _wobble: the drunk / wasted pitch at time t (s).</summary>
        public static double WobblePitch(string fx, double t)
        {
            var (lo, hi) = Wobble[fx];
            double n = 0.5 + 0.3 * Math.Sin(t * 0.73) + 0.2 * Math.Sin(t * 1.91 + 1.3);
            n = n < 0 ? 0 : n > 1 ? 1 : n;
            return lo + (hi - lo) * n;
        }

        /// <summary>voice.gd:663-680 _bob_tick: the smoothed loudness (envelope) and the character's height offset.</summary>
        public static double BobEnvelope(double prev, double level, double dt)
        {
            double target = Math.Clamp(level * 5.0, 0.0, 1.0);
            return prev + (target - prev) * (1.0 - Math.Exp(-14.0 * dt));
        }

        public static double BobOffset(double env, long nowMs, int pid) =>
            env < 0.002 ? 0.0 : env * 0.07 * (0.55 + 0.45 * Math.Sin(nowMs * 0.022 + pid));
    }

    /// <summary>voice.gd:440-449 _s_frame's cap: at most MaxFpsIn frames a second from one peer.</summary>
    public sealed class VoiceInRate
    {
        readonly Dictionary<int, (long Sec, int N)> _in = new Dictionary<int, (long, int)>();

        public bool Allow(int pid, long nowMs)
        {
            long sec = nowMs / 1000;
            int n = _in.TryGetValue(pid, out var v) && v.Sec == sec ? v.N : 0;
            n += 1;
            _in[pid] = (sec, n);
            return n <= VoiceRules.MaxFpsIn;
        }
    }

    /// <summary>
    /// voice.gd Out (an AudioStreamGenerator per speaker) as a queue the engine's audio thread reads: holds the start
    /// of a talk spurt until JitterFrames frames (or 0.12 s) are in, then plays; drops a frame when more than
    /// MaxBuffered seconds are already queued; holds at most 0.5 s. Thread-safe (Push / Tick on the game thread,
    /// Read on the audio thread).
    /// </summary>
    public sealed class VoicePlayout
    {
        public const int Cap = (int)(VoiceCodec.Rate * 0.5);
        readonly Queue<float> _q = new Queue<float>();
        readonly List<float[]> _hold = new List<float[]>();
        double _holdSince;
        readonly object _lock = new object();
        public int Dropped;

        public int Buffered
        {
            get { lock (_lock) return _q.Count; }
        }

        public bool Holding
        {
            get { lock (_lock) return _hold.Count > 0; }
        }

        /// <summary>Out.push: one decoded frame at time `now` (s).</summary>
        public void Push(float[] pcm, double now)
        {
            lock (_lock)
            {
                int buffered = _q.Count;
                if (_hold.Count > 0 || buffered < 64)
                {
                    if (_hold.Count == 0)
                        _holdSince = now;   // a talk spurt starts: wait for a little cushion first
                    _hold.Add(pcm);
                    if (_hold.Count >= VoiceRules.JitterFrames)
                        Flush();
                    return;
                }
                if (buffered > (int)(VoiceRules.MaxBuffered * VoiceCodec.Rate))
                {
                    Dropped++;
                    return;   // too far behind: skip a frame
                }
                if (buffered + pcm.Length <= Cap)
                    foreach (var s in pcm) _q.Enqueue(s);
            }
        }

        /// <summary>Out.tick: a held start plays after 0.12 s even without a second frame.</summary>
        public void Tick(double now)
        {
            lock (_lock)
                if (_hold.Count > 0 && now - _holdSince > 0.12)
                    Flush();
        }

        void Flush()
        {
            foreach (var f in _hold)
                if (_q.Count + f.Length <= Cap)
                    foreach (var s in f) _q.Enqueue(s);
            _hold.Clear();
        }

        /// <summary>The audio thread: the next n samples (silence when empty). Returns how many were real.</summary>
        public int Read(float[] dst, int n)
        {
            lock (_lock)
            {
                int k = 0;
                for (; k < n && _q.Count > 0; k++)
                    dst[k] = _q.Dequeue();
                for (int i = k; i < n; i++)
                    dst[i] = 0f;
                return k;
            }
        }
    }
}
