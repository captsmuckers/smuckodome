using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>A coworker along a ray: the entry t and whether it went through the head (_ray_zombie's [t, head?]).</summary>
    public readonly struct ZedHit
    {
        public readonly double T;
        public readonly bool Head;

        public ZedHit(double t, bool head)
        {
            T = t;
            Head = head;
        }
    }

    /// <summary>
    /// Card P4-DL-06 (part 1): hit geometry of game.gd, all static: _head_pos, _ray_sphere, _ray_cyl, _ray_zombie,
    /// _wobble, _ceil_clip (game.gd:1995-2077, 2167-2202). Golden: deadline_rules/rays, wobble; gate: DeadlineHitsTests.
    /// Vector math is Godot's 32-bit Vector3 (System.Numerics); scalars stay double as GDScript's float.
    /// </summary>
    public static class DeadlineHits
    {
        /// <summary>game.gd:1995-2000 the head centre (crawlers: low, ahead of the body).</summary>
        public static Vector3 HeadPos(DlZed d)
        {
            double sc = CrowdTables.Kinds[d.K].Scale;
            double yaw = d.Yaw ?? 0.0;
            if (!(d.Legs ?? true))
                return new Vector3((float)(d.X - Math.Sin(yaw) * 0.75), 0.45f, (float)(d.Z - Math.Cos(yaw) * 0.75));
            return new Vector3((float)(d.X - Math.Sin(yaw) * 0.22 * sc), (float)(d.Y + 1.42 * sc), (float)(d.Z - Math.Cos(yaw) * 0.22 * sc));
        }

        /// <summary>game.gd:2004-2012 entry t, or -1.</summary>
        public static double RaySphere(Vector3 o, Vector3 a, Vector3 c, double r)
        {
            Vector3 m = o - c;
            double b = m.Dot(a);
            double cc = (double)m.Dot(m) - r * r;
            double disc = b * b - cc;
            if (disc < 0.0)
                return -1.0;
            double t = -b - Math.Sqrt(disc);
            return t >= 0.0 ? t : (-b + Math.Sqrt(disc) >= 0.0 ? -b + Math.Sqrt(disc) : -1.0);
        }

        /// <summary>game.gd:2016-2040 entry t into an upright cylinder (side, then the caps), or -1.</summary>
        public static double RayCyl(Vector3 o, Vector3 a, Vector2 c2, double r, double y0, double y1)
        {
            double ox = (double)o.X - (double)c2.X;
            double oz = (double)o.Z - (double)c2.Y;
            double ax = a.X, ay = a.Y, az = a.Z, oy = o.Y;
            double qa = ax * ax + az * az;
            double best = -1.0;
            if (qa > 1e-6)
            {
                double qb = 2.0 * (ox * ax + oz * az);
                double qc = ox * ox + oz * oz - r * r;
                double disc = qb * qb - 4.0 * qa * qc;
                if (disc >= 0.0)
                {
                    double sq = Math.Sqrt(disc);
                    double[] ts = { (-qb - sq) / (2.0 * qa), (-qb + sq) / (2.0 * qa) };
                    foreach (double t in ts)
                    {
                        double y = oy + ay * t;
                        if (t >= 0.0 && y >= y0 && y <= y1)
                        {
                            best = t;
                            break;
                        }
                    }
                }
            }
            if (Math.Abs(ay) > 1e-5)
            {
                double[] ycs = { y1, y0 };
                foreach (double yc in ycs)
                {
                    double t2 = (yc - oy) / ay;
                    if (t2 >= 0.0 && (best < 0.0 || t2 < best))
                    {
                        double px = ox + ax * t2;
                        double pz = oz + az * t2;
                        if (px * px + pz * pz <= r * r)
                            best = t2;
                    }
                }
            }
            return best;
        }

        /// <summary>game.gd:2045-2060 null = missed.</summary>
        public static ZedHit? RayZombie(Vector3 o, Vector3 a, DlZed d)
        {
            double sc = CrowdTables.Kinds[d.K].Scale;
            double th = RaySphere(o, a, HeadPos(d), DeadlineTables.HeadR * sc);
            double r = d.R * 0.8 + 0.05;
            double tb;
            var c2 = new Vector2((float)d.X, (float)d.Z);
            if (d.Legs ?? true)
                tb = RayCyl(o, a, c2, r, d.Y, d.Y + 1.3 * sc);
            else
                tb = RayCyl(o, a, c2, r, 0.0, 0.6);
            if (th >= 0.0 && (tb < 0.0 || th <= tb + 0.35 * sc))
                return new ZedHit(th, true);
            if (tb >= 0.0)
                return new ZedHit(tb, false);
            return null;
        }

        /// <summary>game.gd:2066-2077 a random direction within `spread` of `a`: two randf from `rng`, or from the global
        /// generator `g` when rng is null.</summary>
        public static Vector3 Wobble(Vector3 a, double spread, GodotRng? rng, GodotGlobalRandom g)
        {
            if (spread <= 0.0)
                return a;
            Vector3 side = a.Cross(GdVec.Up);
            if (side.LengthGd() < 0.01)
                side = GdVec.Right;
            side = side.Normalized();
            Vector3 up = side.Cross(a).Normalized();
            double ang = (double)(rng != null ? rng.Randf() : g.Randf()) * GdMath.TAU;
            double mag = Math.Tan(spread * Math.Sqrt((double)(rng != null ? rng.Randf() : g.Randf())));
            return (a + (side * (float)Math.Cos(ang) + up * (float)Math.Sin(ang)) * (float)mag).Normalized();
        }

        /// <summary>game.gd:2167-2202 where a camera ray stops above the wall tops (&lt;= t1).</summary>
        public static double CeilClip(Vector3 o, Vector3 a, double t0, double t1)
        {
            double wh = Floor.WallH;
            double ha = double.NegativeInfinity;
            double hb = double.PositiveInfinity;
            if (Math.Abs((double)a.Y) < 1e-6)
            {
                if (o.Y <= wh)
                    return t1;
            }
            else
            {
                double tw = (wh - o.Y) / a.Y;
                if (a.Y > 0.0)
                    ha = tw;
                else
                    hb = tw;
            }
            ha = Math.Max(ha, t0);
            hb = Math.Min(hb, t1);
            if (ha >= hb)
                return t1;
            var R = Floor.Rooms[(int)Room.Farm];
            var lo = new Vector3((float)R.X0, -1000.0f, (float)R.Z0);
            var hi = new Vector3((float)R.X1, (float)Floor.FarmCeil, (float)R.Z1);
            double fa = double.NegativeInfinity;
            double fb = double.PositiveInfinity;
            for (int ax = 0; ax < 3; ax++)
            {
                if (Math.Abs(Ax(a, ax)) < 1e-6)
                {
                    if (Ax(o, ax) < Ax(lo, ax) || Ax(o, ax) > Ax(hi, ax))
                        return ha;
                    continue;
                }
                double u = (Ax(lo, ax) - Ax(o, ax)) / Ax(a, ax);
                double v = (Ax(hi, ax) - Ax(o, ax)) / Ax(a, ax);
                fa = Math.Max(fa, Math.Min(u, v));
                fb = Math.Min(fb, Math.Max(u, v));
            }
            if (fa > ha + 0.001 || fb < ha)
                return ha;
            return Math.Min(t1, fb);
        }

        static double Ax(Vector3 v, int i) => i == 0 ? v.X : (i == 1 ? v.Y : v.Z);
    }

    /// <summary>
    /// Card P4-DL-06 (part 2): game.gd's lag-rewind history (_zhist, _zhist_push, _seen: 2079-2122). Golden:
    /// deadline_rules/seen; gate: DeadlineHitsTests.Seen. _view_lag (2097-2104) reads ENet's round trip: engine side.
    /// </summary>
    public sealed class ZHistory
    {
        /// <summary>[[time, {id: [x, y, z, yaw]}], ...] newest last.</summary>
        public readonly List<(double Time, GdDict<int, double[]> Snap)> Hist = new List<(double, GdDict<int, double[]>)>();

        /// <summary>game.gd:2083-2091 snapshot every coworker now, drop entries older than ZHIST_T (keep 2).</summary>
        public void Push(double now, GdDict<int, DlZed> z)
        {
            var snap = new GdDict<int, double[]>();
            foreach (var kv in z)
            {
                var d = kv.Value;
                snap[kv.Key] = new[] { d.X, d.Y, d.Z, d.Yaw ?? 0.0 };
            }
            Hist.Add((now, snap));
            while (Hist.Count > 2 && Hist[0].Time < now - DeadlineTables.ZhistT)
                Hist.RemoveAt(0);
        }

        /// <summary>game.gd:2108-2122 the coworker as seen `lag` seconds ago (a copy with the old x/y/z/yaw), or itself.</summary>
        public DlZed Seen(DlZed d, double lag, double now)
        {
            if (lag <= 0.0 || Hist.Count == 0)
                return d;
            double want = now - lag;
            for (int i = Hist.Count - 1; i >= 0; i--)
            {
                if (Hist[i].Time <= want)
                {
                    if (!Hist[i].Snap.TryGetValue(d.Id, out var old))
                        return d;
                    var c = d.Duplicate();
                    c.X = old[0];
                    c.Y = old[1];
                    c.Z = old[2];
                    c.Yaw = old[3];
                    return c;
                }
            }
            return d;
        }
    }
}
