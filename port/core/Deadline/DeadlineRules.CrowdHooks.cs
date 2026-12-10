using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-19: the crowd's callbacks into the mode, game.gd:4009-4219 (the rules are the crowd's <see cref="ICrowdMode"/>).
    /// Golden: deadline_hooks/sessions (tools/port_export/deadline_hooks.gd, card P4-DL-11); gate:
    /// DeadlineCrowdHookTests.Sessions. CrowdSees (a ray: Host.Ray) and CrowdBoss (throws desk props) have no golden: the
    /// engine mode's labs cover them (P4-DL-32, 54).
    /// </summary>
    public sealed partial class DeadlineRules : ICrowdMode
    {
        /// <summary>mode.boards for the crowd (plumbing).</summary>
        public IList<int> Boards => S.Boards;

        /// <summary>game.gd:4009-4011</summary>
        public void TearBoard(int w, DlZed d)
        {
            S.Boards[w] = Math.Max(0, S.Boards[w] - 1);
            Host.Sound("impact", new Vector3((float)d.X, 1.0f, (float)d.Z), 0.7, 0.9);
        }

        /// <summary>game.gd:4014-4015</summary>
        public void CrowdLanded(DlZed d) => Host.Sound("impact_heavy", new Vector3((float)d.X, 0.5f, (float)d.Z), 0.6, 1.1);

        /// <summary>game.gd:4018-4027</summary>
        public void CrowdAttack(DlZed d)
        {
            Host.Sound("dl_swipe", new Vector3((float)d.X, 1.2f, (float)d.Z), 0.9, 1.25 - 0.1 * CrowdTables.Kinds[d.K].Scale);
            var p = Host.Body(d.Tgt);
            if (p == null)
                return;
            double reach = 1.5 + d.R;
            var to = new Vector2(p.Pos.X, p.Pos.Z);
            var at = new Vector2((float)d.X, (float)d.Z);
            if (to.DistanceTo(at) <= reach)
            {
                HurtKind = CrowdTables.KindNames[d.K];
                Hurt(d.Tgt, 1, at);
            }
        }

        /// <summary>game.gd:4031-4039</summary>
        public void CrowdSwipe(DlZed d)
        {
            Host.Sound("dl_swipe", new Vector3((float)d.X, 1.2f, (float)d.Z), 0.9, 1.0);
            var p = Host.Body(d.Tgt);
            if (p == null)
                return;
            var at = new Vector2((float)d.X, (float)d.Z);
            if (new Vector2(p.Pos.X, p.Pos.Z).DistanceTo(at) <= CrowdTables.SwipeR + 0.2)
            {
                HurtKind = "WINDOW";
                Hurt(d.Tgt, 1, at, 0.2, 2.5);
                S.Swipes += 1;
            }
        }

        /// <summary>game.gd:4042-4043</summary>
        public void CrowdPop(DlZed d, int pid) => Crowd.Kill(d.Id, Vector2.Zero, 0, "pop");

        /// <summary>game.gd:4047-4066 REPLY-ALL's paper blast (DlBody.Eliminated bodies are skipped).</summary>
        public void ReplyAll(DlZed d, int by)
        {
            var at = new Vector2((float)d.X, (float)d.Z);
            Crowd.Blast(at, 4.0, 0.0, 8.0, by, "boom", 1.2);
            int knocked = 0;
            foreach (var q in Host.Players())
            {
                if (q.Eliminated)
                    continue;
                Vector2 rel = new Vector2(q.Pos.X, q.Pos.Z) - at;
                float dist = rel.LengthGd();
                if (dist < 4.0)
                {
                    Vector2 dir = dist > 0.05 ? rel / dist : new Vector2(1f, 0f);
                    Host.Impulse(q.Pid, 0, new Vector3(dir.X, 0.8f, dir.Y) * 7.5f * (float)q.Mass);
                    Host.Knock(q.Pid, 1.3);
                    if (q.Pid != by)
                        knocked += 1;
                }
            }
            if (by > 0 && S.Pl.Has(by) && knocked > 0)
                S.Pl[by].Blame = S.Pl[by].Blame + knocked;
            Host.Boom(0, new Vector3((float)d.X, 1.0f, (float)d.Z), "reply");
            if (knocked > 0)
                Host.Announce("POP!", false);
        }

        /// <summary>game.gd:4070-4096</summary>
        public bool CrowdGrabStart(DlZed d, int tgt)
        {
            S.Pl.TryGetValue(tgt, out var s);
            var p = Host.Body(tgt);
            if (s == null || p == null || s.St != DlSt.Up || s.GrabbedBy != 0)
                return false;
            s.GrabbedBy = d.Id;
            d.Grab = tgt;
            d.DmgGrab = 0.0;
            var best = new Vector2((float)d.X, (float)d.Z);
            int bd = 1 << 20;
            int[] from = Grid.Bfs(new[] { Crowd.WalkCell(new Vector2((float)d.X, (float)d.Z)) });
            for (int w = 0; w < Floor.Windows.Length; w++)
            {
                if (!S.RoomOpen[Floor.Windows[w].Room])
                    continue;
                var g = Floor.WindowGeo(w);
                Vector2 inside = g[0] - g[1] * 0.9f;
                int c = Crowd.WalkCell(inside);
                if (c >= 0 && from[c] < bd)
                {
                    bd = from[c];
                    best = inside;
                }
            }
            d.DragTo = best;
            d.DragField = Grid.Bfs(new[] { Crowd.WalkCell(best) });
            d.DragT = 0.0;
            Host.Announce(GdFormat.F("%s GRABBED", s.Name), false);
            return true;
        }

        /// <summary>game.gd:4099-4134</summary>
        public bool CrowdGrabTick(DlZed d, double dt)
        {
            int pid = d.Grab;
            S.Pl.TryGetValue(pid, out var s);
            var p = Host.Body(pid);
            bool free = s == null || p == null || s.St != DlSt.Up || d.DmgGrab >= 0.3 * d.Max;
            if (!free)
            {
                Vector2 to = d.DragTo ?? Vector2.Zero;
                var at = new Vector2((float)d.X, (float)d.Z);
                Vector2 dir = to - at;
                d.DragT = (d.DragT ?? 0.0) + dt;
                if (dir.LengthGd() < 0.7 || d.DragT > 12.0)
                {
                    s!.GrabbedBy = 0;
                    d.Grab = 0;
                    HurtKind = "DRAGGED";
                    Hurt(pid, 1, at, 1.2, 6.0);
                    return false;
                }
                dir = dir.Normalized();
                if (d.DragField != null && at.DistanceTo(to) > 1.5)
                {
                    Vector2 fdir = Grid.Downhill(d.DragField, d.X, d.Z);
                    if (fdir != Vector2.Zero)
                        dir = fdir.Normalized();
                }
                Vector2 np = Grid.Slide(d.X, d.Z, dir.X * 1.0 * dt, dir.Y * 1.0 * dt, 0.3);
                d.X = np.X;
                d.Z = np.Y;
                d.Yaw = Math.Atan2(dir.X, dir.Y);
                Vector3 hold = new Vector3((float)d.X, p!.Pos.Y, (float)d.Z) - new Vector3(dir.X, 0f, dir.Y) * 0.8f;
                Vector3 pull = hold - p.Pos;
                pull.Y = 0f;
                float m = (float)p.Mass;
                Host.Force(pid, pull * m * 30.0f - new Vector3(p.Vel.X, 0f, p.Vel.Z) * m * 4.0f);
                // p.knocked = maxf(p.knocked, 0.1): IDeadlineHost has no setter; the body view carries it this tick.
                p.Knocked = Math.Max(p.Knocked, 0.1);
                return true;
            }
            if (s != null)
                s.GrabbedBy = 0;
            d.Grab = 0;
            return false;
        }

        /// <summary>game.gd:4137-4143 a ray at waist height from the coworker to the target (Host.Ray).</summary>
        public bool CrowdSees(DlZed d, int tgt)
        {
            var p = Host.Body(tgt);
            // (crowd.gd passes [pid, pos] from its targets; the body's position is the same point this tick)
            Vector2 tp = p != null ? new Vector2(p.Pos.X, p.Pos.Z) : new Vector2((float)d.X, (float)d.Z);
            var hit = Host.Ray(new Vector3((float)d.X, 1.0f, (float)d.Z), new Vector3(tp.X, 1.0f, tp.Y), false);
            return hit == null || hit.Rigid;
        }

        /// <summary>game.gd:4146-4147</summary>
        public void CrowdChargeStart(DlZed d) => Host.Sound("kart_boost", new Vector3((float)d.X, 1f, (float)d.Z), 0.9, 1.2);

        /// <summary>game.gd:4151-4161</summary>
        public void CrowdChargeHits(DlZed d)
        {
            foreach (var kv in S.Pl)
            {
                int pid = kv.Key;
                if (kv.Value.St != DlSt.Up || d.Hit.Has(pid))
                    continue;
                var q = Host.Body(pid);
                var at = new Vector2((float)d.X, (float)d.Z);
                if (q != null && new Vector2(q.Pos.X, q.Pos.Z).DistanceTo(at) < 1.0)
                {
                    d.Hit[pid] = true;
                    Vector2 dir = d.Dir;
                    Host.Impulse(pid, 0, new Vector3(dir.X, 0.5f, dir.Y) * 8.0f * (float)q.Mass);
                    HurtKind = "CHARGE";
                    Hurt(pid, 1, at - dir, 1.2, 2.0);
                }
            }
        }

        /// <summary>game.gd:4164-4165</summary>
        public void CrowdCrash(DlZed d) => Host.Sound("impact_heavy", new Vector3((float)d.X, 0.6f, (float)d.Z), 1.0, 1.0);

        /// <summary>game.gd:4169-4170</summary>
        public void CrowdLegless(DlZed d) => Host.Boom(0, new Vector3((float)d.X, 0.4f, (float)d.Z), "paper");

        /// <summary>game.gd:4174-4219 PATIENT ZERO's stomps, thrown desks and calls. The thrown desk is a prop with a
        /// launch velocity and "ceo" / "last_toucher" metas: the engine mode (P4-DL-32) owns it (no golden; labs).</summary>
        public void CrowdBoss(DlZed d, int tgt, double td, double dt) => throw new NotImplementedException();
    }
}
