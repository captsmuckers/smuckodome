// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Research.cs, against golden/tltw_rules/research
// (tools/port_export/tltw_rules.gd). Card P4-TW-15c.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwResearchTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_rules", "research", item => TltwData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
