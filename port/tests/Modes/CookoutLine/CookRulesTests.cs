// games/cookout_line/game.gd (orders, judging, serving) -> port/core/Modes/CookoutLine/CookRules.cs,
// against golden/cookout_line (tools/port_export/cookout_line.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.CookoutLine;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;

namespace SmuckoDome.Core.Tests.Modes.CookoutLine
{
    public class CookRulesTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        [Test]
        public void Consts() => Golden.Run("cookout_line", "consts", item => new
        {
            cook_t = CookRules.CookT,
            burn_t = CookRules.BurnT,
            belt_v = CookRules.BeltV,
            jolt_topple = CookRules.JoltTopple,
            tray_jolt = CookRules.TrayJolt,
            lean_max = CookRules.LeanMax,
            lean_time = CookRules.LeanTime,
            tip_max_deg = CookRules.TipMaxDeg,
            snap_r = CookRules.SnapR,
            snap_lo = CookRules.SnapLo,
            snap_hi = CookRules.SnapHi,
            max_layers = CookRules.MaxLayers,
            swipe_r = CookRules.SwipeR,
            swipe_cd = CookRules.SwipeCd,
            loose_life = CookRules.LooseLife,
            belt_stale = CookRules.BeltStale,
            max_ing = CookRules.MaxIng,
            pts_perfect = CookRules.PtsPerfect,
            pts_sloppy = CookRules.PtsSloppy,
            last_call = CookRules.LastCall,
            burnt_life = CookRules.BurntLife,
            refill_t = CookRules.RefillT,
            tray_respawn = CookRules.TrayRespawn,
            tray_home_t = CookRules.TrayHomeT,
            flex_deg = CookRules.FlexDeg,
            tray_mass = CookRules.TrayMass,
            steady_p = CookRules.SteadyP,
            steady_v = CookRules.SteadyV,
            grab_grace = CookRules.GrabGrace,
            snap_grace = CookRules.SnapGrace,
            release_grace = CookRules.ReleaseGrace,
            throw_k = CookRules.ThrowK,
            tray_jolt_held = CookRules.TrayJoltHeld,
            steady_k = CookRules.SteadyK,
            steady_d = CookRules.SteadyD,
            belt_x = CookRules.BeltX,
            table_x = CookRules.TableX,
            table_z = CookRules.TableZ,
            win_x = CookRules.WinX,
            win_z = CookRules.WinZ,
            grate_lo = V(CookRules.GrateLo),
            grate_hi = V(CookRules.GrateHi),
            board_dx = CookRules.BoardDx,
            ing = CookRules.Ing.Select(kv => new object[] { kv.Key, kv.Value.Name, kv.Value.H, kv.Value.Mass }).ToList(),
            patty_name = CookRules.PattyName,
            @short = CookRules.Short.ToDictionary(kv => kv.Key, kv => kv.Value),
            tiers = CookRules.Tiers.Select(t => t.Select(o => new object[] { o.Name, o.Mid }).ToList()).ToList(),
            round_time = CookRules.RoundTime,
            cam_dist = CookRules.CamDist,
            cam_pitch = CookRules.CamPitch,
            spawn_center = V(CookRules.SpawnCenter),
            allow_tape = CookRules.AllowTape,
            tape_flex_deg = CookRules.TapeFlexDeg,
            tape_snap_load = CookRules.TapeSnapLoad,
        });

        [Test]
        public void Geom() => Golden.Run("cookout_line", "geom", item =>
        {
            switch (item.In.Str("kind"))
            {
                case "side":
                {
                    int t = item.In.Int("t");
                    return (object)new
                    {
                        side = CookRules.Side(t),
                        hatch = CookRules.Hatch(t).Select(V).ToList(),
                        belt = CookRules.BeltBox(t).Select(V).ToList(),
                        bench = V(CookRules.BenchSpot),
                    };
                }
                case "slot":
                    return new { pos = V(CookRules.SlotPos(item.In.Int("t"), item.In.Int("slot"), item.In.Int("n"))) };
                case "spawn":
                {
                    var r = new CkRoster();
                    foreach (var row in item.In.List("roster"))
                    {
                        int pid = row[0].GetInt32();
                        int team = row[1].GetInt32();
                        if (row[2].GetBoolean())
                            r.Bodies[pid] = new CkBody { Pid = pid };
                        if (team >= 0)
                            r.Teams[pid] = team;
                    }
                    int p = item.In.Int("pid");
                    var pos = CookRules.RoundSpawn(r, p, item.In.Int("i"));
                    return new
                    {
                        pos = V(pos),
                        teams = r.Teams.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                        home = V(CookRules.HomeDir(r.Teams[p], ModeJson.Vec(item.In.Get("from")))),
                    };
                }
                default:
                {
                    var a = ModeJson.Vec2(item.In.Get("a"));
                    var c = ModeJson.Vec2(item.In.Get("c"));
                    var h = ModeJson.Vec2(item.In.Get("h"));
                    return new { hits = CookRules.SegHits(a, ModeJson.Vec2(item.In.Get("b")), c, h), inside = CookRules.Inside(a, c, h) };
                }
            }
        }, Tol.Exact);

