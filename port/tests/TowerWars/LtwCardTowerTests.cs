// line_tower_wars.gd the command card -> port/core/TowerWars/LtwRules.CardTower.cs, against golden/ltw_card/tower
// (tools/port_export/ltw_card.gd). Card P4-TW-14b.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwCardTowerTests
    {
        [Test]
        public void Cards() => Golden.Run("ltw_card", "tower", item => LtwCardData.Run(item, "tower"), Tol.Exact, names: RatRaceNames.Ltw);
    }
}
