// scripts/modes/line_tower_wars.gd:1101-1151 target_of / unlocked / send / _stock_tick -> port/core/TowerWars/LtwRules.Econ.cs,
// against golden/ltw_rules (tools/port_export/ltw_rules.gd). Card P4-TW-08.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwEconTests
    {
        [Test]
        public void Sessions() => Golden.Run("ltw_rules", "econ", item =>
        {
            var m = new LtwMatch { Clock = item.In.Double("clock") };
            int i = 0;
            foreach (var e in item.In.List("lanes"))
            {
                var lane = new LtwLane
                {
                    I = i++, Pid = e.Long("pid"), Name = e.Str("name"), Gold = e.Double("gold"), Inc = e.Double("inc"), Alive = e.Bool("alive"),
                    Stock = e.LongList("stock"), StT = e.DoubleList("st_t"), Threat = 0.0,
                };
                foreach (var q in e.List("queue"))
                    lane.Queue.Add((q.Int(0), q.Int(1)));
                m.Lanes.Add(lane);
            }
            m.NLanes = m.Lanes.Count;
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                switch (op.Str(0))
                {
                    case "send": res = LtwRules.Send(m, op.Int(1), op.Int(2)); break;
                    case "target": res = LtwRules.TargetOf(m, op.Int(1)); break;
                    case "stock": LtwRules.StockTick(m, op.Double(1)); break;
                    default: m.Clock += op.Double(1); break;
                }
                var lanes = m.Lanes.Select(l => (object)new List<object>
                {
                    l.Gold, l.Inc, l.Stock.ToList(), l.StT.ToList(), l.Threat, l.Queue.Count,
                    l.Queue.Count > 0 ? new List<int> { l.Queue[l.Queue.Count - 1].K, l.Queue[l.Queue.Count - 1].From } : new List<int>(),
                }).ToList();
                var sent = m.SentGold.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList();
                steps.Add(new { res, lanes, sent_gold = sent, tier_sent = m.TierSent.ToList() });
            }
            return new { steps };
        }, Tol.Exact, names: RatRaceNames.Ltw);
    }
}
