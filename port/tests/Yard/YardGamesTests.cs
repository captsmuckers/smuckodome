// scripts/lobby/{courts,throws,toys}.gd server rules -> port/core/Yard/{CourtRules,ThrowRules,ToyRules}.cs, against
// golden/yard_games (tools/port_export/yard_games.gd). The exporter ran the real functions in a scripted world (no
// physics engine): each frame's "in" is what the director changed on the bodies since the last tick, the "out" is
// every engine call the tick made, in order, plus the rules' state (on the frames that called something, and every
// 60th).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Yard;

namespace SmuckoDome.Core.Tests.Yard
{
    public class YardGamesTests
    {
        /// <summary>The exporter's fakes: a world of bodies by eid (spawned ids from 100), players 1..n (eid 900+pid)
        /// named in the item, and every call recorded in the exporter's format.</summary>
        internal sealed class World : IYardWorld
        {
            public readonly Dictionary<int, YardBody> Live = new Dictionary<int, YardBody>();
            public readonly Dictionary<int, YardBody> All = new Dictionary<int, YardBody>();
            public readonly List<int> Order = new List<int>();
            public readonly List<YardBody> PlayerList = new List<YardBody>();
            public readonly Dictionary<int, string> Names = new Dictionary<int, string>();
            public readonly List<object?> Log = new List<object?>();
            public int NextEid = 100;

            public YardBody AddPlayer(int pid, string name)
            {
                var p = new YardBody { Eid = 900 + pid, PeerId = pid, PName = name, IsPlayer = true };
                PlayerList.Add(p);
                Names[pid] = name;
                return p;
            }

            public YardBody? Alive(int eid) => Live.TryGetValue(eid, out var e) ? e : null;
            public bool HasPlayer(int pid) => PlayerList.Any(p => p.PeerId == pid);
            public YardBody? Player(int pid) => PlayerList.FirstOrDefault(p => p.PeerId == pid);
            public string PNameOf(int pid) => Names.TryGetValue(pid, out var n) ? n : "someone";
            public IReadOnlyList<YardBody> Players => PlayerList;
            public IReadOnlyList<YardBody> Entities => Order.Where(Live.ContainsKey).Select(i => Live[i]).ToList();

            public YardBody Spawn(string kind, string toy, Vector3 pos, Vector3 rotDeg)
            {
                var e = new YardBody { Eid = NextEid++, Pos = pos, Toy = toy, IsVehicle = kind == "vehicle" };
                Live[e.Eid] = e;
                All[e.Eid] = e;
                Order.Add(e.Eid);
                Log.Add(new object?[] { "spawn", kind, toy, e.Eid, V(pos), V(rotDeg) });
                return e;
            }

            public void Despawn(int eid)
            {
                Live.Remove(eid);
                Log.Add(new object?[] { "despawn", eid });
            }

            public void Note(int pid, string text, bool big) => Log.Add(new object?[] { "note", pid, text, big });
            public void Announce(string text) => Log.Add(new object?[] { "say", text });
            public void Fx(string name, Vector3 pos, double size) => Log.Add(new object?[] { "fx", name, V(pos), size });
            public void Sfx(string ev, Vector3 pos, double size, double pitch) => Log.Add(new object?[] { "sfx", ev, V(pos), size, pitch });
            public void Boards(string hoop, string lane) => Log.Add(new object?[] { "bcast", "_c_boards", hoop, lane });
            public void Me(int pid, string part, IReadOnlyList<KeyValuePair<string, object>> d)
            {
                var m = new Dictionary<string, object?>();
                foreach (var kv in d)
                    m[kv.Key] = kv.Value;
                Log.Add(new object?[] { "to", pid, "_c_me", m });
            }
            public void Gust(Vector3 pos, Vector3 dir) => Log.Add(new object?[] { "bcast", "_c_gust", V(pos), V(dir) });
            public void Wash(int eid) => Log.Add(new object?[] { "bcast", "_c_wash", eid });
            public void Put(YardBody e, Vector3 pos, Vector3 rotDeg) => Log.Add(new object?[] { "put", e.Eid, V(pos), V(rotDeg) });
            public void Drop(YardBody e) => Log.Add(new object?[] { "drop", e.Eid });
            public void Freeze(YardBody e, bool on) => Log.Add(new object?[] { "freeze", e.Eid, on });
            public void Gravity(YardBody e, double scale) => Log.Add(new object?[] { "gravity", e.Eid, scale });
            public void Damp(YardBody e, double damp) => Log.Add(new object?[] { "damp", e.Eid, damp });
            public void Eject(YardBody e) => Log.Add(new object?[] { "eject", e.Eid });
            public void Force(YardBody e, Vector3 f) => Log.Add(new object?[] { "force", e.Eid, V(f) });
            public void Impulse(YardBody e, Vector3 j) => Log.Add(new object?[] { "impulse", e.Eid, V(j) });
            public void Knock(YardBody e, double t) => Log.Add(new object?[] { "knock", e.Eid, t });
            public void Release(YardBody p)
            {
                Log.Add(new object?[] { "release", p.PeerId });
                p.GrabTarget = null;
            }
            public void Velocity(YardBody e) { }
            public void Moved(YardBody e) { }

