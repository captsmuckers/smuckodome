// Card 86: games/bucket_brigade/game.gd pure parts, part A (geometry, teams, spawns, pools, HUD bars, best tap, bots)
// -> port/core/Modes/BucketBrigade/BucketRules.cs, against golden/bucket_brigade
// (tools/port_export/bucket_brigade.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.BucketBrigade;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.BucketBrigade
{
    public class BucketRulesATests
    {
        internal static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        [Test]
        public void Consts() => Golden.Run("bucket_brigade", "consts", item => new
        {
            round_t = BucketRules.RoundT, bucket_l = BucketRules.BucketL, fill_rate = BucketRules.FillRate,
            pour_rate = BucketRules.PourRate, walk_spill = BucketRules.WalkSpill, walk_free = BucketRules.WalkFree,
            sprint_v = BucketRules.SprintV, sprint_spill = BucketRules.SprintSpill, jolt_dv = BucketRules.JoltDv,
            jolt_k = BucketRules.JoltK, tip_up = BucketRules.TipUp, tip_rate = BucketRules.TipRate,
            hit_spill = BucketRules.HitSpill, steal_spill = BucketRules.StealSpill, thrown_v = BucketRules.ThrownV,
            splash_r = BucketRules.SplashR, splash_min = BucketRules.SplashMin, splash_keep = BucketRules.SplashKeep,
            slosh_l = BucketRules.SloshL, slosh_cd = BucketRules.SloshCd, steal_lock = BucketRules.StealLock,
            max_players = BucketRules.MaxPlayers, pool_cap_base = BucketRules.PoolCapBase, pool_cap_per = BucketRules.PoolCapPer,
            idle_reset = BucketRules.IdleReset, hx = BucketRules.HX, hz = BucketRules.HZ, pool_x = BucketRules.PoolX,
            pool_r = BucketRules.PoolR, rim_h = BucketRules.RimH, post_h = BucketRules.PostH, gauge_h = BucketRules.GaugeH,
            noz_y = BucketRules.NozY, noz_r = BucketRules.NozR, noz_fill_r = BucketRules.NozFillR, b_r = BucketRules.BR,
            b_h = BucketRules.BH, b_name = BucketRules.BName, handle = ModeJson.V3(BucketRules.Handle),
            bot_names = BucketRules.BotNames, round_time = BucketRules.RoundTime,
        });

        [Test]
        public void Misc() => Golden.Run("bucket_brigade", "misc", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "side": v = new object[] { BucketRules.Side(i.Int("t")), ModeJson.V3(BucketRules.PoolC(i.Int("t"))) }; break;
                case "noz": v = ModeJson.V3(BucketRules.Noz(i.Int("k"))); break;
                case "home": v = ModeJson.V3(BucketRules.BucketHome(i.Int("i"), i.Int("n"))); break;
                case "pool_at":
                {
                    var a = ModeJson.Vec(i.Get("a"));
                    v = new object[] { BucketRules.PoolAt(a), BucketRules.Flat(a, ModeJson.Vec(i.Get("b"))) };
                    break;
                }
                case "bench": v = ModeJson.V3(BucketRules.BenchSpot()); break;
                case "spawn":
                {
                    var r = new BbRoster();
                    var rows = i.List("rows");
                    foreach (var row in rows)
                    {
                        r.Teams[row[0].GetInt32()] = row[1].GetInt32();
                        if (row[2].GetBoolean())
                            r.Bodies[row[0].GetInt32()] = new BbBody { Pid = row[0].GetInt32() };
                    }
                    var froms = i.List("froms");
                    v = rows.Select((row, k) => new object[] { ModeJson.V3(BucketRules.RoundSpawn(r, row[0].GetInt32())),
                        ModeJson.V3(BucketRules.HomeDir(row[1].GetInt32(), ModeJson.Vec(froms[k]))) }).ToList();
                    break;
                }
                case "team":
                {
                    var r = new BbRoster();
                    foreach (var row in i.List("rows"))
                    {
                        int pid = row[0].GetInt32();
                        r.Teams[pid] = row[1].GetInt32();
                        if (row[2].GetBoolean())
                            r.MyBots.Add(pid);
                        if (row[3].GetBoolean())
                            r.Bodies[pid] = new BbBody { Pid = pid };
                    }
                    if (i.Int("already") >= 0)
                        r.Teams[77] = i.Int("already");
                    v = BucketRules.SpawnTeam(r, 77, i.Bool("peer"));
                    break;
                }
                default:
                {
                    var r = new BbRoster();
                    foreach (var row in i.List("rows"))
                    {
                        r.Teams[row[0].GetInt32()] = row[1].GetInt32();
                        r.Bodies[row[0].GetInt32()] = new BbBody { Pid = row[0].GetInt32() };
                    }
                    var pool = i.DoubleList("pool");
                    var s = new BbState { Pool = new[] { pool[0], pool[1] }, Cap = i.Double("cap") };
                    var d = new GdDict<int, double>();
                    foreach (var kv in i.List("d"))
                        d[kv[0].GetInt32()] = kv[1].GetDouble();
                    v = new object[] { BucketRules.TimeoutWinners(s, r), BucketRules.HudBars(s).Select(b => new object[] { b.Text, b.V }).ToList(),
                        Pairs(BucketRules.Rounded(d)) };
                    break;
                }
            }
            return new { v };
        }, Tol.Float32);

        [Test]
        public void Tap() => Golden.Run("bucket_brigade", "tap", item =>
        {
            int j = 0;
            var players = item.In.List("rows").Select(p => new BbBody { Pid = 70 + j++, Pos = ModeJson.Vec(p) }).ToList();
            return new { tap = BucketRules.BestTap(ModeJson.Vec(item.In.Get("pos")), players) };
        });

        [Test]
        public void Bots() => Golden.Run("bucket_brigade", "bots", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var r = new BbRoster();
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                r.Teams[pid] = row[1].GetInt32();
                r.Bodies[pid] = new BbBody { Pid = pid, Pos = ModeJson.Vec(row[2]) };
            }
            var s = new BbState();
            int k = 0;
            var bodies = r.Players();
            foreach (var bk in item.In.List("buckets"))
            {
                var b = new BbBucket { Eid = 600 + k, Pos = ModeJson.Vec(bk[0]) };
                s.Buckets.Add(b);
                s.Lvl[b.Eid] = bk[1].GetDouble();
                if (bk[2].GetInt32() >= 0)
                    bodies[bk[2].GetInt32()].Held = k;
                if (bk[3].GetInt32() != 0)
                    s.Holder[b.Eid] = bk[3].GetInt32();
                k++;
            }
            int pid0 = item.In.Int("pid");
            var bs = item.In.Get("bstate");
            if (bs.ValueKind != JsonValueKind.Null)
                s.BState[pid0] = new BbBot { RaidAt = bs[0].GetDouble(), RaidEnd = bs[1].GetDouble(),
                    Go = bs[2].GetInt32() < 0 ? (bool?)null : bs[2].GetInt32() == 1 };
            var f = BucketRules.BotInput(s, r, pid0, item.In.Double("t"), item.In.Str("phase"), g);
            var st = s.BState.Get(pid0, null!);
            return new
            {
                m = ModeJson.V2(f.Move),
                a = ModeJson.V3(f.Aim),
                b = (int)f.Held,
                bstate = st != null ? new object[] { st.RaidAt, st.RaidEnd, st.Go == null ? -1 : (st.Go.Value ? 1 : 0) } : null,
            };
        }, Tol.Float32);
    }
}
