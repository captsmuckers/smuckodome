// scripts/modes/line_tower_wars.gd:985-1039 upgrade / research / _research_tick -> port/core/TowerWars/LtwRules.Upgrade.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-06c.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwUpgradeTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_build", "upgrade", item => LtwBuildData.Session(item, false), Tol.Exact, names: RatRaceNames.Ltw);
    }
}
