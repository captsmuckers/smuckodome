using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B4 (P4-CC-10): the Pen itself (the shrinking ring's clock, stink clouds, webs, slime, the balls)
    /// and Pete the Possum (the stand-in enemy when one team is alone in the Pen), plus falling off the world. The
    /// ring's collider radius is engine side: it follows <see cref="PenR"/>.</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:1871-1948 _tick_pen.</summary>
        public static void TickPen(CcCtx c, double dt)
        {
            var s = c.S;
            // a stalemate (no ring-out for a while) makes the ring crumble faster
            s.PenT += dt * (s.Clock - s.LastOut > StaleT ? StaleRate : 1.0);
            // clouds
            var keep = new List<CcCloud>();
            foreach (var cl in s.Clouds)
            {
                cl.T = cl.T - dt;
                if (cl.T <= 0.0)
                    continue;
                keep.Add(cl);
                foreach (var e in Fighters(c))
                {
                    if (e == s.Pete || TeamOfBody(c, e) == cl.Team)
                        continue;
                    Vector3 d = BPos(e) - cl.Pos;
                    if (new Vector2(d.X, d.Z).LengthGd() < CloudR && Math.Abs(d.Y) < 1.5)
                    {
                        var es = Ensure(s, ((CcBody)e).Pid);
                        if (es.DizzyT <= 0.0)
                            s.Dirty = true;
                        es.DizzyT = DizzyT;
                    }
                }
            }
            s.Clouds = keep;
            // webs
            var wk = new List<CcWeb>();
            foreach (var w in s.Webs)
            {
                w.T = w.T + dt;
                Vector3 pos = w.Pos;
                Vector3 nxt = pos + w.Vel * (float)dt;
                CcThing? hit = null;
                var shooter = c.R.Body(w.By);
                foreach (var e in Fighters(c))
                {
                    if (e == shooter || (TeamOfBody(c, e) == w.Team && e != s.Pete))
                        continue;
                    if (SegSegDist(pos, nxt, BPos(e) + GdVec.Down * 0.3f, BPos(e) + GdVec.Up * 0.3f) < 0.6)
                    {
                        hit = e;
                        break;
                    }
                }
                w.Pos = nxt;
                if (hit != null)
                {
                    c.Ev.Fx("_c_web_end", w.Id, nxt, true);
                    if (hit == s.Pete)
                    {
                        s.PeteSt!.RootT = WebRoot;
                        s.PeteSt.YankBy = w.By;
                    }
                    else
                    {
                        var hb = (CcBody)hit;
                        var hs = Ensure(s, hb.Pid);
                        hs.RootT = WebRoot;
                        hs.YankBy = w.By;
                        hs.ChargeT = 0.0;
                        hs.Wind = 0.0;
                        hs.DashT = 0.0;
                        hb.Vel = new Vector3(0, Math.Min(hb.Vel.Y, 0.0f), 0);
                        s.Dirty = true;
                    }
                    continue;
                }
                if (w.T * WebV > WebRange || nxt.Y < PenY - 1.0)
                {
                    c.Ev.Fx("_c_web_end", w.Id, nxt, false);
                    continue;
                }
                wk.Add(w);
            }
            s.Webs = wk;
            // slime
            var sk = new List<CcSlime>();
            foreach (var sl in s.Slime)
            {
                sl.T = sl.T - dt;
                if (sl.T > 0.0)
                    sk.Add(sl);
            }
            s.Slime = sk;
            if (s.Slime.Count > 0)
            {
                foreach (var e in Fighters(c))
                {
                    if (e == s.Pete)
                        continue;
                    var eb = (CcBody)e;
                    foreach (var sl in s.Slime)
                    {
                        if (sl.Team == eb.Team)
                            continue;
                        Vector3 d2 = BPos(e) - sl.Pos;
                        if (new Vector2(d2.X, d2.Z).LengthGd() < 0.75 && Math.Abs(d2.Y) < 1.0)
                        {
                            Ensure(s, eb.Pid).SlimeT = 0.25;
                            break;
                        }
                    }
                }
            }
            TickBalls(c, dt);
            TickPete(c, dt);
        }

        /// <summary>game.gd:2014-2033 _tick_pete: Pete waddles in after ALONE_T alone and leaves when a real enemy comes.</summary>
        public static void TickPete(CcCtx c, double dt)
        {
            var s = c.S;
            int[] tIn = { 0, 0 };
            foreach (var p in Players(c.R))
            {
                var st = Ensure(s, p.Pid);
                if (st.Form != 0 && st.InPen && st.LaunchT <= 0.0)
                    tIn[Math.Clamp(p.Team, 0, 1)] += 1;
            }
            bool lonely = (tIn[0] > 0) != (tIn[1] > 0);
            if (s.Pete != null)
            {
                if (!lonely)
                {
                    c.Ev.Add("gfx", "poof", s.Pete.Pos, 1.0);
                    Feed(c, "PETE THE POSSUM waddles off (a real enemy is here)");
                    s.Props.Remove(s.Pete.Eid);
                    c.Ev.Add("despawn", s.Pete.Eid);
                    s.Pete = null;
                }
                else
                    DrivePete(c, dt);
                s.AloneT = 0.0;
                return;
            }
            s.AloneT = lonely ? s.AloneT + dt : 0.0;
            if (s.AloneT >= AloneT)
            {
                s.AloneT = 0.0;
                SpawnPete(c);
            }
        }

        /// <summary>game.gd:2036-2048 _spawn_pete (ICcWorld.Spawn "pete").</summary>
        public static void SpawnPete(CcCtx c)
        {
            var s = c.S;
            int loneTeam = 0;
            foreach (var p in Players(c.R))
            {
                var st = Ensure(s, p.Pid);
                if (st.Form != 0 && st.InPen)
                    loneTeam = p.Team;
            }
            Vector3 at = Pen + new Vector3((float)(-Side(loneTeam) * 1.5), (float)(PenY + 1.5), 0);
            int eid = c.W.Spawn("pete", at, 0.0);
            var pete = new CcProp { Eid = eid, Kind = "pete", Pos = at, Mass = 60.0 * CcAnimals.PeteStats.Weight };
            s.Props[eid] = pete;
            s.Pete = pete;
            s.PeteSt = new CcPeteSt();
            s.Petes += 1;
            Feed(c, "PETE THE POSSUM waddles in (knock him off to come back)");
            c.Ev.Add("gfx", "poof", pete.Pos, 1.0);
        }

        /// <summary>game.gd:2051-2095 _drive_pete: the mud, the yank, walking to the far side of the nearest enemy, the
        /// shove.</summary>
        public static void DrivePete(CcCtx c, double dt)
        {
            var s = c.S;
            var pete = s.Pete!;
            var ps = s.PeteSt!;
            ps.Cd = Math.Max(0.0, ps.Cd - dt);
            ps.DeadT = Math.Max(0.0, ps.DeadT - dt);
            ps.DeadCd = Math.Max(0.0, ps.DeadCd - dt);
            ps.RootT = Math.Max(0.0, ps.RootT - dt);
            if (ps.MudT > 0.0)
            {
                ps.MudT = ps.MudT - dt;
                if (ps.MudT <= 0.0)
                    ResetProp(c, pete, Pen + new Vector3(0, (float)(PenY + 1.5), 0));
                return;
            }
            if (pete.Pos.Y < PenY - 0.3)
            {
                ps.MudT = MudT;
                int who = ps.LastShove;
                ps.LastShove = 0;
                if (who != 0 && s.Clock - ps.LastShoveT <= CreditT)
                    Ringout(c, who, pete);
                AudioAtAll(c, "splat", pete.Pos, 1.0);
                return;
            }
            if (ps.YankBy != 0 && ps.RootT <= 0.0)
            {
                var sp = c.R.Body(ps.YankBy);
                ps.YankBy = 0;
                if (sp != null)
                    Shove(c, pete, sp.Pos - pete.Pos, YankV, 2.0, sp);
            }
            if (ps.RootT > 0.0)
                return;
            var tgt = NearestEnemy(c, pete, 30.0);
            if (tgt == null)
                return;
            Vector3 tp = BPos(tgt);
            var o = new Vector3(tp.X - Pen.X, 0, tp.Z - Pen.Z);
            o = o.LengthGd() > 0.2 ? o.Normalized() : new Vector3(1, 0, 0);
            Vector3 goal = tp - o * 0.8f;
            Vector3 to = goal - pete.Pos;
            to.Y = 0.0f;
            var mypos = new Vector3(pete.Pos.X - Pen.X, 0, pete.Pos.Z - Pen.Z);
            if (mypos.LengthGd() > PenR(s) - 1.2)
                to += -mypos.Normalized() * 2.0f;
            var hv = new Vector3(pete.Vel.X, 0, pete.Vel.Z);
            double spd = CcAnimals.PeteStats.Speed;
            if (to.LengthGd() > 0.2)
            {
                c.Ev.Add("force", pete.Eid, (to.Normalized() * (float)spd - hv) * 6.0f * (float)pete.Mass);
                Vector3 rel = tp - pete.Pos;
                double want = Math.Atan2(-rel.X, -rel.Z);
                var av = pete.AngVel;
                av.Y = (float)GdMath.Clamp(GdMath.Wrapf(want - pete.RotY, -Math.PI, Math.PI) * 6.0, -8.0, 8.0);
                pete.AngVel = av;
            }
            if (ps.Cd <= 0.0 && tp.DistanceTo(pete.Pos) < 1.4)
            {
                ps.Cd = CcAnimals.PeteStats.Cd;
                Shove(c, tgt, tp - pete.Pos, PeteShove, 2.0, pete);
                AudioAtAll(c, "slap", pete.Pos, 0.8);
            }
        }

        /// <summary>game.gd:2098-2103 on_player_fell: back into the Pen (animals in it) or onto the court.</summary>
        public static void OnPlayerFell(CcCtx c, CcBody p)
        {
            var st = Ensure(c.S, p.Pid);
            if (st.Form != 0 && st.InPen)
                Respawn(c, p, Pen + new Vector3((float)(Side(p.Team) * 2.0), (float)(PenY + 1.5), 0));
            else
                Respawn(c, p, RoundSpawn(c.S, c.R, p.Pid, 0, c.G) + GdVec.Up);
        }
    }
}
