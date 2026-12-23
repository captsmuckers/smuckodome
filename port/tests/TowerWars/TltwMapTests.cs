// team_line_tower_wars.gd _map_data / _ui_map_hover -> port/core/TowerWars/TltwRules.Map.cs, against golden/tltw_map/map
// (tools/port_export/tltw_map.gd). The minimap.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwMapTests
    {
        [Test]
        public void Map() => Golden.Run("tltw_map", "map", item =>
        {
            var inp = item.In;
            var v = TltwViewData.Client(inp.Get("client"));
            var pests = inp.List("pests").Select(p => (p.Int(0), (float)p.Double(1), (float)p.Double(2))).ToList();
            var kids = inp.List("kids").Select(p => (p.Long(0), p.Int(1), (float)p.Double(2), (float)p.Double(3))).ToList();
            var map = TltwRules.MapData(v, pests, kids);
            var hov = inp.List("hover_x").Select(x => LtwMapTests.Tip(TltwRules.MapHover(v, x.GetDouble()))).ToList();
            return new Dictionary<string, object?> { ["map"] = LtwMapTests.Map(map), ["hover"] = hov };
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
