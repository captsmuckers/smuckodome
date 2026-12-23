// team_line_tower_wars.gd the command card -> port/core/TowerWars/TltwRules.CardHoa.cs, against golden/tltw_view/hoa
// (tools/port_export/tltw_view.gd). Card P4-TW-24e.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwCardHoaTests
    {
        [Test]
        public void Cards() => Golden.Run("tltw_view", "hoa", item => TltwViewData.Run(item, "hoa"), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
