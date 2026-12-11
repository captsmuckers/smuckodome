using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:393-413 _esc: this table's escrow (and free_held) entry for place i = its stack.</summary>
        public void Esc(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:754-767 _put: chips from place i's stack into the pot (with their share of free chips).</summary>
        public void Put(int i, long a)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:770-772 _post: a blind.</summary>
        public void Post(int i, long amt, string tag)
        {
            throw new NotImplementedException();
        }
    }
}
