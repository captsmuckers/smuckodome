using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Poker
{
    /// <summary>cards.gd:263 one pot: {"amount": int, "eligible": [seats]} (eligible sorted ascending).</summary>
    public sealed class Pot
    {
        public long Amount;
        public List<int> Eligible = new List<int>();
    }

    /// <summary>Card L1-15b: games/poker/cards.gd new_deck (:71-76), pots (:260-324), bot equity (:327-413).
    /// The GDScript draws from the GLOBAL generator (Array.shuffle, randi()): pass a <see cref="GodotGlobalRandom"/>.</summary>
    public static partial class Cards
    {
        /// <summary>cards.gd:71-76 new_deck: 0..51, then Array.shuffle() (global: rng.Shuffle).</summary>
        public static List<int> NewDeck(GodotGlobalRandom rng)
        {
            var d = new List<int>();
            for (int c = 0; c < 52; c++)
                d.Add(c);
            rng.Shuffle(d);
            return d;
        }

        /// <summary>cards.gd:266-295 build_pots: main pot + side pots. contrib: seat -&gt; chips put in (iteration order
        /// matters); folded: seats that folded (only looked up).</summary>
        public static List<Pot> BuildPots(GdDict<int, long> contrib, ICollection<int> folded)
        {
            var levels = new List<long>();
            foreach (var kv in contrib)
            {
                long v = kv.Value;
                if (v > 0 && !levels.Contains(v))
                    levels.Add(v);
            }
            GdSort.Natural(levels);
            var pots = new List<Pot>();
            long prev = 0;
            foreach (long lv in levels)
            {
                long amt = 0;
                var elig = new List<int>();
                foreach (var kv in contrib)
                {
                    long v = kv.Value;
                    amt += GdMath.ClampI(v - prev, 0, lv - prev);
                    if (v >= lv && !folded.Contains(kv.Key))
                        elig.Add(kv.Key);
                }
                GdSort.Natural(elig);
                if (amt > 0)
                {
                    if (elig.Count == 0)
                    {
                        if (pots.Count == 0)
                            pots.Add(new Pot { Amount = amt, Eligible = new List<int>() });
                        else
                            pots[pots.Count - 1].Amount += amt;
                    }
                    else if (pots.Count > 0 && SameList(pots[pots.Count - 1].Eligible, elig))
                    {
                        pots[pots.Count - 1].Amount += amt;
                    }
                    else
                    {
                        pots.Add(new Pot { Amount = amt, Eligible = elig });
                    }
                }
                prev = lv;
            }
            return pots;
        }

        /// <summary>cards.gd:300-324 distribute: seat -&gt; chips won (in the order winners are paid). scores: seat -&gt; hand
        /// score (live hands only); order: seats from the dealer's left (decides the odd chip; a seat not in it finds -1).</summary>
        public static GdDict<int, long> Distribute(IReadOnlyList<Pot> pots, GdDict<int, long> scores, IReadOnlyList<int> order)
        {
            var won = new GdDict<int, long>();
            foreach (Pot pot in pots)
            {
                var elig = new List<int>();
                foreach (int k in pot.Eligible)
                {
                    if (scores.Has(k))
                        elig.Add(k);
                }
                if (elig.Count == 0)
                    elig = new List<int>(pot.Eligible);   // (can't happen in a real hand: give it back)
                if (elig.Count == 0)
                    continue;
                long best = -1;
                foreach (int k in elig)
                    best = Math.Max(best, scores.Get(k, 0));
                var winners = new List<int>();
                foreach (int k in elig)
                {
                    if (scores.Get(k, 0) == best)
                        winners.Add(k);
                }
                GdSort.Custom(winners, (a, b) => Find(order, a) < Find(order, b));
                long share = pot.Amount / winners.Count;
                long rem = pot.Amount % winners.Count;
                for (int i = 0; i < winners.Count; i++)
                {
                    int k = winners[i];
                    won[k] = won.Get(k, 0) + share + (i < rem ? 1 : 0);
                }
            }
            return won;
        }

        /// <summary>cards.gd:330-357 equity: chance to win (ties count half) against nOpp random hands, by simulation
        /// (global randi() % n partial shuffle).</summary>
        public static double Equity(IReadOnlyList<int> hole, IReadOnlyList<int> board, int nOpp, GodotGlobalRandom rng, int sims = 160)
        {
            var known = new HashSet<int>();
            foreach (int c in hole)
                known.Add(c);
            foreach (int c in board)
                known.Add(c);
            var rest = new List<int>();
            for (int c = 0; c < 52; c++)
            {
                if (!known.Contains(c))
                    rest.Add(c);
            }
            int need = 5 - board.Count;
            double score = 0.0;
            for (int i = 0; i < sims; i++)
            {
                // partial shuffle: draw what we need from the front (rest keeps the previous order between sims)
                int take = need + nOpp * 2;
                for (int j = 0; j < take; j++)
                {
                    int r = j + (int)(rng.Randi() % (uint)(rest.Count - j));
                    int tmp = rest[j];
                    rest[j] = rest[r];
                    rest[r] = tmp;
                }
                var b = new List<int>(board);
                b.AddRange(rest.GetRange(0, need));
                var mine = new List<int>(hole);
                mine.AddRange(b);
                int mineScore = Eval(mine);
                int bestOpp = -1;
                for (int o = 0; o < nOpp; o++)
                {
                    var opp = new List<int> { rest[need + o * 2], rest[need + o * 2 + 1] };
                    opp.AddRange(b);
                    bestOpp = Math.Max(bestOpp, Eval(opp));
                }
                if (mineScore > bestOpp)
                    score += 1.0;
                else if (mineScore == bestOpp)
                    score += 0.5;
            }
            return score / sims;
        }

        /// <summary>cards.gd:362-413 equity_known: each face-up hand's share of the pot (exact when 0-2 board cards are
        /// left to come, else sims random run-outs with global randi() %).</summary>
        public static List<double> EquityKnown(IReadOnlyList<IReadOnlyList<int>> hands, IReadOnlyList<int> board, GodotGlobalRandom rng, int sims = 300)
        {
            var known = new HashSet<int>();
            foreach (var h in hands)
            {
                foreach (int c in h)
                    known.Add(c);
            }
            foreach (int c in board)
                known.Add(c);
            var rest = new List<int>();
            for (int c = 0; c < 52; c++)
            {
                if (!known.Contains(c))
                    rest.Add(c);
            }
            int need = 5 - board.Count;
            var share = new List<double>();
            for (int i = 0; i < hands.Count; i++)
                share.Add(0.0);   // resize + fill(0.0)
            var runs = new List<List<int>>();
            if (need == 0)
            {
                runs.Add(new List<int>());
            }
            else if (need == 1)
            {
                foreach (int a in rest)
                    runs.Add(new List<int> { a });
            }
            else if (need == 2)
            {
                for (int i = 0; i < rest.Count; i++)
                {
                    for (int j = i + 1; j < rest.Count; j++)
                        runs.Add(new List<int> { rest[i], rest[j] });
                }
            }
            else
            {
                for (int k = 0; k < sims; k++)
                {
                    var r = new List<int>(rest);
                    var pick = new List<int>();
                    for (int j = 0; j < need; j++)
                    {
                        int x = (int)(rng.Randi() % (uint)r.Count);
                        pick.Add(r[x]);
                        r.RemoveAt(x);
                    }
                    runs.Add(pick);
                }
            }
            foreach (var run in runs)
            {
                var b = new List<int>(board);
                b.AddRange(run);
                int best = -1;
                var sc = new List<int>();
                foreach (var h in hands)
                {
                    var all = new List<int>(h);
                    all.AddRange(b);
                    int v = Eval(all);
                    sc.Add(v);
                    best = Math.Max(best, v);
                }
                int n = 0;
                foreach (int v in sc)
                {
                    if (v == best)
                        n += 1;
                }
                for (int i = 0; i < hands.Count; i++)
                {
                    if (sc[i] == best)
                        share[i] += 1.0 / n;
                }
            }
            for (int i = 0; i < share.Count; i++)
                share[i] = share[i] / Math.Max(runs.Count, 1.0);
            return share;
        }

        /// <summary>GDScript <c>a == b</c> on two Arrays: same size, same items in order.</summary>
        static bool SameList(List<int> a, List<int> b)
        {
            if (a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i])
                    return false;
            }
            return true;
        }

        /// <summary>GDScript <c>arr.find(x)</c>: index of the first match, -1 when missing.</summary>
        static int Find(IReadOnlyList<int> list, int value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == value)
                    return i;
            }
            return -1;
        }
    }
}