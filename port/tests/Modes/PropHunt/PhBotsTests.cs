// games/prop_hunt/game.gd prop bots (P4-PH-05) -> port/core/Modes/PropHunt/PhBots.cs,
// against golden/prop_hunt_rules/bots_props (tools/port_export/prop_hunt_rules.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.PropHunt;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.PropHunt
{
    public class PhBotsTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        static object Arg(object a) => a is Vector3 v ? V(v) : a;

        static List<object> Calls(PhEvents ev)
        {
            var calls = new List<object>();
            foreach (var c in ev.Calls)
            {
                switch (c.Kind)
                {
                    case PhCallKind.Respawn: calls.Add(new object[] { "respawn", c.Pid, V(c.Pos) }); break;
                    case PhCallKind.End: calls.Add(new object[] { "end", c.Winners! }); break;
                    case PhCallKind.Knock: calls.Add(new object[] { "knock", c.Pid, c.F }); break;
                    case PhCallKind.Impulse: calls.Add(new object[] { "imp", c.Pid, V(c.Pos) }); break;
                    case PhCallKind.Release: calls.Add(new object[] { "release", c.Pid }); break;
                    case PhCallKind.Fx: calls.Add(new object[] { "fx", c.Text, c.Args!.Select(Arg).ToList() }); break;
                    case PhCallKind.Tell: calls.Add(new object[] { "tell", c.Pid, c.Text }); break;
                    case PhCallKind.Shape: calls.Add(new object[] { "shape", c.Pid, V(c.Pos) }); break;
                    case PhCallKind.ShapeRestore: calls.Add(new object[] { "shape", c.Pid, new double[] { 0, 0, 0 } }); break;
                    case PhCallKind.Turn: calls.Add(new object[] { "turn", c.Pid, c.F }); break;
                    case PhCallKind.Lock: calls.Add(new object[] { "lock", c.Pid, c.Index == 1 }); break;
                    case PhCallKind.Helper: calls.Add(new object[] { "helper", c.Pid }); break;
                }
            }
            foreach (var x in ev.Said)
                calls.Add(new object[] { "say", x.Text, x.Big });
            ev.Calls.Clear();
            ev.Said.Clear();
            return calls;
        }

        static Dictionary<string, object?> State(PhState s) => new Dictionary<string, object?>
        {
            ["brains"] = s.Bs.Select(kv => new object[] { kv.Key,
                kv.Value.Slot == null ? new object[0] : new object[] { kv.Value.Slot.Src, kv.Value.Slot.Kind, V(kv.Value.Slot.Pos) },
                kv.Value.Since, kv.Value.Tick, kv.Value.Stuck, kv.Value.AwayFrom != null, V(kv.Value.AwayFrom ?? Vector3.Zero),
                kv.Value.MovedOn, kv.Value.BoltUntil }).ToList(),
            ["slots"] = s.Slots.Select(kv => new object[] { kv.Key, V(kv.Value) }).ToList(),
            ["disg"] = s.Disg.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
            ["locked"] = s.Locked.Keys(),
        };

        /// <summary>The export's scripted sight ray (prop_hunt_rules.gd _x_los) and BotBrain.aim_error.</summary>
        static bool Los(PhBody p, PhBody q) => GdMath.FPosMod(q.Pos.X * 1.3 + p.Pos.Z * 0.7, 1.0) < 0.6;

        static Vector3 AimError(int pid) => new Vector3((float)(0.1 * (pid % 3)), 0, (float)(-0.05 * (pid % 2))) * 0.8f;

        static List<object[]> HBrains(PhState s) => s.Bs.Select(kv =>
        {
            var b = kv.Value;
            return new object[] { kv.Key, b.Tgt, b.TgtScore, b.Re, b.Since, b.Stuck, b.Tick, b.NoiseT, V(b.Goal), b.Checked.Keys(),
                b.Hot.Select(x => new object[] { x.Key, x.Value }).ToList(), b.Moving.Select(x => new object[] { x.Key, x.Value }).ToList(),
                b.Heard.Select(n => new object[] { V(n.Pos), n.T }).ToList(), b.SeenT, b.NoBall,
                b.Probe == null ? new object[0] : new object[] { b.Probe.Value.Eid, b.Probe.Value.T },
                b.Visited.Select(x => new object[] { x.Key, x.Value }).ToList(), b.SweepI };
        }).ToList();

        [Test]
        public void Hunt() => Golden.Run("prop_hunt_rules", "bots_hunt", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new PhRoster();
            var s = new PhState { Lab = item.In.Str("lab"), Phase = "play", Released = true };
            s.RoundSeeds.Add(item.In.Long("round_seed"));
            foreach (var row in item.In.List("layout"))
                s.Layout.Add(row.EnumerateArray().Select(x => x.GetDouble()).ToArray());
            var skill = new Dictionary<int, double>();
            int k = 0;
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                r.Everyone.Add(pid);
                r.Bodies[pid] = new PhBody { Pid = pid, PName = "P" + k, Pos = ModeJson.Vec(row[1]), Eid = 100 + pid };
                skill[pid] = row[2].GetDouble();
                if (row[3].GetBoolean())
                    s.Its.Add(pid);
                if (row[4].GetInt32() >= 0)
                    s.Disg[pid] = row[4].GetInt32();
                k++;
            }
            foreach (var e in item.In.List("ents"))
            {
                var ent = new PhEnt { Eid = e[0].GetInt32(), Kind = e[1].GetInt32(), Pos = ModeJson.Vec(e[2]), Yaw = e[3].GetDouble() };
                s.Ents[ent.Eid] = ent;
                if (ent.Kind >= 0)
                    s.Decoys.Add(ent.Eid);
                else
                    s.Balls.Add(ent.Eid);
            }
            var ev = new PhEvents();
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                s.Now += 1.0 / 60.0;
                if (op.Str(0) == "world")
                {
                    foreach (var mv in op[1].EnumerateArray())
                    {
                        var p = r.Bodies[mv[0].GetInt32()];
                        p.Pos = ModeJson.Vec(mv[1]);
                        p.Vel = ModeJson.Vec(mv[2]);
                        p.Knocked = mv[3].GetDouble();
                        p.GrabPlayer = 0;
                        p.GrabEnt = mv[4].GetInt32();
                    }
                    int bi = 0;
                    foreach (var bv in op[4].EnumerateArray())
                    {
                        var b = s.Ents[s.Balls[bi++]];
                        b.Vel = ModeJson.Vec(bv);
                        b.Grabbers = 0;
                    }
                    foreach (var np in op[2].EnumerateArray())
                        s.Noises.Add(new PhNoise(ModeJson.Vec(np), s.Now));
                    s.Phase = op.Str(3);
                    steps.Add(new Dictionary<string, object?> { ["frame"] = null, ["brains"] = HBrains(s) });
                    Calls(ev);
                    continue;
                }
                int hp = op.Int(1);
                var fr = PhBots.HuntInput(s, r, hp, pid => skill.TryGetValue(pid, out var v) ? v : 0.5, Los, AimError, g, ev);
                r.Bodies[hp].Pos = ModeJson.Vec(op[2]);
                var calls = ev.Calls.Where(c => c.Kind == PhCallKind.ThrowAt).Select(c => (object)new object[] { "throw_at", c.Pid, V(c.Pos) }).ToList();
                calls.AddRange(Calls(ev));
                steps.Add(new Dictionary<string, object?> { ["frame"] = ModeJson.Frame(fr), ["calls"] = calls, ["brains"] = HBrains(s) });
            }
            return new { steps };
        }, Tol.Exact);

        /// <summary>The export's scripted shape query (prop_hunt_rules.gd _x_blocked_at).</summary>
        static bool Blocked(Vector3 pos) => GdMath.FPosMod(pos.X * 3.1 + pos.Z * 1.7, 1.0) < 0.25;

        [Test]
        public void Props() => Golden.Run("prop_hunt_rules", "bots_props", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new PhRoster();
            var s = new PhState { Lab = item.In.Str("lab"), Phase = "play" };
            var skill = new Dictionary<int, double>();
            s.Its.Add(10);
            r.Everyone.Add(10);
            r.Bodies[10] = new PhBody { Pid = 10, PName = "Hunter", Pos = ModeJson.Vec(item.In.Get("hunter")) };
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                r.Everyone.Add(pid);
                r.Bodies[pid] = new PhBody { Pid = pid, PName = "Kid" + (pid - 30), Pos = ModeJson.Vec(row[1]) };
                skill[pid] = row[2].GetDouble();
            }
            foreach (var e in item.In.List("ents"))
            {
                var ent = new PhEnt { Eid = e[0].GetInt32(), Kind = e[1].GetInt32(), Pos = ModeJson.Vec(e[2]), Yaw = e[3].GetDouble() };
                s.Ents[ent.Eid] = ent;
                s.Decoys.Add(ent.Eid);
            }
            s.Released = item.In.Bool("released0");
            var ev = new PhEvents();
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                s.Now += 1.0 / 60.0;
                if (op.Str(0) == "world")
                {
                    foreach (var mv in op[1].EnumerateArray())
                    {
                        var p = r.Bodies[mv[0].GetInt32()];
                        p.Pos = ModeJson.Vec(mv[1]);
                        p.Vel = ModeJson.Vec(mv[2]);
                    }
                    s.Released = op[2].GetBoolean();
                    s.LastTaunt[op.Int(3)] = s.Now;
                    var st = State(s);
                    st["frame"] = null;
                    steps.Add(st);
                    Calls(ev);
                    continue;
                }
                int bp = op.Int(1);
                var body = r.Bodies[bp];
                var fr = PhBots.PropInput(s, r, bp, pid => skill.TryGetValue(pid, out var v) ? v : 0.5, Blocked, g);
                if (fr != null)
                {
                    if (op[3].GetBoolean())
                        body.Aim = fr.Value.Aim;
                    s.Inputs[bp] = new PhInput { B = (int)fr.Value.Held, M = fr.Value.Move };
                    PhRules.FilterInputs(s, r, g, ev);
                }
                body.Pos = ModeJson.Vec(op[2]);
                var step = State(s);
                step["frame"] = ModeJson.Frame(fr);
                step["calls"] = Calls(ev);
                steps.Add(step);
            }
            return new { steps };
        }, Tol.Exact);
    }
}
