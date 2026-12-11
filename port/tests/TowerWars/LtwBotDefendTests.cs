// line_tower_wars.gd _bot_defend / _bot_tech -> port/core/TowerWars/LtwRules.BotDefend.cs, against golden/ltw_bots/defend
// (tools/port_export/ltw_bots.gd). Card P4-TW-11c.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwBotDefendTests
    {
        [Test]
        public void Queries() => Golden.Run("ltw_bots", "defend", item =>
        {
            var m = LtwBotData.Match(item.In);
            var lanes = new List<object>();
            foreach (var l in m.Lanes)
            {
                var row = new List<object?>();
                row.Add(LtwBotData.ActOut(LtwRules.BotDefend(m, l)));
                row.Add(LtwBotData.ActOut(LtwRules.BotTech(m, l)));
                row.Add(LtwBotData.BrainOut(l.Brain));
                lanes.Add(row);
            }
            return new { lanes, after = (long)m.Rand.Randi() };
        }, Tol.Exact);
    }
}
