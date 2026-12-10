// The exporter's fake world for Sentai (tools/port_export/sentai_rules.gd SHIMS, scenario, world, rand_input, setf),
// replayed in C#: a scenario from its "in" record, the round machine stand-ins, and the logged ops.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Sentai;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.Sentai
{
    public static class SentaiFixture
    {
        static readonly Dictionary<long, SentaiLayout> Layouts = new Dictionary<long, SentaiLayout>();

        public static Vector3 Vec(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        public static Vector2 Vec2(JsonElement e) => new Vector2((float)e[0].GetDouble(), (float)e[1].GetDouble());
        public static Vector3? VecOrNull(JsonElement e) => e.ValueKind == JsonValueKind.Null ? (Vector3?)null : Vec(e);

        public static SentaiLayout Layout(long seed)
        {
            lock (Layouts)
            {
                if (!Layouts.TryGetValue(seed, out var L))
                    Layouts[seed] = L = SentaiProcgen.Generate(seed);
                return L;
            }
        }

        /// <summary>The shim's _pick_its: the last of the sorted ids (two from TWO_ITS_FROM), it_turns + 1 each.</summary>
        public static void PickIts(SentaiState s)
        {
            var here = SentaiRules.Everyone(s);
            here.Sort();
            int n = here.Count >= 8 ? 2 : 1;
            s.Its.Clear();
            s.Its.AddRange(here.Skip(Math.Max(0, here.Count - n)));
            foreach (int pid in s.Its)
            {
                string k = SentaiRules.ItKey(s, pid);
                s.ItTurns[k] = s.ItTurns.Get(k, 0L) + 1;
            }
            s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.PickIts, Ids = s.Its.ToList() });
        }

        /// <summary>The shim's round_mode _bench_tick part: every body frozen in the countdown only.</summary>
        public static void BaseBench(SentaiState s)
        {
            foreach (var kv in s.Bodies)
                kv.Value.Frozen = s.Phase == "countdown";
        }

        /// <summary>scenario(): the city, the roster (bodies in order, skills, fillers, Net.players), the ITs.</summary>
        public static SentaiState Setup(JsonElement inp)
        {
            var s = new SentaiState
            {
                Rng = new GodotGlobalRandom(inp.Long("seed")),
                PickIts = PickIts,
                BaseBenchTick = BaseBench,
            };
            SentaiRules.BuildCity(s, Layout(inp.Long("lseed")));
            var skills = new Dictionary<int, double>();
            foreach (var r in inp.List("roster"))
            {
                int pid = r[0].GetInt32();
                string kind = r[1].GetString()!;
                string nm = r[2].GetString()!;
                s.Bodies[pid] = new SentaiBody { Pid = pid, PName = nm, Pos = Vec(r[3]) };
                skills[pid] = r[4].GetDouble();
                if (kind == "filler")
                    s.Fill.Add(pid);
                else
                    s.NetPlayers[pid] = new SentaiNetPlayer { Name = nm, Bot = kind == "bot" };
            }
            s.BotSkill = pid => skills.TryGetValue(pid, out double v) ? v : 0.5;
            s.Its.AddRange(inp.IntList("its"));
            s.LabHostBot = inp.Bool("host_bot");
            if (inp.Has("moved"))
                foreach (var e in inp.List("moved"))
                    s.Bodies[e[0].GetInt32()].Pos = Vec(e[1]);
            return s;
        }

        public static SentaiBody AddBody(SentaiState s, int pid, string nm, Vector3 pos)
        {
            var b = new SentaiBody { Pid = pid, PName = nm, Pos = pos };
            s.Bodies[pid] = b;
            return b;
        }

        /// <summary>world(): the fake physics step's result, [[pid, pos, vel, knocked, air_t, aim_flat], ...].</summary>
        public static void World(SentaiState s, JsonElement wd)
        {
            foreach (var e in wd.EnumerateArray())
            {
                var p = s.Bodies[e[0].GetInt32()];
                p.Pos = Vec(e[1]);
                p.Vel = Vec(e[2]);
                p.Knocked = e[3].GetDouble();
                p.AirT = e[4].GetDouble();
                p.AimFlat = Vec(e[5]);
            }
        }

        /// <summary>rand_input(): [pid, m, a | null, b] -> game.inputs[pid] = {m, r: m, (a), b}.</summary>
        public static SentaiInput Input(SentaiState s, JsonElement e)
        {
            var mv = Vec2(e[1]);
            var inp = new SentaiInput { M = mv, R = mv, A = VecOrNull(e[2]), B = e[3].GetInt32() };
            s.Inputs[e[0].GetInt32()] = inp;
            return inp;
        }

        static double D(JsonElement e) => e.GetDouble();
        static int I(JsonElement e) => e.GetInt32();
        static bool B(JsonElement e) => e.GetBoolean();

        /// <summary>setf(): ["set", what, id, field, value].</summary>
        public static void Set(SentaiState s, JsonElement op)
        {
            string what = op[1].GetString()!;
            string f = op[3].GetString()!;
            var v = op[4];
            switch (what)
            {
                case "k":
                {
                    var k = s.K[op[2].GetInt32()];
                    switch (f)
                    {
                        case "st": k.St = I(v); break;
                        case "form": k.Form = I(v); break;
                        case "wind": k.Wind = I(v); break;
                        case "hp": k.Hp = D(v); break;
                        case "grow": k.Grow = D(v); break;
                        case "wind_t": k.WindT = D(v); break;
                        case "beam_t": k.BeamT = D(v); break;
                        case "beam_a": k.BeamA = D(v); break;
                        case "air": k.Air = D(v); break;
                        case "t": k.T = D(v); break;
                        case "yaw": k.Yaw = D(v); break;
                        case "pos": k.Pos = Vec(v); break;
                        case "fin": k.Fin = I(v); break;
                        case "pt": k.Pt = D(v); break;
                        case "sw": k.Sw = I(v); break;
                        case "sl": k.Sl = I(v); break;
                        case "launch_cd": k.LaunchCd = D(v); break;
                        case "jn": k.Jn = I(v); break;
                        default: throw new ArgumentException("set k " + f);
                    }
                    break;
                }
                case "h":
                {
                    var h = s.HR[op[2].GetInt32()];
                    switch (f)
                    {
                        case "sp": h.Sp = D(v); break;
                        case "sp_max": h.SpMax = B(v); break;
                        case "mv": h.Mv = I(v); break;
                        case "hold": h.Hold = D(v); break;
                        case "inv": h.Inv = D(v); break;
                        case "roll_t": h.RollT = D(v); break;
                        case "pose_t": h.PoseT = D(v); break;
                        case "pose_cd": h.PoseCd = D(v); break;
                        case "cd": h.Cd = D(v); break;
                        case "chain": h.Chain = I(v); break;
                        case "chain_t": h.ChainT = D(v); break;
                        case "combo_t": h.ComboT = D(v); break;
                        case "ko_t": h.KoT = D(v); break;
                        case "flung": h.Flung = B(v); break;
                        case "dive_t": h.DiveT = D(v); break;
                        case "roll_d": h.RollD = Vec(v); break;
                        case "roll_cd": h.RollCd = D(v); break;
                        case "blast_cd": h.BlastCd = D(v); break;
                        case "heavy_cd": h.HeavyCd = D(v); break;
                        case "hit_t": h.HitT = D(v); break;
                        case "sp_t": h.SpT = D(v); break;
                        case "ci": h.Ci = I(v); break;
                        default: throw new ArgumentException("set h " + f);
                    }
                    break;
                }
                case "s":
                {
                    var q = s.SQ[op[2].GetInt32()];
                    switch (f)
                    {
                        case "st": q.St = I(v); break;
                        case "open": q.Open = I(v); break;
                        case "open_t": q.OpenT = D(v); break;
                        case "sup": q.Sup = B(v); break;
                        case "sup_t": q.SupT = D(v); break;
                        case "gauge": q.Gauge = D(v); break;
                        case "bust_t": q.BustT = D(v); break;
                        case "hp": q.Hp = D(v); break;
                        case "t": q.T = D(v); break;
                        case "ccd": q.Ccd = D(v); break;
                        case "stag": q.Stag = D(v); break;
                        case "trip": q.Trip = D(v); break;
                        case "yaw": q.Yaw = D(v); break;
                        case "pos": q.Pos = Vec(v); break;
                        case "team_t": q.TeamT = D(v); break;
                        case "burst_t": q.BurstT = D(v); break;
                        case "down_t": q.DownT = D(v); break;
                        case "press":
                            q.Press = new GdDict<int, double>();
                            foreach (var pr in v.EnumerateArray())
                                q.Press[pr[0].GetInt32()] = pr[1].GetDouble();
                            break;
                        default: throw new ArgumentException("set s " + f);
                    }
                    break;
                }
                case "b":
                {
                    var p = s.Bodies[op[2].GetInt32()];
                    switch (f)
                    {
                        case "global_position": p.Pos = Vec(v); break;
                        case "knocked": p.Knocked = D(v); break;
                        case "freeze": p.Freeze = B(v); break;
                        case "_air_t": p.AirT = D(v); break;
                        case "linear_velocity": p.Vel = Vec(v); break;
                        case "aim_flat": p.AimFlat = Vec(v); break;
                        default: throw new ArgumentException("set b " + f);
                    }
                    break;
                }
                case "c":
                {
                    var c = s.City[op[2].GetInt32()];
                    switch (f)
                    {
                        case "hp": c.Hp = I(v); break;
                        case "up": c.Up = B(v); break;
                        default: throw new ArgumentException("set c " + f);
                    }
                    break;
                }
                case "g":
                    switch (f)
                    {
                        case "_now": s.Now = D(v); break;
                        case "_flat": s.Flat = D(v); break;
                        case "phase": s.Phase = v.GetString()!; break;
                        case "_lab_dmg": s.LabDmg = D(v); break;
                        default: throw new ArgumentException("set g " + f);
                    }
                    break;
                default:
                    throw new ArgumentException("set " + what);
            }
        }

        /// <summary>Compare one step's calls and (when the golden has it) state.</summary>
        public static void Check(GoldenItem item, int si, JsonElement step, SentaiState s)
        {
            Golden.Check(item, SentaiDump.Calls(s), $"steps[{si}].calls", Tol.Exact);
            if (step.Has("state"))
                Golden.Check(item, SentaiDump.State(s), $"steps[{si}].state", Tol.Exact);
        }
    }
}
