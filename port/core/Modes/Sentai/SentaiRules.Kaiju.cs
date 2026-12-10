using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group A3 (port/PHASE4.md P4-SEN-05): the kaiju: its tick per state, the giant's tick, the final form's
    /// sweeping beam, growing.</summary>
    public static partial class SentaiRules
    {
        /// <summary>_kaiju_tick (game.gd:1025-1110): cooldowns and wind-ups, then by state: human size (grow meter,
        /// claw swipe, tail sweep wind-up, KO -> grow), growing, the giant, on its knees, defeated, rising as the final
        /// form. pr = the buttons pressed this tick.</summary>
        public static void KaijuTick(SentaiState s, int pid, double dt, int pr)
        {
            var k = s.K[pid];
            var p = Pl(s, pid);
            if (p == null)
                return;
            var cd = k.Cd;
            for (int i = 0; i < 3; i++)
                cd[i] = Math.Max(0.0, cd[i] - dt);
            k.WindT = Math.Max(0.0, k.WindT - dt);
            if (k.WindT <= 0.0 && k.BeamT < 0.0)
                k.Wind = 0;
            k.Air = Math.Max(0.0, k.Air - dt);
            k.LaunchCd = Math.Max(0.0, k.LaunchCd - dt);
            if (k.St == 0 || k.St == 2)
                k.Pt += dt;
            s.Inputs.TryGetValue(pid, out var inp);
            switch (k.St)
            {
                case 0:
                {
                    k.Grow = Math.Min(1.0, k.Grow + dt / GrowTime);
                    p.ButtonMask = ~(2L | 4L | 8L);
                    p.GrabImmune = Math.Max(p.GrabImmune, 0.3);
                    bool stunned = p.Knocked > 0.0 || k.Air > 0.0;
                    if ((pr & 4) != 0 && cd[0] <= 0.0 && !stunned)
                    {
                        cd[0] = SwipeCd;
                        k.Sw++;
                        var f = p.AimFlat;
                        Snd(s, "st_swipe", p.Pos + f * 0.8f + Up, 1.0);
                        if (k.Sw % 3 == 1)
                            Snd(s, "st_roar", p.Pos + Up * 1.5f, 0.8, s.Rng.RandfRange(1.3, 1.5));
                        for (int i = 0; i < s.City.Count; i++)
                            if (s.City[i].Up && Bdist(s, i, p.Pos) < 2.4 && Front(p.Pos, f, s.City[i].P, 0.1))
                                HitBuilding(s, i, 1, pid);
                        foreach (int h in SmallHeroes(s))
                        {
                            var hp = Pl(s, h)!;
                            if (hp.Pos.DistanceTo(p.Pos) < 2.8 && Front(p.Pos, f, hp.Pos, 0.2))
                                Fling(s, hp, hp.Pos - p.Pos, 8.5, pid, 0.5);
                        }
                    }
                    if ((pr & 8) != 0 && cd[1] <= 0.0 && !stunned)
                    {
                        cd[1] = SweepCd;
                        k.Sl++;
                        Wind(s, pid, 5, SweepWind, "sweep");
                        Snd(s, "st_swipe", p.Pos + Up, 1.3, 0.7);
                    }
                    if (k.Hp <= 0.0)
                    {
                        k.Grow = 1.0;
                        k.ByHp = true;
                        Snd(s, "st_ko", p.Pos + Up * 1.5f, 1.3);
                    }
                    if (k.Grow >= 1.0 && k.Air <= 0.0)
                        StartGrow(s, pid);
                    break;
                }
                case 1:
                    k.T -= dt;
                    p.Pos = k.Pos + Mul(Up, GdMath.Lerp(1.0, GiantY, 1.0 - k.T / GrowAnim));
                    if (k.T <= 0.0)
                    {
                        k.St = 2;
                        k.Form = 1;
                        k.Hp = (GiantHp[0] + GiantHp[1] * k.N) * SquadW(s, k.Sq);
                        k.HpMax = k.Hp;
                        k.Pt = 0.0;
                        Snd(s, "st_roar", k.Pos + Up * 10.0f, 2.0, 0.9);
                    }
                    break;
                case 2:
                    GiantTick(s, pid, k, p, dt, pr, inp);
                    break;
                case 3:
                    k.T -= dt;
                    p.Pos = k.Pos + Mul(Up, FinalY);
                    if (k.T <= 0.0 && k.Fin == 0)
                    {
                        k.St = 2;
                        k.Hp = k.HpMax * 0.3;
                        Cap(s, "IT'S BACK UP!", "", new Rgba(0.9f, 0.3f, 0.9f));
                        Snd(s, "st_roar", k.Pos + Up * 12.0f, 2.0, 0.8);
                    }
                    break;
                case 4:
                    p.Pos = k.Pos + Mul(Up, FinalY);
                    break;
                case 5:
                    k.T -= dt;
                    p.Pos = k.Pos + Mul(Up, GdMath.Lerp(GiantY, FinalY, GdMath.Clamp(1.0 - k.T / RiseT, 0.0, 1.0)));
                    if (k.T <= 0.0)
                    {
                        k.St = 2;
                        k.Form = 2;
                        k.Hp = (FinalHp[0] + FinalHp[1] * k.N) * SquadW(s, k.Sq);
                        k.HpMax = k.Hp;
                        k.Pt = 0.0;
                        k.Cd = new[] { 0.0, 2.0, 2.0 };
                        Snd(s, "st_roar", k.Pos + Up * 14.0f, 2.4, 0.7);
                        Fx(s, "boom", k.Pos + Up * 4.0f, Vector3.Zero, new Rgba(0.85f, 0.15f, 0.6f), 7.0);
                        Hit(s, k.Pos + Up * 8.0f, 2.5, "rise", pid, 0, new Rgba(0.9f, 0.2f, 0.6f));
                        Fx(s, "shot", k.Pos, new Vector3(pid, k.Sq, 0), new Rgba(0.9f, 0.2f, 0.6f), 2.6, "rise");
                        for (int i = 0; i < s.City.Count; i++)
                            if (s.City[i].Up && Bdist(s, i, k.Pos) < 3.0)
                                CrushBuilding(s, i, pid);
                    }
                    break;
            }
        }

        /// <summary>_giant_tick (game.gd:1113-1186): walking (wading through the blocks, flinging heroes at its feet),
        /// turning, claw / sneeze or breath beam / body slam wind-ups, the beam, falling (phase 2 -> 3) or going down on
        /// its knees (the final form).</summary>
        public static void GiantTick(SentaiState s, int pid, SentaiKaiju k, SentaiBody p, double dt, int pr, SentaiInput? inp)
        {
            bool fin = k.Form >= 2;
            double sc = fin ? FinalScale / GiantScale : 1.0;
            var m = (inp?.M ?? Vector2.Zero).LimitLength(1.0);
            var pos = k.Pos;
            bool busy = k.Wind != 0;
            if (m.LengthGd() > 0.15)
            {
                pos += Mul(Mul(Mul(new Vector3(m.X, 0, m.Y), GiantSpeed), dt), busy ? 0.35 : 1.0);
                if (k.BeamT < 0.0)
                    k.Yaw = RotateToward(k.Yaw, Math.Atan2(-m.X, -m.Y), (busy ? 0.8 : 2.5) * dt);
                pos = ClampCity(pos, 2.0);
                k.Wade -= dt;
                if (k.Wade <= 0.0)
                {
                    k.Wade = WadeT;
                    for (int i = 0; i < s.City.Count; i++)
                        if (s.City[i].Up && Bdist(s, i, pos) < 1.4 * sc)
                            HitBuilding(s, i, 1, pid);
                }
                foreach (int h in SmallHeroes(s))
                {
                    var hp = Pl(s, h)!;
                    var d = hp.Pos - pos;
                    if (new Vector2(d.X, d.Z).LengthGd() < 2.6 * sc)
                        Fling(s, hp, d, 9.0, pid, 0.5);
                }
            }
            else
            {
                var a = inp?.A ?? Vector3.Zero;
                if (new Vector2(a.X, a.Z).LengthGd() > 0.3 && !busy)
                    k.Yaw = RotateToward(k.Yaw, Math.Atan2(-a.X, -a.Z), 1.5 * dt);
            }
            k.Pos = pos;
            var cd = k.Cd;
            if (!busy)
            {
                if ((pr & 4) != 0 && cd[0] <= 0.0)
                {
                    cd[0] = ClawCd;
                    k.Sw++;
                    Wind(s, pid, 1, ClawWind, "claw");
                    if (k.Sw % 3 == 1)
                        Snd(s, "st_roar", pos + Up * 10.0f, 1.8, s.Rng.RandfRange(0.85, 1.1) * (fin ? 0.85 : 1.0));
                }
                else if ((pr & 8) != 0 && cd[1] <= 0.0)
                {
                    k.Br++;
                    if (fin)
                    {
                        cd[1] = BeamSweepCd;
                        Wind(s, pid, 4, BeamSweepWind, "beam");
                        SndLater(s, 0.0, "st_vo_kaiju_beam", pos + Up * 12.0f, 2.2);
                        Snd(s, "st_grow", pos + Up * 12.0f, 1.6, 1.4);
                    }
                    else
                    {
                        cd[1] = SneezeCd;
                        Wind(s, pid, 2, SneezeWind, "sneeze");
                        Snd(s, "st_sneeze", pos + Up * 10.0f, 2.0);
                    }
                }
                else if ((pr & 1) != 0 && cd[2] <= 0.0)
                {
                    cd[2] = SlamCd;
                    k.Sl++;
                    Wind(s, pid, 3, SlamWind, "slam");
                    Snd(s, "st_robot_swing", pos + Up * 8.0f, 1.8, 0.6);
                }
            }
            if (k.BeamT >= 0.0)
                BeamTick(s, pid, k, dt);
            p.Pos = pos + Mul(Up, fin ? FinalY : GiantY);
            if (k.Hp <= 0.0)
            {
                s.Pend = s.Pend.Where(e => e.Id != pid).ToList();
                k.Wind = 0;
                k.BeamT = -1.0;
                if (!fin)
                {
                    k.St = 5;
                    k.T = RiseT;
                    Snd(s, "st_roar", pos + Up * 8.0f, 1.6, 1.6);
                    Hit(s, pos + Up * 6.0f, 2.0, "fall", 0, pid, new Rgba(1, 0.6f, 0.2f));
                    Cap(s, "FINAL FORM!!", "", new Rgba(0.9f, 0.15f, 0.55f), "st_vo_final_form");
                    Fx(s, "shot", pos, new Vector3(pid, k.Sq, 0), new Rgba(0.9f, 0.2f, 0.6f), RiseT, "fall");
                    s.LabNote?.Invoke("fell_at", s.Now);
                }
                else
                {
                    k.St = 3;
                    k.T = DownT;
                    Cap(s, "NOW!!", "", new Rgba(1.0f, 0.85f, 0.2f), "st_alarm");
                    Snd(s, "st_roar", pos + Up * 8.0f, 1.6, 1.6);
                    SndLater(s, 1.0, "st_vo_kaiju_nani", null, 0.85);
                }
            }
        }

        /// <summary>_beam_tick (game.gd:1245-1272): the final form's breath beam sweeps from one side to the other;
        /// buildings under it go (the check stops once 3 went), robots in it burn.</summary>
        public static void BeamTick(SentaiState s, int pid, SentaiKaiju k, double dt)
        {
            k.BeamT -= dt;
            double u = 1.0 - GdMath.Clamp(k.BeamT / BeamSweepT, 0.0, 1.0);
            k.BeamA = GdMath.Lerp(-BeamSweepArc, BeamSweepArc, u);
            double yaw = k.Yaw + k.BeamA;
            var dir = FwdOf(yaw);
            var pos = k.Pos;
            if (k.BeamN < 3)
            {
                for (int step = 3; step < (int)BeamSweepR; step += 2)
                {
                    var at = pos + Mul(dir, step);
                    for (int i = 0; i < s.City.Count; i++)
                    {
                        if (s.City[i].Up && Bdist(s, i, at) < 0.8 && CrushBuilding(s, i, pid))
                        {
                            k.BeamN++;
                            Fx(s, "boom", at + Up, Vector3.Zero, new Rgba(0.95f, 0.3f, 0.8f), 1.4);
                            break;
                        }
                    }
                }
            }
            for (int j = 0; j < s.SQ.Count; j++)
            {
                var q = s.SQ[j];
                if (q.St != 2)
                    continue;
                var to = q.Pos - pos;
                to.Y = 0.0f;
                if (to.LengthGd() < BeamSweepR && Math.Abs(AngleDifference(Math.Atan2(-to.X, -to.Z), yaw)) < 0.16)
                {
                    RobotHit(s, j, BeamSweepDps * dt, to.Normalized(), pid, false);
                    if (s.Now % 0.3 < dt)
                        Hit(s, q.Pos + Up * 8.0f, 0.6, "beam", pid, 0, new Rgba(0.95f, 0.3f, 0.8f));
                }
            }
            if (k.BeamT < 0.0)
            {
                k.BeamT = -1.0;
                k.Wind = 0;
            }
        }

        /// <summary>_start_grow (game.gd:1275-1297): KYODAIKA: the kaiju parks its body and grows where it stands; a
        /// hero of its squad says "NANI?!" (one global randi), heroes close by are flung.</summary>
        public static void StartGrow(SentaiState s, int pid)
        {
            var k = s.K[pid];
            var p = Pl(s, pid)!;
            k.St = 1;
            k.T = GrowAnim;
            k.Wind = 0;
            k.Pos = ClampCity(new Vector3(p.Pos.X, 0, p.Pos.Z), 3.0);
            k.Yaw = Math.Atan2(-p.AimFlat.X, -p.AimFlat.Z);
            Park(p, true);
            Cap(s, "KYODAIKA!!", "", new Rgba(0.9f, 0.3f, 0.9f), "st_vo_kyodaika");
            Fx(s, "boom", k.Pos + Up, k.Pos, new Rgba(0.8f, 0.3f, 1.0f), 3.0);
            Fx(s, "shot", k.Pos, new Vector3(pid, k.Sq, 0), new Rgba(0.8f, 0.3f, 1.0f), GrowAnim, "grow");
            Snd(s, "st_grow", k.Pos + Up * 3.0f, 2.0);
            var seen = k.Sq < s.SQ.Count ? Present(s, s.SQ[k.Sq].Ids) : new List<int>();
            if (seen.Count > 0)
                HeroVo(s, seen[(int)(s.Rng.Randi() % (uint)seen.Count)], "nani", 1.4);
            foreach (int h in SmallHeroes(s))
            {
                var hp = Pl(s, h)!;
                var d = hp.Pos - k.Pos;
                if (new Vector2(d.X, d.Z).LengthGd() < 7.0)
                    Fling(s, hp, d, 11.0, 0, 0.8);
            }
            s.LabNote?.Invoke("grew_at", s.Now);
        }
    }
}
