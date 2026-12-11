using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class CasinoBank
    {
        /// <summary>casino.gd:324-330 add_chips.</summary>
        public bool AddChips(long pid, long n, bool saveNow = false)
        {
            var w = WalletOf(pid);
            if (w == null || w.Chips + n < 0)
                return false;
            w.Chips += n;
            Touch(pid, saveNow);
            return true;
        }

        /// <summary>casino.gd:358-362 _put_in.</summary>
        public static void PutIn(Wallet w, long n, long free)
        {
            if (free > 0)
                ChipsRules.Receive(w, n, free);
            else
                w.Chips += n;
        }

        /// <summary>casino.gd:365-370 _chips_back.</summary>
        public bool ChipsBack(long pid, long n, long free)
        {
            if (free <= 0)
                return AddChips(pid, n, true);
            PutIn(WalletOf(pid)!, n, free);
            Touch(pid, true);
            return true;
        }

        /// <summary>casino.gd:374-375 spend.</summary>
        public bool Spend(long pid, long n)
        {
            return AddChips(pid, -n, true);
        }

        /// <summary>casino.gd:378-386 _touch.</summary>
        public void Touch(long pid, bool saveNow)
        {
            Dirty[pid] = true;
            var w = WalletOf(pid);
            if (w != null)
                ChipsRules.Norm(w, HeldTotal(pid));
            var r = NightRowOf(pid);
            if (r != null)
                r.Stack = ChipsRules.BoardStack(w!);
            if (saveNow)
                Flush(pid);
        }

        /// <summary>casino.gd:422-431 _flush.</summary>
        public void Flush(long pid)
        {
            if (!Online.Has(pid) && Left.Has(pid))
                return;
            Dirty.Remove(pid);
            if (Online.Has(pid))
            {
                var e = Online[pid];
                SaveWallet(e.Key, e.W);
                Sent.Add(pid);
                Stats.Saves += 1;
            }
        }

        /// <summary>casino.gd:337-353 credit: chips owed to someone who may have gone. The log line is left out.</summary>
        public bool Credit(long pid, long n, long free = 0)
        {
            if (n <= 0)
                return true;
            if (WalletOf(pid) != null)
                return ChipsBack(pid, n, free);
            string key = Keys.Get(pid, "");
            if (key == "")
                return false;
            foreach (var kv in Online)
                if (kv.Value.Key == key && !Bots.Contains(kv.Key))
                    return ChipsBack(kv.Key, n, free);
            var w = LoadWallet(key);
            PutIn(w, n, free);
            ChipsRules.Norm(w);
            SaveWallet(key, w);
            Stats.Refunded += n;
            return true;
        }
    }
}
