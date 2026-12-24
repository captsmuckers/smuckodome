// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Send.cs, against golden/tltw_rules/send
// (tools/port_export/tltw_rules.gd). Card P4-TW-18a.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwSendTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_rules", "send", item => TltwData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
