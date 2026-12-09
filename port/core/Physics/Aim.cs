using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Physics
{
    /// <summary>
    /// scripts/aim.gd, the pure parts: launch_dir, height_at, rising_at, _bisect. add_target / cam_point / gravity_of /
    /// drag_of touch the engine and live in Game. Vectors are Godot-space System.Numerics (float32, like Godot's
    /// Vector3); scalars are double (GDScript float). Card L1-35.
    /// </summary>
    public static class Aim
    {
        /// <summary>aim.gd:12 RAY.</summary>
        public const double Ray = 80.0;
        /// <summary>aim.gd:13 GROUP.</summary>
        public const string Group = "aim_target";

        const int N = 59;          // aim.gd:72
        const double Lo = -60.0;   // :73
        const double Step = 2.5;   // :74

        /// <summary>
        /// aim.gd:64-100 launch_dir: unit launch direction from p0 so a body launched at `speed` (gravity g, linear
        /// damping k per second) reaches target. flatDir defaults to Vector3(0, 0, -1).
        /// </summary>
        public static Vector3 LaunchDir(Vector3 p0, Vector3 target, double speed, double g = 9.8, double k = 0.0, bool lob = false,
            Vector3? flatDir = null)
        {
            Vector3 fd = flatDir ?? new Vector3(0, 0, -1);
            Vector3 to = target - p0;
            var flat = new Vector3(to.X, 0, to.Z);
            double d = flat.LengthGd();
            Vector3 f = d > 0.05 ? flat / (float)d : new Vector3(fd.X, 0, fd.Z).Normalized();
            d = Math.Max(d, 0.3);
            double h = to.Y;
            speed = Math.Max(speed, 0.1);
            var ys = new List<double>(N);
            int bi = -1;
            double by = double.NegativeInfinity;
            for (int i = 0; i < N; i++)
            {
                double y = HeightAt(GdMath.DegToRad(Lo + i * Step), speed, d, g, k);
                ys.Add(y);
                if (y > by)
                {
                    by = y;
                    bi = i;
                }
            }
            double th;
            if (bi < 0 || by == double.NegativeInfinity)
                th = GdMath.DegToRad(40.0) + Math.Atan2(h, d) * 0.5;   // out of reach at every angle: the furthest throw
            else if (by < h)
                th = GdMath.DegToRad(Lo + bi * Step);                  // can't get that high there: as close as it gets
            else
            {
                int loI = 0;
                while (loI < bi && ys[loI] < h)
                    loI++;
                th = Bisect(Math.Max(loI - 1, 0), loI, h, speed, d, g, k, true);
                if (lob && RisingAt(th, speed, d, g, k))
                {
                    int hiI = N - 1;
                    while (hiI > bi && ys[hiI] < h)
                        hiI--;
                    th = Bisect(hiI, Math.Min(hiI + 1, N - 1), h, speed, d, g, k, false);
                }
            }
            th = GdMath.Clamp(th, GdMath.DegToRad(Lo), GdMath.DegToRad(85.0));
            return (f * (float)Math.Cos(th) + GdVec.Up * (float)Math.Sin(th)).Normalized();
        }

        /// <summary>aim.gd:104-116 height_at: height relative to the launch point at horizontal distance d for launch
        /// angle th; double.NegativeInfinity if it never gets there.</summary>
        public static double HeightAt(double th, double speed, double d, double g, double k)
        {
            double vx = speed * Math.Cos(th);
            double vy = speed * Math.Sin(th);
            if (vx < 0.001)
                return double.NegativeInfinity;
            if (k < 0.0001)
            {
                double t = d / vx;
                return vy * t - 0.5 * g * t * t;
            }
            double u = k * d / vx;
            if (u >= 0.999)
                return double.NegativeInfinity;
            double t2 = -Math.Log(1.0 - u) / k;
            return (vy + g / k) * d / vx - g * t2 / k;
        }

        /// <summary>aim.gd:119-127 rising_at.</summary>
        public static bool RisingAt(double th, double speed, double d, double g, double k)
        {
            double vx = speed * Math.Cos(th);
            double vy = speed * Math.Sin(th);
            if (vx < 0.001)
                return true;
            if (k < 0.0001)
                return vy - g * d / vx > 0.0;
            double u = k * d / vx;
            return (vy + g / k) * (1.0 - u) - g / k > 0.0;
        }

        /// <summary>aim.gd:131-141 _bisect: the angle between sample indices i0..i1 where the height at d crosses h.
        /// up: height grows with the index.</summary>
        public static double Bisect(int i0, int i1, double h, double speed, double d, double g, double k, bool up)
        {
            double a = GdMath.DegToRad(-60.0 + i0 * 2.5);
            double b = GdMath.DegToRad(-60.0 + i1 * 2.5);
            for (int it = 0; it < 22; it++)
            {
                double mid = (a + b) * 0.5;
                bool above = HeightAt(mid, speed, d, g, k) >= h;
                if (above == up)
                    b = mid;
                else
                    a = mid;
            }
            return (a + b) * 0.5;
        }
    }
}
