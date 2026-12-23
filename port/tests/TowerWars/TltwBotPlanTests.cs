// team_line_tower_wars.gd _bot_plan -> port/core/TowerWars/TltwBots.cs (BotPlan, P4-TW-21, from the VM), against
// golden/tltw_more/bplan (tools/port_export/tltw_more.gd): seeded bot brains, global random seeded, bit-exact.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwBotPlanTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_more", "bplan", item => TltwMoreData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
