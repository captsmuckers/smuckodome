using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Where the rides of Sunny Boardwalk are at race time t (port-only): pure functions of the clock, like <see cref="WorksMotion"/>. While a hazard
    /// is active each is exactly on its shape; before and after it comes from and goes to somewhere out of the karts' way.
    /// </summary>
    public static class BeachMotion
    {
        // ------------------------------------------------------------------ the big wheel

        /// <summary>Seconds of the bolts' warning it shakes on its stand before it jumps; how long its last roll into the sea takes; when it comes up
        /// out of the water at its stand again and how long that takes (from the event's start, s).</summary>
        public const double Shake = 0.9, Drown = 4.2, Rise = 20.0, RiseFor = 9.0;
        /// <summary>Its rim's lowest point over the boards while it stands on its legs; how fast it rolls.</summary>
        public const double StandY = 3.0, WheelV = 10.3;

        public struct WheelAt
        {
            /// <summary>Its rim's lowest point (x, z; y over the boards), which way it rolls, how far it has rolled (m), how far it leans to the right (deg).</summary>
            public Vec2 P, D;
            public double Y, Rolled, Lean;
            public bool There, Loose;
        }

        /// <summary>The way it faces on its stand: it leaves westwards.</summary>
        public static readonly Vec2 StandD = Vec2.Normalize(new Vec2(-1f, 0.12f));

        public static WheelAt Wheel(BeachTrack t, double time)
        {
            var o = new WheelAt { P = BeachTrack.BigWheel, D = StandD, Y = StandY, There = true };
            KartHazard e = t.Erupt!, a = Leg(t, 0), z = Leg(t, 2);
            double c = KaboomMotion.Into(e, time);
            if (c < 0.0 || c >= Rise + RiseFor)
            {
                o.Rolled = 0.0;
                return o;
            }
            Vec2 from = BeachTrack.BigWheel, d0 = Vec2.Normalize(a.B - a.A);
            double jump = e.Warn - Shake;
            if (c < Shake)
                return o;
            if (c < e.Warn)
            {   // off its legs, down into the sea and up over the pier's rail, turning up the pier as it goes
                double len = JumpLen(from, a.A, d0), v1 = WheelV * jump, u = (c - Shake) / jump, w = (v1 - 2.0 * len) * u * u * u + (3.0 * len - v1) * u * u;
                double f = w / len;
                o.P = Curve(from, a.A, d0, f);
                o.D = Vec2.Normalize(Curve(from, a.A, d0, Math.Min(1.0, f + 0.01)) - Curve(from, a.A, d0, Math.Max(0.0, f - 0.01)));
                o.Rolled = w;
                o.Y = u < 0.5 ? StandY + (-1.6 - StandY) * (u / 0.5) * (u / 0.5) : u < 0.86 ? -1.6 + 4.0 * Math.Sin((u - 0.5) / 0.36 * Math.PI * 0.62) : Top86 * (1.0 - Sq((u - 0.86) / 0.14));
                o.Loose = true;
                return o;
            }
            double l0 = JumpLen(from, a.A, d0);
            o.Loose = true;
            o.Y = 0.0;
            if (c < e.Warn + e.On)
            {
                double run = 0.0;
                for (int k = 0; k < 3; k++)
                {
                    var h = Leg(t, k);
                    double b = KaboomMotion.Into(h, time) - h.Warn, len = Vec2.Distance(h.A, h.B);
                    if (b >= 0.0 && b < h.On)
                    {
                        o.P = h.Pos(time);
                        o.D = Vec2.Normalize(h.B - h.A);
                        o.Rolled = l0 + run + len * b / h.On;
                        return o;
                    }
                    run += len;
                }
                // (the hair between two of them)
                o.P = z.B;
                o.D = Vec2.Normalize(z.B - z.A);
                o.Rolled = l0 + run;
                return o;
            }
            double s = c - e.Warn - e.On, all = l0;
            for (int k = 0; k < 3; k++)
                all += Vec2.Distance(Leg(t, k).A, Leg(t, k).B);
            if (s < Drown)
            {   // straight on where the pier bends, off its edge, over on its side and down
                double go = WheelV * s * (1.0 - 0.06 * s), over = Math.Max(0.0, s - 1.25);
                o.D = Vec2.Normalize(z.B - z.A);
                o.P = z.B + o.D * (float)go;
                o.Rolled = all + go;
                o.Y = over < 1.0 ? -5.2 * over * over : -5.2 - 10.4 * (over - 1.0);   // (the sea takes it at its own pace)
                o.Lean = 24.0 * over;
                return o;
            }
            o.Loose = false;
            if (c < Rise)
            {
                o.There = false;
                return o;
            }
            o.Y = StandY - 47.0 * (1.0 - ManorMotion.Smooth(0.0, RiseFor, c - Rise));
            return o;
        }

        static readonly double Top86 = -1.6 + 4.0 * Math.Sin(0.62 * Math.PI);   // (where the hop's arc is at 0.86)
        static double Sq(double x) => x * x;

        /// <summary>The k-th of the stretches it rolls up.</summary>
        public static KartHazard Leg(BeachTrack t, int k)
        {
            foreach (var h in t.Hazards)
                if (h.Id == "rolling_wheel" && k-- == 0)
                    return h;
            throw new InvalidOperationException("the wheel has three stretches");
        }

        static Vec2 Curve(Vec2 a, Vec2 b, Vec2 d1, double u)
        {
            Vec2 p1 = a + StandD * 17f, p2 = b - d1 * 13f;
            float x = (float)u, y = 1f - x;
            return a * (y * y * y) + p1 * (3f * y * y * x) + p2 * (3f * y * x * x) + b * (x * x * x);
        }

        static double JumpLen(Vec2 a, Vec2 b, Vec2 d1)
        {
            double l = 0.0;
            var was = a;
            for (int k = 1; k <= 24; k++)
            {
                var p = Curve(a, b, d1, k / 24.0);
                l += Vec2.Distance(was, p);
                was = p;
            }
            return l;
        }

        /// <summary>One of its cabins that has come off: in the air through its hazard's warning (from `from`, y0 up), on its spot while it's active, a hop
        /// or two there, then off over the side. up: metres over the road; roll: degrees.</summary>
        public const double Gone = 1.5;

        public static bool Cabin(KartHazard h, double t, Vec2 from, double y0, Vec2 away, out Vec2 at, out double up, out double roll)
        {
            at = h.Pos(t);
            up = roll = 0.0;
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0 || c > h.Warn + h.On + Gone)
                return false;
            if (c < h.Warn)
            {
                double u = c / h.Warn;
                at = Vec2.Lerp(from, at, (float)u);
                up = y0 * (1.0 - u) + 4.0 * 26.0 * u * (1.0 - u);
                roll = 540.0 * (1.0 - u);
                return true;
            }
            double a = c - h.Warn;
            if (a < h.On)
            {   // (it bounces, never more than half a metre: it's always where it hits)
                up = 0.5 * Math.Abs(Math.Sin(a * 5.2)) * Math.Exp(-1.3 * a);
                roll = 16.0 * Math.Sin(a * 8.0) * Math.Exp(-1.1 * a);
                return true;
            }
            double g = a - h.On;
            at += away * (float)(9.0 * g);
            up = 9.5 * g - 6.0 * g * g;
            roll = -220.0 * g;
            return true;
        }

        // ------------------------------------------------------------------ the shark

        /// <summary>How far out of its hole it is, 0 (under the boards) .. 1 (as far as it comes, jaws and all); how wide its mouth is; how far the boards bulge.</summary>
        public const double Burst = 0.16, Sink = 0.7;

        public static double Shark(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < h.Warn - Burst)
                return 0.0;
            if (c < h.Warn)
                return 0.55 * ManorMotion.Smooth(h.Warn - Burst, h.Warn, c);
            double a = c - h.Warn;
            if (a < h.On)
                return 0.55 + 0.45 * Math.Sin(Math.PI * Math.Clamp(a / h.On, 0.0, 1.0));
            return 0.55 * (1.0 - ManorMotion.Smooth(0.0, Sink, a - h.On));
        }

        public static double Bulge(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t);
            return c < 0.0 || c > h.Warn ? 0.0 : ManorMotion.Smooth(h.Warn * 0.35, h.Warn, c);
        }

        /// <summary>The hole's boards: 0 shut, 1 thrown open (the whole active time), falling shut after.</summary>
        public static double Hole(KartHazard h, double t) => ManorMotion.Out(h, t, Burst, 1.1);

        // ------------------------------------------------------------------ the rest

        /// <summary>The runaway car: up through a hatch in the boards, along its hazard's line, down through another. along: metres past A (its own middle);
        /// up: metres over the road (it's under it at both ends).</summary>
        public const double CarHatch = 0.6, CarLen = 4.0, CarDeep = 2.6;

        public static bool Car(KartHazard h, double t, out double along, out double up)
        {
            double c = KaboomMotion.Into(h, t), len = Vec2.Distance(h.A, h.B), v = len / h.On, a = c - h.Warn;
            along = v * a;
            up = 0.0;
            if (c < 0.0 || a < -CarHatch || a > h.On + CarHatch)
                return false;
            if (a < 0.0)
                up = -CarDeep * Sq(-a / CarHatch);
            else if (a > h.On)
                up = -CarDeep * Sq((a - h.On) / CarHatch);
            return true;
        }

        /// <summary>A hatch's doors, 0 shut .. 1 open: the first through the warning, the second as it gets there.</summary>
        public static double Hatch(KartHazard h, double t, bool second)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0)
                return 0.0;
            double o = second ? h.Warn + h.On - 0.9 : h.Warn - 1.3, s = second ? h.Warn + h.On + CarHatch : h.Warn + 0.5;
            return ManorMotion.Smooth(o, o + 0.45, c) * (1.0 - ManorMotion.Smooth(s, s + 0.4, c));
        }

        /// <summary>The boxing glove: how far it's still drawn back past its own start (m), 0 while it's active; and how far its clown's mouth is open.</summary>
        public const double GloveBack = 4.4, GlovePush = 0.22;

        public static double Glove(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0)
                return GloveBack;
            if (c < h.Warn)
                return (GloveBack + 0.35 * ManorMotion.Smooth(0.0, h.Warn * 0.8, c)) * (1.0 - ManorMotion.Smooth(h.Warn - GlovePush, h.Warn, c));
            return GloveBack * ManorMotion.Smooth(h.Warn + h.On, h.Warn + h.On + 0.7, c);
        }

        public static double Mouth(KartHazard h, double t) => ManorMotion.Out(h, t, h.Warn * 0.75, 0.9);

        /// <summary>The staff door: 0 open, 1 jammed (from the warning's end on, the whole active time).</summary>
        public static double Jam(KartHazard h, double t) => ManorMotion.Out(h, t, 1.2, 1.0);

        /// <summary>Round and round (0..1) every `secs`.</summary>
        public static float Round(double t, double secs, double from = 0.0) => (float)GdMath.FPosMod(t / secs + from, 1.0);
    }
}
