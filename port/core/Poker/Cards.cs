using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Poker
{
    /// <summary>
    /// games/poker/cards.gd: Texas Hold'em maths (cards, hand ranking, side pots, bot equity). Used by the poker game
    /// and the casino poker table. A card is an int 0..51: rank = c / 4 (0 = deuce .. 12 = ace), suit = c % 4
    /// (clubs, diamonds, hearts, spades). atlas() (:18-35) is engine code and stays in Game.
    /// This file = card L1-15a (names, parse, ranking: cards.gd:9-15, 38-257).
    /// CardsPots.cs = card L1-15b (new_deck, pots, equity: cards.gd:71-76, 260-413).
    /// </summary>
    public static partial class Cards
    {
        /// <summary>cards.gd:9 RANK_CH.</summary>
        public const string RankCh = "23456789TJQKA";
        /// <summary>cards.gd:10 RANK_NAME.</summary>
        public static readonly string[] RankName = { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A" };
        /// <summary>cards.gd:11 RANK_WORD.</summary>
        public static readonly string[] RankWord = { "Deuce", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Jack", "Queen", "King", "Ace" };
        /// <summary>cards.gd:12 RANK_PLURAL.</summary>
        public static readonly string[] RankPlural = { "Deuces", "Threes", "Fours", "Fives", "Sixes", "Sevens", "Eights", "Nines", "Tens", "Jacks", "Queens", "Kings", "Aces" };
        /// <summary>cards.gd:13 SUIT_CH.</summary>
        public const string SuitCh = "cdhs";
        /// <summary>cards.gd:14 SUIT_NAME.</summary>
        public static readonly string[] SuitName = { "clubs", "diamonds", "hearts", "spades" };
        /// <summary>cards.gd:15 CATS.</summary>
        public static readonly string[] Cats = { "High card", "Pair", "Two pair", "Three of a kind", "Straight", "Flush", "Full house", "Four of a kind", "Straight flush" };

        /// <summary>cards.gd:38-39 rank: c / 4.</summary>
        public static int Rank(int c) => throw new NotImplementedException();

        /// <summary>cards.gd:42-43 suit: c % 4.</summary>
        public static int Suit(int c) => throw new NotImplementedException();

        /// <summary>cards.gd:47-52 parse: "Kc", "Td", "2s" -&gt; card (-1 if it isn't one). Rank char upper-cased, suit char lower-cased.</summary>
        public static int Parse(string s) => throw new NotImplementedException();

        /// <summary>cards.gd:55-59 parse_list: split on " " dropping empty parts (split(" ", false)), parse each.</summary>
        public static List<int> ParseList(string s) => throw new NotImplementedException();

        /// <summary>cards.gd:63-64 short: "Ks", "10d".</summary>
        public static string Short(int c) => throw new NotImplementedException();

        /// <summary>cards.gd:67-68 long: "King of spades".</summary>
        public static string Long(int c) => throw new NotImplementedException();

        /// <summary>cards.gd:83-143 eval: score of the best 5-card hand among 5 to 7 cards (higher is better; equal = split).
        /// Encoding: category then up to five tie-break ranks + 1, 4 bits each (_score).</summary>
        public static int Eval(IReadOnlyList<int> cards) => throw new NotImplementedException();

        /// <summary>cards.gd:147-152 straight_top: top rank of the highest 5-in-a-row in a 13-bit rank mask (wheel = 3), or -1.</summary>
        public static int StraightTop(int m) => throw new NotImplementedException();

        /// <summary>cards.gd:155-162 top_ranks: the n highest ranks set in the mask, high first.</summary>
        public static List<int> TopRanks(int m, int n) => throw new NotImplementedException();

        /// <summary>cards.gd:172-173 category: score &gt;&gt; 20.</summary>
        public static int Category(int score) => throw new NotImplementedException();

        /// <summary>cards.gd:181-193 describe: "Full house, Sevens full of Kings", "Pair of Aces", "Royal flush"...</summary>
        public static string Describe(int score) => throw new NotImplementedException();

        /// <summary>cards.gd:198-207 eval_brute: the naive ranker (best _eval5 over every 5-card subset, cards.gd:210-257).</summary>
        public static int EvalBrute(IReadOnlyList<int> cards) => throw new NotImplementedException();
    }
}
