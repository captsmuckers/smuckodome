using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B6 (P4-CC-12): the filler bots: on the court (golden rockets, strafing, leading shots, dodging and
    /// catching) and in the Pen (each animal's tactics, staying on the ring). The bots draw from the global RNG
    /// (CcCtx.G), like the GDScript.</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:2716 BOT_ERR: court bots' aim error (m) at point blank...</summary>
        public const double BotErr = 1.3;
        /// <summary>game.gd:2717 BOT_ERR_M: ...plus this per metre.</summary>
        public const double BotErrM = 0.18;
        /// <summary>game.gd:2718 BOT_GAP: seconds between a bot's shots (on top of the reload).</summary>
        public static readonly double[] BotGap = { 1.5, 3.5 };
        /// <summary>game.gd:2719 BOT_LINE: court bots strafe about this far back from the net.</summary>
        public const double BotLine = 6.0;
        /// <summary>game.gd:2720 BOT_MIN_D: ...and don't fire at anyone closer than this.</summary>
        public const double BotMinD = 7.0;

        /// <summary>game.gd:2724-2735 bot_input: a filler bot's input at time t (null = the empty input {}).</summary>
        public static CcInput? BotInput(CcCtx c, int pid, double t)
        {
            var s = c.S;
            var p = c.R.Body(pid);
            if (p == null)
                return null;
            var st = Ensure(s, pid);
            var bs = s.Bot.Get(pid, null!);
            if (bs == null)
            {
                double strafe = c.G.RandfRange(-1.0, 1.0);
                double next = t + c.G.RandfRange(1.5, 3.5);
                bs = new CcBotSt { DodgeT = -1.0, CatchT = -1.0, Strafe = strafe, NextFire = next };
                s.Bot[pid] = bs;
            }
            if (st.Form != 0)
                return PenBot(c, p, st, bs, t);
            return CourtBot(c, p, st, bs, t);
        }

        /// <summary>game.gd:2738-2840 _court_bot.</summary>
        public static CcInput CourtBot(CcCtx c, CcBody p, CcPlayer st, CcBotSt bs, double t)
        {
            var s = c.S;
            Vector3 pos = p.Pos;
            var sz = SizeOf(s.SizeI);
            double hx = sz.Hx;
            double hz = sz.Hz;
            double cz = CourtCz(s.SizeI);
            double mySide = Side(p.Team);
            int b = 0;
            Vector3 goal;
            int ammo = st.Tube + st.Spare;
            // 1) ammo: golden rockets in the opening rush (the launcher refills by itself)
            Vector3? bestG = null;
            double gd = 1e9;
            foreach (var g in s.Golds)
            {
                if (g.Team == p.Team)
                {
                    double d = g.Pos.DistanceTo(pos);
                    if (d < gd)
                    {
                        gd = d;
                        bestG = g.Pos;
                    }
                }
            }
            bool rushing = false;
            if (bestG != null && ammo < 4 && gd < 14.0)
            {
                rushing = true;
                goal = bestG.Value;
            }
            else if (ammo == 0)
            {
                // empty: back off from the net while it refills
                goal = new Vector3((float)(mySide * (hx - 2.0)), 0, (float)(cz + bs.Strafe * (hz - 1.5)));
            }
            else
            {
                // strafe along a line 3-5 m back from the net
                if (c.G.Randf() < 0.01)
                    bs.Strafe = c.G.RandfRange(-1.0, 1.0);
                goal = new Vector3((float)(mySide * Math.Min(Math.Max(BotLine, hx * 0.6) + 1.5 * Math.Sin(t * 0.3 + p.Pid), hx - 1.5)), 0,
                    (float)(cz + bs.Strafe * (hz - 1.5)));
            }
            Vector3 to = goal - pos;
            to.Y = 0.0f;
            var m = new Vector2(to.X, to.Z);
            m = m.LengthGd() > 0.6 ? m.Normalized() : Vector2.Zero;
            // 2) pick a target and aim (lead the shot)
            CcBody? target = null;
            double td = 1e9;
            foreach (var q in Players(c.R))
            {
                if (q.Team == p.Team)
                    continue;
                var qs = Ensure(s, q.Pid);
                if (qs.Form != 0 || qs.Beat > 0.0)
                    continue;
                double d = q.Pos.DistanceTo(pos);
                double still = q.Vel.LengthGd() < 1.0 ? 0.7 : 1.0;
                if (d * still < td)
                {
                    td = d * still;
                    target = q;
                }
            }
            var aim = new Vector3((float)-mySide, 0, 0);
            if (target != null)
            {
                double flight = target.Pos.DistanceTo(pos) / RSpeed;
                Vector3 lead = target.Pos + new Vector3(target.Vel.X, 0, target.Vel.Z) * (float)flight * 0.8f;
                double err = (BotErr + BotErrM * td) * (TeamPlayers(c.R, 1 - p.Team).Count <= 2 ? 1.8 : 1.0);
                float ex = (float)c.G.RandfRange(-err, err);
                float ez = (float)c.G.RandfRange(-err, err);
                lead += new Vector3(ex, 0, ez);
                Vector3 muzzle = pos + GdVec.Up * 0.5f;
                var dir = LobDir(lead - muzzle);
                if (dir != null)
                {
                    Vector3 dd = dir.Value;
                    double pitch = Math.Asin(GdMath.Clamp(dd.Y, -1.0, 1.0)) - GdMath.DegToRad(ElevBias);
                    Vector3 fl = new Vector3(dd.X, 0, dd.Z).Normalized();
                    aim = fl * (float)Math.Cos(pitch) + GdVec.Up * (float)Math.Sin(pitch);
                    if (st.Tube > 0 && st.Reload <= 0.0 && t >= bs.NextFire && td < 26.0 && td > BotMinD && !rushing)
                    {
                        b |= 4;
                        // filler bots ease off when their team is ahead (keeps rounds from snowballing)
                        int ahead = Math.Max(HumansOf(s, c.R, p.Team) - HumansOf(s, c.R, 1 - p.Team), 0);
                        double lastOne = HumansOf(s, c.R, 1 - p.Team) <= 1 ? 3.0 : 1.0;
                        int foes = TeamPlayers(c.R, 1 - p.Team).Count;
                        double small = foes <= 2 ? 2.5 : (TeamPlayers(c.R, 1 - p.Team).Count <= 3 ? 1.6 : 1.0);
                        bs.NextFire = t + c.G.RandfRange(BotGap[0], BotGap[1]) * (1.0 + 0.5 * ahead) * lastOne * small;
                    }
                }
            }
            // 3) dodge / catch incoming rockets
            foreach (var r in s.Rockets)
            {
                if (r.Team == p.Team)
                    continue;
                Vector3 rp = r.Pos;
                Vector3 rv = r.Vel;
                Vector3 rel = pos - rp;
                double tca = rel.Dot(rv) / Math.Max(rv.LengthSquared(), 0.01);
                if (tca < 0.0 || tca > 0.7)
                    continue;
                double miss = (rp + rv * (float)tca - pos).LengthGd();
                if (miss > 1.4)
                    continue;
                if (!bs.Seen.Has(r.Id))
                {
                    double react = t + c.G.RandfRange(0.15, 0.45);
                    bool ctch = c.G.Randf() < 0.15;
                    double er = c.G.RandfRange(-0.35, 0.25);
                    bs.Seen[r.Id] = new CcBotPlan { React = react, Catch = ctch, Err = er };
                }
                var plan = bs.Seen[r.Id];
                if (plan.Catch)
                {
                    aim = new Vector3(-rv.X, 0, -rv.Z).Normalized();
                    m = Vector2.Zero;
                    if (tca < 0.22 + plan.Err)
                        b |= 2;
                }
                else if (t >= plan.React)
                {
                    Vector3 away = new Vector3(rv.Z, 0, -rv.X).Normalized();
                    if (away.Dot(pos - (rp + rv * (float)tca)) < 0.0f)
                        away = -away;
                    m = new Vector2(away.X, away.Z);
                    if (st.DiveCd <= 0.0 && miss < 1.0)
                        b |= 8;
                }
            }
            if ((b & 2) == 0 && (b & 4) != 0 && p.Grab != 0)
                b &= ~4;
            return new CcInput { M = m, A = aim, B = b };
        }

        /// <summary>game.gd:3174-3288 _pen_bot (null = the empty input {}).</summary>
        public static CcInput? PenBot(CcCtx c, CcBody p, CcPlayer st, CcBotSt bs, double t)
        {
            var s = c.S;
            if (!st.InPen || st.MudT > 0.0 || st.LaunchT > 0.0)
                return null;
            Vector3 pos = p.Pos;
            double r = PenR(s);
            var fromC = new Vector3(pos.X - Pen.X, 0, pos.Z - Pen.Z);
            int kind = st.Kind;
            int b = 0;
            int lb = bs.LastB ?? 0;
            var tgt = NearestEnemy(c, p, 30.0);
            Vector3 mv;
            bool off = fromC.LengthGd() > r - 0.15;
            if (tgt == null)
                mv = -fromC * 0.3f;
            else
            {
                Vector3 tp = BPos(tgt);
                var o = new Vector3(tp.X - Pen.X, 0, tp.Z - Pen.Z);
                o = o.LengthGd() > 0.2 ? o.Normalized() : new Vector3(1, 0, 0);
                Vector3 goal = tp - o * 1.0f;
                var toT = new Vector3(tp.X - pos.X, 0, tp.Z - pos.Z);
                double dist = toT.LengthGd();
                var toGoal = new Vector3(goal.X - pos.X, 0, goal.Z - pos.Z);
                mv = toGoal.LengthGd() > 0.4 ? toGoal.Normalized() : toT.Normalized();
                // the far side of the target from the centre: then push straight out (up close: just go at them)
                if (toGoal.LengthGd() < 0.7 || dist < 2.5)
                    mv = toT.Normalized();
                bool aligned = dist > 0.1 && p.Facing.Dot(toT.Normalized()) > 0.7;
                switch (kind)
                {
                    case 0:   // bee: dash when lined up
                        if (dist < 4.5 && aligned && st.AtkCd <= 0.0)
                            b |= 4;
                        break;
                    case 1:   // skunk: cloud when they're close, then back off
                        if (dist < 1.8 && st.AtkCd <= 0.0)
                            b |= 4;
                        else if (st.AtkCd > 1.6 && dist < 2.0)
                            mv = -toT.Normalized() * 0.4f + (-fromC.Normalized()) * 0.6f;
                        break;
                    case 2:   // chicken: peck up close
                        if (dist < 1.5 && st.AtkCd <= 0.0)
                            b |= 4;
                        break;
                    case 3:   // goat: wind up at range, charge
                    {
                        bool winding = st.Wind > 0.0;
                        if (!winding && dist < 1.6 && st.AtkCd <= 0.0)
                            mv = -toT.Normalized() * 0.8f + (-fromC.Normalized()) * 0.4f;   // room for a run-up
                        if (st.AtkCd <= 0.0 && st.ChargeT <= 0.0 && ((dist < 5.0 && dist > 1.6) || winding))
                        {
                            if (!winding || st.Wind < (bs.WindGoal ?? 0.7))
                            {
                                b |= 4;
                                mv = toT.Normalized();
                            }
                            if (!winding)
                                bs.WindGoal = c.G.RandfRange(0.45, 1.0);
                        }
                        break;
                    }
                    case 4:   // snail: shell up against chargers and dashers; otherwise lean on them
                    {
                        bool threat = false;
                        if (tgt is CcBody tb)
                        {
                            var ts = Ensure(s, tb.Pid);
                            threat = (ts.Wind > 0.3 || ts.ChargeT > 0.0 || ts.DashT > 0.0 || ts.PeckN > 0) && dist < 4.5;
                        }
                        if ((threat || (st.Shell && st.ShellT < 0.6)) && st.AtkCd <= 0.0)
                            b |= 4;
                        else if (dist < 1.3 && st.AtkCd <= 0.0 && c.G.Randf() < 0.02)
                            b |= 4;
                        break;
                    }
                    case 5:   // spider: keep range, web them when lined up
                        if (dist < 3.0)
                            mv = -toT.Normalized() * 0.7f + (-fromC.Normalized()) * 0.5f;
                        else if (dist > 7.0)
                            mv = toT.Normalized();
                        else
                            mv = new Vector3(-toT.Z, 0, toT.X).Normalized() * 0.3f + toT.Normalized() * 0.2f;
                        if (dist < WebRange - 1.0 && st.AtkCd <= 0.0)
                        {
                            mv = toT.Normalized() * 0.2f;
                            if (aligned)
                                b |= 4;
                        }
                        break;
                    case 6:   // pig: hop and belly flop next to them, shove up close
                    {
                        int nearN = 0;
                        foreach (var e in Enemies(c, p))
                            if (BPos(e).DistanceTo(pos) < WaveR)
                                nearN += 1;
                        bool air = !Grounded(p);
                        if (air && st.AtkCd <= 0.0 && nearN >= 1 && p.Vel.Y < 1.5)
                            b |= 4;
                        else if (!air && dist < 2.2 && st.AtkCd <= 0.0 && c.G.Randf() < 0.3)
                            b |= 1;
                        break;
                    }
                    case 7:   // beetle: kick the ball when it's lined up with them, horn butt up close
                    {
                        var ball = st.Ball != null ? s.Props.Get(st.Ball.Value, null!) : null;
                        if (st.AtkCd <= 0.0)
                        {
                            if (ball != null)
                            {
                                Vector3 bp = ball.Pos;
                                var toB = new Vector3(bp.X - pos.X, 0, bp.Z - pos.Z);
                                var bt = new Vector3(tp.X - bp.X, 0, tp.Z - bp.Z);
                                if (toB.LengthGd() < 2.0 && bt.LengthGd() < 9.0 && toB.LengthGd() > 0.1 && toB.Normalized().Dot(bt.Normalized()) > 0.5)
                                {
                                    mv = toB.Normalized();
                                    b |= 4;
                                }
                                else if (dist < 1.7 && toB.LengthGd() > 2.2 && aligned)
                                    b |= 4;
                            }
                            else if (dist < 1.7 && aligned)
                                b |= 4;
                        }
                        break;
                    }
                }
            }
            // keep away from the edge (unless pushing out over it on purpose)
            if (fromC.LengthGd() > r - 1.0)
                mv += -fromC.Normalized() * (float)GdMath.Clamp((fromC.LengthGd() - (r - 1.0)) * 1.5, 0.0, 2.0);
            // saving yourself: hover, cling, flutter
            if (off && p.Pos.Y < PenY + 0.9)
            {
                mv = -fromC.Normalized();
                if (kind == 0 || kind == 5)
                    b |= 1;
                else if (kind == 2 && (lb & 1) == 0)
                    b |= 1;
            }
            // taps must let go between presses (except the goat's and snail's holds)
            if (kind != 3 && kind != 4 && (b & 4) != 0 && (lb & 4) != 0)
                b &= ~4;
            if (kind == 2 && (b & 1) != 0 && (lb & 1) != 0)
                b &= ~1;
            bs.LastB = b;
            Vector2 m = new Vector2(mv.X, mv.Z).LimitLength(1.0);
            return new CcInput { M = m, B = b, A = m.LengthGd() > 0.1 ? new Vector3(m.X, -0.3f, m.Y).Normalized() : p.Aim };
        }
    }
}
