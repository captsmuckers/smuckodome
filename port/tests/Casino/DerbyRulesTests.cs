// Card L1-39 derby: scripts/lobby/casino/derby.gd rules -> port/core/Casino/DerbyRules.cs,
// against golden/casino_derby (tools/port_export/casino_derby.gd).
using System.Collections.Generic;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class DerbyRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_derby", "consts", item => new
        {
            n = DerbyRules.N,
            names = DerbyRules.Names,
            min_bet = DerbyRules.MinBet,
            max_bet = DerbyRules.MaxBet,
            start_bet = DerbyRules.StartBet,
            cycle_bets = DerbyRules.CycleBets,
            race = DerbyRules.Race,
            show = DerbyRules.Show,
            rtp = DerbyRules.Rtp,
            rtp_max = DerbyRules.RtpMax,
            photo = DerbyRules.Photo,
            limit = DerbyRules.Limit,
        }, names: Renamed.Casino);

        [Test]
        public void Card() => Golden.Run("casino_derby", "card", item =>
        {
            if (item.In.Has("odds"))
                return (object)new { card_rtp = DerbyRules.CardRtp(item.In.IntList("odds")) };
            var rng = new GodotRng(item.In.Long("seed"));
            var c = DerbyRules.NewCard(rng);
            return new { odds = c.Odds, strength = c.Strength, card_rtp = DerbyRules.CardRtp(c.Odds), state = rng.State };
        }, Tol.Exact);

        [Test]
        public void Race() => Golden.Run("casino_derby", "race", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var c = DerbyRules.NewCard(rng);
            var picks = new List<int>();
            for (int m = 0; m < 5; m++)
                picks.Add(DerbyRules.PickWinner(rng, c.Strength));
            var race = DerbyRules.StartRace(rng, c.Strength);
            var finish = new List<double>();
            foreach (var cv in race.Curves)
                finish.Add(DerbyRules.FinishTime(cv));
            return new
            {
                picks,
                winner = race.Winner,
                curves = race.Curves,
                finish,
                first = DerbyRules.FirstHome(race.Curves),
                photo = DerbyRules.PhotoFinish(race.Curves),
                state = rng.State,
            };
        }, Tol.Exact);

        [Test]
        public void Curve() => Golden.Run("casino_derby", "curve", item =>
        {
            var c = new List<(double T, double D)>();
            foreach (var p in item.In.List("curve"))
                c.Add((p[0].GetDouble(), p[1].GetDouble()));
            var at = new List<double>();
            var resting = new List<bool>();
            foreach (double t in item.In.DoubleList("ts"))
            {
                at.Add(DerbyRules.AtTime(c, t));
                resting.Add(DerbyRules.Resting(c, t));
            }
            return new { at, resting };
        });

        [Test]
        public void Resolve() => Golden.Run("casino_derby", "resolve", item =>
        {
            if (item.In.Has("kind"))
                return (object)new { legal = DerbyRules.Legal(item.In.Str("kind")) };
            var odds = item.In.IntList("odds");
            var bets = new List<DerbyBet>();
            foreach (var op in item.In.List("ops"))
                DerbyRules.OnBet(bets, op.Int(0), op.Str(1), op.Int(2));
            var mine = new List<object>();
            for (int pid = 1; pid <= 4; pid++)
                mine.Add(Pairs(DerbyRules.Mine(bets, pid)));
            var lastPaid = new GdDict<int, int>();
            var settles = new List<object>();
            foreach (var x in DerbyRules.Resolve(bets, odds, item.In.Int("first"), lastPaid))
                settles.Add(new object[] { x.Pid, x.Amt, x.Pay, x.Flag });
            var paid = new List<int>();
            for (int pid = 1; pid <= 4; pid++)
                paid.Add(lastPaid.Get(pid, -1));
            return new { mine, settles, last_paid = Pairs(lastPaid), paid, bets_left = bets.Count, timer = DerbyRules.Show };
        });

        [Test]
        public void Lab() => Golden.Run("casino_derby", "lab", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var r = DerbyRules.LabRtp(rng, item.In.Int("races"));
            return new { rtp = r.Rtp, ok = r.Ok, state = rng.State };
        }, Tol.Exact);

        static List<object> Pairs(GdDict<int, int> d)
        {
            var o = new List<object>();
            foreach (var kv in d)
                o.Add(new object[] { kv.Key, kv.Value });
            return o;
        }
    }
}
