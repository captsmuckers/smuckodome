// scripts/modes/line_tower_wars.gd:535-592, 761-766 _bot_race / _srv_pick / _pick_tick / _end_pick / _lane_of_pid
// -> port/core/TowerWars/LtwRules.Pick.cs, against golden/ltw_build (tools/port_export/ltw_build.gd). Card P4-TW-09.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwPickTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_build", "pick", item =>
        {
            var m = LtwBuildData.Match(item.In);
            var bots = new HashSet<long>(item.In.LongList("bots"));
            m.IsBot = pid => bots.Contains(pid);
            m.Picking = item.In.Bool("picking");
            m.PickT = item.In.Double("pick_t");
            m.Rand = new GodotGlobalRandom(item.In.Long("seed"));
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                switch (op.Str(0))
                {
                    case "pick": res = LtwRules.SrvPick(m, op.Long(1), op.Int(2)); break;
                    case "bot_race": res = LtwRules.BotRace(m); break;
                    case "lane_of": res = LtwRules.LaneOfPid(m, op.Long(1)); break;
                    default:
                        if (m.Picking)
                            LtwRules.PickTick(m, op.Double(1));
                        break;
                }
                steps.Add(new Dictionary<string, object?>
                {
                    ["res"] = res,
                    ["lanes"] = m.Lanes.Select(l => (object)new List<object> { l.Race, l.Rnd, l.PickAt ?? -1.0 }).ToList(),
                    ["picking"] = m.Picking, ["pick_t"] = m.PickT,
                });
            }
            return new { steps };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