            public List<object?> Take()
            {
                var o = new List<object?>(Log);
                Log.Clear();
                return o;
            }

            /// <summary>One frame's director changes: [eid, pos, up, vel, grabbers, last_toucher, freeze, (crew,
            /// float_pid, let_go)] sets the body, [eid] removes it.</summary>
            public void Apply(JsonElement deltas)
            {
                foreach (var d in deltas.EnumerateArray())
                {
                    int eid = d[0].GetInt32();
                    if (d.GetArrayLength() == 1)
                    {
                        Live.Remove(eid);
                        continue;
                    }
                    var e = Live[eid];
                    e.Pos = Vec(d[1]);
                    e.Up = Vec(d[2]);
                    e.Vel = Vec(d[3]);
                    e.Grabbers = d[4].GetInt32();
                    e.LastToucher = d[5].GetInt32();
                    e.Freeze = d[6].GetBoolean();
                    if (d.GetArrayLength() > 7)
                    {
                        e.Crew = d[7].GetInt32();
                        e.FloatPid = d[8].GetBoolean() ? 1 : 0;
                        e.LetGo = d[9].GetBoolean();
                    }
                }
            }
        }

        internal static float[] V(Vector3 v) => new[] { v.X, v.Y, v.Z };
        internal static Vector3 Vec(JsonElement a) => new Vector3((float)a[0].GetDouble(), (float)a[1].GetDouble(), (float)a[2].GetDouble());

        static World PlayersOf(GoldenItem item)
        {
            var w = new World();
            var ids = item.In.IntList("players");
            var names = item.In.StrList("names");
            for (int i = 0; i < ids.Count; i++)
                w.AddPlayer(ids[i], names[i]);
            return w;
        }

        /// <summary>Runs the frames; checks the sparse "out" frames ({f, log, st}).</summary>
        static void Frames(GoldenItem item, World w, Action<JsonElement> before, Action<double> tick, Func<object> state,
            Func<JsonElement, double>? dtOf = null)
        {
            var outs = item.Out.List("frames");
            int k = 0;
            var frames = item.In.List("frames");
            for (int f = 0; f < frames.Count; f++)
            {
                before(frames[f]);
                tick(dtOf != null ? dtOf(frames[f]) : 1.0 / 60.0);
                var log = w.Take();
                bool want = k < outs.Count && outs[k].Int("f") == f;
                if (!want)
                {
                    if (log.Count > 0)
                        Assert.Fail($"{item.Where} frame {f}: C# called {log.Count} things, Godot nothing: first {GdJson.Stringify(log[0])}");
                    continue;
                }
                Golden.Check(item, new { f, log, st = state() }, $"frames[{k}]");
                k++;
            }
            Assert.That(k, Is.EqualTo(outs.Count), item.Where + ": frames left over");
        }

