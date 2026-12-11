using System;

namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// Godot String methods with no exact .NET twin. All comparisons are ordinal (Godot compares code points).
    /// </summary>
    public static class GdStrings
    {
        /// <summary><c>s.get_slice(delim, i)</c>: the i-th piece, "" when there is none (mode.gd:372).</summary>
        public static string GetSlice(string s, string delim, int i)
        {
            if (delim.Length == 0) return i == 0 ? s : "";
            int start = 0;
            for (int k = 0; k < i; k++)
            {
                int at = s.IndexOf(delim, start, StringComparison.Ordinal);
                if (at < 0) return "";
                start = at + delim.Length;
            }
            int end = s.IndexOf(delim, start, StringComparison.Ordinal);
            return end < 0 ? s.Substring(start) : s.Substring(start, end - start);
        }

        /// <summary><c>s.strip_edges()</c>: removes characters with code &lt;= 32 at both ends.</summary>
        public static string StripEdges(string s)
        {
            int a = 0, b = s.Length;
            while (a < b && s[a] <= ' ') a++;
            while (b > a && s[b - 1] <= ' ') b--;
            return s.Substring(a, b - a);
        }

        /// <summary><c>s.substr(from, len = -1)</c>: never throws; out-of-range parts are clipped.</summary>
        public static string Substr(string s, int from, int len = -1)
        {
            if (from < 0) from = 0;
            if (from >= s.Length) return "";
            int n = len < 0 ? s.Length - from : Math.Min(len, s.Length - from);
            return s.Substring(from, n);
        }

        /// <summary><c>s.count(what)</c>: non-overlapping occurrences (mode.gd:368).</summary>
        public static int Count(string s, string what)
        {
            if (what.Length == 0) return 0;
            int n = 0, at = 0;
            while ((at = s.IndexOf(what, at, StringComparison.Ordinal)) >= 0) { n++; at += what.Length; }
            return n;
        }

        public static string TrimPrefix(string s, string prefix) => s.StartsWith(prefix, StringComparison.Ordinal) ? s.Substring(prefix.Length) : s;
        public static string TrimSuffix(string s, string suffix) => s.EndsWith(suffix, StringComparison.Ordinal) ? s.Substring(0, s.Length - suffix.Length) : s;
        public static bool BeginsWith(string s, string p) => s.StartsWith(p, StringComparison.Ordinal);
        public static bool EndsWith(string s, string p) => s.EndsWith(p, StringComparison.Ordinal);

        /// <summary><c>s.capitalize()</c>: Godot splits camelCase and underscores into words and title-cases each
        /// ("FIRE WARS" -> "Fire Wars", "lawn_chairs" -> "Lawn Chairs"; round_mode.gd:608). Body: card L1-00a with golden
        /// gd/strings (export capitalize() on a list of titles and ids) because Godot's word splitting has rules of its own.
        /// Port of String::capitalize and String::_separate_compound_words (core/string/ustring.cpp, Godot 4.7).</summary>
        public static string Capitalize(string s)
        {
            string aux = SeparateCompoundWords(s).Replace('_', ' ').Replace('-', ' ').Trim(GdSpace);   // (Godot 4.7: "Co-op" -> "Co Op")
            var cap = new System.Text.StringBuilder();
            bool first = true;
            foreach (string slice in aux.Split(' '))
            {
                if (slice.Length == 0) continue;
                if (!first) cap.Append(' ');
                first = false;
                cap.Append(char.ToUpperInvariant(slice[0])).Append(slice, 1, slice.Length - 1);
            }
            return cap.ToString();
        }

        // strip_edges() removes every char <= 32.
        static readonly char[] GdSpace = BuildSpace();
        static char[] BuildSpace() { var c = new char[33]; for (int i = 0; i <= 32; i++) c[i] = (char)i; return c; }

        static bool IsDigit(char c) => c >= '0' && c <= '9';

        static string SeparateCompoundWords(string s)
        {
            if (s.Length == 0) return s;
            var sb = new System.Text.StringBuilder();
            int start = 0;
            bool prevUpper = char.IsUpper(s[0]), prevLower = char.IsLower(s[0]), prevDigit = IsDigit(s[0]);
            for (int i = 1; i < s.Length; i++)
            {
                bool up = char.IsUpper(s[i]), low = char.IsLower(s[i]), dig = IsDigit(s[i]);
                bool nextLower = i + 1 < s.Length && char.IsLower(s[i + 1]);
                bool a = prevLower && up;                              // aA
                bool b = (prevUpper || prevDigit) && up && nextLower;  // AAa, 2Aa
                bool c = prevDigit && low && nextLower;                // 2aa
                bool d = (prevUpper || prevLower) && dig;              // A2, a2
                if (a || b || c || d) { sb.Append(s, start, i - start).Append(' '); start = i; }
                prevUpper = up; prevLower = low; prevDigit = dig;
            }
            sb.Append(s, start, s.Length - start);
            return sb.ToString().ToLowerInvariant();
        }
    }
}
