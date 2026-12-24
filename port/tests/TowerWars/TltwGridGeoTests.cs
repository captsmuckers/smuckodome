// scripts/modes/team_line_tower_wars.gd:276-311 _lane_x / _cell_xz / _lane_at / _ci_at -> port/core/TowerWars/TltwGrid.cs,
// against golden/tw_grid (tools/port_export/tw_grid.gd). Card P4-TW-02c.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwGridGeoTests
    {
        [Test]
        public void Geo() => Golden.Run("tw_grid", "tltw_geo", item =>
        {
            switch (item.In.Str("op"))
            {
                case "lane_x":
                    return TltwGrid.LaneX(item.In.Int("L"));
                case "cell_xz":
                    var v = TltwGrid.CellXz(item.In.Int("L"), item.In.Int("ci"));
                    return new List<double> { v.X, v.Y };
                case "lane_at":
                    return TltwGrid.LaneAt(item.In.Double("x"));
                default:
                    return TltwGrid.CiAt(item.In.Int("L"), item.In.Double("x"), item.In.Double("z"));
            }
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
