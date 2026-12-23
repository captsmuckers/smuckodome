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
                cut_off = 60.0,   // (bar.gd:40 CUT_OFF: the port has no cut-off, the owner 2026-12-20; kept for the golden)
                toast_chips = BarRules.ToastChips,
                syms = BarRules.ScratchSyms,
                weights,
            };
        }, names: Renamed.Scratch);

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
        }, Tol.Exact, names: Renamed.Scratch);

        /// <summary>bar.gd's order golden. The port drops bar.gd's cut-off (the owner 2026-12-20: Lilith serves however drunk
        /// you get), so Godot's "cut" items are checked apart: never "cut" now, and the order goes on as if not cut off.</summary>
        [Test]
        public void Order()
        {
            int cut = 0;
            foreach (var item in Golden.Items("casino_bar", "order"))
            {
                var got = OrderItem(item);
                if (item.Out.TryGetProperty("r", out var want) && want.GetString() == "cut")
                {
                    cut++;
                    string r = (string)got.GetType().GetProperty("r")!.GetValue(got)!;
                    Assert.That(r, Is.AnyOf("", "cheat", "queued", "chips"), item.Where);
                }
                else
                    Golden.Check(item, got);
            }
            Assert.That(cut, Is.GreaterThan(0), "Godot's cut items");
        }

        static object OrderItem(GoldenItem item)
        {
            if (item.In.Has("at"))
                return (object)new { price = BarRules.RoundPrice(item.In.Int("at")) };
            int pid = item.In.Int("pid");
            var o = new BarOrders();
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
        }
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
        public void ShakenDrinksGetTheLongWork()
        {
            int grandma = System.Array.FindIndex(BarRules.Drinks, d => d.Id == "grandma");
            int moon = System.Array.FindIndex(BarRules.Drinks, d => d.Id == "moon");
            int suds = System.Array.FindIndex(BarRules.Drinks, d => d.Id == "suds");
            Assert.IsTrue(BarRules.Shaken(grandma));
            Assert.IsTrue(BarRules.Shaken(moon));
            Assert.IsFalse(BarRules.Shaken(suds));
            Assert.IsFalse(BarRules.Shaken(-1));
            // (shaken in front of the buyer: the shake is in the last leg; before the captured takes it was at the back bar)
            int bubbly = System.Array.FindIndex(BarRules.Drinks, d => d.Id == "bubbly");
            Assert.AreEqual(BarRules.ShakeTake, BarRules.ServeFinish(grandma) - BarRules.ServeFinish(bubbly), 1e-9);
            Assert.AreEqual(BarRules.ShakeTake, BarRules.ServeDown(grandma) - BarRules.ServeDown(bubbly), 1e-9);
            Assert.AreEqual(BarRules.PullTake, BarRules.ServePlan(suds, 1.0, 2.0).Work, 0.0);
            Assert.AreEqual(BarRules.ShakeWork, BarRules.ServePlan(grandma, 1.0, 2.0, false).Work, 0.0);
            Assert.AreEqual(BarRules.ServeWork("taps"), BarRules.ServePlan(suds, 1.0, 2.0, false).Work, 0.0);
        }

        [Test]
        public void ServePlanTiming()
        {
            // (2026-12-20: no 4-6 s target; a serve takes as long as her walks and work. Checked for consistency, not a cap)
            for (int i = 0; i < BarRules.Drinks.Length; i++)
                foreach (double go in new[] { 0.0, 0.4, 1.3, 3.9, 9.0 })
                    foreach (double carry in new[] { 0.0, 0.8, 2.0, 5.5, 12.0 })
                    {
                        var p = BarRules.ServePlan(i, go, carry);
                        string at = i + " " + go + " " + carry;
                        Assert.AreEqual(go, p.Go, 1e-12, at);
                        Assert.AreEqual(carry, p.Carry, 1e-12, at);
                        Assert.AreEqual(BarRules.ServeWorkFor(i), p.Work, 1e-12, at);
                        Assert.AreEqual(go + p.Work + carry + BarRules.ServeFinish(i), p.Total, 1e-9, at);
                        Assert.Greater(p.Release, p.Go + p.Work + p.Carry, at);
                        Assert.Less(p.Release, p.Total, at);
                        if (go > 0.0)
                            Assert.AreEqual(0, p.LegAt(0.0), at);
                        Assert.AreEqual(3, p.LegAt(p.Release), at);
                        Assert.AreEqual(4, p.LegAt(p.Total), at);
                        Assert.AreEqual(p.Total, BarRules.ServePlan(i, go, carry).Total, 0.0, "same in, same out (server and clients)");
                    }
            Assert.AreEqual(0.0, BarRules.ServePlan(0, -1.0, -2.0).Go);
        }

        [Test]
        public void WalkTiming()
        {
            // her walk is stride-matched: cruising, she covers ServeWalk m/s (the catwalk clip's own stride at WalkPace)
            Assert.AreEqual(1.016 * BarRules.WalkPace, BarRules.ServeWalk, 1e-12);
            Assert.AreEqual(0.0, BarRules.MoveTime(0.0));
            Assert.AreEqual(0.0, BarRules.TurnTime(2.0));
            Assert.AreEqual(BarRules.TurnSettle + BarRules.TurnPer180 * 0.5, BarRules.TurnTime(-90.0), 1e-12);
            Assert.AreEqual(BarRules.TurnTime(180.0), BarRules.TurnTime(270.0), 1e-12);
            // long walks: the start and stop clips plus cruising; a longer walk takes longer, by distance / speed
            double d = BarRules.StartD + BarRules.StopD + 1.0;
            Assert.IsTrue(BarRules.LongWalk(d));
            Assert.AreEqual(BarRules.StartT + BarRules.StopT + 1.0 / BarRules.ServeWalk, BarRules.MoveTime(d), 1e-9);
            Assert.AreEqual(1.0 / BarRules.ServeWalk, BarRules.MoveTime(d + 1.0) - BarRules.MoveTime(d), 1e-9);
            // short walks ease in and out; the trapezoid meets the triangle where the ramps meet
            double e = BarRules.WalkEase * BarRules.ServeWalk;
            Assert.AreEqual(2.0 * BarRules.WalkEase, BarRules.MoveTime(e), 1e-9);
            Assert.AreEqual(2.0 * BarRules.WalkEase, BarRules.MoveTime(e - 1e-9), 1e-6);
            // never faster than her stride on average, and always increasing
            double prev = 0.0;
            for (double x = 0.05; x < 8.0; x += 0.05)
            {
                double t = BarRules.MoveTime(x);
                Assert.Greater(t, prev, "x " + x);
                Assert.GreaterOrEqual(t, x / BarRules.ServeWalk - 1e-9, "x " + x);
                prev = t;
            }
            Assert.AreEqual(BarRules.TurnTime(90) + BarRules.MoveTime(2.0) + BarRules.TurnTime(45), BarRules.WalkTime(2.0, 90, -45), 1e-12);
        }
    }
}
