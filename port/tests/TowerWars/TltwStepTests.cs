// team_line_tower_wars.gd -> port/core/TowerWars/TltwRules.Match.cs, against golden/tltw_more/step
// (tools/port_export/tltw_more.gd). P4-TW-20 (TltwRules.SlotsTick + TltwRules.Step from the VM; bit-exact).
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwStepTests
    {
        [Test]
        public void Sessions() => Golden.Run("tltw_more", "step", item => TltwMoreData.Session(item), Tol.Exact, names: RatRaceNames.Tltw);
    }
}
