using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:775-787 _advance: after place lastI acted: who's next, or the street / hand ends.</summary>
        public void Advance(int lastI)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:824-874 act: a betting action (fold, check, call, raise to `to`, allin); false = not allowed. The sfx line is left out.</summary>
        public bool Act(int i, string kind, long to = 0)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:877-889 _timeout: the actor's clock ran out.</summary>
        public void Timeout()
        {
            throw new NotImplementedException();
        }
    }
}
