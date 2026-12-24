// line_tower_wars.gd the command card -> port/core/TowerWars/LtwRules.CardBuild.cs, against golden/ltw_card/build
// (tools/port_export/ltw_card.gd). Card P4-TW-14a.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwCardBuildTests
    {
        [Test]
        public void Cards() => Golden.Run("ltw_card", "build", item => LtwCardData.Run(item, "build"), Tol.Exact, names: RatRaceNames.Ltw);

        [Test]
        public void Research() => Golden.Run("ltw_card", "research", item => LtwCardData.Run(item, "research"), Tol.Exact, names: RatRaceNames.Ltw);
    }
}
