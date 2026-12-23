// scripts/modes/line_tower_wars.gd:1042-1070, 1090-1096 sell / _lvl_bytes -> port/core/TowerWars/LtwRules.Sell.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-06d.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwSellTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_build", "sell", item => LtwBuildData.Session(item, true), Tol.Exact, names: RatRaceNames.Ltw);
    }
}
