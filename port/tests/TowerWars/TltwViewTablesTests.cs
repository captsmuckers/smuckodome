// team_line_tower_wars.gd TOWER_COL / CREEP_COL / HOA_COL -> port/core/TowerWars/TltwTables.cs (written, not a card),
// against golden/tltw_view/rows (tools/port_export/tltw_view.gd).
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwViewTablesTests
    {
        [Test]
        public void Rows() => Golden.Run("tltw_view", "rows", item =>
        {
            int k = item.In.Int("k");
            if (k < 0)
                return new { creep = TltwTables.CreepCol.Select(c => (object)LtwViewData.C(c)).ToList(), hoa = TltwTables.HoaCol.Select(c => (object)LtwViewData.C(c)).ToList() };
            return (object)new { col = LtwViewData.C(TltwTables.TowerCol[k]) };
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
