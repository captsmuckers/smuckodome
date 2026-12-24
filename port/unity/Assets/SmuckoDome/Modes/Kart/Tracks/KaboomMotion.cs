using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Where everything that moves on Mount Kaboom is at race time t (port-only): the looks of Core's timed hazards
    /// (KartHazards.cs) as pure functions of the clock, so every screen draws the same eruption, a late joiner drops into
    /// the middle of one, and what you see is where the server hits you: a boulder, a bomb or the lake is exactly on its
    /// hazard's shape for exactly its active time, and only comes and goes outside it. Heights are Godot metres.
    /// </summary>
    public static class KaboomMotion
    {
        /// <summary>The lake's surface: low, at the causeway's edge as a warning ends, over it, back down.</summary>
        public const double LakeLow = -1.2, LakeBrim = -0.16, LakeHigh = 0.13, LakeSink = 2.6;
        /// <summary>How fast it's off the causeway again (s).</summary>
        public const double LakeDrain = 0.3;
        /// <summary>The crater's rim, where the bombs come out, and how long one is in the air at most.</summary>
        public const double CraterY = 44.0;

        /// <summary>Seconds into the hazard's cycle (from its warning's start); -1 before its first.</summary>
        public static double Into(KartHazard h, double t) => t < h.Phase ? -1.0 : GdMath.FPosMod(t - h.Phase, h.Period);

        /// <summary>Seconds until it hits (negative while it's on and after); 999 before its first warning.</summary>
        public static double ToHit(KartHazard h, double t)
        {
            double c = Into(h, t);
            return c < 0.0 ? 999.0 : h.Warn - c;
        }

        /// <summary>Seconds since it stopped hitting; 999 before its first, negative before that in a cycle.</summary>
        public static double Since(KartHazard h, double t)
        {
            double c = Into(h, t);
            return c < 0.0 ? 999.0 : c - (h.Warn + h.On);   // (as At reckons it, or there's one picture between "on" and "after" with neither: a blink)
        }

        static double Smooth(double a, double b, double x)
        {
            x = Math.Clamp((x - a) / (b - a), 0.0, 1.0);
            return x * x * (3.0 - 2.0 * x);
        }

        /// <summary>The lake's height: it swells to the causeway's edge through the warning, washes over it for the hazard's
        /// active time, then sinks.</summary>
        public static double LakeY(KartHazard flood, double t)
        {
            double c = Into(flood, t);
            if (c < 0.0)
                return LakeLow;
            if (c < flood.Warn)
                return LakeLow + (LakeBrim - LakeLow) * Smooth(0.2, flood.Warn, c);
            double a = c - flood.Warn;
            if (a < flood.On)
                return LakeBrim + (LakeHigh - LakeBrim) * Smooth(-0.05, 0.12, a) + 0.03 * Math.Sin(a * 5.0) * Smooth(0.2, 0.6, a) * (1.0 - Smooth(flood.On - 0.4, flood.On, a));
            a -= flood.On;
            return LakeLow + (LakeBrim - LakeLow) * (1.0 - Smooth(LakeDrain, LakeSink, a)) + (LakeHigh - LakeBrim) * (1.0 - Smooth(0.0, LakeDrain, a));
        }

        /// <summary>How far the lava tongue is out over the bend, 0 (in the lake) .. 1 (over all of its hazard): it creeps up to
        /// the road's edge in the warning and is all the way out for the active time.</summary>
        public static double Tongue(KartHazard surge, double t)
        {
            double c = Into(surge, t);
            if (c < 0.0)
                return 0.0;
            if (c < surge.Warn)
                return 0.55 * Smooth(0.0, surge.Warn - 0.3, c) + 0.45 * Smooth(surge.Warn - 0.3, surge.Warn, c);
            double a = c - surge.Warn - surge.On;
            return a < 0.0 ? 1.0 : 1.0 - Smooth(0.0, 1.8, a);
        }

        /// <summary>A bomb in the air: out of the crater as its warning starts, on its spot as it ends. False when none is up.</summary>
        public static bool BombAt(KartHazard bomb, double t, Vec2 crater, out Vec2 at, out double y, out double u)
        {
            at = bomb.Pos(t);
            y = 0.0;
            var (s, w) = bomb.At(t);
            u = w;
            if (s != KartHazardState.Warn)
                return false;
            var from = crater;
            at = Vec2.Lerp(from, at, (float)w);
            // (a high lob: up a further 16 m, then steeply down)
            y = CraterY * (1.0 - w) + 4.0 * 16.0 * w * (1.0 - w) + 0.6 * w;
            return true;
        }

        /// <summary>How long before and after its hazard a boulder is seen rolling (out of its cleft, into the other).</summary>
        public const double RollIn = 0.6, RollOut = 0.6;

        /// <summary>The boulder: on its hazard's own line and speed, from RollIn s before it's active to RollOut s after.</summary>
        public static bool BoulderAt(KartHazard b, double t, out Vec2 at, out double rolled)
        {
            at = b.A;
            rolled = 0.0;
            double c = Into(b, t);
            if (c < 0.0)
                return false;
            double u = (c - b.Warn) / b.On;
            if (c < b.Warn - RollIn || c > b.Warn + b.On + RollOut)
                return false;
            at = b.A + (b.B - b.A) * (float)u;
            rolled = u * (b.B - b.A).LengthGd();
            return true;
        }

        /// <summary>The curtain of a lava fall: its lower edge (0 = the lip .. 1 = the ground) and its upper edge (the same).
        /// It pours down through the last of the warning, stands while active, then its tail drops away.</summary>
        public static (double Low, double High) Curtain(KartHazard fall, double t)
        {
            double c = Into(fall, t);
            if (c < 0.0)
                return (0.0, 0.0);
            if (c < fall.Warn)
            {
                double w = c / fall.Warn;
                return (w * w, 0.0);
            }
            double a = c - fall.Warn - fall.On;
            if (a < 0.0)
                return (1.0, 0.0);
            double d = Math.Min(1.0, a / 0.55);
            return (1.0, d * d);
        }

        /// <summary>How hard the mountain erupts, 0..~1.3: a splutter in the warning's last second, a blast, a steady roar, the end.</summary>
        public static double Blast(KartHazard e, double t)
        {
            double c = Into(e, t);
            if (c < 0.0)
                return 0.0;
            if (c < e.Warn)
                return 0.22 * Smooth(e.Warn - 1.4, e.Warn, c);
            double a = c - e.Warn;
            if (a < e.On)
                return 0.85 + 0.45 * Math.Exp(-a * 1.4) + (Calm.On ? 0.05 : 0.08) * Math.Sin(a * (Calm.On ? 1.4 : 7.0));
            return 0.85 * (1.0 - Smooth(0.0, 1.5, a - e.On));
        }

        /// <summary>The ground's rumble 0..1: growing through the warning, a jolt at the blast, then dying down.</summary>
        public static double Rumble(KartHazard e, double t)
        {
            double c = Into(e, t);
            if (c < 0.0)
                return 0.0;
            if (c < e.Warn)
                return 0.45 * Smooth(0.0, e.Warn, c);
            double a = c - e.Warn;
            if (a < e.On)
                return 0.35 + 0.65 * Math.Exp(-a * 1.1);
            return 0.35 * (1.0 - Smooth(0.0, 1.5, a - e.On));
        }

        /// <summary>A steady, different number 0..1 for thing i (no random draws: the same on every screen).</summary>
        public static float H(int i, int k) => RockMesh.Hash(i, k, 77);
    }
}
