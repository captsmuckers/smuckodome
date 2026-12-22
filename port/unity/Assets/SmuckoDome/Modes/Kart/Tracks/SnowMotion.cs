using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Frostbite Pass' moving things as sums of the race clock alone (every screen the same; tested against Core's hazards).</summary>
    public static class SnowMotion
    {
        /// <summary>How long before the sirens the avalanche breaks off up the mountain, and before it hits that it's at the ridge.</summary>
        public const double Lead = 5.0, AtRidge = 1.6;

        /// <summary>Seconds from the avalanche's hit: negative while it's still coming, -999 before the first one breaks off.</summary>
        public static double Slide(KartHazard e, double t)
            => t < e.Phase - Lead ? -999.0 : GdMath.FPosMod(t - e.Phase + Lead, e.Period) - Lead - e.Warn;

        /// <summary>How far its front has got: 0..1 down the mountain to the ridge, 1..2 down the bobsleigh run (2 the moment it hits).</summary>
        public static double Front(KartHazard e, double t)
        {
            double r = Slide(e, t), a = -Lead - e.Warn;
            if (r < a)
                return 0.0;
            if (r < -AtRidge)
            {
                double u = (r - a) / (-AtRidge - a);
                return u * (0.55 + 0.45 * u);   // (it gathers speed)
            }
            return Math.Min(2.0, 1.0 + (r + AtRidge) / AtRidge);
        }

        /// <summary>The whiteout, 0..1: a second or two as it goes by.</summary>
        public static double White(KartHazard e, double t)
        {
            double r = Slide(e, t);
            return ManorMotion.Smooth(-1.0, 0.3, r) * (1.0 - ManorMotion.Smooth(1.6, 4.5, r));
        }

        /// <summary>A cabin on its cable: where, how high it still hangs over its line, and how far it swings (degrees, + toward B).
        /// Docked beside the road, let down in the warning, on its hazard's line the whole active time, hauled off again.</summary>
        public static (Vec2 At, double Up, double Tilt) Cabin(KartHazard h, double t)
        {
            double f = ManorMotion.Out(h, t, h.Warn * 0.85, 1.6), c = KaboomMotion.Into(h, t) - h.Warn;
            var dock = h.A + Vec2.Normalize(h.A - h.B) * 3.4f;
            double tilt = c >= 0.0 && c <= h.On ? 13.0 * Math.Cos(2.0 * Math.PI * c / h.On) : c > h.On ? 13.0 * Math.Exp(-(c - h.On) * 1.1) * Math.Cos((c - h.On) * 2.6) : 13.0 * f * f * f;
            return (Vec2.Lerp(dock, h.Pos(t), (float)f), 2.6 * (1.0 - f), tilt);
        }

        /// <summary>A roof's load of snow: X 0..1 from the eave to its spot, Up the height over it as a part of the eave's (1 = still up there),
        /// Heap 0..1 how much of it lies on the road (1 the whole active time).</summary>
        public static (double X, double Up, double Heap) Roof(KartHazard h, double t)
        {
            const double Fall = 0.5;
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0 || c < h.Warn - Fall)
                return (0.0, 1.0, 0.0);
            if (c < h.Warn)
            {
                double f = (c - h.Warn + Fall) / Fall;
                return (f, 1.0 - f * f, 1.0);
            }
            return (1.0, 0.0, 1.0 - ManorMotion.Smooth(0.0, 1.6, c - h.Warn - h.On));
        }

        /// <summary>An avalanche's tongue: how high its snow stands (0..1): it comes over the edge in the last of the warning, is whole while it
        /// shoots out, settles as it draws back, melts.</summary>
        public static double Tongue(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t), a = (c - h.Warn) / h.On;
            return a < 0.0 ? ManorMotion.Out(h, t, 0.45, 1.5) : (1.0 - 0.55 * ManorMotion.Smooth(KartHazard.StrikeHold, 1.0, a)) * ManorMotion.Out(h, t, 0.45, 1.5);
        }
    }
}
