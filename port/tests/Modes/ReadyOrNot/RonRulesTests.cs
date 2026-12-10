// games/ready_or_not/game.gd (pure parts) -> port/core/Modes/ReadyOrNot/RonRules.cs,
// against golden/ready_or_not (tools/port_export/ready_or_not.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.ReadyOrNot;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.ReadyOrNot
{
    public class RonRulesTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        [Test]
        public void Consts() => Golden.Run("ready_or_not", "consts", item => new
        {
            round_time = RonRules.RoundTime,
            headstart = RonRules.Headstart,
            rustle_speed = RonRules.RustleSpeed,
            rustle_r = RonRules.RustleR,
            step_speed = RonRules.StepSpeed,
            step_r = RonRules.StepR,
            noise_cd = RonRules.NoiseCd,
            talk_level = RonRules.TalkLevel,
            talk_r = RonRules.TalkR,
            bot_see_r = RonRules.BotSeeR,
            bot_touch_r = RonRules.BotTouchR,
            sheet_see_r = RonRules.SheetSeeR,
            tramp_vy = RonRules.TrampVy,
            half_x = RonRules.HalfX,
            z_n = RonRules.ZN,
            z_s = RonRules.ZS,
            count_z = RonRules.CountZ,
            count_x = RonRules.CountX,
            bushes = RonRules.Bushes,
            hedge = V(RonRules.Hedge),
            hedge_size = V(RonRules.HedgeSize),
            shed = V(RonRules.Shed),
            shed_size = V(RonRules.ShedSize),
            tree = V(RonRules.Tree),
            deck_y = RonRules.DeckY,
            deck_half = RonRules.DeckHalf,
            tramp = V(RonRules.Tramp),
            tramp_r = RonRules.TrampR,
            tramp_top = RonRules.TrampTop,
            pool = V(RonRules.Pool),
            pool_r = RonRules.PoolR,
            sheets_z = RonRules.SheetsZ,
            sheets_x = RonRules.SheetsX,
            sofa = V(RonRules.Sofa),
            spots = RonRules.Spots.Select(s => new object[] { s.X, s.Z, s.ViaX, s.ViaZ, s.Kind }).ToList(),
            round_time_init = RonRules.RoundTime,
            cam_dist = RonRules.CamDist,
            cam_pitch = RonRules.CamPitch,
            spawn_center = V(RonRules.SpawnCenter),
            kill_y = RonRules.KillY,
        });

        [Test]
        public void Geom() => Golden.Run("ready_or_not", "geom", item =>
        {
            switch (item.In.Str("kind"))
            {
                case "cover":
                {
                    string cov = RonRules.CoverAt(ModeJson.Vec(item.In.Get("pos")));
                    return (object)new { cover = cov, leafy = RonRules.Leafy(cov) };
                }
                case "count":
                    return new { pos = V(RonRules.CountSpot(item.In.IntList("its").Count, item.In.Int("k"))) };
                case "spawn":
                    return new { pos = V(RonRules.RoundSpawn(item.In.IntList("its"), item.In.Str("lab"), item.In.Int("pid"), item.In.Int("i"))) };
                case "patio":
                    return new { pos = V(RonRules.PatioSpot(item.In.Int("i"))) };
                default:
                    return new { pos = V(RonRules.SpotPos(item.In.Int("i"))), via = V(RonRules.SpotVia(item.In.Int("i"))) };
            }
        }, Tol.Exact);

        [Test]
        public void Lines() => Golden.Run("ready_or_not", "lines", item =>
        {
            var r = new RonRoster();
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                r.Everyone.Add(pid);
                if (kind == 0)
                    r.Names[pid] = nm;
                if (kind != 2)
                    r.Bodies[pid] = new RonBody { Pid = pid, PName = kind == 1 ? nm : "" };
            }
            var s = new RonState
            {
                Phase = item.In.Str("phase"),
                Released = item.In.Bool("released"),
                PlayT = item.In.Double("play_t"),
                PhaseT = item.In.Double("phase_t"),
                Its = item.In.IntList("its").ToList(),
                Found = item.In.IntList("found").ToList(),
            };
            var uns = r.Bodies.Keys().Select(pid => new object[] { pid, RonRules.UnstuckAllowed(s, pid), RonRules.FreezeInCountdown(s, pid) }).ToList();
            return new { timeout = RonRules.TimeoutWinners(s, r), lines = RonRules.RoundLines(s, r), hiding = RonRules.Hiding(s), unstuck = uns };
        });

        static List<object> Calls(RonEvents ev)
        {
            var calls = new List<object>();
            foreach (var c in ev.Calls)
            {
                switch (c.Kind)
                {
                    case RonCallKind.Respawn: calls.Add(new object[] { "respawn", c.Pid, V(c.Pos) }); break;
                    case RonCallKind.End: calls.Add(new object[] { "end", c.Winners! }); break;
                    case RonCallKind.Sound: calls.Add(new object[] { "sound", c.Text, V(c.Pos), c.F, c.F2 }); break;
                    case RonCallKind.Puff: calls.Add(new object[] { "fx", "_c_puff", new object[] { V(c.Pos), c.Text } }); break;
                    case RonCallKind.Noise: calls.Add(new object[] { "fx", "_c_noise", new object[] { c.Text, V(c.Pos) } }); break;
                    case RonCallKind.Knock: calls.Add(new object[] { "knock", c.Pid, c.F }); break;
                    case RonCallKind.Release: calls.Add(new object[] { "release", c.Pid }); break;
                }
            }
            foreach (var x in ev.Said)
                calls.Add(new object[] { "say", x.Text, x.Big });
            ev.Calls.Clear();
            ev.Said.Clear();
            return calls;
        }

        static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static object State(RonState s, RonRoster r) => new
        {
            found = s.Found.ToList(),
            play_t = s.PlayT,
            released = s.Released,
            noise_cd = Pairs(s.NoiseCd),
            noises = s.Noises.Select(n => new object[] { V(n.Pos), n.T }).ToList(),
            bs = s.Bs.Select(kv => new object[] { kv.Key, kv.Value.Spot, kv.Value.Leg, kv.Value.FleeFrom, kv.Value.Re, kv.Value.Tgt,
                V(kv.Value.Goal), kv.Value.Visited.Select(V).ToList(), kv.Value.Stuck, kv.Value.NoiseT }).ToList(),
            taken = Pairs(s.Taken),
            tramp_cd = Pairs(s.TrampCd),
            now = s.Now,
            tags_by = Pairs(s.TagsBy),
            survived = Pairs(s.Survived),
            rustles = Pairs(s.Rustles),
            first_found = Pairs(s.FirstFound),
            side = new[] { s.SideIt, s.SideCrowd },
            lab_m = s.LabM.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
            phase = s.Phase,
            bodies = r.Bodies.Select(kv => new object[] { kv.Key, V(kv.Value.Vel), kv.Value.Knocked, V(kv.Value.Facing), kv.Value.GrabTarget != null }).ToList(),
        };

        [Test]
        public void Sessions() => Golden.Run("ready_or_not", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new RonRoster();
            var s = new RonState { Phase = item.In.Str("phase") };
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                r.Everyone.Add(pid);
                if (pid < 30)
                    s.Its.Add(pid);
                if (kind == 0)
                    r.Names[pid] = nm;
                if (kind != 3)
                    r.Bodies[pid] = new RonBody { Pid = pid, PName = kind == 1 ? nm : "", Pos = ModeJson.Vec(row[3]) };
            }
            var ev = new RonEvents();
            RonRules.SetupRound(s);
            var steps = new List<object> { new { calls = Calls(ev), state = State(s, r) } };
            var ops = item.In.List("ops");
            var los = new Dictionary<int, bool>();
            for (int t = 0; t < ops.Count; t++)
            {
                var op = ops[t];
                string kind = op.Str(0);
                var st = new Dictionary<string, object?>();
                switch (kind)
                {
                    case "fell":
                        RonRules.OnPlayerFell(op.Int(1), g, ev);
                        break;
                    case "bot":
                        los.Clear();
                        foreach (var l in op[3].EnumerateArray())
                            los[l[0].GetInt32()] = l[1].GetBoolean();
                        st["frame"] = ModeJson.Frame(RonRules.BotInput(s, r, op.Int(1), op[2].GetDouble(),
                            (sk, h) => !los.TryGetValue(h.Pid, out bool v) || v, g));
                        break;
                    case "phase":
                        s.Phase = op.Str(1);
                        s.PhaseT = op[2].GetDouble();
                        break;
                    case "join":
                    {
                        int pid = op.Int(1);
                        r.Everyone.Add(pid);
                        r.Bodies[pid] = new RonBody { Pid = pid, PName = "J" + t, Pos = ModeJson.Vec(op[2]) };
                        RonRules.OnPlayerSpawned(s, r, pid, ev);
                        break;
                    }
                    default:
                    {
                        double dt = op[1].GetDouble();
                        foreach (var mv in op[2].EnumerateArray())
                        {
                            var p = r.Bodies[mv[0].GetInt32()];
                            p.Pos = ModeJson.Vec(mv[1]);
                            p.Vel = ModeJson.Vec(mv[2]);
                            p.Knocked = mv[3].GetDouble();
                            p.InVehicle = mv[4].GetBoolean();
                            p.Facing = ModeJson.Vec(mv[5]);
                            int gt = mv[6].GetInt32();
                            p.GrabTarget = gt == -2 ? (int?)null : gt;
                            p.Voice = mv[7].GetDouble();
                            s.Inputs[p.Pid] = new RonInput { B = mv[8].GetInt32(), M = ModeJson.Vec2(mv[9]) };
                        }
                        s.Now += dt;
                        RonRules.HoldSeekers(s, r, ev);
                        st["held"] = s.Its.Select(pid =>
                        {
                            var inp = s.Inputs.Get(pid, null!);
                            return new object[] { pid, inp?.B ?? -1, ModeJson.V2(inp?.M ?? new Vector2(9, 9)) };
                        }).ToList();
                        if (s.Phase == "play")
                            RonRules.RoundTick(s, r, dt, ev);
                        break;
                    }
                }
                var calls = Calls(ev);
                foreach (var c in calls)
                    if (((object[])c)[0] as string == "end")
                        s.Phase = "post";   // (the round machine ends the round; the export continues in "post")
                var step = new Dictionary<string, object?> { ["calls"] = calls };
                foreach (var kv in st)
                    step[kv.Key] = kv.Value;
                if (kind != "tick" || t % 10 == 0 || t == ops.Count - 1)
                    step["state"] = State(s, r);
                steps.Add(step);
            }
            return new { steps };
        }, Tol.Exact);
    }
}
