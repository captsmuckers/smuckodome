using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class CasinoBank
    {
        /// <summary>casino.gd:396-419 _refund_leavers: someone left with chips on a table: it all goes back into their wallet file. The log line is left out.</summary>
        public void RefundLeavers()
        {
            foreach (long pid in Left.Keys())
            {
                if (Online.Has(pid))
                    continue;
                var e = Left[pid];
                Left.Remove(pid);
                long back = 0, free = 0;
                foreach (var tkv in Escrow)
                {
                    string tid = tkv.Key;
                    if (!tkv.Value.Has(pid))
                        continue;
                    var t = Tables.Get(tid, null!);
                    if (t != null && !t.OnGone(pid))
                        continue;
                    back += tkv.Value.Get(pid, 0);
                    tkv.Value.Remove(pid);
                    free += TakeFree(tid, pid, 1000000000);
                }
                if (back > 0 || Dirty.Has(pid))
                {
                    PutIn(e.W, back, Math.Min(free, back));
                    ChipsRules.Norm(e.W);
                    SaveWallet(e.Key, e.W);
                    Stats.Refunded += back;
                }
                Dirty.Remove(pid);
            }
        }

        /// <summary>casino.gd:989-1001 pity_check: Grandma's pity stack.</summary>
        public void PityCheck(long pid)
        {
            var w = WalletOf(pid);
            if (w == null)
                return;
            if (HeldTotal(pid) > 0)
                return;
            long add = ChipsRules.PityStack(w, NowUnix);
            if (add > 0)
            {
                Stats.Pity += 1;
                Touch(pid, true);
                Pops.Add(pid);
            }
        }
    }
}
