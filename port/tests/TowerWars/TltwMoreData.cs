// Readers / writers for the tltw_more golden data (tools/port_export/tltw_more.gd _more / _slot_more / _sessions), on top
// of TltwData (the tltw_rules state).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class TltwMoreData
    {
        /// <summary>team_line_tower_wars.gd _plan, copied for the test set-up (card P4-TW-21a ports it).</summary>
        public static List<(int C, int R, int K)> PlanCopy()
        {
            var out_ = new List<(int C, int R, int K)>();
            int[] walls = { 13, 11, 9, 7, 5, 3, 1 };
            for (int wi = 0; wi < walls.Length; wi++)
            {
                int r = walls[wi];
                int gap = wi % 2 == 0 ? 0 : TltwGrid.Cols - 1;
                foreach (int c in new[] { 3, 2, 4, 1, 5, 0, 6 })
                {
                    if (c == gap)
                        continue;
                    int k = 0;
                    if (c == 3) k = 2;
                    else if (System.Math.Abs(c - gap) == 1) k = 1;
                    else if (System.Math.Abs(c - gap) == 5) k = 4;
                    else if (c == 4 && (wi == 2 || wi == 4)) k = 3;
                    out_.Add((c, r, k));
                }
            }
            return out_;
        }

        static TltwBrain? Brain(JsonElement b)
        {
            if (b.GetArrayLength() == 0)
                return null;
            var a = b[1];
            return new TltwBrain
            {
                Think = b.Double(0),
                Act = a.GetArrayLength() == 0 ? null : new TltwBotAct { L = a.Int(0), Ci = a.Int(1), K = a.Int(2), T = a.Double(3), Up = a[4].GetBoolean(), B = a.Int(5) },
                Goal = new Vector3((float)b[2].Double(0), (float)b[2].Double(1), (float)b[2].Double(2)), Pb = b.Int(3), Stuck = b.Double(4),
                Fav = b[5].ValueKind == JsonValueKind.Null ? null : b[5].IntList(),
            };
        }

        /// <summary>The match (TltwData + the tltw_more keys) and its bots (TltwBots, no bodies) with the input brains.</summary>
        public static (TltwMatch M, TltwBots Bots) Load(JsonElement e)
        {
            var m = TltwData.Match(e);
            var bots = new TltwBots(m, null, e.Bool("bots_on"));
            m.Forget = bots.Forget;
            var s2 = e.List("slots2");
            for (int i = 0; i < s2.Count; i++)
            {
                var s = m.Slots[i];
                if (s == null || s2[i].GetArrayLength() == 0)
                    continue;
                double pa = s2[i].Double(0);
                s.PickAt = pa < 0.0 ? (double?)null : pa;
                s.SpentB = s2[i].Double(1);
                var br = Brain(s2[i][2]);
                if (br != null)
                    bots.Brains[i] = br;
                s.Body = s2[i][3].GetBoolean();
                s.Kit = s2[i][4].GetInt32();
                s.Plan = PlanCopy();
            }
            foreach (var p in e.List("teams"))
                m.Teams[p.Long(0)] = p.Int(1);
            m.BotSeq = e.Int("bot_seq");
            m.BotsOn = e.Bool("bots_on");
            m.Winner = e.Int("winner");
            m.TimeLeft = e.Double("time_left");
            m.Banner = e.Str("banner");
            m.BannerT = e.Double("banner_t");
            m.PeakCreeps = e.Int("peak");
            var cp = e.List("closed");
            for (int L = 0; L < cp.Count; L++)
                m.ClosedProps[L] = cp[L].EnumerateArray().Select(x => x.GetInt64()).ToList();
            m.PickT = e.Double("pick_t");
            m.GoldX = e.Double("gold_x");
            foreach (var p in e.LongList("players"))
                m.Players.Add(p);
            var netBots = new HashSet<long>(e.LongList("bots"));
            m.IsBot = pid => netBots.Contains(pid);
            m.Autopilot = e.Bool("autopilot");
            if (e.Has("quiet"))
                m.Quiet = e.Bool("quiet");
            return (m, bots);
        }

        public static TltwMatch Match(JsonElement e) => Load(e).M;

        static List<object> BrainOut(TltwBrain? b) => b == null ? new List<object>() : new List<object>
        {
            b.Think, b.Act == null ? new List<object>() : new List<object> { b.Act.L, b.Act.Ci, b.Act.K, b.Act.T, b.Act.Up, b.Act.B },
            new List<double> { b.Goal.X, b.Goal.Y, b.Goal.Z }, b.Pb, b.Stuck, b.Fav?.ToList()!,
        };

        public static Dictionary<string, object?> Dump(TltwMatch m, TltwBots bots, List<int> open, List<long> netBots)
        {
            var d = TltwData.Dump(m, open);
            d["slots2"] = m.Slots.Select(s => (object)(s == null ? new List<object?>() : new List<object?>
            {
                s.PickAt ?? -1.0, s.SpentB, BrainOut(bots.Brains.Get(s.L, null!)), s.Body, s.Kit,
            })).ToList();
            d["teams"] = m.Teams.Select(kv => (object)new List<long> { kv.Key, kv.Value }).ToList();
            d["bot_seq"] = m.BotSeq; d["bots_on"] = m.BotsOn; d["winner"] = m.Winner; d["time_left"] = m.TimeLeft; d["banner"] = m.Banner;
            d["banner_t"] = m.BannerT; d["peak"] = m.PeakCreeps; d["closed"] = m.ClosedProps.Select(c => (object)c.ToList()).ToList();
            d["pick_t"] = m.PickT; d["bodies"] = m.Bodies.ToList(); d["gold_x"] = m.GoldX;
            d["players"] = m.Players.ToList(); d["bots"] = netBots; d["autopilot"] = m.Autopilot;
            m.Bodies.Clear();
            return d;
        }

        /// <summary>Replays a tltw_more session.</summary>
        public static object Session(GoldenItem item)
        {
            var (m, bots) = Load(item.In);
            var netBots = item.In.LongList("bots");
            var open = item.In.List("lanes").Select(l => l.Int("L")).ToList();
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                switch (op.Str(0))
                {
                    case "pick": res = TltwRules.SrvPick(m, op.Long(1), op.Int(2)); break;
                    case "bot_race": res = TltwRules.BotRace(m, op.Int(1)); break;
                    case "pick_tick": if (m.Picking) TltwRules.PickTick(m, op.Double(1)); break;
                    case "shown": res = m.Slots[op.Int(1)] == null ? null : TltwRules.RaceShown(m, m.Slots[op.Int(1)]!); break;
                    case "join":
                        if (!m.Players.Contains(op.Long(1)))
                            m.Players.Add(op.Long(1));
                        m.Names[op.Long(1)] = GdFormat.F("P%d", op.Long(1));
                        res = TltwRules.SpawnData(m, op.Long(1));
                        break;
                    case "leave": m.Players.Remove(op.Long(1)); break;
                    case "slots_tick": TltwRules.SlotsTick(m); break;
                    case "take":
                    {
                        if (!m.Players.Contains(op.Long(2)))
                            m.Players.Add(op.Long(2));
                        m.Names[op.Long(2)] = GdFormat.F("P%d", op.Long(2));
                        var got = TltwRules.TakeBotSlot(m, op.Int(1), op.Long(2));
                        res = got == null ? -1 : got.L;
                        break;
                    }
                    case "step":
                        TltwRules.SlotsTick(m);   // (_server_tick runs it first; TltwRules.Step leaves it to the caller)
                        TltwRules.Step(m, op.Double(1));
                        break;
                    case "bplan":
                    {
                        var s = m.Slots[op.Int(1)]!;
                        var br = bots.Brains[s.L];
                        bots.BotPlan(s, br);
                        if (op.GetArrayLength() > 2)
                            br.Act = null;
                        break;
                    }
                    default: m.Clock += op.Double(1); break;
                }
                var out_ = Dump(m, bots, open, netBots);
                out_["res"] = res;
                steps.Add(out_);
            }
            return new { steps };
        }
    }
}
