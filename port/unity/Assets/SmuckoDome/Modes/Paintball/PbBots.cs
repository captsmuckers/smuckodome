using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// scripts/modes/paintball/pb_bots.gd (card P4-PB-18): think 17-206, _go 216-232, _walkable 236-252 (IPbNavWorld for
    /// Core <see cref="PbNav"/>: knee, chest, head and two side rays), _los 347-352, _toward, _hover, _heckle 411-445. The
    /// same inputs a person sends (move, aim, buttons), so they play by the same rules. The waypoint graph, paths, cover
    /// spots and the nearest refill are Core's (PbNav).
    /// </summary>
    public static class PbBots
    {
        static readonly GdDict<string, double> RangePref = new GdDict<string, double> { ["marker"] = 13.0, ["slugger"] = 19.0, ["splatter"] = 5.0 };
        const double NavRepath = 1.2;

        /// <summary>pb_bots.gd mem (one per bot).</summary>
        public sealed class Mem
        {
            public double T, Scan, React, Seen, CoverT, Stuck, Unstick, Burst, PathT = -9.0, NavUntil = -1.0;
            public int Tgt;   // pid, 0 = none
            public Vec2 Err;
            public Vec3? Cover;
            public Vec3 LastPos, UnstickDir;
            public Vec3? PathGoal;
            public bool Crouchy, Head, InCover, Dunk;
            public int PreB;
            public List<int> Path = new List<int>();
            public string Hover = "";
        }

        sealed class NavWorld : IPbNavWorld
        {
            readonly PaintballMode M;
            public NavWorld(PaintballMode m) { M = m; }
            public bool Walkable(Vec3 a, Vec3 b) => PbBots.Walkable(M, a, b);
        }

        static double Skill(PaintballMode m, int pid)
        {
            var g = m.Game;
            string name = g.Roster.Players.Has(pid) ? g.Roster.Players[pid].Name : "";
            double? sk = g.Roster.Players.Has(pid) ? g.Roster.Players[pid].Skill : null;
            return BotRules.Skill(pid, name, sk, g.Rng);
        }

        /// <summary>pb_bots.gd:17-206 think.</summary>
        public static InputFrame Think(PaintballMode m, PlayerBody p, double dt)
        {
            int pid = p.PeerId;
            var g = m.Game.Rng;
            if (!m.BotMem.TryGetValue(pid, out var mem))
            {
                mem = new Mem { T = g.Randf() * 3.0, LastPos = p.Position, Crouchy = g.Randf() < 0.5, Head = g.Randf() < 0.12 };
                m.BotMem[pid] = mem;
            }
            mem.T += dt;
            double t = mem.T;
            if (m.IsOut(pid))
                return Heckle(m, p, mem);
            var s = m.Ps(pid);
            var wd = Guns.W(s.W);
            var eye = p.Position + Vec3.UnitY * 0.55f;
            // Who to shoot: re-scan a few times a second.
            mem.Scan -= dt;
            if (mem.Scan <= 0.0)
            {
                mem.Scan = 0.25;
                PlayerBody? best = null;
                double bd = 1e9;
                bool vis = false;
                foreach (var q in m.Players())
                {
                    if (q.Team == p.Team || q.Team < 0 || m.IsOut(q.PeerId))
                        continue;
                    double d = q.Position.DistanceTo(p.Position);
                    bool sees = Los(m, eye, q.Position + Vec3.UnitY * 0.2f);
                    double score = d - (sees ? 20.0 : 0.0);
                    if (score < bd)
                    {
                        bd = score;
                        best = q;
                        vis = sees;
                    }
                }
                int bpid = best != null ? best.PeerId : 0;
                if (bpid != mem.Tgt || (vis && mem.Seen <= 0.0))
                {
                    double sk = m.Lab == "" ? Skill(m, pid) : 0.7;   // (labs keep their tuned average)
                    mem.React = g.RandfRange(0.5, 0.9) * GdMath.Lerp(1.4, 0.65, sk);   // a beat before they shoot at someone new
                    double ex = g.RandfRange(-1, 1);
                    double ey = g.RandfRange(-1, 1);
                    double em = g.RandfRange(4.0, 7.0);
                    mem.Err = new Vec2((float)ex, (float)ey).Normalized() * (float)(em * GdMath.Lerp(1.35, 0.7, sk));
                    mem.Head = g.Randf() < 0.12;
                }
                mem.Tgt = bpid;
                mem.Seen = vis ? 1.0 : 0.0;
            }
            var tgt = mem.Tgt != 0 ? m.PlayerOf(mem.Tgt) : null;
            if (tgt == null)
                mem.Tgt = 0;
            int b = 0;
            var mv = Vec3.Zero;
            var a = p.AimFlat * 0.97f + new Vec3(0, -0.24f, 0);
            bool visible = tgt != null && mem.Seen > 0.0;
            double dist = tgt != null ? tgt.Position.DistanceTo(p.Position) : 99.0;
            double hp = s.Hp;
            int mag = s.Mag, res = s.Res;
            bool reloading = s.Rl > 0.0;
            // Aim: chest (sometimes the head), with an error that shrinks while they keep tracking.
            if (tgt != null)
            {
                var aimPt = tgt.Position + Vec3.UnitY * (mem.Head ? 0.6f : 0.1f);
                var to = aimPt - eye;
                var e = mem.Err;
                if (visible)
                {
                    mem.React = Math.Max(0.0, mem.React - dt);
                    double floorDeg = m.Lab != "" ? 1.8 : GdMath.Lerp(2.6, 1.3, Skill(m, pid));
                    e = e.MoveToward(e.Normalized() * (float)floorDeg, dt * 1.6);   // settles to ~1.3-2.6 deg by skill, never zero
                    mem.Err = e;
                }
                var dir = to.Normalized();
                var side = dir.Cross(Vec3.UnitY).Normalized();
                dir = dir.Rotated(Vec3.UnitY, GdMath.DegToRad(e.X + Math.Sin(t * 2.1 + pid) * 0.4));
                if (side.Length() > 0.1f)
                    dir = dir.Rotated(side, GdMath.DegToRad(e.Y * 0.5));
                a = dir.Normalized();
            }
            // Where to go
            bool wantCover = visible && (reloading || (hp < 45.0 && s.Hurt > m.Clock - 3.0) || (mag == 0 && res > 0));
            bool noPaint = mag == 0 && res == 0;
            var map = m.S.Map!;
            string bkey = "m|bucket" + p.Team;
            Vec3? bk = p.Team >= 0 && p.Team < map.Buckets.Count ? map.Buckets[p.Team] : (Vec3?)null;
            bool atBucket = bk != null && new Vec2(bk.Value.X - p.Position.X, bk.Value.Z - p.Position.Z).Length() < 2.0f;
            bool dunking = atBucket && res < wd.Reserve && (noPaint || mem.Dunk);
            if (dunking)
            {
                // At the bucket: look at it and hold LMB until the reserve is full (the click is the bucket's, not a shot)
                mem.Dunk = true;
                a = (bk!.Value + Vec3.UnitY * 0.68f - eye).Normalized();
                Hover(m, pid, mem, bkey);
                b |= 2;
            }
            else
            {
                if (mem.Dunk)
                    mem.Dunk = false;
                Hover(m, pid, mem, "");
            }
            if (dunking) { }
            else if (noPaint)
            {
                mv = Go(m, p, mem, PbNav.NearestRefill(map, p.Team, p.Position, m.S.Pickups));
                b |= 16;
            }
            else if (wantCover)
            {
                if (mem.Cover == null || mem.CoverT <= 0.0)
                {
                    var c = PbNav.CoverSpot(map, p.Team, p.Position, tgt?.Position);
                    mem.Cover = c.IsFinite() ? c : (Vec3?)null;
                    mem.CoverT = 2.5;
                    mem.InCover = false;
                    LabAdd(m, "_cover_moves");
                }
                mem.CoverT -= dt;
                if (mem.Cover is Vec3 cv)
                {
                    var toC = cv - p.Position;
                    toC.Y = 0f;
                    if (toC.Length() > 0.8f || Math.Abs(cv.Y - p.Position.Y) > 1.6f)
                    {
                        mv = Go(m, p, mem, cv);
                        b |= toC.Length() > 3.0f ? 16 : 0;
                    }
                    else
                    {
                        b |= 256;   // duck
                        if (!mem.InCover)
                        {
                            mem.InCover = true;
                            LabAdd(m, "_cover_reached");
                        }
                    }
                }
            }
            else if (tgt != null)
            {
                mem.Cover = null;
                double pref = RangePref.Get(s.W, 12.0);
                var f = tgt.Position - p.Position;
                f.Y = 0f;
                f = f.Normalized();
                var strafe = new Vec3(-f.Z, 0, f.X) * (float)Math.Sin(t * 1.1 + pid * 0.7);
                if (!visible)
                {
                    mv = Go(m, p, mem, tgt.Position) + strafe * 0.3f;
                    if (dist > 14.0)
                        b |= 16;
                }
                else if (dist > pref + 4.0)
                    mv = f * 0.8f + strafe * 0.5f;
                else if (dist < pref - 4.0)
                    mv = -f * 0.6f + strafe * 0.6f;
                else
                    mv = strafe * 0.8f;
                // A weapon pickup close by: go get it (the marker is just the starter)
                if (s.W == "marker" && s.Hurt < m.Clock - 2.0)
                    foreach (var pk in m.S.Pickups)
                    {
                        var pe = pk.Ent != null ? m.EntOf(pk.Ent.Eid) : null;
                        if (pe != null && pk.Kind != "jug" && pe.Position.DistanceTo(p.Position) < 7.0f)
                        {
                            mv = Go(m, p, mem, pe.Position);
                            break;
                        }
                    }
                // Low on reserve: a jug close by
                if (res < wd.Mag)
                    foreach (var pk in m.S.Pickups)
                    {
                        var pe = pk.Ent != null ? m.EntOf(pk.Ent.Eid) : null;
                        if (pk.Kind == "jug" && pe != null && pe.Position.DistanceTo(p.Position) < 8.0f)
                            mv = Go(m, p, mem, pe.Position);
                    }
            }
            mv = mv.LimitLength(1.0);
            // Shooting: once they've reacted, in bursts, while in range.
            if (dunking) { }
            else if (visible && !reloading && mem.React <= 0.0 && dist < wd.Range * 0.85 && mag > 0)
            {
                mem.Burst += dt;
                double cyc = GdMath.FMod(mem.Burst, 1.3);
                if (s.W != "marker" || cyc < 0.6)
                    b |= 2;
                if (dist > 9.0 && s.W != "splatter")
                {
                    b |= 4;   // aim down sights
                    if (mem.Crouchy && mv.Length() < 0.9f)
                    {
                        b |= 256;
                        mv *= 0.3f;
                    }
                }
            }
            else if (!visible)
                mem.Burst = 0.0;
            // Reload: dry, or nobody around and not full
            if (!reloading && res > 0 && (mag == 0 || (!visible && mag < wd.Mag * 0.6)))
                b |= (mem.PreB & 128) == 0 ? 128 : 0;
            // Unstick: walking into something
            double moved = p.Position.DistanceTo(mem.LastPos);
            mem.LastPos = p.Position;
            if (mv.Length() > 0.5f && moved < 0.6 * dt)
                mem.Stuck += dt;
            else
                mem.Stuck = Math.Max(0.0, mem.Stuck - dt);
            if (mem.Stuck > 0.8)
            {
                mem.Stuck = 0.0;
                mem.Path = new List<int>();
                mem.NavUntil = m.Clock + 2.5;
                LabAdd(m, "_unsticks");
                mem.Unstick = 0.7;
                mem.UnstickDir = new Vec3(-mv.Z, 0, mv.X) * (g.Randf() < 0.5 ? 1.0f : -1.0f);
            }
            if (mem.Unstick > 0.0)
            {
                mem.Unstick -= dt;
                mv = mem.UnstickDir * 0.9f + mv * 0.3f;
                b |= mem.Unstick > 0.6 ? 1 : 0;
            }
            // Now and then: a slide into cover (sprint, then crouch)
            if ((b & 16) != 0 && wantCover && GdMath.FMod(t + pid, 4.0) < 0.05)
                b |= 256;
            mem.PreB = b;
            return new InputFrame { Move = new Vec2(mv.X, mv.Z), Aim = a.Normalized(), Held = (Buttons)b, CamOrigin = GdVec.Inf };
        }

        static void LabAdd(PaintballMode m, string key)
            => m.S.LabM[key] = (m.S.LabM.TryGetValue(key, out var v) ? Convert.ToInt64(v) : 0L) + 1;

        /// <summary>pb_bots.gd:216-232 _go: straight if the way is clear, else toward the next waypoint.</summary>
        static Vec3 Go(PaintballMode m, PlayerBody p, Mem mem, Vec3 goal)
        {
            var map = m.S.Map!;
            var nav = map.Nav;
            var from = p.Position + new Vec3(0, -0.85f, 0);   // feet
            bool forced = m.Clock < mem.NavUntil;   // just got stuck going straight
            var w = new NavWorld(m);
            if (nav.Count == 0 || (!forced && Math.Abs(goal.Y - from.Y) < 1.4f && Walkable(m, from, goal)))
            {
                mem.Path = new List<int>();
                return Toward(p, goal);
            }
            var path = mem.Path;
            if (path.Count == 0 || m.Clock - mem.PathT > NavRepath || (mem.PathGoal ?? GdVec.Inf).DistanceTo(goal) > 3.0f)
            {
                path = PbNav.Path(map, w, from, goal);
                mem.Path = path;
                mem.PathT = m.Clock;
                mem.PathGoal = goal;
            }
            while (path.Count > 0)
            {
                var wp = nav[path[0]];
                double dxz = new Vec2(wp.X - from.X, wp.Z - from.Z).Length();
                if (dxz < 0.9 && Math.Abs(wp.Y - from.Y) < 1.2f)
                {
                    path.RemoveAt(0);
                    continue;
                }
                if (path.Count > 1 && dxz < 3.0 && Walkable(m, from, nav[path[1]]))
                {
                    path.RemoveAt(0);   // the next one is in sight already: cut the corner
                    continue;
                }
                break;
            }
            if (path.Count == 0)
                return Toward(p, goal);
            var tw = nav[path[0]] - p.Position;
            tw.Y = 0f;
            return tw.Length() > 0.05f ? tw.Normalized() : Vec3.Zero;
        }

        static readonly List<int> _ex = new List<int>();

        static List<int> PlayerEids(PaintballMode m)
        {
            _ex.Clear();
            foreach (var q in m.Players()) _ex.Add(q.Eid);
            return _ex;
        }

        /// <summary>pb_bots.gd:236-252 _walkable: can a body walk from a to b (feet points) in a straight line?</summary>
        public static bool Walkable(PaintballMode m, Vec3 a, Vec3 b)
        {
            var d = b - a;
            d.Y = 0f;
            if (d.Length() < 0.2f)
                return true;
            var side = new Vec3(-d.Z, 0, d.X).Normalized() * 0.3f;
            var ex = PlayerEids(m);
            var offs = new[] { (Vec3.UnitY * 0.45f, Vec3.Zero), (Vec3.UnitY * 1.3f, Vec3.Zero), (Vec3.UnitY * 1.75f, Vec3.Zero),
                (Vec3.UnitY * 0.6f, side), (Vec3.UnitY * 0.6f, -side) };
            foreach (var (o0, o1) in offs)
            {
                var hit = m.Game.Physics.Ray(a + o0 + o1, b + o0 + o1, 1u | 2u, ex);
                if (hit is RayHit h && !(h.Entity is EntityBase e && !(e is PlayerBody) && !e.Freeze && e.Mass < 40.0f))
                    return false;
            }
            return true;
        }

        /// <summary>pb_bots.gd:347-352 _los.</summary>
        static bool Los(PaintballMode m, Vec3 from, Vec3 to)
        {
            var hit = m.Game.Physics.Ray(from, to, 1u, PlayerEids(m));
            return hit == null || (hit.Value.Entity is EntityBase e && !e.Freeze && e.Mass < 25.0f);
        }

        static Vec3 Toward(PlayerBody p, Vec3 pos)
        {
            var d = pos - p.Position;
            d.Y = 0f;
            return d.Length() > 0.3f ? d.Normalized() : Vec3.Zero;
        }

        /// <summary>pb_bots.gd:363-371 _hover: tell the world buttons what this bot aims at (server side).</summary>
        static void Hover(PaintballMode m, int pid, Mem mem, string key)
        {
            if (mem.Hover == key)
                return;
            mem.Hover = key;
            ((GameSession)m.Game).Buttons?.AimAt(pid, key);
        }

        /// <summary>pb_bots.gd:411-445 _heckle: out of the round, on the deck: grab a water balloon and lob it.</summary>
        static InputFrame Heckle(PaintballMode m, PlayerBody p, Mem mem)
        {
            PlayerBody? best = null;
            double bd = 1e9;
            foreach (var q in m.Players())
                if (q.Team != p.Team && !m.IsOut(q.PeerId))
                {
                    double d = q.Position.DistanceTo(p.Position);
                    if (d < bd)
                    {
                        bd = d;
                        best = q;
                    }
                }
            var mv = Vec2.Zero;
            var a = new Vec3(0, -0.37f, -1);
            int b = 0;
            if (p.GrabTarget is EntityBase gt && gt.Valid)
            {
                if (best != null && GdMath.FMod(mem.T + p.PeerId * 0.5, 1.5) < 0.1)
                {
                    var tb = best.Position - p.Position;
                    a = (new Vec3(tb.X, 0, tb.Z).Normalized() + Vec3.UnitY * 0.2f).Normalized();
                    b = 2 | 4;
                }
                else
                    b = 2;
            }
            else
            {
                EntityBase? nb = null;
                double nd = 1e9;
                foreach (var bl in m.Balloons)
                {
                    if (!bl.Valid)
                        continue;
                    double dd = bl.Position.DistanceTo(p.Position);
                    if (dd < nd)
                    {
                        nd = dd;
                        nb = bl;
                    }
                }
                if (nb != null)
                {
                    var tb = nb.Position - p.Position;
                    mv = new Vec2(tb.X, tb.Z).Normalized() * (nd > 0.9 ? 1.0f : 0.2f);
                    a = new Vec3(tb.X, -0.5f, tb.Z).Normalized();
                    b = nd < 1.6 ? 2 : 0;
                }
            }
            return new InputFrame { Move = mv, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf };
        }
    }
}
