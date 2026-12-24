// scripts/modes/line_tower_wars.gd:1277-1314 _knock_out / _catch_up / _alive_lanes -> port/core/TowerWars/LtwRules.Knock.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-07b.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwKnockTests
    {
        [Test]
        public void KnockOut() => Golden.Run("ltw_build", "knock", item =>
        {
            var m = LtwBuildData.Match(item.In);
            var before = LtwRules.AliveLanes(m).ToList();
            LtwRules.KnockOut(m, m.Lanes[item.In.Int("knock")]);
            var out_ = LtwBuildData.MatchOut(m);
            out_["alive_before"] = before;
            return out_;
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
