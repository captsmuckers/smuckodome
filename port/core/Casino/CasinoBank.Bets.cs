using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class CasinoBank
    {
        /// <summary>casino.gd:447-467 try_bet: "" = taken into escrow, else why not. The log line is left out.</summary>
        public string TryBet(long pid, string tid, string kind, long amount)
        {
            string err = CheckBet(pid, tid, kind, amount);
            if (err != "")
            {
                Stats.Rejected[err] = Stats.Rejected.Get(err, 0) + 1;
                string lk = GdFormat.F("%d/%s", pid, err);
                if (!Logged.Has(lk))
                    Logged[lk] = true;
                return err;
            }
            var w = WalletOf(pid)!;
            w.Chips -= amount;
            if (!Escrow.Has(tid))
                Escrow[tid] = new GdDict<long, long>();
            Escrow[tid][pid] = Escrow[tid].Get(pid, 0) + amount;
            Stats.Bets += 1;
            var r = NightRowOf(pid);
            if (r != null)
            {
                r.Played = true;
                r.Stack = ChipsRules.BoardStack(w);
            }
            Dirty[pid] = true;
            Tables[tid].OnBet(pid, kind, amount);
            return "";
        }

        /// <summary>casino.gd:470-498 _check_bet.</summary>
        public string CheckBet(long pid, string tid, string kind, long amount)
        {
            long sec = (long)Clock;
            var rt = Rate.Get(pid, new long[] { -1, 0 });
            if (rt[0] != sec)
                rt = new long[] { sec, 0 };
            rt[1] += 1;
            Rate[pid] = rt;
            if (rt[1] > BetRate)
                return "rate";
            if (!Tables.Has(tid))
                return "table";
            var t = Tables[tid];
            bool p = Players.Contains(pid);
            var w = WalletOf(pid);
            if (w == null || !p)
                return "wallet";
            if (!t.BettingOpen())
                return "closed";
            if (!t.InRange(pid))
                return "range";
            if (!t.Legal(kind))
                return "kind";
            if (amount <= 0 || (t.Steps.Count > 0 ? !t.Steps.Contains(amount) : (amount < t.BetMin || amount > t.BetMax)))
                return "amount";
            if (amount > w.Chips)
                return "balance";
            if (HeldOn(tid, pid) + amount > t.Limit)
                return "limit";
            return "";
        }
    }
}
