// Shared readers / writers for the tltw_rules golden sessions (tools/port_export/tltw_rules.gd _dump / _sessions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class TltwData
    {
        static long[] L2(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt64()).ToArray();

        static GdDict<long, long> Pairs(JsonElement e)
        {
            var d = new GdDict<long, long>();
            foreach (var p in e.List())
                d[p.Long(0)] = p.Long(1);
            return d;
        }

        public static TltwCreep Creep(JsonElement c)
        {
            var b = c[18];
            return new TltwCreep
            {
                Id = c.Int(0), K = c.Int(1), St = c.Int(2), L = c.Int(3), X = c.Double(4), Z = c.Double(5), Y = c.Double(6), Hp = c.Double(7),
                Mx = c.Double(8), Spd = c.Double(9), Air = c[10].GetBoolean(), Boss = c[11].GetBoolean(), Armor = c.Double(12), Wc = c.Int(13),
                Exit = c[14].GetBoolean(), Dir = new Vector2I(c[15].Int(0), c[15].Int(1)), SlowT = c.Double(16), SlowF = c.Double(17),
                B = b.GetArrayLength() == 0 ? null : new TltwBounce { T = b.Double(0), Fx = b.Double(1), Fz = b.Double(2) },
                From = c.Long(19), Prog = c.Long(20), Wx = c.Double(21), Wz = c.Double(22), Dot = c.Double(23), DotT = c.Double(24),
                DotBy = c.Long(25), Amp = c.Double(26), AmpT = c.Double(27), StunT = c.Double(28), StunImm = c.Double(29),
            };
        }

        /// <summary>A match from its dump.</summary>
        public static TltwMatch Match(JsonElement e)
        {
            var m = new TltwMatch
            {
                TeamSize = e.Int("team_size"), Clock = e.Double("clock"), Pace = e.Double("pace"), BuildNow = e.Bool("build_now"),
                Picking = e.Bool("picking"), Party = e.Bool("party"), IncT = e.Double("inc_t"), WaveT = e.Double("wave_t"),
                WaveN = e.Int("wave_n"), NextId = e.Int("next_id"), AuraDirty = e.Bool("aura_dirty"), NextEid = e.Long("next_eid"),
            };
            int i = 0;
            foreach (var s in e.List("slots"))
            {
                if (s.GetArrayLength() > 0)
                    m.Slots[i] = new TltwSlot
                    {
                        Pid = s.Long(0), Bot = s[1].GetBoolean(), Name = s.Str(2), L = s.Int(3), Gold = s.Double(4), Inc = s.Long(5),
                        Race = s.Int(6), Rnd = s[7].GetBoolean(),
                        Res = s[8].ValueKind == JsonValueKind.Null ? null : s[8].EnumerateArray().Select(x => x.GetInt64()).ToList(),
                        ResT = s[9].ValueKind == JsonValueKind.Null ? null : s[9].DoubleList(),
                        Stock = s[10].ValueKind == JsonValueKind.Null ? null : s[10].EnumerateArray().Select(x => x.GetInt64()).ToList(),
                        StT = s[11].ValueKind == JsonValueKind.Null ? null : s[11].DoubleList(),
                        LeakT = s.Double(12) == -1.0 ? (double?)null : s.Double(12),
                    };
                i++;
            }
            foreach (var l in e.List("lanes"))
            {
                int L = l.Int("L");
                foreach (var c in l.List("cells"))
                    m.Grid[L][c.Int(0)] = (byte)c.Int(1);
                m.Dist[L] = TltwGrid.Flow(m.Grid[L]);
                foreach (var q in l.List("q"))
                    m.LaneQ[L].Add(new TltwQueued(q.Int(0), q.Int(1), q.Long(2), q.Double(3)));
                m.LaneQt[L] = l.Double("qt");
                m.LaneN[L] = l.Int("n");
                m.LaneLog[L] = l.StrList("log");
            }
            foreach (var t in e.List("towers"))
                m.Towers[t.Int(0)] = new TltwTower
                {
                    L = t.Int(1), Ci = t.Int(2), K = t.Int(3), Lvl = t.Int(4), Os = t.Int(5), Cd = t.Double(6), Spent = t.Long(7), Eid = t.Long(8),
                    Pos = TltwGrid.CellXz(t.Int(1), t.Int(2)), Bt = t.Double(9), Busy = t.Int(10), To = t.Int(11), Pay = t.Long(12),
                    Ps = t.Int(13) < 0 ? (int?)null : t.Int(13),
                };
            foreach (var c in e.List("creeps"))
            {
                var cr = Creep(c);
                m.Creeps[cr.Id] = cr;
            }
            var team = e.List("team");
            m.Tlives = L2(team[0]); m.Stolen = L2(team[1]); m.MaxLives = L2(team[2]); m.Pressure = L2(team[3]);
            m.FlamingosBought = L2(team[4]); m.HoaFund = new[] { L2(team[5][0]), L2(team[5][1]) }; m.TeamKills = L2(team[6]);
            m.TeamLeaks = L2(team[7]); m.LeakNote = team[8].DoubleList().ToArray(); m.LeakAcc = L2(team[9]);
            foreach (var f in e.List("feed"))
                m.Feed.Add((f.Int(0), f.Str(1)));
            m.Kills = Pairs(e.Get("kills")); m.Built = Pairs(e.Get("built")); m.SentGold = Pairs(e.Get("sent_gold"));
            m.Chipped = Pairs(e.Get("chipped")); m.LeaksIn = Pairs(e.Get("leaks_in"));
            foreach (var p in e.List("race_kills"))
                m.RaceKills[p.Int(0)] = p.Long(1);
            foreach (var a in e.List("aura"))
                m.Aura[a.Int(0)] = new Vector2((float)a.Double(1), (float)a.Double(2));
            foreach (var p in e.List("names"))
                m.Names[p.Long(0)] = p.Str(1);
            if (e.Has("seed"))
                m.Rand = new GodotGlobalRandom(e.Long("seed"));
            return m;
        }

        static object? Nul<T>(List<T>? l) => l?.ToList();

        static List<object> P(GdDict<long, long> d) => d.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList();

        static int[] DSum(int[] d) => new[] { d.Where(v => v >= 0).Sum(), d.Count(v => v < 0) };

        public static List<object?> CreepOut(TltwCreep c) => new List<object?>
        {
            c.Id, c.K, c.St, c.L, c.X, c.Z, c.Y, c.Hp, c.Mx, c.Spd, c.Air, c.Boss, c.Armor, c.Wc, c.Exit, new List<int> { c.Dir.X, c.Dir.Y },
            c.SlowT, c.SlowF, c.B == null ? new List<double>() : new List<double> { c.B.T, c.B.Fx, c.B.Fz }, c.From, c.Prog, c.Wx, c.Wz,
            c.Dot, c.DotT, c.DotBy, c.Amp, c.AmpT, c.StunT, c.StunImm,
        };

        /// <summary>tltw_rules.gd _dump; open = the yards the session uses (in its order). Clears the logs.</summary>
        public static Dictionary<string, object?> Dump(TltwMatch m, List<int> open)
        {
            var d = new Dictionary<string, object?>
            {
                ["team_size"] = m.TeamSize, ["clock"] = m.Clock, ["pace"] = m.Pace, ["build_now"] = m.BuildNow, ["picking"] = m.Picking,
                ["party"] = m.Party, ["inc_t"] = m.IncT, ["wave_t"] = m.WaveT, ["wave_n"] = m.WaveN, ["next_id"] = m.NextId,
                ["slots"] = m.Slots.Select(s => (object)(s == null ? new List<object?>() : new List<object?>
                {
                    s.Pid, s.Bot, s.Name, s.L, s.Gold, s.Inc, s.Race, s.Rnd, Nul(s.Res), Nul(s.ResT), Nul(s.Stock), Nul(s.StT), s.LeakT ?? -1.0,
                })).ToList(),
                ["lanes"] = open.Select(L => (object)new Dictionary<string, object?>
                {
                    ["L"] = L,
                    ["cells"] = Enumerable.Range(0, TltwGrid.N).Where(ci => m.Grid[L][ci] != 0).Select(ci => (object)new List<int> { ci, m.Grid[L][ci] }).ToList(),
                    ["dist"] = DSum(m.Dist[L]),
                    ["q"] = m.LaneQ[L].Select(q => (object)new List<object> { q.K, q.St, q.From, q.Hpm }).ToList(),
                    ["qt"] = m.LaneQt[L], ["n"] = m.LaneN[L], ["log"] = m.LaneLog[L].ToList(),
                }).ToList(),
                ["towers"] = m.Towers.Select(kv => (object)new List<object>
                {
                    kv.Key, kv.Value.L, kv.Value.Ci, kv.Value.K, kv.Value.Lvl, kv.Value.Os, kv.Value.Cd, kv.Value.Spent, kv.Value.Eid, kv.Value.Bt,
                    kv.Value.Busy, kv.Value.To, kv.Value.Pay, kv.Value.Ps ?? -1,
                }).ToList(),
                ["creeps"] = m.Creeps.Select(kv => (object)CreepOut(kv.Value)).ToList(),
                ["team"] = new List<object>
                {
                    m.Tlives.ToList(), m.Stolen.ToList(), m.MaxLives.ToList(), m.Pressure.ToList(), m.FlamingosBought.ToList(),
                    new List<object> { m.HoaFund[0].ToList(), m.HoaFund[1].ToList() }, m.TeamKills.ToList(), m.TeamLeaks.ToList(),
                    m.LeakNote.ToList(), m.LeakAcc.ToList(),
                },
                ["feed"] = m.Feed.Select(f => (object)new List<object> { f.T, f.Line }).ToList(),
                ["kills"] = P(m.Kills), ["built"] = P(m.Built), ["sent_gold"] = P(m.SentGold), ["chipped"] = P(m.Chipped), ["leaks_in"] = P(m.LeaksIn),
                ["race_kills"] = m.RaceKills.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList(),
                ["aura"] = m.Aura.Select(kv => (object)new List<object> { kv.Key, (double)kv.Value.X, (double)kv.Value.Y }).ToList(),
                ["aura_dirty"] = m.AuraDirty,
                ["names"] = m.Names.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                ["next_eid"] = m.NextEid, ["shots"] = m.Shots.ToList(), ["dead"] = m.Dead.ToList(), ["said"] = m.Said.ToList(),
                ["props"] = m.Props.Select(p => (object)p.ToList()).ToList(),
                ["tells"] = m.Tells.Select(t => (object)new List<object> { t.Pid, t.Text }).ToList(),
            };
            m.Said.Clear();
            m.Props.Clear();
            m.Tells.Clear();
            m.Shots.Clear();
            m.Dead.Clear();
            return d;
        }

        /// <summary>A stat dictionary from JSON: ints -> long, floats -> double.</summary>
        static GdDict<string, object?> Stat(JsonElement e)
        {
            var d = new GdDict<string, object?>();
            foreach (var p in e.EnumerateObject())
                d[p.Name] = p.Value.ToObject();
            return d;
        }

        /// <summary>Replays a tltw_rules session (tltw_rules.gd _sessions).</summary>
        public static object Session(GoldenItem item)
        {
            var m = Match(item.In);
            var open = item.In.List("lanes").Select(l => l.Int("L")).ToList();
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                TltwSlot S(int i) => m.Slots[op.Int(i)]!;
                switch (op.Str(0))
                {
                    case "problem": res = TltwRules.BuildProblem(m, op.Int(1), op.Int(2)); break;
                    case "start": TltwRules.StartWork(m, m.Towers[op.Int(1)], op.Double(2), op.Int(3), op.Long(4), op.Int(5)); break;
                    case "work": TltwRules.WorkTick(m, op.Double(1)); break;
                    case "build": res = TltwRules.Build(m, S(1), op.Int(2), op.Int(3), op.Int(4)); break;
                    case "upgrade": res = TltwRules.Upgrade(m, S(1), op.Int(2), op.Int(3)); break;
                    case "research": res = TltwRules.Research(m, S(1), op.Int(2)); break;
                    case "research_tick": TltwRules.ResearchTick(m, op.Double(1)); break;
                    case "sell": TltwRules.Sell(m, S(1), op.Int(2)); break;
                    case "spawn": TltwRules.SpawnCreep(m, op.Int(1), op.Int(2), op.Int(3), op.Long(4), op.Double(5)); break;
                    case "queue": TltwRules.Queue(m, op.Int(1), op.Int(2), op.Int(3), op.Long(4), op.Double(5)); break;
                    case "hurt": TltwRules.Hurt(m, m.Creeps[op.Int(1)], op.Double(2), op.Long(3), op.Str(4)); break;
                    case "hit": TltwRules.OnHit(m, m.Creeps[op.Int(1)], Stat(op[3]), op.Double(4), op.Long(5)); break;
                    case "remove": TltwRules.RemoveCreep(m, m.Creeps[op.Int(1)], op[2].GetBoolean()); break;
                    case "walk": TltwRules.CreepsTick(m, op.Double(1)); break;
                    case "leak": TltwRules.Leak(m, m.Creeps[op.Int(1)]); break;
                    case "auras": TltwRules.Auras(m); break;
                    case "bounce": TltwRules.Bounce(m, m.Creeps[op.Int(1)], op.Int(2)); break;
                    case "towers": TltwRules.TowersTick(m, op.Double(1)); break;
                    case "send": res = TltwRules.Send(m, S(1), op.Int(2), op.Int(3)); break;
                    case "stock": TltwRules.StockTick(m, op.Double(1)); break;
                    case "hp": res = new List<double> { TltwRules.HpMulAt(op.Double(1)), TltwRules.HpMul(m) }; break;
                    case "income": TltwRules.IncomeTick(m, op.Double(1)); break;
                    case "waves": TltwRules.WavesTick(m, op.Double(1)); break;
                    case "hoa": res = TltwRules.Hoa(m, S(1), op.Int(2), op.Int(3)); break;
                    case "price": res = TltwRules.HoaPrice(op.Long(1), op.Long(2)); break;
                    default: m.Clock += op.Double(1); break;
                }
                var out_ = Dump(m, open);
                out_["res"] = res;
                steps.Add(out_);
            }
            return new { steps };
        }
    }
}
