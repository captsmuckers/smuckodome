using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>crowd.gd:50 a lure: [pos, radius, time left, kind] (mutated in place: its time runs down).</summary>
    public sealed class DlLure
    {
        public Vector2 Pos;
        public double R;
        public double T;
        public string Kind = "";
    }

    /// <summary>
    /// Card P4-DL-13: crowd.gd:264-482: pursuit, the grid / free moves, facing, separation, damage, kill, blast.
    /// Gate: DeadlineCrowdTests.Sessions (with card P4-DL-12's half).
    /// </summary>
    public sealed partial class CrowdSim
    {
        /// <summary>crowd.gd:264-334</summary>
        public void Pursue(DlZed d, double dt)
        {
            var p = new Vector2((float)d.X, (float)d.Z);
            double spd = d.Spd;
            DlLure? lure = d.K != (int)ZKind.Ceo ? LureAt(p) : null;
            if (lure != null)
            {
                Vector2 lp = lure.Pos;
                if (p.DistanceTo(lp) < 1.0 && lure.Kind == "cake")
                {
                    d.St = SEat;
                    d.Eat = lure.T;
                    d.T = 0.0;
                    return;
                }
                MoveGrid(d, (lp - p).Normalized(), spd * 1.15, dt);
                return;
            }
            var nt = NearestTarget(d.X, d.Z);
            double td = nt.Dist;
            if (nt.Target == null)
            {
                d.Far += dt;
                Idle(d, dt);
                return;
            }
            var tgt = nt.Target.Value;
            d.Far = td > 30.0 ? d.Far + dt : 0.0;
            d.Tgt = tgt.Pid;
            Vector2 tp = tgt.Pos;
            double reach = 1.05 + (d.R - 0.42);
            if (td < reach + 0.15 && d.Cd <= 0.0)
            {
                switch (d.K)
                {
                    case (int)ZKind.Reply:
                        Mode.CrowdPop(d, d.Tgt);
                        return;
                    case (int)ZKind.Manager:
                        if (Mode.CrowdGrabStart(d, d.Tgt))
                        {
                            d.St = SGrab;
                            d.T = 0.0;
                            return;
                        }
                        break;
                }
                d.St = SAttack;
                d.T = 0.0;
                Face(d, tp - p, 1.0);
                return;
            }
            if (d.K == (int)ZKind.ItGuy && d.Chair && d.Cd <= 0.0 && td < 12.0 && td > 2.5 && Mode.CrowdSees(d, tgt.Pid))
            {
                d.St = SCharge;
                d.Dir = (tp - p).Normalized();
                d.T = 0.0;
                d.Hit = new GdDict<int, bool>();
                Face(d, d.Dir, 1.0);
                Mode.CrowdChargeStart(d);
                return;
            }
            if (d.K == (int)ZKind.Ceo)
                Mode.CrowdBoss(d, tgt.Pid, td, dt);
            Vector2 dir;
            int c = Floor.CellAt(d.X, d.Z);
            int fd = c >= 0 && c < Flow.Length ? Flow[c] : (1 << 20);
            if (fd <= 2 && td < 3.0)
                dir = (tp - p).Normalized();
            else
            {
                dir = Grid.Downhill(Flow, d.X, d.Z);
                if (dir == Vector2.Zero && fd == 0)
                    dir = (tp - p).Normalized();
            }
            if (td < reach - 0.2)
                dir = Vector2.Zero;
            MoveGrid(d, dir, spd, dt);
            if (new Vector2((float)d.Sx, (float)d.Sz).DistanceTo(p) > 0.8)
            {
                d.Sx = d.X;
                d.Sz = d.Z;
                d.Stuck = 0.0;
            }
            else if (td > 2.5)
                d.Stuck += dt;
        }

        /// <summary>crowd.gd:337-343</summary>
        public void Idle(DlZed d, double dt)
        {
            int r = Floor.RoomAt(d.X, d.Z);
            if (r < 0)
                return;
            Vector2 c = Floor.RoomCenter(r);
            var p = new Vector2((float)d.X, (float)d.Z);
            if (c.DistanceTo(p) > 2.0)
                MoveGrid(d, (c - p).Normalized(), d.Spd * 0.5, dt);
        }

        /// <summary>crowd.gd:346-353</summary>
        public void MoveGrid(DlZed d, Vector2 dir, double spd, double dt)
        {
            if (dir == Vector2.Zero)
                return;
            Vector2 mv = dir * (float)spd * (float)dt;
            Vector2 np = Grid.Slide(d.X, d.Z, mv.X, mv.Y, d.R * 0.7);
            d.X = np.X;
            d.Z = np.Y;
            Face(d, dir, dt);
        }

        /// <summary>crowd.gd:356-365</summary>
        public void MoveFree(DlZed d, Vector2 to, double spd, double dt)
        {
            var p = new Vector2((float)d.X, (float)d.Z);
            Vector2 dir = to - p;
            if (dir.LengthGd() < 0.01)
                return;
            dir = dir.Normalized();
            p += dir * (float)Math.Min(spd * dt, p.DistanceTo(to));
            d.X = p.X;
            d.Z = p.Y;
            Face(d, dir, dt);
        }

        /// <summary>crowd.gd:368-373</summary>
        public void Face(DlZed d, Vector2 dir, double dt)
        {
            if (dir.X * dir.X + dir.Y * dir.Y < 0.0001)
                return;
            double want = Math.Atan2(-dir.X, -dir.Y);
            d.Yaw = GdMath.LerpAngle(d.Yaw ?? 0.0, want, GdMath.Clamp(dt * 10.0, 0.0, 1.0));
        }

        /// <summary>crowd.gd:376-399</summary>
        public void Separate(double dt)
        {
            var list = Z.Values();
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (a.St == SClimb || a.St == SDrop)
                    continue;
                for (int j = i + 1; j < list.Count; j++)
                {
                    var b = list[j];
                    if (b.St == SClimb || b.St == SDrop)
                        continue;
                    double dx = b.X - a.X;
                    double dz = b.Z - a.Z;
                    double want = (a.R + b.R) * 0.85;
                    double d2 = dx * dx + dz * dz;
                    if (d2 >= want * want || d2 < 0.000001)
                        continue;
                    double dd = Math.Sqrt(d2);
                    double push = (want - dd) * 0.5 * Math.Min(1.0, dt * 12.0);
                    double nx = dx / dd;
                    double nz = dz / dd;
                    double wa = a.K == (int)ZKind.Ceo ? 0.15 : 1.0;
                    double wb = b.K == (int)ZKind.Ceo ? 0.15 : 1.0;
                    Nudge(a, -nx * push * wa, -nz * push * wa);
                    Nudge(b, nx * push * wb, nz * push * wb);
                }
            }
        }

        /// <summary>crowd.gd:402-410</summary>
        public void Nudge(DlZed d, double dx, double dz)
        {
            if (d.St == SOut || d.St == STear || d.St == SSwipe)
            {
                d.X += dx;
                d.Z += dz;
                return;
            }
            Vector2 np = Grid.Slide(d.X, d.Z, dx, dz, d.R * 0.7);
            d.X = np.X;
            d.Z = np.Y;
        }

        /// <summary>crowd.gd:411-440 0 nothing, 1 hit, 2 killed; a blast may take an INTERN's legs (one randf).</summary>
        public int Damage(int id, double dmg, Vector2 push, int by, string how, double stun = 0.0)
        {
            if (!Z.TryGetValue(id, out var d))
                return 0;
            d.Hp -= dmg;
            if (d.St == SGrab)
                d.DmgGrab += dmg;
            double weight = d.K == (int)ZKind.Ceo ? 0.25 : (d.K == (int)ZKind.Manager ? 0.6 : 1.0);
            d.Vx += push.X * weight;
            d.Vz += push.Y * weight;
            if (stun > 0.0 && d.K != (int)ZKind.Ceo
                && (d.St == SWalk || d.St == SAttack || d.St == SCrawl || d.St == SEat || d.St == SStagger))
            {
                d.St = SStagger;
                d.Stun = Math.Max(stun * weight, d.St == SStagger ? d.Stun : 0.0);
                d.T = 0.0;
            }
            if (d.Hp <= 0.0)
            {
                Kill(id, push, by, how);
                return 2;
            }
            if (how == "boom" && dmg > 0.0 && by > 0 && (d.Legs ?? true) && d.K == (int)ZKind.Intern
                && d.Hp <= d.Max * CrowdTables.CrawlHp
                && (d.St == SWalk || d.St == SAttack || d.St == SStagger || d.St == SEat)
                && Rand.Randf() < CrowdTables.CrawlChance)
            {
                d.Legs = false;
                d.Spd = Math.Min(d.Spd, CrowdTables.CrawlSpd);
                d.St = SStagger;
                d.Stun = Math.Max(d.Stun, 0.8);
                d.T = 0.0;
                Crawlers += 1;
                Mode.CrowdLegless(d);
            }
            return 1;
        }

        /// <summary>crowd.gd:443-465 (the death goes into the next packet).</summary>
        public void Kill(int id, Vector2 push, int by, string how, bool quiet = false)
        {
            if (!Z.TryGetValue(id, out var d))
                return;
            Z.Remove(id);
            Deaths.Add((byte)(id & 255));
            Deaths.Add((byte)((id >> 8) & 255));
            if (!quiet)
            {
                Deaths.Add((byte)(int)(GdMath.FPosMod(Math.Atan2(push.X, push.Y), GdMath.TAU) / GdMath.TAU * 255.0));
                Deaths.Add((byte)GdMath.ClampI((long)(push.LengthGd() * 10.0), 0, 255));
                NDeaths += 1;
                Mode.CrowdDied(d, by, how, push);
            }
            else
            {
                Deaths.Add(0);
                Deaths.Add(255);
                NDeaths += 1;
            }
        }

        /// <summary>crowd.gd:468-479 the ids it touched.</summary>
        public List<int> Blast(Vector2 p, double r, double dmg, double push, int by, string how, double stun = 0.6)
        {
            var hit = new List<int>();
            foreach (int id in Z.Keys())
            {
                var d = Z[id];
                var q = new Vector2((float)d.X, (float)d.Z);
                double dd = q.DistanceTo(p);
                if (dd < r + d.R)
                {
                    Vector2 dir = dd > 0.01 ? (q - p).Normalized() : new Vector2(1f, 0f);
                    hit.Add(id);
                    Damage(id, dmg, dir * (float)push * (float)(1.0 - 0.5 * dd / (r + d.R)), by, how, stun);
                }
            }
            return hit;
        }

        /// <summary>crowd.gd:514-516 every coworker vanishes quietly.</summary>
        public void ClearAll()
        {
            foreach (int id in Z.Keys())
                Kill(id, Vector2.Zero, 0, "", true);
        }
    }
}
