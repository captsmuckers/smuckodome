// team_line_tower_wars.gd _tiebreak / _final_winner / _humans -> port/core/TowerWars/TltwRules.Match.cs + TltwRules.Slots.cs, against
// golden/tltw_more/end (tools/port_export/tltw_more.gd). P4-TW-20 (TltwRules.Match from the VM, TltwRules.Slots: Humans).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwEndTests
    {
        [Test]
        public void End() => Golden.Run("tltw_more", "end", item =>
        {
            var m = TltwMoreData.Match(item.In);
            var kills = new GdDict<long, long>();
            foreach (var p in item.In.List("kills"))
                kills[p.Long(0)] = p.Long(1);
            return new
            {
                tiebreak = TltwRules.Tiebreak(m), final = TltwRules.FinalWinner(m),
                humans = TltwRules.Humans(kills).Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList(),
            };
        }, Tol.Exact, names: RatRaceNames.Tltw);
    }
}
