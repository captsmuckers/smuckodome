// Shared readers / writers for the ltw_build golden data (tools/port_export/ltw_build.gd).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class LtwBuildData
    {
        static List<(int K, int From)> Pairs(JsonElement e) => e.List().Select(q => (q.Int(0), q.Int(1))).ToList();

        /// <summary>A yard from its input form (ltw_build.gd _lane_in); dist / nxt / aura are rebuilt as the exporter did.</summary>
        public static LtwLane Lane(JsonElement e, int i)
        {
            var l = new LtwLane
            {
                I = i, Pid = e.Long("pid"), Name = e.Str("name"), Race = e.Int("race"), Gold = e.Double("gold"), Inc = e.Double("inc"),
                Lives = e.Long("lives"), Alive = e.Bool("alive"),
                Kinds = e.IntList("kinds").Select(x => (byte)x).ToArray(),
                Lvls = e.IntList("lvls").Select(x => (byte)x).ToArray(),
                Busy = e.IntList("busy").Select(x => (byte)x).ToArray(),
                Res = e.LongList("res"), ResT = e.DoubleList("res_t"), Queue = Pairs(e.Get("queue")), Rq = Pairs(e.Get("rq")),
                QT = e.Double("q_t"), Count = e.Int("count"), OutAt = e.Double("out_at"), LostAt = e.Double("lost_at"),
                Stolen = e.Long("stolen"), Worth = e.Double("worth"),
                Catchup = e.Has("catchup") ? e.Double("catchup") : 0.0,
                RushTurn = e.Has("rush_turn") && e.Bool("rush_turn"),
            };
            foreach (var t in e.List("towers"))
                l.Towers[t.Int(0)] = new LtwTower
                {
                    K = t.Int(1), L = t.Int(2), Cd = t.Double(3), Spent = t.Long(4), Bt = t.Double(5), To = t.Int(6), Pay = t.Long(7),
                    Btt = t.Double(8), B = t.Int(9),
                };
            if (e.Has("bot"))
                l.Bot = e.Bool("bot");
            if (e.Has("rnd"))
                l.Rnd = e.Bool("rnd");
            if (e.Has("pick_at"))
                l.PickAt = e.Double("pick_at");
            if (e.Has("threat"))
                l.Threat = e.Double("threat");
            if (e.Has("brain"))
                l.Brain = LtwBotData.Brain(e.Get("brain"));
            if (e.Has("stock"))
            {
                l.Stock = e.LongList("stock");
                l.StT = e.DoubleList("st_t");
            }
            l.Dist = LtwGrid.ComputeDist(l.Kinds);
            l.Nxt = LtwGrid.ComputeNext(l.Kinds, l.Dist);
            LtwRules.Auras(l);
            return l;
        }

        static GdDict<long, long> LongPairs(JsonElement e)
        {
            var d = new GdDict<long, long>();
            foreach (var p in e.List())
                d[p.Long(0)] = p.Long(1);
            return d;
        }

        /// <summary>A match from the pest sessions' input (ltw_build.gd _setup_pests / _problem / _sessions).</summary>
        public static LtwMatch Match(JsonElement inp)
        {
            var m = new LtwMatch();
            int i = 0;
            foreach (var e in inp.List("lanes"))
                m.Lanes.Add(Lane(e, i++));
            m.NLanes = m.Lanes.Count;
            if (inp.Has("clock"))
                m.Clock = inp.Double("clock");
            if (inp.Has("picking"))
                m.Picking = inp.Bool("picking");
            if (inp.Has("build_now"))
                m.BuildNow = inp.Bool("build_now");
            int last = 0;
            if (inp.Has("pests"))
                foreach (var p in inp.List("pests"))
                {
                    var d = LtwTestData.Pest(p);
                    m.Creeps[d.Id] = d;
                    last = d.Id;
                }
            m.NextCid = last + 1;
            if (inp.Has("kills"))
            {
                m.Kills = LongPairs(inp.Get("kills"));
                m.LeaksCaused = LongPairs(inp.Get("leaks_caused"));
                m.LivesLost = LongPairs(inp.Get("lives_lost"));
                foreach (var p in inp.List("race_kills"))
                    m.RaceKills[p.Int(0)] = p.Long(1);
            }
            return m;
        }

        static List<object> Towers(LtwLane l) => l.Towers.Select(kv => (object)new List<object>
        {
            kv.Key, kv.Value.K, kv.Value.L, kv.Value.Cd, kv.Value.Spent, kv.Value.Bt ?? 0.0, kv.Value.To, kv.Value.Pay, kv.Value.Btt, kv.Value.B,
        }).ToList();

        /// <summary>ltw_build.gd _lane_build.</summary>
        public static Dictionary<string, object?> LaneBuild(LtwLane l, bool lvlBytes)
        {
            byte[]? lb = lvlBytes ? LtwRules.LvlBytes(l) : null;
            var cells = new List<object>();
            for (int c = 0; c < l.Kinds.Length; c++)
                if (l.Kinds[c] != 0 || l.Lvls[c] != 0 || l.Busy[c] != 0)
                {
                    var row = new List<int> { c, l.Kinds[c], l.Lvls[c], l.Busy[c] };
                    if (lb != null)
                        row.Add(lb[c]);
                    cells.Add(row);
                }
            float entry = l.Dist[LtwGrid.Entry];
            return new Dictionary<string, object?>
            {
                ["gold"] = l.Gold, ["worth"] = l.Worth, ["cells"] = cells, ["towers"] = Towers(l),
                ["entry"] = float.IsPositiveInfinity(entry) ? -1.0 : (double)entry, ["tgold"] = l.Tgold, ["aura"] = l.Aura.Count,
                ["res"] = l.Res.ToList(), ["res_t"] = l.ResT.ToList(),
            };
        }

        static List<object> Head(List<(int K, int From)> q) =>
            new List<object> { q.Count, q.Count > 0 ? new List<int> { q[0].K, q[0].From } : new List<int>() };

        /// <summary>ltw_build.gd _match_out.</summary>
        public static Dictionary<string, object?> MatchOut(LtwMatch m) => new Dictionary<string, object?>
        {
            ["lanes"] = m.Lanes.Select(l => (object)new Dictionary<string, object?>
            {
                ["gold"] = l.Gold, ["lives"] = l.Lives, ["alive"] = l.Alive, ["count"] = l.Count, ["stolen"] = l.Stolen,
                ["catchup"] = l.Catchup, ["lost_at"] = l.LostAt, ["out_at"] = l.OutAt, ["queue"] = Head(l.Queue), ["rq"] = Head(l.Rq),
                ["q_t"] = l.QT, ["rush_turn"] = l.RushTurn,
            }).ToList(),
            ["pests"] = m.Creeps.Select(kv => (object)LtwTestData.PestOut(kv.Value)).ToList(),
            ["kills"] = m.Kills.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList(),
            ["leaks_caused"] = m.LeaksCaused.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList(),
            ["lives_lost"] = m.LivesLost.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList(),
            ["race_kills"] = m.RaceKills.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList(),
            ["out_order"] = m.OutOrder.ToList(),
            ["tells"] = m.Tells.Select(t => (object)new List<object> { t.Pid, t.Text }).ToList(),
            ["said"] = m.Said.ToList(),
            ["next_cid"] = m.NextCid,
        };

        /// <summary>Replays a build / upgrade / sell session (ltw_build.gd _sessions).</summary>
        public static object Session(GoldenItem item, bool lvlBytes)
        {
            var m = Match(item.In);
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                switch (op.Str(0))
                {
                    case "build": res = LtwRules.Build(m, op.Int(1), op.Int(2), op.Int(3)); break;
                    case "upgrade": res = LtwRules.Upgrade(m, op.Int(1), op.Int(2), op.Int(3)); break;
                    case "research": res = LtwRules.Research(m, op.Int(1), op.Int(2)); break;
                    case "research_tick": LtwRules.ResearchTick(m, op.Double(1)); break;
                    case "sell": LtwRules.Sell(m, op.Int(1), op.Int(2)); break;
                    default: LtwRules.WorkTick(m, op.Double(1)); break;
                }
                steps.Add(new Dictionary<string, object?>
                {
                    ["res"] = res,
                    ["lanes"] = m.Lanes.Select(l => (object)LaneBuild(l, lvlBytes)).ToList(),
                    ["grid"] = m.GridLog.Select(g => (object)new List<object> { g.I, g.Path }).ToList(),
                    ["tells"] = m.Tells.Select(t => (object)new List<object> { t.Pid, t.Text }).ToList(),
                });
                m.GridLog.Clear();
                m.Tells.Clear();
            }
            return new { steps };
        }
    }
}
