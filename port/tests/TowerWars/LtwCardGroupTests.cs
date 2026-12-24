// line_tower_wars.gd the command card -> port/core/TowerWars/LtwRules.CardGroup.cs, against golden/ltw_card/group
// (tools/port_export/ltw_card.gd). Card P4-TW-14c.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwCardGroupTests
    {
        [Test]
        public void Cards() => Golden.Run("ltw_card", "group", item => LtwCardData.Run(item, "group"), Tol.Exact, names: RatRaceNames.Ltw);
    }
}
