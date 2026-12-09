using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Teams
{
    /// <summary>
    /// scripts/teams.gd:1-109 (team planning) and color_of (:126-129). The engine parts (overlay, dress: materials)
    /// stay in Game. GDScript kept the history in a static var; here one TeamPlanner per server holds it.
    /// plan() shuffles with Array.shuffle(), i.e. the GLOBAL generator: pass a <see cref="GodotGlobalRandom"/>.
    /// </summary>
    public sealed class TeamPlanner
    {
        /// <summary>teams.gd:10 KEEP.</summary>
        public const int Keep = 5;
        /// <summary>teams.gd:11 WEIGHTS: teammates last game (counts most), the game before, ...</summary>
        public static readonly double[] Weights = { 16.0, 4.0, 2.0, 1.0, 0.5 };
        /// <summary>teams.gd:12 TRIES.</summary>
        public const int Tries = 300;
        /// <summary>teams.gd:120 TEAM_COLORS (= mode.gd TEAM_COLORS).</summary>
        public static readonly Rgba[] TeamColors = { new Rgba(0.95f, 0.25f, 0.2f), new Rgba(0.25f, 0.5f, 1.0f) };

        /// <summary>teams.gd:14 history: newest first, the pair keys of who were teammates (only looked up).</summary>
        public readonly List<HashSet<string>> History = new List<HashSet<string>>();

        /// <summary>teams.gd:17-18 pair_key: "a\nb" with the smaller name first (GDScript String &lt; = code point order).</summary>
        public static string PairKey(string a, string b)
        {
            return string.CompareOrdinal(a, b) < 0 ? a + "\n" + b : b + "\n" + a;
        }

        /// <summary>teams.gd:22-31 penalty: how much this split repeats recent teams (0 = nobody plays with a recent teammate).</summary>
        public double Penalty(IReadOnlyList<IReadOnlyList<string>> groups)
        {
            double p = 0.0;
            foreach (var g in groups)
            {
                for (int i = 0; i < g.Count; i++)
                {
                    for (int j = i + 1; j < g.Count; j++)
                    {
                        string k = PairKey(g[i], g[j]);
                        int hn = Math.Min(History.Count, Weights.Length);
                        for (int h = 0; h < hn; h++)
                        {
                            if (History[h].Contains(k))
                                p += Weights[h];
                        }
                    }
                }
            }
            return p;
        }

        /// <summary>teams.gd:36-54 plan: split names into n balanced teams; tries random splits (Array.shuffle on a copy,
        /// global generator) and keeps the one that repeats the least.</summary>
        public List<List<string>> Plan(IReadOnlyList<string> names, GodotGlobalRandom rng, int n = 2)
        {
            var best = new List<List<string>>();
            double bestP = double.PositiveInfinity;
            int tries = names.Count > n ? Tries : 1;
            for (int t = 0; t < tries; t++)
            {
                var s = new List<string>(names);
                rng.Shuffle(s);
                var groups = new List<List<string>>();
                for (int k = 0; k < n; k++)
                    groups.Add(new List<string>());
                for (int i = 0; i < s.Count; i++)
                    groups[i % n].Add(s[i]);
                double p = Penalty(groups);
                if (p < bestP)
                {
                    bestP = p;
                    best = groups;
                    if (p == 0.0)
                        break;
                }
            }
            return best;
        }

        /// <summary>teams.gd:58-68 remember: push the teammate pairs of this split (newest first, at most KEEP).</summary>
        public void Remember(IReadOnlyList<IReadOnlyList<string>> groups)
        {
            var d = new HashSet<string>();
            foreach (var g in groups)
            {
                for (int i = 0; i < g.Count; i++)
                {
                    for (int j = i + 1; j < g.Count; j++)
                        d.Add(PairKey(g[i], g[j]));
                }
            }
            if (d.Count == 0)
                return;
            History.Insert(0, d);
            if (History.Count > Keep)
                History.RemoveRange(Keep, History.Count - Keep);
        }

        /// <summary>teams.gd:73-82 remember_teams: teams = {peer: team}, roster = {peer: name} (GDScript: roster[pid].name).
        /// Peers not in the roster are left out.</summary>
        public void RememberTeams(GdDict<int, int> teams, GdDict<int, string> roster)
        {
            var groups = new GdDict<int, List<string>>();
            foreach (var kv in teams)
            {
                if (roster.Has(kv.Key))
                {
                    int t = kv.Value;
                    if (!groups.Has(t))
                        groups[t] = new List<string>();
                    groups[t].Add(roster[kv.Key]);
                }
            }
            if (groups.Count >= 2)
                Remember(groups.Values());
        }

        /// <summary>teams.gd:86-95 plan_peers: {peer: team} for everyone in the roster ({peer: name}).</summary>
        public GdDict<int, int> PlanPeers(GdDict<int, string> roster, GodotGlobalRandom rng)
        {
            var byName = new GdDict<string, int>();
            foreach (var kv in roster)
                byName[kv.Value] = kv.Key;
            var result = new GdDict<int, int>();
            var groups = Plan(byName.Keys(), rng);
            for (int t = 0; t < groups.Count; t++)
            {
                foreach (string nm in groups[t])
                    result[byName[nm]] = t;
            }
            return result;
        }

        /// <summary>teams.gd:100-109 spawn_order: team 0, team 1, team 0, ... (team clamped to 0..1).</summary>
        public static List<int> SpawnOrder(GdDict<int, int> teamPlan)
        {
            var byT = new[] { new List<int>(), new List<int>() };
            foreach (var kv in teamPlan)
                byT[Math.Max(0, Math.Min(1, kv.Value))].Add(kv.Key);
            var result = new List<int>();
            int m = Math.Max(byT[0].Count, byT[1].Count);
            for (int i = 0; i < m; i++)
            {
                for (int t = 0; t < 2; t++)
                {
                    if (i < byT[t].Count)
                        result.Add(byT[t][i]);
                }
            }
            return result;
        }

        /// <summary>teams.gd:126-129 color_of: the hat colour (alpha forced to 1) if its alpha &gt; 0, else RED / BLUE, else white.</summary>
        public static Rgba ColorOf(int t, Rgba hat = default)
        {
            if (hat.A > 0.0f)
                return new Rgba(hat.R, hat.G, hat.B, 1.0f);
            return t >= 0 && t < TeamColors.Length ? TeamColors[t] : Rgba.White;
        }
    }
}
