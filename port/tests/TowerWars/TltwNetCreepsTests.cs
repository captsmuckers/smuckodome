// team_line_tower_wars.gd _send_creeps (the chunks) -> port/core/TowerWars/TltwRules.NetCreeps.cs, against
// golden/tltw_more/net (tools/port_export/tltw_more.gd). Card P4-TW-22d.
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwNetCreepsTests
    {
        [Test]
        public void Chunks() => Golden.Run("tltw_more", "net", item =>
        {
            var m = TltwNetData.Match(item);
            var chunks = TltwRules.CreepChunks(m).Select(c => (object)c.Select(b => (int)b).ToList()).ToList();
            Golden.Check(item, chunks, "chunks", Tol.Exact);
            return item.Out.ToObject();
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
