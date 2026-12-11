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
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:619-628 _take_free.</summary>
        public long TakeFree(string tid, long pid, long most)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:631-645 refund: give back everything a table holds (pid -1 = everyone).</summary>
        public void Refund(string tid, long pid = -1)
        {
            throw new NotImplementedException();
        }
    }
}
