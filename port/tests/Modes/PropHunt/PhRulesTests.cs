// games/prop_hunt/game.gd (pure game rules) -> port/core/Modes/PropHunt/PhRules.cs,
// against golden/prop_hunt_rules (tools/port_export/prop_hunt_rules.gd).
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
    public class PhRulesTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        [Test]
        public void Consts() => Golden.Run("prop_hunt_rules", "consts", item => new
        {
            round_time = PhRules.RoundTime,
            headstart = PhRules.Headstart,
            taunt_t = PhRules.TauntT,
            taunt_fast = PhRules.TauntFast,
            late_t = PhRules.LateT,
            taunt_min_gap = PhRules.TauntMinGap,
            stun_base = PhRules.StunBase,
            stun_step = PhRules.StunStep,
            stun_max = PhRules.StunMax,
            scrape_speed = PhRules.ScrapeSpeed,
            scrape_r = PhRules.ScrapeR,
            scrape_cd = PhRules.ScrapeCd,
            use_r = PhRules.UseR,
            use_ang = PhRules.UseAng,
            use_cd = PhRules.UseCd,
            ball_hit_v = PhRules.BallHitV,
            ball_miss_stun = PhRules.BallMissStun,
            talk_level = PhRules.TalkLevel,
            n_balls = PhRules.NBalls,
            kinds = PhRules.Kinds.Select(k => new object[] { k.Id, k.Label, V(k.Size), k.Mass, k.Speed }).ToList(),
            h = PhRules.H,
            x0 = PhRules.X0,
            x1 = PhRules.X1,
            zb = PhRules.ZB,
            zf = PhRules.ZF,
            zy = PhRules.ZY,
            counter_top = PhRules.CounterTop,
            cab_top = PhRules.CabTop,
            kitchen_table = V(PhRules.KitchenTable),
            patio_table = V(PhRules.PatioTable),
            balls_at = V(PhRules.BallsAt),
            count_z = PhRules.CountZ,
            count_x = PhRules.CountX,
            taunts = PhRules.Taunts,
            doors = PhRules.Doors.ToDictionary(kv => kv.Key, kv => kv.Value),
            bath_door = V(PhRules.BathDoor),
            wander = PhRules.Wander.Select(V).ToList(),
            chamfer = PhRules.Chamfer,
            round_time_init = PhRules.RoundTime,
            cam_dist = PhRules.CamDist,
            cam_pitch = PhRules.CamPitch,
            spawn_center = V(PhRules.SpawnCenter),
            kill_y = PhRules.KillY,
        }, names: Renamed.Evidence);

        [Test]
        public void Geom() => Golden.Run("prop_hunt_rules", "geom", item =>
        {
            switch (item.In.Str("kind"))
            {
                case "room":
                    return (object)new { room = PhRules.RoomOf(ModeJson.Vec(item.In.Get("pos"))) };
                case "spawn":
                    return new { pos = V(PhRules.RoundSpawn(item.In.IntList("its"), item.In.Int("pid"), item.In.Int("i"))) };
                case "walk":
                    return new { pts = PhRules.WalkPoints().Select(V).ToList() };
                case "seed":
                    return new { seed = PhRules.RoundSeed(item.In.Long("ms"), item.In.Int("n")) };
                case "shape":
                    return new { pts = PhRules.DisguiseShape(PhRules.Kinds[item.In.Int("k")].Size).Select(V).ToList() };
                case "use":
                {
                    var ents = new List<PhEnt>();
                    foreach (var e in item.In.List("ents"))
                        ents.Add(new PhEnt { Eid = e[0].GetInt32(), Kind = e[1].GetInt32(), Pos = ModeJson.Vec(e[2]), Yaw = e[3].GetDouble() });
                    var t = PhRules.UseTarget(ents, ModeJson.Vec(item.In.Get("pos")), ModeJson.Vec(item.In.Get("aim")));
                    return new { eid = t != null ? t.Eid : -1 };
                }
                default:
                {
                    var r = new PhRoster();
                    for (int j = 0; j < item.In.Int("alive"); j++)
                        r.Bodies[30 + j] = new PhBody { Pid = 30 + j };
                    var s = new PhState { RoundLeft = item.In.Double("round_left") };
                    for (int j = 0; j < item.In.Int("found"); j++)
                        s.Found.Add(60 + j);
                    return new { gap = PhRules.TauntGap(s, r) };
                }
            }
        }, Tol.Exact);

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

        static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static object State(PhState s, PhRoster r) => new
        {
            found = s.Found.ToList(),
            disg = Pairs(s.Disg),
            locked = s.Locked.Keys(),
            orig_mass = Pairs(s.OrigMass),
            taunt_t = Pairs(s.TauntT),
            last_taunt = Pairs(s.LastTaunt),
            use_cd = Pairs(s.UseCd),
            scrape_cd = Pairs(s.ScrapeCd),
            miss = Pairs(s.Miss),
            raw_b = Pairs(s.RawB),
            raw_m = s.RawM.Select(kv => new object[] { kv.Key, ModeJson.V2(kv.Value) }).ToList(),
            noises = s.Noises.Select(n => new object[] { V(n.Pos), n.T }).ToList(),
            play_t = s.PlayT,
            released = s.Released,
            now = s.Now,
            tags_by = Pairs(s.TagsBy),
            survived = Pairs(s.Survived),
            wrong_by = Pairs(s.WrongBy),
            taunts_by = Pairs(s.TauntsBy),
            hit_by = Pairs(s.HitBy),
            side = new[] { s.SideIt, s.SideCrowd },
            lab_m = s.LabM.Select(kv => new object[] { kv.Key, kv.Value is List<object> l ? l.ToList() : kv.Value }).ToList(),
            bodies = r.Bodies.Select(kv =>
            {
                var p = kv.Value;
                var inp = s.Inputs.Get(p.Pid, null!);
                int gd = p.GrabPlayer != 0 ? p.GrabPlayer : (p.GrabEnt != 0 ? p.GrabEnt : -2);
                return new object[] { p.Pid, p.Mass, p.Knocked, V(p.Facing), p.AxisLock, gd, inp?.B ?? -1,
                    ModeJson.V2(inp?.M ?? new Vector2(9, 9)), inp != null && inp.F };
            }).ToList(),
            balls = s.Balls.Select(id => new object[] { id, s.Ents[id].HitCd }).ToList(),
            lines = PhRules.RoundLines(s, r),
            phase = s.Phase,
        };

        [Test]
        public void Sessions() => Golden.Run("prop_hunt_rules", "sessions", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new PhRoster();
            var s = new PhState { RoundLeft = item.In.Double("round_left"), Phase = item.In.Str("phase"), Headstart = item.In.Double("headstart") };
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                r.Everyone.Add(pid);
                if (pid < 30)
                    s.Its.Add(pid);
                r.Bodies[pid] = new PhBody { Pid = pid, PName = row[1].GetString()!, Pos = ModeJson.Vec(row[2]) };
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
            var steps = new List<object> { new { calls = Calls(ev), state = State(s, r) } };
            var ops = item.In.List("ops");
            for (int t = 0; t < ops.Count; t++)
            {
                var op = ops[t];
                string kind = op.Str(0);
                switch (kind)
                {
                    case "fell":
                        PhRules.OnPlayerFell(op.Int(1), g, ev);
                        break;
                    case "phase":
                        s.Phase = op.Str(1);
                        break;
                    default:
                    {
                        double dt = op[1].GetDouble();
                        foreach (var mv in op[2].EnumerateArray())
                        {
                            var p = r.Bodies[mv[0].GetInt32()];
                            p.Pos = ModeJson.Vec(mv[1]);
                            p.Vel = ModeJson.Vec(mv[2]);
                            p.Knocked = mv[3].GetDouble();
                            p.Aim = ModeJson.Vec(mv[4]);
                            p.Facing = ModeJson.Vec(mv[5]);
                            p.Yaw = mv[6].GetDouble();
                            p.Voice = mv[7].GetDouble();
                            int gd = mv[8].GetInt32();
                            p.GrabPlayer = gd >= 0 && gd < 100 ? gd : 0;
                            p.GrabEnt = gd >= 100 ? gd : 0;
                            if (mv[9].GetBoolean())
                                s.Inputs[p.Pid] = new PhInput { B = mv[10].GetInt32(), M = ModeJson.Vec2(mv[11]) };
                        }
                        foreach (var bm in op[3].EnumerateArray())
                        {
                            var b = s.Ents[bm[0].GetInt32()];
                            b.Pos = ModeJson.Vec(bm[1]);
                            b.Vel = ModeJson.Vec(bm[2]);
                            b.Grabbers = bm[3].GetInt32();
                            b.LastToucher = bm[4].GetInt32();
                        }
                        s.Now += dt;
                        s.RoundLeft -= dt;
                        PhRules.HoldHunters(s, r, ev);
                        PhRules.FilterInputs(s, r, g, ev);
                        if (s.Phase == "play")
                            PhRules.RoundTick(s, r, dt, g, ev);
                        break;
                    }
                }
                var calls = Calls(ev);
                foreach (var c in calls)
                    if (((object[])c)[0] as string == "end")
                        s.Phase = "post";
                var step = new Dictionary<string, object?> { ["calls"] = calls };
                if (kind != "tick" || t % 10 == 0 || t == ops.Count - 1)
                    step["state"] = State(s, r);
                steps.Add(step);
            }
            return new { steps };
        }, Tol.Exact, names: Renamed.Evidence);
    }
}
