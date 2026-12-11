// line_tower_wars.gd _bot_launcher / _bot_econ -> port/core/TowerWars/LtwRules.BotPick.cs, against golden/ltw_bots/pick
// (tools/port_export/ltw_bots.gd). Card P4-TW-11b.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwBotPickTests
    {
        [Test]
        public void Queries() => Golden.Run("ltw_bots", "pick", item =>
        {
            var m = LtwBotData.Match(item.In);
            var lanes = new List<object>();
            foreach (var l in m.Lanes)
            {
                var row = new List<object?>();
                row.Add(LtwBotData.ActOut(LtwRules.BotLauncher(m, l)));
                row.Add(LtwBotData.ActOut(LtwRules.BotEcon(m, l)));
                row.Add(LtwBotData.BrainOut(l.Brain));
                lanes.Add(row);
            }
            return new { lanes, after = (long)m.Rand.Randi() };
        }, Tol.Exact);
    }
}
