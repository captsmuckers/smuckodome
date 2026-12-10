// games/grandmas_nap/game.gd (pure game rules) -> port/core/Modes/GrandmasNap/NapRules.cs,
// against golden/grandmas_nap_rules (tools/port_export/grandmas_nap_rules.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.GrandmasNap;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.GrandmasNap
{
    public class NapRulesTests
    {

        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        [Test]
        public void Consts() => Golden.Run("grandmas_nap_rules", "consts", item => new
        {
            round_time = NapRules.RoundTime,
            deep_sleep = NapRules.DeepSleep,
            stir = NapRules.Stir,
            look_max = NapRules.LookMax,
            cool_base = NapRules.CoolBase,
            cool_per_s = NapRules.CoolPerS,
            cool_max = NapRules.CoolMax,
            snort_cool = NapRules.SnortCool,
            restless_at = NapRules.RestlessAt,
            restless_mult = NapRules.RestlessMult,
            cone_half = NapRules.ConeHalf,
            sight_range = NapRules.SightRange,
            shove_grace = NapRules.ShoveGrace,
            jar2_from = NapRules.Jar2From,
            target_max = NapRules.TargetMax,
            move_speed = NapRules.MoveSpeed,
            move_vy = NapRules.MoveVy,
            spot_time = NapRules.SpotTime,
            grounded = NapRules.Grounded,
            swivel_nap = NapRules.SwivelNap,
            swivel_awake = NapRules.SwivelAwake,
            swivel_startle = NapRules.SwivelStartle,
            cane_reach = NapRules.CaneReach,
            cane_arc = NapRules.CaneArc,
            cane_cd = NapRules.CaneCd,
            startle_stir = NapRules.StartleStir,
            startle_look = NapRules.StartleLook,
            startle_cd = NapRules.StartleCd,
            startle_r = NapRules.StartleR,
            startle_spin = NapRules.StartleSpin,
            creak_speed = NapRules.CreakSpeed,
            sprint_noise = NapRules.SprintNoise,
            step_gap = NapRules.StepGap,
            hear_creak = NapRules.HearCreak,
            hear_step = NapRules.HearStep,
            jar_r = NapRules.JarR,
            jar_hold = NapRules.JarHold,
            target_bonus_1it = NapRules.TargetBonus1It,
            target_bonus_2it = NapRules.TargetBonus2It,
            max_cookies = NapRules.MaxCookies,
            talk_loud = NapRules.TalkLoud,
            talk_shout = NapRules.TalkShout,
            talk_hear = NapRules.TalkHear,
            talk_fill = NapRules.TalkFill,
            talk_drain = NapRules.TalkDrain,
            h = NapRules.H,
            seats = NapRules.Seats.Select(V).ToList(),
            seat_yaw = NapRules.SeatYaw,
            eye_up = NapRules.EyeUp,
            jar = V(NapRules.Jar),
            jar2 = V(NapRules.Jar2Pos),
            fort_lo = ModeJson.V2(NapRules.FortLo),
            fort_hi = ModeJson.V2(NapRules.FortHi),
            fort_c = V(NapRules.FortC),
            beds = NapRules.Beds.Select(V).ToList(),
            rooms = NapRules.Rooms.Select(r => new object[] { r.Name, r.X0, r.X1, r.Z0, r.Z1 }).ToList(),
            kitchen_x = NapRules.KitchenX,
            path_rows = NapRules.PathRows,
            hall_x0 = NapRules.HallX0,
            hall_z0 = NapRules.HallZ0,
            hall_row = NapRules.HallRow,
            routes = NapRules.Routes.Select(r => r.Select(V).ToList()).ToList(),
            noise = NapRules.NoiseDefs.ToDictionary(kv => kv.Key, kv => new object[] { kv.Value.Hear, kv.Value.Loud, kv.Value.Ping, kv.Value.Event, kv.Value.Size, kv.Value.Pitch }),
            round_time_init = NapRules.RoundTime,
            cam_dist = NapRules.CamDist,
            cam_pitch = NapRules.CamPitch,
            spawn_center = V(NapRules.SpawnCenter),
            kill_y = NapRules.KillY,
        });

        [Test]
        public void Geom() => Golden.Run("grandmas_nap_rules", "geom", item =>
        {
            switch (item.In.Str("kind"))
            {
                case "creaks":
                {
                    var rows = item.In.IntList("rows");
                    int kc = item.In.Int("kc");
                    return (object)new
                    {
                        rects = NapRules.CreakRects(rows, kc).Select(r => new double[] { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y }).ToList(),
                        path = NapRules.SilentPath(rows).Select(V).ToList(),
                        safe_x = NapRules.KitchenSafeX(kc),
                    };
                }
                case "pos":
                {
                    var p = ModeJson.Vec(item.In.Get("pos"));
                    var s = new NapState { Jar2 = item.In.Bool("jar2") ? 600 : -1 };
                    return new
                    {
                        room = NapRules.RoomOf(p),
                        fort = NapRules.InFort(p),
                        creak = NapRules.OnCreak(s, p),
                        near_jar = V(NapRules.NearJar(s, p)),
                        yaw_of = NapRules.YawOf(ModeJson.Vec(item.In.Get("v"))),
                        fwd = V(NapRules.Fwd(item.In.Double("yaw"))),
                    };
                }
                case "spawn":
                    return new { pos = V(NapRules.RoundSpawn(item.In.IntList("its"), item.In.Int("pid"), item.In.Int("i"))) };
                case "target":
                    return new { target = NapRules.TargetFor(item.In.Int("raiders"), item.In.Int("its")) };
                default:
                    return new { word = NapRules.StateWord(item.In.Str("st"), item.In.Double("tl")) };
            }
        }, Tol.Exact);

        static object Arg(object a) => a is Vector3 v ? V(v) : a;

        static List<object> Calls(NapEvents ev)
        {
            var calls = new List<object>();
            var game = new List<object>();
            foreach (var c in ev.Calls)
            {
                switch (c.Kind)
                {
                    case NapCallKind.Respawn: calls.Add(new object[] { "respawn", c.Pid, V(c.Pos) }); break;
                    case NapCallKind.End: calls.Add(new object[] { "end", c.Winners! }); break;
                    case NapCallKind.Sound: calls.Add(new object[] { "sound", c.Text, V(c.Pos), c.F, c.F2 }); break;
                    case NapCallKind.Send: calls.Add(new object[] { "send", c.Pid, c.Text, c.Args!.Select(Arg).ToList() }); break;
                    case NapCallKind.Knock: calls.Add(new object[] { "knock", c.Pid, c.F }); break;
                    case NapCallKind.Impulse: calls.Add(new object[] { "imp", c.Pid, V(c.Pos) }); break;
                    case NapCallKind.Release: calls.Add(new object[] { "release", c.Pid }); break;
                    case NapCallKind.Grab: calls.Add(new object[] { "grab", c.Pid, c.Eid }); break;
                    case NapCallKind.Points: calls.Add(new object[] { "points", c.Pid, c.F }); break;
                    case NapCallKind.Helper: calls.Add(new object[] { "helper", c.Pid }); break;
                    case NapCallKind.Spawn: game.Add(new object[] { "spawn", c.Eid, V(c.Pos) }); break;
                    case NapCallKind.Despawn: game.Add(new object[] { "despawn", c.Eid }); break;
                    case NapCallKind.Fx: break;   // (the export's game.fx records nothing)
                }
            }
            calls.AddRange(game);
            foreach (var x in ev.Said)
                calls.Add(new object[] { "say", x.Text, x.Big });
            ev.Calls.Clear();
            ev.Said.Clear();
            return calls;
        }

        static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static int GDesc(NapState s, NapBody b)
        {
            if (b.GrabPlayer != 0)
                return b.GrabPlayer;
            if (b.GrabCookie != 0)
                return s.CookieEnts.Has(b.GrabCookie) ? b.GrabCookie : -3;
            return -2;
        }

        static object State(NapState s, NapRoster r) => new
        {
            its = s.It.Select(kv =>
            {
                var it = kv.Value;
                var inp = s.Inputs.Get(kv.Key, null!);
                return new object[] { kv.Key, it.Idx, it.St, it.T, it.Yaw, V(it.Seat), it.LookT, it.Cane, it.Scd, it.Startled,
                    it.Spin, it.SpinYaw, new object[] { it.ResumeSt, it.ResumeT }, it.Prev, it.Pressed,
                    it.Heard.Select(h => new object[] { h.T, V(h.Pos), h.Kind }).ToList(), it.Pings,
                    inp != null && inp.Gn, V(inp?.A ?? Vector3.Zero) };
            }).ToList(),
            rs = s.Rs.Select(kv => new object[] { kv.Key, kv.Value.Spot, kv.Value.Jar, kv.Value.Jcd, kv.Value.Air, kv.Value.Step,
                kv.Value.Creak, kv.Value.Hide, kv.Value.Prev, kv.Value.BedUntil, kv.Value.Talk, kv.Value.TalkPeak }).ToList(),
            cookie_ids = s.Cookies.ToList(),
            jar2 = s.Jar2,
            cookies = s.CookiesN,
            target = s.Target,
            restless = s.Restless,
            now = s.Now,
            bed_i = s.BedI,
            delivered = Pairs(s.Delivered),
            catches = Pairs(s.Catches),
            hidden_s = Pairs(s.HiddenS),
            busted = Pairs(s.Busted),
            snitch = Pairs(s.Snitch),
            eaten = Pairs(s.Eaten),
            tot_cookies = s.TotCookies,
            tot_busts = s.TotBusts,
            slapped_by = s.SlappedBy.Select(kv => new object[] { kv.Key, kv.Value.By, kv.Value.T }).ToList(),
            shoved = Pairs(s.Shoved),
            bodies = r.Bodies.Select(kv => new object[] { kv.Key, kv.Value.Knocked, GDesc(s, kv.Value) }).ToList(),
            lines = NapRules.RoundLines(s),
        };

        [Test]
        public void Props() => Golden.Run("grandmas_nap_rules", "props", item =>
        {
            var r = new NapRoster();
            var s = new NapState { RoundLeft = 80.0 };
            r.Everyone.Add(10);
            s.Its.Add(10);
            r.Bodies[10] = new NapBody { Pid = 10, PName = "Gran", Pos = NapRules.Seats[0] + GdVec.Up };
            foreach (var row in item.In.List("roster"))
            {
                int pid = row[0].GetInt32();
                r.Everyone.Add(pid);
                r.Bodies[pid] = new NapBody { Pid = pid, PName = "Kid" + (pid - 30), Pos = ModeJson.Vec(row[1]) };
            }
            var ev = new NapEvents();
            NapRules.SetupRound(s, r, () => 600, ev);
            s.It[10].St = "nap";   // (awake enough to be startled)
            Calls(ev);
            foreach (var e in item.In.List("ents"))
            {
                int id = e[0].GetInt32();
                bool cat = e[1].GetString() == "cat";
                s.Props[id] = new NapProp { Eid = id, Pos = ModeJson.Vec(e[2]), IsCat = cat };
                if (cat)
                {
                    s.Cats.Add(id);
                    s.CatSt[id] = new NapCat();
                }
                else
                {
                    s.Noisy[id] = new NapNoisy();
                }
            }
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                s.Now += op[1].GetDouble();
                switch (op.Str(0))
                {
                    case "jolt":
                        s.Phase = op.Str(4);
                        NapRules.OnPropJolt(s, s.Props[op.Int(2)], op[3].GetDouble(), ev);
                        break;
                    case "damaged":
                        s.Phase = op.Str(5);
                        NapRules.OnPropDamaged(s, s.Props[op.Int(2)], op[3].GetDouble(), ev);
                        break;
                    case "gone":
                        s.Props.Remove(op.Int(2));
                        break;
                    default:
                        foreach (var mv in op[2].EnumerateArray())
                        {
                            var p = s.Props[mv[0].GetInt32()];
                            p.Pos = ModeJson.Vec(mv[1]);
                            p.Vel = ModeJson.Vec(mv[2]);
                            p.Up = mv[3].GetDouble();
                            p.Grabbers = mv[4].GetInt32();
                            p.LastToucher = mv[5].GetInt32();
                        }
                        foreach (var b in op[3].EnumerateArray())
                        {
                            var p = r.Bodies[b[0].GetInt32()];
                            p.Pos = ModeJson.Vec(b[1]);
                            p.Vel = ModeJson.Vec(b[2]);
                        }
                        NapRules.TickProps(s, r, ev);
                        break;
                }
                steps.Add(new
                {
                    calls = Calls(ev),
                    state = new
                    {
                        noisy = s.Noisy.Select(kv => new object[] { kv.Key, kv.Value.Tipped, kv.Value.CrashT }).ToList(),
                        cats = s.Cats.Select(id => new object[] { id, s.CatSt[id].Held, s.CatSt[id].Thrown, s.CatSt[id].ThrownT ?? -1.0, s.CatSt[id].HissT, s.CatSt[id].CreakT }).ToList(),
                        jolt_t = Pairs(s.JoltT),
                        wrangler = Pairs(s.Wrangler),
                        clumsy = Pairs(s.Clumsy),
                        its = s.It.Select(kv => new object[] { kv.Key, kv.Value.St, kv.Value.T, kv.Value.Scd, kv.Value.SpinYaw,
                            new object[] { kv.Value.ResumeSt, kv.Value.ResumeT }, kv.Value.Pings, kv.Value.Heard.Count }).ToList(),
                        now = s.Now,
                    },
                });
            }
            return new { steps };
        }, Tol.Exact);

        [Test]
        public void Sessions() => Golden.Run("grandmas_nap_rules", "sessions", item =>
        {
            var r = new NapRoster();
            var s = new NapState { RoundLeft = item.In.Double("round_left") };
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
                if (kind != 2)
                    r.Bodies[pid] = new NapBody { Pid = pid, PName = nm, Pos = ModeJson.Vec(row[3]) };
            }
            var ev = new NapEvents();
            int nextEid = 1000;
            System.Func<Vector3, int> spawnCookie = at => ++nextEid;
            var clear = new Dictionary<int, bool>();
            NapRules.SetupRound(s, r, () => 600, ev);
            var steps = new List<object> { new { calls = Calls(ev), state = State(s, r) } };
            var ops = item.In.List("ops");
            for (int t = 0; t < ops.Count; t++)
            {
                var op = ops[t];
                string kind = op.Str(0);
                switch (kind)
                {
                    case "slap":
                        NapRules.OnSlap(s, op.Int(1), op.Int(2));
                        break;
                    case "noise":
                        NapRules.Noise(s, op.Str(1), ModeJson.Vec(op[2]), op.Int(3), ev);
                        break;
                    case "target":
                        s.Target = op.Int(1);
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
                            p.Grounded = mv[4].GetBoolean();
                            p.AimFlat = ModeJson.Vec(mv[5]);
                            p.Voice = mv[6].GetDouble();
                            clear[p.Pid] = mv[7].GetBoolean();
                            int gd = mv[8].GetInt32();
                            p.GrabPlayer = gd >= 0 && gd < 1000 ? gd : 0;
                            p.GrabCookie = gd >= 1000 ? gd : 0;
                            s.Inputs[p.Pid] = new NapInput { B = mv[9].GetInt32(), A = mv[10].ValueKind == JsonValueKind.Null ? (Vector3?)null : ModeJson.Vec(mv[10]) };
                        }
                        foreach (var ck in op[3].EnumerateArray())
                        {
                            var c = s.CookieEnts[ck[0].GetInt32()];
                            c.Pos = ModeJson.Vec(ck[1]);
                            c.Grabbers = ck[2].GetInt32();
                        }
                        s.Now += dt;
                        s.RoundLeft -= dt;
                        NapRules.ItInputs(s, r, dt);
                        if (s.Phase == "play")
                            NapRules.RoundTick(s, r, dt, (ip, b) => !clear.TryGetValue(b.Pid, out bool v) || v, spawnCookie, ev);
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
        }, Tol.Exact);
    }
}
