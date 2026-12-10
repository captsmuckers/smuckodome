// Replays a Big Rick golden session (tools/port_export/_big_rick_base.gd apply / dump) against the C# rules.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.BigRick;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.BigRick
{
    public sealed class BrSession
    {
        public readonly RickWorld W;
        public RickState S => W.S;
        public readonly List<object> Log = new List<object>();
        int _eid = 6000;

        public BrSession(long seed)
        {
            W = new RickWorld(new GodotGlobalRandom(seed), () => ++_eid);
        }

        static double[] V(Vector3 v) => BrLog.V(v);
        static Vector3 Vec(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        public RickBody AddPlayer(int pid, string name, Vector3 pos, bool named = true)
        {
            var b = new RickBody { Pid = pid, PName = name, Pos = pos };
            W.R.Bodies[pid] = b;
            W.R.Everyone.Add(pid);
            if (named)
                W.R.Names[pid] = name;
            return b;
        }

        /// <summary>The roster rows [pid, name, pos (, named)] of the golden "in".</summary>
        public void Roster(JsonElement rows)
        {
            foreach (var row in rows.EnumerateArray())
            {
                bool named = row.GetArrayLength() < 4 || row[3].ValueKind != JsonValueKind.False;
                AddPlayer(row[0].GetInt32(), row[1].GetString()!, row[2].ValueKind == JsonValueKind.Array ? Vec(row[2]) : Vector3.Zero, named);
            }
        }

        /// <summary>Runs the ops; every "|" op dumps its keys. The dumps, in order.</summary>
        public List<object> Run(JsonElement ops)
        {
            var steps = new List<object>();
            foreach (var op in ops.EnumerateArray())
            {
                if (op[0].GetString() == "|")
                    steps.Add(Dump(op[1].EnumerateArray().Select(x => x.GetString()!).ToList()));
                else
                    Apply(op);
            }
            return steps;
        }

        RickBody Body(JsonElement e) => W.R.Bodies[e.GetInt32()];

        public void Apply(JsonElement op)
        {
            switch (op[0].GetString())
            {
                case "now": S.Now += op[1].GetDouble(); break;
                case "clock": S.RoundLeft -= op[1].GetDouble(); break;
                case "body":
                {
                    var p = Body(op[1]);
                    p.Pos = Vec(op[2]);
                    p.Vel = Vec(op[3]);
                    p.Knocked = op[4].GetDouble();
                    int g = op[5].GetInt32();
                    p.Grab = g > 0 ? (S.Ents.Has(g) ? g : 0) : g;
                    p.Freeze = op[6].GetBoolean();
                    break;
                }
                case "meta":
                {
                    var p = Body(op[1]);
                    p.Grabbers = op[2].GetInt32();
                    p.LastToucher = op[3].GetInt32();
                    break;
                }
                case "aim":
                {
                    var p = Body(op[1]);
                    p.Aim = Vec(op[2]);
                    p.AimFlat = Vec(op[3]);
                    p.Facing = Vec(op[4]);
                    break;
                }
                case "flags":
                {
                    var p = Body(op[1]);
                    p.NetFlags = op[2].GetInt32();
                    p.SlapCd = op[3].GetDouble();
                    p.InVehicle = op[4].GetBoolean();
                    break;
                }
                case "leave":
                {
                    int pid = op[1].GetInt32();
                    W.R.Bodies.Remove(pid);
                    W.R.Everyone.Remove(pid);
                    W.R.Names.Remove(pid);
                    break;
                }
                case "bench":
                    if (op[2].GetBoolean())
                        W.R.Benched.Add(op[1].GetInt32());
                    else
                        W.R.Benched.Remove(op[1].GetInt32());
                    break;
                case "in": S.InputB[op[1].GetInt32()] = op[2].GetInt32(); break;
                case "prev": S.PrevB[op[1].GetInt32()] = op[2].GetInt32(); break;
                case "ent":
                {
                    var e = S.Ents.Get(op[1].GetInt32(), null!);
                    if (e != null)
                    {
                        e.Pos = Vec(op[2]);
                        e.Vel = Vec(op[3]);
                        e.Grabbers = op[4].GetInt32();
                        e.LastToucher = op[5].GetInt32();
                    }
                    break;
                }
                case "gone": S.Ents.Remove(op[1].GetInt32()); break;
                case "join": AddPlayer(op[1].GetInt32(), "Late" + op[1].GetInt32(), new Vector3(0, 1, 9)); break;
                case "hold": S.Hold = new RickHold { T = 0.0, TT = RickRules.LiftT, Hits = 0, Wr = 0 }; break;
                case "tramp": S.TrampT[op[1].GetInt32()] = S.Now; break;
                case "rick": S.RickPos = Vec(op[1]); break;
                case "set": Set(op[1].GetString()!, op[2]); break;
                case "call": Call(op); break;
                default: throw new InvalidOperationException("unknown op " + op);
            }
        }

        void Set(string k, JsonElement v)
        {
            switch (k)
            {
                case "awake": S.Awake = v.GetDouble(); break;
                case "total": S.Total = v.GetDouble(); break;
                case "_wobble": S.Wobble = v.GetDouble(); break;
                case "_yaw": S.Yaw = v.GetDouble(); break;
                case "_cool": S.Cool = v.GetDouble(); break;
                case "_snack_cd": S.SnackCd = v.GetDouble(); break;
                case "_chug_cd": S.ChugCd = v.GetDouble(); break;
                case "_unmanned_t": S.UnmannedT = v.GetDouble(); break;
                case "_laugh_cd": S.LaughCd = v.GetDouble(); break;
                case "_st_t": S.StT = v.GetDouble(); break;
                case "round_time": S.RoundTime = v.GetDouble(); break;
                case "round_left": S.RoundLeft = v.GetDouble(); break;
                case "_hic_t": S.HicT = v.GetDouble(); break;
                case "_burp_t": S.BurpT = v.GetDouble(); break;
                case "_flip_t": S.FlipT = v.GetDouble(); break;
                case "_table_t": S.TableT = v.GetDouble(); break;
                case "round_n": S.RoundN = v.GetInt32(); break;
                case "_target": S.Target = v.GetInt32(); break;
                case "_held_pid": S.HeldPid = v.GetInt32(); break;
                case "_eaten_pid": S.EatenPid = v.GetInt32(); break;
                case "wipes": S.Wipes = v.GetInt32(); break;
                case "_st": S.St = v.GetString()!; break;
                case "_pose": S.Pose = v.GetString()!; break;
                case "phase": S.Phase = v.GetString()!; break;
                case "_x_difficulty": S.Difficulty = v.GetString()!; break;
                case "_won": S.Won = v.GetBoolean(); break;
                case "_finale": S.Finale = v.GetBoolean(); break;
                case "_attacks_on": S.AttacksOn = v.GetBoolean(); break;
                case "_cannon_done": S.CannonDone = v.GetBoolean(); break;
                case "_assist_on": S.AssistOn = v.GetBoolean(); break;
                case "lab": S.Lab = v.GetString()!; break;
                case "short": S.ShortRounds = v.GetBoolean(); break;
                default: throw new InvalidOperationException("unknown set " + k);
            }
        }

        void Call(JsonElement op)
        {
            string f = op[1].GetString()!;
            double Dt() => op[2].GetDouble();
            switch (f)
            {
                case "setup_round": RickRules.SetupRound(W, op[2].GetInt32()); break;
                case "_win": RickRules.Win(W, op[2].GetString()!); break;
                case "_push_rick": RickRules.PushRick(S); break;
                case "_spawn_food":
                    RickRules.SpawnFood(S, W.CrewN, op[2].GetString()!, Vec(op[3]), Vec(op[4]), op[5].GetBoolean(), W.NewEid, W.G, W.Ev);
                    break;
                case "_damage": RickRules.Damage(S, op[2].GetInt32(), op[3].GetDouble(), W.Ev); break;
                case "down_player": RickRules.DownPlayer(S, W.R, Body(op[2]), W.Ev); break;
                case "on_slap": RickRules.OnSlap(S, op[2].GetInt32(), W.R.Bodies.Get(op[3].GetInt32(), null!), W.Ev); break;
                case "on_player_fell": RickRules.OnPlayerFell(W, Body(op[2])); break;
                case "on_prop_fell":
                    if (S.Ents.Has(op[2].GetInt32()))
                        RickRules.OnPropFell(W, op[2].GetInt32());
                    break;
                case "recompute_target": RickRules.RecomputeTarget(S, W.CrewN); break;
                case "_voice_range": RickRules.VoiceRange(W); break;
                case "_start": RickRules.Start(W, op[2].GetString()!, W.R.Bodies.Get(op[3].GetInt32(), null!)); break;
                case "_start_finale": RickRules.StartFinale(W); break;
                case "_choose_attack": RickRules.ChooseAttack(W); break;
                case "_tip_over": RickRules.TipOver(W); break;
                case "_grab_player": RickRules.GrabPlayer(W, Body(op[2])); break;
                case "_swallow": RickRules.Swallow(W, Body(op[2]), op[3].GetInt32()); break;
                case "_drop_held": RickRules.DropHeld(W, op[2].GetBoolean()); break;
                case "on_hold": RickRules.OnHold(W, op[2].GetInt32(), op[3].GetString()!, op[4].GetDouble()); break;
                case "on_button": RickRules.OnButton(W, op[2].GetInt32(), op[3].GetString()!); break;
                case "_take_hose": RickRules.TakeHose(W, op[2].GetInt32(), Body(op[3])); break;
                case "_drop_hose": RickRules.DropHose(W, op[2].GetInt32()); break;
                case "_spawn_hoses": RickRules.SpawnHoses(W); break;
                case "_spawn_cake": RickRules.SpawnCake(W); break;
                case "_end_chug": RickRules.EndChug(W, op[2].GetBoolean()); break;
                case "_tick_food": RickRules.TickFood(W, Dt()); break;
                case "_tick_players": RickRules.TickPlayers(W, Dt()); break;
                case "_tick_supply": RickRules.TickSupply(S, W.CrewN, Dt(), W.NewEid, W.G, W.Ev); break;
                case "_tick_downs": RickRules.TickDowns(S, W.R, Dt(), W.G, W.Ev); break;
                case "_tick_rick": RickRules.TickRick(W, Dt()); break;
                case "_tick_idle": RickRules.TickIdle(W, Dt()); break;
                case "_tick_kegs": RickRules.TickKegs(W, Dt()); break;
                case "_tick_spat": RickRules.TickSpat(W); break;
                case "_check_snacks": RickRules.CheckSnacks(W); break;
                case "_tick_face_slaps": RickRules.TickFaceSlaps(W); break;
                case "round_tick": RickRules.RoundTick(W, Dt()); break;
                case "bot_input":
                {
                    var bi = RickRules.BotInput(W, op[2].GetInt32(), op[3].GetDouble());
                    Log.AddRange(BrLog.Drain(W.Ev));
                    var d = new Dictionary<string, object>();
                    if (bi.M != null) d["m"] = new double[] { bi.M.Value.X, bi.M.Value.Y };
                    if (bi.A != null) d["a"] = V(bi.A.Value);
                    if (bi.B != null) d["b"] = bi.B.Value;
                    Log.Add(new object[] { "bot", op[2].GetInt32(), d });
                    return;
                }
                default: throw new InvalidOperationException("unknown call " + f);
            }
            Log.AddRange(BrLog.Drain(W.Ev));
        }

        static List<object> Pairs<T>(GdDict<int, T> d) => d.Select(kv => (object)new object?[] { kv.Key, kv.Value }).ToList();
        static List<object> Pairs<T>(GdDict<string, T> d) => d.Select(kv => (object)new object?[] { kv.Key, kv.Value }).ToList();

        static Dictionary<string, object> Atk(RickAtk a)
        {
            var o = new Dictionary<string, object>();
            if (a.Id != null) o["id"] = a.Id;
            if (a.T != null) o["T"] = a.T.Value;
            if (a.Tgt != null) o["tgt"] = a.Tgt.Value;
            if (a.Rec != null) o["rec"] = a.Rec.Value;
            if (a.Yaw != null) o["yaw"] = a.Yaw.Value;
            if (a.C != null) o["c"] = V(a.C.Value);
            if (a.C2 != null) o["c2"] = V(a.C2.Value);
            if (a.Keg != null) o["keg"] = a.Keg.Value;
            if (a.From != null) o["from"] = V(a.From.Value);
            return o;
        }

        public Dictionary<string, object?> Dump(List<string> keys)
        {
            var o = new Dictionary<string, object?>();
            foreach (var k in keys)
            {
                switch (k)
                {
                    case "calls":
                        Log.AddRange(BrLog.Drain(W.Ev));
                        o["calls"] = Log.ToList();
                        Log.Clear();
                        break;
                    case "hp": o["hp"] = new[] { S.Total, S.Awake }; break;
                    case "rick":
                        o["rick"] = new Dictionary<string, object>
                        {
                            ["st"] = S.St, ["st_t"] = S.StT, ["pose"] = S.Pose, ["restart"] = S.Restart, ["yaw"] = S.Yaw, ["pos"] = V(S.RickPos),
                            ["rig"] = new object[] { S.RigYaw, S.RigPose, S.RigRestart }, ["target"] = S.Target, ["cool"] = S.Cool,
                            ["atk"] = Atk(S.Atk), ["last"] = new[] { S.LastAtk, S.LastAtk2 }, ["laugh"] = new object[] { S.LaughCd, S.LaughPending },
                            ["seen"] = S.Seen.Keys(), ["hic"] = S.HicT,
                        };
                        break;
                    case "crew":
                        o["crew"] = new Dictionary<string, object>
                        {
                            ["down"] = S.Down.Select(kv => new object[] { kv.Key, kv.Value.T, kv.Value.Slaps }).ToList(),
                            ["up_t"] = Pairs(S.UpT), ["held"] = S.HeldPid, ["eaten"] = S.EatenPid, ["spat"] = Pairs(S.Spat),
                            ["snack_t"] = Pairs(S.SnackT), ["snack_cd"] = S.SnackCd,
                            ["hold"] = S.Hold == null ? new Dictionary<string, object>()
                                : new Dictionary<string, object> { ["t"] = S.Hold.T, ["T"] = S.Hold.TT, ["hits"] = S.Hold.Hits, ["wr"] = S.Hold.Wr },
                            ["rescuers"] = S.Rescuers.Keys(), ["carried"] = S.Carried.Keys(), ["oob"] = Pairs(S.Oob), ["tramp"] = Pairs(S.TrampT),
                            ["ankle"] = Pairs(S.AnkleT), ["boosted"] = S.Boosted.Keys(),
                            ["aggro"] = S.Aggro.Select(e => new object[] { e.T, e.Pid, e.Amt }).ToList(),
                        };
                        break;
                    case "bodies":
                        o["bodies"] = W.R.Bodies.Select(kv =>
                        {
                            var p = kv.Value;
                            return (object)new object[] { kv.Key, V(p.Pos), V(p.Vel), p.Knocked, p.Freeze, V(p.LastV), V(p.Aim), V(p.AimFlat), V(p.Facing), p.SlapCd };
                        }).ToList();
                        break;
                    case "food":
                        o["food"] = S.Food.Select(kv =>
                        {
                            var f = kv.Value;
                            var e = S.Ents.Get(kv.Key, null!);
                            return (object)new object?[] { kv.Key, f.K, f.Fly, f.Held, f.By, f.Flip, V(f.Prev), f.T, f.Boop, f.FF,
                                V(f.P0 ?? Vector3.Zero), f.T0 ?? -1.0, f.Air, e != null ? V(e.Vel) : null, e != null ? V(e.LastV) : null };
                        }).ToList();
                        o["order"] = S.FoodOrder.ToList();
                        o["food_max"] = S.FoodMax;
                        break;
                    case "decals":
                        o["decals"] = S.Decals.Select(d => (object)new object[] { d.K, V(d.P), d.Yaw, d.A, d.B, d.T, d.TT }).ToList();
                        break;
                    case "tally":
                        o["tally"] = new Dictionary<string, object>
                        {
                            ["dealt"] = Pairs(S.Dealt), ["mouth_hits"] = Pairs(S.MouthHits), ["long_shot"] = Pairs(S.LongShot), ["hero"] = Pairs(S.Hero),
                            ["friendly"] = Pairs(S.Friendly), ["medic"] = Pairs(S.Medic), ["downs"] = Pairs(S.Downs), ["mad_s"] = Pairs(S.MadS),
                            ["burped"] = Pairs(S.Burped), ["wipes"] = S.Wipes, ["rescues"] = Pairs(S.Rescues), ["grabbed"] = Pairs(S.Grabbed),
                            ["eaten"] = Pairs(S.Eaten), ["fed_friend"] = Pairs(S.FedFriend), ["pumped"] = Pairs(S.Pumped), ["poured"] = Pairs(S.Poured),
                            ["face_slaps"] = Pairs(S.FaceSlaps), ["tips"] = S.Tips, ["chugged"] = S.Chugged, ["cake_boss"] = Pairs(S.CakeBoss),
                        };
                        break;
                    case "kegs":
                        o["kegs"] = new Dictionary<string, object>
                        {
                            ["hoses"] = S.Hoses.Select(h => (object)new object[] { h.Eid, V(h.Pos), V(h.Fwd), h.State, h.Freeze, h.Keg, h.SprayUp ?? -1.0 }).ToList(),
                            ["by"] = S.HoseBy.ToList(), ["pumping"] = S.Pumping.ToList(), ["pump_t"] = S.PumpT.ToList(), ["psi"] = S.Psi.ToList(),
                            ["unmanned"] = S.UnmannedT, ["chug_cd"] = S.ChugCd, ["wobble"] = S.Wobble, ["jobs"] = Pairs(S.Jobs), ["jobs_t"] = S.JobsT,
                        };
                        break;
                    case "m4":
                        o["m4"] = new Dictionary<string, object?>
                        {
                            ["cannon_done"] = S.CannonDone,
                            ["wave"] = S.Wave == null ? new Dictionary<string, object>()
                                : new Dictionary<string, object> { ["r"] = S.Wave.R, ["hit"] = S.Wave.Hit.Keys() },
                            ["finale"] = S.Finale, ["cake"] = S.Cake == null ? null : new object[] { S.Cake.Eid, V(S.Cake.Pos), S.Cake.State },
                            ["cake_bad_t"] = S.CakeBadT, ["burp_t"] = S.BurpT, ["finale_burp"] = S.FinaleBurp, ["won"] = S.Won, ["finish"] = S.Finish,
                            ["won_t"] = S.WonT, ["cake_best"] = S.CakeBest, ["snore"] = S.SnoreT,
                        };
                        break;
                    case "round":
                        o["round"] = new Dictionary<string, object>
                        {
                            ["round_n"] = S.RoundN, ["round_time"] = S.RoundTime, ["round_left"] = S.RoundLeft, ["match_t"] = S.MatchT,
                            ["notch"] = Pairs(S.NotchHit), ["attacks_on"] = S.AttacksOn, ["flip_t"] = S.FlipT, ["table_t"] = S.TableT,
                        };
                        break;
                    case "bots":
                        o["bots"] = new Dictionary<string, object>
                        {
                            ["bs"] = S.Bs.ToDictionary(kv => kv.Key.ToString(), kv => (object)new object[] { kv.Value.Food, V(kv.Value.Spot), kv.Value.Re, kv.Value.Hold, kv.Value.React }),
                            ["seen"] = Pairs(S.BotSeen), ["crew"] = S.Crew.ToList(), ["crew_t"] = S.CrewT, ["hover"] = Pairs(S.Hover),
                        };
                        break;
                    case "vfx":
                        o["vfx"] = W.R.Bodies.Select(kv => (object)new object[] { kv.Key, RickRules.VoiceFx(S, kv.Key), RickRules.UnstuckAllowed(S, kv.Key) }).ToList();
                        break;
                    case "hud":
                    {
                        var h = RickRules.Hud(S);
                        o["hud"] = new object[] { h.Title, h.Timer, h.Lines, h.Center };
                        break;
                    }
                    default: throw new InvalidOperationException("unknown dump key " + k);
                }
            }
            return o;
        }
    }
}
