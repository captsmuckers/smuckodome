// Card L1-39 wheel: scripts/lobby/casino/wheel.gd rules -> port/core/Casino/WheelRules.cs,
// against golden/casino_wheel (tools/port_export/casino_wheel.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class WheelRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_wheel", "consts", item =>
        {
            var segs = new List<object>();
            for (int i = 0; i < WheelRules.SegNames.Length; i++)
                segs.Add(new object[] { WheelRules.SegNames[i], WheelRules.SegMults[i], WheelRules.SegSlots[i] });
            return new
            {
                segs,
                order = WheelRules.Order,
                friction = WheelRules.Friction,
                speed_min = WheelRules.SpeedMin,
                speed_max = WheelRules.SpeedMax,
                bet = WheelRules.Bet,
                min_bet = WheelRules.MinBet,
                max_bet = WheelRules.MaxBet,
                show = WheelRules.Show,
                last_call = WheelRules.LastCall,
                limit = WheelRules.Limit,
                slots = WheelRules.Slots(),
            };
        }, names: Renamed.Casino);

        [Test]
        public void Win() => Golden.Run("casino_wheel", "win", item =>
        {
            if (item.In.Has("kind"))
                return (object)new { legal = WheelRules.Legal(item.In.Str("kind")) };
            int seg = item.In.Int("seg");
            var pays = new List<int>();
            foreach (int a in item.In.IntList("amts"))
                pays.Add(WheelRules.WinOf(seg, a));
            return new { pays };
        });

        [Test]
        public void SegAt() => Golden.Run("casino_wheel", "seg_at", item =>
        {
            double a = item.In.Double("a");
            double stop = WheelRules.StopAngle(a, item.In.Double("w0"));
            return new { seg = WheelRules.SegAt(WheelRules.Order, a), stop, stop_seg = WheelRules.SegAt(WheelRules.Order, stop) };
        }, Tol.Exact);

        [Test]
        public void Spin() => Golden.Run("casino_wheel", "spin", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var s = WheelRules.Spin(rng, item.In.Double("angle"), WheelRules.Order, item.In.Bool("drunk"));
            return new
            {
                a0 = s.A0,
                speed = s.Speed,
                result = s.Result,
                timer = s.Timer,
                fell = s.Fell,
                state = rng.State,
                phase = "spin",
                spinner = 3,
                call_t = -1.0,
                ready = 0,
            };
        }, Tol.Exact);

        [Test]
        public void Resolve() => Golden.Run("casino_wheel", "resolve", item =>
        {
            var bets = new List<WheelBet>();
            foreach (var b in item.In.List("bets"))
                bets.Add(new WheelBet { Pid = b.Int(0), Seg = b.Int(1), Amt = b.Int(2) });
            var settles = new List<object>();
            foreach (var x in WheelRules.Resolve(bets, item.In.Int("result")))
                settles.Add(new object[] { x.Pid, x.Amt, x.Pay, x.Flag });
            return new
            {
                settles,
                angle = WheelRules.StopAngle(item.In.Double("angle"), item.In.Double("speed")),
                phase = "show",
                timer = WheelRules.Show,
                bets_left = bets.Count,
            };
        }, Tol.Exact);

        [Test]
        public void Bets() => Golden.Run("casino_wheel", "bets", item =>
        {
            var bets = new List<WheelBet>();
            foreach (var op in item.In.List("ops"))
                WheelRules.OnBet(bets, op.Int(0), op.Str(1), op.Int(2));
            var rows = new List<object>();
            foreach (var b in bets)
                rows.Add(new object[] { b.Pid, b.Seg, b.Amt });
            var mine = new List<object>();
            for (int pid = 1; pid <= 4; pid++)
                mine.Add(Pairs(WheelRules.Mine(bets, pid)));
            return new { bets = rows, totals = Pairs(WheelRules.BetTotals(bets)), mine };
        });

        [Test]
        public void Weights() => Golden.Run("casino_wheel", "weights", item =>
        {
            var w = WheelRules.LabWeights(WheelRules.Order, item.In.Int("n"));
            return new { ok = w.Ok, share = w.Share, spins = w.Spins };
        }, Tol.Exact);

        static List<object> Pairs(SmuckoDome.Core.Gd.GdDict<int, int> d)
        {
            var o = new List<object>();
            foreach (var kv in d)
                o.Add(new object[] { kv.Key, kv.Value });
            return o;
        }
    }
}
