// team_line_tower_wars.gd 2908-2934 _ui_pick_box -> port/core/TowerWars/TltwRules.Box.cs, against golden/tltw_box/box
// (tools/port_export/tltw_box.gd: the keys inside each box come from the same fake camera). The drag box (S-RTS-02).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwBoxTests
    {
        [Test]
        public void Box() => Golden.Run("tltw_box", "box", item =>
        {
            var v = TltwViewData.Client(item.In.Get("client"));
            var sels = new List<object?>();
            var manys = new List<object?>();
            foreach (var q in item.In.List("q"))
            {
                var inside = new HashSet<int>(q.IntList());
                var best = v.HasBody ? TltwRules.PickBox(v.Occ, v.BodyTeam, inside.Contains) : new List<int>();
                sels.Add((long)(best.Count > 0 ? best[0] : -1));
                manys.Add(best.Count > 1 ? best.Select(c => (object?)(long)c).ToList() : new List<object?>());
            }
            return new Dictionary<string, object?> { ["sel"] = sels, ["many"] = manys };
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
