using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B2 (port/PHASE4.md P4-SEN-09): the dive kick, the punch chain and juggles, the launcher, a hero
    /// connecting (team attack trigger), RAINBOW BURST, the pose.</summary>
    public static partial class SentaiRules
    {
        static readonly Rgba Gold = new Rgba(1.0f, 0.85f, 0.2f);
        static readonly Rgba PunchCol = new Rgba(1, 0.95f, 0.6f);

        /// <summary>_dive: DIVE KICK from the air, down and forward where the hero aims.</summary>
        public static void Dive(SentaiState s, int pid, SentaiHero h, SentaiBody p)
        {
            h.DiveT = DiveT;
            h.RollD = p.AimFlat;
            Mv(h, 9);
            Snd(s, "st_swipe", p.Pos + Up, 1.0, 1.4);
            s.LabCount?.Invoke("dives");
        }

        /// <summary>_dive_tick (game.gd:1707-1747): the dive's flight; on the kaiju it hits (a juggle if it is up there)
        /// and bounces the hero back up; landing ends it.</summary>
        public static void DiveTick(SentaiState s, int pid, SentaiHero h, SentaiBody p, double dt)
        {
            h.DiveT -= dt;
            var f = h.RollD;
            p.Vel = f * 11.0f + new Vector3(0, -1, 0) * 7.5f;
            p.LastV = p.Vel;
            var me = p.Pos;
            bool landed = h.DiveT < DiveT - 0.08 && p.AirT <= 0.0;
            var col = HeroColor(s, pid);
            foreach (var kv in s.K)
            {
                int kp = kv.Key;
                var k = kv.Value;
                var kb = Pl(s, kp);
                if (kb == null || k.St != 0)
                    continue;
                var to = kb.Pos - me;
                if (to.LengthGd() < 1.8 || (landed && new Vector2(to.X, to.Z).LengthGd() < 2.4 && Math.Abs(to.Y) < 1.5))
                {
                    h.DiveT = 0.0;
                    var at = kb.Pos + Up * 0.4f;
                    DamageKaiju(s, kp, DiveDmg, pid);
                    if (k.Air > 0.0 && k.Jn < 5)
                    {
                        k.Jn++;
                        k.Air = AirT * 0.8;
                        KnockBody(s, kb, AirT);
                        kb.Vel = new Vector3((float)(kb.Vel.X * 0.3), (float)Math.Max(kb.Vel.Y, 5.0), (float)(kb.Vel.Z * 0.3));
                        Fx(s, "pop", at + Up * 1.8f, Vector3.Zero, col, 0.8, "JUGGLE x" + (k.Jn + 1) + "!");
                    }
                    else
                    {
                        KnockBody(s, kb, 0.6);
                        kb.Vel = new Vector3(f.X, 0, f.Z) * 5.0f + Up * 2.0f;
                    }
                    p.Vel = -f * 3.0f + Up * 6.5f;
                    p.LastV = p.Vel;
                    Snd(s, "st_punch", at, 1.3, 0.8);
                    Fx(s, "boom", at, Vector3.Zero, col, 0.9);
                    Hit(s, at, 1.1, "dive", pid, kp, col);
                    Connect(s, pid, kp, false);
                    s.LabCount?.Invoke("dives_hit");
                    return;
                }
            }
            if (landed || h.DiveT <= 0.0)
            {
                h.DiveT = 0.0;
                p.Vel = f * 2.0f;
                p.LastV = p.Vel;
                Fx(s, "dust", me - Up * 0.8f, Vector3.Zero, new Rgba(0.85f, 0.8f, 0.7f), 0.5);
            }
        }

        /// <summary>_punch (game.gd:1750-1812): a juggle on a launched kaiju, the chain (jab, cross, kick, the 4th the
        /// LAUNCHER), a giant's toe, or a whiff (one global randf_range).</summary>
        public static void DoPunch(SentaiState s, int pid, SentaiHero h, SentaiBody p)
        {
            var f = p.AimFlat;
            var me = p.Pos;
            foreach (var kv in s.K)
            {
                int kp = kv.Key;
                var k = kv.Value;
                var kb = Pl(s, kp);
                if (kb == null)
                    continue;
                if (k.St == 0)
                {
                    var to = kb.Pos - me;
                    float flat = new Vector2(to.X, to.Z).LengthGd();
                    bool air = k.Air > 0.0 && kb.Pos.Y > 1.6;
                    if (air && flat < 2.9 && to.Y < 4.5 && k.Jn < 5)
                    {
                        k.Jn++;
                        k.Air = AirT * 0.8;
                        KnockBody(s, kb, AirT);
                        kb.Vel = new Vector3((float)(kb.Vel.X * 0.3), (float)Math.Max(kb.Vel.Y, 5.5), (float)(kb.Vel.Z * 0.3));
                        Mv(h, 4);
                        DamageKaiju(s, kp, JuggleDmg, pid);
                        Snd(s, "st_punch", kb.Pos, 1.1, 1.3 + 0.06 * k.Jn);
                        Hit(s, kb.Pos + Up * 0.6f, 0.8, "juggle", pid, kp, HeroColor(s, pid));
                        Fx(s, "pop", kb.Pos + Up * 2.2f, Vector3.Zero, HeroColor(s, pid), 0.8, "JUGGLE x" + (k.Jn + 1) + "!");
                        Connect(s, pid, kp, false);
                        s.LabCount?.Invoke("juggles");
                        return;
                    }
                    if (flat < 2.4 && Math.Abs(to.Y) < 1.8 && Front(me, f, kb.Pos, 0.25))
                    {
                        if (s.Now - h.ChainT > ChainT)
                            h.Chain = 0;
                        h.Chain++;
                        h.ChainT = s.Now;
                        Mv(h, Math.Min(h.Chain, 4));
                        var at = kb.Pos + Up * 0.6f;
                        if (h.Chain >= 4)
                        {
                            h.Chain = 0;
                            h.ComboT = s.Now;
                            Bump(s.Combos, pid);
                            DamageKaiju(s, kp, LaunchDmg, pid);
                            Snd(s, "st_combo", at, 1.4);
                            if (Launch(s, kp, f, pid))
                            {
                                Fx(s, "pop", at + Up * 1.6f, Vector3.Zero, HeroColor(s, pid), 1.2, "LAUNCHER!");
                                Hit(s, at, 1.6, "launch", pid, kp, HeroColor(s, pid));
                            }
                            else
                            {
                                KnockBody(s, kb, 0.4);
                                Hit(s, at, 1.2, "heavy", pid, kp, HeroColor(s, pid));
                            }
                        }
                        else
                        {
                            DamageKaiju(s, kp, Punch[h.Chain - 1], pid);
                            Snd(s, "st_punch", at, 1.0, 1.0 + 0.14 * (h.Chain - 1));
                            Hit(s, at, 0.3 + 0.15 * h.Chain, "punch", pid, kp, PunchCol);
                            Fx(s, "boom", at, Vector3.Zero, PunchCol, 0.25 + 0.08 * h.Chain);
                        }
                        Connect(s, pid, kp, false);
                        return;
                    }
                }
                else if (k.St == 2)
                {
                    var d = k.Pos - me;
                    if (new Vector2(d.X, d.Z).LengthGd() < 4.5 * (k.Form >= 2 ? FinalScale / GiantScale : 1.0))
                    {
                        Mv(h, 1);
                        DamageKaiju(s, kp, 1.0, pid);
                        Snd(s, "st_punch", me + f * 0.6f + Up * 0.5f, 0.6, 1.35);
                        Hit(s, me + f * 0.6f + Up * 0.5f, 0.2, "toe", pid, kp, PunchCol);
                        return;
                    }
                }
            }
            Mv(h, 1 + h.MvN % 2);
            Snd(s, "st_whiff", me + Up, 0.8, s.Rng.RandfRange(0.95, 1.1));
        }

        /// <summary>_launch(kp, f, by): the chain's finisher puts the kaiju in the air (once per 4 s), for juggles.</summary>
        public static bool Launch(SentaiState s, int kp, Vector3 f, int by)
        {
            var k = s.K[kp];
            var kb = Pl(s, kp);
            if (kb == null || k.LaunchCd > 0.0 || k.St != 0)
                return false;
            k.LaunchCd = 4.0;
            k.Air = AirT;
            k.Jn = 0;
            KnockBody(s, kb, AirT + 0.4);
            kb.Vel = new Vector3(f.X, 0, f.Z).Normalized() * 1.5f + Up * (float)LaunchUp;
            Fx(s, "launch", kb.Pos, new Vector3(by, kp, 0), s.HR.Has(by) ? HeroColor(s, by) : Gold, 1.0);
            s.LabCount?.Invoke("launches");
            return true;
        }

        /// <summary>_connect(pid, kp, special): a hero hit the kaiju; three different heroes within TEAM_T (or two
        /// specials within SP_TEAM_T) set off the squad's RAINBOW BURST (once per TEAM_CD).</summary>
        public static void Connect(SentaiState s, int pid, int kp, bool special)
        {
            var h = s.HR[pid];
            h.HitT = s.Now;
            if (special)
                h.SpT = s.Now;
            var q = s.SQ[h.Sq];
            if (s.Now - q.TeamT < TeamCd)
                return;
            int n = 0, nsp = 0;
            foreach (int x in q.Ids)
            {
                if (s.HR.TryGetValue(x, out var hx))
                {
                    if (s.Now - hx.HitT <= TeamT)
                        n++;
                    if (s.Now - hx.SpT <= SpTeamT)
                        nsp++;
                }
            }
            if (n >= 3 || nsp >= 2)
                TeamAttack(s, h.Sq, kp, pid);
        }

        /// <summary>_team_attack: RAINBOW BURST: a ring of explosions in the squad's colours, big damage, a launch.</summary>
        public static void TeamAttack(SentaiState s, int k, int kp, int by)
        {
            var q = s.SQ[k];
            q.TeamT = s.Now;
            var kb = Pl(s, kp);
            if (kb == null)
                return;
            var at = kb.Pos;
            Cap(s, "RAINBOW BURST!!", "", Gold, "st_vo_rainbow");
            Snd(s, "st_team_pose", at + Up * 1.5f, 2.0);
            for (int c = 0; c < 6; c++)
            {
                double a = GdMath.TAU * c / 6.0;
                Fx(s, "boom", at + V3(Math.Cos(a) * 2.2, 1.0 + c * 0.3, Math.Sin(a) * 2.2), Vector3.Zero, Pal[k % 2][c], 1.6);
            }
            DamageKaiju(s, kp, TeamDmg, by);
            Hit(s, at + Up, 2.2, "team", by, kp, Gold);
            if (!Launch(s, kp, new Vector3(0, 0, -1), by))
                KnockBody(s, kb, 1.0);
            s.LabCount?.Invoke("team_attacks");
        }

        /// <summary>_pose (game.gd:1876-1913): the heroic stance: arms the SPECIAL (MAX right after a chain), a coloured
        /// explosion, the roll call or a kiai (global randf), and three posing together = the team pose.</summary>
        public static void Pose(SentaiState s, int pid)
        {
            var h = s.HR[pid];
            var p = Pl(s, pid)!;
            h.PoseCd = PoseCd;
            h.PoseT = PoseFreeze;
            h.Sp = SpecialArm;
            h.SpMax = s.Now - h.ComboT < MaxAfter;
            h.PosedAt = s.Now;
            Mv(h, 12);
            Bump(s.Poses, pid);
            var f = p.AimFlat;
            var col = HeroColor(s, pid);
            double big = 1.4 * (h.SpMax ? 1.5 : 1.0);
            Fx(s, "boom", p.Pos - f * 1.8f + Up * 0.9f, Vector3.Zero, col, big);
            Fx(s, "pop", p.Pos + Up * 1.6f, Vector3.Zero, col, 0.6, ColorNames[h.Sq % 2][h.Ci] + (h.SpMax ? "!! MAX" : "!"));
            HeroVo(s, pid, !h.Called || s.Rng.Randf() < RollCallP ? "call" : "kiai");
            h.Called = true;
            Snd(s, "st_pose_boom", p.Pos - f * 1.8f + Up * 0.9f, 1.4, s.Rng.RandfRange(0.92, 1.08));
            var q = s.SQ[h.Sq];
            int n = 0;
            foreach (int x in q.Ids)
                if (s.HR.TryGetValue(x, out var hx) && Math.Abs((hx.PosedAt ?? -9.0) - s.Now) < 1.0)
                    n++;
            if (n >= 3 && s.Now - q.TeamPose > 3.0)
            {
                q.TeamPose = s.Now;
                Cap(s, "YARDRANGER!!", "", Gold, "st_vo_team");
                Snd(s, "st_team_pose", p.Pos + Up * 1.5f, 2.0);
                foreach (int x in q.Ids)
                {
                    var qp = Pl(s, x);
                    if (qp != null)
                        Fx(s, "boom", qp.Pos - qp.AimFlat * 2.5f + Up * 1.5f, Vector3.Zero, HeroColor(s, x), 2.2);
                }
                foreach (var kv in s.K)
                {
                    var kb = Pl(s, kv.Key);
                    if (kb != null && kv.Value.St == 0 && kb.Pos.DistanceTo(p.Pos) < 12.0)
                    {
                        DamageKaiju(s, kv.Key, TeamPoseDmg, pid);
                        KnockBody(s, kb, 1.0);
                    }
                }
            }
        }
    }
}
