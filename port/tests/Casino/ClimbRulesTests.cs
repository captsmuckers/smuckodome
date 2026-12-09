// Card L1-39 climb: scripts/lobby/casino/climb.gd rules (+ wing_machine.gd pay helpers) -> port/core/Casino/ClimbRules.cs,
// against golden/casino_climb (tools/port_export/casino_climb.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class ClimbRulesTests
    {
        [Test]
        public void Math() => Golden.Run("casino_climb", "math", item =>
        {
            if (!item.In.Has("d"))
                return (object)new { rows = ClimbRules.Rows, edge = ClimbRules.Edge };
            int d = item.In.Int("d");
            var mults = new List<double>();
            for (int r = item.In.Int("rows0"); r <= item.In.Int("rows1"); r++)
                mults.Add(ClimbRules.MultAt(d, r));
            var pays = new List<object>();
            for (int r = 0; r <= ClimbRules.Rows; r++)
            {
                double m = ClimbRules.MultAt(d, r);
                pays.Add(new object[] { ClimbRules.SnappedMult(m), ClimbRules.PayOf(10, m), ClimbRules.PayOf(25, m), ClimbRules.PayOf(99, m), ClimbRules.PayOf(100, m), ClimbRules.MultS(m) });
            }
            return new { name = ClimbRules.DiffNames[d], boards = ClimbRules.Boards(d), rotten = ClimbRules.DiffRotten[d], safe_p = ClimbRules.SafeP(d), mults, pays };
        }, Tol.Exact);

        [Test]
        public void Rot() => Golden.Run("casino_climb", "rot", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var rots = new List<List<List<int>>>();
            for (int i = 0; i < item.In.Int("n"); i++)
                rots.Add(ClimbRules.RollRot(rng, item.In.Int("d")));
            return new { rots, state = rng.State };
        });

        [Test]
        public void Lab() => Golden.Run("casino_climb", "lab", item =>
        {
            var r = ClimbRules.LabRtp(item.In.Int("n"), item.In.Long("seed"));
            return new { rounds = r.Rounds, rtp = r.Rtp, tops = r.Tops };
        }, Tol.Exact);

        [Test]
        public void Rounds() => Golden.Run("casino_climb", "rounds", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            int pid = item.In.Int("pid");
            var plan = item.In.StrList("plan");
            int diff = 0;
            ClimbRound? rnd = null;
            var steps = new List<object>();
            if (ClimbRules.Can(rnd, plan[0]))
                diff = ClimbRules.DiffOf(plan[0]);
            steps.Add(Snap(rnd, diff, pid, null, rng));
            rnd = ClimbRules.Begin(pid, item.In.Int("bet"), diff, rng);
            steps.Add(Snap(rnd, diff, pid, null, rng));
            for (int k = 1; k < plan.Count; k++)
            {
                string bid = plan[k];
                ClimbSettle? settled = null;
                if (ClimbRules.Can(rnd, bid))
                {
                    if (bid == "cash")
                        settled = ClimbRules.CashOut(rnd!);
                    else if (bid.StartsWith("b"))
                        settled = ClimbRules.Step(rnd!, (int)SmuckoDome.Core.Gd.GdVar.Int(bid.Substring(1)));
                    else if (bid.StartsWith("d"))
                        diff = ClimbRules.DiffOf(bid);
                    if (settled != null)
                        rnd = null;
                }
                steps.Add(Snap(rnd, diff, pid, settled, rng));
            }
            return new { steps };
        }, Tol.Exact);

        static object Snap(ClimbRound? r, int diff, int pid, ClimbSettle? s, GodotRng rng)
        {
            object? round = r == null ? null : new { bet = r.Bet, mult = r.Mult, step = r.Step, diff = r.Diff, rot = r.Rot };
            var settles = new List<object>();
            if (s != null)
                settles.Add(new object[] { s.Pid, s.Bet, s.Pay, true });
            var can = new[] { ClimbRules.Can(r, "play"), ClimbRules.Can(r, "cash"), ClimbRules.Can(r, "b0"), ClimbRules.Can(r, "b3"), ClimbRules.Can(r, "d1") };
            return new { rnd = round, view = ClimbRules.View(r, diff), settles, diff, state = rng.State, can };
        }
    }
}
