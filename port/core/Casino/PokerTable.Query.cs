using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:482-486 _split: "s&lt;i&gt;.&lt;key&gt;" -&gt; (i, key); (-1, "") when it isn't a place's button.</summary>
        public static (int Place, string Key) Split(string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:462-466 _claim_of: the place whose console pid holds, or -1.</summary>
        public int ClaimOf(long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:469-473 seat_of_pid: the place pid sits at, or -1.</summary>
        public int SeatOfPid(long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:490-495 options_for.</summary>
        public PkOptions OptionsFor(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:498-502 owner_of: who a place ("s3") belongs to (0 = nobody).</summary>
        public long OwnerOf(string place)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:505-534 button_enabled: may pid press button bid now?</summary>
        public bool ButtonEnabled(long pid, string bid)
        {
            throw new NotImplementedException();
        }
    }
}
