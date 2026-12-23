// scripts/modes/line_tower_wars.gd:1250-1274, 1317-1328 _leak / _hurt -> port/core/TowerWars/LtwRules.Hurt.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-07c.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwHurtTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_build", "hurt", item =>
        {
            var m = LtwBuildData.Match(item.In);
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                if (op.Str(0) == "hurt")
                    LtwRules.Hurt(m, op.Int(1), op.Double(2), op.Int(3));
                else
                    LtwRules.Leak(m, op.Int(1));
                steps.Add(LtwBuildData.MatchOut(m));
            }
            return new { steps };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
