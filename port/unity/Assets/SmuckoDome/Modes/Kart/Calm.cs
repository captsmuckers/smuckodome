using System;
using System.Runtime.CompilerServices;
using SmuckoDome.Core.Kart;
using SmuckoDome.Modes.Kart.Tracks;
using UnityEngine;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// With "Reduce flashing" on, nothing in this mode blinks. No light, colour, see-through-ness or size may be
    /// switched or swell quickly: at most one change in two seconds, over half a second or more. What a view wants goes through here and is
    /// followed no faster than that. A warning comes up once and stays on till it's over. (Tests/PlayMode/KartCalmTests.cs reads the sources.)
    /// </summary>
    public static class Calm
    {
        /// <summary>Settings > "Reduce flashing". Off (as it comes): everything as lively as it was made. On: what this class says above. Both looks stand side by side
        /// wherever they differ: Calm.On ? calm : lively. "LARGE" marks those over the usual line for photosensitive people (more than three flashes a second over a large or
        /// bright part of the picture): the ones to think of before a public release.</summary>
        public static bool On => Force ?? SmuckoDome.Game.Feel.Flashing.Reduced;

        /// <summary>(tests, films) this look, whatever the setting says.</summary>
        public static bool? Force;

        /// <summary>From dark to as bright as it gets, at the quickest (s).</summary>
        public const float Fade = 0.5f;

        /// <summary>(tests) the clock the fades run on.</summary>
        public static Func<float> Clock = () => Time.time;

        sealed class State { public Vector4 Now; public float Peak, At; }

        sealed class Follower
        {
            readonly ConditionalWeakTable<object, State> _all = new ConditionalWeakTable<object, State>();

            static float Most(Vector4 v) => Mathf.Max(Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y)), Mathf.Max(Mathf.Abs(v.z), Mathf.Abs(v.w)));

            public Vector4 Now(object who) => _all.TryGetValue(who, out var s) ? s.Now : Vector4.zero;

            /// <summary>who's value now on its way to want. dark: new, or not seen for a while, it starts from nothing.</summary>
            public Vector4 Step(object who, Vector4 want, bool dark, float peak = 0f)
            {
                if (!On)
                    return want;
                float t = Clock();
                if (!_all.TryGetValue(who, out var s))
                {
                    _all.Add(who, s = new State { Now = dark ? Vector4.zero : want, Peak = Mathf.Max(peak, Most(want)), At = t });
                    return s.Now;
                }
                float dt = t - s.At;
                s.At = t;
                s.Peak = Mathf.Max(s.Peak, Most(want));
                if (dt < 0f || dt > Fade)
                    return s.Now = dark ? Vector4.zero : want;
                var d = want - s.Now;
                float m = Most(d), most = s.Peak * dt / Fade;
                return s.Now = m <= most ? want : s.Now + d * (most / m);
            }
        }

        static readonly Follower _colors = new Follower(), _levels = new Follower(), _lights = new Follower(), _puffs = new Follower();

        static float Smooth(double x)
        {
            float k = Mathf.Clamp01((float)x);
            return k * k * (3f - 2f * k);
        }

        /// <summary>The colour (or glow) who shows now, on its way to want.</summary>
        public static Color Glow(object who, Color want, bool dark = false) => _colors.Step(who, want, dark);

        /// <summary>A strength 0..1 (or so) on its way to want.</summary>
        public static float Level(object who, float want, bool dark = true) => _levels.Step(who, new Vector4(want, 0f), dark, 1f).x;

        /// <summary>Was it on within the last two seconds? A light that's wanted on and off in quick turns (a boost after a boost) just stays on.</summary>
        public static bool Held(object who, bool on, float hold = 2.2f)
        {
            if (!On)
                return on;
            float t = Clock();
            if (!_held.TryGetValue(who, out var s))
                _held.Add(who, s = new State { At = -99f });
            if (on)
                s.At = t;
            return on || t >= s.At && t - s.At < hold;
        }

        static readonly ConditionalWeakTable<object, State> _held = new ConditionalWeakTable<object, State>();

        /// <summary>A puff's thickness on its way to want; what it is now.</summary>
        public static float Puff(Renderer r, float want) => _puffs.Step(r, new Vector4(want, 0f), true, 1f).x;
        public static float PuffNow(Renderer r) => On ? _puffs.Now(r).x : 1f;

        /// <summary>A lamp that comes and goes. at: where it belongs while it's on (it goes out where it was).</summary>
        public static void Light(Light? l, float power, Vector3? at = null)
        {
            if (l == null)
                return;
            float now = _lights.Step(l, new Vector4(Mathf.Max(0f, power), 0f), true).x;
            bool on = now > 0.02f;
            if (l.enabled != on)
                l.enabled = on;
            if (power > 0.02f && at is Vector3 p)
                l.transform.localPosition = p;
            l.intensity = now;
        }

        /// <summary>A hazard's mark on the road: up as its warning starts, steady, a little stronger while it hits, out softly after. 0..1.</summary>
        public static float Mark(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t), over = c - (h.Warn + h.On);
            if (c < 0.0)
                return 0f;
            if (!On)
            {   // (lively: it beats, brighter and faster to the moment it hits)
                var (st, u) = h.At(t);
                return st == KartHazardState.Active ? 1f : st == KartHazardState.Warn ? (0.4f + 0.6f * (float)u) * (0.7f + 0.3f * Mathf.Sin((float)(u * u) * 40f)) : 0f;
            }
            // (one that stays in its place and comes round again soon never goes out in between: it stands there faintly, so each round changes it gently)
            float idle = h.Spots == null && h.A == h.B && h.Period - h.Warn - h.On < 4.0 ? 0.3f : 0f;
            if (h.Cycle(t) == 0 && c < h.Warn)
                idle = 0f;
            return Mathf.Max(idle, Now(h, c, over));
        }

        static float Now(KartHazard h, double c, double over)
        {
            float up = Smooth(c / Fade) * (0.85f + 0.15f * Smooth((c - h.Warn) / Fade));
            return over <= 0.0 ? up : up * (1f - Smooth(over / Fade));
        }

        /// <summary>From its warning's colour (0) to its hit's (1).</summary>
        public static float Hit(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t);
            if (!On)
                return h.At(t).S == KartHazardState.Active ? 1f : 0f;
            return c < 0.0 ? 0f : Smooth((c - h.Warn) / Fade) * (1f - Smooth((c - h.Warn - h.On) / Fade));
        }

        /// <summary>A bang's light, age s after it: a swell and away, no flash. 0..1.</summary>
        public static float Swell(float age, float rise = 0.5f, float fall = 1f) => age <= 0f ? 0f : Smooth(age / rise) * (1f - Smooth((age - rise) / fall));
    }
}
