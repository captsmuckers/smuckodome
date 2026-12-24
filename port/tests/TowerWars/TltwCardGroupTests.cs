// team_line_tower_wars.gd the command card -> port/core/TowerWars/TltwRules.CardGroup.cs, against golden/tltw_view/group
// (tools/port_export/tltw_view.gd). Card P4-TW-24c.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwCardGroupTests
    {
        [Test]
        public void Cards() => Golden.Run("tltw_view", "group", item => TltwViewData.Run(item, "group"), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
