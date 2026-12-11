using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class CasinoBank
    {
        /// <summary>casino.gd:296-311 wallet: the wallet chips live in (null = {}: can't play). The labs' lab-only branch is left out.</summary>
        public Wallet? WalletOf(long pid)
        {
            if (Online.Has(pid) && !Bots.Contains(pid))
            {
                var e = Online[pid];
                Left[pid] = e;
                Keys[pid] = e.Key;
                return e.W;
            }
            if (Left.Has(pid) && !Bots.Contains(pid))
                return Left[pid].W;
            return null;
        }

        /// <summary>casino.gd:314-316 chips_of.</summary>
        public long ChipsOf(long pid)
        {
            var w = WalletOf(pid);
            return w == null ? 0 : w.Chips;
        }

        /// <summary>casino.gd:319-320 _key_of.</summary>
        public string KeyOf(long pid)
        {
            return Online.Has(pid) ? Online[pid].Key : GdFormat.F("lab%d", pid);
        }

        /// <summary>casino.gd:502-512 held_total: chips this player has riding on every table (and under an old peer id, same wallet).</summary>
        public long HeldTotal(long pid)
        {
            long n = 0;
            string key = Keys.Get(pid, "");
            foreach (var t in Escrow)
            {
                n += t.Value.Get(pid, 0);
                if (key == "")
                    continue;
                foreach (var kv in t.Value)
                    if (kv.Key != pid && !Online.Has(kv.Key) && Keys.Get(kv.Key, "") == key)
                        n += kv.Value;
            }
            return n;
        }

        /// <summary>casino.gd:516-517 held_on.</summary>
        public long HeldOn(string tid, long pid)
        {
            return Escrow.Has(tid) ? Escrow[tid].Get(pid, 0) : 0;
        }

        /// <summary>casino.gd:439-442 night_row: the night board row (null = {}).</summary>
        public NightRow? NightRowOf(long pid)
        {
            if (WalletOf(pid) == null || !Online.Has(pid))
                return null;
            return ChipsRules.Row(Night, KeyOf(pid), PnameOf(pid));
        }
    }
}
