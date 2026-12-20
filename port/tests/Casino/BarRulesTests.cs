// Card L1-39 bar: scripts/lobby/casino/bar.gd rules -> port/core/Casino/BarRules.cs,
// against golden/casino_bar (tools/port_export/casino_bar.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BarRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_bar", "consts", item =>
        {
            var drinks = new List<object>();
            foreach (var d in BarRules.Drinks)
                drinks.Add(new object[] { d.Id, d.Name, d.Price, d.Buzz, d.Sober, d.Over, d.Card, d.Cure });
            var levels = new List<object>();
            for (int i = 0; i < BarRules.LevelNames.Length; i++)
                levels.Add(new object[] { BarRules.LevelNames[i], BarRules.LevelFrom[i] });
            var weights = new List<object>();
            for (int i = 0; i < BarRules.ScratchSyms.Length; i++)
                weights.Add(new object[] { BarRules.ScratchSyms[i], BarRules.ScratchWeights[i], BarRules.ScratchPay[i] });
            return new
            {
                drinks,
                levels,
                decay = BarRules.Decay,
                scratch = BarRules.Scratch,
                sips = BarRules.Sips,
                nap = BarRules.Nap,
                wake_at = BarRules.WakeAt,
                cut_off = BarRules.CutOff,
                toast_chips = BarRules.ToastChips,
                syms = BarRules.ScratchSyms,
                weights,
            };
        });

        [Test]
        public void Buzz() => Golden.Run("casino_bar", "buzz", item =>
        {
            if (item.In.Has("b"))
                return (object)new { level = BarRules.LevelFor(item.In.Double("b")) };
            double b = item.In.Bool("has") ? item.In.Double("b0") : 0.0;
            bool asleep = item.In.Bool("asleep"), jit = item.In.Bool("jitters");
            string voice = BarRules.VoiceFx(b, asleep, jit);
            int level = BarRules.LevelOf(b, asleep);
            double after = BarRules.AddBuzz(b, item.In.Double("n"), asleep);
            return new { voice, level, buzz = after, level_after = BarRules.LevelOf(after, asleep), voice_after = BarRules.VoiceFx(after, asleep, jit) };
        });

        [Test]
        public void Ids() => Golden.Run("casino_bar", "ids", item => new { drink = BarRules.DrinkOf(item.In.Str("bid")) });

        [Test]
        public void Scratch() => Golden.Run("casino_bar", "scratch", item =>
        {
            if (!item.In.Has("seed"))
                return (object)new { scratch_rtp = BarRules.ScratchRtp(), win_chance = BarRules.WinChance() };
            var rng = new GodotRng(item.In.Long("seed"));
            if (item.Out.Has("picks"))
            {
                var picks = new List<string>();
                for (int m = 0; m < 50; m++)
                    picks.Add(BarRules.PickWin(rng));
                var sims = new List<long>();
                for (int m = 0; m < 100; m++)
                    sims.Add(BarRules.ScratchSim(rng));
                return new { picks, sims, state = rng.State };
            }
            var syms = BarRules.CardSyms(rng);
            int price = BarRules.Drinks[BarRules.Scratch].Price;
            var texts = new List<string>();
            for (int shown = 1; shown <= 3; shown++)
                texts.Add(BarRules.CardText(syms, shown));
            return new { syms, price, win = BarRules.CardPay(syms, price), texts, state = rng.State };
        }, Tol.Exact);

        [Test]
        public void Order() => Golden.Run("casino_bar", "order", item =>
        {
            if (item.In.Has("at"))
                return (object)new { price = BarRules.RoundPrice(item.In.Int("at")) };
            int pid = item.In.Int("pid");
            var o = new BarOrders();
            if (item.In.Bool("cut"))
                o.Cut[pid] = 30.0;
            if (item.In.Bool("cheat"))
                o.Cheats[pid] = true;
            foreach (var q in item.In.List("queue"))
                o.Queue.Add((q.Int(0), q.Int(1)));
            int tab0 = item.In.Int("tab");
            if (tab0 > 0)
                o.Tab[pid] = tab0;
            long? night = item.In.Bool("night") ? 2L : (long?)null;
            string r = BarRules.Order(o, pid, item.In.Int("i"), item.In.Bool("shout"), item.In.Long("chips"), out long spent, ref night);
            var queue = new List<object>();
            foreach (var q in o.Queue)
                queue.Add(new[] { q.Pid, q.Drink });
            var sp = new List<object>();
            if (spent > 0)
                sp.Add(new object[] { pid, spent });
            return new { r, queue, tab = o.Tab.Get(pid, 0), spent = sp, night_drinks = night ?? 2L };
        });
        [Test]
        public void ServeStations()
        {
            var want = new Dictionary<string, string>
            {
                ["suds"] = "taps", ["pacifico"] = "shelf", ["bubbly"] = "shelf", ["swamp"] = "taps", ["hot"] = "shelf", ["moon"] = "shelf",
                ["grandma"] = "shelf", ["water"] = "glasses", ["coffee"] = "glasses", ["pickle"] = "shelf", ["scratch"] = "register",
            };
            for (int i = 0; i < BarRules.Drinks.Length; i++)
                Assert.AreEqual(want[BarRules.Drinks[i].Id], BarRules.ServeStation(i), BarRules.Drinks[i].Id);
            Assert.AreEqual("", BarRules.ServeStation(-1));
            Assert.AreEqual("", BarRules.ServeStation(BarRules.Drinks.Length));
        }

        [Test]
        public void ServePlanTiming()
        {
            // every drink, every walk: 4..6 s in all, legs in order, the drink leaves her hand inside the slide
            for (int i = 0; i < BarRules.Drinks.Length; i++)
                foreach (double go in new[] { 0.0, 0.3, 1.0, 2.5, 6.0, 12.0 })
                    foreach (double carry in new[] { 0.0, 0.5, 2.0, 5.5, 9.0, 20.0 })
                    {
                        var p = BarRules.ServePlan(i, go, carry);
                        string at = i + " " + go + " " + carry;
                        Assert.GreaterOrEqual(p.Total, BarRules.ServeMin - 1e-9, at);
                        Assert.LessOrEqual(p.Total, BarRules.ServeMax + 1e-9, at);
                        Assert.GreaterOrEqual(p.Go, BarRules.ServeTurn - 1e-9, at);
                        Assert.GreaterOrEqual(p.Carry, BarRules.ServeTurn - 1e-9, at);
                        Assert.GreaterOrEqual(p.Work, BarRules.ServeWork(BarRules.ServeStation(i)) - 1e-9, at);
                        Assert.Greater(p.Release, p.Go + p.Work + p.Carry, at);
                        Assert.Less(p.Release, p.Total, at);
                        Assert.AreEqual(0, p.LegAt(0.0), at);
                        Assert.AreEqual(1, p.LegAt(p.Go + 1e-6), at);
                        Assert.AreEqual(3, p.LegAt(p.Release), at);
                        Assert.AreEqual(4, p.LegAt(p.Total), at);
                    }
            // a short walk is padded at the station (exactly the minimum); a long one hurries (exactly the maximum)
            var shortP = BarRules.ServePlan(0, 0.5, 0.5);
            Assert.AreEqual(BarRules.ServeMin, shortP.Total, 1e-9);
            Assert.Greater(shortP.Work, BarRules.ServeWork("taps"));
            var longP = BarRules.ServePlan(4, 6.0, 8.0);
            Assert.AreEqual(BarRules.ServeMax, longP.Total, 1e-9);
            Assert.AreEqual(BarRules.ServeWork("shelf"), longP.Work, 1e-9);
            Assert.Less(longP.Carry * BarRules.ServeWalk, 8.0);
            // in between: walking speed, as planned
            var mid = BarRules.ServePlan(0, 1.6, 3.2);
            Assert.AreEqual(1.0, mid.Go, 1e-9);
            Assert.AreEqual(2.0, mid.Carry, 1e-9);
            Assert.AreEqual(1.0 + 1.6 + 2.0 + BarRules.ServeSlide, mid.Total, 1e-9);
        }
    }
}
