// scripts/modes/line_tower_wars.gd:1331-1339, 1397-1500 _shot / _towers_tick -> port/core/TowerWars/LtwRules.Towers.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-08b.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwTowersTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_build", "towers", item =>
        {
            var m = LtwBuildData.Match(item.In);
            var steps = new List<object>();
            int step = 0;
            foreach (var dt in item.In.DoubleList("ops"))
            {
                m.Shots.Clear();
                m.NShots = step % 7 != 6 ? 0 : 118;
                LtwRules.TowersTick(m, dt);
                var out_ = LtwBuildData.MatchOut(m);
                out_["cds"] = m.Lanes.Select(l => (object)l.Towers.Select(kv => kv.Value.Cd).ToList()).ToList();
                out_["shots"] = m.Shots.Select(b => (int)b).ToList();
                out_["nshots"] = m.NShots;
                steps.Add(out_);
                step++;
            }
            return new { steps };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
