// team_line_tower_wars.gd the command card -> port/core/TowerWars/TltwRules.CardBuild.cs, against golden/tltw_view/build
// (tools/port_export/tltw_view.gd). Card P4-TW-24a.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwCardBuildTests
    {
        [Test]
        public void Cards() => Golden.Run("tltw_view", "build", item => TltwViewData.Run(item, "build"), Tol.Exact, names: RatRaceNames.Tltw);

        [Test]
        public void Research() => Golden.Run("tltw_view", "research", item => TltwViewData.Run(item, "research"), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
