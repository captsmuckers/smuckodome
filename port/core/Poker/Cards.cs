using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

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
        public static int Rank(int c) => c / 4;

        /// <summary>cards.gd:42-43 suit: c % 4.</summary>
        public static int Suit(int c) => c % 4;

        /// <summary>cards.gd:47-52 parse: "Kc", "Td", "2s" -&gt; card (-1 if it isn't one). Rank char upper-cased, suit char lower-cased.</summary>
        public static int Parse(string s)
        {
            if (s.Length != 2)
                return -1;
            int r = RankCh.IndexOf(char.ToUpperInvariant(s[0]));
            int su = SuitCh.IndexOf(char.ToLowerInvariant(s[1]));
            return (r < 0 || su < 0) ? -1 : r * 4 + su;
        }

        /// <summary>cards.gd:55-59 parse_list: split on " " dropping empty parts (split(" ", false)), parse each.</summary>
        public static List<int> ParseList(string s)
        {
            var outList = new List<int>();
            foreach (string w in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                outList.Add(Parse(w));
            return outList;
        }

        /// <summary>cards.gd:63-64 short: "Ks", "10d".</summary>
        public static string Short(int c) => RankName[Rank(c)] + SuitCh[Suit(c)];

        /// <summary>cards.gd:67-68 long: "King of spades".</summary>
        public static string Long(int c) => GdFormat.F("%s of %s", RankWord[Rank(c)], SuitName[Suit(c)]);

        /// <summary>cards.gd:83-143 eval: score of the best 5-card hand among 5 to 7 cards (higher is better; equal = split).
        /// Encoding: category then up to five tie-break ranks + 1, 4 bits each (_score).</summary>
        public static int Eval(IReadOnlyList<int> cards)
        {
            var cnt = new int[13];
            var smask = new int[4];
            var scount = new int[4];
            int mask = 0;
            foreach (int c in cards)
            {
                int r = c / 4;
                int s = c % 4;
                cnt[r] += 1;
                smask[s] |= 1 << r;
                scount[s] += 1;
                mask |= 1 << r;
            }
            int flushS = -1;
            for (int s = 0; s < 4; s++)
            {
                if (scount[s] >= 5)
                {
                    flushS = s;
                    int sf = StraightTop(smask[s]);
                    if (sf >= 0)
                        return Score(8, new List<int> { sf });
                }
            }
            var quads = new List<int>();
            var trips = new List<int>();
            var pairs = new List<int>();
            var singles = new List<int>();
            for (int r = 12; r >= 0; r--)
            {
                switch (cnt[r])
                {
                    case 4: quads.Add(r); break;
                    case 3: trips.Add(r); break;
                    case 2: pairs.Add(r); break;
                    case 1: singles.Add(r); break;
                }
            }
            if (quads.Count > 0)
            {
                int q = quads[0];
                for (int r = 12; r >= 0; r--)
                {
                    if (r != q && cnt[r] > 0)
                        return Score(7, new List<int> { q, r });
                }
                return Score(7, new List<int> { q });
            }
            if (trips.Count >= 2 || (trips.Count == 1 && pairs.Count > 0))
            {
                int t = trips[0];
                int p = -1;
                if (trips.Count >= 2)
                    p = trips[1];
                if (pairs.Count > 0)
                    p = Math.Max(p, pairs[0]);
                return Score(6, new List<int> { t, p });
            }
            if (flushS >= 0)
                return Score(5, TopRanks(smask[flushS], 5));
            int st = StraightTop(mask);
            if (st >= 0)
                return Score(4, new List<int> { st });
            if (trips.Count == 1)
                return Score(3, ConcatSlice(new List<int> { trips[0] }, singles, 2));
            if (pairs.Count >= 2)
            {
                var rest = new List<int>(singles);
                if (pairs.Count >= 3)
                    rest.Add(pairs[2]);
                GdSort.Natural(rest);
                rest.Reverse();
                return Score(2, ConcatSlice(new List<int> { pairs[0], pairs[1] }, rest, 1));
            }
            if (pairs.Count == 1)
                return Score(1, ConcatSlice(new List<int> { pairs[0] }, singles, 3));
            return Score(0, singles.GetRange(0, Math.Min(5, singles.Count)));
        }

        /// <summary>cards.gd:147-152 straight_top: top rank of the highest 5-in-a-row in a 13-bit rank mask (wheel = 3), or -1.</summary>
        public static int StraightTop(int m)
        {
            int mm = (m << 1) | ((m & (1 << 12)) != 0 ? 1 : 0);   // bit 0 = ace played low
            for (int top = 13; top > 3; top--)
            {
                if (((mm >> (top - 4)) & 0x1F) == 0x1F)
                    return top - 1;
            }
            return -1;
        }

        /// <summary>cards.gd:155-162 top_ranks: the n highest ranks set in the mask, high first.</summary>
        public static List<int> TopRanks(int m, int n)
        {
            var outList = new List<int>();
            for (int r = 12; r >= 0; r--)
            {
                if ((m & (1 << r)) != 0)
                {
                    outList.Add(r);
                    if (outList.Count == n)
                        break;
                }
            }
            return outList;
        }

        /// <summary>cards.gd:165-169 _score: category then up to five tie-break ranks + 1, 4 bits each.</summary>
        static int Score(int cat, List<int> ks)
        {
            int v = cat;
            for (int i = 0; i < 5; i++)
            {
                v = v * 16 + ((i < ks.Count) ? ks[i] + 1 : 0);
            }
            return v;
        }

        /// <summary>cards.gd:172-173 category: score &gt;&gt; 20.</summary>
        public static int Category(int score) => score >> 20;

        /// <summary>cards.gd:176-177 _kick: tie-break rank i of a score, -1 when absent.</summary>
        static int Kick(int score, int i) => ((score >> (16 - 4 * i)) & 15) - 1;

        /// <summary>cards.gd:181-193 describe: "Full house, Sevens full of Kings", "Pair of Aces", "Royal flush"...</summary>
        public static string Describe(int score)
        {
            int k0 = Kick(score, 0);
            int k1 = Kick(score, 1);
            switch (Category(score))
            {
                case 8: return k0 == 12 ? "Royal flush" : GdFormat.F("Straight flush, %s high", RankWord[k0]);
                case 7: return GdFormat.F("Four %s", RankPlural[k0]);
                case 6: return GdFormat.F("Full house, %s full of %s", RankPlural[k0], RankPlural[k1]);
                case 5: return GdFormat.F("Flush, %s high", RankWord[k0]);
                case 4: return GdFormat.F("Straight, %s high", RankWord[k0]);
                case 3: return GdFormat.F("Three %s", RankPlural[k0]);
                case 2: return GdFormat.F("Two pair, %s and %s", RankPlural[k0], RankPlural[k1]);
                case 1: return GdFormat.F("Pair of %s", RankPlural[k0]);
            }
            return GdFormat.F("%s high", RankWord[k0]);
        }

        /// <summary>cards.gd:198-207 eval_brute: the naive ranker (best _eval5 over every 5-card subset, cards.gd:210-257).</summary>
        public static int EvalBrute(IReadOnlyList<int> cards)
        {
            int best = -1;
            int n = cards.Count;
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                    for (int c = b + 1; c < n; c++)
                        for (int d = c + 1; d < n; d++)
                            for (int e = d + 1; e < n; e++)
                                best = Math.Max(best, Eval5(new List<int> { cards[a], cards[b], cards[c], cards[d], cards[e] }));
            return best;
        }

        /// <summary>cards.gd:210-257 _eval5: rank one 5-card hand the slow way (group, sort, compare shapes).</summary>
        static int Eval5(List<int> h)
        {
            var ranks = new List<int>();
            bool flush = true;
            foreach (int c in h)
            {
                ranks.Add(c / 4);
                if (c % 4 != h[0] % 4)
                    flush = false;
            }
            GdSort.Natural(ranks);
            ranks.Reverse();
            bool uniq = true;
            for (int i = 0; i < 4; i++)
            {
                if (ranks[i] == ranks[i + 1])
                    uniq = false;
            }
            int st = -1;
            if (uniq)
            {
                if (ranks[0] - ranks[4] == 4)
                    st = ranks[0];
                else if (ranks[0] == 12 && ranks[1] == 3 && ranks[2] == 2 && ranks[3] == 1 && ranks[4] == 0)
                    st = 3;
            }
            if (st >= 0)
                return Score(flush ? 8 : 4, new List<int> { st });
            if (flush)
                return Score(5, ranks);
            var groups = new GdDict<int, int>();
            foreach (int r in ranks)
                groups[r] = groups.Get(r, 0) + 1;
            var g = new List<List<int>>();
            foreach (var kv in groups)
                g.Add(new List<int> { kv.Value, kv.Key });
            GdSort.Custom(g, (x, y) => x[0] > y[0] || (x[0] == y[0] && x[1] > y[1]));
            var ks = new List<int>();
            foreach (var x in g)
                ks.Add(x[1]);
            var shape = new List<int>();
            foreach (var x in g)
                shape.Add(x[0]);
            int cat = 0;
            if (shape.Count == 2 && shape[0] == 4 && shape[1] == 1)
                cat = 7;
            else if (shape.Count == 2 && shape[0] == 3 && shape[1] == 2)
                cat = 6;
            else if (shape[0] == 3)
                cat = 3;
            else if (shape.Count == 3 && shape[0] == 2 && shape[1] == 2 && shape[2] == 1)
                cat = 2;
            else if (shape[0] == 2)
                cat = 1;
            return Score(cat, ks);
        }

        /// <summary>GDScript <c>head + tail.slice(0, take)</c>: head, then up to <paramref name="take"/> items of tail.</summary>
        static List<int> ConcatSlice(List<int> head, List<int> tail, int take)
        {
            var o = new List<int>(head);
            o.AddRange(tail.GetRange(0, Math.Min(take, tail.Count)));
            return o;
        }
    }
}