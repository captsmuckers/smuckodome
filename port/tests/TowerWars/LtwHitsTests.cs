// scripts/modes/line_tower_wars.gd:1343-1368 _on_hit and 1503-1531 _bounce -> port/core/TowerWars/LtwRules.Hits.cs,
// against golden/ltw_rules (tools/port_export/ltw_rules.gd). Card P4-TW-05a.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwHitsTests
    {
        [Test]
        public void OnHit() => Golden.Run("ltw_rules", "hits", item =>
        {
            var d = LtwTestData.Pest(item.In.Get("pest"));
            var creeps = new GdDict<int, LtwPest>();
            if (item.In.Bool("present"))
                creeps[d.Id] = d;
            LtwRules.OnHit(d, LtwTestData.Stat(item.In.Get("S")), item.In.Double("mul"), item.In.Int("li"), creeps);
            return LtwTestData.PestOut(d);
        }, Tol.Exact, names: RatRaceNames.Ltw);

        [Test]
        public void Bounce() => Golden.Run("ltw_rules", "bounce", item =>
        {
            var lane = new LtwLane { Kinds = TwGridData.Bytes(item.In, "kinds"), Dist = TwGridData.Floats(item.In, "dist") };
            var outs = new List<object>();
            foreach (var p in item.In.List("pests"))
            {
                var d = LtwTestData.Pest(p.Get("pest"));
                LtwRules.Bounce(d, lane, p.Int("n"));
                outs.Add(LtwTestData.PestOut(d));
            }
            return outs;
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
