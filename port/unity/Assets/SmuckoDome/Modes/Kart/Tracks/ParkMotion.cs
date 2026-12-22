using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Where Stampede Valley's animals are at race time t (port-only): pure functions of the clock, like <see cref="ManorMotion"/>.
    /// While a hazard is active each is exactly on its shape; before and after it comes from and goes to somewhere off the road.
    /// </summary>
    public static class ParkMotion
    {
        /// <summary>The stampede, 0..1: up through the shaking, full while it's on, gone 2.5 s after.</summary>
        public static double Herd(KartHazard? e, double t) => e == null ? 0.0 : ManorMotion.Out(e, t, e.Warn, 2.5);

        /// <summary>A bison starts its run this long before it's on its hazard's line, and runs on this long after.</summary>
        public const double RunIn = 1.3, RunOut = 1.7;

        /// <summary>A bison of the stampede: metres along its line from A (negative before it), how hard it runs 0..1, how much of it
        /// there is (it's gone into the trees for a while, then back on its grass behind A).</summary>
        public static void Bison(KartHazard h, double t, out double along, out double run, out double there)
        {
            double len = Vec2.Distance(h.A, h.B), v = len / h.On, home = -v * RunIn, c = KaboomMotion.Into(h, t);
            along = home;
            run = 0.0;
            there = 1.0;
            if (c < 0.0 || c < h.Warn - RunIn)
                return;
            double a = c - h.Warn;
            if (a < h.On + RunOut)
            {
                along = a * v;
                run = 1.0;
                there = 1.0 - ManorMotion.Smooth(h.On + RunOut - 0.35, h.On + RunOut, a);
                return;
            }
            const double Away = 7.0, Walk = 3.0;   // (and it wanders back out of the trees to its grass)
            double b = a - h.On - RunOut - Away;
            there = ManorMotion.Smooth(0.0, 0.5, b);
            along = home - 5.0 * (1.0 - ManorMotion.Smooth(0.0, Walk, b));
            run = b > 0.0 && b < Walk ? 0.3 : 0.0;
        }

        /// <summary>The log: 0 on its hazard's line; before it, it drops in from the high side (1 = its pile, up beside the road), after it
        /// it rolls off the low side (to -1).</summary>
        public static double LogOff(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < h.Warn)
                return c < 0.0 ? 1.0 : 1.0 - ManorMotion.Smooth(h.Warn - 0.8, h.Warn, c);
            double a = c - h.Warn - h.On;
            return a <= 0.0 ? 0.0 : a < 1.0 ? -ManorMotion.Smooth(0.0, 1.0, a) : 1.0;
        }

        /// <summary>A pine cone's height over its spot: up in its tree (high), down at the end of the warning, there while active, then
        /// it sinks away; there: how much of it is to be seen.</summary>
        public static double ConeY(KartHazard h, double t, double high, out double there)
        {
            const double Fall = 0.7;
            double c = KaboomMotion.Into(h, t);
            there = 1.0;
            if (c < 0.0)
                return high;
            if (c < h.Warn)
            {
                double f = Math.Clamp((c - h.Warn + Fall) / Fall, 0.0, 1.0);
                return high * (1.0 - f * f);
            }
            double a = c - h.Warn - h.On;
            if (a <= 0.0)
                return 0.0;
            there = a < 0.6 ? 1.0 - ManorMotion.Smooth(0.0, 0.6, a) : ManorMotion.Smooth(1.0, 2.0, a);
            return a < 0.8 ? 0.0 : high;
        }

        /// <summary>One of the herd packed on the trail, going round and round it: along (-1..1 of the box) and across (-1..1), f = how
        /// far round (0..1).</summary>
        public static (double Along, double Across, double Way) Ring(double f)
        {
            f = GdMath.FPosMod(f, 1.0);
            // (up one side, round the end, down the other)
            const double Side = 0.4, Turn = 0.1;
            if (f < Side)
                return (-0.8 + 1.6 * f / Side, 0.5, 0.0);
            if (f < Side + Turn)
            {
                double a = Math.PI * (f - Side) / Turn;
                return (0.8 + 0.1 * Math.Sin(a), 0.5 * Math.Cos(a), a);
            }
            if (f < 2.0 * Side + Turn)
                return (0.8 - 1.6 * (f - Side - Turn) / Side, -0.5, Math.PI);
            double b = Math.PI * (f - 2.0 * Side - Turn) / Turn;
            return (-0.8 - 0.1 * Math.Sin(b), -0.5 * Math.Cos(b), Math.PI + b);
        }
    }
}
