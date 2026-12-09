using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>
    /// scripts/modes/paintball/maps.gd: the map list, the head-count rule and the rotation pick. The map scenes
    /// themselves (maps/&lt;id&gt;.gd, engine) stay in Modes/Paintball; only their `size` and `max_team` are needed here
    /// (pb_map.gd:54-56 defaults "medium" / 6; set in culdesac.gd:39-41, park.gd:32-34, site.gd:34-36,
    /// mall.gd:33-35; backyard.gd keeps the defaults).
    /// </summary>
    public static class Maps
    {
        /// <summary>maps.gd:12-18 MAPS keys, in this order.</summary>
        public static readonly string[] Ids = { "backyard", "culdesac", "park", "site", "mall" };
        /// <summary>maps.gd:19 ORDER: rotation order (ties go to the earlier one).</summary>
        public static readonly string[] Order = { "backyard", "culdesac", "park", "site", "mall" };

        /// <summary>maps.gd:22 <c>static var played</c>: map ids, most recent last (this server session; at most 20).</summary>
        public static readonly List<string> Played = new List<string>();

        /// <summary>maps.gd:12 MAPS.has(id).</summary>
        public static bool Has(string id) => Array.IndexOf(Ids, id) >= 0;

        /// <summary>maps.gd:25-26 make(id).max_team: an unknown id makes ORDER[0] (backyard).</summary>
        public static int MaxTeamOf(string id) => id == "culdesac" ? 6 : id == "park" ? 8 : id == "site" ? 6 : id == "mall" ? 8 : 6;

        /// <summary>maps.gd:20 SIZE_FITS.get(size, [0, 99]): small [0, 10], medium [0, 99], large [6, 99].</summary>
        public static int[] SizeFits(string size) => size == "small" ? new[] { 0, 10 } : size == "large" ? new[] { 6, 99 } : new[] { 0, 99 };

        /// <summary>maps.gd:30-32 range_of: [max(1, fits lo), min(fits hi, 2 * max_team)].</summary>
        public static int[] RangeOf(string id)
        {
            var f = SizeFits(SizeOf(id));
            return new[] { Math.Max(1, f[0]), Math.Min(f[1], 2 * MaxTeamOf(id)) };
        }

        /// <summary>maps.gd:35-36 size_of: the map's size, "medium" for an unknown id.</summary>
        public static string SizeOf(string id) => id == "culdesac" ? "small" : id == "park" || id == "mall" ? "large" : "medium";

        /// <summary>
        /// maps.gd:42-69 pick(players): --pb-map=&lt;id&gt; in userArgs first, then the lab's own map (lab = Net.lab,
        /// "" in real games), else the least recently played map that fits. Appends the result to
        /// <see cref="Played"/> (maps.gd:72-76 _played: drop the oldest past 20).
        /// </summary>
        public static string Pick(int players, IReadOnlyList<string> userArgs, string lab)
        {
            foreach (var a in userArgs)
                if (a.StartsWith("--pb-map=", StringComparison.Ordinal) && Has(a.Substring(9)))
                    return P(a.Substring(9));
            foreach (var pre in new[] { "paintball_map_", "walls_paintball_", "unstuck_paintball_", "paintball_tramp_", "hitbox_paintball_", "paintball_hitbox_" })
                if (lab.StartsWith(pre, StringComparison.Ordinal))
                {
                    var id = GdStrings.TrimSuffix(GdStrings.TrimSuffix(lab.Substring(pre.Length), "_6v6"), "_8v8");
                    if (Has(id)) return P(id);
                }
            if (lab.StartsWith("paintball", StringComparison.Ordinal) || lab == "walls_paintball" || lab == "unstuck_all")
                return P("backyard");
            string best = ""; int bestAge = -1;
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var id in Order)
                {
                    var f = SizeFits(SizeOf(id));
                    if (pass == 0 && players > 0 && (players < f[0] || players > f[1] || players > 2 * MaxTeamOf(id))) continue;
                    int i = Played.LastIndexOf(id);
                    int age = i < 0 ? 1000 : Played.Count - i;
                    if (age > bestAge) { bestAge = age; best = id; }
                }
                if (best != "") break;
            }
            return P(best);
        }
        /// <summary>maps.gd:72-76 _played.</summary>
        static string P(string id)
        {
            Played.Add(id);
            if (Played.Count > 20)
                Played.RemoveAt(0);
            return id;
        }
    }
}
