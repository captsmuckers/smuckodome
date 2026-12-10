// games/hose_down/game.gd (pure parts) -> port/core/Modes/HoseDown/HoseRules.cs,
// against golden/hose_down (tools/port_export/hose_down.gd).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.HoseDown;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.HoseDown
{
    public class HoseRulesTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        [Test]
        public void Consts() => Golden.Run("hose_down", "consts", item => new
        {
            round_time = HoseRules.RoundTime,
            tank = HoseRules.Tank,
            refill = HoseRules.Refill,
            dry_resume = HoseRules.DryResume,
            stream_speed = HoseRules.StreamSpeed,
            range = HoseRules.Range,
            assist_r = HoseRules.AssistR,
            hose_force = HoseRules.HoseForce,
            hose_lift = HoseRules.HoseLift,
            splash_r = HoseRules.SplashR,
            ko_after = HoseRules.KoAfter,
            ko_t = HoseRules.KoT,
            soak_max = HoseRules.SoakMax,
            soak_decay = HoseRules.SoakDecay,
            bal_max = HoseRules.BalMax,
            bal_regen = HoseRules.BalRegen,
            bal_cd = HoseRules.BalCd,
            bal_r = HoseRules.BalR,
            bal_soak = HoseRules.BalSoak,
            bal_ko = HoseRules.BalKo,
            tramp_vy = HoseRules.TrampVy,
            ring_r = HoseRules.RingR,
            half_x = HoseRules.HalfX,
            gate_z = HoseRules.GateZ,
            pen_z = HoseRules.PenZ,
            house_z = HoseRules.HouseZ,
            house_back = HoseRules.HouseBack,
            house_half = HoseRules.HouseHalf,
            roof_y = HoseRules.RoofY,
            roof_front = HoseRules.RoofFront,
            bell = V(HoseRules.Bell),
            tramp = V(HoseRules.Tramp),
            tramp_r = HoseRules.TrampR,
            tramp_top = HoseRules.TrampTop,
            it_slots = HoseRules.ItSlots,
            lanes = HoseRules.Lanes.Select(l => l.Select(w => new object[] { w.X, w.Z, w.Cover }).ToList()).ToList(),
            balloon_cols = HoseRules.BalloonCols.Select(c => c.Select(x => (double)x).ToArray()).ToList(),
            round_time_init = HoseRules.RoundTime,
            kill_y = HoseRules.KillY,
            cam_dist = HoseRules.CamDist,
            cam_pitch = HoseRules.CamPitch,
            spawn_center = V(HoseRules.SpawnCenter),
        });

        [Test]
        public void Geom() => Golden.Run("hose_down", "geom", item =>
        {
            switch (item.In.Str("kind"))
            {
                case "gate":
                    return (object)new { pos = V(HoseRules.GateSpot(item.In.Int("i"))) };
                case "arc":
                {
                    var n = ModeJson.Vec(item.In.Get("n"));
                    var t = ModeJson.Vec(item.In.Get("t"));
                    return new { pts = HoseRules.ArcPoints(n, t).Select(V).ToList(), vel = V(HoseRules.ArcVel(n, t)) };
                }
                case "push":
                    return new { dir = V(HoseRules.PushDir(ModeJson.Vec(item.In.Get("v")))) };
                default:
                    return new { pos = V(HoseRules.RoundSpawn(item.In.IntList("its"), item.In.Int("pid"), item.In.Int("i"))) };
            }
        }, Tol.Exact);

        [Test]
        public void Target() => Golden.Run("hose_down", "target", item =>
        {
            var r = new HdRoster();
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                string nm = row[2].GetString()!;
                r.Everyone.Add(pid);
                if (kind == 0)
                    r.Names[pid] = nm;
                if (kind == 0 || kind == 1)
                    r.Bodies[pid] = new HdBody { Pid = pid, PName = kind == 1 ? nm : "" };
            }
            var s = new HdState { Its = item.In.IntList("its").ToList() };
            HoseRules.CalcTarget(s, r);
            s.Rang = item.In.IntList("rang").ToList();
            return new
            {
                target = s.Target,
                lines = HoseRules.RoundLines(s, r),
                timeout = HoseRules.TimeoutWinners(s, r),
                crowd = HoseRules.CrowdIds(s, r),
            };
        });

        static List<object> Calls(HdEvents ev)
        {
            var calls = new List<object>();
            var balloons = new List<object>();
            foreach (var c in ev.Calls)
            {
                switch (c.Kind)
                {
                    case HdCallKind.Respawn: calls.Add(new object[] { "respawn", c.Pid, V(c.Pos) }); break;
                    case HdCallKind.End: calls.Add(new object[] { "end", c.Winners! }); break;
                    case HdCallKind.Points: calls.Add(new object[] { "points", c.Pid, c.F }); break;
                    case HdCallKind.Sound: calls.Add(new object[] { "sound", c.Text, V(c.Pos), c.F, c.F2 }); break;
                    case HdCallKind.Spray: calls.Add(new object[] { "spray", c.Pid, V(c.Pos), V(c.Vec), c.F }); break;
                    case HdCallKind.Force: calls.Add(new object[] { "force", c.Pid, V(c.Vec) }); break;
                    case HdCallKind.Impulse: calls.Add(new object[] { "imp", c.Pid, V(c.Vec) }); break;
                    case HdCallKind.Knock: calls.Add(new object[] { "knock", c.Pid, c.F }); break;
                    case HdCallKind.Balloon:
                        balloons.Add(new object[] { "balloon", V(c.Pos), V(c.Vec), HoseRules.BalloonCols[c.Index].Select(x => (double)x).ToArray() });
                        break;
                    case HdCallKind.Fx: break;   // (the export's game.fx records nothing)
                }
            }
            calls.AddRange(balloons);
            foreach (var x in ev.Said)
                calls.Add(new object[] { "say", x.Text, x.Big });
            ev.Calls.Clear();
            ev.Said.Clear();
            return calls;
        }

        static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static object State(HdState s, HdRoster r) => new
        {
            hs = s.Hs.Select(kv => new object[] { kv.Key, kv.Value.Tank, kv.Value.Dry, kv.Value.Bal, kv.Value.BalT, kv.Value.Cd,
                kv.Value.Prev, kv.Value.Pressed, kv.Value.On, V(kv.Value.Tgt), V(kv.Value.End), kv.Value.Slot }).ToList(),
            soak = Pairs(s.Soak),
            cont = Pairs(s.Cont),
            wet_now = s.WetNow.Keys(),
            prev_b = Pairs(s.PrevB),
            tramp_cd = Pairs(s.TrampCd),
            bs = s.Bs.Select(kv => kv.Value.IsIt
                ? new object[] { kv.Key, "it", kv.Value.Tgt, kv.Value.Re, V(kv.Value.Jit) }
                : new object[] { kv.Key, "run", kv.Value.Lane, kv.Value.Wp, kv.Value.Wait, V(kv.Value.Last), kv.Value.Stuck, kv.Value.Side }).ToList(),
            rang = s.Rang.ToList(),
            target = s.Target,
            rings_by = Pairs(s.RingsBy),
            hosed = Pairs(s.Hosed),
            balloon_hits = Pairs(s.BalloonHits),
            soaked_n = Pairs(s.SoakedN),
            bounces = Pairs(s.Bounces),
            tot_rings = s.TotRings,
            tot_soaks = s.TotSoaks,
            lab_m = s.LabM.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
            bodies = r.Bodies.Select(kv => new object[] { kv.Key, V(kv.Value.Vel), kv.Value.Knocked, V(kv.Value.Facing), kv.Value.SlapCd }).ToList(),
        };

        static Vector3 Aim(HdBody p, Vector3 a, bool assist) =>
            p.Pos + a * 8.0f + (assist ? new Vector3(0.5f, 0, 0) : Vector3.Zero);

        [Test]
        public void Sessions() => Golden.Run("hose_down", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new HdRoster();
            var s = new HdState { RoundN = item.In.Int("round_n") };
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
                    r.Bodies[pid] = new HdBody { Pid = pid, PName = kind == 1 ? nm : "", Pos = ModeJson.Vec(row[3]) };
            }
            var ev = new HdEvents();
            HoseRules.SetupRound(s, r);
            var steps = new List<object> { new { calls = Calls(ev), state = State(s, r) } };
            var ops = item.In.List("ops");
            for (int t = 0; t < ops.Count; t++)
            {
                var op = ops[t];
                string kind = op.Str(0);
                object? frame = null;
                List<object>? itB = null;
                switch (kind)
                {
                    case "wet":
                        HoseRules.Wet(s, r, r.Bodies[op.Int(1)], ModeJson.Vec(op[2]), op[3].GetDouble(), op[4].GetDouble(), op.Int(5), g, ev);
                        break;
                    case "splat":
                        HoseRules.OnSplat(s, r, op[3].GetBoolean(), op.Int(1), ModeJson.Vec(op[2]), g, ev);
                        break;
                    case "fell":
                        HoseRules.OnPlayerFell(s, op.Int(1), g, ev);
                        break;
                    case "bot":
                        frame = ModeJson.Frame(HoseRules.BotInput(s, r, op.Int(1), op[2].GetDouble(), op[3].GetBoolean(), g));
                        break;
                    case "phase":
                        s.Phase = op.Str(1);
                        break;
                    case "join":
                    {
                        int pid = op.Int(1);
                        r.Everyone.Add(pid);
                        r.Bodies[pid] = new HdBody { Pid = pid, PName = "J" + t, Pos = ModeJson.Vec(op[2]) };
                        HoseRules.OnPlayerSpawned(s, r, pid, ev);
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
                            p.Aim = ModeJson.Vec(mv[5]);
                            p.SlapCd = mv[6].GetDouble();
                            s.Inputs[p.Pid] = new HdInput { B = mv[7].GetInt32(), A = mv[8].ValueKind == JsonValueKind.Null ? (Vector3?)null : ModeJson.Vec(mv[8]) };
                        }
                        HoseRules.ItInputs(s, r);
                        itB = s.Hs.Keys().Select(pid => (object)new object[] { pid, s.Inputs.Get(pid, null!)?.B ?? -1 }).ToList();
                        if (s.Phase == "play")
                            HoseRules.RoundTick(s, r, dt, Aim, g, ev);
                        break;
                    }
                }
                var st = new Dictionary<string, object?> { ["calls"] = Calls(ev) };
                if (kind == "bot")
                    st["frame"] = frame;
                if (itB != null)
                    st["it_b"] = itB;
                if (kind != "tick" || t % 10 == 0 || t == ops.Count - 1)
                    st["state"] = State(s, r);
                steps.Add(st);
            }
            return new { steps };
        }, Tol.Exact);
    }
}
