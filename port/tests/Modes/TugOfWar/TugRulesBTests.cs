// Card 85: scripts/modes/tug_of_war.gd pure parts, part B (server_tick: clock, countdown, heaves, scoring, the next
// round; the HUD) -> port/core/Modes/TugOfWar/TugRules.cs, against golden/tug_of_war sessions
// (tools/port_export/tug_of_war.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Modes.TugOfWar;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.TugOfWar
{
    public class TugRulesBTests
    {
        static object State(TgState s)
        {
            var hud = TugRules.Hud(s);
            return new
            {
                points = s.Points.ToList(),
                round_n = s.RoundN,
                pause = s.Pause,
                prev_b = TugRulesATests.Pairs(s.PrevB),
                heaved = TugRulesATests.Pairs(s.Heaved),
                crew = s.Crew.Select(c => c.Select(kv => new object[] { kv.Key,
                    kv.Value.Select(w => new object[] { w.Key, w.Value }).ToList() }).ToList()).ToList(),
                crew_last = s.CrewLast.ToList(),
                crew_ann = s.CrewAnn.ToList(),
                beats = TugRulesATests.Pairs(s.Beats),
                crews = TugRulesATests.Pairs(s.Crews),
                rips = TugRulesATests.Pairs(s.Rips),
                tapes = s.Tape.Select(tp => tp != null ? new object[] { tp.Seg, tp.Anchor, tp.Hp } : null).ToList(),
                round_left = s.RoundLeft,
                countdown = s.Countdown,
                round_beats = s.RoundBeats.ToList(),
                yanks = TugRulesATests.YanksOf(s),
                clock = s.Clock,
                winner = s.Winner,
                hud = new { title = TugRules.Title, timer = hud.Timer, lines = new List<string>(), center = hud.Center, chips = hud.Chips },
            };
        }

        [Test]
        public void Sessions() => Golden.Run("tug_of_war", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var s = new TgState
            {
                RoundTimeSetting = item.In.Double("round_time"),
                RoundLeft = item.In.Double("round_time"),
                WinsNeeded = item.In.Int("wins_needed"),
                Countdown = item.In.Double("countdown0"),
            };
            var players = item.In.List("rows").Select(r => new TgBody { Pid = r[0].GetInt32(), Team = r[1].GetInt32(), Mass = r[2].GetDouble() }).ToList();
            var byPid = players.ToDictionary(p => p.Pid);
            var steps = new List<object> { new { calls = TugRulesATests.Calls(s), state = State(s) } };
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                var rope = TugRulesATests.Rope(op[1].GetDouble());
                var buttons = new Dictionary<int, int>();
                foreach (var b in op[2].EnumerateArray())
                {
                    var p = byPid[b[0].GetInt32()];
                    p.HeldSeg = b[1].GetInt32();
                    p.Pos = ModeJson.Vec(b[2]);
                    buttons[p.Pid] = b[3].GetInt32();
                }
                TugRules.ServerTick(s, op[0].GetDouble(), players, pid => buttons.TryGetValue(pid, out var bb) ? bb : 0, rope, 2, g);
                var calls = TugRulesATests.Calls(s);
                bool big = calls.Any(c => { var k0 = (string)((object?[])c)[0]!; return k0 != "imps" && k0 != "freeze"; });
                if (k % 15 == 0 || big)
                    steps.Add(new { calls, state = State(s) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
