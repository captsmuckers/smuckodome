// scripts/modes/line_tower_wars.gd:301-347 compute_next / path_cells / path_len -> port/core/TowerWars/LtwGrid.Path.cs,
// against golden/tw_grid (tools/port_export/tw_grid.gd). Card P4-TW-02b.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwGridPathTests
    {
        [Test]
        public void Path() => Golden.Run("tw_grid", "ltw_path", item =>
        {
            var kinds = TwGridData.Bytes(item.In, "kinds");
            var dist = TwGridData.Floats(item.In, "dist");
            var next = LtwGrid.ComputeNext(kinds, dist);
            return new { next, cells = LtwGrid.PathCells(next), len = TwGridData.Num(LtwGrid.PathLen(dist)) };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
