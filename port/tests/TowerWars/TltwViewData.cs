// Readers / writers for golden tltw_view (tools/port_export/tltw_view.gd).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class TltwViewData
    {
        static byte[] Bytes(JsonElement e) => e.EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
        static List<long> Longs(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt64()).ToList();

        /// <summary>A TltwClientState from tltw_more.gd _cs_json (the full form: team rows, lanes, feed).</summary>
        public static TltwClientState Cs(JsonElement e)
        {
            var cs = new TltwClientState
            {
                Ts = e.Long("ts"), IncT = e.Long("inc_t"), Unl = e.IntList("unl").ToArray(), Pace = e.Double("pace"), PartyUnl = e.Long("party_unl"),
                WaveT = e.Long("wave_t"), WaveN = e.Long("wave_n"), Party = e.Bool("party"), El = e.Long("el"),
                Pick = e.Has("pick") ? e.Long("pick") : (long?)null,
            };
            foreach (var p in e.List("me"))
            {
                var r = p[1];
                cs.Me[p.Long(0)] = new TltwMeRow
                {
                    Gold = r.Long(0), Inc = r.Long(1), Kit = r.Long(2), L = r.Int(3), Stock = Bytes(r[4]), Refill = Bytes(r[5]), Res = Longs(r[6]),
                    ResLeft = Longs(r[7]), Race = r.Int(8),
                };
            }
            cs.Lanes = new GdDict<int, TltwLaneRow>();
            foreach (var p in e.List("lanes"))
            {
                var r = p[1];
                cs.Lanes[p.Int(0)] = new TltwLaneRow
                {
                    Name = r.Str(0), Pid = r.Long(1), N = r.Long(2), Q = r.Long(3), Log = r[4].EnumerateArray().Select(x => x.GetString()!).ToList(),
                    Inc = r.Long(5), Race = r.Int(6),
                };
            }
            cs.Team = e.List("team").Select(r => new TltwTeamRow
            {
                Lives = r.Long(0), Max = r.Long(1), Pressure = r.Long(2), Flamingos = r.Long(3), Fund = Longs(r[4]).ToArray(), Inc = r.Long(5), N = r.Long(6),
            }).ToList();
            cs.Feed = e.List("feed").Select(f => (f.Int(0), f.Str(1))).ToList();
            return cs;
        }

        public static TltwClient Client(JsonElement inp)
        {
            var v = new TltwClient { Cs = Cs(inp.Get("cs")), MyId = inp.Long("my_id"), Tier = inp.Int("tier") };
            foreach (var p in inp.List("occ"))
                v.Occ[p.Int(0)] = p[1].IntList().ToArray();
            var b = inp.Get("body");
            if (b.GetArrayLength() > 0)
            {
                v.HasBody = true;
                v.BodyPid = b.Long(0);
                v.BodyTeam = b.Int(1);
            }
            v.TierSeen = new GdDict<int, bool>();
            foreach (var t in inp.IntList("tier_seen"))
                v.TierSeen[t] = true;
            var wl = new Dictionary<int, double>();
            foreach (var p in inp.List("work_left"))
                wl[p.Int(0)] = p.Double(1);
            v.WorkLeft = key => wl.TryGetValue(key, out var x) ? x : 0.0;
            return v;
        }

        public static object Tip(LtwTip t) => LtwCardData.J(LtwViewData.Tip(t))!;

        public static object Run(GoldenItem item, string kind)
        {
            var v = Client(item.In);
            var mine = v.Cs.Me.Get(v.MyId, null!);
            var outs = new List<object>();
            foreach (var q in item.In.List("q"))
            {
                var items = new GdDict<string, object?>?[12];
                long gold = q.Long("gold");
                GdDict<string, object?> port;
                switch (kind)
                {
                    case "build":
                        v.Placing = q.Int("placing");
                        port = TltwRules.CardBuild(v, items, gold);
                        break;
                    case "research":
                        port = TltwRules.CardResearch(v, items, gold, mine);
                        break;
                    case "tower":
                        v.Sel = q.Int("sel");
                        port = TltwRules.CardTower(v, items, gold, q.Int("my_l"));
                        break;
                    case "group":
                        v.Sel = q.Int("sel");
                        v.Many = q.IntList("many");
                        port = TltwRules.CardGroup(v, items, gold);
                        break;
                    case "sends":
                        v.Tier = q.Int("tier");
                        v.UsingPad = q.Bool("pad");
                        v.CurView = q.Int("cur_view");
                        port = TltwRules.CardSends(v, items, q.Int("L"), gold, mine);
                        outs.Add(new Dictionary<string, object?> { ["tabs"] = LtwCardData.J(TltwRules.TierTabs(v)), ["items"] = LtwCardData.J(items), ["port"] = LtwCardData.J(port) });
                        continue;
                    default:
                        v.CurView = q.Int("cur_view");
                        port = TltwRules.CardHoa(v, items, q.Int("t"), gold, v.Cs.Team![q.Int("t")]);
                        break;
                }
                outs.Add(new Dictionary<string, object?> { ["items"] = LtwCardData.J(items), ["port"] = LtwCardData.J(port) });
            }
            return outs;
        }
    }
}
