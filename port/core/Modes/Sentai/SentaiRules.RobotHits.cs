using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B6 (port/PHASE4.md P4-SEN-13): a robot arm's punch landing, a limb connecting (FULL BURST), the
    /// robot taking a blow (block, parry, falling apart).</summary>
    public static partial class SentaiRules
    {
        /// <summary>_arm_lands (game.gd:2466-2496): the robot steps into the punch; a miss swings, a hit lands (a
        /// DOUBLE PUNCH right after the other arm), the limb connects.</summary>
        public static void ArmLands(SentaiState s, int k, string slot, int q, int tp, bool inFront, Vector3 pos, Vector3 fwd, Vector3 chest)
        {
            var sq = s.SQ[k];
            sq.Yoff += slot == "arm_r" ? 0.16 : -0.16;
            string other = slot == "arm_r" ? "arm_l" : "arm_r";
            sq.Pos = ClampCity(pos + Mul(fwd, ArmLunge), 4.0);
            var side = Mul(new Vector3(-fwd.Z, 0, fwd.X), slot == "arm_r" ? 1.4 : -1.4);
            var fist = pos + Mul(fwd, 5.2 + ArmLunge) + side + Up * 8.3f;
            if (tp != 0 && inFront)
                fist = fist.Lerp(chest, 0.35);
            if (!inFront)
            {
                Snd(s, "st_robot_swing", fist, 1.5);
                sq.LastArm[slot] = s.Now;
                return;
            }
            double dmg = ArmDmg * (q != 0 ? 1.0 : 0.6) * (sq.Sup ? SuperPow : 1.0);
            if (s.Now - sq.LastArm[other] < DoubleT)
            {
                dmg += DoubleDmg;
                Fx(s, "pop", chest + Up * 5.0f, Vector3.Zero, new Rgba(0.3f, 0.8f, 1.0f), 3.0, "DOUBLE PUNCH!");
                Snd(s, "st_double_punch", fist, 2.0);
                Hit(s, fist, 1.8, "double", q, tp, new Rgba(0.4f, 0.85f, 1.0f));
                s.LabCount?.Invoke("doubles");
            }
            else
            {
                Snd(s, "st_robot_punch", fist, 1.8, s.Rng.RandfRange(0.92, 1.08));
                Hit(s, fist, 1.1, "robot_punch", q, tp, PunchCol);
            }
            DamageKaiju(s, tp, dmg, q);
            Fx(s, "boom", fist, Vector3.Zero, PunchCol, 1.6);
            s.LabCount?.Invoke("arm_hits");
            sq.LastArm[slot] = s.Now;
            Act(s, k, slot, tp);
        }

        /// <summary>_act (game.gd:2500-2526): a limb connected; enough different limbs within BURST_T (3-4 of the
        /// piloted ones) = FULL BURST, once per BURST_CD.</summary>
        public static void Act(SentaiState s, int k, string slot, int tp)
        {
            var sq = s.SQ[k];
            sq.Act[slot] = s.Now;
            if (tp == 0 || s.Now - sq.BurstT < BurstCd || (s.K[tp].St != 2 && s.K[tp].St != 3))
                return;
            int piloted = 0;
            foreach (string sl in Slots)
                if (PilotOf(s, sq, sl) != 0)
                    piloted++;
            int need = Math.Max(3, Math.Min(4, piloted));
            int n = 0;
            foreach (var kv in sq.Act)
                if (s.Now - kv.Value <= BurstT && (piloted < 3 || PilotOf(s, sq, kv.Key) != 0))
                    n++;
            if (n < need)
                return;
            sq.BurstT = s.Now;
            var at = s.K[tp].Pos + Up * 7.0f;
            Cap(s, "FULL BURST!!", "", new Rgba(0.3f, 0.85f, 1.0f), "st_vo_full_burst");
            DamageKaiju(s, tp, BurstDmg, PilotOf(s, sq, slot));
            for (int c = 0; c < 5; c++)
                Fx(s, "boom", at + V3(Math.Sin(c * 1.9) * 3.0, c * 0.8 - 1.0, Math.Cos(c * 1.9) * 3.0), Vector3.Zero, Pal[k % 2][c], 2.8);
            Snd(s, "st_final_boom", at, 1.6, 1.25);
            Hit(s, at, 2.4, "burst", -1, tp, new Rgba(0.4f, 0.9f, 1.0f));
            Fx(s, "shot", s.K[tp].Pos, new Vector3(tp, k, 0), new Rgba(0.4f, 0.9f, 1.0f), 1.6, "clash");
            s.LabCount?.Invoke("bursts");
        }

        /// <summary>_robot_hit (game.gd:2529-2594): a blow on the robot: from the front a block takes BLOCK_CUT per arm,
        /// a guard pressed just in time is a PARRY (no damage, the kaiju's attacks wait); a real blow rocks it (global
        /// randf_range); at 0 HP it falls apart and the pilots tumble out round it.</summary>
        public static void RobotHit(SentaiState s, int k, double dmg, Vector3 fromDir, int by, bool fx = true)
        {
            var sq = s.SQ[k];
            if (sq.St != 2 || sq.SupT > 0.0)
                return;
            double face = sq.Yaw + sq.Yoff;
            var fwd = FwdOf(face);
            if (fromDir.LengthGd() > 0.1 && fwd.Dot(-fromDir) > 0.3)
            {
                int blocks = 0;
                bool parry = false;
                foreach (string arm in new[] { "arm_l", "arm_r" })
                {
                    if (sq.Block.Get(arm, false))
                    {
                        blocks++;
                        if (fx && s.Now - sq.BlkT.Get(arm, -9.0) <= ParryT)
                            parry = true;
                    }
                }
                if (parry)
                {
                    sq.ParryT = s.Now;
                    int guard = sq.Block.Get("arm_l", false) ? PilotOf(s, sq, "arm_l") : PilotOf(s, sq, "arm_r");
                    var at = sq.Pos + fwd * 3.0f + Up * 9.0f;
                    var pc = new Rgba(0.6f, 0.95f, 1.0f);
                    Fx(s, "spark", at, -fromDir, pc, 3.0);
                    Fx(s, "boom", at, Vector3.Zero, pc, 1.6);
                    Snd(s, "st_limb_lock", at, 2.2, 1.3);
                    Hit(s, at, 1.5, "parry", guard, by, pc);
                    if (s.K.TryGetValue(by, out var kb))
                        for (int i = 0; i < 3; i++)
                            kb.Cd[i] = Math.Max(kb.Cd[i], 1.4);
                    s.LabCount?.Invoke("parries");
                    return;
                }
                if (blocks > 0)
                {
                    dmg *= 1.0 - BlockCut * blocks;
                    if (fx)
                    {
                        Snd(s, "st_limb_lock", sq.Pos + fwd * 3.0f + Up * 9.0f, 1.8, 0.9);
                        s.LabCount?.Invoke("blocks");
                    }
                }
            }
            sq.Hp -= dmg;
            if (fx && dmg >= 3.0)
            {
                sq.Yoff += s.Rng.RandfRange(-0.12, 0.12);
                sq.Pos = ClampCity(fromDir.LengthGd() > 0.1 ? sq.Pos + Mul(fromDir.Normalized(), Math.Min(dmg * 0.08, 0.8)) : sq.Pos, 4.0);
            }
            if (by != 0)
                Bump(s.Dealt, by, dmg);
            if (fx && dmg >= 3.0)
                Hit(s, sq.Pos + Up * 8.0f, GdMath.Clamp(dmg / 7.0, 0.6, 2.2), "robot_hit", by, -1, new Rgba(1.0f, 0.6f, 0.3f));
            if (sq.Hp <= 0.0)
            {
                sq.Hp = 0.0;
                sq.St = 0;
                sq.Ccd = CombineCd;
                sq.Open = 0;
                sq.Sup = false;
                sq.Aw = new GdDict<string, double>();
                sq.BustT = -1.0;
                Cap(s, "DAI-YARDOH IS DOWN!", "", new Rgba(0.95f, 0.35f, 0.25f));
                Fx(s, "boom", sq.Pos + Up * 6.0f, Vector3.Zero, new Rgba(1.0f, 0.5f, 0.1f), 5.0);
                Snd(s, "st_robot_down", sq.Pos + Up * 6.0f, 2.0);
                SndLater(s, 0.8, "st_vo_laugh", null, 0.9);
                int i = 0;
                foreach (var kv in sq.Slots)
                {
                    var p = Pl(s, kv.Value);
                    if (p != null)
                    {
                        Park(p, false);
                        double a = GdMath.TAU * i / 6.0;
                        p.Pos = sq.Pos + V3(Math.Cos(a) * 4.0, 1.0, Math.Sin(a) * 4.0);
                        Knock(s, p, V3(Math.Cos(a), 0, Math.Sin(a)), 6.0, 1.5);
                        i++;
                    }
                }
                s.LabCount?.Invoke("robot_broke");
            }
        }
    }
}
