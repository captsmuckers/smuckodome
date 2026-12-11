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
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:358-362 _put_in.</summary>
        public static void PutIn(Wallet w, long n, long free)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:365-370 _chips_back.</summary>
        public bool ChipsBack(long pid, long n, long free)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:374-375 spend.</summary>
        public bool Spend(long pid, long n)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:378-386 _touch.</summary>
        public void Touch(long pid, bool saveNow)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:422-431 _flush.</summary>
        public void Flush(long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>casino.gd:337-353 credit: chips owed to someone who may have gone. The log line is left out.</summary>
        public bool Credit(long pid, long n, long free = 0)
        {
            throw new NotImplementedException();
        }
    }
}
