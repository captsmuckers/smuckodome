// scripts/modes/line_tower_wars.gd:226-298 cell_center / cell_at / compute_dist -> port/core/TowerWars/LtwGrid.cs,
// against golden/tw_grid (tools/port_export/tw_grid.gd). Card P4-TW-02a.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwGridDistTests
    {
        [Test]
        public void Cells() => Golden.Run("tw_grid", "ltw_cells", item =>
        {
            if (item.In.Has("c"))
            {
                var v = LtwGrid.CellCenter(item.In.Int("c"));
                return new List<double> { v.X, v.Y };
            }
            return LtwGrid.CellAt(item.In.Double("lx"), item.In.Double("lz"));
        }, Tol.Exact, names: RatRaceNames.Ltw);

        [Test]
        public void Dist() => Golden.Run("tw_grid", "ltw_dist", item =>
            TwGridData.Nums(LtwGrid.ComputeDist(TwGridData.Bytes(item.In, "kinds"))), Tol.Exact, names: RatRaceNames.Ltw);
    }
}
