using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Where everything that moves in Pirate Cove is at race time t (port-only): pure functions of the clock, like
    /// <see cref="ManorMotion"/>. While a hazard is active its looks are exactly on its shape; they come and go outside it.
    /// </summary>
    public static class CoveMotion
    {
        // ------------------------------------------------------------------ the kraken's arms

        /// <summary>How long an arm takes to come down (the end of its warning), and to be gone after.</summary>
        public const double Slam = 0.26, Leave = 1.5;

        /// <summary>One of the kraken's arms: up 0 (flat along its hazard's box) .. 1 (standing over it), sunk 0 .. 1 (gone under). It
        /// comes out of the sea through the first half of the warning, stands and sways, slams down, lies there while it's active, drags itself off.</summary>
        public static (double Up, double Sunk) Arm(KartHazard h, double t)
        {
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0)
                return (1.0, 1.0);
            if (c < h.Warn)
            {
                double f = Math.Clamp((c - (h.Warn - Slam)) / Slam, 0.0, 1.0);
                return (1.0 - f * f, 1.0 - ManorMotion.Smooth(0.0, h.Warn * 0.55, c));
            }
            double a = c - h.Warn - h.On;
            if (a <= 0.0)
                return (0.0, 0.0);
            return (0.55 * ManorMotion.Smooth(0.0, Leave * 0.6, a), ManorMotion.Smooth(Leave * 0.25, Leave, a));
        }

        // ------------------------------------------------------------------ what hangs: the cargo net, the cage

        /// <summary>How far up (0..1) it's hauled between swings: let go through the warning, down (0) for exactly its active time.</summary>
        public static double Hauled(KartHazard h, double t) => 1.0 - ManorMotion.Out(h, t, h.Warn * 0.75, 0.9);

        // ------------------------------------------------------------------ what rolls and falls

        /// <summary>The keg: rolled out from its stack at (0) to its spot (1) by the first half of the warning, then it only burns; gone (false) from
        /// the moment it goes up until the next.</summary>
        public static bool Keg(KartHazard h, double t, out double way, out double fuse)
        {
            double c = KaboomMotion.Into(h, t);
            way = fuse = 0.0;
            if (c < 0.0)
                return true;
            if (c >= h.Warn)
                return c > h.Warn + h.On + 1.5;   // (another one on the stack)
            way = ManorMotion.Smooth(0.0, h.Warn * 0.55, c);
            fuse = c / h.Warn;
            return true;
        }

        /// <summary>The lamp over its spot: its height as part of where it hangs (1) .. on the deck (0).</summary>
        public static double Lamp(KartHazard h, double t)
        {
            const double Fall = 0.5;
            double c = KaboomMotion.Into(h, t);
            if (c < 0.0)
                return 1.0;
            if (c < h.Warn)
            {
                double f = Math.Clamp((c - h.Warn + Fall) / Fall, 0.0, 1.0);
                return 1.0 - f * f;
            }
            return c < h.Warn + h.On + 0.6 ? 0.0 : 1.0;
        }

        // ------------------------------------------------------------------ the battle

        /// <summary>Guns a side on either ship.</summary>
        public const int Guns = 7;

        /// <summary>The mouth of gun k (0..) of the warship (or the enemy's) on her side toward the other ship, or away from her.</summary>
        public static Vec2 Muzzle(bool enemy, int k, bool away, out double y)
        {
            Vec2 a = enemy ? HarbourTrack.EnemyA : HarbourTrack.ShipA, b = enemy ? HarbourTrack.EnemyB : HarbourTrack.ShipB;
            var d = Vec2.Normalize(b - a);
            var r = new Vec2(-d.Y, d.X);   // (toward +Z: the open sea)
            float side = enemy != away ? -1f : 1f, half = enemy ? 10.2f : 7.8f;
            y = enemy ? 3.6 : 1.7;
            return Vec2.Lerp(a, b, 0.24f + 0.56f * k / (Guns - 1)) + r * (side * half);
        }

        /// <summary>Which ship and gun fired hazard h's shot number `cycle`.</summary>
        public static (bool Enemy, int Gun, bool Away) Gunner(KartHazard h, int cycle)
        {
            var p = h.Spots != null ? h.Spots[cycle % h.Spots.Length] : h.A;
            bool enemy = p.Y > 60f || (cycle + (int)(h.Phase * 20.0)) % 2 == 0;   // (the causeway's shot all comes in off the sea)
            return (enemy, (cycle * 3 + (int)(h.Phase * 20.0)) % Guns, !enemy);
        }

        /// <summary>A cannon ball on its way to hazard h's spot: fired as the warning starts, there as it ends. False when none is up.</summary>
        public static bool Shot(KartHazard h, double t, double groundY, out Vec2 at, out double y, out double u)
        {
            at = h.Pos(t);
            y = groundY;
            var (s, w) = h.At(t);
            u = w;
            if (s != KartHazardState.Warn)
                return false;
            var (enemy, gun, away) = Gunner(h, h.Cycle(t));
            var from = Muzzle(enemy, gun, away, out double y0);
            double high = 9.0 + 0.11 * Vec2.Distance(from, at);
            at = Vec2.Lerp(from, at, (float)w);
            y = GdMath.Lerp(y0, groundY + 0.35, w) + 4.0 * high * w * (1.0 - w);
            return true;
        }

        /// <summary>When gun k of a ship fires: seconds since it last did (999: not yet, or long ago). All of them, in a ripple, again and again through
        /// the broadside; now and then a single one between.</summary>
        public static double Fired(KartHazard e, bool enemy, int k, double t)
        {
            double c = KaboomMotion.Into(e, t);
            if (c < 0.0)
                c = GdMath.FPosMod(t, e.Period) + e.Warn + e.On;   // (before the first: only single shots)
            double a = c - e.Warn, last = 999.0;
            if (a >= 0.0 && a < e.On + 6.0)
            {
                const double Round = 3.0;
                double first = k * 0.16 + (enemy ? 0.0 : 1.4), n = Math.Floor((Math.Min(a, e.On - 0.5) - first) / Round);
                if (n >= 0.0)
                    last = a - first - n * Round;
            }
            // a shot between the two of them, one gun every 5 s
            double b = c - e.Warn - e.On - 3.0;
            if (b >= 0.0)
            {
                int q = (int)(b / 5.0);
                if (b < e.Period - e.Warn - e.On - 5.0 && q * 3 % Guns == k && q % 2 == 0 == enemy)
                    last = Math.Min(last, b - q * 5.0);
            }
            return last;
        }

        /// <summary>The battle's noise and smoke, 0..1.</summary>
        public static double Fire(KartHazard? e, double t) => e == null ? 0.0 : ManorMotion.Out(e, t, 0.3, 4.0);

        /// <summary>The warship's inboard guns: how far they've jumped back over the deck, 0 (run out) .. 1; seconds 0 = as they fire.</summary>
        public static double Recoil(double since) => since > 2.6 ? 0.0 : since < 0.1 ? since / 0.1 : 1.0 - ManorMotion.Smooth(0.5, 2.4, since);
    }
}
