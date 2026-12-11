// Readers / writers for golden ltw_card (tools/port_export/ltw_card.gd).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    internal static class LtwCardData
    {
        /// <summary>A card value as the golden JSON shape: Rgba -> [r, g, b, a], dictionaries and lists recursively.</summary>
        public static object? J(object? v)
        {
            switch (v)
            {
                case null: return null;
                case Rgba c: return new List<double> { c.R, c.G, c.B, c.A };
                case string s: return s;
                case IDictionary d:
                {
                    var o = new Dictionary<string, object?>();
                    foreach (DictionaryEntry e in d)
                        o[(string)e.Key] = J(e.Value);
                    return o;
                }
                case IEnumerable en: return en.Cast<object?>().Select(J).ToList();
                default: return v;
            }
        }

        public static LtwClient Client(JsonElement inp)
        {
            var m = LtwBuildData.Match(inp);
            var v = new LtwClient { MyLane = inp.Int("my_lane"), Cel = inp.Long("cel"), Tier = inp.Int("tier") };
            foreach (var l in m.Lanes)
            {
                v.VisKinds.Add((byte[])l.Kinds.Clone());
                v.VisLvls.Add((byte[])l.Lvls.Clone());
                v.VisBusy.Add((byte[])l.Busy.Clone());
            }
            foreach (var r in inp.List("cl"))
                v.Cl.Add(new LtwClRow
                {
                    Pid = r.Long(0), Name = r.Str(1), Lives = r.Long(2), Alive = r[3].GetBoolean(), Gold = r.Long(4), Inc = r.Long(5), Target = r.Int(6),
                    Path10 = r.Long(7), Stock = r[8].EnumerateArray().Select(x => x.GetInt64()).ToList(),
                    Refill = r[9].EnumerateArray().Select(x => x.GetInt64()).ToList(), Towers = r.Long(10),
                    Res = r[11].EnumerateArray().Select(x => x.GetInt64()).ToList(), ResLeft = r[12].EnumerateArray().Select(x => x.GetInt64()).ToList(),
                    Race = r.Int(13),
                });
            v.TierSeen = new GdDict<int, bool>();
            foreach (var t in inp.IntList("tier_seen"))
                v.TierSeen[t] = true;
            var wl = new Dictionary<int, double>();
            foreach (var p in inp.List("work_left"))
                wl[p.Int(0)] = p.Double(1);
            v.WorkLeft = (li, c) => wl.TryGetValue(li * 1000 + c, out var x) ? x : 0.0;
            return v;
        }

        /// <summary>Runs every query of a case item.</summary>
        public static object Run(GoldenItem item, string kind)
        {
            var v = Client(item.In);
            var outs = new List<object>();
            foreach (var q in item.In.List("q"))
            {
                var items = new GdDict<string, object?>?[12];
                long gold = q.Long("gold");
                int li = v.MyLane;
                GdDict<string, object?> port;
                switch (kind)
                {
                    case "build":
                        v.Placing = q.Int("placing");
                        port = LtwRules.CardBuild(v, items, gold);
                        break;
                    case "research":
                        port = LtwRules.CardResearch(v, items, gold, v.Cl[li]);
                        break;
                    case "tower":
                        v.Sel = q.Int("c");
                        port = LtwRules.CardTower(v, items, gold, li, q.Int("c"));
                        break;
                    case "group":
                        v.Sel = q.Int("c");
                        v.Many = q.IntList("many");
                        port = LtwRules.CardGroup(v, items, gold, li);
                        break;
                    default:
                        v.Tier = q.Int("tier");
                        v.Cel = q.Long("cel");
                        v.UsingPad = q.Bool("pad");
                        v.CurView = q.Int("cur_view");
                        port = LtwRules.CardSends(v, items, gold, q.Int("tgt"), v.Cl[li]);
                        outs.Add(new Dictionary<string, object?>
                        {
                            ["tabs"] = J(LtwRules.TierTabs(v)),
                            ["n_of"] = Enumerable.Range(0, LtwTables.Creeps.Length).Select(LtwRules.NOf).ToList(),
                            ["items"] = J(items), ["port"] = J(port),
                        });
                        continue;
                }
                outs.Add(new Dictionary<string, object?> { ["items"] = J(items), ["port"] = J(port) });
            }
            return outs;
        }
    }
}
