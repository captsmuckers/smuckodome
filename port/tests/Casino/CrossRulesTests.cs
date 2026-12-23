// Card L1-39 cross: scripts/lobby/casino/cross.gd rules (+ the wing_machine.gd round plumbing) ->
// port/core/Casino/CrossRules.cs, against golden/casino_cross (tools/port_export/casino_cross.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class CrossRulesTests
    {
        [Test]
        public void Mult() => Golden.Run("casino_cross", "mult", item =>
        {
            double mk = CrossRules.MultAt(item.In.Int("k"));
            var pays = new List<long>();
            foreach (int bet in new[] { 10, 25, 33, 50, 77, 100 })
                pays.Add(CrossRules.PayOf(bet, mk));
            return new { mult = mk, s = CrossRules.MultS(mk), pays };
        }, Tol.Exact);

        [Test]
        public void Rtp() => Golden.Run("casino_cross", "rtp", item =>
        {
            int n = item.In.Int("n");
            if (n == 0)
                return (object)new { skip = true };
            var r = CrossRules.LabRtp(n, item.In.Long("seed"));
            return new { rounds = r.Rounds, rtp = r.Rtp, made_it = r.MadeIt };
        }, Tol.Exact);

        [Test]
        public void Rounds() => Golden.Run("casino_cross", "rounds", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var force = new List<bool>();
            var st = new CrossStats();
            int pid = item.In.Int("pid");
            long chips = item.In.Long("chips");
            var settled = new List<object>();
            var calls = new List<string>();
            var lg = new List<object> { new { cans = Cans(null) } };
            CrossRound? rnd = CrossRules.OnBet(st, pid, item.In.Int("bet"));
            foreach (string bid in item.In.StrList("presses"))
            {
                CrossSettle? s = null;
                if (bid == "step" && rnd != null)
                    s = CrossRules.Step(rnd, rng, force, st, chips);
                else if (bid == "cash" && rnd != null)
                    s = CrossRules.CashOut(rnd, st);
                if (s != null)
                {
                    settled.Add(new object[] { "cross", s.Pid, s.Bet, s.Pay, true });
                    if (s.Pity)
                        calls.Add("pity " + s.Pid);
                    rnd = null;
                }
                lg.Add(new { bid, cans = Cans(rnd), rnd = Rnd(rnd), view = CrossRules.View(rnd), st = St(st) });
            }
            return new { lg, settled, calls, rng_state = rng.State };
        }, Tol.Exact);

        [Test]
        public void Force() => Golden.Run("casino_cross", "force", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var force = new List<bool>();
            foreach (var f in item.In.List("force"))
                force.Add(f.GetBoolean());
            var st = new CrossStats();
            var settled = new List<object>();
            var lg = new List<object>();
            CrossRound? rnd = CrossRules.OnBet(st, item.In.Int("pid"), item.In.Int("bet"));
            while (rnd != null)
            {
                var s = CrossRules.Step(rnd, rng, force, st, 500);
                if (s != null)
                {
                    settled.Add(new object[] { "cross", s.Pid, s.Bet, s.Pay, true });
                    rnd = null;
                }
                lg.Add(new { rnd = Rnd(rnd), view = CrossRules.View(rnd) });
            }
            return new { lg, settled, force_left = force, rng_state = rng.State };
        }, Tol.Exact);

        [Test]
        public void Consts() => Golden.Run("casino_cross", "consts", item => new
        {
            lanes = CrossRules.Lanes,
            edge = CrossRules.Edge,
            bonk = CrossRules.Bonk,
            id = "cross",
            title = "JAYWALK",
            yaw = 180.0,
            steps = new int[0],
            bet_min = CrossRules.MinBet,
            bet_max = CrossRules.MaxBet,
            limit = CrossRules.MaxBet,
        }, names: Renamed.Casino);

        static bool[] Cans(CrossRound? r) =>
            new[] { CrossRules.Can(r, "play"), CrossRules.Can(r, "step"), CrossRules.Can(r, "cash"), CrossRules.Can(r, "x") };

        static object Rnd(CrossRound? r)
        {
            var d = new Dictionary<string, object>();
            if (r == null)
                return d;
            d["pid"] = r.Pid;
            d["bet"] = r.Bet;
            d["mult"] = r.Mult;
            d["step"] = r.Step;
            if (r.Bonk >= 0)
                d["bonk"] = r.Bonk;
            return d;
        }

        static object St(CrossStats s) => new { rounds = s.Rounds, bet = s.Bet, paid = s.Paid, cashouts = s.Cashouts, busts = s.Busts };
    }
}
