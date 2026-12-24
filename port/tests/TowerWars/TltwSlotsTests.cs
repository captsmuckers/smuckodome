// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Slots.cs, against golden/tltw_more/slots
// (tools/port_export/tltw_more.gd). P4-TW-19 (TltwRules.Slots).
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwSlotsTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_more", "slots", item => TltwMoreData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
