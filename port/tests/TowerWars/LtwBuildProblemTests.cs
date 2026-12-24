// scripts/modes/line_tower_wars.gd:873-906 _creep_near_cell / build_problem -> port/core/TowerWars/LtwRules.Build.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-06a.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwBuildProblemTests
    {
        [Test]
        public void Problem() => Golden.Run("ltw_build", "problem", item =>
        {
            var m = LtwBuildData.Match(item.In);
            return item.In.IntList("cells").Select(c => LtwRules.BuildProblem(m, 0, c)).ToList();
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
