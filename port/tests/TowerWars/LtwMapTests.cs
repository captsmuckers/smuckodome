// line_tower_wars.gd _map_data / _ui_map_hover / lane_of_pos -> port/core/TowerWars/LtwRules.Map.cs + TwMap.cs, against
// golden/ltw_map/map (tools/port_export/ltw_map.gd). The minimap (P4-TW-25 / 26 console, S-UI minimap).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwMapTests
    {
        internal static object? Map(TwMap? m)
        {
            if (m == null)
                return new Dictionary<string, object?>();
            static List<object?> C(SmuckoDome.Core.Gd.Rgba c) => new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };
            var d = new Dictionary<string, object?>
            {
                ["bounds"] = new List<object?> { (double)m.X, (double)m.Z, (double)m.W, (double)m.H },
                ["rects"] = m.Rects.Select(r => (object?)new List<object?> { new List<object?> { (double)r.X, (double)r.Z, (double)r.W, (double)r.H }, C(r.Fill), r.Border is { } b ? C(b) : null }).ToList(),
                ["towers"] = m.Towers.Select(t => (object?)new List<object?> { new List<object?> { (double)t.X, (double)t.Z }, C(t.C), (double)t.S }).ToList(),
                ["dots"] = m.Dots.Select(t => (object?)new List<object?> { new List<object?> { (double)t.X, (double)t.Z }, C(t.C), (double)t.R }).ToList(),
            };
            if (m.Me is { } me)
                d["me"] = new List<object?> { (double)me.X, (double)me.Z };
            return d;
        }

        internal static object? Tip(LtwTip? t)
        {
            if (t == null)
                return new Dictionary<string, object?>();
            return new Dictionary<string, object?>
            {
                ["title"] = t.Title,
                ["c"] = new List<object?> { (double)t.C.R, (double)t.C.G, (double)t.C.B, (double)t.C.A },
                ["lines"] = t.Lines.Select(x => (object?)x).ToList(),
                ["hint"] = t.Hint,
            };
        }

        [Test]
        public void Map() => Golden.Run("ltw_map", "map", item =>
        {
            var inp = item.In;
            var v = LtwCardData.Client(inp.Get("client"));
            v.Cc = inp.List("cc").Select(r => r.EnumerateArray().Select(x => x.GetInt64()).ToArray()).ToList();
            int n = inp.Int("n_lanes");
            var lanes = inp.List("lanes_of").ToDictionary(p => p.Long(0), p => p.Int(1));
            var pests = inp.List("pests").Select(p => (p.Int(0), (float)p.Double(1), (float)p.Double(2))).ToList();
            var kids = inp.List("kids").Select(p => (p.Long(0), (float)p.Double(1), (float)p.Double(2))).ToList();
            var map = LtwRules.MapData(v, n, inp.Long("me_id"), pid => lanes.TryGetValue(pid, out var l) ? l : -1, pests, kids);
            var hov = inp.List("hover_x").Select(x => Tip(LtwRules.MapHover(v, n, (float)x.GetDouble()))).ToList();
            return new Dictionary<string, object?> { ["map"] = Map(map), ["hover"] = hov };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
