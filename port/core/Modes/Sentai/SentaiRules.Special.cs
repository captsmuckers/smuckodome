using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B3 (port/PHASE4.md P4-SEN-10): the colour specials and the squad helpers (colour, target, the
    /// kaiju tiring, people's share and weight, presence, sync, the final form out) and the heroes' voice lines.</summary>
    public static partial class SentaiRules
    {
        /// <summary>_people_share(sq): the share of people among the squad's present heroes.</summary>
        public static double PeopleShare(SentaiState s, int sq)
        {
            if (sq < 0 || sq >= s.SQ.Count)
                return 0.0;
            var ids = Present(s, s.SQ[sq].Ids);
            if (ids.Count == 0)
                return 0.0;
            return (double)ids.Count(q => Person(s, q)) / ids.Count;
        }

        /// <summary>_squad_w(sq): the squad's weight for the kaiju's HP: bots 1, people PERSON_W, the mean.</summary>
        public static double SquadW(SentaiState s, int sq)
        {
            if (sq < 0 || sq >= s.SQ.Count)
                return 1.0;
            var ids = Present(s, s.SQ[sq].Ids);
            if (ids.Count == 0)
                return 1.0;
            double w = 0.0;
            foreach (int pid in ids)
                w += Person(s, pid) ? PersonW : 1.0;
            return w / ids.Count;
        }

        /// <summary>_person(pid): a person plays this hero (not a filler, a --bot client or the lab host the bots drive).</summary>
        public static bool Person(SentaiState s, int pid)
        {
            if (s.LabPeople.Has(pid))
                return true;
            if (s.Fill.Contains(pid) || (s.NetPlayers.TryGetValue(pid, out var np) && np.Bot) || (s.LabHostBot && pid == 1))
                return false;
            return s.NetPlayers.Has(pid);
        }

        /// <summary>_present(ids): the ones with a body.</summary>
        public static List<int> Present(SentaiState s, IEnumerable<int> ids) => ids.Where(q => Pl(s, q) != null).ToList();

        /// <summary>_hero_color(pid): the hero's colour (white for anyone else).</summary>
        public static Rgba HeroColor(SentaiState s, int pid)
            => s.HR.TryGetValue(pid, out var h) ? Pal[h.Sq % 2][h.Ci] : Rgba.White;

        /// <summary>tire(k): the kaiju's damage multiplier: 1 until TIRE's time into the phase, then up 1 per ramp,
        /// times the share of people in its squad.</summary>
        public static double TireOf(SentaiState s, SentaiKaiju k)
        {
            var tr = Tire[KPhase(k) - 1];
            return 1.0 + Math.Max(0.0, k.Pt - tr[0]) / tr[1] * PeopleShare(s, k.Sq);
        }

        /// <summary>_hero_vo(pid, line, delay) (game.gd:2699-2715): a hero's own line in their colour's voice, from
        /// where they stand: "call" (roll call), "sp" (the special's name), "kiai", "yatta", "nani". The second squad's
        /// voices sit a touch lower.</summary>
        public static void HeroVo(SentaiState s, int pid, string line, double delay = 0.0)
        {
            var p = Pl(s, pid);
            if (p == null || !s.HR.TryGetValue(pid, out var h))
                return;
            int sq = h.Sq % 2;
            int ci = h.Ci;
            string ev;
            switch (line)
            {
                case "call": ev = "st_vo_call_" + ColorNames[sq][ci].ToLowerInvariant(); break;
                case "sp": ev = "st_vo_sp_" + ColorNames[sq][ci].ToLowerInvariant(); break;
                default: ev = "st_vo_" + Voice[ci] + "_" + line; break;
            }
            SndLater(s, delay, ev, p.Pos + Up * 1.4f, 1.0, sq == 1 && ci != 5 ? 0.96 : 1.0);
        }

        /// <summary>_special (game.gd:1917-1994): the colour's signature move (pose, then {slap}): KICK (a flying kick
        /// that launches), SPLASH (a wave that shoves), THUNDER (lightning on the nearest), CYCLONE (a spin), HEART
        /// ARROW / BUSTER (a shot where you aim); a giant takes it on its feet (30%).</summary>
        public static void Special(SentaiState s, int pid)
        {
            var h = s.HR[pid];
            var p = Pl(s, pid)!;
            h.Sp = 0.0;
            int ci = h.Ci;
            var col = HeroColor(s, pid);
            double mult = h.SpMax ? SpMax : 1.0;
            h.SpMax = false;
            string name = ColorNames[h.Sq % 2][ci] + " " + SpecialNames[ci] + "!!";
            Mv(h, 11);
            Bump(s.Specials, pid);
            HeroVo(s, pid, "sp");
            Fx(s, "card", p.Pos + Up * 1.8f, V3(pid, h.Sq, mult), col, mult, name);
            Snd(s, "st_pose_boom", p.Pos + Up, 1.3, 1.15);
            s.LabCount?.Invoke("specials");
            var me = p.Pos;
            var f = p.AimFlat;
            var aim = s.Inputs.TryGetValue(pid, out var inp) && inp.A.HasValue ? inp.A.Value : f;
            aim = aim.LengthGd() > 0.1 ? aim.Normalized() : f;
            double dmg = SpDmg * mult;
            bool hitAny = false;
            foreach (var kv in s.K)
            {
                int kp = kv.Key;
                var k = kv.Value;
                var kb = Pl(s, kp);
                if (kb == null || (k.St != 0 && k.St != 2))
                    continue;
                bool small = k.St == 0;
                var tgt = small ? kb.Pos : k.Pos + Up * 1.5f;
                var to = tgt - me;
                var t2 = new Vector2(to.X, to.Z);
                float flat = t2.LengthGd();
                double dirok = flat > 0.3 ? t2.Normalized().Dot(new Vector2(f.X, f.Z).Normalized()) : 1.0;
                double reach = small ? 0.0 : 3.5;
                bool hit = false;
                switch (ci)
                {
                    case 0:
                        p.Vel = f * 15.0f + Up * 3.0f;
                        p.LastV = p.Vel;
                        hit = flat < 5.0 + reach && dirok > 0.3;
                        break;
                    case 1:
                        hit = flat < 5.5 + reach && dirok > 0.4;
                        break;
                    case 2:
                        hit = flat < 9.0 + reach;
                        break;
                    case 3:
                        hit = flat < 3.8 + reach;
                        break;
                    case 4:
                    case 5:
                        hit = flat < 15.0 + reach && t2.Normalized().Dot(new Vector2(aim.X, aim.Z).Normalized()) > 0.95;
                        break;
                }
                switch (ci)
                {
                    case 1:
                        Fx(s, "beam", me + Up * 0.8f, me + f * 5.5f + Up * 0.6f, col, 1.6);
                        break;
                    case 2:
                        Fx(s, "beam", tgt + Up * 16.0f, tgt, col, 0.9);
                        break;
                    case 3:
                        Fx(s, "boom", me + Up * 0.8f, Vector3.Zero, col, 1.4 * mult);
                        break;
                    case 4:
                    case 5:
                        Fx(s, "beam", me + Up * 1.2f, (hit ? tgt : me + aim * 15.0f) + Up * 0.3f, col, ci == 4 ? 0.5 : 0.8);
                        break;
                }
                if (!hit)
                    continue;
                hitAny = true;
                DamageKaiju(s, kp, dmg * (small ? 1.0 : 0.3) * (ci >= 4 ? 1.15 : 1.0), pid);
                Fx(s, "boom", tgt + Up * 0.6f, Vector3.Zero, col, 1.3 * mult);
                Hit(s, tgt + Up * 0.6f, 1.4 * mult, "special", pid, kp, col);
                if (small)
                {
                    switch (ci)
                    {
                        case 0:
                        case 3:
                            if (!Launch(s, kp, f, pid))
                                KnockBody(s, kb, 0.8);
                            break;
                        case 1:
                        case 5:
                        {
                            KnockBody(s, kb, 0.8);
                            var away = new Vector3(to.X, 0, to.Z).Normalized();
                            kb.Vel = away * 11.0f + Up * 3.0f;
                            break;
                        }
                        default:
                            KnockBody(s, kb, 1.0);
                            break;
                    }
                }
                Connect(s, pid, kp, true);
            }
            if (hitAny)
                Snd(s, "st_combo", me + Up, 1.4, 0.9);
            else if (ci == 4 || ci == 5)
                Snd(s, ci == 5 ? "st_cannon" : "st_visor_beam", me + Up, 1.0, 1.3);
        }

        /// <summary>_target_of(k): the robot's kaiju: the nearest giant (up, kneeling or rising), its own squad's kaiju
        /// first (50 m closer).</summary>
        public static int TargetOf(SentaiState s, int k)
        {
            int best = 0;
            double bd = double.PositiveInfinity;
            foreach (var kv in s.K)
            {
                int st = kv.Value.St;
                if ((st != 2 && st != 3 && st != 5) || Pl(s, kv.Key) == null)
                    continue;
                double d = (kv.Value.Pos - s.SQ[k].Pos).LengthGd() - (kv.Value.Sq == k ? 50.0 : 0.0);
                if (d < bd)
                {
                    bd = d;
                    best = kv.Key;
                }
            }
            return best;
        }

        /// <summary>_sync_ok(s, ids, win): everyone pressed, all within win of each other, and recently.</summary>
        public static bool SyncOk(SentaiState s, SentaiSquad q, List<int> ids, double win)
        {
            if (ids.Count == 0)
                return true;
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            foreach (int x in ids)
            {
                if (!q.Press.TryGetValue(x, out double t))
                    return false;
                lo = Math.Min(lo, t);
                hi = Math.Max(hi, t);
            }
            return hi - lo <= win && s.Now - lo <= win + 0.05;
        }

        /// <summary>_final_out(): a final-form kaiju is out (or rising): the robot goes SUPER.</summary>
        public static bool FinalOut(SentaiState s)
        {
            foreach (var kv in s.K)
                if (kv.Value.Form >= 2 || kv.Value.St == 5)
                    if (Pl(s, kv.Key) != null && kv.Value.St != 4)
                        return true;
            return false;
        }
    }
}
