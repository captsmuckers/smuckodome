using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B4 (port/PHASE4.md P4-SEN-11): the squad: the GATTAI window and combining, assembling, SUPER
    /// GATTAI, the FINAL ATTACK sequence, parking the pilots, a slot's pilot.</summary>
    public static partial class SentaiRules
    {
        static readonly Rgba Cyan = new Rgba(0.3f, 0.8f, 1.0f);

        /// <summary>_squad_tick (game.gd:2089-2167): on foot with a giant out: the GATTAI window (in sync, loosening
        /// after SYNC_LOOSEN, forced at SYNC_FORCE); assembling; the robot (SUPER GATTAI when the final form is out,
        /// then the robot tick); the FINAL ATTACK run-up and the boom (one global shuffle for the cheering voices).</summary>
        public static void SquadTick(SentaiState s, int k, double dt, GdDict<int, int> pressed)
        {
            var sq = s.SQ[k];
            sq.Ccd = Math.Max(0.0, sq.Ccd - dt);
            var ids = Present(s, sq.Ids);
            switch (sq.St)
            {
                case 0:
                {
                    bool giant = false;
                    foreach (var kv in s.K)
                        if ((kv.Value.St == 2 || kv.Value.St == 3 || kv.Value.St == 5) && Pl(s, kv.Key) != null)
                            giant = true;
                    if (giant && sq.Ccd <= 0.0 && ids.Count > 0)
                    {
                        if (sq.Open != 1)
                        {
                            sq.Open = 1;
                            sq.OpenT = 0.0;
                            sq.Press = new GdDict<int, double>();
                            Cap(s, "GATTAI!?", "", Cyan, "st_vo_gattai_q");
                        }
                        sq.OpenT += dt;
                        double win = sq.OpenT < SyncLoosen ? SyncWin : SyncWinLate;
                        if (SyncOk(s, sq, ids, win) || sq.OpenT >= SyncForce)
                        {
                            sq.Forced = sq.OpenT >= SyncForce;
                            Combine(s, k, ids);
                        }
                    }
                    else
                    {
                        sq.Open = 0;
                    }
                    break;
                }
                case 1:
                    sq.T -= dt;
                    ParkPilots(s, k);
                    if (sq.T <= 0.0)
                    {
                        sq.St = 2;
                        SndUi(s, "st_vo_kansei", 0.9);
                        Fx(s, "shot", sq.Pos, new Vector3(-1, k, 0), Cyan, 2.4, "robot");
                    }
                    break;
                case 2:
                    if (sq.SupT > 0.0)
                    {
                        sq.SupT -= dt;
                        ParkPilots(s, k);
                        if (sq.SupT <= 0.0)
                        {
                            sq.Sup = true;
                            sq.Hp = RobotHp;
                            SndUi(s, "st_vo_super_kansei", 0.9);
                            Fx(s, "shot", sq.Pos, new Vector3(-1, k, 0), new Rgba(1.0f, 0.8f, 0.3f), 2.2, "robot");
                            s.LabNote?.Invoke("super_at", s.Now);
                        }
                        return;
                    }
                    if (!sq.Sup && FinalOut(s))
                    {
                        sq.SupT = SuperT;
                        Cap(s, "SUPER GATTAI!!", "", new Rgba(1.0f, 0.8f, 0.25f), "st_vo_super_gattai");
                        return;
                    }
                    RobotTick(s, k, dt, pressed);
                    ParkPilots(s, k);
                    break;
                case 3:
                {
                    sq.T -= dt;
                    int ft = sq.FinTarget;
                    if (s.K.Has(ft) && sq.T > FinishAnim - 1.6)
                    {
                        var to = s.K[ft].Pos - sq.Pos;
                        to.Y = 0.0f;
                        sq.Yaw = Math.Atan2(-to.X, -to.Z);
                        sq.Yoff = 0.0;
                        if (to.LengthGd() > 7.5)
                        {
                            sq.Pos = sq.Pos + Mul(to.Normalized(), Math.Min(to.LengthGd() - 7.5, 14.0 * dt));
                            sq.Walk = 1.0;
                        }
                    }
                    else
                    {
                        sq.Walk = 0.0;
                    }
                    ParkPilots(s, k);
                    if (sq.T <= 0.0)
                    {
                        int tp = sq.FinTarget;
                        if (s.K.TryGetValue(tp, out var kt))
                        {
                            var at = kt.Pos + Up * 7.0f;
                            kt.St = 4;
                            Fx(s, "boom", at, Vector3.Zero, new Rgba(1.0f, 0.4f, 0.1f), 10.0);
                            Hit(s, at, 3.0, "final", -1, tp, new Rgba(1.0f, 0.85f, 0.3f));
                            Snd(s, "st_final_boom", at, 2.4);
                            SndUi(s, "st_victory", 0.9);
                            var cheer = Present(s, sq.Ids);
                            s.Rng.Shuffle(cheer);
                            for (int i = 0; i < Math.Min(3, cheer.Count); i++)
                                HeroVo(s, cheer[i], "yatta", 0.5 + 0.15 * i);
                            for (int c = 0; c < 6; c++)
                                Fx(s, "boom", at + V3(Math.Sin(c * 1.3) * 6.0, -3.0 + c * 2.0, Math.Cos(c * 1.3) * 6.0), Vector3.Zero, Pal[k % 2][c], 5.0);
                        }
                        sq.St = 2;
                        sq.Open = 0;
                    }
                    break;
                }
            }
        }

        /// <summary>_combine(k, ids) (game.gd:2170-2215): GATTAI: the robot assembles at the squad's middle facing its
        /// kaiju, each hero in their colour's slot, parked inside.</summary>
        public static void Combine(SentaiState s, int k, List<int> ids)
        {
            var sq = s.SQ[k];
            var c = Vector3.Zero;
            foreach (int q in ids)
                c += Pl(s, q)!.Pos;
            c /= (float)ids.Count;
            c.Y = 0.0f;
            sq.Pos = ClampCity(c, 6.0);
            int tp = TargetOf(s, k);
            sq.Yaw = 0.0;
            if (tp != 0)
            {
                var d = s.K[tp].Pos - sq.Pos;
                sq.Yaw = Math.Atan2(-d.X, -d.Z);
            }
            sq.St = 1;
            sq.T = AssembleT;
            sq.Hp = RobotHp;
            sq.Open = 0;
            sq.Press = new GdDict<int, double>();
            sq.Slots = new GdDict<string, int>();
            sq.Pc = new GdDict<string, int>();
            sq.Cd = new GdDict<string, double>();
            sq.Block = new GdDict<string, bool>();
            sq.Aw = new GdDict<string, double>();
            sq.Act = new GdDict<string, double>();
            sq.Stag = 0.0;
            sq.Trip = 0.0;
            sq.Yoff = 0.0;
            sq.Sup = false;
            sq.SupT = 0.0;
            sq.Vel = Vector2.Zero;
            sq.Yv = 0.0;
            sq.BlkT = new GdDict<string, double>();
            sq.Gauge = 0.0;
            sq.BustT = -1.0;
            foreach (string slot in Slots)
            {
                sq.Slots[slot] = 0;
                sq.Pc[slot] = 0;
                sq.Cd[slot] = 0.0;
            }
            foreach (int q in ids)
            {
                sq.Slots[Slots[s.HR[q].Ci]] = q;
                Park(Pl(s, q)!, true);
            }
            Cap(s, "GATTAI!!", "", Cyan, "st_vo_gattai");
            s.LabNote?.Invoke("combined_at", s.Now);
            s.LabCombinedForced?.Invoke(sq.Forced);
        }

        /// <summary>_park_pilots(k): every pilot parked at the robot (their camera follows their own body).</summary>
        public static void ParkPilots(SentaiState s, int k)
        {
            var sq = s.SQ[k];
            foreach (var kv in sq.Slots)
            {
                var p = Pl(s, kv.Value);
                if (p != null)
                {
                    if (!p.Freeze)
                        Park(p, true);
                    p.Pos = sq.Pos + Mul(Up, GiantY);
                }
            }
        }

        /// <summary>_pilot_of(s, slot): the slot's person or bot (with a body), or 0 (autopilot).</summary>
        public static int PilotOf(SentaiState s, SentaiSquad q, string slot)
        {
            int x = q.Slots.Get(slot, 0);
            return x != 0 && Pl(s, x) != null ? x : 0;
        }
    }
}
