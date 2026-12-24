// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Walk.cs, against golden/tltw_rules/walk
// (tools/port_export/tltw_rules.gd). Card P4-TW-16b.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwWalkTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_rules", "walk", item => TltwData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
