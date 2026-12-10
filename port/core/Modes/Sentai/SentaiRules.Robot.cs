using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B5 (port/PHASE4.md P4-SEN-12): DAI-YARDOH's tick: legs (and tripping), weight, turning, arms
    /// (punch / guard / autopilot), the EMBLEM BUSTER, head beam and cannon, stomps, the FINAL ATTACK window.</summary>
    public static partial class SentaiRules
    {
        static readonly string[] LegSlots = { "leg_l", "leg_r" };
        static readonly string[] ArmSlots = { "arm_l", "arm_r" };
        static readonly string[] GunSlots = { "head", "cannon" };

        static int PressedOf(GdDict<int, int> pressed, int q) => pressed.Get(q, 0);

        /// <summary>_robot_tick (game.gd:2234-2463). pressed = the buttons each pilot pressed this tick.</summary>
        public static void RobotTick(SentaiState s, int k, double dt, GdDict<int, int> pressed)
        {
            var sq = s.SQ[k];
            int tp = TargetOf(s, k);
            var pos = sq.Pos;
            var to = Vector3.Zero;
            double dist = double.PositiveInfinity;
            double tsc = 1.0;
            if (tp != 0)
            {
                to = s.K[tp].Pos - pos;
                to.Y = 0.0f;
                dist = to.LengthGd();
                tsc = s.K[tp].Form >= 2 ? FinalScale / GiantScale : 1.0;
            }
            double reach = ArmReach * (1.0 + (tsc - 1.0) * 0.6);
            foreach (string slot in Slots)
                sq.Cd[slot] = Math.Max(0.0, sq.Cd[slot] - dt);
            sq.Stag = Math.Max(0.0, sq.Stag - dt);
            // ---- legs: the robot goes where the two legs agree
            var legs = new List<Vector2>();
            foreach (string slot in LegSlots)
            {
                int q = PilotOf(s, sq, slot);
                var v = Vector2.Zero;
                if (q != 0)
                    v = (s.Inputs.TryGetValue(q, out var inp) ? inp.M : Vector2.Zero).LimitLength(1.0);
                else if (tp != 0 && dist > reach - 1.5)
                    v = new Vector2(to.X, to.Z).Normalized() * 0.7f;
                legs.Add(v);
            }
            var vl = legs[0];
            var vr = legs[1];
            if (vl.LengthGd() > 0.5 && vr.LengthGd() > 0.5 && vl.Dot(vr) < -0.2)
                sq.Trip += dt;
            else
                sq.Trip = Math.Max(0.0, sq.Trip - dt);
            if (sq.Trip > TripT && sq.Stag <= 0.0)
            {
                sq.Trip = 0.0;
                sq.Stag = TripStagger;
                RobotHit(s, k, 4.0, Vector3.Zero, 0);
                foreach (string leg in LegSlots)
                    if (PilotOf(s, sq, leg) != 0)
                        Bump(s.Trips, PilotOf(s, sq, leg));
                Fx(s, "pop", pos + Up * 12.0f, Vector3.Zero, new Rgba(1, 0.5f, 0.2f), 3.0, "TRIP!");
                Fx(s, "dust", pos, Vector3.Zero, new Rgba(0.85f, 0.78f, 0.6f), 1.6);
                Snd(s, "st_trip", pos + Up * 6.0f, 2.0);
                for (int i = 0; i < s.City.Count; i++)
                    if (s.City[i].Up && Bdist(s, i, pos) < 4.0)
                        CrushBuilding(s, i, PilotOf(s, sq, "leg_l") != 0 ? PilotOf(s, sq, "leg_l") : PilotOf(s, sq, "leg_r"));
            }
            var wantV = (vl + vr) * 0.5f * (float)RobotSpeed;
            bool busting = sq.BustT >= 0.0;
            if (sq.Stag > 0.0 || sq.St != 2 || busting)
                wantV = Vector2.Zero;
            // weight: it builds up speed and slows down over about half a second (stopping a little quicker)
            var vel = sq.Vel.MoveToward(wantV, (wantV.LengthGd() > sq.Vel.LengthGd() ? RobotAccel : RobotAccel * 1.5) * dt);
            sq.Vel = vel;
            sq.Walk = GdMath.Clamp(vel.LengthGd() / RobotSpeed, 0.0, 1.0);
            pos += Mul(new Vector3(vel.X, 0, vel.Y), dt);
            pos = ClampCity(pos, 4.0);
            sq.Pos = pos;
            sq.Lean = GdMath.Lerp(sq.Lean, GdMath.Clamp(((double)vl.LengthGd() - vr.LengthGd()) * 0.25 + sq.Yoff * 0.6 + (sq.Stag > 0.0 ? 0.3 : 0.0), -0.45, 0.45),
                1.0 - Math.Exp(-4.0 * dt));
            if (vel.LengthGd() > 0.4)
            {
                int who = PilotOf(s, sq, "leg_l") != 0 ? PilotOf(s, sq, "leg_l") : PilotOf(s, sq, "leg_r");
                for (int i = 0; i < s.City.Count; i++)
                    if (s.City[i].Up && Bdist(s, i, pos) < 2.2 && CrushBuilding(s, i, who != 0 ? who : -1))
                        s.LabCount?.Invoke("collateral");
                foreach (int h in SmallHeroes(s))
                {
                    var hp = Pl(s, h)!;
                    var d = hp.Pos - pos;
                    if (new Vector2(d.X, d.Z).LengthGd() < 2.6)
                        Knock(s, hp, d, 6.0, 0.8);
                }
            }
            // ---- facing: turn toward the kaiju, plus the arms' recoil
            double want = sq.Yaw;
            if (tp != 0 && dist > 0.5)
                want = Math.Atan2(-to.X, -to.Z);
            else if (vel.LengthGd() > 0.3)
                want = Math.Atan2(-vel.X, -vel.Y);
            double err = AngleDifference(sq.Yaw, want);
            double wantYv = GdMath.Clamp(err * 2.5, -RobotTurn, RobotTurn) * (busting ? 0.35 : 1.0);
            sq.Yv = GdMath.MoveToward(sq.Yv, wantYv, RobotTurnAcc * dt);
            sq.Yaw = sq.Yaw + sq.Yv * dt;
            sq.Yoff = sq.Yoff * Math.Exp(-3.0 * dt);
            double face = sq.Yaw + sq.Yoff;
            var fwd = FwdOf(face);
            var to2 = new Vector2(to.X, to.Z);
            var fwd2 = new Vector2(fwd.X, fwd.Z);
            bool inFront = tp != 0 && (s.K[tp].St == 2 || s.K[tp].St == 3) && dist < reach
                && (dist < 1.0 || to2.Normalized().Dot(fwd2) > Math.Cos(GdMath.DegToRad(65.0)));
            var chest = tp != 0 ? s.K[tp].Pos + Mul(Mul(Up, 6.0), tsc) : Vector3.Zero;
            bool threat = tp != 0 && s.K[tp].St == 2 && (s.K[tp].Wind == 1 || s.K[tp].Wind == 3) && dist < reach + 4.0;
            // ---- arms: press = wind back, then the punch lands; {grab} held = guard (just before a blow = PARRY)
            foreach (string slot in ArmSlots)
            {
                int q = PilotOf(s, sq, slot);
                bool go;
                if (q != 0)
                {
                    go = (PressedOf(pressed, q) & 4) != 0;
                    sq.Block[slot] = ((s.Inputs.TryGetValue(q, out var inp) ? inp.B : 0) & 2) != 0;
                    if ((PressedOf(pressed, q) & 2) != 0)
                        sq.BlkT[slot] = s.Now;
                }
                else
                {
                    bool was = sq.Block.Get(slot, false);
                    sq.Block[slot] = threat && !sq.Aw.Has(slot);
                    if (sq.Block[slot] && !was)
                        sq.BlkT[slot] = s.Now;
                    go = inFront && !threat && (s.Now + (slot == "arm_l" ? 0.0 : 0.7)) % 1.6 < dt * 1.01;
                }
                if (busting)
                {
                    sq.Block[slot] = false;
                    go = false;
                }
                if (go && sq.Cd[slot] <= 0.0 && sq.Stag <= 0.0 && !sq.Aw.Has(slot))
                {
                    sq.Cd[slot] = ArmCd;
                    sq.Pc[slot] = sq.Pc[slot] + 1;
                    sq.Aw[slot] = ArmLand;
                }
                if (sq.Aw.Has(slot))
                {
                    sq.Aw[slot] = sq.Aw[slot] - dt;
                    if (sq.Aw[slot] <= 0.0)
                    {
                        sq.Aw.Remove(slot);
                        ArmLands(s, k, slot, q, tp, inFront, pos, fwd, chest);
                    }
                }
            }
            // ---- EMBLEM BUSTER: the gauge is full and any pilot presses {use} (not in the FINAL ATTACK window)
            if (!busting && sq.Gauge >= 1.0 && sq.Open != 2 && sq.Stag <= 0.0)
            {
                int who = 0;
                foreach (string slot in Slots)
                {
                    int q = PilotOf(s, sq, slot);
                    if (q != 0 && (PressedOf(pressed, q) & 8) != 0)
                        who = q;
                }
                if (who != 0)
                {
                    sq.Gauge = 0.0;
                    sq.BustT = 0.0;
                    sq.BustHit = false;
                    sq.Aw = new GdDict<string, double>();
                    sq.BustBy = who;
                    Snd(s, "st_final_charge", pos + Up * 8.0f, 2.0, 1.2);
                    Fx(s, "card", pos + Up * 12.0f, new Vector3(who, k, 1.0f), new Rgba(1.0f, 0.85f, 0.25f), 1.0, "EMBLEM BUSTER!!");
                    HeroVo(s, who, "sp");
                    s.LabCount?.Invoke("busts");
                }
            }
            if (sq.BustT >= 0.0)
            {
                sq.BustT += dt;
                if (sq.BustT >= BustWind)
                {
                    double bt = sq.BustT - BustWind;
                    var from = pos + Up * 7.9f + fwd * 1.6f;
                    bool on = tp != 0 && (s.K[tp].St == 2 || s.K[tp].St == 3) && dist < BustR
                        && (dist < 1.0 || to2.Normalized().Dot(fwd2) > Math.Cos(GdMath.DegToRad(28.0)));
                    if (!sq.BustHit)
                    {
                        sq.BustHit = true;
                        Snd(s, "st_visor_beam", from, 2.6, 0.55);
                        if (on)
                            Snd(s, "st_final_boom", chest, 2.0, 1.1);
                    }
                    if (on)
                    {
                        double dmg = BustDmg * (sq.Sup ? SuperPow : 1.0);
                        DamageKaiju(s, tp, dmg * dt / BustT, sq.BustBy);
                        if (bt % 0.25 < dt)
                        {
                            var gc = new Rgba(1.0f, 0.85f, 0.3f);
                            Hit(s, chest, bt < dt * 1.5 ? 2.0 : 0.9, "buster", sq.BustBy, tp, gc);
                            double rx = s.Rng.RandfRange(-1, 1);
                            double ry = s.Rng.RandfRange(-1, 1);
                            double rz = s.Rng.RandfRange(-1, 1);
                            Fx(s, "boom", chest + V3(rx, ry, rz), Vector3.Zero, gc, 2.2);
                        }
                    }
                    if (bt >= BustT)
                    {
                        sq.BustT = -1.0;
                        if (on)
                            Act(s, k, "head", tp);
                    }
                }
            }
            // ---- head beam, shoulder cannon, leg stomps
            foreach (string slot in GunSlots)
            {
                bool head = slot == "head";
                int q = PilotOf(s, sq, slot);
                double cdv = head ? BeamCd : CannonCd;
                double dmg = head ? BeamDmg * (sq.Sup ? SuperPow : 1.0) : CannonDmg * (sq.Sup ? SuperCannon : 1.0);
                var from = pos + Mul(Up, head ? 10.3 : 9.8) + (head ? Vector3.Zero : new Vector3(-fwd.Z, 0, fwd.X) * 1.6f);
                bool fire = false;
                var aim = fwd;
                if (q != 0)
                {
                    fire = (PressedOf(pressed, q) & 4) != 0;
                    var a = s.Inputs.TryGetValue(q, out var inp) && inp.A.HasValue ? inp.A.Value : fwd;
                    aim = a.LengthGd() > 0.1 ? a.Normalized() : fwd;
                }
                else if (tp != 0)
                {
                    fire = (s.Now + (head ? 0.0 : 1.1)) % (cdv * 1.8) < dt * 1.01;
                    aim = (chest - from).Normalized();
                    dmg *= 0.6;
                }
                if (fire && sq.Cd[slot] <= 0.0 && sq.BustT < 0.0)
                {
                    sq.Cd[slot] = cdv;
                    sq.Pc[slot] = sq.Pc[slot] + 1;
                    var end = from + aim * 40.0f;
                    var col = head ? new Rgba(0.4f, 0.9f, 1.0f) : new Rgba(1, 0.75f, 0.3f);
                    if (tp != 0 && (s.K[tp].St == 2 || s.K[tp].St == 3))
                    {
                        if (aim.AngleTo(chest - from) < GdMath.DegToRad(18.0) && from.DistanceTo(chest) < 45.0)
                        {
                            end = chest;
                            DamageKaiju(s, tp, dmg, q);
                            Fx(s, "boom", chest, Vector3.Zero, col, 1.2 * (!head && sq.Sup ? 1.6 : 1.0));
                            Snd(s, "st_hit_boom", chest, 1.6);
                            Hit(s, chest, 0.7, "beam", q, tp, col);
                            Act(s, k, slot, tp);
                        }
                    }
                    Fx(s, "beam", from, end, col, (head ? 0.5 : 0.35) * (!head && sq.Sup ? 2.2 : 1.0));
                    Snd(s, head ? "st_visor_beam" : "st_cannon", from, 1.7, !head && sq.Sup ? 0.8 : 1.0);
                }
            }
            foreach (string slot in LegSlots)
            {
                int q = PilotOf(s, sq, slot);
                if (q != 0 && (PressedOf(pressed, q) & 4) != 0 && sq.Cd[slot] <= 0.0)
                {
                    sq.Cd[slot] = 2.0;
                    sq.Pc[slot] = sq.Pc[slot] + 1;
                    Fx(s, "boom", pos + Up * 0.4f, Vector3.Zero, new Rgba(0.9f, 0.8f, 0.6f), 2.0);
                    Fx(s, "dust", pos, Vector3.Zero, new Rgba(0.85f, 0.78f, 0.6f), 1.2);
                    Snd(s, "st_robot_stomp", pos + Up * 0.5f, 1.8);
                    Hit(s, pos + Up, 0.8, "stomp", q, 0, new Rgba(0.9f, 0.8f, 0.6f));
                    if (tp != 0 && dist < 6.5 * tsc)
                    {
                        DamageKaiju(s, tp, 4.0, q);
                        Act(s, k, slot, tp);
                    }
                }
            }
            // ---- the finisher: the final form is on its knees, the robot is SUPER, everyone presses together
            if (tp != 0 && s.K[tp].St == 3 && sq.Sup)
            {
                if (sq.Open != 2)
                {
                    sq.Open = 2;
                    sq.Press = new GdDict<int, double>();
                    sq.DownT = 0.0;
                }
                sq.DownT += dt;
                var pilots = new List<int>();
                foreach (string slot in Slots)
                {
                    int q = PilotOf(s, sq, slot);
                    if (q != 0)
                    {
                        pilots.Add(q);
                        if ((PressedOf(pressed, q) & 8) != 0)
                            sq.Press[q] = s.Now;
                    }
                }
                bool ok = SyncOk(s, sq, pilots, SyncWin);
                if (!ok && sq.DownT >= FinishMajorityAt && pilots.Count >= 2)
                {
                    int inwin = pilots.Count(x => sq.Press.Has(x) && s.Now - sq.Press[x] <= SyncWin);
                    ok = inwin * 2 > pilots.Count;
                }
                if (ok)
                {
                    sq.St = 3;
                    sq.T = FinishAnim;
                    sq.Open = 0;
                    sq.FinTarget = tp;
                    s.K[tp].Fin = 1;
                    s.K[tp].T = FinishAnim + 1.0;
                    foreach (int x in pilots)
                        Bump(s.Finishers, x);
                    Cap(s, "FINAL ATTACK!!", "", Gold, "st_vo_final");
                    Snd(s, "st_final_charge", pos + Up * 10.0f, 2.0);
                    Fx(s, "shot", s.K[tp].Pos, new Vector3(tp, k, 0), new Rgba(1.0f, 0.85f, 0.3f), FinishAnim, "final");
                    s.LabNote?.Invoke("finisher_at", s.Now);
                }
            }
            else if (sq.Open == 2)
            {
                sq.Open = 0;
            }
        }
    }
}