        static List<CkSlot> ReadBoard(JsonElement b)
        {
            var o = new List<CkSlot>();
            foreach (var e in b.EnumerateArray())
            {
                if (e.GetArrayLength() == 0)
                    o.Add(new CkSlot());
                else if (e[0].GetString() == "wait" && e.GetArrayLength() == 2)
                    o.Add(new CkSlot { Wait = e[1].GetDouble() });
                else
                    o.Add(new CkSlot { Name = e[0].GetString(), Mid = e[1].EnumerateArray().Select(x => x.GetString()!).ToList(), Born = e[2].GetDouble() });
            }
            return o;
        }

        [Test]
        public void Judge() => Golden.Run("cookout_line", "judge", item =>
        {
            var s = new CkState();
            s.Boards[0] = ReadBoard(item.In.Get("board"));
            CookRules.UseBoard(s, 0);
            var tower = item.In.StrList("tower").ToList();
            var r = CookRules.JudgeKinds(s, tower);
            return new { res = r.Res, pts = r.Pts, slot = r.Slot, fit = CookRules.FitOrder(s, tower), text = CookRules.BoardText(s, 0) };
        });

        static object Slot(CkSlot o) => o.HasName ? new object[] { o.Name!, o.Mid!, o.Born } : o.Wait != null ? new object[] { "wait", o.Wait.Value } : new object[0];

        static object State(CkState s, CkRoster r) => new
        {
            boards = s.Boards.Select(b => b.Select(Slot).ToList()).ToList(),
            decks = s.Decks.Select(d => d.ToList()).ToList(),
            belt_t = s.BeltT.ToArray(),
            belt_dt = s.BeltDt.ToArray(),
            belt_cap = s.BeltCap.ToArray(),
            trays = s.Trays.Select(t => t.ToList()).ToList(),
            stacks = s.Stacks.Select(kv => new object[] { kv.Key, kv.Value.ToList() }).ToList(),
            queue = s.TrayQueue.Select(q => new object[] { q.T, q.Team, q.Slot }).ToList(),
            team_pts = s.TeamPts.ToArray(),
            burgers = s.Burgers.ToArray(),
            perfect_n = s.PerfectN.ToArray(),
            t_reached = s.TReached.ToArray(),
            topples = s.Topples.ToArray(),
            rejects = s.Rejects.ToArray(),
            served = Pairs(s.Served),
            thefts = Pairs(s.Thefts),
            alleyoops = Pairs(s.Alleyoops),
            poisoned = Pairs(s.Poisoned),
            wrecks = Pairs(s.Wrecks),
            drops = Pairs(s.Drops),
            ings = Pairs(s.Ings),
            cook = Pairs(s.Cook),
            flare_t = s.FlareT,
            dirty = s.BoardDirty,
            timeout = CookRules.TimeoutWinners(s, r),
            lines = CookRules.RoundLines(s),
        };

        static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        static List<object> Calls(CkEvents ev)
        {
            var calls = new List<object>();
            var game = new List<object>();
            foreach (var c in ev.Calls)
            {
                switch (c.Kind)
                {
                    case CkCallKind.Release: calls.Add(new object[] { "release", c.Pid }); break;
                    case CkCallKind.Points: calls.Add(new object[] { "points", c.Pid, c.F }); break;
                    case CkCallKind.Tray: calls.Add(new object[] { "tray", c.Team, c.Slot, c.Eid }); break;
                    case CkCallKind.Despawn: game.Add(new object[] { "despawn", c.Eid }); break;
                    case CkCallKind.Unjoin: break;   // (the export's game has no tape joints)
                    case CkCallKind.Fx: break;       // (the export's game.fx records nothing)
                    case CkCallKind.SpawnIng:
                    {
                        // The export's spawn records the transform: a belt's turn about +Y, or the replaced
                        // entity's (the fakes are never turned: identity).
                        float a = (float)c.F;
                        double[] x = c.Keep ? new double[] { 1, 0, 0 } : new double[] { System.MathF.Cos(a), 0, -System.MathF.Sin(a) };
                        game.Add(new object[] { "spawn", c.Eid, c.Text, c.Slot, V(c.Pos), x });
                        break;
                    }
                }
            }
            calls.AddRange(game);
            foreach (var x in ev.Said)
                calls.Add(new object[] { "say", x.Text, x.Big });
            ev.Calls.Clear();
            ev.Said.Clear();
            return calls;
        }

