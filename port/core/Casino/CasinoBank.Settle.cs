using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class CasinoBank
    {
        /// <summary>casino.gd:521-551 settle: a bet resolved.</summary>
        public void Settle(string tid, long pid, long stake, long pay, bool saveNow = true)
        {
            var e = Escrow.Has(tid) ? Escrow[tid] : new GdDict<long, long>();
            long had = e.Get(pid, 0);
            pay = Math.Max(0, pay - Math.Max(0, stake - had));
            stake = Math.Min(stake, had);
            if (had - stake <= 0)
                e.Remove(pid);
            else
                e[pid] = had - stake;
            long free = TakeFree(tid, pid, pay);
            var w = WalletOf(pid);
            if (w == null)
            {
                Credit(pid, pay, free);
                return;
            }
            PutIn(w, pay, free);
            string rk = tid + "|" + pid.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var rr = Results.Get(rk, null!) ?? new BankResult { Tid = tid, Pid = pid };
            rr.Stake += stake;
            rr.Pay += pay;
            Results[rk] = rr;
            var r = NightRowOf(pid);
            if (r != null)
            {
                if (pay < stake)
                    r.Lost += stake - pay;
                else if (pay > stake)
                {
                    r.Won += pay - stake;
                    r.Best = Math.Max(r.Best, pay - stake);
                }
            }
            Touch(pid, saveNow);
        }

        /// <summary>casino.gd:619-628 _take_free.</summary>
        public long TakeFree(string tid, long pid, long most)
        {
            if (!FreeHeld.Has(tid) || !FreeHeld[tid].Has(pid))
                return 0;
            var fh = FreeHeld[tid];
            long f = Math.Min(fh[pid], Math.Max(0, most));
            fh[pid] = fh[pid] - f;
            if (fh[pid] <= 0 || !(Escrow.Has(tid) && Escrow[tid].Has(pid)))
                fh.Remove(pid);
            return f;
        }

        /// <summary>casino.gd:631-645 refund: give back everything a table holds (pid -1 = everyone).</summary>
        public void Refund(string tid, long pid = -1)
        {
            var e = Escrow.Has(tid) ? Escrow[tid] : new GdDict<long, long>();
            foreach (long k in e.Keys())
            {
                if (pid != -1 && k != pid)
                    continue;
                var w = WalletOf(k);
                long back = e[k];
                e.Remove(k);
                long free = TakeFree(tid, k, back);
                if (w != null)
                {
                    PutIn(w, back, free);
                    Stats.Refunded += back;
                    Touch(k, false);
                }
                else
                    Credit(k, back, free);
            }
        }
    }
}
