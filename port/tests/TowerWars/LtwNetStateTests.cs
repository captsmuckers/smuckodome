// line_tower_wars.gd _send_creeps (the packet) / _res_left / _race_shown / _shared_state -> port/core/TowerWars/
// LtwRules.NetState.cs (card P4-TW-12b), against golden/ltw_bots/net.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwNetStateTests
    {
        static LtwMatch M(GoldenItem item)
        {
            var m = LtwBotData.Match(item.In);
            m.Picking = item.In.Bool("picking");
            m.PickT = item.In.Double("pick_t");
            m.IncomeT = item.In.Double("income_t");
            m.Shots = item.In.IntList("shots").Select(x => (byte)x).ToList();
            m.NShots = item.In.Int("nshots");
            return m;
        }

        [Test]
        public void State()
        {
            foreach (var item in Golden.Items("ltw_bots", "net"))
            {
            var m = M(item);
            var st = LtwRules.SharedState(m);
            var l = ((List<object?>)st["l"]!).Select(r =>
            {
                var row = ((List<object?>)r!).ToList();
                row[8] = ((byte[])row[8]!).Select(b => (int)b).ToList();
                return (object)row;
            }).ToList();
            var c = ((List<byte[]>)st["c"]!).Select(pb => (object)pb.Select(b => (int)b).ToList()).ToList();
            var sto = new Dictionary<string, object?> { ["l"] = l, ["c"] = c, ["it"] = st["it"], ["el"] = st["el"], ["rush"] = st["rush"] };
            if (st.Has("pick"))
                sto["pick"] = st["pick"];
            Golden.Check(item, sto, "state", Tol.Exact);
            }
        }
    }
}
