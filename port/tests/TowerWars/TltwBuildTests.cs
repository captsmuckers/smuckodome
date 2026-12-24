// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Build.cs, against golden/tltw_rules/build
// (tools/port_export/tltw_rules.gd). Card P4-TW-15b.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwBuildTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_rules", "build", item => TltwData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
