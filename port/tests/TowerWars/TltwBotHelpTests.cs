// team_line_tower_wars.gd _plan / towers_in / _defence_vs / _walk_next -> port/core/TowerWars/TltwSetup.cs + TltwBots.cs,
// against golden/tltw_more/bhelp (tools/port_export/tltw_more.gd). P4-TW-21 (from the VM; bit-exact).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwBotHelpTests
    {
        [Test]
        public void Helpers() => Golden.Run("tltw_more", "bhelp", item =>
        {
            var (m, bots) = TltwMoreData.Load(item.In);
            var q = item.In.List("q").Select(e =>
            {
                int L = e.Int(0);
                var p = e[1];
                var w = bots.WalkNext(L, new Vector3((float)p.Double(0), (float)p.Double(1), (float)p.Double(2)), e.Int(2));
                return (object)new Dictionary<string, object?>
                {
                    ["towers_in"] = (long)TltwBots.TowersIn(m, L),
                    ["defence"] = TltwBots.DefenceVs(m, L).Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                    ["walk"] = new List<double> { w.X, w.Y, w.Z },
                };
            }).ToList();
            return new { plan = TltwSetup.Plan().Select(x => (object)new List<int> { x.Col, x.Row, x.Role }).ToList(), q };
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
