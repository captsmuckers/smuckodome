using System;
using System.Collections.Generic;
using System.Globalization;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>One row of tools/bartender/manifest.tsv (a pinned binary, source checkout or model).</summary>
    public sealed record ManifestRow
    {
        public string Kind { get; init; } = "";
        public string Id { get; init; } = "";
        public string Os { get; init; } = "any";
        public string Backend { get; init; } = "any";
        /// <summary>"all", "opt" or a comma list of tier names.</summary>
        public string Tiers { get; init; } = "";
        public string File { get; init; } = "";
        /// <summary>sha256 of the file (a git commit for kind "src").</summary>
        public string Sha256 { get; init; } = "";
        public long Bytes { get; init; }
        public string Url { get; init; } = "";

        public bool NeededBy(Tier tier)
        {
            if (Tiers == "all")
                return tier != Tier.Off;
            foreach (var t in Tiers.Split(','))
                if (string.Equals(t.Trim(), TierPlanner.Name(tier), StringComparison.Ordinal))
                    return true;
            return false;
        }
    }

    /// <summary>
    /// tools/bartender/manifest.tsv: the pinned downloads (shared with install.sh / install.ps1) and the "limit" rows
    /// the tier planner reads, so the installer's auto pick and the runtime planner use the same numbers.
    /// </summary>
    public sealed class Manifest
    {
        public readonly List<ManifestRow> Rows = new List<ManifestRow>();
        public readonly Dictionary<string, long> Limits = new Dictionary<string, long>();

        public static Manifest Parse(string text)
        {
            var m = new Manifest();
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                if (raw.Length == 0 || raw.StartsWith("#", StringComparison.Ordinal))
                    continue;
                var c = raw.Split('\t');
                if (c[0] == "limit" && c.Length >= 3)
                {
                    m.Limits[c[1]] = long.Parse(c[2], CultureInfo.InvariantCulture);
                    continue;
                }
                if (c.Length < 9)
                    throw new FormatException("manifest row needs 9 tab-separated columns: " + raw);
                m.Rows.Add(new ManifestRow
                {
                    Kind = c[0], Id = c[1], Os = c[2], Backend = c[3], Tiers = c[4], File = c[5], Sha256 = c[6],
                    Bytes = long.Parse(c[7], CultureInfo.InvariantCulture), Url = c[8],
                });
            }
            return m;
        }

        public long Limit(string name)
        {
            if (!Limits.TryGetValue(name, out long v))
                throw new KeyNotFoundException("manifest has no limit row '" + name + "'");
            return v;
        }

        public ManifestRow? Model(string id)
        {
            foreach (var r in Rows)
                if (r.Kind == "model" && r.Id == id)
                    return r;
            return null;
        }

        /// <summary>The bin row for an OS ("linux"/"windows") and backend; "any" rows match every backend.</summary>
        public ManifestRow? Bin(string id, string os, string backend)
        {
            foreach (var r in Rows)
                if (r.Kind == "bin" && r.Id == id && r.Os == os && (r.Backend == backend || r.Backend == "any"))
                    return r;
            return null;
        }

        /// <summary>Models a tier needs (the planner's choices for "opt" models are added by the caller).</summary>
        public List<ManifestRow> ModelsFor(Tier tier)
        {
            var list = new List<ManifestRow>();
            foreach (var r in Rows)
                if (r.Kind == "model" && r.NeededBy(tier))
                    list.Add(r);
            return list;
        }
    }
}
