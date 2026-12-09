// games/blackjack/rules.gd -> port/core/Blackjack/BlackjackRules.cs, against golden/blackjack
// (tools/port_export/blackjack.gd). The worked example in port/HARNESS.md.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Blackjack
{
    public class BlackjackRulesTests
    {
        [Test]
        public void Cards() => Golden.Run("blackjack", "cards", item =>
        {
            int c = item.In.Int("c");
            return new
            {
                rank = c >= 0 ? BlackjackRules.Rank(c) : -1,
                value = c >= 0 ? BlackjackRules.Value(c) : 0,
                name = BlackjackRules.NameOf(c),
                peeks = c >= 0 && BlackjackRules.DealerPeeks(c),
            };
        });

        [Test]
        public void Hands() => Golden.Run("blackjack", "hands", item =>
        {
            var h = item.In.IntList("cards");
            var splitRows = new List<bool[]>();
            foreach (int n in new[] { 1, 3, 4 })
                splitRows.Add(new[] { BlackjackRules.CanSplit(h, n, false), BlackjackRules.CanSplit(h, n, true) });
            return new
            {
                total = BlackjackRules.Total(h),            // (int, bool) compares like the GDScript [total, soft]
                points = BlackjackRules.Points(h),
                bust = BlackjackRules.IsBust(h),
                blackjack = BlackjackRules.IsBlackjack(h),
                blackjack_split = BlackjackRules.IsBlackjack(h, true),
                describe = BlackjackRules.Describe(h),
                describe_split = BlackjackRules.Describe(h, true),
                dealer_hits = BlackjackRules.DealerHits(h),
                can_split_1_3_4 = splitRows,
                can_double = new[] { BlackjackRules.CanDouble(h, false), BlackjackRules.CanDouble(h, true) },
            };
        });

        [Test]
        public void Payout() => Golden.Run("blackjack", "payout", item =>
        {
            var mine = item.In.IntList("cards");
            var dealer = item.In.IntList("dealer");
            int bet = item.In.Int("bet");
            int cost = BlackjackRules.InsuranceCost(bet);
            return new
            {
                payout = BlackjackRules.Payout(mine, item.In.Bool("from_split"), bet, dealer, item.In.Bool("hot")),
                insurance_cost = cost,
                insurance_payout = BlackjackRules.InsurancePayout(cost, dealer),
            };
        });

        [Test]
        public void Basic() => Golden.Run("blackjack", "basic", item =>
        {
            var h = item.In.IntList("cards");
            if (item.In.Has("up"))   // a single random 3-4 card hand
                return new { move = BlackjackRules.Basic(h, item.In.Int("up"), item.In.Bool("can_double"), false) };
            // a 2-card hand against every upcard: up 0..12, then can_double [true, false], then can_split options
            var splitOptions = new List<bool>();
            foreach (var x in item.In.List("split_options"))
                splitOptions.Add(x.GetBoolean());
            var moves = new List<string>();
            for (int up = 0; up < 13; up++)
                foreach (bool dbl in new[] { true, false })
                    foreach (bool spl in splitOptions)
                        moves.Add(BlackjackRules.Basic(h, up, dbl, spl));
            return new { moves };
        });

        [Test]
        public void Shoe() => Golden.Run("blackjack", "shoe", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            int decks = item.In.Int("decks");
            var shoe = BlackjackRules.NewShoe(rng, decks);
            var needs = new List<bool>();
            foreach (int left in item.In.IntList("needs_shuffle_sizes"))
                needs.Add(BlackjackRules.NeedsShuffle(shoe.GetRange(0, System.Math.Min(left, shoe.Count)), decks));
            return new { shoe, needs_shuffle = needs, state = rng.State };
        });
    }
}
