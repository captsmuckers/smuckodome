// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Pick.cs, against golden/tltw_more/pick
// (tools/port_export/tltw_more.gd). P4-TW-19 (TltwRules.Pick, from the VM; bit-exact).
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwPickTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_more", "pick", item => TltwMoreData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
