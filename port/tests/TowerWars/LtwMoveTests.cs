// scripts/modes/line_tower_wars.gd:1196-1247 _creeps_tick / _progress -> port/core/TowerWars/LtwRules.Move.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-07d.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwMoveTests
    {
        [Test]
        public void Progress() => Golden.Run("ltw_build", "progress", item =>
        {
            var l = LtwBuildData.Lane(item.In.Get("lane"), 0);
            return item.In.List("pests").Select(p => LtwRules.Progress(LtwTestData.Pest(p), l)).ToList();
        }, Tol.Exact, names: RatRaceNames.Ltw);

        [Test]
        public void Sessions() => Golden.Run("ltw_build", "move", item =>
        {
            var m = LtwBuildData.Match(item.In);
            var steps = new List<object>();
            foreach (var dt in item.In.DoubleList("ops"))
            {
                LtwRules.CreepsTick(m, dt);
                steps.Add(LtwBuildData.MatchOut(m));
            }
            return new { steps };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
