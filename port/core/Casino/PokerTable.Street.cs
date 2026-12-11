using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:790-808 _round_done: is this betting round over?</summary>
        public bool RoundDone()
        {
            var who = new List<int>();
            for (int i = 0; i < Seats; i++)
            {
                if (CanAct(i))
                    who.Add(i);
            }
            if (who.Count == 0)
                return true;
            if (who.Count == 1)
            {
                PkHand h = Hs[who[0]];
                long othersMax = 0;
                for (int i = 0; i < Seats; i++)
                {
                    if (i != who[0] && Live(i))
                        othersMax = Math.Max(othersMax, Hs[i].Bet);
                }
                if (h.Bet >= othersMax && (h.Acted || h.Bet >= CurBet))
                    return true;
            }
            foreach (int i in who)
            {
                if (!Hs[i].Acted || Hs[i].Bet < CurBet)
                    return false;
            }
            return true;
        }

        /// <summary>poker.gd:811-819 _set_actor: place i's turn (the keypad's raise starts at the smallest raise).</summary>
        public void SetActor(int i)
        {
            Actor = i;
            ActT = Turn;
            long pid = Hs[i].Pid;
            Keypad kp = Kps[i];
            kp.Pend[pid] = OptionsFor(i).Min;   // (RAISE without typing = the smallest raise)
            kp.Typing.Remove(pid);
        }

        /// <summary>poker.gd:892-914 _end_street.</summary>
        public void EndStreet()
        {
            Actor = -1;
            foreach (PkHand h in Hs)
            {
                h.Bet = 0;
                h.Acted = false;
                h.Lock = false;
                if (!(h.Fold || h.Allin))
                    h.Last = "";
            }
            CurBet = 0;
            MinRaise = Bb;
            if (Board.Count >= 5)
            {
                Showdown();
                return;
            }
            if (Count(CanAct) <= 1)
            {
                Stage = "runout";   // all in: the cards go up, the board runs out
                StageT = RunoutGap;
                for (int i = 0; i < Seats; i++)
                {
                    if (Live(i))
                        Hs[i].Shown = true;
                }
                return;
            }
            Stage = "deal";
            StageT = DealGap;
        }

        /// <summary>poker.gd:917-920 _deal_one_street: burn one, then the flop (3) or one card.</summary>
        public void DealOneStreet()
        {
            int last = Deck.Count - 1;
            Deck.RemoveAt(last);   // burn
            int n = Board.Count == 0 ? 3 : 1;   // (the count is decided BEFORE adding: the flop is 3, any other street 1)
            for (int k = 0; k < n; k++)
            {
                last = Deck.Count - 1;
                Board.Add(Deck[last]);
                Deck.RemoveAt(last);
            }
        }

        /// <summary>poker.gd:923-931 _deal_street.</summary>
        public void DealStreet()
        {
            DealOneStreet();
            Stage = "bet";
            int first = NextWhere(Dealer, CanAct);
            if (first < 0 || RoundDone())
            {
                EndStreet();
                return;
            }
            SetActor(first);
        }
    }
}