using System;
using System.Collections.Generic;
using SmuckoDome.Core.Economy;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:676-682 _maybe_start.</summary>
        public void MaybeStart()
        {
            if (Count(Eligible) >= 2)
            {
                Stage = "between";
                StageT = Between;
            }
            else
            {
                Stage = "wait";
            }
        }

        /// <summary>poker.gd:685-733 _start_hand: shuffle, deal, blinds. The rig (labs) and sfx lines are left out.</summary>
        public void StartHand()
        {
            for (int i = 0; i < Seats; i++)
                Hs[i] = Blank();
            Board = new List<int>();
            Result = null;
            if (Count(Eligible) < 2)
            {
                Stage = "wait";
                return;
            }
            HandNo += 1;
            St.Hands += 1;
            Deck = new List<int>();
            for (int c = 0; c < 52; c++)
                Deck.Add(c);
            for (int k = 51; k >= 1; k--)   // (the casino's own seeded RNG)
            {
                int j = Rng.RandiRange(0, k);
                int tmp = Deck[k];
                Deck[k] = Deck[j];
                Deck[j] = tmp;
            }
            for (int i = 0; i < Seats; i++)
            {
                if (Eligible(i))
                {
                    Hs[i].Live = true;
                    Hs[i].Pid = Occ[i]!.Pid;
                    Occ[i]!.New = false;
                }
            }
            Dealer = NextWhere(Dealer, i => Hs[i].Live);
            Order.Clear();
            for (int k = 1; k <= Seats; k++)
            {
                int j = (Dealer + k) % Seats;
                if (Hs[j].Live)
                    Order.Add(j);
            }
            for (int r = 0; r < 2; r++)
            {
                foreach (int j in Order)
                {
                    int last = Deck.Count - 1;
                    Hs[j].Cards.Add(Deck[last]);   // deck.pop_back()
                    Deck.RemoveAt(last);
                }
            }
            // (the rig block is labs: left out)
            foreach (int j in Order)
                Holes.Add((Hs[j].Pid, HandNo, j, new List<int>(Hs[j].Cards)));   // to_peer(pid, "_c_hole", [hand_no, j, cards])
            bool headsUp = Order.Count == 2;
            int sbI = headsUp ? Dealer : NextWhere(Dealer, i => Hs[i].Live);
            int bbI = NextWhere(sbI, i => Hs[i].Live);
            Post(sbI, Sb, "SB");
            Post(bbI, Bb, "BB");
            CurBet = Bb;
            MinRaise = Bb;
            Stage = "bet";
            Advance(bbI);
        }

        /// <summary>poker.gd:1008-1018 _end_hand: the busted stand up, the next hand may start.</summary>
        public void EndHand()
        {
            for (int i = 0; i < Seats; i++)
            {
                Hs[i] = Blank();
                PkSeat? o = Occ[i];
                if (o != null && o.Stack <= 0)
                {
                    long pid = o.Pid;
                    Leave(i);   // busted: the place is free (BUY IN again)
                    Flashes.Add((i, pid, "BUSTED"));
                }
            }
            Board = new List<int>();
            Actor = -1;
            Result = null;
            MaybeStart();
        }

        /// <summary>poker.gd:416-453 _leave: stand up from place i with the stack (a live hand is folded first).</summary>
        public void Leave(int i)
        {
            PkSeat? o = Occ[i];
            if (o == null)
                return;
            long pid = o.Pid;
            PkHand h = Hs[i];
            bool wasActor = Actor == i;
            Occ[i] = null;
            if (Wallets.Contains(pid))   // (casino.wallet(pid) is not {})
            {
                long had = Escrow.Get(pid, 0);   // casino.held_on(id, pid)
                Settles.Add((Id, pid, had, had, true));   // casino.settle: only logged, the escrow stays
            }
            // (else they're gone: the casino refunds a leaver's escrow, the stack, into their wallet file)
            long net = o.Stack - o.Buy;
            var r = Nights.Get(pid, null!);   // casino.night_row(pid): a missing row is {} = null
            if (r != null && net != 0)
            {
                if (net > 0)
                {
                    r.Won += net;
                    r.Best = Math.Max(r.Best, net);
                }
                else
                {
                    r.Lost -= net;
                }
            }
            St.Cashouts += 1;
            if (o.Stack > 0)
                Flashes.Add((i, pid, "CASHED OUT " + ChipsRules.Fmt(o.Stack)));
            if (h.Live && !h.Fold && h.Allin && InHand())
            {
                // All in: there's nothing left to decide, so walking off (or dropping) doesn't throw the hand away
                // (2026-12-03: it folded, and the all-in was lost). The hand plays out; _pay credits what it wins to them.
                h.Away = true;
            }
            else if (h.Live && !h.Fold && InHand())
            {
                h.Fold = true;
                h.Last = "FOLD";
                if (wasActor)
                {
                    Actor = -1;
                    Advance(i);
                }
                else if (Count(Live) == 1)
                {
                    WinUncontested(NextWhere(-1, Live));
                }
                else if (Stage == "bet" && Actor < 0)
                {
                    Advance(i);
                }
            }
        }

        /// <summary>poker.gd:1021-1056 tick, without its first loop (the reach check on the claimers' bodies is Unity's), hold_show and the _send refresh.</summary>
        public void Tick(double dt)
        {
            for (int i = 0; i < Seats; i++)   // (a seat whose player is gone without a claim: a lab moving pieces round)
            {
                PkSeat? o = Occ[i];
                if (o != null && Claims.Get(i, 0) != o.Pid)
                    Leave(i);
            }
            StageT -= dt;
            switch (Stage)
            {
                case "between":
                    if (StageT <= 0.0)
                        StartHand();
                    break;
                case "bet":
                    ActT -= dt;
                    if (ActT <= 0.0)
                        Timeout();
                    break;
                case "deal":
                    if (StageT <= 0.0)
                        DealStreet();
                    break;
                case "runout":
                    if (StageT <= 0.0)
                    {
                        if (Board.Count >= 5)
                            Showdown();
                        else
                        {
                            DealOneStreet();
                            StageT = RunoutGap;
                        }
                    }
                    break;
                case "show":
                    if (StageT <= 0.0)   // (hold_show is a lab flag: always false here)
                        EndHand();
                    break;
            }
        }
    }
}