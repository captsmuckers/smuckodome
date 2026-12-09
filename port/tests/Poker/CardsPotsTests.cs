// Card L1-15b: games/poker/cards.gd new_deck/pots/equity -> port/core/Poker/CardsPots.cs, against golden/poker
// (tools/port_export/poker.gd; global generator seeded with seed(n)), plus properties.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Poker;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Poker
{
    public class CardsPotsTests
    {
        static GdDict<int, long> Pairs(JsonElement e)
        {
            var d = new GdDict<int, long>();
            foreach (var p in e.EnumerateArray())
                d[p[0].GetInt32()] = p[1].GetInt64();
            return d;
        }

        static List<long[]> Dump(GdDict<int, long> d) => d.Select(kv => new long[] { kv.Key, kv.Value }).ToList();

        static object DumpPots(List<Pot> pots) => pots.Select(p => new { amount = p.Amount, eligible = p.Eligible }).ToList();

        [Test]
        public void Pots() => Golden.Run("poker", "pots", item =>
        {
            var scores = Pairs(item.In.Get("scores"));
            var order = item.In.IntList("order");
            if (item.In.Has("pots"))
            {
                var given = item.In.List("pots").Select(p => new Pot { Amount = p.Long("amount"), Eligible = p.IntList("eligible") }).ToList();
                return new { won = Dump(Cards.Distribute(given, scores, order)) };
            }
            var pots = Cards.BuildPots(Pairs(item.In.Get("contrib")), new HashSet<int>(item.In.IntList("folded")));
            return new { pots = DumpPots(pots), won = Dump(Cards.Distribute(pots, scores, order)) };
        });

        [Test]
        public void NewDeck() => Golden.Run("poker", "new_deck", item =>
        {
            var rng = new GodotGlobalRandom(item.In.Long("seed"));
            var deck = Cards.NewDeck(rng);
            return new { deck, next_randi = rng.Randi() };
        });

        [Test]
        public void Equity() => Golden.Run("poker", "equity", item =>
        {
            var rng = new GodotGlobalRandom(item.In.Long("seed"));
            double eq = Cards.Equity(item.In.IntList("hole"), item.In.IntList("board"), item.In.Int("n_opp"), rng, item.In.Int("sims"));
            return new { equity = eq, next_randi = rng.Randi() };
        }, Tol.Exact);

        [Test]
        public void EquityKnown() => Golden.Run("poker", "equity_known", item =>
        {
            var rng = new GodotGlobalRandom(item.In.Long("seed"));
            var hands = item.In.List("hands").Select(h => (IReadOnlyList<int>)h.IntList()).ToList();
            var share = Cards.EquityKnown(hands, item.In.IntList("board"), rng, item.In.Int("sims"));
            return new { share, next_randi = rng.Randi() };
        });

        // Properties: a deck is a permutation of 0..51; chips are conserved; equity in [0, 1]; shares sum to 1.
        [Test]
        public void Properties()
        {
            var r = new Random(4242);
            for (int k = 0; k < 50; k++)
            {
                var deck = Cards.NewDeck(new GodotGlobalRandom(r.Next()));
                Assert.That(deck.OrderBy(x => x).ToList(), Is.EqualTo(Enumerable.Range(0, 52).ToList()), "deck is a permutation");
            }
            for (int k = 0; k < 500; k++)
            {
                var contrib = new GdDict<int, long>();
                var folded = new HashSet<int>();
                for (int i = 0; i < r.Next(1, 9); i++)
                {
                    int seat = r.Next(0, 10);
                    contrib[seat] = r.Next(0, 3000);
                    if (r.Next(4) == 0)
                        folded.Add(seat);
                }
                var pots = Cards.BuildPots(contrib, folded);
                Assert.That(pots.Sum(p => p.Amount), Is.EqualTo(contrib.Sum(kv => kv.Value)), "pots hold every chip");
                var scores = new GdDict<int, long>();
                foreach (var kv in contrib)
                    if (!folded.Contains(kv.Key))
                        scores[kv.Key] = r.Next(0, 5);
                var won = Cards.Distribute(pots, scores, Enumerable.Range(0, 10).ToList());
                long paid = pots.Where(p => p.Eligible.Count > 0).Sum(p => p.Amount);
                Assert.That(won.Sum(kv => kv.Value), Is.EqualTo(paid), "every pot with someone eligible is paid out exactly");
            }
            for (int k = 0; k < 30; k++)
            {
                var cards = Enumerable.Range(0, 52).OrderBy(_ => r.Next()).Take(9).ToList();
                double eq = Cards.Equity(cards.Take(2).ToList(), cards.Skip(2).Take(r.Next(0, 2) * 3).ToList(), r.Next(1, 4), new GodotGlobalRandom(k), 30);
                Assert.That(eq, Is.InRange(0.0, 1.0));
                var hands = new List<IReadOnlyList<int>> { cards.Take(2).ToList(), cards.Skip(2).Take(2).ToList(), cards.Skip(4).Take(2).ToList() };
                var share = Cards.EquityKnown(hands, cards.Skip(6).Take(3).ToList(), new GodotGlobalRandom(k));
                Assert.That(share.Sum(), Is.EqualTo(1.0).Within(1e-9), "shares sum to 1");
            }
        }
    }
}