        [Test]
        public void Consts() => Golden.Run("yard_games", "consts", item =>
        {
            var o = new Dictionary<string, object?>
            {
                ["yard.X0"] = YardGames.X0, ["yard.X1"] = YardGames.X1, ["yard.Z0"] = YardGames.Z0, ["yard.Z1"] = YardGames.Z1,
                ["yard.CENTER"] = V(YardGames.Center), ["yard.SIZE"] = V(YardGames.Size), ["yard.RACK"] = V(YardGames.Rack),
                ["yard.BENCH_H"] = YardGames.BenchH, ["yard.BALLOON_POST"] = V(YardGames.BalloonPost), ["yard.TRAMP"] = V(YardGames.Tramp),
                ["yard.TRAMP_R"] = YardGames.TrampR, ["yard.TRAMP_TOP"] = YardGames.TrampTop, ["yard.GARAGE"] = V(YardGames.Garage),
                ["yard.GARAGE_W"] = YardGames.GarageW, ["yard.GARAGE_D"] = YardGames.GarageD, ["yard.BAY_X"] = YardGames.BayX,
                ["yard.TRACK"] = V(YardGames.Track), ["yard.TRACK_SIZE"] = new[] { YardGames.TrackSize.X, YardGames.TrackSize.Y },
                ["yard.ISLAND"] = V(YardGames.Island), ["yard.COURT"] = V(YardGames.Court),
                ["yard.COURT_SIZE"] = new[] { YardGames.CourtSize.X, YardGames.CourtSize.Y }, ["yard.HOOP"] = V(YardGames.Hoop),
                ["yard.RIM_R"] = YardGames.RimR, ["yard.BACKBOARD_Z"] = YardGames.BackboardZ, ["yard.LANE_X"] = YardGames.LaneX,
                ["yard.LANE_W"] = YardGames.LaneW, ["yard.FOUL_Z"] = YardGames.FoulZ, ["yard.LANE_END_Z"] = YardGames.LaneEndZ,
                ["yard.BACKSTOP_Z"] = YardGames.BackstopZ, ["yard.PIN_Z"] = YardGames.PinZ, ["yard.PIN_GAP"] = YardGames.PinGap,
                ["yard.BALL_HOME"] = V(YardGames.BallHome), ["yard.THROW_LINE_Z"] = YardGames.ThrowLineZ,
                ["yard.HOLE_BOARD"] = V(YardGames.HoleBoard), ["yard.BOARD_SIZE"] = new[] { YardGames.BoardSize.X, YardGames.BoardSize.Y },
                ["yard.BOARD_H"] = YardGames.BoardH, ["yard.HOLE"] = V(YardGames.Hole), ["yard.HOLE_W"] = YardGames.HoleW,
                ["yard.CAN_PLANK"] = V(YardGames.CanPlank), ["yard.CAN_N"] = YardGames.CanN,
                ["courts.BALL_R"] = YardGames.BallR, ["courts.STREAK_RESET_Y"] = YardGames.StreakResetY, ["courts.BALL_IDLE"] = YardGames.BallIdle,
                ["courts.BOWL_SETTLE"] = YardGames.BowlSettle, ["courts.BOWL_MAX_ROLL"] = YardGames.BowlMaxRoll, ["courts.PIN_H"] = YardGames.PinH,
                ["courts.PIN_R"] = YardGames.PinR,
                ["throws.HOLE_PTS"] = YardGames.HolePts, ["throws.BOARD_PTS"] = YardGames.BoardPts, ["throws.WIN_PTS"] = YardGames.WinPts,
                ["throws.BAG_BACK"] = YardGames.BagBack, ["throws.CAN_RESET"] = YardGames.CanReset, ["throws.CAN_IDLE"] = YardGames.CanIdle,
                ["toys.VEH_FLIP_T"] = YardGames.VehFlipT, ["toys.VEH_ABANDON"] = YardGames.VehAbandon, ["toys.RACK_IDLE"] = YardGames.RackIdle,
                ["toys.BALLOON_IDLE"] = YardGames.BalloonIdle, ["toys.BALLOON_AWAY"] = YardGames.BalloonAway, ["toys.RESPAWN_T"] = YardGames.RespawnT,
                ["toys.MAX_H"] = YardGames.MaxH, ["toys.RISE"] = YardGames.Rise, ["toys.MAX_BALLOONS"] = YardGames.MaxBalloons,
                ["toys.FALL_V"] = YardGames.FallV, ["toys.PAINT_MAX"] = YardGames.PaintMax, ["toys.PAINT_CD"] = YardGames.PaintCd,
                ["toys.PAINT_REFILL"] = YardGames.PaintRefill, ["toys.RPG_CD"] = YardGames.RpgCd, ["toys.ROCKET_SPEED"] = YardGames.RocketSpeed,
                ["toys.ROCKET_LIFE"] = YardGames.RocketLife, ["toys.BLAST_R"] = YardGames.BlastR, ["toys.BLOWER_LEN"] = YardGames.BlowerLen,
                ["toys.BLOWER_DEG"] = YardGames.BlowerDeg, ["toys.TRAMP_V"] = YardGames.TrampV, ["toys.POOL"] = V(YardGames.Pool),
                ["toys.POOL_R"] = YardGames.PoolR,
            };
            return o;
        }, Tol.Float32);

