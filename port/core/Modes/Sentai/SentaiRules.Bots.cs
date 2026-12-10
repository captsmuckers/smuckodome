using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B7 (port/PHASE4.md P4-SEN-14): the bots: the kaiju (street: wreck and swipe; giant: fight or
    /// wreck), the heroes on foot (route, punch, heavy, dive, blaster, roll out of a sweep, pose, ukemi), the pilots
    /// (legs, arms with parries, head and cannon, the sync presses). No randomness: the jitter is hash(Vector2i).</summary>
    public static partial class SentaiRules
    {
        /// <summary>_pulse(t, period, off): true for the first 0.1 s of every period.</summary>
        public static bool Pulse(double t, double period, double off) => (t + off) % period < 0.1;

        /// <summary>_jit(pid, n, span): pseudo-random jitter for a bot on beat n (the same for the whole beat).</summary>
        public static double Jit(int pid, int n, double span)
        {
            long h = Math.Abs(HashVector2i(pid, n)) % 1000;
            return span * h / 1000.0;
        }

        /// <summary>bot_input(pid, t) (game.gd:2871-2885): a filler bot's (or the lab host's) input this tick; null =
        /// the empty frame (no body, or not playing). The time is the match clock (_now).</summary>
        public static SentaiInput? BotInput(SentaiState s, int pid, double t)
        {
            var p = Pl(s, pid);
            if (p == null || s.Phase != "play")
                return null;
            t = s.Now;
            double off = (pid % 7) * 0.31;
            if (s.BotOverride != null)
            {
                var o = s.BotOverride(pid);
                if (o != null)
                    return o;
            }
            if (s.K.Has(pid))
                return BotKaiju(s, pid, p, t, off);
            if (s.HR.Has(pid))
                return BotHero(s, pid, p, t, off);
            return null;
        }

        static SentaiInput Frame(Vector2 m, Vector3 aim, int b) => new SentaiInput { M = m, R = m, A = aim, B = b };

        /// <summary>_bot_kaiju (game.gd:2888-2944): human size: wreck the nearest building, swipe a hero who is close,
        /// tail sweep when two crowd it; giant: fight the robot or wreck the city (_bot_kaiju_fights).</summary>
        public static SentaiInput BotKaiju(SentaiState s, int pid, SentaiBody p, double t, double off)
        {
            var k = s.K[pid];
            int b = 0;
            var m = Vector2.Zero;
            var aim = p.AimFlat;
            if (k.St == 0)
            {
                int tgt = NearestBuilding(s, p.Pos);
                var hero = NearestSmallHero(s, p.Pos);
                var goal = Vector3.Zero;
                if (hero != null && hero.Pos.DistanceTo(p.Pos) < 2.6)
                {
                    goal = hero.Pos;
                    b |= Pulse(t, 0.7, off) ? 4 : 0;
                }
                else if (tgt >= 0)
                {
                    goal = s.City[tgt].P;
                    if (Bdist(s, tgt, p.Pos) < 1.8)
                        b |= Pulse(t, 0.8, off) ? 4 : 0;
                }
                int near = 0;
                foreach (int h in SmallHeroes(s))
                    if (Pl(s, h)!.Pos.DistanceTo(p.Pos) < 3.4)
                        near++;
                if (near >= 2)
                    b |= Pulse(t, 1.0, off) ? 8 : 0;
                var d = goal - p.Pos;
                var d2 = new Vector2(d.X, d.Z);
                m = d2.LengthGd() > 1.2 ? Steer(s, p.Pos, d2.LimitLength(1.0)) : Vector2.Zero;
                aim = d2.LengthGd() > 0.1 ? new Vector3(d.X, 0, d.Z).Normalized() : aim;
            }
            else if (k.St == 2)
            {
                var pos = k.Pos;
                bool fin = k.Form >= 2;
                int robot = -1;
                double rd = double.PositiveInfinity;
                for (int i = 0; i < s.SQ.Count; i++)
                {
                    if (s.SQ[i].St == 2)
                    {
                        double dd = (s.SQ[i].Pos - pos).LengthGd();
                        if (dd < rd)
                        {
                            rd = dd;
                            robot = i;
                        }
                    }
                }
                bool fight = BotKaijuFights(s, pid, k, robot, rd, t);
                if (fight)
                {
                    var to = SqAt(s, robot).Pos - pos;
                    m = rd > 7.0 ? new Vector2(to.X, to.Z).Normalized() : Vector2.Zero;
                    aim = to.Normalized();
                    b |= Pulse(t, 1.6, off) && rd < 9.5 ? 4 : 0;
                    b |= Pulse(t, 2.0, off) && rd < (fin ? 24.0 : 15.0) ? 8 : 0;
                    b |= Pulse(t, 2.5, off + 0.5) && rd < 8.0 ? 1 : 0;
                }
                else
                {
                    int tgt = NearestBuilding(s, pos + FwdOf(k.Yaw) * 6.0f);
                    if (tgt >= 0)
                    {
                        var to = s.City[tgt].P - pos;
                        m = new Vector2(to.X, to.Z).LimitLength(1.0);
                        aim = to.Normalized();
                        b |= Pulse(t, 3.0, off) && to.LengthGd() < (fin ? 20.0 : 14.0) ? 8 : 0;
                        b |= Pulse(t, 1.4, off) && to.LengthGd() < 7.0 ? 4 : 0;
                    }
                }
            }
            return Frame(m, aim, b);
        }

        /// <summary>SQ[i] with GDScript's negative index (SQ[-1] = the last squad).</summary>
        static SentaiSquad SqAt(SentaiState s, int i) => s.SQ[i < 0 ? s.SQ.Count + i : i];

        /// <summary>_bot_kaiju_fights (game.gd:2947-2966): fight or wreck, from the state of the fight; a change of plan
        /// sticks for a few seconds (quicker for a sharp kaiju: BotSkill).</summary>
        public static bool BotKaijuFights(SentaiState s, int pid, SentaiKaiju k, int robot, double rd, double t)
        {
            double sk = s.BotSkill(pid);
            double share = s.Flat / Math.Max(s.CityTotal, 1.0);
            double mine = k.Hp / Math.Max(k.HpMax, 1.0);
            double theirs = robot >= 0 ? s.SQ[robot].Hp / RobotHp : 1.0;
            string mode = k.BMode == "" ? "wreck" : k.BMode;
            string want = mode;
            if (robot < 0 || rd > 18.0 || CityTarget - share < 0.1)
                want = "wreck";
            else if (mine < 0.4 && theirs > mine)
                want = "wreck";
            else if (rd < 10.0)
                want = "fight";
            else if (rd > 12.0)
                want = "wreck";
            if (want != mode && t - k.BModeT > GdMath.Lerp(4.5, 1.5, sk))
            {
                k.BMode = want;
                k.BModeT = t;
                mode = want;
            }
            return mode == "fight";
        }

        /// <summary>_bot_hero (game.gd:2969-3084): a pilot works its slot (legs walk in, arms punch and guard as a blow
        /// comes, head and cannon fire, everyone tries a FULL BURST every ~7 s, the first pilot calls the EMBLEM
        /// BUSTER, the sync press in the FINAL ATTACK window); the GATTAI window's sync press; on foot: UKEMI, the
        /// route to the kaiju, rolling out of a tail sweep, a 7 s cycle of heavy / jump + dive kick / jabs / blaster,
        /// the special, posing; with the kaiju grown: keep 9 m off and punch its toes.</summary>
        public static SentaiInput BotHero(SentaiState s, int pid, SentaiBody p, double t, double off)
        {
            var h = s.HR[pid];
            var sq = s.SQ[h.Sq];
            int b = 0;
            var m = Vector2.Zero;
            var aim = p.AimFlat;
            int SyncPress()
            {
                int n = (int)(t / Beat);
                double j = Jit(pid, n, 1.25);
                double ph = t % Beat;
                return ph >= j && ph < j + 0.12 ? 8 : 0;
            }
            if (PilotSq(s, pid) >= 0)
            {
                int tp = TargetOf(s, h.Sq);
                string slot = "";
                foreach (var kv in sq.Slots)
                    if (kv.Value == pid)
                        slot = kv.Key;
                if (tp == 0)
                    return new SentaiInput { M = Vector2.Zero, B = 0 };
                var kt = s.K[tp];
                var to = kt.Pos - sq.Pos;
                double dist = new Vector2(to.X, to.Z).LengthGd();
                if (kt.St == 3)
                    return new SentaiInput { M = Vector2.Zero, B = SyncPress() };
                bool cue = t % 7.0 < 0.12 + Jit(pid, (int)(t / 7.0), 0.5);
                double reach = ArmReach * (kt.Form >= 2 ? 1.2 : 1.0);
                switch (slot)
                {
                    case "leg_l":
                    case "leg_r":
                        m = dist > reach - 2.5 ? new Vector2(to.X, to.Z).Normalized() * 0.9f : Vector2.Zero;
                        b |= cue && dist < 7.0 ? 4 : 0;
                        break;
                    case "arm_l":
                    case "arm_r":
                    {
                        bool wind = (kt.Wind == 1 || kt.Wind == 3) && kt.BeamT < 0.0;
                        double wp = 1.0 - kt.WindT / Math.Max(kt.WindLen, 0.01);
                        if (wind && dist < reach + 4.0)
                        {
                            double react = 0.25 + Jit(pid, kt.Sw + kt.Sl * 7, 0.6);
                            b |= wp >= react ? 2 : 0;
                        }
                        else
                        {
                            double o = slot == "arm_r" ? 0.0 : ((int)(t / 5.2) % 3 != 0 ? 0.65 : 0.05);
                            b |= (Pulse(t, 1.4, o) || cue) && dist < reach ? 4 : 0;
                        }
                        break;
                    }
                    case "head":
                    case "cannon":
                        aim = (kt.Pos + Up * 6.0f - (sq.Pos + Up * 10.0f)).Normalized();
                        b |= Pulse(t, slot == "head" ? 2.4 : 1.6, off) || cue ? 4 : 0;
                        break;
                }
                if (sq.Gauge >= 1.0 && sq.BustT < 0.0 && dist < BustR * 0.8)
                {
                    string first = "";
                    foreach (string sl in Slots)
                        if (first == "" && PilotOf(s, sq, sl) != 0)
                            first = sl;
                    if (slot == first && Pulse(t, 0.5, off))
                        b |= 8;
                }
                return Frame(m, aim, b);
            }
            if (sq.Open == 1)
            {
                if (s.OutOfSync != null && s.OutOfSync(sq))
                {
                    // (lab) out of sync: everyone presses on their own 3 s cycle, spread out
                    double ph = (t + h.Ci * 0.7) % 3.0;
                    return new SentaiInput { M = Vector2.Zero, A = aim, B = ph < 0.1 ? 8 : 0 };
                }
                return new SentaiInput { M = Vector2.Zero, A = aim, B = SyncPress() };
            }
            int kp = 0;
            double kd = double.PositiveInfinity;
            foreach (var kv in s.K)
            {
                var kb = Pl(s, kv.Key);
                if (kb != null && kv.Value.St == 0)
                {
                    double dd = kb.Pos.DistanceTo(p.Pos);
                    if (dd < kd)
                    {
                        kd = dd;
                        kp = kv.Key;
                    }
                }
            }
            if (kp != 0)
            {
                var kb = Pl(s, kp)!;
                var d = kb.Pos - p.Pos;
                double flat = new Vector2(d.X, d.Z).LengthGd();
                if (p.Knocked > 0.0)
                {
                    if (h.KoT > 0.15 + Jit(pid, (int)(t / 3.0), 0.35))
                        b |= t % 0.2 < 0.1 ? 1 : 0;
                    return Frame(Vector2.Zero, aim, b);
                }
                var wp = Route(s, pid, p.Pos, kb.Pos);
                var dw = Flat((double)wp.X - p.Pos.X, (double)wp.Z - p.Pos.Z);
                m = flat > 1.6 ? Steer(s, p.Pos, wp == kb.Pos ? dw.LimitLength(1.0) : dw.Normalized()) : Vector2.Zero;
                aim = new Vector3(d.X, 0, d.Z).Normalized();
                var kk = s.K[kp];
                bool airborne = kk.Air > 0.0;
                if (kk.Wind == 5 && flat < 4.6 && h.RollCd <= 0.0 && Jit(pid, kk.Sl, 1.0) < 0.75)
                {
                    var away = new Vector2(-d.X, -d.Z).Normalized();
                    return Frame(away, aim, 256);
                }
                double cyc = (t + off * 2.3) % 7.0;
                if (cyc < 0.8 && flat < 2.8 && !airborne)
                {
                    b |= cyc < 0.7 ? 4 : 0;
                }
                else if (cyc >= 3.5 && cyc < 4.0 && flat < 3.4 && !airborne)
                {
                    b |= cyc < 3.6 ? 1 : 0;
                    b |= cyc >= 3.78 && cyc < 3.86 ? 4 : 0;
                }
                else if (flat < (airborne ? 2.7 : 2.2))
                {
                    b |= Pulse(t, 0.36, off) ? 4 : 0;
                }
                else if (flat > 3.8 && flat < BlastR - 1.0)
                {
                    b |= 2;
                    var chest3 = kb.Pos + Up * 0.3f - (p.Pos + Up * 0.5f);
                    aim = chest3.Normalized();
                }
                if (h.Sp > 0.0 && flat < (h.Ci == 2 || h.Ci == 4 || h.Ci == 5 ? 8.0 : 3.5))
                    b = (b & ~2) | (Pulse(t, 0.3, off) ? 4 : 0);
                bool afterChain = t - h.ComboT < 1.2;
                if (kd < 6.0 && h.PoseCd <= 0.0 && h.Sp <= 0.0 && (afterChain || (t + off * 3.0) % 4.0 < 0.1))
                    b |= 8;
                if (s.LabsOn && s.Lab == "sentai_net" && h.PosedAt == null && t > 4.0)
                    b |= 8;   // (lab) pose once early so the client hears st_pose_boom
            }
            else
            {
                foreach (var kv in s.K)
                {
                    int st = kv.Value.St;
                    if (st == 1 || st == 2 || st == 3 || st == 5)
                    {
                        var d = kv.Value.Pos - p.Pos;
                        double dl = d.LengthGd();
                        var want = Mul(d.Normalized(), dl - 9.0);
                        m = Math.Abs(dl - 9.0) > 1.5 ? Steer(s, p.Pos, new Vector2(want.X, want.Z).LimitLength(1.0)) : Vector2.Zero;
                        aim = new Vector3(d.X, 0, d.Z).Normalized();
                        if (dl < 11.0 && st == 2)
                            b |= Pulse(t, 0.6, off) ? 4 : 0;
                    }
                }
            }
            return Frame(m, aim, b);
        }
    }
}
