// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Hoa.cs, against golden/tltw_rules/hoa
// (tools/port_export/tltw_rules.gd). Card P4-TW-18b.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwHoaTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_rules", "hoa", item => TltwData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
