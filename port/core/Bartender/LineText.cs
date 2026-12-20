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

        static List<string> WordsOf(string s) => new List<string>(Normalize(s).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>One of her own recent lines said again (2026-12-20 PC take 2: line 13 was line 11 word for word, "A Swamp
        /// Juice, then." opened three lines, and a tail came back): the same words, the same first three words, or any five
        /// words in a row the same. Returns the line it copies, or null.</summary>
        public static string? CopiesOwn(string say, IEnumerable<string> own)
        {
            var a = WordsOf(say);
            if (a.Count == 0)
                return null;
            foreach (var line in own)
            {
                var b = WordsOf(line);
                if (b.Count == 0)
                    continue;
                if (string.Join(" ", a) == string.Join(" ", b))
                    return line;
                if (a.Count >= 3 && b.Count >= 3 && a[0] == b[0] && a[1] == b[1] && a[2] == b[2])
                    return line;
                var grams = new HashSet<string>();
                for (int i = 0; i + 5 <= b.Count; i++)
                    grams.Add(string.Join(" ", b.GetRange(i, 5)));
                for (int i = 0; i + 5 <= a.Count; i++)
                    if (grams.Contains(string.Join(" ", a.GetRange(i, 5))))
                        return line;
            }
            return null;
        }

        static readonly Regex TabWords = new Regex(@"\b(tabs?|owes?|owed|owing|debts?|iou)\b", RegexOptions.IgnoreCase);

        /// <summary>Talks about what they owe or have run up (her tab fixation, 2026-12-20 PC take 2: 10 of 15 lines).</summary>
        public static bool MentionsTab(string say) => TabWords.IsMatch(say);

        static Regex MoodWords(IEnumerable<string> moods)
        {
            var alts = new List<string>();
            foreach (var m in moods)
                alts.Add(Regex.Escape(m));
            alts.Add("eye[ -]?roll");
            return new Regex(@"\b(" + string.Join("|", alts) + @")\b", RegexOptions.IgnoreCase);
        }

        /// <summary>A mood label leaked into the line (2026-12-20 PC take 2: "Amused? You're still owing me..."): a mood
        /// word anywhere in it.</summary>
        public static bool NamesMood(string say, IEnumerable<string> moods) => MoodWords(moods).IsMatch(say);

        /// <summary>Drops a mood label at the start ("Amused? ...", "Sultry: ...", "(smirk) ...", "Mood: bored. ...") or in
        /// brackets anywhere; capital first letter.</summary>
        public static string StripMoodLabel(string say, IEnumerable<string> moods)
        {
            var w = MoodWords(moods).ToString();
            string s = Regex.Replace(say, @"[\(\[]\s*(mood\s*:\s*)?" + w + @"\s*[\)\]]", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"^\s*(mood\s*:\s*)?" + w + @"\s*[.?,:;\-]+\s*", "", RegexOptions.IgnoreCase).Trim();
            s = Spaces.Replace(s, " ");
            if (s == "")
                return say;
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>A regex for a normalised alias in raw text: its words in order, any non-letters between, "grandmas" also
        /// "grandma's".</summary>
        static Regex AliasRegex(string alias)
        {
            var parts = new List<string>();
            foreach (var word in alias.Split(' '))
                parts.Add(word.Length > 2 && word.EndsWith("s", StringComparison.Ordinal)
                    ? Regex.Escape(word.Substring(0, word.Length - 1)) + "['’]?s" : Regex.Escape(word));
            return new Regex(@"\b" + string.Join(@"[^A-Za-z0-9]+", parts) + @"\b", RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// Her line made to name the drink she really pours (index into BarRules.Drinks; the last try's fix when every try
        /// named another one): other menu drinks and off-menu drinks become its spoken name, and when it's still not named,
        /// "Swamp Juice." goes in front.
        /// </summary>
        public static string FixDrink(string say, int drink)
        {
            string name = SmuckoDome.Core.Casino.BarMenu.Spoken(drink);
            if (name == "")
                return say;
            var wrong = new List<string>();
            foreach (int d in SmuckoDome.Core.Casino.BarMenu.NamedIn(say))
                if (d != drink)
                    foreach (var a in SmuckoDome.Core.Casino.BarMenu.Aliases[d])
                        if (Array.IndexOf(SmuckoDome.Core.Casino.BarMenu.Choice, a) < 0)
                            wrong.Add(a);
            foreach (var a in SmuckoDome.Core.Casino.BarMenu.OffMenu)
                if (Array.IndexOf(SmuckoDome.Core.Casino.BarMenu.NotDrinkInHerMouth, a) < 0)
                    wrong.Add(a);
            wrong.Sort((x, y) => y.Length.CompareTo(x.Length));
            string s = say;
            foreach (var a in wrong)
                s = AliasRegex(a).Replace(s, name);
            if (!SmuckoDome.Core.Casino.BarMenu.NamedIn(s).Contains(drink))
                s = char.ToUpperInvariant(name[0]) + name.Substring(1) + ". " + s;
            return s;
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
