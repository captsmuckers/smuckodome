using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:456-457 _in_hand: stage is bet, deal or runout.</summary>
        public bool InHand()
        {
            return Stage == "bet" || Stage == "deal" || Stage == "runout";
        }

        /// <summary>poker.gd:632-634 _eligible: place i has a player with chips who isn't sitting out.</summary>
        public bool Eligible(int i)
        {
            PkSeat? o = Occ[i];
            return o != null && o.Stack > 0 && !o.Out;
        }

        /// <summary>poker.gd:637-638 _live: in this hand and not folded.</summary>
        public bool Live(int i)
        {
            return Hs[i].Live && !Hs[i].Fold;
        }

        /// <summary>poker.gd:641-642 _can_act: live and not all in.</summary>
        public bool CanAct(int i)
        {
            return Live(i) && !Hs[i].Allin;
        }

        /// <summary>poker.gd:645-650 _count: how many places pass f.</summary>
        public int Count(Func<int, bool> f)
        {
            int n = 0;
            for (int i = 0; i < Seats; i++)
            {
                if (f(i))
                    n += 1;
            }
            return n;
        }

        /// <summary>poker.gd:653-658 _next_where: the first place after `from` (round the table) that passes f, or -1.</summary>
        public int NextWhere(int from, Func<int, bool> f)
        {
            for (int k = 1; k <= Seats; k++)
            {
                int j = (int)GdMath.PosMod(from + k, Seats);
                if (f(j))
                    return j;
            }
            return -1;
        }

        /// <summary>poker.gd:661-665 _pot_total.</summary>
        public long PotTotal()
        {
            long t = 0;
            foreach (PkHand h in Hs)
                t += h.Tot;
            return t;
        }

        /// <summary>poker.gd:669-673 table_chips: stacks + the pot.</summary>
        public long TableChips()
        {
            long t = PotTotal();
            foreach (PkSeat? o in Occ)
                t += o?.Stack ?? 0;
            return t;
        }
    }
}
