using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Credits
{
    /// <summary>
    /// scripts/ui/credits.gd's text parts over the CREDITS.txt files (audio/, models/, models/surfaces/, models/characters/,
    /// models/wear/; the Unity build carries copies, Editor/AssetSync): the lines worth showing (other_lines), the CC BY
    /// model rows (cc_by_models) and the licence wording (LICENCE_TEXT). Each file comes in as (path, text), path as
    /// Godot's "res://..." (the model rows only read the res://models files).
    /// </summary>
    public static class CreditsText
    {
        /// <summary>credits.gd:7-8 FILES, in order.</summary>
        public static readonly string[] Files = { "res://audio/CREDITS.txt", "res://models/CREDITS.txt", "res://models/surfaces/CREDITS.txt",
            "res://models/characters/CREDITS.txt", "res://models/wear/CREDITS.txt" };

        /// <summary>The Unity build's copy of a file (Resources/Credits/&lt;name&gt;): "res://models/wear/CREDITS.txt" -&gt; "models_wear".</summary>
        public static string ResourceName(string path)
        {
            string p = path.StartsWith("res://", StringComparison.Ordinal) ? path.Substring(6) : path;
            int slash = p.LastIndexOf('/');
            return (slash >= 0 ? p.Substring(0, slash) : "root").Replace('/', '_');
        }

        /// <summary>credits.gd:19-21 LICENCE_TEXT (anything else as it is).</summary>
        public static string LicenceText(string l) => l switch
        {
            "CC BY 4.0" => "Licensed under Creative Commons: By Attribution 4.0",
            "CC BY 3.0" => "Licensed under Creative Commons: By Attribution 3.0",
            "CC0 1.0" => "Creative Commons Zero (CC0)",
            _ => l,
        };

        /// <summary>credits.gd:85-94 _lines: the stripped non-empty lines.</summary>
        public static List<string> Lines(string? text)
        {
            var o = new List<string>();
            if (text == null)
                return o;
            foreach (var l in text.Split('\n'))
            {
                string s = GdStrings.StripEdges(l);
                if (s != "")
                    o.Add(s);
            }
            return o;
        }

        static bool IsCcBy(string line) => line.Contains("CC BY") || line.Contains("CC-BY");

        /// <summary>credits.gd:39-53 other_lines: every other line worth showing (not the music block, not "#" lines,
        /// not a CC BY block: MODELS (CC BY) shows those).</summary>
        public static List<string> OtherLines(IEnumerable<(string Path, string? Text)> files)
        {
            var o = new List<string>();
            foreach (var (_, text) in files)
            {
                bool skip = false, ccBy = false;
                foreach (var line in Lines(text))
                {
                    if (!line.StartsWith("- ", StringComparison.Ordinal))
                        ccBy = IsCcBy(line);
                    if (line.StartsWith("# music begin", StringComparison.Ordinal))
                        skip = true;
                    else if (line.StartsWith("# music end", StringComparison.Ordinal))
                        skip = false;
                    else if (!line.StartsWith("#", StringComparison.Ordinal) && !skip && !ccBy)
                        o.Add(line);
                }
            }
            return o;
        }

        static readonly Regex ReItem = new Regex("^- [^:]+: \"([^\"]+)\" by (.+?) \\((https?://[^)]+)\\)", RegexOptions.CultureInvariant);
        static readonly Regex ReLic = new Regex("CC BY (\\d\\.\\d)", RegexOptions.CultureInvariant);
        static readonly Regex ReUrl = new Regex("https://creativecommons\\.org/licenses/by/[0-9.]+/?", RegexOptions.CultureInvariant);

        /// <summary>credits.gd:59-81 cc_by_models: {title, author, url, where, licence, licence_url} per CC BY model.</summary>
        public static List<GdDict<string, object?>> CcByModels(IEnumerable<(string Path, string? Text)> files)
        {
            var o = new List<GdDict<string, object?>>();
            foreach (var (path, text) in files)
            {
                if (!path.StartsWith("res://models", StringComparison.Ordinal))
                    continue;
                GdDict<string, object?>? head = null;
                foreach (var line in Lines(text))
                {
                    if (!line.StartsWith("- ", StringComparison.Ordinal))
                    {
                        head = null;
                        if (IsCcBy(line))
                        {
                            var lm = ReLic.Match(line);
                            var um = ReUrl.Match(line);
                            string where = GdStrings.GetSlice(line, " (", 0);
                            if (where.EndsWith(":", StringComparison.Ordinal))
                                where = where.Substring(0, where.Length - 1);
                            head = new GdDict<string, object?> { ["where"] = where, ["licence"] = "CC BY " + (lm.Success ? lm.Groups[1].Value : "3.0"),
                                ["licence_url"] = um.Success ? um.Value : "" };
                        }
                    }
                    else if (head != null)
                    {
                        var m = ReItem.Match(line);
                        if (m.Success)
                            o.Add(new GdDict<string, object?> { ["title"] = m.Groups[1].Value, ["author"] = m.Groups[2].Value, ["url"] = m.Groups[3].Value,
                                ["where"] = head["where"], ["licence"] = head["licence"], ["licence_url"] = head["licence_url"] });
                    }
                }
            }
            return o;
        }
    }
}
