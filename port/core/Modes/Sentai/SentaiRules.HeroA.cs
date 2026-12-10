using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B1 (port/PHASE4.md P4-SEN-08): a hero on foot: the tick, the buttons (pose / blaster / punch /
    /// heavy / dive / roll / ukemi), the move number, ukemi, the dodge roll, the blaster, the heavy.</summary>
    public static partial class SentaiRules
    {
        static readonly int[] SnapMoves = { 1, 2, 3, 4, 6, 7, 9, 11 };

        /// <summary>_hero_tick (game.gd:1465-1473): the hero acts; a new attack snaps the body round to its aim
        /// (SnapYaw = the basis yaw, Facing = the aim).</summary>
        public static void HeroTick(SentaiState s, int pid, double dt, int pr)
        {
            var h = s.HR[pid];
            int n0 = h.MvN;
            HeroActs(s, pid, dt, pr);
            var p = Pl(s, pid);
            if (p != null && h.MvN != n0 && Array.IndexOf(SnapMoves, h.Mv) >= 0 && !p.Freeze && p.Knocked <= 0.0)
            {
                var f = p.AimFlat;
                p.SnapYaw = Math.Atan2(-f.X, -f.Z);
                p.Facing = f;
            }
        }

        /// <summary>_hero_acts (game.gd:1476-1561): cooldowns; a pilot only drops a held charge; on foot: the body's own
        /// slap / grab / use / crouch masked off, the GATTAI press, flung (UKEMI with {jump}), rolling, diving, then
        /// {crouch} roll, {use} pose, {grab} blaster, {slap} special / dive / punch, held {slap} = the HEAVY.</summary>
        public static void HeroActs(SentaiState s, int pid, double dt, int pr)
        {
            var h = s.HR[pid];
            h.PoseCd = Math.Max(0.0, h.PoseCd - dt);
            h.PoseT = Math.Max(0.0, h.PoseT - dt);
            h.Cd = Math.Max(0.0, h.Cd - dt);
            h.Sp = Math.Max(0.0, h.Sp - dt);
            h.Inv = Math.Max(0.0, h.Inv - dt);
            h.RollCd = Math.Max(0.0, h.RollCd - dt);
            h.BlastCd = Math.Max(0.0, h.BlastCd - dt);
            h.HeavyCd = Math.Max(0.0, h.HeavyCd - dt);
            h.FaceT = Math.Max(0.0, h.FaceT - dt);
            if (PilotSq(s, pid) >= 0)
            {
                h.Hold = -1.0;
                return;
            }
            var p = Pl(s, pid);
            if (p == null)
                return;
            p.ButtonMask = FootMask;
            p.GrabImmune = Math.Max(p.GrabImmune, 0.3);
            p.FaceAim = h.FaceT > 0.0 || h.Hold >= HeavyT;
            int b = s.Inputs.TryGetValue(pid, out var inp) ? inp.B : 0;
            var q = s.SQ[h.Sq];
            if ((pr & 8) != 0 && q.Open == 1)
                q.Press[pid] = s.Now;
            if (p.Knocked > 0.0)
            {
                h.KoT += dt;
                h.Hold = -1.0;
                if ((pr & 1) != 0 && h.KoT >= TechAfter && h.Flung)
                    Tech(s, pid, h, p);
                return;
            }
            if (h.KoT > 0.0)
            {
                if (h.Flung)
                    h.Inv = Math.Max(h.Inv, WakeInv);
                h.KoT = 0.0;
                h.Flung = false;
            }
            if (h.RollT > 0.0)
            {
                h.RollT -= dt;
                var rd = h.RollD;
                p.Vel = V3(rd.X * RollSpeed, Math.Min(p.Vel.Y, 1.5), rd.Z * RollSpeed);
                p.LastV = p.Vel;
                if (h.RollT <= 0.0)
                {
                    p.Vel = V3(rd.X * 3.0, p.Vel.Y, rd.Z * 3.0);
                    p.LastV = p.Vel;
                }
                return;
            }
            if (h.DiveT > 0.0)
            {
                DiveTick(s, pid, h, p, dt);
                return;
            }
            if ((pr & 256) != 0 && h.RollCd <= 0.0)
            {
                Roll(s, pid, h, p);
                return;
            }
            if ((pr & 8) != 0 && q.Open != 1 && h.PoseCd <= 0.0)
            {
                h.Hold = -1.0;
                Pose(s, pid);
                return;
            }
            if ((b & 2) != 0 && h.BlastCd <= 0.0 && h.Hold < HeavyT)
                Blast(s, pid, h, p);
            if ((pr & 4) != 0 && h.Cd <= 0.0)
            {
                h.Cd = PunchCd;
                if (h.Sp > 0.0)
                {
                    h.Hold = -1.0;
                    Special(s, pid);
                    return;
                }
                if (p.AirT > 0.12 && p.Pos.Y > 0.9)
                {
                    h.Hold = -1.0;
                    Dive(s, pid, h, p);
                    return;
                }
                h.Hold = 0.0;
                DoPunch(s, pid, h, p);
            }
            else if ((b & 4) != 0 && h.Hold >= 0.0)
            {
                double was = h.Hold;
                h.Hold = was + dt;
                if (was < HeavyT && h.Hold >= HeavyT)
                {
                    Mv(h, 5);
                    Snd(s, "st_grow", p.Pos + Up, 0.6, 2.2);
                }
                if (h.Hold >= HeavyFull + 0.6)
                    Heavy(s, pid, h, p);
            }
            else if ((b & 4) == 0 && h.Hold >= 0.0)
            {
                if (h.Hold >= HeavyT && h.HeavyCd <= 0.0)
                    Heavy(s, pid, h, p);
                else if (h.Mv == 5)
                    Mv(h, 0);
                h.Hold = -1.0;
            }
        }

        /// <summary>_mv(h, kind): the hero's current move for every screen's animation (MV_ANIM); a new number every
        /// time one starts; an attack faces the aim for a moment.</summary>
        public static void Mv(SentaiHero h, int kind)
        {
            h.Mv = kind;
            h.MvN++;
            if (kind != 0)
                h.FaceT = 0.45;
        }

        /// <summary>_tech: UKEMI: flung, the hero flips upright in the air and gets control back.</summary>
        public static void Tech(SentaiState s, int pid, SentaiHero h, SentaiBody p)
        {
            p.Knocked = 0.0;
            var v = p.Vel;
            p.Vel = V3(v.X * 0.3, Math.Max(v.Y * 0.4, 4.0), v.Z * 0.3);
            p.LastV = p.Vel;
            p.AngVel = Vector3.Zero;
            h.Inv = TechInv;
            h.KoT = 0.0;
            h.Flung = false;
            Mv(h, 10);
            Fx(s, "spark", p.Pos + Up * 0.8f, Up, HeroColor(s, pid), 0.7);
            Snd(s, "st_whiff", p.Pos + Up, 1.0, 1.5);
            s.LabCount?.Invoke("techs");
        }

        /// <summary>_roll: DODGE ROLL along the stick (no stick: a back-step away from the aim), invulnerable.</summary>
        public static void Roll(SentaiState s, int pid, SentaiHero h, SentaiBody p)
        {
            var m = s.Inputs.TryGetValue(pid, out var inp) ? inp.M : Vector2.Zero;
            var d = new Vector3(m.X, 0, m.Y);
            d = d.LengthGd() > 0.2 ? d.Normalized() : -p.AimFlat;
            h.RollD = d;
            h.RollT = RollT;
            h.RollCd = RollCd;
            h.Inv = Math.Max(h.Inv, RollInv);
            h.Hold = -1.0;
            Mv(h, 8);
            h.FaceT = 0.0;
            Fx(s, "dust", p.Pos - Up * 0.8f, Vector3.Zero, new Rgba(0.85f, 0.8f, 0.7f), 0.35);
            Snd(s, "st_whiff", p.Pos + Up * 0.5f, 0.9, 0.8);
            s.LabCount?.Invoke("rolls");
        }

        /// <summary>_blast: HERO BLASTER: a quick shot where the hero aims (3D), hitting the nearest kaiju along it.</summary>
        public static void Blast(SentaiState s, int pid, SentaiHero h, SentaiBody p)
        {
            h.BlastCd = BlastCd;
            Mv(h, 7);
            var col = HeroColor(s, pid);
            var f0 = p.AimFlat;
            var from = p.Pos + Up * 0.3f + f0 * 0.55f + new Vector3(-f0.Z, 0, f0.X) * 0.18f;
            var aim = s.Inputs.TryGetValue(pid, out var inp) && inp.A.HasValue ? inp.A.Value : p.AimFlat;
            aim = aim.LengthGd() > 0.1 ? aim.Normalized() : p.AimFlat;
            var end = from + Mul(aim, BlastR);
            int best = 0;
            double bt = double.PositiveInfinity;
            foreach (var kv in s.K)
            {
                int kp = kv.Key;
                var k = kv.Value;
                var kb = Pl(s, kp);
                if (kb == null || (k.St != 0 && k.St != 2))
                    continue;
                var c = k.St == 0 ? kb.Pos + Up * 0.3f : k.Pos + Up * 4.0f;
                double rad = k.St == 0 ? 1.0 : 3.5 * (k.Form >= 2 ? FinalScale / GiantScale : 1.0);
                float along = (c - from).Dot(aim);
                if (along < 0.0 || along > BlastR + rad)
                    continue;
                if ((from + aim * along).DistanceTo(c) < rad && along < bt)
                {
                    bt = along;
                    best = kp;
                }
            }
            if (best != 0)
            {
                end = from + Mul(aim, bt);
                DamageKaiju(s, best, BlastDmg * (s.K[best].St == 0 ? 1.0 : 0.5), pid);
                Fx(s, "boom", end, Vector3.Zero, col, 0.3);
                Hit(s, end, 0.25, "blast", pid, best, col);
                h.HitT = s.Now;
                s.LabCount?.Invoke("blasts_hit");
            }
            Fx(s, "beam", from, end, col, 0.14);
            Snd(s, "st_visor_beam", from, 0.6, 1.7);
            s.LabCount?.Invoke("blasts");
        }

        /// <summary>_heavy: the charged swing: big damage, shoves the kaiju back and breaks its tail-sweep wind-up (a
        /// giant: its toe).</summary>
        public static void Heavy(SentaiState s, int pid, SentaiHero h, SentaiBody p)
        {
            double u = GdMath.Clamp((h.Hold - HeavyT) / (HeavyFull - HeavyT), 0.0, 1.0);
            h.Hold = -1.0;
            h.HeavyCd = HeavyCd;
            h.Cd = Math.Max(h.Cd, 0.35);
            Mv(h, 6);
            var f = p.AimFlat;
            var me = p.Pos;
            p.Vel += f * 4.0f;
            p.LastV = p.Vel;
            var col = HeroColor(s, pid);
            Snd(s, "st_robot_swing", me + Up, 0.8, 1.6);
            s.LabCount?.Invoke("heavies");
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
                    var t2 = new Vector2(to.X, to.Z);
                    if (t2.LengthGd() < 2.9 && Math.Abs(to.Y) < 2.2 && Front(me, f, kb.Pos, 0.1))
                    {
                        double dmg = GdMath.Lerp(HeavyDmg[0], HeavyDmg[1], u);
                        DamageKaiju(s, kp, dmg, pid);
                        var at = kb.Pos + Up * 0.6f;
                        s.Pend = s.Pend.Where(e => e.Id != kp).ToList();
                        k.Wind = 0;
                        k.WindT = 0.0;
                        KnockBody(s, kb, 0.45 + 0.45 * u);
                        var away = t2.LengthGd() > 0.1 ? new Vector3(to.X, 0, to.Z).Normalized() : f;
                        kb.Vel = Mul(away, 6.0 + 7.0 * u) + Mul(Up, 2.0 + 2.0 * u);
                        Snd(s, "st_combo", at, 1.2 + 0.4 * u, 0.85);
                        Fx(s, "boom", at, Vector3.Zero, col, 0.8 + 0.8 * u);
                        Hit(s, at, 0.9 + 0.9 * u, "heavy", pid, kp, col);
                        if (u >= 0.99)
                            Fx(s, "pop", at + Up * 1.6f, Vector3.Zero, col, 1.0, "SMASH!");
                        Connect(s, pid, kp, false);
                        s.LabCount?.Invoke("heavies_hit");
                        return;
                    }
                }
                else if (k.St == 2)
                {
                    var d = k.Pos - me;
                    if (new Vector2(d.X, d.Z).LengthGd() < 4.8 * (k.Form >= 2 ? FinalScale / GiantScale : 1.0))
                    {
                        DamageKaiju(s, kp, 3.0, pid);
                        Hit(s, me + f * 0.6f + Up * 0.5f, 0.5, "toe", pid, kp, col);
                        Snd(s, "st_punch", me + f * 0.6f + Up * 0.5f, 0.9, 0.9);
                        return;
                    }
                }
            }
        }
    }
}
