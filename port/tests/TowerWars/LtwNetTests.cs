// line_tower_wars.gd _send_creeps (the packet) / _res_left / _race_shown / _shared_state -> port/core/TowerWars/
// LtwRules.Net.cs (card P4-TW-12a), against golden/ltw_bots/net.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwNetTests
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
        public void Packet()
        {
            foreach (var item in Golden.Items("ltw_bots", "net"))
            {
            var m = M(item);
            var res_left = m.Lanes.Select(l => (object)LtwRules.ResLeft(l).ToList()).ToList();
            var shown = m.Lanes.Select(l => LtwRules.RaceShown(m, l)).ToList();
            var packet = LtwRules.PackCreeps(m).Select(b => (int)b).ToList();
            Golden.Check(item, res_left, "res_left", Tol.Exact);
            Golden.Check(item, shown, "shown");
            Golden.Check(item, packet, "packet");
            Golden.Check(item, m.NShots, "nshots");
            Golden.Check(item, m.Shots.Select(b => (int)b).ToList(), "shots");
            }
        }
    }
}
