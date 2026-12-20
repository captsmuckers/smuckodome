using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// What she really knows about a customer tonight (the brain builds it from its history before each line): what the
    /// history-claim check (<see cref="LineText.HistoryClaim"/>) holds her lines to. 2026-12-20 PC take 5: 6 of 20 lines
    /// invented a past ("You always ask for the same thing" on his first order, "You said that last week too", "just like
    /// last time" on his first Hot Sauce Shot, "You're already three hours overdue").
    /// </summary>
    public sealed record TonightFacts
    {
        /// <summary>Earlier exchanges with them tonight (0: this is the first thing they've said).</summary>
        public int Turns { get; init; }
        /// <summary>Their earlier words, oldest first.</summary>
        public List<string> Heard { get; init; } = new List<string>();
        /// <summary>Their words now.</summary>
        public string Now { get; init; } = "";
        /// <summary>The drink of each earlier order (served or refused; BarRules.Drinks index), oldest first.</summary>
        public List<int> Asked { get; init; } = new List<int>();
        /// <summary>Why earlier orders were refused ("chips", "credit"...).</summary>
        public List<string> Refusals { get; init; } = new List<string>();
        /// <summary>This exchange's drink (-1 none) and refusal ("" none).</summary>
        public int Drink { get; init; } = -1;
        public string Refusal { get; init; } = "";
        /// <summary>They said goodbye earlier tonight (so "back again" can be true).</summary>
        public bool LeftBefore { get; init; }

        /// <summary>This exchange's drink was ordered earlier tonight.</summary>
        public bool DrinkBefore => Drink >= 0 && Asked.Contains(Drink);

        /// <summary>Some drink has been ordered more than once tonight (counting this one).</summary>
        public bool AnyRepeat
        {
            get
            {
                if (DrinkBefore)
                    return true;
                var seen = new HashSet<int>();
                foreach (int d in Asked)
                    if (!seen.Add(d))
                        return true;
                return false;
            }
        }
    }

    public static partial class LineText
    {
        const RegexOptions I = RegexOptions.IgnoreCase;

        // ------------------------------------------------------------------ history claims (take 5)

        /// <summary>A past she can't know: before tonight, or no time at all ("three hours overdue").</summary>
        static readonly Regex Invented = new Regex(
            @"\b((last|the other|this past) (night|week|weekend|month|year|visit|summer|winter|christmas)|yesterday|before tonight|remember when|like old times"
            + @"|(nights?|days?|weeks?|months?|years?|hours?) (ago|overdue|late)|overdue)\b", I);
        /// <summary>"last time": true only when this drink was ordered earlier tonight.</summary>
        static readonly Regex LastTime = new Regex(@"\b(last time|the last one|the time before|like before|as before|same as before)\b", I);
        /// <summary>A quote of theirs: true only when what follows is in their words tonight.</summary>
        static readonly Regex Quote = new Regex(@"\byou (said|told me|promised|swore|claimed|called me|begged( me)?|bragged|boasted)\b", I);
        /// <summary>A habit of theirs: true only when a drink has been ordered twice tonight.</summary>
        static readonly Regex Habit = new Regex(
            @"\b(you(?:'ve|'re| are| have)? (?:always|never|usually)|always the same|as always|like always|same as always|every (?:single )?time|each time|as usual|your usual|the usual|same old)\b", I);
        static readonly Regex Twice = new Regex(@"\b(twice|second time|third time|(?:two|three|four) times)\b", I);
        static readonly Regex AgainWord = new Regex(@"\b(back again|once again|again)\b", I);
        /// <summary>"you're still ...": a state that has lasted (the words after it are checked).</summary>
        static readonly Regex StillClaim = new Regex(@"\b(?:you|you're|you are|you've|you have|who|he|he's|he is)\s+still\b((?:[^\w.?]+[\w']+){0,4})", I);

        static readonly HashSet<string> StateWords = new HashSet<string>
        {
            "here", "there", "standing", "sitting", "talking", "drinking", "awake", "waiting", "around", "alive", "going", "breathing",
            "at", "on", "upright", "conscious", "sober", "thirsty",
        };
        static readonly HashSet<string> BrokeWords = new HashSet<string>
        {
            "broke", "short", "poor", "afford", "chips", "skint", "empty", "nothing", "penniless", "counting",
        };
        static readonly HashSet<string> ClaimSmall = new HashSet<string>
        {
            "said", "told", "promised", "swore", "never", "again", "always", "still", "last", "ever", "even", "once", "very", "really",
            "how", "why", "who", "when", "where", "which", "were", "been", "being", "thing", "things", "want", "make", "about", "something",
            "anything", "nothing", "everything", "much", "many", "only", "too", "also", "way", "his", "her", "him", "would", "should",
        };

        static string Stem(string w) =>
            w.Length > 4 && w.EndsWith("ing", StringComparison.Ordinal) ? w.Substring(0, w.Length - 3)
            : w.Length > 3 && w.EndsWith("ed", StringComparison.Ordinal) ? w.Substring(0, w.Length - 2)
            : w.Length > 3 && w.EndsWith("s", StringComparison.Ordinal) ? w.Substring(0, w.Length - 1) : w;

        static HashSet<string> DrinkWords()
        {
            var s = new HashSet<string>();
            foreach (var row in SmuckoDome.Core.Casino.BarMenu.Aliases)
                foreach (var a in row)
                    foreach (var w in a.Split(' '))
                        s.Add(w);
            return s;
        }

        static readonly HashSet<string> DrinkWordSet = DrinkWords();

        /// <summary>The real words in a stretch of her line: no small words, no drink words, 3+ letters.</summary>
        static List<string> ContentWords(string fragment)
        {
            var l = new List<string>();
            foreach (var w in WordsOf(fragment))
                if (w.Length >= 3 && !SmallWords.Contains(w) && !ClaimSmall.Contains(w) && !DrinkWordSet.Contains(w))
                    l.Add(w);
            return l;
        }

        static HashSet<string> HisWords(TonightFacts f)
        {
            var s = new HashSet<string>();
            foreach (var line in f.Heard)
                foreach (var w in WordsOf(line))
                    s.Add(Stem(w));
            foreach (var w in WordsOf(f.Now))
                s.Add(Stem(w));
            return s;
        }

        static bool InHisWords(IEnumerable<string> words, TonightFacts f)
        {
            var his = HisWords(f);
            foreach (var w in words)
                if (his.Contains(Stem(w)))
                    return true;
            return false;
        }

        /// <summary>The rest of the sentence after <paramref name="at"/>, at most <paramref name="words"/> words.</summary>
        static string After(string say, int at, int words)
        {
            int end = say.IndexOfAny(new[] { '.', '?', ';' }, at);
            string rest = end < 0 ? say.Substring(at) : say.Substring(at, end - at);
            var w = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", w, 0, Math.Min(words, w.Length));
        }

        /// <summary>
        /// A claim about their past that tonight's facts don't support (2026-12-20 PC take 5), as (where it starts, the words),
        /// or null. Never true: anything before tonight ("last week", "yesterday", "three hours overdue"). True only when the facts
        /// show it: "last time" (this drink was ordered earlier tonight), "you said ..." (what follows is in their words tonight),
        /// "you always / every time / the usual" and "twice" (a drink ordered more than once), "again" (this drink again, their
        /// words ask again, or the same refusal again), "back again" (they left earlier), "you're still ..." (an earlier exchange,
        /// and what follows is in their words, a state like "here", or "broke" after a refusal for chips).
        /// </summary>
        public static (int At, string Text)? HistoryClaim(string say, TonightFacts f)
        {
            string s = say.Replace('’', '\'');
            var m = Invented.Match(s);
            if (m.Success)
                return (m.Index, m.Value);
            foreach (Match q in Quote.Matches(s))
            {
                var content = ContentWords(After(s, q.Index + q.Length, 8));
                if (content.Count > 0 && !InHisWords(content, f))
                    return (q.Index, q.Value);
            }
            m = LastTime.Match(s);
            if (m.Success && !f.DrinkBefore)
                return (m.Index, m.Value);
            m = Habit.Match(s);
            if (m.Success && !(f.AnyRepeat && f.Turns >= 2))
                return (m.Index, m.Value);
            m = Twice.Match(s);
            if (m.Success && !f.AnyRepeat)
                return (m.Index, m.Value);
            foreach (Match a in AgainWord.Matches(s))
            {
                bool ok = a.Value.StartsWith("back", StringComparison.OrdinalIgnoreCase)
                    ? f.LeftBefore
                    : f.DrinkBefore || SmuckoDome.Core.Casino.BarMenu.AsksAgain(f.Now) || Regex.IsMatch(f.Now, @"\b(again|back)\b", I)
                        || (f.Refusal != "" && f.Refusals.Contains(f.Refusal));
                if (!ok)
                    return (a.Index, a.Value);
            }
            foreach (Match st in StillClaim.Matches(s))
            {
                var next = WordsOf(After(s, st.Groups[1].Index, 4));
                bool ok = f.Turns > 0 && (InHisWords(ContentWords(string.Join(" ", next)), f)
                    || next.Exists(w => StateWords.Contains(w))
                    || (f.Refusals.Contains("chips") && next.Exists(w => BrokeWords.Contains(w))));
                if (!ok)
                    return (st.Index, st.Value.Trim());
            }
            return null;
        }

        static readonly Regex SentenceSpan = new Regex(@"[^.?]*[.?]+|[^.?]+$");

        /// <summary>
        /// Her line without the part at <paramref name="at"/> (the in-place fix, no LLM call): a later comma clause of its
        /// sentence ("Hot Sauce Shot. You'll burn your tongue, just like last time." -> "... burn your tongue."), else the whole
        /// sentence when another one is left. Null when nothing sensible is left (under 3 words): retry instead.
        /// </summary>
        public static string? StripAt(string say, int at)
        {
            var spans = new List<(int Start, int End)>();
            foreach (Match m in SentenceSpan.Matches(say))
                if (m.Value.Trim() != "")
                    spans.Add((m.Index, m.Index + m.Length));
            int k = spans.FindIndex(sp => at >= sp.Start && at < sp.End);
            if (k < 0)
                return null;
            var (start, end) = spans[k];
            string sentence = say.Substring(start, end - start);
            int rel = at - start;
            string result;
            int comma = sentence.LastIndexOf(',', Math.Max(0, Math.Min(rel, sentence.Length - 1)));
            if (comma > 0 && sentence.Substring(0, comma).Trim().Length > 0 && rel > comma)
            {
                // drop the clause from its comma to the next comma (or the sentence's end, keeping its stop)
                int next = sentence.IndexOf(',', rel);
                string body = sentence.TrimEnd();
                string stop = "";
                while (body.Length > 0 && (body[body.Length - 1] == '.' || body[body.Length - 1] == '?'))
                {
                    stop = body[body.Length - 1] + stop;
                    body = body.Substring(0, body.Length - 1);
                }
                string kept = next > 0 ? sentence.Substring(0, comma) + sentence.Substring(next) : body.Substring(0, comma) + (stop == "" ? "." : stop);
                result = say.Substring(0, start) + kept + (sentence.EndsWith(" ", StringComparison.Ordinal) ? " " : "") + say.Substring(end);
            }
            else
            {
                if (spans.Count < 2)
                    return null;
                result = say.Substring(0, start) + say.Substring(end);
            }
            result = Tidy(result);
            return TooShort(result) ? null : result;
        }

        /// <summary>Spaces, stray commas and a capital first letter after a cut.</summary>
        static string Tidy(string s)
        {
            s = Spaces.Replace(s, " ").Trim();
            s = Regex.Replace(s, @"\s+([.?,;:])", "$1");
            s = Regex.Replace(s, @",\s*([.?])", "$1");
            s = Regex.Replace(s, @"([.?])\s*,", "$1");
            s = s.TrimStart(',', ' ', '.');
            if (s == "")
                return s;
            s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            s = Regex.Replace(s, @"([.?]\s+)([a-z])", m => m.Groups[1].Value + char.ToUpperInvariant(m.Groups[2].Value[0]));
            if (!s.EndsWith(".", StringComparison.Ordinal) && !s.EndsWith("?", StringComparison.Ordinal))
                s += ".";
            return s;
        }

        // ------------------------------------------------------------------ drinks she may name (take 5)

        /// <summary>
        /// The first menu drink her line names that isn't in <paramref name="allowed"/> (this exchange's drinks: the one in the
        /// prompt, the ones in their words), as (drink, where its name starts), or null. 2026-12-20 PC take 5: "Just a Suds,
        /// then." got "The hot sauce shot again." (his last order was in the line prompt).
        /// </summary>
        public static (int Drink, int At)? OtherDrink(string say, ICollection<int> allowed)
        {
            (int, int)? best = null;
            foreach (int d in SmuckoDome.Core.Casino.BarMenu.NamedIn(say))
            {
                if (allowed.Contains(d))
                    continue;
                foreach (var a in SmuckoDome.Core.Casino.BarMenu.Aliases[d])
                {
                    if (Array.IndexOf(SmuckoDome.Core.Casino.BarMenu.Choice, a) >= 0)
                        continue;
                    var m = AliasRegex(a).Match(say);
                    if (m.Success && (best == null || m.Index < best.Value.Item2))
                        best = (d, m.Index);
                }
            }
            return best;
        }

        /// <summary>Their words with every menu drink not in <paramref name="keep"/> as "[drink]" (the line prompt names only this
        /// exchange's drinks).</summary>
        public static string MaskDrinks(string text, ICollection<int> keep)
        {
            var names = new List<string>();
            for (int d = 0; d < SmuckoDome.Core.Casino.BarMenu.Aliases.Length && d < SmuckoDome.Core.Casino.BarRules.Drinks.Length; d++)
                if (!keep.Contains(d))
                    foreach (var a in SmuckoDome.Core.Casino.BarMenu.Aliases[d])
                        if (Array.IndexOf(SmuckoDome.Core.Casino.BarMenu.Choice, a) < 0)
                            names.Add(a);
            names.Sort((x, y) => y.Length.CompareTo(x.Length));
            string s = text;
            foreach (var a in names)
                s = AliasRegex(a).Replace(s, "[drink]");
            return Regex.Replace(s, @"\b(the|a|an)\s+\[drink\]", "[drink]", I);
        }

        // ------------------------------------------------------------------ well-formed (take 5)

        /// <summary>"So you that shot." (a verb missing: "you" straight into a noun phrase).</summary>
        static readonly Regex YouNoVerb = new Regex(@"(^|[.?]\s+)(?:(?:so|and|but|oh|well)\s+)?you\s+(that|this|the|a|an|those|these|my|your|his|her|our)\b", I);
        /// <summary>"Poor, you ..." (an adjective left without its noun, a clause after it; "Bold, or just lonely?" is fine).</summary>
        static readonly Regex DanglingAdjective = new Regex(
            @"(^|[.?]\s+)(poor|sweet|silly|cute|brave|cheap|little|pretty|lovely|bold|cruel|sad|adorable|precious|naive|foolish|tragic|lucky|unlucky|charming)\s*,(?=\s*(you|i|he|she|they|we|it|that|this)\b)", I);
        /// <summary>A sentence that stops on an article or a conjunction ("Drink it like the.").</summary>
        static readonly Regex DanglingEnd = new Regex(@"\b(the|a|an|your|my|and|than|but|or)\s*[.?]", I);
        static readonly Regex Contraction = new Regex(@"[A-Za-z]'(s|re|ll|ve|d|m|t)\b", I);

        static readonly HashSet<string> Verbs = new HashSet<string>(
            ("is am are was were be been being do does did done have has had can could will would shall should may might must "
            + "go goes went gone get gets got give gives gave given take takes took taken make makes made come comes came see sees saw seen "
            + "know knows knew think thinks thought want wants say says said tell tells told pour pours drink drinks drank drunk pay pays paid "
            + "order orders try tries like likes love loves need needs keep keeps kept let lets leave leaves left sit sits sat stay stays "
            + "stand stands stood find finds found feel feels felt seem seems taste tastes ask asks bring brings brought call calls win wins "
            + "won lose loses lost bet bets play plays serve serves hear hears heard listen listens talk talks walk walks run runs ran "
            + "remember remembers forget forgets forgot wait waits count counts touch touches smell smells burn burns burnt sip sips spill spills "
            + "slide slides charge charges hope hopes wish wishes mean means believe believes matter matters belong belongs deserve deserves "
            + "miss misses bite bites hold holds put puts use uses show shows tip tips kiss kisses sleep sleeps dream dreams cry cries laugh "
            + "laughs smile smiles watch watches notice notices stare stares work works help helps start starts stop stops buy buys bought sell "
            + "sells sold owe owes cost costs fall falls fell break breaks broke beg begs thank thanks enjoy enjoys suit suits fit fits hurt hurts "
            + "sting stings care cares bother bothers flatter flatters mind minds read reads choose chooses chose chosen trust trusts lie lies "
            + "learn learns sit dance dances shine shines rise rises die dies live lives kill kills save saves owe sing sings wear wears "
            + "look looks turn turns open opens close closes guess guesses imagine imagines sound sounds pick picks fill fills catch catches")
            .Split(' '));

        static readonly HashSet<string> IngNouns = new HashSet<string>
        {
            "thing", "nothing", "something", "anything", "everything", "evening", "morning", "darling", "king", "ring", "string", "ceiling",
            "wedding", "building", "pudding", "sibling", "wing", "sing", "spring", "bring", "sting", "swing",
        };

        static bool HasVerb(string sentence)
        {
            if (Contraction.IsMatch(sentence.Replace('’', '\'')))
                return true;
            foreach (var w in WordsOf(sentence))
                if (Verbs.Contains(w) || (w.Length >= 5 && w.EndsWith("ed", StringComparison.Ordinal))
                    || (w.Length >= 5 && w.EndsWith("ing", StringComparison.Ordinal) && !IngNouns.Contains(w)))
                    return true;
            return false;
        }

        /// <summary>
        /// A broken sentence (2026-12-20 PC take 5: "So you that shot. How delicate of you to notice."): "you" straight into a
        /// noun phrase, a sentence ending on "the" / "and", or a sentence of <see cref="VerblessWords"/>+ words with no verb (from a short list, an -ed or
        /// -ing word, or a contraction). Short verbless bits are fine ("Strongest, most expensive."). Returns why, or null.
        /// </summary>
        public static string? Garbled(string say)
        {
            string s = say.Replace('’', '\'');
            if (YouNoVerb.IsMatch(s))
                return "a verb is missing";
            if (DanglingEnd.IsMatch(s))
                return "it stops mid-sentence";
            if (DanglingAdjective.IsMatch(s))
                return "an adjective without its noun";
            foreach (Match m in SentenceSpan.Matches(s))
                if (WordCount(m.Value) >= VerblessWords && !HasVerb(m.Value))
                    return "a sentence without a verb";
            return null;
        }

        /// <summary>A sentence this long needs a verb (shorter verbless bits are natural speech: "Moon Milk, for the sad ones.",
        /// "Bubbly, for a man with nothing to celebrate.").</summary>
        public const int VerblessWords = 10;

        /// <summary>The in-place fix for a dangling adjective: "Poor, you ..." -> "Poor thing, you ...".</summary>
        public static string MendAdjective(string say) =>
            DanglingAdjective.Replace(say.Replace('’', '\''), m => m.Groups[1].Value + m.Groups[2].Value + " thing,");

        // ------------------------------------------------------------------ goodbye (take 5)

        static readonly Regex FarewellWords = new Regex(
            @"\b(good ?night|nights?|goodbye|bye|farewell|go|goes|going|gone|leave|leaving|off|see you|sleep|dream|dreams|door|home|tomorrow"
            + @"|next time|run along|away|later|bed|rest|take care|until|walk|out|come back|return)\b", I);

        /// <summary>Says goodbye (2026-12-20 PC take 5: "Stay awhile. The moon's just rising." to "Goodnight, gorgeous."): a
        /// farewell word somewhere (night, go, leave, see you, sleep, dream, door...).</summary>
        public static bool Farewell(string say) => FarewellWords.IsMatch(say.Replace('’', '\''));

        // ------------------------------------------------------------------ overused words (take 5)

        /// <summary>Words she leans on (2026-12-20 PC take 5: "still" in 5 of 20 lines): each at most once in
        /// <see cref="OverusedWindow"/> lines.</summary>
        public static readonly string[] Overused = { "still", "again", "always", "already" };
        public const int OverusedWindow = 4;

        /// <summary>The leaned-on word in <paramref name="say"/> that one of her last <see cref="OverusedWindow"/> - 1 lines has
        /// too, or null.</summary>
        public static string? OverusedIn(string say, IReadOnlyList<string> own)
        {
            foreach (var w in Overused)
            {
                var re = new Regex(@"\b" + w + @"\b", I);
                if (!re.IsMatch(say))
                    continue;
                for (int i = Math.Max(0, own.Count - (OverusedWindow - 1)); i < own.Count; i++)
                    if (re.IsMatch(own[i]))
                        return w;
            }
            return null;
        }

        /// <summary>The line without that word ("You're still broke." -> "You're broke."), or null when that breaks it.</summary>
        public static string? StripWord(string say, string word)
        {
            string s = Regex.Replace(say, @"(^|\s)" + Regex.Escape(word) + @"\b,?", "$1", I);
            s = Tidy(s);
            if (TooShort(s) || Garbled(s) != null)
                return null;
            return s;
        }
    }
}
