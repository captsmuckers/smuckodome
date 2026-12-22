using System;
using SmuckoDome.Core.Kart;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Where Ghoul Manor's hazards are at race time t (port-only): pure functions of the clock like <see cref="KaboomMotion"/>, whose
    /// cycle times these use. Each is all the way out for exactly its active time, and comes and goes outside it.
    /// </summary>
    public static class ManorMotion
    {
        public static double Smooth(double a, double b, double x)
        {
            x = Math.Clamp((x - a) / (b - a), 0.0, 1.0);
            return x * x * (3.0 - 2.0 * x);
        }

        /// <summary>How far out it is, 0 (away) .. 1 (all there, the whole active time): the last `rise` s of the warning, `sink` s after.</summary>
        public static double Out(KartHazard h, double t, double rise, double sink)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0)
                return 0.0;
            if (c < h.Warn)
                return Smooth(h.Warn - rise, h.Warn, c);
            double a = c - h.Warn - h.On;
            return a <= 0.0 ? 1.0 : 1.0 - Smooth(0.0, sink, a);
        }

        /// <summary>How far its warning has got, 0..1; 0 outside it.</summary>
        public static double Warned(KartHazard h, double t)
        {
            var (s, u) = h.At(t);
            return s == KartHazardState.Warn ? u : 0.0;
        }

        /// <summary>The chandelier's height off the floor: high, shaking in the warning, on the floor while active, winched up.</summary>
        public static double ChandelierY(KartHazard h, double t, double high)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0)
                return high;
            if (c < h.Warn)
            {
                const double Fall = 0.45;
                double f = Math.Clamp((c - (h.Warn - Fall)) / Fall, 0.0, 1.0);
                return high + (0.5 - high) * f * f + (f > 0.0 ? 0.0 : 0.12 * Math.Sin(c * 34.0) * c / h.Warn);
            }
            double a = c - h.Warn - h.On;
            return a <= 0.0 ? 0.5 : 0.5 + (high - 0.5) * Smooth(0.0, Math.Max(0.5, h.Period - h.Warn - h.On - 0.2), a);
        }

        /// <summary>Something that crosses (a ghost, the coffin, the cart): on its hazard's own line and speed, from `lead` s before
        /// it's active to `trail` s after. Fade: 0..1, all there while active.</summary>
        public static bool Crossing(KartHazard h, double t, double lead, double trail, out Vec2 at, out double fade)
        {
            at = h.A;
            fade = 0.0;
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0 || c < h.Warn - lead || c > h.Warn + h.On + trail)
                return false;
            double u = (c - h.Warn) / h.On;
            at = h.A + (h.B - h.A) * (float)u;
            fade = Out(h, t, lead, trail);
            return true;
        }

        /// <summary>The witching hour, 0..1: rising through its warning, full while it's on, gone 1.5 s after.</summary>
        public static double Witching(KartHazard? e, double t) => e == null ? 0.0 : Out(e, t, e.Warn, 1.5);
    }
}
