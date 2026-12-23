// scripts/modes/line_tower_wars.gd:909-976 build / _start_work / _finish_work / _work_tick -> port/core/TowerWars/LtwRules.Work.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-06b.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwWorkTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_build", "build", item => LtwBuildData.Session(item, false), Tol.Exact, names: RatRaceNames.Ltw);
    }
}
