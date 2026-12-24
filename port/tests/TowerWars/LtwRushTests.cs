// scripts/modes/line_tower_wars.gd:1534-1576 _income_tick / _rush_tick -> port/core/TowerWars/LtwRules.Rush.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-10a.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwRushTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_build", "rush", item =>
        {
            var m = LtwBuildData.Match(item.In);
            m.RushN = item.In.Int("rush_n");
            m.RushT = item.In.Double("rush_t");
            m.IncomeT = item.In.Double("income_t");
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                if (op.Str(0) == "rush")
                    LtwRules.RushTick(m, op.Double(1));
                else
                    LtwRules.IncomeTick(m, op.Double(1));
                steps.Add(new Dictionary<string, object?>
                {
                    ["lanes"] = m.Lanes.Select(l => (object)new List<object>
                    {
                        l.Gold, l.Rq.Select(e => (object)new List<int> { e.K, e.From }).ToList(),
                    }).ToList(),
                    ["rush_n"] = m.RushN, ["rush_t"] = m.RushT, ["income_t"] = m.IncomeT, ["said"] = m.Said.ToList(),
                });
                m.Said.Clear();
            }
            return new { steps };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
