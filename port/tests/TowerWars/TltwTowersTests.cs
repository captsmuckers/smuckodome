// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Towers.cs, against golden/tltw_rules/towers
// (tools/port_export/tltw_rules.gd). Card P4-TW-17b.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwTowersTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_rules", "towers", item => TltwData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
