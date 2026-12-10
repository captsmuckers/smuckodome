// Cards P4-FIL-09 (A: golden/lava_rules/schedule.json) and P4-FIL-11 (C: the end of every session in sessions.json):
// tools/port_export/lava_rules.gd, card P4-FIL-02.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    public class LavaRulesATests
    {
        /// <summary>lava_rate (y grid x below x speed), next_open, floor_of, surge_of / deadline per floor on 5 towers;
        /// surge_for, _tier, round_spawn.</summary>
        [Test]
        public void Schedule() => Golden.Run("lava_rules", "schedule", item =>
        {
            if (!item.In.Has("s"))
            {
                var m0 = LavaRulesJson.Mk(0);
                var sf = item.Out.List("surge_for").Select(e => (object)new object[] { e[0].GetDouble(), e[1].GetDouble(), e[2].GetDouble(),
                    LavaBuild.SurgeFor(e[0].GetDouble(), e[1].GetDouble(), e[2].GetDouble()) }).ToList();
                var tiers = Enumerable.Range(0, 18).Select(n => (object)new object[] { n, LavaRules.Tier(n) }).ToList();
                var spawns = Enumerable.Range(0, 20).Select(i => (object)new object[] { i, LavaBuildJson.V3(m0.RoundSpawn(1, i)) }).ToList();
                return new { surge_for = sf, tier = tiers, round_spawn = spawns };
            }
            var m = LavaRulesJson.Mk(item.In.Long("s"));
            var rates = new List<object>();
            foreach (var sp in new[] { 1.0, 1.04, 1.12 })
            {
                m.Speed = sp;
                double y = -2.0;
                while (y < 75.0)
                {
                    rates.Add(new object[] { sp, y, m.LavaRate(y, true), m.LavaRate(y, false), LavaRules.NextOpen(y), LavaBuild.FloorOf(y) });
                    y += 0.37;
                }
            }
            var per = new List<object>();
            for (int k = -1; k < 9; k++)
            {
                int kk = System.Math.Clamp(k, 0, 6);
                per.Add(new object[] { k, m.SurgeOf(k), m.Deadline(kk, 3.3), m.Deadline(kk, 6.9) });
            }
            return new { surge_k = m.Tower.SurgeK, rates, per };
        });
    }

    public class LavaRulesCTests
    {
        /// <summary>The end of each seeded round: winners, round length, results rank, hud lines, records, award counters,
        /// voice_fx / clip_skip / unstuck per player and phase, extra_results lines and the awards they handed out.</summary>
        [Test]
        public void SessionEnds()
        {
            foreach (var item in Golden.Items("lava_rules", "sessions"))
                Golden.Check(item, LavaRulesBTests.Replay(item).End, "end", Tol.Float32);
        }
    }
}
