// Shared helper for PinballSimCTests / PinballSimDTests (not a test class): runs one golden "rules" item
// (a handler called once on a state) and compares the state after, the events, the stats and the return value.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    static class PinballRules
    {
        public static void Run(ICollection<string> ops)
        {
            int n = 0;
            foreach (var item in Golden.Items("pinball", "rules"))
            {
                string op = item.In.Str("op");
                if (!ops.Contains(op))
                    continue;
                n++;
                var s = new PinballSim();
                s.FromArray((List<object?>)item.In.Get("state").ToObject()!);
                var a = item.In.Get("args");
                object? ret = null;
                switch (op)
                {
                    case "new_game":
                        s.NewGame(a[0].GetInt64(), a[1].EnumerateArray().Select(x => x.GetInt64()).ToArray());
                        break;
                    case "_timers": s.Timers(); break;
                    case "_lower_flippers": s.LowerFlippers(); break;
                    case "_launch": s.Launch(a[0].GetDouble()); break;
                    case "_nudge": s.Nudge(); break;
                    case "_lane_change": s.LaneChange(a[0].GetInt32()); break;
                    case "_progress": s.Progress(a[0].GetInt32()); break;
                    case "_drain": s.Drain(a[0].GetInt32()); break;
                    case "_end_check": s.EndCheck(); break;
                    case "_next_ball": s.NextBall(); break;
                    case "add": s.Add(a[0].GetInt64()); break;
                    case "_put_ball":
                        ret = s.PutBall(a[0].GetDouble(), a[1].GetDouble(), a[2].GetDouble(), a[3].GetDouble(), a[4].GetInt32());
                        break;
                    case "_serve": s.Serve(a[0].GetDouble(), a[1].GetBoolean()); break;
                    case "_say": s.Say(a[0].GetInt32(), a[1].GetInt32(), a[2].GetDouble()); break;
                    case "_after_move": s.AfterMove(a[0].GetInt32()); break;
                    case "_sensor": s.Sensor(a[0].GetInt32(), a[1].GetInt32()); break;
                    case "_lane": s.Lane(a[0].GetInt32()); break;
                    case "_bumper": s.Bumper(a[0].GetInt32()); break;
                    case "_drop": s.Drop(a[0].GetInt32()); break;
                    case "_saucer": s.SaucerIn(a[0].GetInt32()); break;
                    case "_held": s.Held(a[0].GetInt32()); break;
                    case "_on_ramp": s.OnRamp(a[0].GetInt32()); break;
                    default: Assert.Fail("unknown op " + op); break;
                }
                var stats = new Dictionary<string, long>();
                foreach (var kv in s.Stats)
                    stats[kv.Key] = kv.Value;
                var ev = s.Ev.Select(e => new[] { e.Kind, e.Arg }).ToList();
                Golden.Check(item, new { state = s.ToArray(), ev, stats, ret }, "", Tol.Exact);
            }
            Assert.That(n, Is.GreaterThan(0), "no golden items for these ops");
        }
    }
}
