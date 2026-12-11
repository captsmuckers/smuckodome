using System;
using System.Collections.Generic;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>One place in the state sent out (blackjack.gd:486 [pname, cards, bet, claim pid, done]).</summary>
    public sealed record BjSeatRow(string Name, List<int> Cards, long Bet, long Pid, bool Done);

    /// <summary>blackjack.gd:477-487 _state: {"ph", "t", "dealer", "seats"}.</summary>
    public sealed record BjStateMsg(string Ph, long T, List<int> Dealer, List<BjSeatRow> Seats);

    public sealed partial class BjTable
    {
        /// <summary>casino.settle(id, pid, bet, pay, true) (blackjack.gd:456).</summary>
        public Action<string, long, long, long, bool>? Settle;
        /// <summary>The name of the player with this peer id, or null when there is no such player (game.players_by_peer).</summary>
        public Func<long, string?> PlayerName = _ => null;

        /// <summary>blackjack.gd:221-224 _card: the next card off the shoe (a new shoe when it's empty).</summary>
        public int Card()
        {
            if (Shoe.Count == 0)
                Shoe = BlackjackRules.NewShoe(Rng);
            int c = Shoe[Shoe.Count - 1];   // shoe.pop_back()
            Shoe.RemoveAt(Shoe.Count - 1);
            return c;
        }

        /// <summary>blackjack.gd:242-259 on_bet: kind "bet" (a new hand) or "double".</summary>
        public void OnBet(long pid, string kind, long amount)
        {
            int s = SeatOf(pid);
            if (kind == "bet")
            {
                Hands[s] = new BjHand { Pid = pid, Cards = new List<int>(), Bet = amount, Done = false, Dbl = false, T = Turn };
                if (Timer < 0.0)
                    Timer = BetTime;
                CheckAllLocked();
            }
            else
            {
                var h = Hands[s];
                h.Bet += amount;
                h.Dbl = true;
                h.Cards.Add(Card());
                h.Done = true;
                if (BlackjackRules.IsBust(h.Cards))
                    St.Busts += 1;
            }
        }

        /// <summary>blackjack.gd:421-425 _anyone_live: some hand isn't bust.</summary>
        public bool AnyoneLive()
        {
            foreach (var kv in Hands)
                if (!BlackjackRules.IsBust(kv.Value.Cards))
                    return true;
            return false;
        }

        /// <summary>blackjack.gd:428-447 _deal.</summary>
        public void Deal()
        {
            if (Shoe.Count < 52 * BlackjackRules.Decks * ShuffleAt)   // :429 (52 * 6 * 0.5 = 156.0)
                Shoe = BlackjackRules.NewShoe(Rng);
            Phase = "play";
            Dealer = new List<int> { Card(), Card() };
            foreach (var kv in Hands)
            {
                var h = kv.Value;
                h.Cards = new List<int> { Card(), Card() };
                h.T = Turn;
                St.Hands += 1;
                if (BlackjackRules.IsBlackjack(h.Cards))
                {
                    h.Done = true;
                    St.Blackjacks += 1;
                }
            }
            if (BlackjackRules.DealerPeeks(Dealer[0]) && BlackjackRules.IsBlackjack(Dealer))
            {
                St.DealerBj += 1;
                foreach (var kv in Hands)
                    kv.Value.Done = true;
                Phase = "dealer";
                Timer = DealGap;
            }
        }

        /// <summary>blackjack.gd:450-457 _pay: settle every hand.</summary>
        public void Pay()
        {
            Phase = "show";
            Timer = Show;
            foreach (var kv in Hands)
            {
                var h = kv.Value;
                int pay = BlackjackRules.Payout(h.Cards, false, (int)h.Bet, Dealer);
                Settle?.Invoke(Id, h.Pid, h.Bet, pay, true);   // (the LED at the place shows WIN / PUSH / LOSE)
            }
        }

        /// <summary>blackjack.gd:461-469 on_gone: the player left; true if the table handled it.</summary>
        public bool OnGone(long pid)
        {
            if (Phase != "bets")
                return false;
            foreach (int i in Hands.Keys())   // (a copy: erase while looping, like hands.keys())
            {
                if (Hands[i].Pid == pid)
                    Hands.Remove(i);
            }
            CheckAllLocked();   // (everyone left has bet: deal)
            return true;
        }

        /// <summary>blackjack.gd:477-487 _state: what goes out (the hole card stays -1 until the dealer's turn).</summary>
        public BjStateMsg State()
        {
            bool showHole = Phase == "dealer" || Phase == "show";
            var d = new List<int>();
            for (int k = 0; k < Dealer.Count; k++)
                d.Add(k == 0 || showHole ? Dealer[k] : -1);
            var seats = new List<BjSeatRow>();
            for (int i = 0; i < BjSeats.Seats; i++)
            {
                string name = PlayerName(Claims.Get(i, 0)) ?? "";   // player_at: no such player -> ""
                bool hasHand = Hands.TryGetValue(i, out var h);
                seats.Add(new BjSeatRow(name, hasHand ? new List<int>(h.Cards) : new List<int>(),
                    hasHand ? h.Bet : 0, Claims.Get(i, 0), hasHand && h.Done));
            }
            return new BjStateMsg(Phase, (long)Math.Ceiling(Math.Max(Timer, 0.0)), d, seats);   // ceili(maxf(timer, 0.0))
        }
    }
}
