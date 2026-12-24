// line_tower_wars.gd _bot_send -> port/core/TowerWars/LtwBots.cs, against golden/ltw_bots/send
// (tools/port_export/ltw_bots.gd). Card P4-TW-11 (LtwBots, from the VM; these goldens check it bit-exact).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwBotSendTests
    {
        [Test]
        public void Queries() => Golden.Run("ltw_bots", "send", item =>
        {
            var m = LtwBotData.Match(item.In);
            var bots = LtwBotData.Bots(m, item.In);
            var lanes = new List<object>();
            foreach (var l in m.Lanes)
            {
                var row = new List<object?>();
                row.Add(LtwBotData.ActOut(bots.BotSend(l)));
                row.Add(LtwBotData.ActOut(bots.BotSend(l)));
                row.Add(LtwBotData.BrainOut(bots.Brains.Get(l.I, null!)));
                lanes.Add(row);
            }
            return new { lanes, after = (long)m.Rand.Randi() };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
