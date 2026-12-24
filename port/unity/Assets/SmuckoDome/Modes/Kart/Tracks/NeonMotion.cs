using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Where everything that moves in NEON CITY is at race time t: the looks of Core's timed hazards as pure functions of the clock.
    /// While a hazard is active its look is on its shape and on the ground; it comes and goes outside that.</summary>
    public static class NeonMotion
    {
        static double Smooth(double a, double b, double x) => ManorMotion.Smooth(a, b, x);

        /// <summary>The dragon's head: along the hazard's way at Low while it's active, up at High the rest, going back the way it came.</summary>
        public const double DragonLow = 1.35, DragonHigh = 12.0;
        public static (Vec2 P, double Y) Dragon(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t), f = ManorMotion.Out(h, t, 1.2, 1.3);
            Vec2 p;
            if (c < 0.0)
                p = h.A;
            else if (h.At(t).S == KartHazardState.Active)
                p = h.Pos(t);
            else
            {
                double back = c < h.Warn ? h.Period - h.Warn - h.On + c : c - h.Warn - h.On;   // (one long way back, over the end of the cycle)
                p = t < h.Phase + h.Warn ? h.A : h.B.Lerp(h.A, Smooth(0.6, h.Period - h.On - 1.0, back));
            }
            return (p, DragonLow + (DragonHigh - DragonLow) * (1.0 - f));
        }

        /// <summary>The dancer's foot (0 her right on the road's right, 1 the other): where, how high its sole is. Down exactly while its light is slippery.</summary>
        public static (Vec2 P, double Y) Foot(KartHazard h, double t, int foot)
        {
            int n = h.Spots!.Length, k = h.Cycle(t);
            bool mine = k % 2 == foot;
            // where it stood last, where it's going next
            int next = mine ? k : k + 1, last = next - 2;
            Vec2 to = h.Spots[next % n], from = h.Spots[((last % n) + n) % n];
            if (!mine)
            {   // (on its way through the other's turn)
                double u = Smooth(0.0, h.Period, KaboomMotion.Into(h, t));
                return (from.Lerp(to, u), 4.6 + 1.2 * Math.Sin(Math.PI * u));
            }
            double f = ManorMotion.Out(h, t, 0.7, 0.5);
            return (to, 4.6 * (1.0 - f));
        }

        /// <summary>The roulette ball: thrown from the middle of the wheel out to the rim in the warning, round the road, and back into the wheel.</summary>
        public static (Vec2 P, double Y) Ball(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0)
                return (h.Hub, 5.0);
            if (c < h.Warn)
            {
                double u = Smooth(0.3, h.Warn, c);
                return (h.Hub.Lerp(h.A, u), h.R + (1.0 - u) * 4.0 + 5.0 * u * (1.0 - u) * 2.0);
            }
            double a = c - h.Warn;
            if (a < h.On)
                return (h.Pos(t), h.R);
            double v = Smooth(0.0, h.Period - h.Warn - h.On, a - h.On);
            var end = h.Pos(t - (a - h.On) - 1e-6);
            return (end.Lerp(h.Hub, v), h.R + 3.5 * v + 14.0 * v * (1.0 - v));
        }

        /// <summary>A pixel creature: a hop to its next spot in the warning, sitting on it while it hurts.</summary>
        public static (Vec2 P, double Y) Hopper(KartHazard h, double t)
        {
            int n = h.Spots!.Length, k = h.Cycle(t);
            var (s, u) = h.At(t);
            if (s != KartHazardState.Warn)
                return (h.Spots[k % n], 0.0);
            return (h.Spots[(k + n - 1) % n].Lerp(h.Spots[k % n], u), 1.6 * 4.0 * u * (1.0 - u));
        }

        /// <summary>A sign off a wall: how high it still is (Fall s of falling at the warning's end), 0 while it lies there.</summary>
        public const double Fall = 0.55, SignHigh = 15.0;
        public static double SignY(KartHazard h, double t)
        {
            double to = KaboomMotion.ToHit(h, t);
            if (to <= 0.0)
                return 0.0;
            double u = Math.Clamp(1.0 - to / Fall, 0.0, 1.0);
            return SignHigh * (1.0 - u * u);
        }

        /// <summary>LARGE. The town's lights in a power surge: 1 as ever; stuttering in the warning, too bright while it's on, and for the last second (Dark) nearly out. Calm:
        /// swelling through the warning, a little too bright, down to half for the last second, and back; each change takes a second, two seconds apart.</summary>
        public const double Dark = 1.0;
        public static double Power(KartHazard? e, double t)
        {
            if (e == null)
                return 1.0;
            double c = KaboomMotion.Into(e, t);
            if (c < 0.0)
                return 1.0;
            if (c < e.Warn)
            {
                double k = c / e.Warn;   // (lively: stutters that come closer together)
                return Calm.On ? 1.0 + 0.25 * Smooth(0.0, e.Warn, c) : Math.Sin(c * c * 9.0) > 0.75 - 0.5 * k ? 0.45 : 1.0 + 0.3 * k;
            }
            double a = c - e.Warn;
            if (a < e.On)
                return Calm.On ? 1.25 - 0.75 * Smooth(e.On - 2.0 * Dark, e.On - Dark, a) : a < e.On - Dark ? 1.6 + 0.15 * Math.Sin(a * 31.0) * Math.Sin(a * 5.0) : 0.05;
            return Calm.On ? 0.5 + 0.5 * Smooth(0.0, 1.0, a - e.On) : 0.05 + 0.95 * Smooth(0.0, 0.5, a - e.On);
        }
    }
}