        [Test]
        public void Hoop() => Golden.Run("yard_games", "hoop", item =>
        {
            var w = PlayersOf(item);
            var c = new CourtRules(w);
            foreach (var p in item.In.List("streak"))
                c.Streak[p.Int(0)] = p.Int(1);
            c.ServerStart();
            Golden.Check(item, w.Take(), "start");
            Frames(item, w, fr => w.Apply(fr), c.Tick, () => new
            {
                streak = c.Streak, best = new object[] { c.BestN, c.BestName }, makes = c.Makes, swishes = c.Swishes,
                shot = c.Shot.Keys(), balls = c.Balls,
            });
            return item.Out.ToObject();   // (checked frame by frame above)
        });

        [Test]
        public void Lane() => Golden.Run("yard_games", "lane", item =>
        {
            var w = PlayersOf(item);
            var c = new CourtRules(w);
            c.ServerStart();
            Golden.Check(item, w.Take(), "start");
            Frames(item, w, fr => w.Apply(fr), c.Tick, () => new
            {
                state = c.BowlState, t = c.BowlT, roll = c.BowlRoll, bowler = c.Bowler, knock = c.KnockT, resets = c.Resets,
                bowl_log = c.BowlLog.Select(r => new object[] { r.What, r.Down }).ToList(), pins = c.Pins, ball = c.BowlBall,
            });
            return item.Out.ToObject();   // (checked frame by frame above)
        });

        [Test]
        public void Throws() => Golden.Run("yard_games", "throws", item =>
        {
            var w = PlayersOf(item);
            var t = new ThrowRules(w);
            t.ServerStart();
            foreach (var p in item.In.List("points"))
                t.Points[p.Int(0)] = p.Int(1);
            Golden.Check(item, w.Take(), "start");
            Frames(item, w, fr => w.Apply(fr), t.Tick, () => new
            {
                points = t.Points, holes = t.Holes, on_board = t.OnBoardN, wins = t.Wins, clears = t.Clears, can_resets = t.CanResets,
                all_down = t.AllDown, can_t = t.CanT, last_by = t.LastBy, last_t = t.LastT, thrown = t.Thrown.Keys(),
                back = t.Back.Keys(), cans = t.Cans,
            });
            return item.Out.ToObject();   // (checked frame by frame above)
        });

        /// <summary>The exporter's _make_slots (toys.gd server_start, trimmed).</summary>
        internal static void MakeSlots(ToyRules y)
        {
            double[] bays = { -29.0, -27.0, -25.0, -23.0 };
            for (int i = 0; i < 4; i++)
                y.Slot("veh", "kart", new Vector3((float)bays[i], 0.6f, 24.6f), 0.0);
            y.Slot("veh", "cart", new Vector3(-21.0f, 0.7f, 24.6f), 0.0);
            y.Slot("veh", "tub", new Vector3(-11.5f, 0.8f, 23.0f), 0.0);
            var top = new Vector3(8, 0, -4) + new Vector3(0, (float)(0.85 + 0.05), 0.15f);
            for (int i = 0; i < 2; i++)
                y.Slot("toy", "paintgun", top + new Vector3((float)(-2.9 + i * 0.9), 0.1f, 0), 0.0);
            y.Slot("toy", "rpg", top + new Vector3(-0.8f, 0.12f, 0), 90.0);
            y.Slot("toy", "frisbee", top + new Vector3(2.0f, 0.04f, 0), 0.0);
            for (int i = 0; i < 2; i++)
                y.Slot("toy", "balloon", new Vector3(12.8f, 0, -3.8f) + new Vector3((float)(-0.5 + i * 1.0), 2.1f, -0.25f), 0.0);
        }

