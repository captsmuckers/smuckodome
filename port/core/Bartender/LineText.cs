using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>Text helpers for her lines: the repeat check, the clean-up pass and forgiving JSON reads (brain.py).</summary>
    public static class LineText
    {
        /// <summary>brain.py _parroted's normaliser: lower case, curly apostrophe to straight, only a-z and spaces kept.</summary>
        public static string Normalize(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s.ToLowerInvariant().Replace('’', '\''))
                if ((ch >= 'a' && ch <= 'z') || ch == ' ')
                    sb.Append(ch);
            return sb.ToString();
        }

        /// <summary>Python difflib.SequenceMatcher(None, a, b).ratio(): 2*M/T over the matching blocks, including
        /// difflib's "autojunk" rule (for b of 200+ characters, characters in more than 1% of b are not used as anchors).</summary>
        public static double Similarity(string a, string b)
        {
            int la = a.Length, lb = b.Length;
            if (la + lb == 0)
                return 1.0;
            var b2j = new Dictionary<char, List<int>>();
            for (int j = 0; j < lb; j++)
            {
                if (!b2j.TryGetValue(b[j], out var l))
                    b2j[b[j]] = l = new List<int>();
                l.Add(j);
            }
            if (lb >= 200)
            {
                int ntest = lb / 100 + 1;
                var popular = new List<char>();
                foreach (var kv in b2j)
                    if (kv.Value.Count > ntest)
                        popular.Add(kv.Key);
                foreach (var c in popular)
                    b2j.Remove(c);
            }
            int matched = 0;
            var queue = new Stack<(int, int, int, int)>();
            queue.Push((0, la, 0, lb));
            while (queue.Count > 0)
            {
                var (alo, ahi, blo, bhi) = queue.Pop();
                int besti = alo, bestj = blo, bestsize = 0;
                var j2len = new Dictionary<int, int>();
                for (int i = alo; i < ahi; i++)
                {
                    var newj2len = new Dictionary<int, int>();
                    if (b2j.TryGetValue(a[i], out var js))
                    {
                        foreach (int j in js)
                        {
                            if (j < blo)
                                continue;
                            if (j >= bhi)
                                break;
                            int k = (j2len.TryGetValue(j - 1, out int prev) ? prev : 0) + 1;
                            newj2len[j] = k;
                            if (k > bestsize)
                            {
                                besti = i - k + 1;
                                bestj = j - k + 1;
                                bestsize = k;
                            }
                        }
                    }
                    j2len = newj2len;
                }
                if (bestsize == 0)
                    continue;
                matched += bestsize;
                if (alo < besti && blo < bestj)
                    queue.Push((alo, besti, blo, bestj));
                if (besti + bestsize < ahi && bestj + bestsize < bhi)
                    queue.Push((besti + bestsize, ahi, bestj + bestsize, bhi));
            }
            return 2.0 * matched / (la + lb);
        }

        /// <summary>The repeat check: true when <paramref name="say"/> is too close (ratio above
        /// <paramref name="threshold"/>) to any of <paramref name="seen"/> (her example lines and her recent lines).</summary>
        public static bool Repeats(string say, IEnumerable<string> seen, double threshold)
        {
            string a = Normalize(say);
            foreach (var l in seen)
                if (Similarity(a, Normalize(l)) > threshold)
                    return true;
            return false;
        }

        /// <summary>A tired opener (2026-12-20 PC live test: "Vinny." opened 13% of her lines, growing over a session, and
        /// "Another..." 13%): the customer's name first, or "Another".</summary>
        public static bool BadOpener(string say, string player)
        {
            string s = say.TrimStart();
            if (s.StartsWith("Another", StringComparison.OrdinalIgnoreCase))
                return true;
            return player != "" && s.Length > player.Length && s.StartsWith(player, StringComparison.OrdinalIgnoreCase)
                && !char.IsLetterOrDigit(s[player.Length]);
        }

        /// <summary>Drops a leading "Name." / "Name," (the last try's line keeps the rest; capital first letter).</summary>
        public static string StripName(string say, string player)
        {
            string s = say.TrimStart();
            if (player == "" || !s.StartsWith(player, StringComparison.OrdinalIgnoreCase) || s.Length <= player.Length || char.IsLetterOrDigit(s[player.Length]))
                return say;
            string rest = s.Substring(player.Length).TrimStart('.', ',', '?', ';', ':', ' ');
            if (rest == "")
                return say;
            return char.ToUpperInvariant(rest[0]) + rest.Substring(1);
        }

        static readonly Regex StageDirections = new Regex(@"\*[^*]*\*");
        static readonly Regex Opener = new Regex(@"^(Ah|Oh),? ");
        static readonly Regex SentenceSplit = new Regex(@"(?<=[.?])\s+");
        static readonly Regex Spaces = new Regex(@"\s+");

        /// <summary>brain.py _clean: drop *stage directions*, no exclamation marks, no "Ah,"/"Oh," opener, capital first
        /// letter, at most two sentences and <paramref name="maxWords"/> words (a first sentence that is already too
        /// long is cut at the limit).</summary>
        public static string Clean(string s, int maxWords = 30)
        {
            s = StageDirections.Replace(s, "");
            s = s.Replace("!", ".").Replace("..", ".").Replace("—", ", ").Replace("’", "'").Trim();
            s = Opener.Replace(s, "");
            if (s.Length > 0)
                s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            var parts = SentenceSplit.Split(s);
            var keep = new List<string> { parts[0] };
            for (int i = 1; i < parts.Length; i++)
            {
                var trial = new List<string>(keep) { parts[i] };
                if (keep.Count >= 2 || Words(string.Join(" ", trial)) > maxWords)
                    break;
                keep.Add(parts[i]);
            }
            s = Spaces.Replace(string.Join(" ", keep), " ").Trim();
            var words = s.Split(' ');
            if (words.Length > maxWords)
                s = string.Join(" ", words, 0, maxWords).TrimEnd(',', ';', ':') + ".";
            return s;
        }

        static int Words(string s) => s.Split(new[] { ' ', '\t', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;

        /// <summary>brain.py _safe_json: the object in <paramref name="text"/>, or the first {...} span in it, else empty.</summary>
        public static GdDict<string, object?> SafeJson(string text)
        {
            if (GdJson.Parse(text) is GdDict<string, object?> d)
                return d;
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            if (a >= 0 && b > a && GdJson.Parse(text.Substring(a, b - a + 1)) is GdDict<string, object?> d2)
                return d2;
            return new GdDict<string, object?>();
        }
    }
}
