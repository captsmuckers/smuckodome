// line_tower_wars.gd _bot_decide / _bot_do / _bot / _bots_tick -> port/core/TowerWars/LtwBots.cs, against
// golden/ltw_bots/bots (tools/port_export/ltw_bots.gd). Card P4-TW-11 (LtwBots, from the VM; these goldens check it bit-exact). Whole seeded matches of bots.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwBotTickTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_bots", "bots", item =>
        {
            var m = LtwBotData.Match(item.In);
            var bots = LtwBotData.Bots(m, item.In, item.In.Bool("bots_on"));
            var steps = new List<object>();
            int n = 0;
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "bots": bots.Tick(op.Double(1)); break;
                    case "work": LtwRules.WorkTick(m, op.Double(1)); LtwRules.StockTick(m, op.Double(1)); break;
                    default: m.Clock += op.Double(1); break;
                }
                var out_ = LtwBuildData.MatchOut(m);
                out_["yards"] = m.Lanes.Select(l => (object)new Dictionary<string, object?>
                {
                    ["build"] = LtwBuildData.LaneBuild(l, false), ["brain"] = LtwBotData.BrainOut(bots.Brains.Get(l.I, null!)), ["stock"] = l.Stock.ToList(),
                    ["threat"] = l.Threat, ["queue"] = l.Queue.Count,
                }).ToList();
                out_["sent_gold"] = m.SentGold.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList();
                out_["tier_sent"] = m.TierSent.ToList();
                steps.Add(out_);
                m.Tells.Clear();
                m.GridLog.Clear();
                m.Said.Clear();
                n++;
            }
            return new { steps };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