        [Test]
        public void Slots() => Golden.Run("yard_games", "slots", item =>
        {
            var w = new World();
            w.AddPlayer(1, "Ann");
            w.AddPlayer(2, "Bob");
            var y = new ToyRules(w, new GodotGlobalRandom(0)) { AbandonV = item.In.Double("abandon"), RackIdleV = item.In.Double("rack_idle") };
            MakeSlots(y);
            for (int i = 0; i < y.Slots.Count; i++)
                y.SpawnSlot(i);
            Golden.Check(item, w.Take(), "start");
            Frames(item, w, fr => w.Apply(fr[1]), y.TickSlots, () => new
            {
                slots = y.Slots.Select(s => new object[] { s.Id, s.Idle, s.Flip, s.Wait }).ToList(), returns = y.Returns,
            }, fr => fr[0].GetDouble());
            return item.Out.ToObject();   // (checked frame by frame above)
        });

        [Test]
        public void Floats() => Golden.Run("yard_games", "floats", item =>
        {
            var w = new World();
            w.AddPlayer(1, "Ann");
            w.AddPlayer(2, "Bob");
            w.AddPlayer(3, "Zoë");
            var rng = new GodotGlobalRandom(0);
            var y = new ToyRules(w, rng);
            MakeSlots(y);
            for (int i = 0; i < y.Slots.Count; i++)
                y.SpawnSlot(i);
            for (int i = 0; i < 4; i++)
            {
                y.Slot("toy", "balloon", new Vector3(12.8f, 2.1f, -3.8f), 0.0);
                y.SpawnSlot(y.Slots.Count - 1);
            }
            w.Take();
            rng.Seed(item.In.Long("seed"));
            var outs = item.Out.List("frames");
            var frames = item.In.List("frames");
            int k = 0;
            for (int f = 0; f < frames.Count; f++)
            {
                var fr = frames[f];
                // the director: let_go / pop / a balloon gone, then the players' bodies
                foreach (var a in fr[0].EnumerateArray())
                {
                    string act = a[0].GetString()!;
                    if (act == "gone")
                        w.Live.Remove(a[1].GetInt32());
                    else if (act == "let_go")
                        y.LetGo(w.Player(a[1].GetInt32())!);
                    else
                        y.Pop(w.Player(a[1].GetInt32())!, a[2].GetInt32());
                }
                var pre = Compare.First(fr[1], w.Take(), $"in.frames[{f}][1]", Tol.Default);
                if (pre != null)
                    Assert.Fail(item.Where + ": " + pre);
                foreach (var pr in fr[2].EnumerateArray())
                {
                    var p = w.Player(pr[0].GetInt32())!;
                    p.Pos = Vec(pr[1]);
                    p.Vel = Vec(pr[2]);
                    p.InVehicle = pr[3].GetBoolean();
                    p.OnGround = pr[4].GetBoolean();
                    int g = pr[5].GetInt32();
                    p.GrabTarget = g != 0 ? w.All[g] : null;   // (a grabbed balloon the director then removed is still a valid node)
                }
                y.TickFloats(1.0 / 60.0, 0.0);
                var log = w.Take();
                foreach (var c in log)
                {
                    var a = (object?[])c!;
                    if ((string)a[0]! == "force")
                    {
                        var p = w.Player((int)a[1]! - 900);
                        if (p != null)
                            p.Vel.Y = (float)(p.Vel.Y + (((float[])a[2]!)[1] - 9.8) * (1.0 / 60.0));
                    }
                }
                bool want = k < outs.Count && outs[k].Int("f") == f;
                if (!want)
                {
                    if (log.Count > 0)
                        Assert.Fail($"{item.Where} frame {f}: C# called {log.Count} things, Godot nothing: first {GdJson.Stringify(log[0])}");
                    continue;
                }
                var st = new
                {
                    floats = y.Floats.Select(kv => new object[] { kv.Key, kv.Value }).ToList(), fall = y.Fall.Keys(),
                    players = w.PlayerList.Select(p => new object[] { p.Pos.Y, p.Vel.Y, p.GrabLock }).ToList(),
                    stats = new[] { y.Pops, y.LetGos },
                };
                Golden.Check(item, new { f, log, st }, $"frames[{k}]");
                k++;
            }
            Assert.That(k, Is.EqualTo(outs.Count), item.Where + ": frames left over");
            return new { frames = item.Out.Get("frames").ToObject(), next_randi = rng.Randi() };
        });

