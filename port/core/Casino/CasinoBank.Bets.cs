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
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:470-498 _check_bet.</summary>
        public string CheckBet(long pid, string tid, string kind, long amount)
        {
            throw new NotImplementedException();
        }
    }
}
