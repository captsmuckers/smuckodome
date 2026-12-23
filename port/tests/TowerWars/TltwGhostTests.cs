// team_line_tower_wars.gd 2826-2844 ghost_problem / 2557-2569 _client_can_build / 2781-2786 _key_at ->
// port/core/TowerWars/TltwRules.Ghost.cs, against golden/tltw_ghost/ghost (tools/port_export/tltw_ghost.gd). The build
// ghost's reasons (P4-TW-30 / S-RTS-02).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwGhostTests
    {
        [Test]
        public void Ghost() => Golden.Run("tltw_ghost", "ghost", item =>
        {
            var inp = item.In;
            var v = TltwViewData.Client(inp.Get("client"));
            var pests = inp.List("pests").Select(p => (p.Int(0), p.Double(1), p.Double(2))).ToList();
            var why = new List<object?>();
            foreach (var q in inp.List("q"))
                why.Add(TltwRules.GhostProblem(v, q.Int("key"), q.Int("k"), pests));
            var keys = new List<object?>();
            foreach (var a in inp.List("at"))
                keys.Add((long)TltwRules.KeyAt(a.Double(0), a.Double(1)));
            return new Dictionary<string, object?> { ["why"] = why, ["key"] = keys };
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
