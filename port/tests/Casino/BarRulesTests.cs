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
    }
}
