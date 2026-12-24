// line_tower_wars.gd 2958-2984 ghost_problem / 2146-2149 _would_block -> port/core/TowerWars/LtwRules.Ghost.cs, against
// golden/ltw_ghost/ghost (tools/port_export/ltw_ghost.gd). The build ghost's reasons (P4-TW-30 / S-RTS-02).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwGhostTests
    {
        [Test]
        public void Ghost() => Golden.Run("ltw_ghost", "ghost", item =>
        {
            var inp = item.In;
            var c = inp.Get("client");
            var v = LtwCardData.Client(c);
            var pests = inp.List("pests").Select(p => (p.Int(0), p.Double(1), p.Double(2))).ToList();
            int n = inp.Int("n_lanes");
            var why = new List<object?>();
            foreach (var q in inp.List("q"))
                why.Add(LtwRules.GhostProblem(v, q.Int("li"), q.Int("c"), q.Int("k"), pests, n));
            return new Dictionary<string, object?> { ["why"] = why };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
