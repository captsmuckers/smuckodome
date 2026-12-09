using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Audio
{
    /// <summary>One line of audio/music.txt (scripts/music.gd:68-88 manifest rows).</summary>
    public sealed class MusicTrack
    {
        public string File = "";
        public List<string> Sets = new List<string>();
        public string Title = "";
        public string Author = "";
        public string Url = "";
        public string Licence = "";
        public string LicenceUrl = "";
    }

    /// <summary>
    /// scripts/music.gd: which music plays where (pure logic). The manifest text and a mode's META facts are passed in
    /// (Core never reads files or the registry itself). Card L1-33.
    /// </summary>
    public static class MusicPlan
    {
        /// <summary>music.gd:19 SETS.</summary>
        public static readonly string[] Sets = { "menu", "lobby", "casino", "party", "racing", "tense", "sporty", "sneaky", "results" };
        public const string Dir = "res://audio/music";           // :20
        public const string Manifest = "res://audio/music.txt";  // :21
        /// <summary>:22 ALIAS: old names callers may still use.</summary>
        public static readonly GdDict<string, string> Alias = new GdDict<string, string> { ["round"] = "party" };
        /// <summary>:24 BUILTIN: built-in modes with no manifest line of their own.</summary>
        public static readonly GdDict<string, string> Builtin = new GdDict<string, string>
        {
            ["lobby"] = "lobby", ["lab"] = "party", ["hottub"] = "racing", ["kart"] = "racing", ["derby"] = "racing", ["bombs"] = "tense",
        };
        /// <summary>:25 TYPE_SET.</summary>
        public static readonly GdDict<string, string> TypeSet = new GdDict<string, string>
        {
            ["Teams"] = "sporty", ["Free-for-all"] = "party", ["Co-op"] = "party", ["1 vs All"] = "party", ["Crews"] = "party",
        };
        public const double LoopLen = 45.0;   // :27
        public const double LoopPlay = 80.0;  // :28
        /// <summary>:31 RANDOM_START.</summary>
        public static readonly string[] RandomStart = { "lawn_chairs" };
        /// <summary>:33 GAP: quiet between two tracks, per set (s).</summary>
        public static readonly GdDict<string, double> Gap = new GdDict<string, double> { ["lobby"] = 4.0, ["casino"] = 2.5, ["menu"] = 0.0 };
        public const double Fade = 2.0;       // :34

        /// <summary>
        /// music.gd:39-53 set_for(id, mode). ownMusic = the mode's own `music` var (null = no mode / no such var).
        /// manifest = ParseManifest of audio/music.txt. metaMusic = str(META.music) or null when META has no "music"
        /// key; metaLong = bool(META.get("long", false)); metaType = str(META.get("type", "")). Unknown ids pass
        /// metaMusic null, metaLong false, metaType "".
        /// </summary>
        public static string SetFor(string id, string? ownMusic, IReadOnlyList<MusicTrack> manifest, string? metaMusic, bool metaLong, string metaType)
        {
            if (ownMusic != null && ownMusic != "")
                return Canon(ownMusic);
            if (Tracks(id, manifest).Count > 0)
                return id;
            if (Builtin.Has(id))
                return Builtin[id];
            if (metaMusic != null && metaMusic != "")
                return Canon(metaMusic);
            if (metaLong)
                return "tense";
            return TypeSet.Get(metaType, "party");
        }

        /// <summary>music.gd:56-57 canon.</summary>
        public static string Canon(string s) => Alias.Get(s, s);

        /// <summary>music.gd:61-62 valid_set. registryIds = Registry.ids() (the add-on games).</summary>
        public static bool ValidSet(string s, IReadOnlyList<string> builtinIds, IReadOnlyList<string> registryIds)
        {
            return Array.IndexOf(Sets, s) >= 0 || Contains(builtinIds, s) || Contains(registryIds, s);
        }

        static bool Contains(IReadOnlyList<string> list, string s)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == s)
                    return true;
            return false;
        }

        /// <summary>
        /// music.gd:69-89 manifest(), parsing the given file text (null = the file does not exist: empty list).
        /// No cache here: the caller keeps the result. Short lines are skipped (GDScript also push_warning's them).
        /// </summary>
        public static List<MusicTrack> ParseManifest(string? text)
        {
            var rows = new List<MusicTrack>();
            if (text == null)
                return rows;
            foreach (var l in text.Split('\n'))
            {
                string line = GdStrings.StripEdges(l);
                if (line == "" || line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                var f = line.Split('|');
                if (f.Length < 7)
                    continue;
                var sets = new List<string>();
                foreach (var s in f[1].Split(','))
                {
                    if (GdStrings.StripEdges(s) != "")
                        sets.Add(Canon(GdStrings.StripEdges(s)));
                }
                rows.Add(new MusicTrack
                {
                    File = GdStrings.StripEdges(f[0]), Sets = sets, Title = GdStrings.StripEdges(f[2]),
                    Author = GdStrings.StripEdges(f[3]), Url = GdStrings.StripEdges(f[4]), Licence = GdStrings.StripEdges(f[5]),
                    LicenceUrl = GdStrings.StripEdges(f[6]),
                });
            }
            return rows;
        }

        /// <summary>music.gd:93-99 tracks: res:// paths of a set's tracks (DIR.path_join(file)).</summary>
        public static List<string> Tracks(string s, IReadOnlyList<MusicTrack> manifest)
        {
            s = Canon(s);
            var output = new List<string>();
            foreach (var r in manifest)
            {
                if (r.Sets.Contains(s))
                    output.Add(PathJoin(Dir, r.File));
            }
            return output;
        }

        // Godot String.path_join: adds "/" unless the base is empty or already ends with "/".
        static string PathJoin(string a, string b)
        {
            if (a == "") return b;
            return a.EndsWith("/", StringComparison.Ordinal) ? a + b : a + "/" + b;
        }

        /// <summary>music.gd:103-104 place.</summary>
        public static string Place(bool inCasino) => inCasino ? "casino" : "lobby";

        /// <summary>music.gd:109-120 shuffle: Fisher-Yates with rng.randi_range(0, k), then swap `last` away from the front.</summary>
        public static List<int> Shuffle(int n, int last, GodotRng rng)
        {
            var order = new List<int>();
            for (int i = 0; i < n; i++)
                order.Add(i);
            for (int k = n - 1; k > 0; k--)
            {
                int j = rng.RandiRange(0, k);
                int tmp = order[k];
                order[k] = order[j];
                order[j] = tmp;
            }
            if (n > 1 && order[0] == last)
            {
                int j = rng.RandiRange(1, n - 1);
                order[0] = order[j];
                order[j] = last;
            }
            return order;
        }

        /// <summary>music.gd:124-129 play_time.</summary>
        public static double PlayTime(double length)
        {
            if (length <= 0.0)
                return LoopPlay;
            if (length < LoopLen)
                return Math.Ceiling(LoopPlay / length) * length;
            return length;
        }
    }
}
