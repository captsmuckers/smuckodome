using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_heroes.gd 229-433 (P4-LW-03): the stats the mode asks, statuses (slow / haste / shield / heals),
    /// mitigation, XP and the bots' skill points.</summary>
    public sealed partial class LunchHeroes
    {
        public double ItemStat(int pid, string key) => LunchItems.Stat(Kid(pid).Items, key);

        public double MaxHp(int pid)
        {
            var d = Kid(pid);
            var h = HeroOf(pid);
            return h.Hp + h.Hpl * (d.Lv - 1) + ItemStat(pid, "hp");
        }

        public double MaxEnergy(int pid) => ENERGY + ENERGY_LV * (Kid(pid).Lv - 1) + ItemStat(pid, "en");

        public double AttackDmg(int pid)
        {
            var d = Kid(pid);
            var h = HeroOf(pid);
            return (h.Dmg + h.Dmgl * (d.Lv - 1) + ItemStat(pid, "dmg")) * (pid < 0 ? BOT_DMG : 1.0) * Sugar(pid);
        }

        public double AttackRange(int pid)
        {
            var h = HeroOf(pid);
            return h.Rng + ItemStat(pid, !h.Ranged ? "reach" : "range");
        }

        public double AbilityMul(int pid) => (1.0 + ItemStat(pid, "apow")) * (pid < 0 ? BOT_DMG : 1.0) * Sugar(pid);

        /// <summary>SUGAR RUSH: +15% damage.</summary>
        public double Sugar(int pid) => M.Clock < Kid(pid).Buffs.Get("sugar", 0.0) ? 1.15 : 1.0;

        public double CdMul(int pid) => Math.Max(0.5, 1.0 - ItemStat(pid, "cdr"));

        /// <summary>Walk speed multiplier: hero x items x hastes x slows.</summary>
        public double Speed(int pid)
        {
            var d = Kid(pid);
            double now = M.Clock;
            double s = HeroOf(pid).Spd * (1.0 + ItemStat(pid, "spd"));
            double bonus = 0.0;
            if (now < d.HasteT)
                bonus += d.Haste;
            if (now < d.SneakT)
                bonus += 0.2;
            if (now < d.Buffs.Get("sugar", 0.0))
                bonus += 0.1;
            s *= 1.0 + bonus;
            if (now < d.SlowT)
                s *= d.Slow;
            if (now < d.TauntT)
                s *= 0.6;
            if (now < d.TimeoutT)
                s = 0.0;
            return s;
        }

        public bool TimedOut(int pid) => K.Has(pid) && M.Clock < K[pid].TimeoutT;

        /// <summary>NYAH NYAH!: who taunts this kid now (null = nobody).</summary>
        public ILunchBody? Taunter(int pid)
        {
            if (!K.Has(pid) || M.Clock >= K[pid].TauntT)
                return null;
            var q = M.PlayerByPeer(K[pid].TauntBy);
            if (q == null || !q.Valid || M.Napping(q.PeerId))
                return null;
            return q;
        }

        public void Slow(int pid, double mul, double secs)
        {
            var d = Kid(pid);
            double now = M.Clock;
            if (now < d.SlowT && d.Slow <= mul)
            {
                d.SlowT = GdMath.IsEqualApprox(d.Slow, mul) ? Math.Max(d.SlowT, now + secs) : d.SlowT;
                return;
            }
            d.Slow = mul;
            d.SlowT = now + secs;
        }

        public void Haste(int pid, double add, double secs)
        {
            var d = Kid(pid);
            d.Haste = Math.Max(add, M.Clock < d.HasteT ? d.Haste : 0.0);
            d.HasteT = Math.Max(d.HasteT, M.Clock + secs);
        }

        public void Shield(int pid, double amt, double secs)
        {
            var d = Kid(pid);
            d.Shield = Math.Max(amt, M.Clock < d.ShieldT ? d.Shield : 0.0);
            d.ShieldT = M.Clock + secs;
        }

        public void HealOver(int pid, double total, double secs, bool stopOnHit = false)
        {
            Kid(pid).Hots.Add(new LunchHot { Rate = total / secs, Until = M.Clock + secs, StopOnHit = stopOnHit });
        }

        public void Heal(int pid, double amt)
        {
            if (!M.KidHp.Has(pid))
                return;
            if (M.Clock < Kid(pid).SourT)
                amt *= SOUR_HEAL;
            M.KidHp[pid] = Math.Min(MaxHp(pid), M.KidHp[pid] + amt);
        }

        public bool Sneaking(int pid) => K.Has(pid) && M.Clock < K[pid].SneakT;

        /// <summary>Damage a kid takes after armour, brace and shields. byPid != 0: a kid did it.</summary>
        public double Mitigate(int pid, double dmg, int byPid)
        {
            var d = Kid(pid);
            double now = M.Clock;
            if (now < d.TimeoutT)
                return 0.0;
            dmg *= 1.0 - ItemStat(pid, "armor");
            if (now < d.BraceT)
                dmg *= 0.5;
            if (now < d.ShieldT && d.Shield > 0.0)
            {
                double took = Math.Min(d.Shield, dmg);
                d.Shield -= took;
                dmg -= took;
                if (byPid != 0 && now < d.TapeT && M.PlayerByPeer(byPid) != null)
                    Slow(byPid, 0.8, 1.0);
            }
            if (byPid != 0)
            {
                d.Hitby[byPid] = now;
                var hs = d.Hots;
                for (int i = hs.Count - 1; i >= 0; i--)
                    if (hs[i].StopOnHit)
                        hs.RemoveAt(i);
            }
            return dmg;
        }

        public bool Nonap(int pid) => K.Has(pid) && M.Clock < K[pid].NonapT;

        public void GiveXp(int pid, double amount)
        {
            var d = Kid(pid);
            if (d.Lv >= MAX_LV || amount <= 0.0)
                return;
            if (Catchup(pid))
                amount *= 1.2;
            d.Xp += amount;
            while (d.Lv < MAX_LV && d.Xp >= XP_TOTAL[d.Lv])
            {
                double hp0 = MaxHp(pid);
                d.Lv += 1;
                var p = M.PlayerByPeer(pid);
                if (p != null && p.Valid)
                {
                    M.KidHp[pid] = Math.Min(MaxHp(pid), M.KidHp.Get(pid, 0.0) + (MaxHp(pid) - hp0));
                    M.Fx("tape", p.Position + GdVec.Up, 1.4);
                }
                if (pid < 0 || M.IsBot(pid) || (pid == 1 && M.Autopilot))
                    BotLearn(pid);
            }
        }

        /// <summary>2+ levels under the match's highest kid: +20% XP.</summary>
        public bool Catchup(int pid)
        {
            int hi = 1;
            foreach (var kv in K)
                hi = Math.Max(hi, kv.Value.Lv);
            return hi - Kid(pid).Lv >= 2;
        }

        public int XpPct(int pid)
        {
            var d = Kid(pid);
            int lv = d.Lv;
            if (lv >= MAX_LV)
                return 100;
            return (int)GdMath.ClampI((long)(100.0 * (d.Xp - XP_TOTAL[lv - 1]) / (double)(XP_TOTAL[lv] - XP_TOTAL[lv - 1])), 0, 100);
        }

        /// <summary>Bots spend at once: levels 1-2 in their learn list, then the max order; the ult first.</summary>
        public void BotLearn(int pid)
        {
            var d = Kid(pid);
            if (d.Hero < 0)
                return;
            var h = HeroOf(pid);
            for (int guard = 0; guard < 4; guard++)
            {
                if (Points(pid) <= 0)
                    return;
                if (RankUp(pid, 3))
                    continue;
                bool done = false;
                var order = new System.Collections.Generic.List<string>();
                foreach (var s in h.Learn)
                    if (d.Ranks[Array.IndexOf(SLOTS, s)] == 0)
                        order.Add(s);
                order.AddRange(h.Order);
                foreach (var s in order)
                {
                    if (RankUp(pid, Array.IndexOf(SLOTS, s)))
                    {
                        done = true;
                        break;
                    }
                }
                if (!done)
                    return;
            }
        }
    }
}
