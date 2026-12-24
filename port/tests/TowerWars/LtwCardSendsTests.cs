// line_tower_wars.gd the command card -> port/core/TowerWars/LtwRules.CardSends.cs, against golden/ltw_card/sends
// (tools/port_export/ltw_card.gd). Card P4-TW-14d.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwCardSendsTests
    {
        [Test]
        public void Cards() => Golden.Run("ltw_card", "sends", item => LtwCardData.Run(item, "sends"), Tol.Exact, names: RatRaceNames.Ltw);
    }
}
