// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Pests.cs, against golden/tltw_rules/pests
// (tools/port_export/tltw_rules.gd). Card P4-TW-16a.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwPestsTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_rules", "pests", item => TltwData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
