// Card L1-39 hilo: scripts/lobby/casino/hilo.gd rules (+ wing_machine.gd snapped_mult/pay_of/mult_s)
// -> port/core/Casino/HiloRules.cs, against golden/casino_hilo (tools/port_export/casino_hilo.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class HiloRulesTests
    {
        [Test]
        public void Math() => Golden.Run("casino_hilo", "math", item =>
        {
            if (item.In.Has("c"))
                return (object)new { rank = HiloRules.Rank(item.In.Int("c")) };
            int r = item.In.Int("r");
            bool hi = item.In.Bool("hi");
            var nm = new List<double>();
            foreach (double p in item.In.DoubleList("prods"))
                nm.Add(HiloRules.NextMult(p, r, hi));
            return new { factor = HiloRules.Factor(r, hi), chance = HiloRules.Chance(r, hi), next_mult = nm };
        });

        [Test]
        public void Pay() => Golden.Run("casino_hilo", "pay", item =>
        {
            int bet = item.In.Int("bet");
            double m = item.In.Double("mult");
            return new { snapped = HiloRules.SnappedMult(m), pay = HiloRules.PayOf(bet, m), mult_s = HiloRules.MultS(m) };
        });

        [Test]
        public void Rounds() => Golden.Run("casino_hilo", "rounds", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var rnd = (HiloRound?)HiloRules.Begin(item.In.Int("pid"), item.In.Int("bet"), rng);
            var steps = new List<object> { Snap(rnd, null, "bet", rng) };
            foreach (string bid in item.In.StrList("plan"))
            {
                HiloSettle? settled = null;
                if (HiloRules.Can(rnd, bid))
                {
                    if (bid == "cash")
                        settled = HiloRules.CashOut(rnd!);
                    else if (bid == "hi" || bid == "lo")
                        settled = HiloRules.Guess(rnd!, bid == "hi", rng);
                    if (settled != null)
                        rnd = null;
                }
                steps.Add(Snap(rnd, settled, bid, rng));
            }
            return new { steps };
        });

        static object Snap(HiloRound? r, HiloSettle? s, string bid, GodotRng rng)
        {
            object? round = r == null ? null : new { bet = r.Bet, mult = r.Mult, step = r.Step, card = r.Card, prod = r.Prod, hist = new List<int>(r.Hist), last = r.Last };
            object? settled = s == null ? null : new { tid = "hilo", pid = s.Pid, bet = s.Bet, pay = s.Pay, solo = true };
            var can = new[] { HiloRules.Can(r, "play"), HiloRules.Can(r, "hi"), HiloRules.Can(r, "lo"), HiloRules.Can(r, "cash") };
            return new { bid, can, rnd = round, settled, state = rng.State };
        }

        [Test]
        public void LabRtp() => Golden.Run("casino_hilo", "lab_rtp", item =>
        {
            var o = HiloRules.LabRtp(item.In.Int("n"), item.In.Long("seed"));
            return new { rounds = o.Rounds, rtp = o.Rtp, cashed = o.Cashed };
        });
    }
}