        [Test]
        public void Gear() => Golden.Run("yard_games", "gear", item =>
        {
            string kind = item.In.Str("kind");
            var w = new World();
            var rng = new GodotGlobalRandom(0);
            var y = new ToyRules(w, rng);
            if (kind == "refill")
            {
                MakeSlots(y);
                var ents0 = item.In.List("ents");
                w.NextEid = ents0[ents0.Count - y.Slots.Count].Int(0);   // (the slots were spawned last)
                for (int i = 0; i < y.Slots.Count; i++)
                    y.SpawnSlot(i);
            }
            // the bodies, in game.entities order
            foreach (var e in item.In.List("ents"))
            {
                int eid = e.Int(0);
                YardBody b;
                if (e[9].GetBoolean())
                {
                    b = w.AddPlayer(e[12].GetInt32(), new[] { "Ann", "Bob", "Zoë" }[e[12].GetInt32() - 1]);
                }
                else
                    b = w.Live.TryGetValue(eid, out var old) ? old : new YardBody { Eid = eid };
                b.Pos = Vec(e[1]);
                b.Up = Vec(e[2]);
                b.Vel = Vec(e[3]);
                b.Grabbers = e[4].GetInt32();
                b.LastToucher = e[5].GetInt32();
                b.Freeze = e[6].GetBoolean();
                b.Mass = (float)e[7].GetDouble();
                b.Rigid = e[8].GetBoolean();
                b.IsVehicle = e[10].GetBoolean();
                b.Toy = e[11].GetString()!;
                w.Live[eid] = b;
                if (!w.Order.Contains(eid))
                    w.Order.Add(eid);
            }
            w.Take();
            rng.Seed(item.In.Long("seed"));
            switch (kind)
            {
                case "refill":
                {
                    var pos = item.In.List("pos");
                    var am = item.In.List("ammo");
                    for (int i = 0; i < am.Count; i++)
                    {
                        int slot = am[i].Int(0);
                        y.Ammo[slot] = am[i].Double(1);
                        w.Live[y.Slots[slot].Id].Pos = Vec(pos[i]);
                    }
                    y.TickRefill(item.In.Double("dt"));
                    return new { ammo = y.Ammo.Select(kv => new object[] { kv.Key, kv.Value }).ToList(), log = w.Take() };
                }
                case "wash":
                    foreach (int eid in item.In.IntList("painted"))
                        y.Painted[eid] = true;
                    y.WashT = item.In.Double("wash_t");
                    y.TickWash(item.In.Double("dt"));
                    return new { painted = y.Painted.Keys(), wash_t = y.WashT, log = w.Take() };
                case "blast":
                    foreach (var f in item.In.List("floats"))
                        y.Floats[f.Int(0)] = f[1].EnumerateArray().Select(x => x.GetInt32()).ToList();
                    y.Blast(Vec(item.In.Get("at")), item.In.Int("by"));
                    return new
                    {
                        log = w.Take(), ang = w.Order.Where(w.Live.ContainsKey).Select(i => new object[] { i, V(w.Live[i].AngVel) }).ToList(),
                        blasts = y.Blasts, next_randi = rng.Randi(),
                    };
                case "blow":
                {
                    var p = w.Player(1)!;
                    p.AimFlat = Vec(item.In.Get("aim"));
                    y.GustT[1] = item.In.Double("gust_t");
                    y.Blow(p, w.Live[item.In.Int("tool_eid")], item.In.Double("dt"));
                    return new { log = w.Take(), gust_t = y.GustT[1] };
                }
                default:
                    y.TickTramp();
                    return new { log = w.Take(), vel = w.Order.Where(w.Live.ContainsKey).Select(i => new object[] { i, V(w.Live[i].Vel) }).ToList() };
            }
        });
    }
}