        static CkRoster Roster(JsonElement rows)
        {
            var r = new CkRoster();
            foreach (var row in rows.EnumerateArray())
            {
                int pid = row[0].GetInt32();
                string nm = row[2].GetString()!;
                r.Bodies[pid] = new CkBody { Pid = pid, PName = nm };
                r.Teams[pid] = row[1].GetInt32();
                if (row[3].GetBoolean())
                    r.Names[pid] = nm;
            }
            return r;
        }

        [Test]
        public void Orders() => Golden.Run("cookout_line", "orders", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = Roster(item.In.Get("roster"));
            var s = new CkState { RoundN = item.In.Int("round_n") };
            var ev = new CkEvents();
            int eid = 700;
            CookRules.SetupRound(s, r, r.Names.Count + item.In.Int("bots"), () => ++eid, g, ev);
            var steps = new List<object> { new { calls = Calls(ev), state = State(s, r) } };
            foreach (var op in item.In.List("ops"))
            {
                int extra;
                if (op.Str(0) == "deck")
                {
                    s.Clock = op[2].GetDouble();
                    CookRules.RefillDeck(s, op.Int(1), g);
                    extra = 3;
                }
                else
                {
                    s.Clock = op[3].GetDouble();
                    s.Boards[op.Int(1)][op.Int(2)] = new CkSlot { Wait = s.Clock };
                    CookRules.FillSlot(s, op.Int(1), op.Int(2), g);
                    extra = 4;
                }
                if (op.GetArrayLength() > extra)
                    s.RoundN = op.Int(extra);
                steps.Add(new { calls = Calls(ev), state = State(s, r) });
            }
            return new { steps };
        }, Tol.Exact);

        static object KState(CkState s) => new
        {
            ents = s.Ents.Where(kv => kv.Value.Kind != "tray").Select(kv => new object[] { kv.Key, kv.Value.Kind, kv.Value.State,
                V(kv.Value.Pos), V(kv.Value.Vel), kv.Value.HeldNow, kv.Value.PlacedBy, kv.Value.LastToucher, kv.Value.From, kv.Value.Born }).ToList(),
            ings = Pairs(s.Ings),
            cook = Pairs(s.Cook),
            steam = Pairs(s.SteamT),
            decks = s.Decks.Select(d => d.ToList()).ToList(),
            belt_t = s.BeltT.ToArray(),
            cooked = Pairs(s.Cooked),
            burnt = Pairs(s.Burnt),
            clean_t = s.CleanT,
            clock = s.Clock,
        };

        [Test]
        public void Kitchen() => Golden.Run("cookout_line", "kitchen", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = Roster(item.In.Get("roster"));
            var s = new CkState { RoundN = item.In.Int("round_n") };
            var ev = new CkEvents();
            int tray = 700;
            CookRules.SetupRound(s, r, r.Names.Count, () => ++tray, g, ev);
            int eid = 3000;
            System.Func<int> newEid = () => ++eid;
            var steps = new List<object> { new { calls = Calls(ev), state = KState(s) } };
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                string kind = op.Str(0);
                switch (kind)
                {
                    case "flare":
                        CookRules.FlareUp(s, g, ev);
                        break;
                    case "last_call":
                        s.LastCall = !s.LastCall;
                        break;
                    case "fell":
                        CookRules.OnPropFell(s, op.Int(1), ev);
                        break;
                    default:
                    {
                        double dt = op[1].GetDouble();
                        foreach (var mv in op[2].EnumerateArray())
                        {
                            var e = s.Ents[mv[0].GetInt32()];
                            e.Pos = ModeJson.Vec(mv[1]);
                            e.Vel = ModeJson.Vec(mv[2]);
                            e.Grabbers = mv[3].GetInt32();
                            e.LastToucher = mv[4].GetInt32();
                            e.OnTray = mv[5].GetBoolean();
                        }
                        s.Clock += dt;
                        CookRules.TickBelts(s, dt, newEid, g, ev);
                        CookRules.TickGrill(s, dt, newEid, ev);
                        CookRules.TickCleanup(s, dt, ev);
                        break;
                    }
                }
                var step = new Dictionary<string, object?> { ["calls"] = Calls(ev) };
                if (kind != "tick" || k % 25 == 0 || k == ops.Count - 1)
                    step["state"] = KState(s);
                steps.Add(step);
            }
            return new { steps };
        }, Tol.Exact);

        static object TState(CkState s) => new
        {
            trays = s.Trays.Select(t => t.ToList()).ToList(),
            tray_ents = s.Trays.SelectMany(t => t).Where(id => s.Ents.Has(id))
                .Select(id => new object[] { id, V(s.Ents[id].Pos), s.Ents[id].AwayT, s.Ents[id].NoJudge, s.Ents[id].State }).ToList(),
            stacks = s.Stacks.Select(kv => new object[] { kv.Key, kv.Value.ToList() }).ToList(),
            queue = s.TrayQueue.Select(q => new object[] { q.T, q.Team, q.Slot }).ToList(),
            topples = s.Topples.ToArray(),
            team_pts = s.TeamPts.ToArray(),
            rejects = s.Rejects.ToArray(),
            boards = s.Boards.Select(b => b.Select(Slot).ToList()).ToList(),
        };

        [Test]
        public void Trays() => Golden.Run("cookout_line", "trays", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = Roster(item.In.Get("roster"));
            var s = new CkState { RoundN = item.In.Int("round_n") };
            var ev = new CkEvents();
            int tray = 700;
            System.Func<int> newTray = () => ++tray;
            CookRules.SetupRound(s, r, r.Names.Count, newTray, g, ev);
            var steps = new List<object> { new { calls = Calls(ev), state = TState(s) } };
            var ops = item.In.List("ops");
            for (int k = 0; k < ops.Count; k++)
            {
                var op = ops[k];
                string kind = op.Str(0);
                switch (kind)
                {
                    case "gone":
                        s.Ents.Remove(op.Int(1));
                        break;
                    case "tower":
                    {
                        int id = op.Int(1);
                        var list = new List<int>();
                        foreach (var l in op[2].EnumerateArray())
                        {
                            int eid = l[0].GetInt32();
                            s.Ents[eid] = new CkEnt { Eid = eid, Kind = l[1].GetString()!, State = l[2].GetInt32(), Pos = ModeJson.Vec(l[3]), OnTray = true };
                            s.Ings[eid] = s.Clock;
                            list.Add(eid);
                        }
                        s.Stacks[id] = list;
                        s.Ents[id].State = list.Count;
                        break;
                    }
                    default:
                    {
                        double dt = op[1].GetDouble();
                        foreach (var mv in op[2].EnumerateArray())
                        {
                            var tr = s.Ents[mv[0].GetInt32()];
                            tr.Pos = ModeJson.Vec(mv[1]);
                            tr.Grabbers = mv[2].GetInt32();
                            tr.LastToucher = mv[3].GetInt32();
                            tr.Vel = ModeJson.Vec(mv[4]);
                            if (s.Stacks.TryGetValue(tr.Eid, out var lst))
                                foreach (int lid in lst)
                                    if (s.Ents.TryGetValue(lid, out var le))
                                        le.Pos = tr.Pos + new Vector3(0, 0.1f, 0);
                        }
                        s.Clock += dt;
                        for (int t = 0; t < 2; t++)
                            for (int i = 0; i < s.Boards[t].Count; i++)
                                if (s.Boards[t][i].Wait != null && s.Clock >= s.Boards[t][i].Wait!.Value)
                                    CookRules.FillSlot(s, t, i, g);
                        CookRules.TickTrays(s, r, newTray, g, ev);
                        CookRules.TickWindows(s, r, g, ev);
                        break;
                    }
                }
                var step = new Dictionary<string, object?> { ["calls"] = CallsWithReset(ev) };
                if (kind != "tick" || k % 40 == 0 || k == ops.Count - 1)
                    step["state"] = TState(s);
                steps.Add(step);
            }
            return new { steps };
        }, Tol.Exact);

        /// <summary>Calls, with reset_prop in the main list (in order) like the export's fake.</summary>
        static List<object> CallsWithReset(CkEvents ev)
        {
            var calls = new List<object>();
            var game = new List<object>();
            foreach (var c in ev.Calls)
            {
                switch (c.Kind)
                {
                    case CkCallKind.ResetProp: calls.Add(new object[] { "reset", c.Eid, V(c.Pos) }); break;
                    case CkCallKind.Release: calls.Add(new object[] { "release", c.Pid }); break;
                    case CkCallKind.Points: calls.Add(new object[] { "points", c.Pid, c.F }); break;
                    case CkCallKind.Tray: calls.Add(new object[] { "tray", c.Team, c.Slot, c.Eid }); break;
                    case CkCallKind.Despawn: game.Add(new object[] { "despawn", c.Eid }); break;
                }
            }
            calls.AddRange(game);
            foreach (var x in ev.Said)
                calls.Add(new object[] { "say", x.Text, x.Big });
            ev.Calls.Clear();
            ev.Said.Clear();
            return calls;
        }

        [Test]
        public void Serve() => Golden.Run("cookout_line", "serve", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = Roster(item.In.Get("roster"));
            var s = new CkState { RoundN = item.In.Int("round_n") };
            var ev = new CkEvents();
            int eid = 700;
            CookRules.SetupRound(s, r, r.Names.Count, () => ++eid, g, ev);
            var steps = new List<object> { new { calls = Calls(ev), state = State(s, r) } };
            foreach (var op in item.In.List("ops"))
            {
                s.Clock = op[1].GetDouble();
                // refill boards whose wait is over, and respawn queued trays (what round_tick / _tick_trays do)
                for (int t = 0; t < 2; t++)
                    for (int i = 0; i < s.Boards[t].Count; i++)
                        if (s.Boards[t][i].Wait != null && s.Clock >= s.Boards[t][i].Wait!.Value)
                            CookRules.FillSlot(s, t, i, g);
                foreach (var q in s.TrayQueue.ToList())
                {
                    if (s.Clock >= q.T)
                    {
                        s.TrayQueue.Remove(q);
                        if (s.Trays[q.Team][q.Slot] < 0)
                            CookRules.SpawnTray(s, q.Team, q.Slot, ++eid, ev);
                    }
                }
                if (op.Str(0) == "none")
                {
                    steps.Add(new { calls = Calls(ev), state = State(s, r) });
                    continue;
                }
                int tid = s.Trays[op.Int(3)][op.Int(4)];
                var tray = s.Ents[tid];
                var list = new List<int>();
                foreach (var l in op[5].EnumerateArray())
                {
                    int id = l[0].GetInt32();
                    s.Ents[id] = new CkEnt { Eid = id, Kind = l[1].GetString()!, State = l[2].GetInt32(), Pos = ModeJson.Vec(l[3]),
                        Vel = ModeJson.Vec(l[4]), OnTray = true, NoGrab = true, Taped = 1 };
                    s.Ings[id] = s.Clock;
                    if ((l[2].GetInt32() & 3) > 0)
                        s.Cook[id] = l[5].GetDouble();
                    list.Add(id);
                }
                s.Stacks[tid] = list;
                tray.State = list.Count;
                int holder = op.Int(6);
                if (holder >= 0)
                    r.Bodies[holder].GrabEnt = tid;
                tray.Grabbers = holder >= 0 ? 1 : 0;
                tray.LastToucher = op.Int(7);
                tray.Vel = ModeJson.Vec(op[8]);
                var res = CookRules.Serve(s, r, tray, op.Int(9), g, ev);
                foreach (var b in r.Bodies.Values())
                    b.GrabEnt = 0;
                var ents = list.Select(id => s.Ents.TryGetValue(id, out var e)
                    ? (object)new object[] { id, e.State, V(e.Vel), V(e.AngVel), e.OnTray, e.NoGrab, e.Taped }
                    : new object[] { id }).ToList();
                object trs = s.Ents.TryGetValue(tid, out var tr) ? new object[] { tid, tr.State, V(tr.Vel), tr.NoJudge } : new object[] { tid };
                foreach (int id in list)
                {
                    if (s.Ents.Has(id))
                    {
                        s.Ents.Remove(id);
                        s.Ings.Remove(id);
                        s.Cook.Remove(id);
                    }
                }
                steps.Add(new { calls = Calls(ev), res = new object[] { res.Res, res.Pts, res.Slot }, ents, tray = trs, state = State(s, r) });
            }
            return new { steps };
        }, Tol.Exact);
    }
}
