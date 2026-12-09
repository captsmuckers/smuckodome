// Card 83: games/patio_panic/game.gd pure parts, part B (setup_round, the call cycle, the judgement, board states,
// splash-outs, the lounge, the round end, overtime) -> port/core/Modes/PatioPanic/PatioRules.cs, against
// golden/patio_panic sessions and cycle (tools/port_export/patio_panic.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.PatioPanic;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.PatioPanic
{
    public class PatioRulesBTests
    {
        static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static object State(PpState s, PpRoster r) => new
        {
            grid = s.Grid,
            tcol = s.TCol.ToList(),
            tstate = s.TState.ToList(),
            tt = s.TT.ToList(),
            lit = s.Lit.ToList(),
            call = s.CallCol,
            cyc = s.Cyc,
            cyc_t = s.CycT,
            calls = s.Calls,
            clock = s.Clock,
            @out = s.Out.Keys(),
            pending = Pairs(s.Pending),
            fell = s.FellNow.ToList(),
            shove = s.LastShove.Select(kv => new object[] { kv.Key, kv.Value.Shover, kv.Value.Clock }).ToList(),
            shoves_in = Pairs(s.ShovesIn),
            survived = Pairs(s.Survived),
            first_in = Pairs(s.FirstIn),
            bumps = PatioRulesATests.Bumps(s),
            prev_call = s.PrevCall,
            judge_t = s.JudgeT,
            repeats = s.Repeats,
            squeeze_max = s.SqueezeMax,
            ot_rounds = s.OtRounds,
            ot_board = s.OtBoard,
            judged = s.Judged,
            calls_total = s.CallsTotal,
            outs_total = s.OutsTotal,
            bodies = r.Bodies.Select(kv => new object[] { kv.Key, ModeJson.V3(kv.Value.Vel), kv.Value.Knocked, kv.Value.Eliminated }).ToList(),
        };

        [Test]
        public void Sessions() => Golden.Run("patio_panic", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            int roundN = item.In.Int("round_n");
            var roster = new PpRoster();
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                roster.Everyone.Add(pid);
                if (kind == 0)
                    roster.Names[pid] = nm;
                if (kind != 3)
                    roster.Bodies[pid] = new PpBody { Pid = pid, PName = kind == 1 ? nm : "", Pos = ModeJson.Vec(row[3]) };
            }
            var s = new PpState();
            string phase = "play";
            bool overtime = false;
            PatioRules.SetupRound(s, roster, roundN, false, roster.Names.Count + item.In.Int("extra"), g);
            var steps = new List<object> { new { calls = PatioRulesATests.Calls(s), state = State(s, roster) } };
            var ops = item.In.List("ops");
            for (int t = 0; t < ops.Count; t++)
            {
                var op = ops[t];
                string kind = op.Str(0);
                switch (kind)
                {
                    case "slap":
                        roster.Bodies[op.Int(1)].Facing = ModeJson.Vec(op[3]);
                        PatioRules.OnSlap(s, roster.Bodies[op.Int(1)], roster.Bodies[op.Int(2)]);
                        break;
                    case "fell":
                        PatioRules.OnPlayerFell(s, roster.Bodies[op.Int(1)], phase, g);
                        break;
                    case "join":
                    {
                        int pid = op.Int(1);
                        roster.Everyone.Add(pid);
                        var b = new PpBody { Pid = pid, PName = "J" + GdFormat.Str(pid - 100), Pos = ModeJson.Vec(op[2]) };
                        roster.Bodies[pid] = b;
                        PatioRules.OnPlayerSpawned(s, b, roundN, phase, g);
                        break;
                    }
                    case "ot":
                        overtime = true;
                        PatioRules.OvertimeBegin(s);
                        break;
                    case "phase":
                        phase = op.Str(1);
                        break;
                    default:
                    {
                        double dt = op.Double(1);
                        foreach (var mv in op[2].EnumerateArray())
                        {
                            var p = roster.Bodies[mv[0].GetInt32()];
                            p.Pos = ModeJson.Vec(mv[1]);
                            p.Vel = ModeJson.Vec(mv[2]);
                        }
                        if (phase == "play")
                            PatioRules.RoundTick(s, dt, overtime, roster, g);
                        PatioRules.TilesTick(s, dt, phase, g);
                        PatioRules.BumpTick(s, dt, roster);
                        PatioRules.PendingTick(s, dt, roster, g);
                        break;
                    }
                }
                if (s.Log.Any(c => c.Kind == "end"))
                    phase = "post";
                var calls = PatioRulesATests.Calls(s);
                if (kind != "tick" || t % 10 == 0 || calls.Count > 0 || t == ops.Count - 1)
                    steps.Add(new { calls, state = State(s, roster) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        }, Tol.Exact);

        [Test]
        public void Cycle() => Golden.Run("patio_panic", "cycle", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var roster = new PpRoster();
            var s = new PpState();
            bool overtime = false;
            PatioRules.SetupRound(s, roster, 1, false, item.In.Int("extra"), g);
            var steps = new List<object> { new { calls = PatioRulesATests.Calls(s), state = State(s, roster) } };
            var ops = item.In.List("ops");
            for (int t = 0; t < ops.Count; t++)
            {
                if (ops[t][1].GetBoolean())
                {
                    overtime = true;
                    PatioRules.OvertimeBegin(s);
                }
                double dt = ops[t][0].GetDouble();
                PatioRules.RoundTick(s, dt, overtime, roster, g);
                PatioRules.TilesTick(s, dt, "play", g);
                var calls = PatioRulesATests.Calls(s);
                if (t % 20 == 0)
                    steps.Add(new { calls, state = State(s, roster) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
