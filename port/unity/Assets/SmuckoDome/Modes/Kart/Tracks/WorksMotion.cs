using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Where the machines of Boom &amp; Sons are at race time t (port-only): pure functions of the clock, like <see cref="ManorMotion"/>. While a
    /// hazard is active each is exactly on its shape; before and after it comes from and goes to somewhere out of the karts' way.
    /// </summary>
    public static class WorksMotion
    {
        /// <summary>The meltdown, 0..1: the alarm is on from its first moment, full while the steel runs, gone 2 s after.</summary>
        public static double Melt(KartHazard? e, double t) => e == null ? 0.0 : ManorMotion.Out(e, t, e.Warn, 2.0);

        /// <summary>The klaxon and the red lamps, 0..1: at once with the warning.</summary>
        public static double Alarm(KartHazard? e, double t)
        {
            if (e == null)
                return 0.0;
            double c = KaboomMotion.Into(e, t);
            return c < 0.0 ? 0.0 : ManorMotion.Smooth(0.0, 0.35, c) * (1.0 - ManorMotion.Smooth(e.Warn + e.On, e.Warn + e.On + 2.0, c));
        }

        /// <summary>How fast a belt's plates run (m/s), and how gently they start.</summary>
        public const double BeltV = 6.0, BeltEase = 0.5;

        /// <summary>How far a belt's plates have moved along the road by t (metres, the race's way +): still while Core's belt stands still,
        /// then off the way Core says. Back where it began after every whole period.</summary>
        public static double Belt(KartBelt b, double t)
        {
            double half = b.Period * 0.5, u = GdMath.FPosMod(t, b.Period), v = GdMath.FPosMod(u, half) - b.Stop;
            // (eases in; it's stopped dead by its stop, eased out over its last moments)
            double Run(double x)
            {
                double full = half - b.Stop;
                x = Math.Clamp(x, 0.0, full);
                double o = x < BeltEase ? x * x / (2.0 * BeltEase) : x - BeltEase * 0.5;
                double tail = x - (full - BeltEase);
                return tail > 0.0 ? o - tail * tail / (2.0 * BeltEase) : o;
            }
            double way = b.First ? 1.0 : -1.0, whole = Run(half);
            return BeltV * way * (u < half ? Run(v) : whole - Run(v));
        }

        /// <summary>A press's ram, 0 (on the road, its whole bite) .. 1 (up in its frame).</summary>
        public const double RamFall = 0.16, RamRise = 1.1;

        public static double Ram(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0)
                return 1.0;
            if (c < h.Warn)
            {
                double f = Math.Clamp((c - h.Warn + RamFall) / RamFall, 0.0, 1.0);
                // (it settles a hand's breadth on its pawls first: something's coming)
                return 1.0 - 0.06 * ManorMotion.Smooth(0.0, 0.25, c) - 0.94 * f * f;
            }
            double a = c - h.Warn - h.On;
            return a <= 0.0 ? 0.0 : ManorMotion.Smooth(0.0, RamRise, a);
        }

        /// <summary>How high a robot's arm is folded, 1 (over the karts' heads) .. 0 (across the road at a kart's height, the whole active time).</summary>
        public static double Folded(KartHazard h, double t) => 1.0 - ManorMotion.Out(h, t, h.Warn * 0.7, 0.8);

        /// <summary>A shell from the gun at `gun`, gunY up: in the air for the last <see cref="Flight"/> s of the warning, on its spot as that ends.</summary>
        public const double Flight = 1.15, Apex = 30.0;

        public static bool Shell(KartHazard h, double t, Vec2 gun, double gunY, out Vec2 at, out double y, out double u)
        {
            at = h.Pos(t);
            y = 0.0;
            double c = KaboomMotion.Into(h, t);
            u = (c - h.Warn + Flight) / Flight;
            if (c < 0.0 || u < 0.0 || c >= h.Warn)
                return false;
            at = Vec2.Lerp(gun, at, (float)u);
            y = gunY * (1.0 - u) + 4.0 * Apex * u * (1.0 - u);
            return true;
        }

        /// <summary>A loose rocket: spitting on its spot through the warning (it slid there from `side` off the road in the first of it), down its
        /// line while active, then up and away. False: not there. Up: metres off the road; off: metres to the side still to go.</summary>
        public const double RocketSlide = 1.1, RocketGone = 1.4;

        public static bool Rocket(KartHazard h, double t, out double along, out double off, out double up)
        {
            along = off = up = 0.0;
            double c = KaboomMotion.Into(h, t), len = Vec2.Distance(h.A, h.B);
            if (c < 0.0 || c > h.Warn + h.On + RocketGone)
                return false;
            if (c < h.Warn)
            {
                off = 1.0 - ManorMotion.Smooth(0.0, RocketSlide, c);
                return true;
            }
            double a = c - h.Warn;
            along = len * a / h.On;
            up = a < h.On ? 0.0 : 26.0 * (a - h.On) * (a - h.On);
            return true;
        }

        /// <summary>The tipper: on its hazard's line and speed while active, out of the yard before it, up over the heap after it. Along: metres past A.</summary>
        public const double TipLead = 1.5, TipTrail = 1.6;

        public static bool Tipper(KartHazard h, double t, out double along)
        {
            along = 0.0;
            double c = KaboomMotion.Into(h, t);
            if (c < h.Warn - TipLead || c > h.Warn + h.On + TipTrail)
                return false;
            along = (c - h.Warn) / h.On * Vec2.Distance(h.A, h.B);
            return true;
        }

        /// <summary>The sweeper's way round (degrees from its A, clockwise) and its height over the road there is the view's own.</summary>
        public static double Sweep(KartHazard h, double t)
        {
            var (s, u) = h.At(t);
            return s == KartHazardState.Active ? h.Turn * u : 0.0;
        }

        /// <summary>Round and round (0..1) every `secs`.</summary>
        public static float Round(double t, double secs, double from = 0.0) => (float)GdMath.FPosMod(t / secs + from, 1.0);
    }
}
