// scripts/teams.gd -> port/core/Teams/TeamPlanner.cs, against golden/teams (tools/port_export/teams.gd),
// plus property tests (balanced sizes, never worse than the join-order split).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Teams;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Teams
{
    public class TeamPlannerTests
    {
        static List<IReadOnlyList<string>> Groups(JsonElement e) =>
            e.EnumerateArray().Select(g => (IReadOnlyList<string>)g.EnumerateArray().Select(x => x.GetString()!).ToList()).ToList();

        static GdDict<int, int> IntPairs(JsonElement e)
        {
            var d = new GdDict<int, int>();
            foreach (var p in e.EnumerateArray())
                d[p[0].GetInt32()] = p[1].GetInt32();
            return d;
        }

        static GdDict<int, string> Roster(JsonElement e)
        {
            var d = new GdDict<int, string>();
            foreach (var p in e.EnumerateArray())
                d[p[0].GetInt32()] = p[1].GetString()!;
            return d;
        }

        static List<int[]> Pairs(GdDict<int, int> d) => d.Select(kv => new[] { kv.Key, kv.Value }).ToList();

        [Test]
        public void PairKey() => Golden.Run("teams", "pair_key", item =>
            TeamPlanner.PairKey(item.In.Str("a"), item.In.Str("b")));

        [Test]
        public void Scenarios() => Golden.Run("teams", "scenarios", item =>
        {
            var tp = new TeamPlanner();
            var results = new List<object?>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "remember":
                        tp.Remember(Groups(op[1]));
                        results.Add(tp.History.Count);
                        break;
                    case "penalty":
                        results.Add(tp.Penalty(Groups(op[1])));
                        break;
                    case "plan":
                    {
                        var rng = new GodotGlobalRandom(op.Long(3));
                        var names = op[1].EnumerateArray().Select(x => x.GetString()!).ToList();
                        var plan = tp.Plan(names, rng, op.Int(2));
                        double pen = tp.Penalty(plan);
                        results.Add(new { plan, penalty = pen, next_randi = rng.Randi() });
                        break;
                    }
                    case "remember_teams":
                        tp.RememberTeams(IntPairs(op[1]), Roster(op[2]));
                        results.Add(tp.History.Count);
                        break;
                    case "plan_peers":
                    {
                        var rng = new GodotGlobalRandom(op.Long(2));
                        var pp = tp.PlanPeers(Roster(op[1]), rng);
                        results.Add(new { plan = Pairs(pp), next_randi = rng.Randi() });
                        break;
                    }
                    default: throw new ArgumentException("unknown op " + op.Str(0));
                }
            }
            return new { results };
        }, Tol.Exact);

        [Test]
        public void SpawnOrder() => Golden.Run("teams", "spawn_order", item =>
            TeamPlanner.SpawnOrder(IntPairs(item.In.Get("plan"))));

        [Test]
        public void ColorOf() => Golden.Run("teams", "color_of", item =>
        {
            var h = item.In.DoubleList("hat");
            var c = TeamPlanner.ColorOf(item.In.Int("t"), new Rgba((float)h[0], (float)h[1], (float)h[2], (float)h[3]));
            return new[] { c.R, c.G, c.B, c.A };
        }, Tol.Exact);

        // Properties: sizes balanced (team 0 the bigger), every name exactly once, penalty never worse than the
        // first split tried, and a history-free plan stops at the first try (penalty 0).
        [Test]
        public void PlanProperties()
        {
            var r = new Random(77);
            var pool = Enumerable.Range(0, 30).Select(i => "p" + i).ToList();
            for (int k = 0; k < 300; k++)
            {
                var tp = new TeamPlanner();
                for (int h = 0; h < r.Next(0, 7); h++)
                {
                    var seen = pool.OrderBy(_ => r.Next()).Take(r.Next(2, 12)).ToList();
                    tp.Remember(new List<IReadOnlyList<string>> { seen.Where((_, i) => i % 2 == 0).ToList(), seen.Where((_, i) => i % 2 == 1).ToList() });
                }
                int n = r.Next(1, 5);
                var names = pool.OrderBy(_ => r.Next()).Take(r.Next(0, 16)).ToList();
                int seed = r.Next();
                var plan = tp.Plan(names, new GodotGlobalRandom(seed), n);
                Assert.That(plan.Count, Is.EqualTo(n), "team count");
                var all = plan.SelectMany(g => g).OrderBy(x => x, StringComparer.Ordinal).ToList();
                Assert.That(all, Is.EqualTo(names.OrderBy(x => x, StringComparer.Ordinal).ToList()), "every name once");
                for (int t = 0; t < n; t++)
                    Assert.That(plan[t].Count, Is.EqualTo(names.Count / n + (t < names.Count % n ? 1 : 0)), "balanced sizes");
                // never worse than the first random split tried (same seed: the first shuffle of a copy)
                var g0 = new GodotGlobalRandom(seed);
                var first = names.ToList();
                g0.Shuffle(first);
                var firstSplit = new List<IReadOnlyList<string>>();
                for (int t = 0; t < n; t++)
                    firstSplit.Add(first.Where((_, i) => i % n == t).ToList());
                Assert.That(tp.Penalty(plan), Is.LessThanOrEqualTo(tp.Penalty(firstSplit)), "not worse than the first try");
            }
        }

        [Test]
        public void EmptyHistoryTakesFirstShuffle()
        {
            var tp = new TeamPlanner();
            var names = new List<string> { "a", "b", "c", "d", "e" };
            var g1 = new GodotGlobalRandom(5);
            var plan = tp.Plan(names, g1, 2);
            Assert.That(tp.Penalty(plan), Is.EqualTo(0.0));
            var g2 = new GodotGlobalRandom(5);
            var copy = names.ToList();
            g2.Shuffle(copy);
            Assert.That(plan[0], Is.EqualTo(new List<string> { copy[0], copy[2], copy[4] }));
            Assert.That(g1.Randi(), Is.EqualTo(g2.Randi()), "one shuffle only");
        }
    }
}
