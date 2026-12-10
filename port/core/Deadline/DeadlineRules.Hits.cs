using System;
using System.Numerics;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-06 (part 3): headshots and hits with their pay and hitmarkers: _headshot 2340-2352, _hit 2356-2364,
    /// _earn 2910-2917, _mark 4228-4232, _bot_vary 6967-6968. Golden: deadline_rules/hits; gate: DeadlineHitsTests.Hits.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:6967-6968 bots vary their skill: real matches, or --deadline-bot-skill.</summary>
        public bool BotVary()
        {
            return Host.Lab == "" || Host.HasArg("--deadline-bot-skill");
        }

        /// <summary>game.gd:2340-2352 a headshot? Bodies without a camera (p.Cam null) roll BOT_HEAD (or the bot
        /// brain's share) with one randf, people with no camera never; the CEO never.</summary>
        public bool Headshot(DlBody p, DlZed d)
        {
            if (d.K == (int)ZKind.Ceo)
                return false;
            if (p.Cam == null)
            {
                double share = BotVary() ? GdMath.Lerp(0.1, 0.3, BotRules.Skill(p.Pid, p.PName, null, Rand)) : DeadlineTables.BotHead;
                return !Host.IsPeer(p.Pid) || Host.IsBot(p.Pid) ? Rand.Randf() < share : false;
            }
            double sc = CrowdTables.Kinds[d.K].Scale;
            Vector3 head = DeadlineHits.HeadPos(d);
            Vector3 a = p.Aim.Normalized();
            Vector3 v = head - p.Cam.Value;
            double along = v.Dot(a);
            if (along < 0.5)
                return false;
            return (v - a * (float)along).LengthGd() < DeadlineTables.HeadR * sc;
        }

        /// <summary>game.gd:2356-2364 damage a coworker (KILL ORDER: 1e6) and pay HIT_PAY on a hit; marks.</summary>
        public void Hit(int pid, int id, double dmg, Vector2 push, string how, double stun = 0.0)
        {
            if (S.PinkT > 0.0 && Crowd.Z.Has(id) && Crowd.Z[id].K != (int)ZKind.Ceo)
                dmg = 1e6;
            int r = Crowd.Damage(id, dmg, push, pid, how, stun);
            if (r == 1 && pid > 0)
                Earn(pid, DeadlineTables.HitPay);
            if (r > 0)
                Mark(pid, how == "head" ? 4 : 1);
        }

        /// <summary>game.gd:2910-2917 money and the earn pop (HAZARD PAY doubles).</summary>
        public void Earn(int pid, int n)
        {
            if (!S.Pl.Has(pid) || n == 0)
                return;
            var s = S.Pl[pid];
            if (S.DoubleT > 0.0 && n > 0)
                n *= 2;
            s.Money = s.Money + n;
            s.Earn = s.Earn + n;
        }

        /// <summary>game.gd:4228-4232 keep the best hitmarker kind this tick (MARK_RANK).</summary>
        public void Mark(int pid, int k)
        {
            if (pid > 0 && S.Pl.Has(pid))
            {
                int cur = S.MarksOut.Get(pid, 0);
                if (DeadlineTables.MarkRank[k] > DeadlineTables.MarkRank[cur])
                    S.MarksOut[pid] = k;
            }
        }
    }
}
