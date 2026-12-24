// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Bounce.cs, against golden/tltw_rules/bounce
// (tools/port_export/tltw_rules.gd). Card P4-TW-17a.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwBounceTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_rules", "bounce", item => TltwData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
