// team_line_tower_wars.gd the command card -> port/core/TowerWars/TltwRules.CardSends.cs, against golden/tltw_view/sends
// (tools/port_export/tltw_view.gd). Card P4-TW-24d.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwCardSendsTests
    {
        [Test]
        public void Cards() => Golden.Run("tltw_view", "sends", item => TltwViewData.Run(item, "sends"), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
