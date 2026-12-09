// Port of games/blackjack/rules.gd: the Backyard Blackjack card rules as pure functions.
// (self_test() is the Godot lab; its checks live on as golden cases in tests/Blackjack.)
//
// House rules: 6-deck shoe, reshuffle at 75% penetration, dealer STANDS on soft 17 (S17), dealer peeks for
// blackjack under an ace or a ten, blackjack pays 3:2 (rounded down), double on any first two cards (also after
// a split), split equal-value pairs up to 4 hands, split aces get one card each and can't be re-split, 21 after a
// split is not a blackjack, insurance (half the bet) pays 2:1. No surrender.
//
// A card is an int 0..51: suit * 13 + rank, rank 0 = ace ... 9 = ten, 10 J, 11 Q, 12 K.
// Suits: 0 spades, 1 hearts, 2 diamonds, 3 clubs. -1 = face down.
using System;
using System.Collections.Generic;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Blackjack
{
    public static class BlackjackRules
    {
        public const int Decks = 6;
        public const double ReshuffleAt = 0.25; // reshuffle before a hand when less than this much of the shoe is left
        public const int MaxHands = 4;          // splits: up to 4 hands per seat
        static readonly string[] Ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };
        static readonly string[] Suits = { "S", "H", "D", "C" };

        public static int Rank(int c) => c % 13;

        /// <summary>Blackjack value of one card: ace 1 (Total counts it as 11 when it fits), faces 10.</summary>
        public static int Value(int c)
        {
            int r = Rank(c);
            return r == 0 ? 1 : Math.Min(r + 1, 10);
        }

        public static string NameOf(int c)
        {
            if (c < 0)
                return "??";
            return Ranks[Rank(c)] + Suits[c / 13];
        }

        /// <summary>The best total, and soft = an ace is being counted as 11. Face-down cards (-1) are skipped.</summary>
        public static (int Total, bool Soft) Total(IReadOnlyList<int> cards)
        {
            int t = 0;
            int aces = 0;
            foreach (int c in cards)
            {
                if (c < 0)
                    continue;
                t += Value(c);
                if (Rank(c) == 0)
                    aces += 1;
            }
            if (aces > 0 && t + 10 <= 21)
                return (t + 10, true);
            return (t, false);
        }

        public static int Points(IReadOnlyList<int> cards) => Total(cards).Total;

        public static bool IsBust(IReadOnlyList<int> cards) => Points(cards) > 21;

        /// <summary>A natural: two cards, 21, and not a hand made by splitting.</summary>
        public static bool IsBlackjack(IReadOnlyList<int> cards, bool fromSplit = false)
            => !fromSplit && cards.Count == 2 && Points(cards) == 21;

        /// <summary>"17", "soft 17", "BUST 24", "BLACKJACK".</summary>
        public static string Describe(IReadOnlyList<int> cards, bool fromSplit = false)
        {
            var tt = Total(cards);
            if (IsBlackjack(cards, fromSplit))
                return "BLACKJACK";
            if (tt.Total > 21)
                return "BUST " + tt.Total;
            return (tt.Soft && tt.Total < 21 ? "soft " : "") + tt.Total;
        }

        /// <summary>Dealer stands on all 17s (including soft 17).</summary>
        public static bool DealerHits(IReadOnlyList<int> cards) => Points(cards) < 17;

        /// <summary>The dealer peeks under an ace or a ten-value upcard.</summary>
        public static bool DealerPeeks(int up) => Value(up) == 1 || Value(up) == 10;

        public static bool CanSplit(IReadOnlyList<int> cards, int nHands, bool splitAces = false)
            => cards.Count == 2 && Value(cards[0]) == Value(cards[1]) && nHands < MaxHands && !splitAces;

        public static bool CanDouble(IReadOnlyList<int> cards, bool splitAces = false)
            => cards.Count == 2 && !splitAces;

        /// <summary>A fresh shuffled shoe (Fisher-Yates with randi_range on the given generator).</summary>
        public static List<int> NewShoe(GodotRng rng, int decks = Decks)
        {
            var shoe = new List<int>(decks * 52);
            for (int d = 0; d < decks; d++)
                for (int c = 0; c < 52; c++)
                    shoe.Add(c);
            for (int i = shoe.Count - 1; i > 0; i--)
            {
                int j = rng.RandiRange(0, i);
                int tmp = shoe[i];
                shoe[i] = shoe[j];
                shoe[j] = tmp;
            }
            return shoe;
        }

        public static bool NeedsShuffle(IReadOnlyList<int> shoe, int decks = Decks)
            => shoe.Count < (int)(52 * decks * ReshuffleAt);

        /// <summary>
        /// What a hand gets back at the end (the bet was already taken). bet: the total on this hand (doubled
        /// hands: the doubled amount). hot: the hot seat pays the profit twice. 0 = lost, bet = push, more = won.
        /// </summary>
        public static int Payout(IReadOnlyList<int> cards, bool fromSplit, int bet, IReadOnlyList<int> dealer, bool hot = false)
        {
            int mine = Points(cards);
            bool bj = IsBlackjack(cards, fromSplit);
            bool dbj = IsBlackjack(dealer);
            int profit;
            if (mine > 21)
                return 0;                  // a bust loses, even if the dealer busts too
            if (dbj)
                return bj ? bet : 0;       // dealer blackjack: only a blackjack pushes
            if (bj)
            {
                profit = bet * 3 / 2;      // 3:2, rounded down (toward zero, like GDScript)
            }
            else
            {
                int d = Points(dealer);
                if (d > 21 || mine > d)
                    profit = bet;
                else if (mine == d)
                    return bet;
                else
                    return 0;
            }
            return bet + profit * (hot ? 2 : 1);
        }

        /// <summary>Insurance: half the bet (rounded toward zero) that the dealer has blackjack.</summary>
        public static int InsuranceCost(int bet) => bet / 2;

        public static int InsurancePayout(int cost, IReadOnlyList<int> dealer) => IsBlackjack(dealer) ? cost * 3 : 0;

        /// <summary>
        /// Basic strategy for multi-deck S17, double after split allowed. Returns "H", "S", "D" or "P".
        /// (D means double if you can, otherwise hit; except soft 18, which stands if it can't double.)
        /// </summary>
        public static string Basic(IReadOnlyList<int> cards, int up, bool canDbl, bool canSpl)
        {
            int d = Value(up);
            if (d == 1)
                d = 11;
            if (canSpl)
            {
                int v = Value(cards[0]);
                switch (v)
                {
                    case 1:
                    case 8:
                        return "P";
                    case 9:
                        if (d == 2 || d == 3 || d == 4 || d == 5 || d == 6 || d == 8 || d == 9)
                            return "P";
                        break;
                    case 7:
                        if (d <= 7)
                            return "P";
                        break;
                    case 6:
                        if (d <= 6)
                            return "P";
                        break;
                    case 4:
                        if (d == 5 || d == 6)
                            return "P";
                        break;
                    case 2:
                    case 3:
                        if (d <= 7)
                            return "P";
                        break;
                    // 10: never split. 5: play as hard 10.
                }
            }
            var tt = Total(cards);
            int t = tt.Total;
            if (tt.Soft && t < 21)
            {
                switch (t)
                {
                    case 13:
                    case 14:
                        return canDbl && (d == 5 || d == 6) ? "D" : "H";
                    case 15:
                    case 16:
                        return canDbl && d >= 4 && d <= 6 ? "D" : "H";
                    case 17:
                        return canDbl && d >= 3 && d <= 6 ? "D" : "H";
                    case 18:
                        if (d >= 3 && d <= 6)
                            return canDbl ? "D" : "S";
                        return d == 9 || d == 10 || d == 11 ? "H" : "S";
                    default:
                        return "S";
                }
            }
            if (t <= 8)
                return "H";
            if (t == 9)
                return canDbl && d >= 3 && d <= 6 ? "D" : "H";
            if (t == 10)
                return canDbl && d <= 9 ? "D" : "H";
            if (t == 11)
                return canDbl ? "D" : "H";
            if (t == 12)
                return d >= 4 && d <= 6 ? "S" : "H";
            if (t <= 16)
                return d <= 6 ? "S" : "H";
            return "S";
        }
    }
}
