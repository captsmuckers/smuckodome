// line_tower_wars.gd _bot_plan / _defence_vs -> port/core/TowerWars/LtwRules.BotPlan.cs, against golden/ltw_bots/plan
// (tools/port_export/ltw_bots.gd). Card P4-TW-11 (LtwBots, from the VM; these goldens check it bit-exact).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwBotPlanTests
    {
        [Test]
        public void Plan() => Golden.Run("ltw_bots", "plan", item =>
        {
            var m = new LtwMatch();
            var l = LtwBuildData.Lane(item.In.Get("lane"), 0);
            m.Lanes.Add(l);
            m.NLanes = 1;
            m.Rand = new GodotGlobalRandom(item.In.Long("seed"));
            var plan = LtwBots.BotPlan(m, 0).Select(p => (object)new List<int> { p.Cell, p.Kind }).ToList();
            var dv = LtwBots.DefenceVs(l).Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
            return new { plan, defence = dv, after = (long)m.Rand.Randi() };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
