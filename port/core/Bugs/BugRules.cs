using System;
using System.Collections.Generic;
using System.Text;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bugs
{
    /// <summary>
    /// scripts/bugs.gd's pure parts: the categories (the same list on every peer), the server's checks on a report and
    /// on an unstuck, the text / value cleaning, and the one-JSON-line form a report is written in. Reports go to a
    /// local file (or the room manager on loopback); nothing goes to any outside service.
    /// </summary>
    public static class BugRules
    {
        public const int MaxText = 2000;
        public const int MaxRpcBytes = 19500;     // (what a client may send: the whole report as JSON bytes. FishNet sends nothing over 20 KB, and says so only in the sender's own log)
        public const int MaxLineBytes = 32000;    // (one written line, most: fits one loopback UDP packet to the manager)
        public const double ReportGap = 30.0;
        public const double UnstuckGap = 20.0;
        public const int MaxPerPeer = 30;
        public const int LogLines = 30;
        public const string AutoCat = "Stuck (auto)";
        public static readonly string[] Fixed = { "The yard", "Casino (general)", "Controls / Camera", "Physics / Grabbing / Throwing", "Voice / Chat",
            "UI / Menus", "Performance / Lag", "Other" };
        /// <summary>casino.gd:25-47 TABLES' names, in order.</summary>
        public static readonly string[] CasinoTables = { "Bar", "Slots", "Roulette", "Cage", "Cashier", "Craps", "Spin", "Derby", "Pachinko", "PegDrop",
            "Blackjack", "Poker", "Stage", "HiLo", "Balloon", "Keno", "Climb", "Cross", "Pinball", "Cigars", "Lounge" };

        /// <summary>bugs.gd:83-89 _pretty: a space before each capital that follows a non-capital ("PegDrop" -&gt; "Peg Drop").</summary>
        public static string Pretty(string s)
        {
            var o = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i], p = i > 0 ? s[i - 1] : ' ';
                if (i > 0 && char.ToUpperInvariant(c) == c && char.ToLowerInvariant(c) != c && char.ToLowerInvariant(p) == p)
                    o.Append(' ');
                o.Append(c);
            }
            return o.ToString();
        }

        /// <summary>bugs.gd:121-126 game_label: "Game: " + the name (an all-caps name capitalized); "Other" for an unknown id.</summary>
        public static string GameLabel(string id, IReadOnlyDictionary<string, string> names)
        {
            if (!names.TryGetValue(id, out var nm))
                return "Other";
            return "Game: " + (nm == nm.ToUpperInvariant() ? GdStrings.Capitalize(nm) : nm);
        }

        /// <summary>bugs.gd:107-118 categories: the yard, the casino, each table, each game (by name), then the fixed rest.</summary>
        public static List<string> Categories(IReadOnlyDictionary<string, string> names)
        {
            var o = new List<string> { "The yard", "Casino (general)" };
            foreach (var t in CasinoTables)
                o.Add("Casino: " + Pretty(t));
            var ids = new List<string>(names.Keys);
            ids.Sort((a, b) => string.CompareOrdinal(names[a], names[b]));
            foreach (var id in ids)
                o.Add(GameLabel(id, names));
            for (int i = 2; i < Fixed.Length; i++)
                o.Add(Fixed[i]);
            return o;
        }

        /// <summary>bugs.gd:129-130 valid_category ("Lobby": clients from before 2026-12-05).</summary>
        public static bool ValidCategory(string c, IReadOnlyDictionary<string, string> names) =>
            c == AutoCat || c == "Lobby" || Categories(names).Contains(c);

        static bool Kept(int c) =>
            c == 10 || c == 9 || (c >= 32 && c != 127 && !(c >= 0x200B && c <= 0x200F) && !(c >= 0x202A && c <= 0x202E) && !(c >= 0x2066 && c <= 0x2069));

        /// <summary>bugs.gd:332-338 clean_text: control characters and bidi tricks out, edges stripped, capped (code points).</summary>
        public static string CleanText(string s, int cap)
        {
            var cps = new List<int>();
            for (int i = 0; i < s.Length && cps.Count < cap * 2; i += char.IsSurrogatePair(s, i) ? 2 : 1)
                cps.Add(char.ConvertToUtf32(s, i));
            var o = new StringBuilder();
            foreach (var c in cps)
                if (Kept(c))
                    o.Append(char.ConvertFromUtf32(c));
            string t = GdStrings.StripEdges(o.ToString());
            var b = new StringBuilder();
            int n = 0;
            for (int i = 0; i < t.Length && n < cap; i += char.IsSurrogatePair(t, i) ? 2 : 1, n++)
                b.Append(char.ConvertFromUtf32(char.ConvertToUtf32(t, i)));
            return b.ToString();
        }

        /// <summary>bugs.gd:343-364 clean_value: JSON-safe and small (strings 400, keys 40, at most 3 levels, 40 per level).</summary>
        public static object? CleanValue(object? v, int depth)
        {
            switch (v)
            {
                case null: return null;
                case bool _: return v;
                case long _: return v;
                case int i: return (long)i;
                case double d: return double.IsFinite(d) ? d : 0.0;
                case float f: return float.IsFinite(f) ? (double)f : 0.0;
                case string s: return CleanText(s, 400);
            }
            if (depth >= 3)
                return null;
            if (v is GdDict<string, object?> dict)
            {
                var o = new GdDict<string, object?>();
                int k = 0;
                foreach (var key in dict.Keys())
                {
                    if (k++ >= 40) break;
                    o[CleanText(key, 40)] = CleanValue(dict[key], depth + 1);
                }
                return o;
            }
            if (v is System.Collections.IList list)
            {
                var a = new List<object?>();
                for (int i = 0; i < list.Count && i < 40; i++)
                    a.Add(CleanValue(list[i], depth + 1));
                return a;
            }
            return null;
        }

        /// <summary>bugs.gd:431-444 to_line: one JSON line under MaxLineBytes (the logs get halved first; after four cuts
        /// the client part is only {"trimmed", "where"}).</summary>
        public static string ToLine(GdDict<string, object?> rep)
        {
            string line = GdJson.Stringify(rep);
            int cut = 0;
            while (Encoding.UTF8.GetByteCount(line) > MaxLineBytes && cut < 6)
            {
                cut += 1;
                foreach (var holder in new[] { rep, rep.Get("client", null) as GdDict<string, object?> })
                {
                    if (holder == null) continue;
                    foreach (var k in new[] { "server_log", "log" })
                        if (holder.Get(k, null) is List<object?> a)
                            holder[k] = a.GetRange(a.Count / 2, a.Count - a.Count / 2);
                }
                if (cut >= 4 && rep.Get("client", null) is GdDict<string, object?> c)
                    rep["client"] = new GdDict<string, object?> { ["trimmed"] = true, ["where"] = c.Get("where", "") };
                line = GdJson.Stringify(rep);
            }
            return line;
        }

        /// <summary>The client's own situation as JSON for a report, short enough to be sent: at most MaxRpcBytes with the category and the text. Too long,
        /// and the oldest half of its log and errors goes, again and again; the text the player typed is never touched.</summary>
        public static string FitContext(GdDict<string, object?> ctx, string cat = "", string text = "")
        {
            int room = MaxRpcBytes - Encoding.UTF8.GetByteCount(cat) - Encoding.UTF8.GetByteCount(text);
            string s = GdJson.Stringify(ctx);
            if (Encoding.UTF8.GetByteCount(s) <= room)
                return s;
            var c = new GdDict<string, object?>(ctx);   // (the caller keeps theirs whole)
            for (int cut = 0; cut < 8; cut++)
            {
                foreach (var k in new[] { "log", "errors" })
                    if (c.Get(k, null) is List<object?> a)
                        c[k] = a.GetRange((a.Count + 1) / 2, a.Count / 2);
                s = GdJson.Stringify(c);
                if (Encoding.UTF8.GetByteCount(s) <= room)
                    return s;
            }
            return GdJson.Stringify(new GdDict<string, object?> { ["trimmed"] = true });
        }

        /// <summary>bugs.gd:298-323 the server's checks on a report (in order): ("", "") = take it, else (why, the
        /// player's message). sinceLast: seconds since this peer's last report (null = none).</summary>
        public static (string Why, string Msg) Check(bool known, bool wellFormed, int bytes, string cat, bool catValid, double? sinceLast, int count)
        {
            if (!known)
                return ("unknown", "");
            if (!wellFormed)
                return ("malformed", "That report didn't make sense to the server.");
            if (bytes > MaxRpcBytes)
                return ("too_big", "That report is too big.");
            if (cat == AutoCat || !catValid)
                return ("bad_category", "Pick a category for the report.");
            if (sinceLast is double s && s < ReportGap)
                return ("rate", GdFormat.F("One report every %d s, please (%d s to go).", (long)ReportGap, (long)Math.Ceiling(ReportGap - s)));
            if (count >= MaxPerPeer)
                return ("too_many", "That's a lot of reports! Thanks, the server has enough for now.");
            return ("", "");
        }

        /// <summary>bugs.gd:516-526 unstuck_refusal: "" or why not (shown to the player). sinceLast: seconds since this
        /// peer's last unstuck (null = none); modeWhy: the mode's unstuck_allowed.</summary>
        public static string UnstuckRefusal(bool hasBody, double? sinceLast, bool results, Func<string> modeWhy)
        {
            if (!hasBody)
                return "You don't have a body right now.";
            if (sinceLast is double s && s < UnstuckGap)
                return GdFormat.F("Unstuck is cooling down: %d s.", (long)Math.Ceiling(UnstuckGap - s));
            if (results)
                return "The game is over: you'll be back in the yard in a moment.";
            return modeWhy();
        }

        /// <summary>bugs.gd:164-165 _v: a position as [x, y, z] snapped to 0.01.</summary>
        public static List<object?> V(double x, double y, double z) =>
            new List<object?> { GdMath.Snapped(x, 0.01), GdMath.Snapped(y, 0.01), GdMath.Snapped(z, 0.01) };
    }
}
