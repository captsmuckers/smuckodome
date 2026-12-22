using System;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Where Jungle Ruins' creatures and traps are at race time t (port-only): pure functions of the clock, like <see cref="ManorMotion"/>.
    /// While a hazard is active each is exactly on its shape; before and after it comes from and goes to somewhere off the road.
    /// </summary>
    public static class JungleMotion
    {
        /// <summary>A snake's strike: Rear 0..1 (up and back through the warning), Low 0..1 (1 = down on its hazard's line, the whole
        /// active time), Gape 0..1 (how wide its mouth is).</summary>
        public static (double Rear, double Low, double Gape) Strike(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0)
                return (0.0, 0.0, 0.0);
            const double Drop = 0.22;
            if (c < h.Warn)
                return (ManorMotion.Smooth(0.0, h.Warn * 0.6, c), ManorMotion.Smooth(h.Warn - Drop, h.Warn, c), 0.25 + 0.75 * ManorMotion.Smooth(h.Warn * 0.5, h.Warn, c) - 0.25 * (1.0 - ManorMotion.Smooth(0.0, 0.4, c)));
            double a = (c - h.Warn) / h.On, b = c - h.Warn - h.On;
            if (a <= 1.0)
                return (1.0 - ManorMotion.Smooth(KartHazard.StrikeHold, 1.0, a), 1.0, a < KartHazard.StrikeOut ? 1.0 : 1.0 - 0.85 * ManorMotion.Smooth(KartHazard.StrikeOut, KartHazard.StrikeOut + 0.12, a));
            return (0.0, 1.0 - ManorMotion.Smooth(0.0, 1.1, b), 0.15 * (1.0 - ManorMotion.Smooth(0.0, 0.8, b)));
        }

        /// <summary>A stone let go from its place `high` up, exactly down while its hazard is on, then hauled up again. Shake: 0..1.</summary>
        public static double BlockY(KartHazard h, double t, double high, out double shake)
        {
            const double Fall = 0.32;
            double c = KaboomMotion.Into(h, t);
            shake = 0.0;
            if (c < 0.0)
                return high;
            if (c < h.Warn)
            {
                double f = Math.Clamp((c - h.Warn + Fall) / Fall, 0.0, 1.0);
                shake = f > 0.0 ? 0.0 : c / h.Warn;
                return high * (1.0 - f * f);
            }
            double a = c - h.Warn - h.On;
            return a <= 0.0 ? 0.0 : high * ManorMotion.Smooth(0.0, Math.Max(0.5, h.Period - h.Warn - h.On - 0.3), a);
        }
    }
}
