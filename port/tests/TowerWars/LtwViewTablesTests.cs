// line_tower_wars.gd TOWER_COL / ROLE / CREEP_COL / LANE_COLORS -> port/core/TowerWars/LtwTables.cs (written, not a card),
// against golden/ltw_view/rows (tools/port_export/ltw_view.gd).
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwViewTablesTests
    {
        [Test]
        public void Rows() => Golden.Run("ltw_view", "rows", item =>
        {
            int k = item.In.Int("k");
            if (k < 0)
                return new { creep = LtwTables.CreepCol.Select(c => (object)LtwViewData.C(c)).ToList(), lane = LtwTables.LaneColors.Select(c => (object)LtwViewData.C(c)).ToList() };
            return (object)new { col = LtwViewData.C(LtwTables.TowerCol[k]), role = LtwTables.Role[k] };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
