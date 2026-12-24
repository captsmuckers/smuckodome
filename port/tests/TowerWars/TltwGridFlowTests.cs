// scripts/modes/team_line_tower_wars.gd:863-890 _flow / _entry_open and 1213-1259 _next_wp -> port/core/TowerWars/TltwGrid.Flow.cs,
// against golden/tw_grid (tools/port_export/tw_grid.gd). Card P4-TW-02d.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwGridFlowTests
    {
        [Test]
        public void Flow() => Golden.Run("tw_grid", "tltw_flow", item =>
        {
            var d = TltwGrid.Flow(TwGridData.Bytes(item.In, "g"), item.In.Int("extra"));
            return new { d, open = TltwGrid.EntryOpen(d) };
        }, Tol.Exact, names: RatRaceNames.Tltw);

        [Test]
        public void NextWp() => Golden.Run("tw_grid", "tltw_wp", item =>
        {
            var dir = item.In.IntList("dir");
            var cr = new TltwCreep
            {
                Exit = item.In.Bool("exit"), L = item.In.Int("L"), Wc = item.In.Int("wc"), X = item.In.Double("x"),
                Z = item.In.Double("z"), Wx = 0.0, Wz = 0.0, Prog = -7, Dir = new Vector2I(dir[0], dir[1]),
            };
            var rnd = new GodotGlobalRandom(item.In.Long("seed"));
            bool ret = TltwGrid.NextWp(cr, item.In.IntList("d").ToArray(), rnd);
            return new
            {
                ret, exit = cr.Exit, wc = cr.Wc, wx = cr.Wx, wz = cr.Wz, prog = cr.Prog, dir = new List<int> { cr.Dir.X, cr.Dir.Y },
                after = (long)rnd.Randi(),
            };
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
