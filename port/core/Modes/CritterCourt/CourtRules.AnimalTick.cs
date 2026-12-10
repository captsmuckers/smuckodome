using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B2 (P4-CC-08): everything an animal does every tick (server): the launch tube, the mud, falling
    /// off, the web yank, and each kind's attack and air move.</summary>
    public static partial class CourtRules
    {
        static double Lerpf(double a, double b, double t) => a + (b - a) * t;

        /// <summary>game.gd:1404-1606 _tick_animal. Reads the player's raw buttons (CcState.Raw) and this tick's presses
        /// (CcState.Press).</summary>
        public static void TickAnimal(CcCtx c, CcBody p, CcPlayer st, double dt)
        {
            var s = c.S;
            int pid = p.Pid;
            st.AtkCd = Math.Max(0.0, st.AtkCd - dt);
            st.RootT = Math.Max(0.0, st.RootT - dt);
            st.DizzyT = Math.Max(0.0, st.DizzyT - dt);
            st.ChargeT = Math.Max(0.0, st.ChargeT - dt);
            st.DashT = Math.Max(0.0, st.DashT - dt);
            st.SlimeT = Math.Max(0.0, st.SlimeT - dt);
            st.LandT = Math.Max(0.0, st.LandT - dt);
            if (!st.InPen)
                return;
            // the comeback: in the tube, then fired back onto the court
            if (st.LaunchT > 0.0)
            {
                st.LaunchT = st.LaunchT - dt;
                p.Pos = TubePoint(p.Team) + GdVec.Up * 1.6f;
                p.Up = GdVec.Up;
                p.Vel = Vector3.Zero;
                if (st.LaunchT <= 0.0)
                    FireBack(c, p, st);
                return;
            }
            // in the mud: climb back in from your team's ladder
            if (st.MudT > 0.0)
            {
                st.MudT = st.MudT - dt;
                if (st.MudT <= 0.0)
                {
                    Respawn(c, p, LadderPoint(s, p.Team, c.G));
                    st.LastShove = 0;
                    st.LastShoveT = -99.0;
                    s.Dirty = true;
                }
                return;
            }
            // off the ring: in the mud, or hanging out past the edge for too long (hovering, clinging)
            double radial = new Vector2(p.Pos.X - Pen.X, p.Pos.Z - Pen.Z).LengthGd();
            st.OutT = radial > PenR(s) + 0.7 ? st.OutT + dt : 0.0;
            if (p.Pos.Y < PenY - 0.3 || st.OutT > OutT || PenR(s) < 0.1)
            {
                st.OutT = 0.0;
                FellInMud(c, p, st);
                Respawn(c, p, p.Pos.Y > PenY - 0.3 ? new Vector3(p.Pos.X, 0.6f, p.Pos.Z) : p.Pos);
                return;
            }
            // web yank after the root wears off
            if (st.YankBy != 0 && st.RootT <= 0.0)
            {
                var sp = c.R.Body(st.YankBy);
                st.YankBy = 0;
                if (sp != null)
                {
                    Vector3 to = sp.Pos - p.Pos;
                    Shove(c, p, to, YankV, 2.0, sp);
                }
            }
            bool ground = Grounded(p);
            int rb = s.Raw.Has(pid) ? s.Raw[pid].B : 0;
            int pr = s.Press.Get(pid, 0);
            if (!AttacksAllowed(st))
            {
                rb = 0;
                pr = 0;
            }
            int kind = st.Kind;
            Vector3 fwd = p.Facing.LengthGd() > 0.1 ? p.Facing : new Vector3(0, 0, -1);
            if (ground)
            {
                st.Flaps = 0;
                st.Hover = 0.0;
                st.Cling = 0.0;
            }
            switch (kind)
            {
                case 0:   // BEE: sting dash, hover
                {
                    if ((pr & 4) != 0 && st.AtkCd <= 0.0)
                    {
                        st.AtkCd = StatsOf(st).Cd;
                        st.DashT = DashT;
                        st.DashDir = fwd;
                        c.Ev.Fx("_c_sound", "kart_boost", p.Pos, 0.6);
                    }
                    if (st.DashT > 0.0)
                    {
                        var e = Contact(c, p, 1.0, fwd);
                        if (e != null)
                        {
                            Shove(c, e, fwd, BeeV, 2.2, p);
                            st.DashT = 0.0;
                        }
                    }
                    if (!ground && (rb & 1) != 0 && st.Hover < HoverT)
                    {
                        st.Hover = st.Hover + dt;
                        Vector3 v = p.Vel;
                        Vector3 home = HomePull(p, 3.2);
                        p.Vel = new Vector3((float)Lerpf(v.X, home.X, 0.12), (float)Lerpf(v.Y, 0.4, 0.3), (float)Lerpf(v.Z, home.Z, 0.12));
                    }
                    break;
                }
                case 1:   // SKUNK: stink cloud
                {
                    if ((pr & 4) != 0 && st.AtkCd <= 0.0)
                    {
                        st.AtkCd = StatsOf(st).Cd;
                        s.Clouds.Add(new CcCloud { Pos = p.Pos - fwd * 0.3f, T = CloudT, Team = p.Team, By = pid });
                        foreach (var e in Near(c, p, 1.6))
                            if (TeamOfBody(c, e) != p.Team)
                                Shove(c, e, BPos(e) - p.Pos, SkunkPush, 1.5, p);
                        c.Ev.Fx("_c_cloud", p.Pos - fwd * 0.3f, CloudT);
                    }
                    break;
                }
                case 2:   // CHICKEN: peck flurry, flutter jumps
                {
                    if ((pr & 4) != 0 && st.AtkCd <= 0.0)
                    {
                        st.AtkCd = StatsOf(st).Cd;
                        st.PeckN = 4;
                        st.PeckT = 0.0;
                    }
                    if (st.PeckN > 0)
                    {
                        st.PeckT = st.PeckT - dt;
                        if (st.PeckT <= 0.0)
                        {
                            st.PeckT = PeckGap;
                            st.PeckN = st.PeckN - 1;
                            bool last = st.PeckN == 0;
                            foreach (var e in InFront(c, p, PeckR, fwd, 70.0))
                            {
                                Vector3 to = BPos(e) - p.Pos;
                                Shove(c, e, to.LengthGd() > 0.1 ? to : fwd, last ? PeckLast : PeckV, last ? 2.2 : 0.9, p);
                            }
                            c.Ev.Fx("_c_sound", "slap", p.Pos, !last ? 0.5 : 0.9);
                        }
                    }
                    if (!ground && (pr & 1) != 0 && st.Flaps < Flaps)
                    {
                        st.Flaps = st.Flaps + 1;
                        Vector3 v2 = p.Vel;
                        Vector3 home2 = HomePull(p, 1.5);
                        p.Vel = new Vector3((float)(v2.X + home2.X * 0.15), (float)FlapV, (float)(v2.Z + home2.Z * 0.15));
                        c.Ev.Fx("_c_sound", "jump", p.Pos, 0.5);
                    }
                    break;
                }
                case 3:   // GOAT: wind up, charge
                {
                    if ((rb & 4) != 0 && st.AtkCd <= 0.0 && st.ChargeT <= 0.0)
                        st.Wind = Math.Min(st.Wind + dt, 1.0);
                    else if (st.Wind > 0.0)
                    {
                        double w = st.Wind;
                        st.Wind = 0.0;
                        if (w > 0.12)
                        {
                            st.AtkCd = StatsOf(st).Cd;
                            st.ChargeT = ChargeT;
                            st.ChargeK = w;
                            st.ChargeV = 6.0 + 5.0 * w;
                            st.ChargeDir = fwd;
                            c.Ev.Fx("_c_sound", "kart_boost", p.Pos, 0.8);
                        }
                    }
                    if (st.ChargeT > 0.0)
                    {
                        Vector3 cdir = st.ChargeDir;
                        var e = Contact(c, p, 1.05, cdir);
                        if (e != null)
                        {
                            double ck = st.ChargeK;
                            Shove(c, e, cdir, 4.0 + (GoatV - 4.0) * ck, 2.5 + 1.5 * ck, p);
                            st.ChargeT = 0.0;
                        }
                    }
                    break;
                }
                case 4:   // SNAIL: shell bunker, slime trail
                {
                    double w4 = StatsOf(st).Weight;
                    if ((rb & 4) != 0 && st.AtkCd <= 0.0 && st.ShellT < ShellMax)
                    {
                        if (!st.Shell)
                        {
                            st.Shell = true;
                            st.ShellT = 0.0;
                            s.Dirty = true;
                        }
                        st.ShellT = st.ShellT + dt;
                        p.Mass = 60.0 * w4 * 12.0;
                        p.Vel = new Vector3(0, Math.Min(p.Vel.Y, 0.0f), 0);
                    }
                    else if (st.Shell)
                    {
                        st.Shell = false;
                        st.ShellT = 0.0;
                        st.AtkCd = StatsOf(st).Cd;
                        p.Mass = 60.0 * w4;
                        s.Dirty = true;
                        foreach (var e in Near(c, p, 1.5))
                            Shove(c, e, BPos(e) - p.Pos, ShellPop, 1.5, p);
                        c.Ev.Fx("_c_sound", "poof", p.Pos, 0.8);
                    }
                    st.SlimeDrop = (st.SlimeDrop ?? 0.0) - dt;
                    if (st.SlimeDrop <= 0.0 && new Vector2(p.Vel.X, p.Vel.Z).LengthGd() > 0.8)
                    {
                        st.SlimeDrop = 0.3;
                        s.Slime.Add(new CcSlime { Pos = p.Pos - GdVec.Up * 0.45f, T = SlimeT, Team = p.Team });
                        if (s.Slime.Count > 40)
                            s.Slime.RemoveAt(0);
                    }
                    break;
                }
                case 5:   // SPIDER: web shot, cling to the edge
                {
                    if ((pr & 4) != 0 && st.AtkCd <= 0.0)
                    {
                        st.AtkCd = StatsOf(st).Cd;
                        Vector3 dir = fwd;
                        var tgt = NearestEnemy(c, p, WebRange);
                        if (tgt != null)
                        {
                            Vector3 to3 = BPos(tgt) - p.Pos;
                            to3.Y = 0.0f;
                            if (to3.LengthGd() > 0.1 && fwd.AngleTo(to3.Normalized()) < GdMath.DegToRad(25.0))
                                dir = to3.Normalized();
                        }
                        var wb = new CcWeb { Id = s.Rid, Pos = p.Pos + GdVec.Up * 0.1f + dir * 0.5f, Vel = dir * (float)WebV, T = 0.0, By = pid,
                            Team = p.Team };
                        s.Rid += 1;
                        s.Webs.Add(wb);
                        c.Ev.Fx("_c_web", wb.Id, wb.Pos, wb.Vel);
                    }
                    bool off = new Vector2(p.Pos.X - Pen.X, p.Pos.Z - Pen.Z).LengthGd() > PenR(s) - 0.2;
                    if (off && !ground && (rb & 1) != 0 && st.Cling < ClingT)
                    {
                        st.Cling = st.Cling + dt;
                        Vector3 home3 = HomePull(p, 2.6);
                        p.Vel = new Vector3(home3.X, Math.Max(p.Vel.Y, 0.6f), home3.Z);
                    }
                    break;
                }
                case 6:   // PIG: belly flop shockwave (in the air), shove (on the ground)
                {
                    if ((pr & 4) != 0 && st.AtkCd <= 0.0)
                    {
                        if (!ground)
                        {
                            st.Flop = true;
                            p.Vel = new Vector3((float)(p.Vel.X * 0.5), (float)-FlopDrop, (float)(p.Vel.Z * 0.5));
                        }
                        else
                        {
                            st.AtkCd = 1.0;
                            foreach (var e in InFront(c, p, 1.5, fwd, 60.0))
                                Shove(c, e, fwd, PigShove, 1.8, p);
                            c.Ev.Fx("_c_sound", "slap", p.Pos, 0.8);
                        }
                    }
                    if (st.Flop && ground)
                    {
                        st.Flop = false;
                        st.AtkCd = StatsOf(st).Cd;
                        foreach (var e in Near(c, p, WaveR))
                        {
                            Vector3 o = BPos(e) - p.Pos;
                            bool air = e is CcBody eb && !Grounded(eb);
                            double kpop = air && (Ensure(s, ((CcBody)e).Pid).Kind is 0 or 2) ? 1.6 : 1.0;
                            Shove(c, e, o, WaveV * kpop, 2.5 * kpop, p);
                        }
                        c.Ev.Fx("_c_wave", p.Pos + GdVec.Down * 0.45f);
                    }
                    break;
                }
                case 7:   // DUNG BEETLE: kick the ball
                {
                    var ball = st.Ball != null ? s.Props.Get(st.Ball.Value, null!) : null;
                    if (ball != null)
                    {
                        if ((pr & 4) != 0 && st.AtkCd <= 0.0 && ball.Pos.DistanceTo(p.Pos) < 2.2)
                        {
                            st.AtkCd = StatsOf(st).Cd;
                            Vector3 aim3 = fwd;
                            var tg = NearestEnemy(c, p, 10.0);
                            if (tg != null)
                            {
                                Vector3 tb = BPos(tg) - ball.Pos;
                                tb.Y = 0.0f;
                                if (tb.LengthGd() > 0.1 && fwd.AngleTo(tb.Normalized()) < GdMath.DegToRad(40.0))
                                    aim3 = tb.Normalized();
                            }
                            ball.Vel = aim3 * (float)BallKick + GdVec.Up * 1.0f;
                            st.BallT = 0.0;
                            c.Ev.Fx("_c_sound", "impact", ball.Pos, 0.8);
                        }
                        else if ((pr & 4) != 0 && st.AtkCd <= 0.0)
                        {
                            st.AtkCd = 1.0;   // no ball at your feet: a horn butt
                            foreach (var e in InFront(c, p, 1.4, fwd, 60.0))
                                Shove(c, e, fwd, HornV, 1.8, p);
                            c.Ev.Fx("_c_sound", "slap", p.Pos, 0.8);
                        }
                    }
                    else if (st.InPen)
                        GiveBall(c, p, st);
                    break;
                }
            }
        }
    }
}
