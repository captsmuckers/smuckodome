// Card L1-39 roulette: scripts/lobby/casino/roulette.gd rules -> port/core/Casino/RouletteRules.cs,
// against golden/casino_roulette (tools/port_export/casino_roulette.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class RouletteRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_roulette", "consts", item =>
        {
            var outside = new List<object>();
            foreach (var o in RouletteRules.Outside)
                outside.Add(new[] { o[0], o[1] });
            return new
            {
                n = RouletteRules.N,
                order = RouletteRules.Order,
                reds = RouletteRules.Reds,
                min_bet = RouletteRules.MinBet,
                max_bet = RouletteRules.MaxBet,
                start_bet = RouletteRules.StartBet,
                bet_time = RouletteRules.BetTime,
                hurry = RouletteRules.Hurry,
                spin_time = RouletteRules.SpinTime,
                show_time = RouletteRules.ShowTime,
                outside,
            };
        });

        [Test]
        public void Payout() => Golden.Run("casino_roulette", "payout", item =>
        {
            string sq = item.In.Str("sq");
            int n = item.In.Int("n");
            var pays = new List<int>();
            foreach (int a in item.In.IntList("amts"))
                pays.Add(RouletteRules.Payout(sq, n, a));
            return new { pays, pay_ra = RouletteRules.Payout(sq, n, item.In.Int("ra")), red = RouletteRules.IsRed(n) };
        });

        [Test]
        public void Squares() => Golden.Run("casino_roulette", "squares", item =>
        {
            if (item.In.Has("code"))
                return (object)new { square_of = RouletteRules.SquareOf(item.In.Int("code")) };
            string sq = item.In.Str("sq");
            return new { is_square = RouletteRules.IsSquare(sq), label = RouletteRules.LabelOf(sq) };
        });

        [Test]
        public void Pick() => Golden.Run("casino_roulette", "pick", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var picks = new List<int>();
            for (int i = 0; i < 200; i++)
                picks.Add(RouletteRules.PickPocket(rng));
            return new { picks, state = rng.State };
        });

        [Test]
        public void Bets() => Golden.Run("casino_roulette", "bets", item =>
        {
            var bets = new List<RouletteBet>();
            double timer = item.In.Double("timer");
            foreach (var op in item.In.List("ops"))
                timer = RouletteRules.OnBet(bets, op.Int(0), op.Str(1), op.Int(2), timer);
            var escrow = new GdDict<int, int>();
            foreach (var e in item.In.List("escrow"))
                escrow[e.Int(0)] = e.Int(1);
            var ready = new HashSet<int>(item.In.IntList("ready"));
            return new
            {
                bets = Rows(bets),
                timer,
                packed = RouletteRules.PackedBets(bets),
                all_ready = RouletteRules.AllReady(escrow, ready),
            };
        });

        [Test]
        public void Resolve() => Golden.Run("casino_roulette", "resolve", item =>
        {
            var bets = new List<RouletteBet>();
            foreach (var b in item.In.List("bets"))
                bets.Add(new RouletteBet { Pid = b.Int(0), Sq = b.Str(1), Amt = b.Int(2) });
            var last = item.In.IntList("last");
            var settles = new List<object>();
            foreach (var s in RouletteRules.Resolve(bets, item.In.Int("pocket"), last))
                settles.Add(new object[] { s.Pid, s.Amt, s.Pay, s.Flag });
            return new { settles, last, phase = "show", timer = RouletteRules.ShowTime, bets_left = bets.Count };
        });

        static List<object> Rows(List<RouletteBet> bets)
        {
            var o = new List<object>();
            foreach (var b in bets)
                o.Add(new object[] { b.Pid, b.Sq, b.Amt });
            return o;
        }
    }
}
