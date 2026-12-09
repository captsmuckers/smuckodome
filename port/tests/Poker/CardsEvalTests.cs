// Card L1-15a: games/poker/cards.gd names/parse/ranking -> port/core/Poker/Cards.cs, against golden/poker
// (tools/port_export/poker.gd), plus properties (eval == eval_brute, order does not matter).
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Poker;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Poker
{
    public class CardsEvalTests
    {
        [Test]
        public void Names() => Golden.Run("poker", "names", item =>
        {
            int c = item.In.Int("c");
            return new { rank = Cards.Rank(c), suit = Cards.Suit(c), @short = Cards.Short(c), @long = Cards.Long(c) };
        });

        [Test]
        public void Parse() => Golden.Run("poker", "parse", item =>
            item.In.Has("s") ? (object)Cards.Parse(item.In.Str("s")) : Cards.ParseList(item.In.Str("list")));

        [Test]
        public void Eval() => Golden.Run("poker", "eval", item =>
        {
            var cards = item.In.IntList("cards");
            int mask = item.In.Int("mask");
            int sc = Cards.Eval(cards);
            var o = new Dictionary<string, object?>
            {
                ["eval"] = sc,
                ["category"] = Cards.Category(sc),
                ["describe"] = Cards.Describe(sc),
                ["straight_top"] = Cards.StraightTop(mask),
                ["top_ranks3"] = Cards.TopRanks(mask, 3),
                ["top_ranks5"] = Cards.TopRanks(mask, 5),
            };
            if (item.Out.Has("eval_brute"))
                o["eval_brute"] = Cards.EvalBrute(cards);
            return o;
        });

        [Test]
        public void Masks() => Golden.Run("poker", "masks", item =>
        {
            int m = item.In.Int("m");
            return new object[] { Cards.StraightTop(m), Cards.TopRanks(m, 5), Cards.TopRanks(m, 2) };
        });

        [Test]
        public void EvalMatchesBruteAndIgnoresOrder()
        {
            var r = new Random(1515);
            for (int k = 0; k < 2000; k++)
            {
                var hand = Enumerable.Range(0, 52).OrderBy(_ => r.Next()).Take(r.Next(5, 8)).ToList();
                int e = Cards.Eval(hand);
                Assert.That(Cards.EvalBrute(hand), Is.EqualTo(e), "eval_brute vs eval for " + string.Join(" ", hand));
                var shuffled = hand.OrderBy(_ => r.Next()).ToList();
                Assert.That(Cards.Eval(shuffled), Is.EqualTo(e), "order must not matter");
                Assert.That(Cards.Category(e), Is.InRange(0, 8));
            }
        }
    }
}
