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
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:314-316 chips_of.</summary>
        public long ChipsOf(long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:319-320 _key_of.</summary>
        public string KeyOf(long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:502-512 held_total: chips this player has riding on every table (and under an old peer id, same wallet).</summary>
        public long HeldTotal(long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:516-517 held_on.</summary>
        public long HeldOn(string tid, long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:439-442 night_row: the night board row (null = {}).</summary>
        public NightRow? NightRowOf(long pid)
        {
            throw new NotImplementedException();
        }
    }
}
