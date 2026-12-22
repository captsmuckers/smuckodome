using System;
using SmuckoDome.Core.Kart;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Where Gridlock's hazards are at race time t (port-only): pure functions of the clock, like <see cref="ManorMotion"/>. While a
    /// hazard is active each is exactly on its shape; before and after it comes from and goes to somewhere off the road.
    /// </summary>
    public static class CityMotion
    {
        /// <summary>The rush hour, 0..1: up through its horns, full while it's on, gone 2 s after.</summary>
        public static double Rush(KartHazard? e, double t) => e == null ? 0.0 : ManorMotion.Out(e, t, e.Warn, 2.0);

        /// <summary>How far along its line the express's middle is, in metres past A: on the hazard while active; it comes out of its
        /// side tunnel before and runs on into the other after. False: neither train nor lights to be seen.</summary>
        public const double ExpressLead = 1.7, ExpressTrail = 1.0;

        public static bool Express(KartHazard h, double t, out double along)
        {
            along = 0.0;
            double c = KaboomMotion.Into(h, t);
            if (c < h.Warn - ExpressLead || c > h.Warn + h.On + ExpressTrail)
                return false;
            along = (c - h.Warn) / h.On * Vec2.Distance(h.A, h.B);
            return true;
        }

        /// <summary>Where the express's track is `along` metres past A, and which way it heads: straight on the hazard's line and for a
        /// train's half length behind it, then curving in from the side tunnel (to `side`).</summary>
        public static (Vec2 P, Vec2 D) ExpressTrack(KartHazard h, double along, double side)
        {
            var d = Vec2.Normalize(h.B - h.A);
            var r = new Vec2(-d.Y, d.X) * (float)side;
            const double Radius = 14.0;
            double back = -along - h.HalfL;
            if (back <= 0.0)
                return (h.A + d * (float)along, d);
            double a = Math.Min(back / Radius, 1.2), rest = back - a * Radius;
            var c = h.A - d * (float)h.HalfL;
            Vec2 dir = d * (float)Math.Cos(a) - r * (float)Math.Sin(a);
            var p = c - d * (float)(Radius * Math.Sin(a)) + r * (float)(Radius * (1.0 - Math.Cos(a))) - dir * (float)rest;
            return (p, dir);
        }

        /// <summary>A taxi of the rank: at the kerb (aside 1) but for its run (aside 0 the whole active time); after it, it creeps back
        /// along the kerb. Along: 0 at A, 1 at B.</summary>
        public static void Rank(KartHazard h, double t, out double along, out double aside)
        {
            double c = KaboomMotion.Into(h, t);
            along = 0.0;
            aside = 1.0;
            if (c < 0.0)
                return;
            aside = 1.0 - ManorMotion.Out(h, t, 0.7, 0.8);
            double a = c - h.Warn;
            along = a <= 0.0 ? 0.0 : a < h.On ? a / h.On : 1.0 - ManorMotion.Smooth(h.On + 2.0, h.Period - h.Warn - 1.0, a);
        }

        /// <summary>Something that rolls out from the kerb onto its spot and off again (a hot dog cart): 1 at the kerb, 0 on the spot.</summary>
        public static double Aside(KartHazard h, double t) => 1.0 - ManorMotion.Out(h, t, h.Warn * 0.75, 0.9);
    }
}
