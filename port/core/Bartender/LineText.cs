using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>Text helpers for her lines: the repeat check, the clean-up pass and forgiving JSON reads (brain.py).</summary>
    public static partial class LineText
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
        /// <remarks>2026-12-20 PC take 7: "a repeat" was 5 of the 11 retries, 4 of them on refusals for chips (every one says
        /// "five chips"), and a short pour line ("Hot Sauce Shot. Try not to cry.") scores 0.60 against his own "Hot Sauce Shot,
        /// please." on the drink's name alone. Both sides are compared as <see cref="RepeatForm"/>: the facts a line has to carry
        /// (drink names, "five chips", pet names) are one short slot each, so only her own words count.</remarks>
        public static bool Repeats(string say, IEnumerable<string> seen, double threshold)
        {
            string a = RepeatForm(say);
            if (a == "")
                return false;
            foreach (var l in seen)
            {
                string b = RepeatForm(l);
                if (b != "" && Similarity(a, b) > threshold)
                    return true;
            }
            return false;
        }

        /// <summary>A line as the repeat check compares it (take 7): <see cref="Shape"/> with every drink and every number (with its
        /// "chips") as "#", and no pet names.</summary>
        public static string RepeatForm(string say)
        {
            var w = ShapeWords(say);
            var o = new List<string>();
            for (int i = 0; i < w.Count; i++)
            {
                string x = w[i];
                if (x == "n" || x == "drink")
                {
                    o.Add("#");
                    if (x == "n" && i + 1 < w.Count && (w[i + 1] == "chips" || w[i + 1] == "chip"))
                        i++;
                }
                else if (!PetWords.Contains(x))
                    o.Add(x);
            }
            return string.Join(" ", o);
        }

        static readonly HashSet<string> PetWords = new HashSet<string>
        {
            "darling", "sweetheart", "sweetie", "honey", "hun", "handsome", "babe", "baby", "sugar", "doll", "dearie", "lover",
        };

        /// <summary>Words a line needs for the facts (take 7: "five chips", "can't afford" on every refusal for chips): a phrase
        /// of only these and small words isn't a copy of herself.</summary>
        static readonly HashSet<string> FactWords = new HashSet<string>
        {
            "n", "chips", "chip", "afford", "pay", "paying", "credit", "tab", "water", "free", "board", "menu", "cut", "off", "price",
        };

        /// <summary>A tired opener (2026-12-20 PC live test: "Vinny." opened 13% of her lines, growing over a session, and
        /// "Another..." 13%; PC take 3: both insult replies opened "One more"): the customer's name first, "Another" or
        /// "One more".</summary>
        public static bool BadOpener(string say, string player)
        {
            string s = say.TrimStart();
            if (s.StartsWith("Another", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(s, @"^one\s+more\b", RegexOptions.IgnoreCase))
                return true;
            return player != "" && s.Length > player.Length && s.StartsWith(player, StringComparison.OrdinalIgnoreCase)
                && !char.IsLetterOrDigit(s[player.Length]) && s[player.Length] != '\'' && s[player.Length] != '’'
                && !(s[player.Length] == ' ' && s.Length > player.Length + 1 && char.IsLetter(s[player.Length + 1]));   // ("Vinny usually orders that": its subject; "Vinny's night?")
        }

        static List<string> WordsOf(string s) => new List<string>(Normalize(s).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>One of her own recent lines said again (2026-12-20 PC take 2: line 13 was line 11 word for word, "A Swamp
        /// Juice, then." opened three lines, and a tail came back): the same words, the same first three words, or any four
        /// words in a row the same (<see cref="SharesPhrase"/>). Returns the line it copies, or null.</summary>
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
            }
            // (2026-12-20 PC take 4: "You're welcome for the memory of your last ..." twice: any 4 words in a row with a real
            // word among them, anywhere in the line, not only at the start)
            return SharesPhrase(say, own, PhraseWords);
        }

        /// <summary>The phrase length <see cref="CopiesOwn"/> checks (her last 6 lines); the brain also checks
        /// <see cref="LongPhraseWords"/> over a longer stretch (<see cref="BartenderBrain.PhraseLinesChecked"/>).</summary>
        public const int PhraseWords = 4, LongPhraseWords = 5;

        static readonly HashSet<string> SmallWords = new HashSet<string>
        {
            "the", "a", "an", "and", "or", "but", "so", "of", "to", "in", "on", "at", "for", "with", "it", "its", "is", "was",
            "be", "are", "you", "your", "youre", "youll", "youd", "youve", "i", "im", "id", "ill", "ive", "me", "my", "we", "us",
            "he", "she", "they", "them", "that", "thats", "this", "what", "if", "do", "dont", "not", "no", "n", "drink", "have",
            "has", "had", "just", "then", "than", "too", "can", "cant", "will", "would", "could", "up", "out", "one", "all",
            "there", "here", "like", "get", "got", "as", "by", "from", "about", "into", "more", "some", "any", "now", "darling",
        };

        static List<string> ShapeWords(string s) =>
            new List<string>(Shape(s).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>One of <paramref name="lines"/> sharing <paramref name="n"/> words in a row with <paramref name="say"/>
        /// (anywhere; drinks and numbers count as one slot each, so "Hot Sauce Shot" vs "Suds" doesn't hide a copy), at least
        /// one of them a real word (not "you", "the", "drink"...), or null.</summary>
        public static string? SharesPhrase(string say, IEnumerable<string> lines, int n)
        {
            var a = ShapeWords(say);
            if (a.Count < n)
                return null;
            var mine = new HashSet<string>();
            for (int i = 0; i + n <= a.Count; i++)
            {
                bool real = false;
                for (int k = i; k < i + n; k++)
                    real |= !SmallWords.Contains(a[k]) && !FactWords.Contains(a[k]);
                if (real)
                    mine.Add(string.Join(" ", a.GetRange(i, n)));
            }
            if (mine.Count == 0)
                return null;
            foreach (var line in lines)
            {
                var b = ShapeWords(line);
                for (int i = 0; i + n <= b.Count; i++)
                    if (mine.Contains(string.Join(" ", b.GetRange(i, n))))
                        return line;
            }
            return null;
        }

        static readonly HashSet<string> Interjections = new HashSet<string>
        {
            "mm", "mmm", "mmmm", "hm", "hmm", "hmmm", "oh", "ooh", "ah", "ahh", "aah", "well", "ugh", "tsk", "huh", "ha", "hah", "heh", "oho", "aw", "aww",
        };

        static readonly HashSet<string> Connectives = new HashSet<string> { "so", "and", "but", "now", "then", "yes", "yeah", "no", "oh" };

        static string CanonInterjection(string w) =>
            w.StartsWith("mm", StringComparison.Ordinal) ? "mm" : w.StartsWith("hm", StringComparison.Ordinal) ? "hm"
            : w.StartsWith("ah", StringComparison.Ordinal) || w == "aah" ? "ah" : w.StartsWith("aw", StringComparison.Ordinal) ? "aw"
            : w == "ooh" ? "oh" : w;

        /// <summary>
        /// How a line opens (2026-12-20 PC take 4: "Mm." opened three replies in a row, "You're still ..." twice, "You're
        /// right. I'm ..." twice). A drink named first is skipped (every pour names it); a leading interjection ("Mm.", "Oh.",
        /// "Hm.") is the opener by itself; otherwise the first two words after a connective ("So you're still" = "you're
        /// still"). "" for an empty line.
        /// </summary>
        public static string OpenerOf(string say)
        {
            var w = ShapeWords(say);
            int i = 0;
            while (i < w.Count && (w[i] == "drink" || w[i] == "n"))
                i++;
            if (i < w.Count && Interjections.Contains(w[i]))
                return CanonInterjection(w[i]);
            while (i < w.Count && Connectives.Contains(w[i]))
                i++;
            if (i >= w.Count)
                return "";
            return i + 1 < w.Count ? w[i] + " " + w[i + 1] : w[i];
        }

        /// <summary>Lines back an opener may not come again (<see cref="SameOpener"/>).</summary>
        public const int OpenerWindow = 4;

        /// <summary>The recent line (of the last <see cref="OpenerWindow"/>) that opens the same way as <paramref name="say"/>, or null.</summary>
        public static string? SameOpener(string say, IReadOnlyList<string> own)
        {
            string o = OpenerOf(say);
            if (o == "")
                return null;
            for (int i = own.Count - 1; i >= 0 && i >= own.Count - OpenerWindow; i--)
                if (OpenerOf(own[i]) == o)
                    return own[i];
            return null;
        }

        static readonly Regex LeadingInterjection = new Regex(@"^\s*(m{1,2}h?m*|h+m+|oh+|o+h|ah+|aah|well|ugh|tsk|huh|ha+h?|heh|oho|aw+)\b[.,!?…\s-]*", RegexOptions.IgnoreCase);

        /// <summary>The line without its leading interjection ("Mm. You can't afford it." -> "You can't afford it."), or the
        /// line unchanged when there's none or too little would be left (under 3 words).</summary>
        public static string StripInterjection(string say)
        {
            var m = LeadingInterjection.Match(say);
            if (!m.Success || m.Length == 0)
                return say;
            string rest = say.Substring(m.Length).Trim();
            if (TooShort(rest))
                return say;
            return char.ToUpperInvariant(rest[0]) + rest.Substring(1);
        }

        static readonly Regex ConcessionStart = new Regex(
            @"^\W*(you'?re (absolutely |so |quite )?right|you are (absolutely |so |quite )?right|you'?re not wrong|you are not wrong|fair (enough|point)|guilty( as charged)?|true\b|that'?s (true|fair)|i know\b|i'?m sorry|i am sorry|sorry\b|my bad|you got me|point taken|noted\b|i admit|i'?ll (do|try) better|maybe you'?re right|perhaps you'?re right)",
            RegexOptions.IgnoreCase);

        /// <summary>
        /// A line that gives in to an insult instead of coming back at it (2026-12-20 PC take 4: "You're right. I'm lousy." /
        /// "You're right. I'm slow."): it opens agreeing or apologising ("You're right", "Fair enough", "Sorry"), or she calls
        /// herself what they called her ("I'm slow", "I am lousy").
        /// </summary>
        public static bool Concedes(string say, string heard)
        {
            string s = say.Replace('’', '\'');
            if (ConcessionStart.IsMatch(s))
                return true;
            foreach (var w in ScriptedBartender.InsultWords(heard))
                if (Regex.IsMatch(s, @"\b(i'?m|i am|i was|i've been|i have been)\s+(so\s+|really\s+|a\s+|an\s+|such\s+an?\s+|kind of\s+)?" + Regex.Escape(w) + @"\b(?=\s*([.,;:!?]|$|and\b|but\b|tonight\b|today\b))", RegexOptions.IgnoreCase))
                    return true;
            return false;
        }

        static readonly string[] NumberWords =
        {
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen",
            "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty", "thirty", "forty", "fifty", "sixty",
            "seventy", "eighty", "ninety", "hundred", "thousand",
        };

        /// <summary>A line's pattern: its words with every menu drink as "drink" and every number as "n" (2026-12-20 PC take 3:
        /// "Pacifico. Ten chips." then "Suds. Ten chips.": no words copied, the same template).</summary>
        public static string Shape(string say)
        {
            string n = SmuckoDome.Core.Casino.BarMenu.Normalize(say);
            var aliases = new List<string>();
            foreach (var row in SmuckoDome.Core.Casino.BarMenu.Aliases)
                foreach (var a in row)
                    aliases.Add(a);
            aliases.Sort((x, y) => y.Length.CompareTo(x.Length));
            foreach (var a in aliases)
                n = n.Replace(" " + a + " ", " \u0001 ");
            var words = new List<string>();
            foreach (var w in n.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (w == "\u0001")
                    words.Add("drink");
                else if (char.IsDigit(w[0]) || Array.IndexOf(NumberWords, w) >= 0)
                {
                    if (words.Count == 0 || words[words.Count - 1] != "n")
                        words.Add("n");
                }
                else if (!(w == "the" && words.Count == 0))
                    words.Add(w);
            }
            return string.Join(" ", words);
        }

        /// <summary>One of her recent lines said again as a template: the same <see cref="Shape"/> with a drink or a number in it,
        /// or the same first three pattern words when a drink or number is among them. Returns the line it echoes, or null.</summary>
        public static string? EchoesShape(string say, IEnumerable<string> own)
        {
            // (2026-12-22: two drinks in one order are one slot, or every pair would open like the last)
            static string One(string shape) => shape.Replace("drink and drink", "drink");
            string a = One(Shape(say));
            var aw = a.Split(' ');
            bool slots = Array.IndexOf(aw, "drink") >= 0 || Array.IndexOf(aw, "n") >= 0;
            if (!slots)
                return null;
            bool early = false;
            for (int i = 0; i < Math.Min(3, aw.Length); i++)
                early |= aw[i] == "drink" || aw[i] == "n";
            foreach (var line in own)
            {
                string b = One(Shape(line));
                if (a == b)
                    return line;
                var bw = b.Split(' ');
                if (early && aw.Length >= 3 && bw.Length >= 3 && aw[0] == bw[0] && aw[1] == bw[1] && aw[2] == bw[2])
                    return line;
            }
            return null;
        }

        /// <summary>The pet names she calls customers (2026-12-20 PC take 3: "sweetheart" in 3 of 18 lines, "darling" in 2).</summary>
        public static readonly string[] PetNames =
        {
            "darling", "sweetheart", "sweetie", "sweet thing", "honey", "hun", "handsome", "babe", "baby", "sugar", "doll",
            "dearie", "my dear", "lover boy", "lover",
        };

        static Regex PetRegex(string pet) => new Regex(@"\b" + Regex.Escape(pet).Replace(@"\ ", @"\s+") + @"\b", RegexOptions.IgnoreCase);

        /// <summary>The pet names in a line (longest match first: "sweet thing", not "sweet").</summary>
        public static List<string> PetsIn(string say)
        {
            var l = new List<string>();
            string s = say;
            foreach (var p in PetNames)
            {
                var re = PetRegex(p);
                if (re.IsMatch(s))
                {
                    l.Add(p);
                    s = re.Replace(s, " ");
                }
            }
            return l;
        }

        /// <summary>Her lines checked for a pet name: the same one at most once in <see cref="PetWindow"/> lines (the line itself
        /// and the 7 before it; 2026-12-20 PC take 5: "darling" 4 times in 20 lines), and at most <see cref="PetLinesMax"/> of
        /// the last <see cref="AnyPetWindow"/> carry any pet name.</summary>
        public const int PetWindow = 8, AnyPetWindow = 5, PetLinesMax = 2;

        /// <summary>The pet name she's used too lately to use again in <paramref name="say"/> (see <see cref="PetWindow"/>), or null.</summary>
        public static string? StalePet(string say, IReadOnlyList<string> own)
        {
            var mine = PetsIn(say);
            if (mine.Count == 0)
                return null;
            int any = 0;
            for (int i = Math.Max(0, own.Count - (PetWindow - 1)); i < own.Count; i++)
            {
                var theirs = PetsIn(own[i]);
                if (theirs.Count > 0 && i >= own.Count - (AnyPetWindow - 1))
                    any++;
                foreach (var p in mine)
                    if (theirs.Contains(p))
                        return p;
            }
            return any >= PetLinesMax ? mine[0] : null;
        }

        /// <summary>The line without that pet name (", darling." / "darling, " / " darling"), cleaned up.</summary>
        public static string StripPet(string say, string pet)
        {
            string w = Regex.Escape(pet).Replace(@"\ ", @"\s+");
            // (take 8: "You're not seeing me—darling—you're..." left both dashes, spoken as ", ,": dashes are commas first)
            string s = Regex.Replace(Punct(say), @"\s*,\s*" + w + @"\b(?=\s*[.?!,;:]|\s*$)", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"^\s*" + w + @"\s*[,.]\s*", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"([.?]\s+)" + w + @"\s*,\s*", "$1", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @",\s*" + w + @"\s*,", ",", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\b" + w + @"\b", "", RegexOptions.IgnoreCase);
            s = Punct(s).TrimStart(',', ' ');
            if (s == "")
                return say;
            s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            s = Regex.Replace(s, @"([.?]\s+)([a-z])", m => m.Groups[1].Value + char.ToUpperInvariant(m.Groups[2].Value[0]));
            return s;
        }

        /// <summary>The words in a line.</summary>
        public static int WordCount(string say) => WordsOf(say).Count;

        /// <summary>Too short to be a line of hers (2026-12-20 PC take 3: a bare "Water"): fewer than 3 words.</summary>
        public static bool TooShort(string say) => WordCount(say) < 3;

        static readonly Regex EchoQuestion = new Regex(@"^\s*(are|were|is|was|do|does|did|have|has|can|will|would|am|should|could)\s+(we|they|he|she|it|you|i)\s*\?", RegexOptions.IgnoreCase);

        /// <summary>
        /// A line that doesn't answer what they said (2026-12-20 PC take 3: to "You're kind of amazing." she opened "Are we?"):
        /// it opens with a bare echo question ("Are we?", "Is it?") whose pronoun doesn't match theirs (you -> I, I -> you,
        /// we -> we, it -> it/that/this, they -> they).
        /// </summary>
        public static bool NotAReply(string say, string heard)
        {
            var m = EchoQuestion.Match(say);
            if (!m.Success)
                return false;
            var h = " " + string.Join(" ", WordsOf(heard.Replace("'", " "))) + " ";
            bool Has(params string[] ws)
            {
                foreach (var w in ws)
                    if (h.Contains(" " + w + " "))
                        return true;
                return false;
            }
            switch (m.Groups[2].Value.ToLowerInvariant())
            {
                case "we": return !Has("we", "us", "our", "let");
                case "they": return !Has("they", "them", "their", "people", "everyone");
                case "i": return !Has("you", "your", "yours", "youre");
                case "you": return !Has("i", "im", "me", "my", "ive", "mine");
                case "he": return !Has("he", "him", "his", "guy", "man", "dealer");
                case "she": return !Has("she", "her", "girl", "woman", "lady", "dealer");
                default: return !Has("it", "its", "that", "thats", "this");
            }
        }

        static readonly Regex DrinkOffer = new Regex(@"\b(one more|another (one|round|drink)|pour you|get you|a drink|drink\?|top you up|refill)\b", RegexOptions.IgnoreCase);

        /// <summary>Offers them a drink ("One more?", "I'll pour you...", a menu drink named): no answer to an insult (2026-12-20
        /// PC take 3: both insult replies offered another round).</summary>
        public static bool OffersDrink(string say) =>
            DrinkOffer.IsMatch(say) || SmuckoDome.Core.Casino.BarMenu.NamedIn(say).Count > 0;

        static readonly Regex BoardWords = new Regex(@"\b(board|chalkboard|chalk)\b", RegexOptions.IgnoreCase);

        /// <summary>Points them at the chalk board behind her, where the menu is.</summary>
        public static bool PointsAtBoard(string say) => BoardWords.IsMatch(say);

        /// <summary>Her line made to point at the board (the last try's fix): its first sentence, then "It's on the board behind
        /// me." when it doesn't already.</summary>
        public static string FixBoard(string say)
        {
            if (PointsAtBoard(say))
                return say;
            var first = SentenceSplit.Split(say.Trim())[0].Trim();
            if (first == "")
                return "It's on the board behind me, darling. Pick from that.";
            if (!first.EndsWith(".", StringComparison.Ordinal) && !first.EndsWith("?", StringComparison.Ordinal))
                first += ".";
            return first + " If it isn't on the board behind me, I don't pour it.";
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
        /// "Swamp Juice." goes in front. With a second drink in the order (<paramref name="also"/>), both are named; <paramref name="waits"/> may be.
        /// </summary>
        public static string FixDrink(string say, int drink, int also = -1, int waits = -1)
        {
            string name = SmuckoDome.Core.Casino.BarMenu.Spoken(drink);
            if (name == "")
                return say;
            var wrong = new List<string>();
            foreach (int d in SmuckoDome.Core.Casino.BarMenu.NamedIn(say))
                if (d != drink && d != also && d != waits)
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
            var named = SmuckoDome.Core.Casino.BarMenu.NamedIn(s);
            string front = named.Contains(drink) ? "" : name;
            if (also >= 0 && !named.Contains(also))
                front = front == "" ? "And " + SmuckoDome.Core.Casino.BarMenu.Spoken(also) : front + " and " + SmuckoDome.Core.Casino.BarMenu.Spoken(also);
            if (front.StartsWith("And ", StringComparison.Ordinal))
                s += " " + front + ".";
            else if (front != "")
                s = char.ToUpperInvariant(front[0]) + front.Substring(1) + ". " + s;
            return s;
        }

        /// <summary>Drops a leading "Name." / "Name," (the last try's line keeps the rest; capital first letter).</summary>
        public static string StripName(string say, string player)
        {
            string s = say.TrimStart();
            if (player == "" || !s.StartsWith(player, StringComparison.OrdinalIgnoreCase) || s.Length <= player.Length || char.IsLetterOrDigit(s[player.Length])
                || s[player.Length] == '\'' || s[player.Length] == '’'
                || (s[player.Length] == ' ' && s.Length > player.Length + 1 && char.IsLetter(s[player.Length + 1])))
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
            s = Regex.Replace(s, @"(?<=[A-Za-z,] )\*([\w']+)\*", "$1");   // ("you mean *my* shot": a word leaned on, not a stage direction)
            s = StageDirections.Replace(s, "");
            // (2026-12-22: "It was just... a mirror." was split at the dots and lost its end)
            s = Regex.Replace(s, @"\b(so|very|too|such|just|a|an|the|your|my|how)\s*(?:…|\.{2,})\s*(?=[a-z])", "$1 ", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s*(?:…|\.{2,})\s*(?=[a-z])", ", ");
            s = Regex.Replace(s, @"\s*(?:…|\.{2,})", ".");
            s = Punct(s.Replace("!", ".").Replace("..", ".").Replace("’", "'"));
            s = Opener.Replace(s, "");
            s = Regex.Replace(s, @"(?<=[.?])\s*[”""]?\s*,\s*$", "");   // (a bit of JSON after the last stop: 'worth making?”,')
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
