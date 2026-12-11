using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:976-1005 _pay: the pot goes to the winners (place -&gt; chips).</summary>
        public void Pay(GdDict<int, long> won)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:967-972 _win_uncontested: everyone else folded.</summary>
        public void WinUncontested(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:934-964 _showdown: the hands are scored and the pots paid. The sfx line is left out.</summary>
        public void Showdown()
        {
            throw new NotImplementedException();
        }
    }
}
