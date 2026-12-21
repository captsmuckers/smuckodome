using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Feel
{
    /// <summary>A segment's hit on a body: t = 0..1 along a->b, the entry point, head or body.</summary>
    public readonly struct BodyHit
    {
        public readonly double T;
        public readonly Vec3 P;
        public readonly bool Head;
        public BodyHit(double t, Vec3 p, bool head) { T = t; P = p; Head = head; }
    }

    /// <summary>
    /// S-SHOOT (card P4-S-SHOOT-02): the hitscan geometry every shooter uses, Godot space, engine-free.
    /// scripts/modes/paintball/guns.gd:97-123 capsule_hit (a player-shaped capsule with a head zone and the BIG HEAD
    /// sphere) and Godot's Geometry3D helpers it leans on (closest points between segments, segment vs sphere), plus
    /// ray vs sphere / upright cylinder (games/deadline/game.gd:2003-2042, the same maths as Core DeadlineHits) and the
    /// seeded cone (guns.gd:72-83 cone, weapon_feel.gd shot_rng: the shooter's client and the server draw the same
    /// deviation). Capsule numbers default to paintball's (guns.gd:35-43); a mode passes its own <see cref="CapsuleShape"/>.
    /// </summary>
    public static class ShotGeom
    {
        /// <summary>A body's hit capsule (body-centred, along `up`): guns.gd:35-43.</summary>
        public sealed class CapsuleShape
        {
            public double R = 0.42, Lo = -0.43, Hi = 0.43, HiCrouch = 0.05, HeadY = 0.5, HeadYCrouch = 0.12, BigHeadR = 0.6, BigHeadY = 1.05;
            public static readonly CapsuleShape Paintball = new CapsuleShape();
        }

        /// <summary>Geometry3D.get_closest_points_between_segments(p1, q1, p2, q2): (on the first, on the second).</summary>
        public static (Vec3 A, Vec3 B) ClosestPointsSegments(Vec3 p1, Vec3 q1, Vec3 p2, Vec3 q2)
        {
            Vec3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = d1.Dot(d1), e = d2.Dot(d2), f = d2.Dot(r);
            float s, t;
            const float eps = 1e-10f;
            if (a <= eps && e <= eps)
                return (p1, p2);
            if (a <= eps)
            {
                s = 0f;
                t = Math.Clamp(f / e, 0f, 1f);
            }
            else
            {
                float c = d1.Dot(r);
                if (e <= eps)
                {
                    t = 0f;
                    s = Math.Clamp(-c / a, 0f, 1f);
                }
                else
                {
                    float b = d1.Dot(d2);
                    float den = a * e - b * b;
                    s = den != 0f ? Math.Clamp((b * f - c * e) / den, 0f, 1f) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Math.Clamp(-c / a, 0f, 1f);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Math.Clamp((b - c) / a, 0f, 1f);
                    }
                }
            }
            return (p1 + d1 * s, p2 + d2 * t);
        }

        /// <summary>Geometry3D.segment_intersects_sphere(from, to, c, r): the entry point, or null.</summary>
        public static Vec3? SegmentSphere(Vec3 from, Vec3 to, Vec3 c, double r)
        {
            Vec3 seg = to - from;
            float len = seg.LengthGd();
            if (len < 1e-6f)
                return null;
            double t = RaySphere(from, seg / len, c, r);
            if (t < 0.0 || t > len)
                return null;
            return from + seg / len * (float)t;
        }

        /// <summary>Ray (o + a t, |a| = 1) against a sphere: the entry t (or the exit t from inside), or -1.</summary>
        public static double RaySphere(Vec3 o, Vec3 a, Vec3 c, double r)
        {
            Vec3 m = o - c;
            double b = m.Dot(a);
            double cc = m.Dot(m) - r * r;
            double disc = b * b - cc;
            if (disc < 0.0)
                return -1.0;
            double sq = Math.Sqrt(disc);
            double t = -b - sq;
            return t >= 0.0 ? t : (-b + sq >= 0.0 ? -b + sq : -1.0);
        }

        /// <summary>Ray against an upright cylinder (centre c2 on the floor plan, radius r, y0..y1), caps included: the
        /// entry t, or -1 (game.gd:2016-2042 _ray_cyl).</summary>
        public static double RayCyl(Vec3 o, Vec3 a, Vec2 c2, double r, double y0, double y1)
        {
            double ox = o.X - c2.X, oz = o.Z - c2.Y;
            double qa = a.X * a.X + a.Z * a.Z;
            double best = -1.0;
            if (qa > 1e-6)
            {
                double qb = 2.0 * (ox * a.X + oz * a.Z);
                double qc = ox * ox + oz * oz - r * r;
                double disc = qb * qb - 4.0 * qa * qc;
                if (disc >= 0.0)
                {
                    double sq = Math.Sqrt(disc);
                    foreach (double t in new[] { (-qb - sq) / (2.0 * qa), (-qb + sq) / (2.0 * qa) })
                    {
                        double y = o.Y + a.Y * t;
                        if (t >= 0.0 && y >= y0 && y <= y1)
                        {
                            best = t;
                            break;
                        }
                    }
                }
            }
            if (Math.Abs(a.Y) > 1e-5)
            {
                foreach (double yc in new[] { y1, y0 })
                {
                    double t2 = (yc - o.Y) / a.Y;
                    if (t2 >= 0.0 && (best < 0.0 || t2 < best))
                    {
                        double px = ox + a.X * t2, pz = oz + a.Z * t2;
                        if (px * px + pz * pz <= r * r)
                            best = t2;
                    }
                }
            }
            return best;
        }

        /// <summary>guns.gd:97-123 capsule_hit(a, b, pos, up, crouch, big_head): the segment a->b against a body at pos;
        /// null on a miss. bigHead: the BIG HEAD sphere counts too (always a head).</summary>
        public static BodyHit? CapsuleHit(Vec3 a, Vec3 b, Vec3 pos, Vec3 up, bool crouch, bool bigHead = false, CapsuleShape? shape = null)
        {
            var sh = shape ?? CapsuleShape.Paintball;
            double hi = crouch ? sh.HiCrouch : sh.Hi;
            Vec3 c0 = pos + up * (float)sh.Lo;
            Vec3 c1 = pos + up * (float)hi;
            Vec3 seg = b - a;
            float L = seg.LengthGd();
            if (L < 0.001f)
                return null;
            Vec3 dir = seg / L;
            BodyHit? best = null;
            var (p0, p1) = ClosestPointsSegments(a, b, c0, c1);
            double d = p0.DistanceTo(p1);
            if (d < sh.R)
            {
                double along = a.DistanceTo(p0) - Math.Sqrt(sh.R * sh.R - d * d);
                along = Math.Clamp(along, 0.0, L);
                Vec3 ep = a + dir * (float)along;
                double h = (ep - pos).Dot(up);
                best = new BodyHit(along / L, ep, h > (crouch ? sh.HeadYCrouch : sh.HeadY));
            }
            if (bigHead)
            {
                Vec3 hc = pos + up * (float)(sh.BigHeadY - (crouch ? 0.4 : 0.0));
                if (SegmentSphere(a, b, hc, sh.BigHeadR) is Vec3 hp)
                {
                    double t2 = a.DistanceTo(hp) / L;
                    if (best == null || t2 < best.Value.T)
                        best = new BodyHit(t2, hp, true);
                }
            }
            return best;
        }

        /// <summary>The shot's own seeded deviation (weapon_feel.gd shot_rng + game.gd:2059-2071 _wobble): a direction
        /// within `spread` radians of a, drawn from the (pid, shot number, ray) seed, so a predicting client and the
        /// server agree on every pellet. spread &lt;= 0: a itself (no draws).</summary>
        public static Vec3 Wobble(Vec3 a, double spread, GodotRng rng)
        {
            if (spread <= 0.0)
                return a;
            Vec3 side = a.Cross(GdVec.Up);
            if (side.LengthGd() < 0.01f)
                side = GdVec.Right;
            side = side.Normalized();
            Vec3 up = side.Cross(a).Normalized();
            double ang = rng.Randf() * GdMath.TAU;
            double mag = Math.Tan(spread * Math.Sqrt(rng.Randf()));
            return (a + (side * (float)Math.Cos(ang) + up * (float)Math.Sin(ang)) * (float)mag).Normalized();
        }
    }
}
