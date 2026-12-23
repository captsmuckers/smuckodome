// team_line_tower_wars.gd the command card -> port/core/TowerWars/TltwRules.CardTower.cs, against golden/tltw_view/tower
// (tools/port_export/tltw_view.gd). Card P4-TW-24b.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwCardTowerTests
    {
        [Test]
        public void Cards() => Golden.Run("tltw_view", "tower", item => TltwViewData.Run(item, "tower"), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
