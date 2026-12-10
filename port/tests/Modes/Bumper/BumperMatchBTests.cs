// Card P4-BUM-02: games/bumper/game.gd match rules (stages, spawn, setup, outs and credit, round_tick, overtime,
// timeout, pies, on_splat, the arena line) -> port/core/Modes/Bumper/BumperMatch.cs, against golden/bumper_match
// (tools/port_export/bumper_match.gd runs the real functions with a fake game recording every engine call).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Bumper;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.Bumper
{
    public class BumperMatchBTests
    {
        static List<object> Calls(List<BmCall> calls)
        {
            var o = new List<object>();
            foreach (BmCall c in calls)
            {
                switch (c.Kind)
                {
                    case "spawn": o.Add(new object[] { "spawn", c.Text, c.A, ModeJson.V3(c.V) }); break;
                    case "despawn": o.Add(new object[] { "despawn", c.A }); break;
                    case "fx": o.Add(new object[] { "fx", c.Text, ModeJson.V3(c.V), c.S }); break;
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "respawn": o.Add(new object[] { "respawn", c.A, ModeJson.V3(c.V) }); break;
                    case "end": o.Add(new object[] { "end", c.W! }); break;
                    case "points": o.Add(new object[] { "points", c.A, c.S }); break;
                    case "tint": o.Add(new object[] { "tint", c.A, c.Big }); break;
                    default: throw new InvalidOperationException(c.Kind);
                }
            }
            return o;
        }

        static List<object> Pairs(GdDict<int, double> d) => d.Select(kv => (object)new object[] { kv.Key, kv.Value }).ToList();

        static object State(BmState s, BmRoster r) => new
        {
            ball_of = s.BallOf.Select(kv => (object)new[] { kv.Key, kv.Value.Valid ? kv.Value.Eid : -1 }).ToList(),
            balls = s.Balls.Select(kv => (object)new object[] { kv.Key, kv.Value.Pid, kv.Value.Yaw }).ToList(),
            out_order = s.OutOrder,
            knockoffs = Pairs(s.Knockoffs),
            assists = Pairs(s.Assists),
            self_falls = Pairs(s.SelfFalls),
            pie_ball_hits = Pairs(s.PieBallHits),
            points = Pairs(s.RoundPoints),
            respawned = s.RespawnedInCountdown,
            eliminated = r.Bodies.Select(kv => (object)new object[] { kv.Key, kv.Value.Eliminated }).ToList(),
            last_hit = s.LastHit.Select(kv => (object)new object[] { kv.Key, kv.Value.By, kv.Value.At, kv.Value.Kind }).ToList(),
        };

        static void Basis(BmState s, JsonElement b)
        {
            s.ArenaBX = ModeJson.Vec(b[0]);
            s.ArenaBY = ModeJson.Vec(b[1]);
            s.ArenaBZ = ModeJson.Vec(b[2]);
        }

        /// <summary>The exporter's _people: [pid, kind] (0 body, 1 body + Net name, 2 body, 3 no body).</summary>
        static BmRoster People(JsonElement rows)
        {
            var r = new BmRoster();
            foreach (JsonElement row in rows.EnumerateArray())
            {
                int pid = row[0].GetInt32();
                int kind = row[1].GetInt32();
                int j = pid - 40;
                if (kind != 3)
                    r.Bodies[pid] = new BmPlayer { Pid = pid, PName = GdFormat.F("Ball%d", j) };
                if (kind == 1)
                    r.NetNames[pid] = GdFormat.F("Net%d", j);
                r.Everyone.Add(pid);
            }
            return r;
        }

        static Func<int> Counter(int start)
        {
            int next = start;
            return () => next++;
        }

        [Test]
        public void Stages() => Golden.Run("bumper_match", "stages", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var s = new BmState { StageOrder = BumperMatch.StageOrderFor(item.In.Str("fixed"), g) };
            double rt = BumperMatch.BeginMatchRoundTime(75.0, item.In.Bool("short"), item.In.Str("lab"));
            var maps = new List<object>();
            for (int rn = 0; rn < 6; rn++)
            {
                BumperMatch.NextRound(s, rn);
                maps.Add(new object[] { s.MapId, BumperMatch.RoundBanner(s, rn) });
            }
            return new { order = s.StageOrder, round_time = rt, maps, played = s.StagesPlayed, banners = s.Banners };
        });

        [Test]
        public void Spawn() => Golden.Run("bumper_match", "spawn", item =>
        {
            var s = new BmState { MapId = item.In.Str("map"), Outer = item.In.Int("outer") };
            Basis(s, item.In.Get("basis"));
            var r = new BmRoster();
            int n = item.In.Int("n");
            for (int j = 0; j < n; j++)
                r.Everyone.Add(j + 1);
            var pts = new List<object>();
            for (int i = 0; i < n + 2; i++)
                pts.Add(ModeJson.V3(BumperMatch.RoundSpawn(s, r, i)));
            return new { pts, local = ModeJson.V3(BumperMatch.Local(s, ModeJson.Vec(item.In.Get("world")))) };
        }, Tol.Float32);

        [Test]
        public void Setup() => Golden.Run("bumper_match", "setup", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var s = new BmState { MapId = item.In.Str("map"), Clock = 33.0 };
            Basis(s, item.In.Get("basis"));
            BmRoster r = People(item.In.Get("people"));
            s.LastHit[40] = new BumperHit { By = 41, At = 2.0, Kind = "ball" };
            s.OutOrder.Add(40);
            Func<int> eid = Counter(100);
            var scratch = new List<BmCall>();
            foreach (int pid in item.In.IntList("stale"))
                BumperMatch.GiveBall(s, r.Bodies.Get(pid, null!), new Vector3(1, 2, 3), eid, scratch);
            var calls = new List<BmCall>();
            BumperMatch.SetupRound(s, r, g, eid, _ => true, () => { }, calls);
            return new
            {
                outer = s.Outer, spr_ang = s.SprAng, tables = s.Tables.Select(ModeJson.V3).ToList(), calls = Calls(calls),
                state = State(s, r), clock = s.Clock, junk_t = s.JunkT,
            };
        }, Tol.Float32);

        static void Tiles(BmState s, JsonElement rows)
        {
            foreach (JsonElement t in rows.EnumerateArray())
                s.Tiles.Add(new BmTile { Ring = t[0].GetInt32(), State = t[1].GetString()!, Eid = t[2].GetInt32() });
        }

        [Test]
        public void Outs() => Golden.Run("bumper_match", "outs", item =>
        {
            var s = new BmState
            {
                MapId = item.In.Str("map"), Outer = item.In.Int("outer"), Phase = item.In.Str("phase"), Lab = item.In.Str("lab"),
                Clock = item.In.Double("clock"),
            };
            Basis(s, item.In.Get("basis"));
            Tiles(s, item.In.Get("tiles"));
            BmRoster r = People(item.In.Get("people"));
            foreach (JsonElement b in item.In.List("balls"))
            {
                int pid = b[0].GetInt32(), e = b[1].GetInt32();
                bool valid = b[3].GetBoolean();
                s.BallOf[pid] = new BmBall { Eid = e, Pos = ModeJson.Vec(b[2]), Valid = valid };
                if (valid)
                    s.Balls[e] = new BallState { Pid = pid };
            }
            foreach (JsonElement h in item.In.List("hits"))
                s.LastHit[h[0].GetInt32()] = new BumperHit { By = h[1].GetInt32(), At = h[2].GetDouble(), Kind = h[3].GetString()! };
            if (item.In.Bool("ko41"))
                s.Knockoffs[41] = 2.0;
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var calls = new List<BmCall>();
            BumperMatch.OutsTick(s, r, g, Counter(item.In.Int("next_eid")), calls);
            return new { calls = Calls(calls), state = State(s, r) };
        }, Tol.Float32);

        [Test]
        public void Tick() => Golden.Run("bumper_match", "tick", item =>
        {
            var s = new BmState { Lab = item.In.Str("lab") };
            BmRoster r = People(item.In.Get("people"));
            int e = 100;
            foreach (int pid in item.In.IntList("balls"))
                s.BallOf[pid] = new BmBall { Eid = e++ };
            var calls = new List<BmCall>();
            BumperMatch.RoundTick(s, r, calls);
            return new { calls = Calls(calls), alive = BumperMatch.Alive(s, r) };
        });

        [Test]
        public void Overtime() => Golden.Run("bumper_match", "overtime", item =>
        {
            var s = new BmState { OtRounds = item.In.Int("ot") };
            Tiles(s, item.In.Get("tiles"));
            s.RingsLeft = new List<List<int>> { new List<int>(), new List<int> { 1, 2 }, new List<int> { 3 }, new List<int>() };
            foreach (string st in item.In.StrList("nets"))
                s.Nets.Add(new BmNet { State = st });
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var calls = new List<BmCall>();
            bool ret = BumperMatch.OvertimeBegin(s, g, calls);
            return new
            {
                ret, tiles = s.Tiles.Select(t => (object)new object[] { t.State, t.T }).ToList(), nets = s.Nets.Select(x => x.State).ToList(),
                rings_left = s.RingsLeft, ot = s.OtRounds, calls = Calls(calls),
            };
        });

        [Test]
        public void Timeout() => Golden.Run("bumper_match", "timeout", item =>
        {
            var s = new BmState();
            BmRoster r = People(item.In.Get("people"));
            int e = 100;
            foreach (int pid in item.In.IntList("balls"))
                s.BallOf[pid] = new BmBall { Eid = e++ };
            foreach (JsonElement p in item.In.List("points"))
                s.RoundPoints[p[0].GetInt32()] = p[1].GetDouble();
            return new { w = BumperMatch.TimeoutWinners(s, r) };
        });

        [Test]
        public void Pies() => Golden.Run("bumper_match", "pies", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var s = new BmState { MapId = item.In.Str("map"), Lab = item.In.Str("lab"), PieT = item.In.Double("pie_t") };
            if (item.In.Bool("tables"))
            {
                Vector3 c = BumperMatch.MapC(s.MapId);
                for (int i = 0; i < 4; i++)
                {
                    double a = (i + 0.5) * Math.PI * 2.0 / 4.0;
                    s.Tables.Add(c + new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * (float)(BumperMatch.RMax + 4.0) + new Vector3(0f, 1.0f, 0f));
                    s.Piles.Add(new List<int>());
                }
            }
            var pos = new Dictionary<int, Vector3>();
            Func<int> eid = Counter(100);
            var outs = new List<object>();
            int k = 0;
            foreach (JsonElement st in item.In.List("steps"))
            {
                foreach (JsonElement op in st.Get("ops").EnumerateArray())
                {
                    string kind = op[0].GetString()!;
                    if (kind == "out")
                        s.OutOrder.Add(50 + k);
                    else if (kind == "move")
                        pos[op[1].GetInt32()] = ModeJson.Vec(op[2]);
                    else
                        pos.Remove(op[1].GetInt32());
                }
                var calls = new List<BmCall>();
                BumperMatch.PiesTick(s, st.Double("dt"), g, eid, id => pos.TryGetValue(id, out Vector3 p) ? p : (Vector3?)null, calls);
                foreach (BmCall c in calls)
                    pos[c.A] = c.V;
                outs.Add(new { calls = Calls(calls), pie_t = s.PieT, piles = s.Piles.Select(x => x.ToList()).ToList(), all = s.AllPies.ToList() });
                k++;
            }
            return new { steps = outs };
        }, Tol.Float32);

        [Test]
        public void Splat() => Golden.Run("bumper_match", "splat", item =>
        {
            var s = new BmState { Clock = item.In.Double("clock") };
            var r = new BmRoster();
            int who = item.In.Int("who");
            if (item.In.Bool("prior"))
                s.PieBallHits[who] = 1.0;
            if (item.In.Bool("ours"))
                s.Balls[33] = new BallState { Pid = item.In.Int("pid") };
            Vector3 vel = BumperMatch.OnSplat(s, item.In.Bool("vehicle"), 33, ModeJson.Vec(item.In.Get("pos")), ModeJson.Vec(item.In.Get("vel")),
                ModeJson.Vec(item.In.Get("last_v")), ModeJson.Vec(item.In.Get("prop_pos")), who);
            return new { vel = ModeJson.V3(vel), state = State(s, r) };
        }, Tol.Float32);

        [Test]
        public void Results() => Golden.Run("bumper_match", "results", item => new
        {
            line = BumperMatch.ArenasLine(item.In.StrList("played")),
        });
    }
}
