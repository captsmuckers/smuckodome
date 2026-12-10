using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group A2 (P4-CC-03): the fire side of the launcher: golden rockets on the court, the muzzle, aim
    /// candidates, firing and launching, a body's capsule axis and the segment maths the hit tests use.</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:934-946 _give_rocket with its _dirty mark.</summary>
        public static bool GiveRocket(CcState s, CcPlayer st)
        {
            bool ok = GiveRocket(st);
            if (ok)
                s.Dirty = true;
            return ok;
        }

        /// <summary>The players() order (game.players_by_peer values).</summary>
        static List<CcBody> Players(CcRoster r) => r.Bodies.Values();

        /// <summary>game.gd:949-971 _tick_golds: a human (not in the beat) within 1.1 m of a golden rocket picks it up
        /// if the launcher has room.</summary>
        public static void TickGolds(CcCtx c)
        {
            var s = c.S;
            if (s.Golds.Count == 0)
                return;
            var keep = new List<(Vector3 Pos, int Team)>();
            foreach (var g in s.Golds)
            {
                Vector3 gp = g.Pos;
                bool taken = false;
                foreach (var p in Players(c.R))
                {
                    var st = Ensure(s, p.Pid);
                    if (st.Form != 0 || st.Beat > 0.0)
                        continue;
                    if (p.Pos.DistanceTo(gp + GdVec.Up * 0.5f) < 1.1 && GiveRocket(s, st))
                    {
                        st.Gold = st.Gold + 1;
                        taken = true;
                        AudioAtAll(c, "jingle", gp, 0.5);
                        break;
                    }
                }
                if (!taken)
                    keep.Add(g);
            }
            if (keep.Count != s.Golds.Count)
            {
                s.Golds = keep;
                s.Dirty = true;
            }
        }

        /// <summary>game.gd:2198-2199 Audio_at_all: a 3D sound on every peer (_fx_all "_c_sound").</summary>
        public static void AudioAtAll(CcCtx c, string ev, Vector3 pos, double size = 1.0) => c.Ev.Fx("_c_sound", ev, pos, size);

        /// <summary>game.gd:1020-1021 _muzzle.</summary>
        public static Vector3 Muzzle(CcBody p) => p.Pos + GdVec.Up * 0.5f + p.AimFlat * 0.55f;

        /// <summary>game.gd:1024-1030 _cands: the humans (not in the beat) the aim assist may pick: (position, team).</summary>
        public static List<(Vector3 Pos, int Team)> Cands(CcCtx c)
        {
            var o = new List<(Vector3 Pos, int Team)>();
            foreach (var p in Players(c.R))
            {
                var st = Ensure(c.S, p.Pid);
                if (st.Form == 0 && st.Beat <= 0.0)
                    o.Add((p.Pos, p.Team));
            }
            return o;
        }

        /// <summary>game.gd:1033-1045 _fire: a shot along aim_dir (a golden one if the player has one), the reload, the
        /// facing, the recoil impulse.</summary>
        public static void Fire(CcCtx c, CcBody p, CcPlayer st)
        {
            var s = c.S;
            Vector3 dir = AimDir(Muzzle(p), p.Aim, p.Team, Cands(c));
            bool gold = st.Gold > 0;
            if (gold)
                st.Gold = st.Gold - 1;
            st.Tube = 0;
            st.Reload = Reload;
            s.Dirty = true;
            s.Shots += 1;
            var fl = new Vector3(dir.X, 0, dir.Z);
            p.Facing = fl.LengthGd() > 0.1 ? fl.Normalized() : p.Facing;
            Launch(c, p.Pid, Muzzle(p), dir * (float)RSpeed, p.Team, gold);
            Impulse(c, p, -dir * 30.0f);
        }

        /// <summary>p.apply_central_impulse (the engine applies it).</summary>
        static void Impulse(CcCtx c, CcBody p, Vector3 v) => c.Ev.Add("imp", p.Pid, v);

        /// <summary>game.gd:1049-1056 launch: a rocket starts flying (server). Returns its id. soft = a ROCKET RAIN
        /// rocket (the caller's rockets[-1]["soft"] = true, game.gd:4077).</summary>
        public static int Launch(CcCtx c, int by, Vector3 pos, Vector3 vel, int team, bool gold = false, bool soft = false)
        {
            var s = c.S;
            var r = new CcRocket { Id = s.Rid, Pos = pos, Vel = vel, Team = team, By = by, T = 0.0, Gold = gold, Soft = soft };
            s.Rid += 1;
            s.Rockets.Add(r);
            c.Ev.Fx("_c_rocket", r.Id, pos, vel, team, gold);
            return r.Id;
        }

        /// <summary>game.gd:1130-1134 _axis: the capsule axis of a body (low when it lies flat: dives go under rockets).</summary>
        public static (Vector3 Lo, Vector3 Hi) Axis(CcBody p, CcPlayer st)
        {
            Vector3 up = p.Up;
            double lo = st.Form == 0 ? 0.5 : 0.15;
            double hi = st.Form == 0 ? 0.6 : 0.2;
            return (p.Pos - up * (float)lo, p.Pos + up * (float)hi);
        }

        /// <summary>game.gd:1137-1139 _seg_seg_dist.</summary>
        public static double SegSegDist(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            var (a, b) = ClosestPointsBetweenSegments(p1, q1, p2, q2);
            return a.DistanceTo(b);
        }

        const float CmpEpsilon = 0.00001f;

        /// <summary>Geometry3D.get_closest_points_between_segments (Godot 4.7, float32; David Eberly's algorithm).</summary>
        public static (Vector3 Ps, Vector3 Qt) ClosestPointsBetweenSegments(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1)
        {
            Vector3 p = p1 - p0;
            Vector3 q = q1 - q0;
            Vector3 r = p0 - q0;
            float a = p.Dot(p);
            float b = p.Dot(q);
            float c = q.Dot(q);
            float d = p.Dot(r);
            float e = q.Dot(r);
            float s;
            float t;
            float det = a * c - b * b;
            if (det > CmpEpsilon)
            {
                float bte = b * e;
                float ctd = c * d;
                if (bte <= ctd)
                {
                    if (e <= 0.0f)
                    {
                        s = -d >= a ? 1 : (-d > 0.0f ? -d / a : 0.0f);
                        t = 0.0f;
                    }
                    else if (e < c)
                    {
                        s = 0.0f;
                        t = e / c;
                    }
                    else
                    {
                        float bmd = b - d;
                        s = bmd >= a ? 1 : (bmd > 0.0f ? bmd / a : 0.0f);
                        t = 1;
                    }
                }
                else
                {
                    s = bte - ctd;
                    if (s >= det)
                    {
                        if (b + e <= 0.0f)
                        {
                            float nd = -d;
                            s = nd <= 0.0f ? 0.0f : (nd < a ? nd / a : 1);
                            t = 0.0f;
                        }
                        else if (b + e < c)
                        {
                            s = 1;
                            t = (b + e) / c;
                        }
                        else
                        {
                            float bmd = b - d;
                            s = bmd <= 0.0f ? 0.0f : (bmd < a ? bmd / a : 1);
                            t = 1;
                        }
                    }
                    else
                    {
                        float ate = a * e;
                        float btd = b * d;
                        if (ate <= btd)
                        {
                            float nd = -d;
                            s = nd <= 0.0f ? 0.0f : (nd >= a ? 1 : nd / a);
                            t = 0.0f;
                        }
                        else
                        {
                            t = ate - btd;
                            if (t >= det)
                            {
                                float bmd = b - d;
                                s = bmd <= 0.0f ? 0.0f : (bmd >= a ? 1 : bmd / a);
                                t = 1;
                            }
                            else
                            {
                                s /= det;
                                t /= det;
                            }
                        }
                    }
                }
            }
            else
            {
                if (e <= 0.0f)
                {
                    s = -d <= 0.0f ? 0.0f : (-d >= a ? 1 : -d / a);
                    t = 0.0f;
                }
                else if (e >= c)
                {
                    s = b - d <= 0.0f ? 0.0f : (b - d >= a ? 1 : (b - d) / a);
                    t = 1;
                }
                else
                {
                    s = 0.0f;
                    t = e / c;
                }
            }
            return (p0 * (1 - s) + p1 * s, q0 * (1 - t) + q1 * t);
        }

        /// <summary>Geometry3D.get_closest_point_to_segment (Godot 4.7, float32).</summary>
        public static Vector3 ClosestPointToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 p = point - a;
            Vector3 n = b - a;
            float l2 = n.LengthSquared();
            if (l2 < 1e-20f)
                return a;
            float d = n.Dot(p) / l2;
            if (d <= 0.0f)
                return a;
            if (d >= 1.0f)
                return b;
            return a + n * d;
        }
    }
}
