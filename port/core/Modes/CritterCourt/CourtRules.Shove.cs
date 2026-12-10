using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B3 (P4-CC-09): shoves, falling into the mud, ring-outs and DENIED, comebacks (the launch tube and
    /// the flight back), landing, the dung ball. Also the state halves of A4's body swaps (_to_pen, _make_animal,
    /// _make_human), which this group calls; the collision shape swap itself is engine side (game.gd:1358-1364).</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:1698-1729 _shove: a punched-up shove divided by the target's weight; snails in their shell
        /// bounce the attacker off instead; an enemy's shove is remembered for ring-out credit.</summary>
        public static void Shove(CcCtx c, CcThing? b, Vector3 dir, double spd, double up, CcThing? by, int depth = 0)
        {
            var s = c.S;
            if (b == null)
                return;
            var flat = new Vector3(dir.X, 0, dir.Z);
            if (flat.LengthGd() > 0.01)
                flat = flat.Normalized();
            else
            {
                float rx = (float)c.G.RandfRange(-1, 1);
                float rz = (float)c.G.RandfRange(-1, 1);
                flat = new Vector3(rx, 0, rz).Normalized();
            }
            double w = CcAnimals.PeteStats.Weight;
            CcPlayer? bst = null;
            var bp = b as CcBody;
            if (bp != null)
            {
                bst = Ensure(s, bp.Pid);
                if (bst.Shell)
                {
                    if (by != null && by != b && depth == 0)
                    {
                        Shove(c, by, -flat, spd * ShellBounce, 2.0, b, 1);
                        AudioAtAll(c, "impact_heavy", b.Pos, 1.0);
                    }
                    return;
                }
                w = bst.Form != 0 ? StatsOf(bst).Weight : 1.0;
            }
            b.Vel += (flat * (float)spd * (float)ShoveK + GdVec.Up * (float)up) / (float)w;
            if (bp != null)
                Knock(c, bp, GdMath.Clamp(spd / w * 0.07, 0.3, 1.1));
            int bt = TeamOfBody(c, b);
            int at = TeamOfBody(c, by);
            if (by != null && by != b && (bt != at || bt < 0))
            {
                int who = by is CcBody byp ? byp.Pid : PeteId;
                if (bst != null)
                {
                    bst.LastShove = who;
                    bst.LastShoveT = s.Clock;
                }
                else if (b == s.Pete && s.PeteSt != null)
                {
                    s.PeteSt.LastShove = who;
                    s.PeteSt.LastShoveT = s.Clock;
                }
            }
            if (bp != null)
                AudioAtAll(c, "oof", b.Pos, 0.6);
        }

        /// <summary>game.gd:1737-1755 _fell_in_mud.</summary>
        public static void FellInMud(CcCtx c, CcBody p, CcPlayer st)
        {
            var s = c.S;
            st.MudT = MudT;
            st.Shell = false;
            st.ChargeT = 0.0;
            st.Wind = 0.0;
            p.Mass = 60.0 * StatsOf(st).Weight;
            s.Dirty = true;
            AudioAtAll(c, "splat", p.Pos, 1.0);
            s.LastOut = s.Clock;
            int who = st.LastShove;
            if (who != 0 && s.Clock - st.LastShoveT <= CreditT)
                Ringout(c, who, p);
            else
            {
                s.SelfFalls[p.Pid] = s.SelfFalls.Get(p.Pid, 0) + 1;
                Feed(c, GdFormat.F("%s fell off all on their own", p.PName));
            }
            st.LastShove = 0;
        }

        /// <summary>game.gd:1759-1782 _ringout: who (a pid, or PETE_ID) knocked victim (a player or Pete) into the mud.</summary>
        public static void Ringout(CcCtx c, int who, CcThing victim)
        {
            var s = c.S;
            string vname = victim == s.Pete ? "PETE" : ((CcBody)victim).PName;
            if (who == PeteId)
            {
                Feed(c, GdFormat.F("PETE THE POSSUM knocked %s off", vname));
                return;
            }
            var p = c.R.Body(who);
            if (p == null)
                return;
            var st = Ensure(s, who);
            if (st.Form == 0)
                return;
            s.Apex[who] = s.Apex.Get(who, 0) + 1;
            s.PenOuts += 1;
            if (st.Ticket && s.Clock >= st.DeniedT && st.LaunchT <= 0.0)
            {
                Comeback(c, p, st);
                Feed(c, GdFormat.F("%s knocked %s off", p.PName, vname));
            }
            else if (!st.Ticket)
            {
                s.Denied[who] = s.Denied.Get(who, 0) + 1;
                if (victim != s.Pete && victim is CcBody vb)
                    Ensure(s, vb.Pid).DeniedT = s.Clock + DenyT;
                Feed(c, GdFormat.F("DENIED! %s knocked %s off", p.PName, vname));
            }
            else
                Feed(c, GdFormat.F("%s knocked %s off (still DENIED)", p.PName, vname));
        }

        /// <summary>game.gd:1785-1795 _comeback: into the launch tube.</summary>
        public static void Comeback(CcCtx c, CcBody p, CcPlayer st)
        {
            var s = c.S;
            st.LaunchT = TubeT;
            st.Ticket = false;
            st.Shell = false;
            st.ChargeT = 0.0;
            DropBall(c, st);
            s.ComebacksTotal += 1;
            s.CameBack[p.Pid] = true;
            c.Ev.Say(GdFormat.F("COMEBACK! %s", p.PName), true);
            AudioAtAll(c, "jingle", p.Pos, 1.0);
            s.Dirty = true;
        }

        /// <summary>game.gd:1799-1822 _fire_back: out of the tube in a high arc onto your own half, human again, with
        /// the cone of shame.</summary>
        public static void FireBack(CcCtx c, CcBody p, CcPlayer st)
        {
            var s = c.S;
            MakeHuman(c, p);
            st.Form = 0;
            st.Kind = -1;
            st.InPen = false;
            st.Cone = true;
            st.Tube = 1;
            st.Spare = StartAmmo - 1;
            st.Refill = 0.0;
            st.Reload = 0.0;
            Vector3 start = TubePoint(p.Team) + GdVec.Up * 2.2f;
            var sz = SizeOf(s.SizeI);
            var target = new Vector3((float)(Side(p.Team) * sz.Hx * 0.5), 1.0f, (float)(CourtCz(s.SizeI) + c.G.RandfRange(-2.0, 2.0)));
            p.Pos = start;
            p.Up = GdVec.Up;
            Vector3 v = (target - start) / (float)FlyT;
            v.Y = (float)(v.Y + 0.5 * 9.8 * FlyT);
            p.Vel = v;
            Knock(c, p, FlyT);
            p.CollisionMask = 1;   // fly over the hedges (the player-only walls)
            st.LandT = FlyT + 0.1;
            st.Prot = Protect + FlyT;
            st.Flying = true;
            c.Ev.Fx("_c_launch", p.Pid, start);
            s.Dirty = true;
        }

        /// <summary>game.gd:1825-1829 _tick_landing.</summary>
        public static void TickLanding(CcCtx c, CcBody p, CcPlayer st)
        {
            if (st.Flying && st.LandT <= 0.0)
            {
                st.Flying = false;
                p.CollisionMask = 3;
                c.Ev.Add("gfx", "poof", p.Pos, 1.2);
            }
        }

        /// <summary>game.gd:1951-1961 _give_ball: a fresh dung ball at the beetle's feet (ICcWorld.Spawn "ball").</summary>
        public static void GiveBall(CcCtx c, CcBody p, CcPlayer st)
        {
            var s = c.S;
            DropBall(c, st);
            Vector3 at = p.Pos + p.Facing * 1.1f + GdVec.Up * 0.2f;
            int eid = c.W.Spawn("ball", at, 0.0);
            s.Props[eid] = new CcProp { Eid = eid, Kind = "ball", Pos = at, Mass = BallMass };
            st.Ball = eid;
            st.BallT = 9.0;
            s.Balls[eid] = p.Pid;
        }

        /// <summary>game.gd:1964-1969 _drop_ball.</summary>
        public static void DropBall(CcCtx c, CcPlayer st)
        {
            int? ball = st.Ball;
            st.Ball = null;
            if (ball != null)
            {
                c.S.Balls.Remove(ball.Value);
                c.S.Props.Remove(ball.Value);
                c.Ev.Add("despawn", ball.Value);
            }
        }

        /// <summary>The key _ball_hit / _cow_hit use for a body (game.gd:1995 get_instance_id): a player's pid, Pete's
        /// 1000000 + eid (any stable id per body works: the keys never leave the rules).</summary>
        static long BodyKey(CcThing b) => b is CcBody p ? p.Pid : 1000000 + ((CcProp)b).Eid;

        /// <summary>game.gd:1976-2009 _tick_balls: balls roll back to their beetle and flatten whoever they hit.</summary>
        public static void TickBalls(CcCtx c, double dt)
        {
            var s = c.S;
            foreach (int eid in s.Balls.Keys())
            {
                var ball = s.Props.Get(eid, null!);
                int pid = s.Balls[eid];
                var p = c.R.Body(pid);
                if (ball == null || p == null)
                {
                    s.Balls.Remove(eid);
                    continue;
                }
                var st = Ensure(s, pid);
                st.BallT = st.BallT + dt;
                if (ball.Pos.Y < PenY - 0.8)
                {
                    ResetProp(c, ball, p.Pos + p.Facing * 1.1f + GdVec.Up * 0.8f);
                    continue;
                }
                Vector3 to = p.Pos - ball.Pos;
                to.Y = 0.0f;
                if (st.BallT > BallBack && to.LengthGd() > 1.3)
                {
                    var hv = new Vector3(ball.Vel.X, 0, ball.Vel.Z);
                    c.Ev.Add("force", eid, (to.Normalized() * 5.0f - hv) * 3.0f * (float)ball.Mass);
                }
                Vector3 bv = ball.Vel;
                double spd = new Vector2(bv.X, bv.Z).LengthGd();
                if (spd < 3.0)
                    continue;
                foreach (var e in Fighters(c))
                {
                    string key = GdFormat.F("%d:%d", (long)eid, BodyKey(e));
                    if (s.Clock - s.BallHit.Get(key, -9.0) < 0.6)
                        continue;
                    if (e == p && spd < 6.0)
                        continue;   // it rolls back to you gently; only a hard bounce flattens its owner
                    if (BPos(e).DistanceTo(ball.Pos) < BallR + AnimalR + 0.1)
                    {
                        s.BallHit[key] = s.Clock;
                        Shove(c, e, bv, Math.Min(spd * 1.0, BallHitMax), 2.2, e != p ? p : null);
                    }
                }
            }
        }

        /// <summary>game.gd:1308-1316 _to_pen: after the beat, the pet carrier drops you into the Pen as your animal.</summary>
        public static void ToPen(CcCtx c, CcBody p)
        {
            var s = c.S;
            var st = Ensure(s, p.Pid);
            st.InPen = true;
            MakeAnimal(c, p, st.Kind);
            Vector3 drop = DropPoint(s, p.Team, c.G);
            Respawn(c, p, drop);
            c.Ev.Fx("_c_carrier", p.Pid, drop);
            if (st.Kind == 7)
                GiveBall(c, p, st);
            s.Dirty = true;
        }

        /// <summary>game.gd:1325-1347 _make_animal (state half): mass 60 kg x weight, upright, axis-locked, no jump
        /// feel; AnimalShape tells the engine to put the short capsule on.</summary>
        public static void MakeAnimal(CcCtx c, CcBody p, int kind)
        {
            p.AnimalShape = true;
            p.Mass = 60.0 * CcAnimals.StatsOf(kind).Weight;
            p.Eliminated = false;
            p.Up = GdVec.Up;   // Basis(UP, yaw): animals stay on their feet
            p.AxisLockX = true;
            p.AxisLockZ = true;
            p.FeelOff = true;
        }

        /// <summary>game.gd:1349-1357 _make_human (state half): the capsule back (0.4 m up), 60 kg, the ball gone.</summary>
        public static void MakeHuman(CcCtx c, CcBody p)
        {
            var st = Ensure(c.S, p.Pid);
            if (p.AnimalShape)
            {
                p.AnimalShape = false;
                p.Pos += GdVec.Up * 0.4f;
            }
            p.Mass = 60.0;
            p.Eliminated = false;
            p.AxisLockX = false;
            p.AxisLockZ = false;
            p.FeelOff = false;
            DropBall(c, st);
        }

        /// <summary>mode.gd:207-216 respawn: the body moved to where (identity basis) and stopped.</summary>
        public static void Respawn(CcCtx c, CcBody p, Vector3 where)
        {
            p.Pos = where;
            p.Up = GdVec.Up;
            p.Vel = Vector3.Zero;
            p.AngVel = Vector3.Zero;
            c.Ev.Add("respawn", p.Pid, where);
        }

        /// <summary>mode.gd:276-280 reset_prop.</summary>
        public static void ResetProp(CcCtx c, CcProp e, Vector3 pos)
        {
            e.Pos = pos;
            e.RotY = 0.0;
            e.Vel = Vector3.Zero;
            e.AngVel = Vector3.Zero;
            c.Ev.Add("reset_prop", e.Eid, pos);
        }
    }
}
