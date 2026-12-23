// line_tower_wars.gd 3040-3066 _ui_pick_box -> port/core/TowerWars/LtwRules.Box.cs, against golden/ltw_box/box
// (tools/port_export/ltw_box.gd: the cells inside each box come from the same fake camera). The drag box (S-RTS-02).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwBoxTests
    {
        [Test]
        public void Box() => Golden.Run("ltw_box", "box", item =>
        {
            var v = LtwCardData.Client(item.In.Get("client"));
            int li = v.MyLane;
            var sels = new List<object?>();
            var manys = new List<object?>();
            foreach (var q in item.In.List("q"))
            {
                var inside = new HashSet<int>(q.IntList());
                var best = li >= 0 ? LtwRules.PickBox(v.VisKinds[li], v.VisLvls[li], inside.Contains) : new List<int>();
                sels.Add((long)(best.Count > 0 ? best[0] : -1));
                manys.Add(best.Count > 1 ? best.Select(c => (object?)(long)c).ToList() : new List<object?>());
            }
            return new Dictionary<string, object?> { ["sel"] = sels, ["many"] = manys };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
