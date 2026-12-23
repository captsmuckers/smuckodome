// scripts/modes/line_tower_wars.gd:980-981 busy_of and 1371-1394 _auras -> port/core/TowerWars/LtwRules.Auras.cs,
// against golden/ltw_rules (tools/port_export/ltw_rules.gd). Card P4-TW-05b.
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwAurasTests
    {
        [Test]
        public void Auras() => Golden.Run("ltw_rules", "auras", item =>
        {
            var lane = new LtwLane();
            foreach (var t in item.In.List("towers"))
            {
                int c = t.Int(0);
                double bt = t.Double(3);
                lane.Towers[c] = new LtwTower { K = t.Int(1), Cd = 0.0, Bt = bt < 0.0 ? (double?)null : bt };
                lane.Lvls[c] = (byte)t.Int(2);
            }
            lane.Aura[999] = new Vector2(9, 9);   // stale: _auras replaces the whole dictionary
            lane.Tgold = -1;
            LtwRules.Auras(lane);
            var aura = new List<object>();
            foreach (var kv in lane.Aura)
                aura.Add(new List<object> { kv.Key, (double)kv.Value.X, (double)kv.Value.Y });
            return new { tgold = lane.Tgold, aura };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
