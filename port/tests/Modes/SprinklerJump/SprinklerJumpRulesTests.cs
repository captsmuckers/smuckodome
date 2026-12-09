// games/sprinkler_jump/game.gd (pure parts) -> port/core/Modes/SprinklerJump/SprinklerJumpRules.cs,
// against golden/sprinkler_jump (tools/port_export/sprinkler_jump.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.SprinklerJump;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.SprinklerJump
{
    public class SprinklerJumpRulesTests
    {
        static SjCfg CfgNamed(string name) => SprinklerJumpRules.RoundsCfg.First(c => c.Name == name);

        [Test]
        public void Consts() => Golden.Run("sprinkler_jump", "consts", item => new
        {
            arm_r = SprinklerJumpRules.ArmR,
            yard_r = SprinklerJumpRules.YardR,
            hub_r = SprinklerJumpRules.HubR,
            hub_h = SprinklerJumpRules.HubH,
            low_y = SprinklerJumpRules.LowY,
            pipe_r = SprinklerJumpRules.PipeR,
            low_top = SprinklerJumpRules.LowTop,
            high_y = SprinklerJumpRules.HighY,
            high_bot = SprinklerJumpRules.HighBot,
            body_r = SprinklerJumpRules.BodyR,
            half_h = SprinklerJumpRules.HalfH,
            step = SprinklerJumpRules.Step,
            overtime = SprinklerJumpRules.Overtime,
            ot_step = SprinklerJumpRules.OtStep,
            ot_add = SprinklerJumpRules.OtAdd,
            ot_cap = SprinklerJumpRules.OtCap,
            grace = SprinklerJumpRules.Grace,
            buzzer_step = SprinklerJumpRules.BuzzerStep,
            buzzer_add = SprinklerJumpRules.BuzzerAdd,
            buzzer_cap = SprinklerJumpRules.BuzzerCap,
            warn = SprinklerJumpRules.Warn,
            spin_accel = SprinklerJumpRules.SpinAccel,
            out_delay = SprinklerJumpRules.OutDelay,
            porch = ModeJson.V3(SprinklerJumpRules.Porch),
            rounds_cfg = SprinklerJumpRules.RoundsCfg.Select(c => new object[] { c.Arms, c.W0, c.Step, c.Cap, c.Rev, c.Name }).ToList(),
            puddles = SprinklerJumpRules.Puddles,
            bot_names = SprinklerJumpRules.BotNames,
            round_time = SprinklerJumpRules.RoundTime,
            kill_y = SprinklerJumpRules.KillY,
        });

        [Test]
        public void Spawn() => Golden.Run("sprinkler_jump", "spawn", item => new
        {
            pos = ModeJson.V3(SprinklerJumpRules.RoundSpawn(item.In.Int("i"), item.In.Int("n"))),
        }, Tol.Float32);

        [Test]
        public void ArmsAndBanner() => Golden.Run("sprinkler_jump", "arms", item =>
        {
            bool has = item.In.Bool("has");
            string arms = item.In.Str("arms");
            return new
            {
                arms = SprinklerJumpRules.Arms(has ? arms : "low").Select(a => new object[] { a.Offset, a.High }).ToList(),
                banner = SprinklerJumpRules.RoundBanner(item.In.Int("round_n"), has ? "N" + arms : ""),
            };
        });

        [Test]
        public void Eta() => Golden.Run("sprinkler_jump", "eta", item =>
        {
            var s = new SjState { Ang = item.In.Double("ang"), Omega = item.In.Double("omega") };
            return new { eta = SprinklerJumpRules.Eta(s, item.In.Double("phi"), item.In.Get("a")[0].GetDouble()) };
        });

        [Test]
        public void Schedule() => Golden.Run("sprinkler_jump", "schedule", item =>
        {
            var s = new SjState { Cfg = SprinklerJumpRules.RoundsCfg[item.In.Int("round") - 1] };
            s.TargetW = s.Cfg.W0;
            bool overtime = false;
            int arms = 0;
            var steps = new List<object>();
            foreach (double dt in item.In.DoubleList("dts"))
            {
                if (dt < 0.0)
                {
                    overtime = true;
                    if (SprinklerJumpRules.OvertimeBegin(s))
                        arms += 1;
                    continue;
                }
                var ev = new SjEvents();
                s.Clock += dt;
                s.TickDt = dt;
                SprinklerJumpRules.ScheduleTick(s, overtime, ev);
                steps.Add(new object[] { s.TargetW, s.SpinDir, s.Events, s.NextT, s.OtFirst, s.Warned, s.NextKind, s.BuzzT,
                    ev.Said.Select(x => new object[] { x.Text, x.Big }).ToList(), s.Cfg.Arms, s.Cfg.Rev, arms });
            }
            return new { steps };
        });

        static List<object> Calls(SjEvents ev)
        {
            var calls = new List<object>();
            foreach (var c in ev.Calls)
            {
                switch (c.Kind)
                {
                    case SjCallKind.Respawn:
                        calls.Add(new object[] { "respawn", c.Pid, ModeJson.V3(c.Pos) });
                        break;
                    case SjCallKind.End:
                        calls.Add(new object[] { "end", c.Winners! });
                        break;
                    default:
                        calls.Add(new object[] { "imp", c.Pid, ModeJson.V3(c.Pos) });
                        calls.Add(new object[] { "knock", c.Pid, 3.0 });
                        break;
                }
            }
            foreach (var s in ev.Said)
                calls.Add(new object[] { "say", s.Text, s.Big });
            ev.Calls.Clear();
            ev.Said.Clear();
            return calls;
        }

        static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static object State(SjState s, SjRoster roster, int armsSpawned) => new
        {
            cfg = s.Cfg.Name,
            arms_cfg = s.Cfg.Arms,
            rev = s.Cfg.Rev,
            ang = s.Ang,
            prev_ang = s.PrevAng,
            omega = s.Omega,
            target_w = s.TargetW,
            spin_dir = s.SpinDir,
            clock = s.Clock,
            events = s.Events,
            next_t = s.NextT,
            ot_first = s.OtFirst,
            warned = s.Warned,
            next_kind = s.NextKind,
            spray_t = s.SprayT,
            travel = s.Travel,
            buzz_t = s.BuzzT,
            tick_dt = s.TickDt,
            @out = s.Out.Keys(),
            pending = Pairs(s.Pending),
            hit = s.HitThisTick.ToList(),
            shove = s.LastShove.Select(kv => new object[] { kv.Key, kv.Value.Shover, kv.Value.Clock }).ToList(),
            cleared = Pairs(s.Cleared),
            shoves_in = Pairs(s.ShovesIn),
            first_out = Pairs(s.FirstOut),
            hits = s.HitsTotal,
            ducked = s.Ducked,
            ot_rounds = s.OtRounds,
            start_clear = s.StartClear.ToList(),
            arms_spawned = armsSpawned,
            eliminated = roster.Bodies.Select(kv => new object[] { kv.Key, kv.Value.Eliminated }).ToList(),
        };

        [Test]
        public void Sessions() => Golden.Run("sprinkler_jump", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            int roundN = item.In.Int("round_n");
            var roster = new SjRoster();
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                roster.Everyone.Add(pid);
                if (kind == 0)
                    roster.Names[pid] = nm;
                if (kind != 3)
                    roster.Bodies[pid] = new SjBody { Pid = pid, PName = kind == 1 ? nm : "", Pos = ModeJson.Vec(row[3]) };
            }
            var s = new SjState();
            var ev = new SjEvents();
            string phase = "play";
            bool overtime = false;
            SprinklerJumpRules.SetupRound(s, roundN, roster, g);
            int arms = 1;   // setup_round spawns the arm
            var steps = new List<object> { new { calls = Calls(ev), state = State(s, roster, arms) } };
            var ops = item.In.List("ops");
            for (int t = 0; t < ops.Count; t++)
            {
                var op = ops[t];
                string kind = op.Str(0);
                switch (kind)
                {
                    case "slap":
                        SprinklerJumpRules.OnSlap(s, op.Int(1), op.Int(2));
                        break;
                    case "fell":
                        SprinklerJumpRules.OnPlayerFell(s, roster.Bodies[op.Int(1)], phase, g, ev);
                        break;
                    case "join":
                    {
                        int pid = op.Int(1);
                        roster.Everyone.Add(pid);
                        var b = new SjBody { Pid = pid, PName = "J" + GdFormat.Str(pid - 60), Pos = ModeJson.Vec(op[2]) };
                        roster.Bodies[pid] = b;
                        SprinklerJumpRules.OnPlayerSpawned(s, b, roundN, phase, g, ev);
                        break;
                    }
                    case "ot":
                        overtime = true;
                        if (SprinklerJumpRules.OvertimeBegin(s))
                            arms += 1;
                        break;
                    case "phase":
                        phase = op.Str(1);
                        break;
                    default:
                    {
                        double dt = op.Double(1);
                        foreach (var mv in op[2].EnumerateArray())
                            roster.Bodies[mv[0].GetInt32()].Pos = ModeJson.Vec(mv[1]);
                        if (phase == "play")
                            SprinklerJumpRules.RoundTick(s, dt, overtime, roster, g, ev);
                        SprinklerJumpRules.SpinTick(s, phase, dt);
                        SprinklerJumpRules.PendingTick(s, dt, roster, g, ev);
                        break;
                    }
                }
                if (ev.Calls.Any(c => c.Kind == SjCallKind.End))
                    phase = "post";
                var calls = Calls(ev);
                if (kind != "tick" || t % 10 == 0 || calls.Count > 0 || t == ops.Count - 1)
                    steps.Add(new { calls, state = State(s, roster, arms) });
                else
                    steps.Add(new { calls });
            }
            return new { steps };
        }, Tol.Exact);

        [Test]
        public void Bots() => Golden.Run("sprinkler_jump", "bots", item =>
        {
            var s = new SjState { Cfg = CfgNamed(item.In.Str("cfg")), Ang = item.In.Double("ang"), Omega = item.In.Double("omega") };
            var roster = new SjRoster();
            foreach (var row in item.In.List("bodies"))
            {
                int pid = row[0].GetInt32();
                roster.Bodies[pid] = new SjBody { Pid = pid, Pos = ModeJson.Vec(row[1]), SlapCd = row[2].GetDouble() };
                if (row[3].GetBoolean())
                    s.Out[pid] = true;
            }
            var f = SprinklerJumpRules.BotInput(s, item.In.Int("pid"), item.In.Double("t"), item.In.Str("phase"), roster,
                item.In.Double("skill"), false);
            return new { frame = ModeJson.Frame(f) };
        }, Tol.Float32);

        [Test]
        public void Unstuck() => Golden.Run("sprinkler_jump", "unstuck", item =>
        {
            var s = new SjState();
            if (item.In.Bool("out"))
                s.Out[5] = true;
            if (item.In.Bool("pending"))
                s.Pending[5] = 1.0;
            return new { msg = SprinklerJumpRules.UnstuckAllowed(s, 5, item.In.Bool("eliminated"), item.In.Str("phase")) };
        });
    }
}
