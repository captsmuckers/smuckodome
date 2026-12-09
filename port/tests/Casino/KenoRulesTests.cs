// Card L1-39 keno: scripts/lobby/casino/keno.gd rules (+ wing_machine.gd pay helpers) -> port/core/Casino/KenoRules.cs,
// against golden/casino_keno (tools/port_export/casino_keno.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class KenoRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_keno", "consts", item => new
        {
            n = KenoRules.N,
            draw = KenoRules.Draw,
            max_picks = KenoRules.MaxPicks,
            ball_t = KenoRules.BallT,
            draw_t = KenoRules.DrawT,
            pays = KenoRules.Pays,
        });

        [Test]
        public void PayMult() => Golden.Run("casino_keno", "pay_mult", item =>
        {
            int k = item.In.Int("k");
            var mults = new List<double>();
            for (int h = item.In.Int("h0"); h <= item.In.Int("h1"); h++)
                mults.Add(KenoRules.PayMult(k, h));
            return new { mults };
        });

        [Test]
        public void Hits() => Golden.Run("casino_keno", "hits", item =>
            new { hits = KenoRules.Hits(item.In.IntList("p"), item.In.IntList("d")) });

        [Test]
        public void Draw() => Golden.Run("casino_keno", "draw", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var draws = new List<List<int>>();
            for (int i = 0; i < item.In.Int("n"); i++)
                draws.Add(KenoRules.RollDraw(rng));
            return new { draws, state = rng.State };
        });

        [Test]
        public void Exact() => Golden.Run("casino_keno", "exact", item =>
        {
            if (!item.In.Has("n"))
            {
                var rows = new List<object>();
                foreach (var kv in KenoRules.LabExact())
                    rows.Add(new object[] { kv.Key, kv.Value });
                return (object)new { exact = rows };
            }
            int n = item.In.Int("n");
            var choose = new List<double>();
            for (int k = item.In.Int("k0"); k <= item.In.Int("k1"); k++)
                choose.Add(KenoRules.Choose(n, k));
            return new { choose };
        }, Tol.Exact);

        [Test]
        public void Rtp() => Golden.Run("casino_keno", "rtp", item =>
        {
            var r = KenoRules.LabRtp(item.In.Int("n"), item.In.Long("seed"));
            return new { rounds = r.Rounds, rtp = r.Rtp, hit_rate = r.HitRate };
        }, Tol.Exact);

        [Test]
        public void Pay() => Golden.Run("casino_keno", "pay", item =>
        {
            double m = item.In.Double("m");
            var pays = new List<long>();
            foreach (int bet in item.In.IntList("bets"))
                pays.Add(KenoRules.PayOf(bet, m));
            var cash = new List<long>();
            foreach (int bet in item.In.IntList("cash_bets"))
                cash.Add(KenoRules.CashOutPay(bet, m));
            return new { snapped = KenoRules.SnappedMult(m), pays, cash, mult_s = KenoRules.MultS(m) };
        }, Tol.Exact);

        [Test]
        public void Picks() => Golden.Run("casino_keno", "picks", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var picks = new List<int>();
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                string bid = op.Str(0);
                bool ok = KenoRules.Can(picks, bid, op[1].GetBoolean());
                if (ok && bid != "play")
                    KenoRules.Act(picks, bid, rng);
                steps.Add(new object[] { ok, new List<int>(picks) });
            }
            return new { steps, state = rng.State };
        });
    }
}
