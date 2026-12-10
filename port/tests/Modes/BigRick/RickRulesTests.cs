// games/big_rick/game.gd (pure core) -> port/core/Modes/BigRick/RickRules.cs,
// against golden/big_rick (tools/port_export/big_rick.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.BigRick;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.BigRick
{
    public class RickRulesTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        static Dictionary<string, T> D<T>(GdDict<string, T> d) => d.ToDictionary(kv => kv.Key, kv => kv.Value);

        [Test]
        public void Consts() => Golden.Run("big_rick", "consts", item => new Dictionary<string, object>
        {
            ["food"] = RickRules.Food.Select(kv => new object[] { kv.Key, kv.Value.Name, kv.Value.Model, kv.Value.Mass, kv.Value.Dmg }).ToList(),
            ["courses"] = RickRules.Courses, ["course_time"] = RickRules.CourseTime, ["notch"] = RickRules.Notch,
            ["mouth_r"] = RickRules.MouthR, ["wide_r"] = RickRules.WideR, ["head_r"] = RickRules.HeadR, ["boop"] = RickRules.Boop,
            ["hp_scale"] = RickRules.HpScale, ["difficulty_hp"] = D(RickRules.DifficultyHp), ["assist_r"] = RickRules.AssistR,
            ["assist_k"] = RickRules.AssistK, ["flip_every"] = RickRules.FlipEvery, ["table_every"] = RickRules.TableEvery,
            ["table_stock"] = RickRules.TableStock, ["oob_t"] = RickRules.OobT, ["tell"] = D(RickRules.Tell),
            ["callout"] = D(RickRules.Callout), ["swat_r"] = RickRules.SwatR, ["swat_half"] = RickRules.SwatHalf,
            ["burp_r"] = RickRules.BurpR, ["burp_half"] = RickRules.BurpHalf, ["laugh_t"] = RickRules.LaughT,
            ["down_t"] = RickRules.DownT, ["wipe_heal"] = RickRules.WipeHeal, ["revive_slaps"] = RickRules.ReviveSlaps,
            ["up_grace"] = RickRules.UpGrace, ["aggro_boop"] = RickRules.AggroBoop, ["aggro_ankle"] = RickRules.AggroAnkle,
            ["walk_speed"] = RickRules.WalkSpeed, ["stomp_r"] = RickRules.StompR, ["grab_r"] = RickRules.GrabR,
            ["lift_t"] = RickRules.LiftT, ["rescue_hits"] = RickRules.RescueHits, ["chew_t"] = RickRules.ChewT,
            ["snack_dmg"] = RickRules.SnackDmg, ["snack_cap"] = RickRules.SnackCap, ["hose_tether"] = RickRules.HoseTether,
            ["wobble_rate"] = RickRules.WobbleRate, ["self_pump"] = RickRules.SelfPump, ["psi_up"] = RickRules.PsiUp,
            ["psi_down"] = RickRules.PsiDown, ["trickle"] = RickRules.Trickle, ["wobble_decay"] = RickRules.WobbleDecay,
            ["tipped_t"] = RickRules.TippedT, ["face_slap"] = RickRules.FaceSlap, ["chug_heal"] = RickRules.ChugHeal,
            ["chug_max"] = RickRules.ChugMax, ["flop_w"] = RickRules.FlopW, ["flop_l"] = RickRules.FlopL,
            ["flop_lie"] = RickRules.FlopLie, ["cannon_at"] = RickRules.CannonAt, ["cannon_air"] = RickRules.CannonAir,
            ["pool_sit"] = RickRules.PoolSit, ["wave_speed"] = RickRules.WaveSpeed, ["wave_max"] = RickRules.WaveMax,
            ["wave_h"] = RickRules.WaveH, ["finish_at"] = RickRules.FinishAt, ["cake_spot"] = V(RickRules.CakeSpot),
            ["finale_spot"] = V(RickRules.FinaleSpot), ["cake_r"] = RickRules.CakeR, ["cake_burp"] = RickRules.CakeBurp,
            ["half"] = ModeJson.V2(RickRules.Half), ["grill"] = V(RickRules.Grill), ["grill_size"] = V(RickRules.GrillSize),
            ["rick_home"] = V(RickRules.RickHome), ["deck_lo"] = ModeJson.V2(RickRules.DeckLo), ["deck_hi"] = ModeJson.V2(RickRules.DeckHi),
            ["deck_y"] = RickRules.DeckY, ["tables"] = RickRules.Tables.Select(V).ToList(), ["kegs"] = RickRules.Kegs.Select(V).ToList(),
            ["tramp"] = V(RickRules.Tramp), ["tramp_r"] = RickRules.TrampR, ["pool"] = V(RickRules.Pool), ["pool_r"] = RickRules.PoolR,
            ["cooler"] = V(RickRules.Cooler), ["grill_food"] = RickRules.GrillFood, ["table_food"] = RickRules.TableFood,
            ["voice"] = RickRules.Voice.ToDictionary(kv => kv.Key, kv => new object[] { kv.Value.Sound, kv.Value.Pitch, kv.Value.Stock, kv.Value.StockPitch }),
            ["round_time_init"] = RickRules.CourseTime[0], ["cam_dist"] = RickRules.CamDist, ["cam_pitch"] = RickRules.CamPitch,
            ["spawn_center"] = V(RickRules.SpawnCenter), ["kill_y"] = RickRules.KillY,
        });

        [Test]
        public void Statics() => Golden.Run("big_rick", "statics", item =>
        {
            switch (item.In.Str("kind"))
            {
                case "geo":
                {
                    var a = ModeJson.Vec(item.In.Get("a"));
                    var b = ModeJson.Vec(item.In.Get("b"));
                    var c = ModeJson.Vec(item.In.Get("c"));
                    return (object)new
                    {
                        seg = RickRules.SegDist(a, b, c),
                        flat = ModeJson.V2(RickRules.Flat(a)),
                        flat3 = V(RickRules.Flat3(a)),
                        wedge = RickRules.InWedge(c, a, item.In.Double("yaw"), item.In.Double("r"), item.In.Double("half")),
                    };
                }
                case "throw":
                {
                    var p0 = ModeJson.Vec(item.In.Get("p0"));
                    var v0 = ModeJson.Vec(item.In.Get("v0"));
                    var tg = ModeJson.Vec(item.In.Get("tgt"));
                    return new { fly = V(RickRules.Fly(p0, v0, item.In.Double("t"))), closest = RickRules.Closest(p0, v0, tg), height = RickRules.HeightAt(p0, v0, tg) };
                }
                case "cake":
                    return new { status = RickRules.CakeStatus(item.In.Int("k")) };
                default:
                {
                    var d = new GdDict<int, double>();
                    foreach (var e in item.In.List("d"))
                        d[e[0].GetInt32()] = e[1].GetDouble();
                    return new { sumf = RickRules.Sumf(d), sum = RickRules.Sum(d) };
                }
            }
        }, Tol.Exact);

        [Test]
        public void Hp() => Golden.Run("big_rick", "hp", item =>
        {
            if (item.In.Str("kind") == "hp")
                return (object)new { hp = RickRules.HpFor(item.In.Str("diff"), item.In.Double("n")) };
            var s = new RickState { Difficulty = item.In.Str("diff"), RoundN = item.In.Int("round_n"), Won = item.In.Bool("won"),
                Total = item.In.Double("total0"), Awake = item.In.Double("awake0") };
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "rescale": RickRules.RescaleHp(s, op.Int(1)); break;
                    case "recompute": RickRules.RecomputeTarget(s, op.Int(1)); break;
                    default: RickRules.ResizeHp(s, op[1].GetDouble()); break;
                }
                steps.Add(new[] { s.Total, s.Awake });
            }
            return new { steps };
        });

        [Test]
        public void Rules() => Golden.Run("big_rick", "rules", item =>
        {
            var s = new RickState
            {
                RoundN = item.In.Int("round_n"), Won = item.In.Bool("won"), SnackCd = item.In.Double("snack_cd"), ChugCd = item.In.Double("chug_cd"),
                UnmannedT = item.In.Double("unmanned_t"), Total = 300.0, Awake = item.In.Double("awake"), Hoses = item.In.Int("hoses"),
                CannonDone = item.In.Bool("cannon_done"), RoundTime = item.In.Double("round_time"), RoundLeft = item.In.Double("round_left"),
            };
            int crew = item.In.Int("crew");
            var tells = new[] { "swat", "burp", "stomp", "grab", "flop", "double", "cannon", "chug", "nope" }.Select(id => RickRules.TellLen(id, s.RoundN)).ToList();
            return new
            {
                course = RickRules.CourseI(s.RoundN),
                tells,
                spawn = V(RickRules.RoundSpawn(item.In.Int("i"))),
                bench = V(RickRules.BenchSpot(item.In.Int("pid"))),
                result = RickRules.RoundResultText(s),
                decided = RickRules.MatchDecided(s),
                food_cap = RickRules.FoodCap(crew),
                opts = RickRules.AttackOptions(s, item.In.Double("tp_y"), item.In.Double("d"), item.In.Double("ang"), crew),
                timeout = RickRules.TimeoutWinners(),
            };
        });

        [Test]
        public void Downs() => Golden.Run("big_rick", "downs", item =>
        {
            var r = new RickRoster();
            foreach (int pid in item.In.IntList("roster"))
            {
                r.Everyone.Add(pid);
                r.Bodies[pid] = new RickBody { Pid = pid, PName = "Guest" + (pid - 40) };
            }
            var s = new RickState { RoundN = item.In.Int("round_n"), Total = 300.0, Awake = item.In.Double("awake"), AttacksOn = item.In.Bool("attacks_on") };
            var ev = new RickEvents();
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                double dt = op[1].GetDouble();
                s.Now += dt;
                s.LaughCd -= dt;
                int pid = op.Str(0) == "tick" ? 0 : op.Int(2);
                switch (op.Str(0))
                {
                    case "down": RickRules.DownPlayer(s, r, r.Bodies[pid], ev); break;
                    case "slap": RickRules.OnSlap(s, pid, r.Bodies[op.Int(3)]); break;
                    case "slap_prop": RickRules.OnSlap(s, pid, null); break;
                    case "status":
                        switch (op.Str(3))
                        {
                            case "held": s.HeldPid = pid; break;
                            case "eaten": s.EatenPid = pid; break;
                            case "free": s.HeldPid = 0; s.EatenPid = 0; break;
                            case "bench": r.Benched.Add(pid); break;
                            default: r.Benched.Remove(pid); break;
                        }
                        break;
                    case "leave":
                        r.Bodies.Remove(pid);
                        r.Everyone.Remove(pid);
                        break;
                    default:
                        foreach (var x in op[2].EnumerateArray())
                        {
                            s.InputB[x[0].GetInt32()] = x[1].GetInt32();
                            s.PrevB[x[0].GetInt32()] = x[2].GetInt32();
                        }
                        RickRules.TickDowns(s, r, dt, ev);
                        break;
                }
                var calls = ev.Calls.Select(c => c.Kind == RickCallKind.Knock
                    ? (object)new object[] { "knock", c.Pid, c.F }
                    : new object[] { "voice", c.Text }).ToList();
                foreach (var x in ev.Said)
                    calls.Add(new object[] { "say", x.Text, x.Big });
                ev.Calls.Clear();
                ev.Said.Clear();
                steps.Add(new
                {
                    calls,
                    down = s.Down.Select(kv => new object[] { kv.Key, kv.Value.T, kv.Value.Slaps }).ToList(),
                    up_t = s.UpT.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                    downs = s.Downs.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                    medic = s.Medic.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                    wipes = s.Wipes,
                    awake = s.Awake,
                    laugh = new object[] { s.LaughCd, s.LaughPending },
                    knocked = r.Bodies.Select(kv => new object[] { kv.Key, kv.Value.Knocked }).ToList(),
                });
            }
            return new { steps };
        });

        static object Arg(object a) => a is Vector3 v ? V(v) : a;

        [Test]
        public void Supply() => Golden.Run("big_rick", "supply", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var s = new RickState();
            int crew = item.In.Int("crew");
            int eid = 6000;
            System.Func<int> newEid = () => ++eid;
            var ev = new RickEvents();
            var steps = new List<object>();
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                switch (op.Str(0))
                {
                    case "gone": s.FoodEnts.Remove(op.Int(1)); break;
                    case "land": s.Food[op.Int(1)].Fly = false; break;
                    case "crew": crew = op.Int(1); break;
                    default:
                    {
                        double dt = op[1].GetDouble();
                        foreach (var mv in op[2].EnumerateArray())
                        {
                            var e = s.FoodEnts[mv[0].GetInt32()];
                            e.Pos = ModeJson.Vec(mv[1]);
                            e.Grabbers = mv[2].GetInt32();
                        }
                        s.Now += dt;
                        RickRules.TickSupply(s, crew, dt, newEid, g, ev);
                        break;
                    }
                }
                var calls = new List<object>();
                var game = new List<object>();
                foreach (var c in ev.Calls)
                {
                    switch (c.Kind)
                    {
                        case RickCallKind.Voice: calls.Add(new object[] { "voice", c.Text, V(c.Pos!.Value) }); break;
                        case RickCallKind.Sound: calls.Add(new object[] { "sound", c.Text, V(c.Pos!.Value), c.F, c.F2 }); break;
                        case RickCallKind.Decal: calls.Add(new object[] { "fx", c.Text, c.Args!.Select(Arg).ToList() }); break;
                        case RickCallKind.Spawn:
                        {
                            float a = (float)c.F;
                            game.Add(new object[] { "spawn", c.Pid, c.Text, V(c.Pos!.Value), c.Vel == null ? null! : V(c.Vel.Value),
                                new double[] { System.MathF.Cos(a), 0, -System.MathF.Sin(a) } });
                            break;
                        }
                        case RickCallKind.Despawn: game.Add(new object[] { "despawn", c.Pid }); break;
                    }
                }
                calls.AddRange(game);
                ev.Calls.Clear();
                var st = new Dictionary<string, object?> { ["calls"] = calls, ["timers"] = new[] { s.FlipT, s.TableT } };
                if (k % 8 == 0 || k == 99)
                {
                    st["food"] = s.Food.Select(kv => new object[] { kv.Key, kv.Value.K, kv.Value.Fly, kv.Value.Held, kv.Value.By, kv.Value.Flip,
                        V(kv.Value.Prev), kv.Value.T, kv.Value.Boop }).ToList();
                    st["order"] = s.FoodOrder.ToList();
                    st["decals"] = s.Decals.Select(d => new object[] { d.K, V(d.P), d.Yaw, d.A, d.B, d.T, d.TT }).ToList();
                }
                steps.Add(st);
            }
            return new { steps };
        }, Tol.Exact);

        [Test]
        public void Fight() => Golden.Run("big_rick", "fight", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new RickRoster();
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                string nm = row[1].GetString()!;
                r.Everyone.Add(pid);
                r.Bodies[pid] = new RickBody { Pid = pid, PName = nm, Pos = ModeJson.Vec(row[3]) };
                if (row[2].GetBoolean())
                    r.Names[pid] = nm;
            }
            var s = new RickState { RoundN = item.In.Int("round_n"), Total = 400.0, Awake = item.In.Double("awake"), Hoses = item.In.Int("hoses") };
            s.RoundTime = RickRules.CourseTime[s.RoundN - 1];
            s.RoundLeft = s.RoundTime;
            var ev = new RickEvents();
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                double dt = op[1].GetDouble();
                s.Now += dt;
                s.RoundLeft -= dt;
                s.SnackCd -= dt;
                s.ChugCd -= dt;
                s.UnmannedT += dt;
                switch (op.Str(0))
                {
                    case "damage": RickRules.Damage(s, op.Int(2), op[3].GetDouble(), ev); break;
                    case "aggro": RickRules.AggroAdd(s, op.Int(2), op[3].GetDouble()); break;
                    case "pick": RickRules.PickTarget(s, r); break;
                    case "choose":
                        s.Yaw = op[2].GetDouble();
                        RickRules.ChooseAttack(s, r, g, ev);
                        break;
                    case "move":
                        foreach (var mv in op[2].EnumerateArray())
                            r.Bodies[mv[0].GetInt32()].Pos = ModeJson.Vec(mv[1]);
                        s.RickPos = ModeJson.Vec(op[3]);
                        break;
                    case "status":
                    {
                        int pid = op.Str(0) == "tick" ? 0 : op.Int(2);
                        switch (op.Str(3))
                        {
                            case "down": s.Down[pid] = new RickDown(); break;
                            case "up": s.Down.Remove(pid); break;
                            case "held": s.HeldPid = pid; break;
                            case "eaten": s.EatenPid = pid; break;
                            case "free": s.HeldPid = 0; s.EatenPid = 0; break;
                            case "bench": r.Benched.Add(pid); break;
                            default: r.Benched.Remove(pid); break;
                        }
                        break;
                    }
                    default:
                        s.RoundN = op.Int(2);
                        s.RoundTime = RickRules.CourseTime[s.RoundN - 1];
                        s.RoundLeft = s.RoundTime;
                        break;
                }
                var calls = ev.Calls.Select(c => c.Kind == RickCallKind.Points
                    ? (object)new object[] { "points", c.Pid, c.F }
                    : new object[] { "start", c.Text, c.Pid }).ToList();
                ev.Calls.Clear();
                steps.Add(new
                {
                    calls,
                    awake = s.Awake,
                    dealt = s.Dealt.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                    aggro = s.Aggro.Select(e => new object[] { e.T, e.Pid, e.Amt }).ToList(),
                    target = s.Target,
                    cool = s.Cool,
                    last = new[] { s.LastAtk, s.LastAtk2 },
                });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
