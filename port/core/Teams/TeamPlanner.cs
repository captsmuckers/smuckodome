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
        public static string PairKey(string a, string b) => throw new NotImplementedException();

        /// <summary>teams.gd:22-31 penalty: how much this split repeats recent teams (0 = nobody plays with a recent teammate).</summary>
        public double Penalty(IReadOnlyList<IReadOnlyList<string>> groups) => throw new NotImplementedException();

        /// <summary>teams.gd:36-54 plan: split names into n balanced teams; tries random splits (Array.shuffle on a copy,
        /// global generator) and keeps the one that repeats the least.</summary>
        public List<List<string>> Plan(IReadOnlyList<string> names, GodotGlobalRandom rng, int n = 2) => throw new NotImplementedException();

        /// <summary>teams.gd:58-68 remember: push the teammate pairs of this split (newest first, at most KEEP).</summary>
        public void Remember(IReadOnlyList<IReadOnlyList<string>> groups) => throw new NotImplementedException();

        /// <summary>teams.gd:73-82 remember_teams: teams = {peer: team}, roster = {peer: name} (GDScript: roster[pid].name).
        /// Peers not in the roster are left out.</summary>
        public void RememberTeams(GdDict<int, int> teams, GdDict<int, string> roster) => throw new NotImplementedException();

        /// <summary>teams.gd:86-95 plan_peers: {peer: team} for everyone in the roster ({peer: name}).</summary>
        public GdDict<int, int> PlanPeers(GdDict<int, string> roster, GodotGlobalRandom rng) => throw new NotImplementedException();

        /// <summary>teams.gd:100-109 spawn_order: team 0, team 1, team 0, ... (team clamped to 0..1).</summary>
        public static List<int> SpawnOrder(GdDict<int, int> teamPlan) => throw new NotImplementedException();

        /// <summary>teams.gd:126-129 color_of: the hat colour (alpha forced to 1) if its alpha &gt; 0, else RED / BLUE, else white.</summary>
        public static Rgba ColorOf(int t, Rgba hat = default) => throw new NotImplementedException();
    }
}
