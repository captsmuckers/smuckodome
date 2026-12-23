// scripts/modes/line_tower_wars.gd:1154-1191 boldness / _spawn_creep / _queue_tick -> port/core/TowerWars/LtwRules.Queue.cs,
// against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-07a.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwQueueTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_build", "queue", item =>
        {
            var m = LtwBuildData.Match(item.In);
            m.NextCid = item.In.Int("next_cid");
            m.Rand = new GodotGlobalRandom(item.In.Long("seed"));
            var steps = new List<object>();
            foreach (var dt in item.In.DoubleList("ops"))
            {
                LtwRules.QueueTick(m, dt);
                steps.Add(LtwBuildData.MatchOut(m));
            }
            return new { steps };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
