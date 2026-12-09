// Card 95: games/fuse_box/game.gd pure parts, part B (setup_round, panels, turns, zaps, buttons, the fence, overtime,
// the round end) -> port/core/Modes/FuseBox/FuseRules.cs, against golden/fuse_box sessions
// (tools/port_export/fuse_box.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.FuseBox;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.FuseBox
{
    public class FuseRulesBTests
    {
        static List<object[]> P<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static List<object> Calls(FbState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "respawn": o.Add(new object[] { "respawn", c.A, ModeJson.V3(c.V) }); break;
                    case "knock": o.Add(new object[] { "knock", c.A, c.X }); break;
                    case "imp": o.Add(new object[] { "imp", c.A, ModeJson.V3(c.V) }); break;
                    case "end": o.Add(new object[] { "end", c.W! }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        static object State(FbState s, FbRoster r) => new
        {
            panels = s.Panels.Select(p => new object[] { p.On, p.N, p.Bad, p.Flipped.ToList(), p.Pid, p.T, p.Tt, (int)p.Stage, p.St, p.Lever, p.By, p.Msg }).ToList(),
            queue = s.Queue.ToList(),
            @out = s.Out.Keys(),
            hold = P(s.Hold),
            last_turn = P(s.LastTurn),
            think = P(s.BotThink),
            clock = s.Clock,
            first_zap = s.FirstZapDone,
            safe = P(s.SafeFlips),
            fried = P(s.Fried),
            first_out = P(s.FirstOut),
            slow = P(s.TooSlow),
            turns = s.Turns,
            fenced = s.Fenced,
            zaps = s.Zaps,
            round_safe = P(s.RoundSafe),
            doubles = s.Doubles,
            ot = s.OtRounds,
            presses = s.Presses,
            lens = s.RoundLens.ToList(),
            phase = s.M.Phase,
            bodies = r.Bodies.Select(kv => new object[] { kv.Key, kv.Value.Eliminated, ModeJson.V3(kv.Value.Facing) }).ToList(),
        };

        [Test]
        public void Sessions() => Golden.Run("fuse_box", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new FbRoster();
            int j = 0;
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                r.Bodies[pid] = new FbBody { Pid = pid, PName = kind == 1 ? nm : "", Pos = FuseRules.BleacherSpot(j++) };
                if (kind == 0)
                    r.Names[pid] = nm;
                if (row[3].GetBoolean())
                    r.Everyone.Add(pid);
            }
            var s = new FbState();
            s.M.RoundLeft = item.In.Double("round_time");
            FuseRules.SetupRound(s, r, g);
            var steps = new List<object> { new { calls = Calls(s), state = State(s, r) } };
            var ops = item.In.List("ops");
            var bodies = r.Bodies.Values();
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                double dt = op.Double("dt");
                s.M.RoundLeft = op.Double("rl");
                if (op.Has("ot"))
                {
                    s.M.Overtime = true;
                    FuseRules.OvertimeBegin(s, r, g);
                }
                var presses = op.List("presses");
                foreach (var pr in presses)
                    FuseRules.OnButton(s, pr[0].GetInt32(), pr[1].GetString()!);
                int b = 0;
                foreach (var pos in op.Get("pos").EnumerateArray())
                    bodies[b++].Pos = ModeJson.Vec(pos);
                if (op.Has("fell"))
                    FuseRules.OnPlayerFell(s, r, r.Bodies[op.Int("fell")], g);
                else if (op.Has("spawned"))
                    FuseRules.OnPlayerSpawned(s, r.Bodies[op.Int("spawned")]);
                if (s.M.Phase == "play")
                    FuseRules.RoundTick(s, r, dt, g);
                FuseRules.FenceTick(s, r, dt, g);
                var calls = Calls(s);
                bool big = presses.Count > 0 || calls.Any(c => (string)((object[])c)[0] != "respawn");
                if (k % 10 == 0 || big)
                    steps.Add(new { calls, state = State(s, r) });
                else
                    steps.Add(new { calls });
            }
            var tw = FuseRules.TimeoutWinners(s, r);
            return new
            {
                steps,
                end = new { timeout = tw, pick = FuseRules.OvertimePick(s, r, r.Everyone),
                    unstuck = bodies.Select(p => FuseRules.UnstuckAllowed(s, p.Pid)).ToList(), lens = s.RoundLens.ToList() },
            };
        }, Tol.Exact);
    }
}
