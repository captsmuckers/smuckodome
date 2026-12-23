using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>The take-8 text checks (live take in the new lounge, 2026-12-21): what is a goodbye, the mirror question, a
    /// refused tab that says no, his words echoed as questions, stray commas.</summary>
    public static partial class LineText
    {
        // ------------------------------------------------------------------ their goodbye

        const string Vocative = @"(?: (?:lilith|gorgeous|beautiful|handsome|babe|baby|darling|sweetheart|sweetie|honey|love|lover|sexy|doll|sugar|dear|my dear|everyone|all|guys|folks))*";
        /// <summary>Right before "see you", these make it a plain verb ("can't I see you", "nice to see you", "didn't see you there").</summary>
        const string PlainVerb = @"(?<!\b(?:i|id|to|we|they|he|she|you|who|one|people|everyone|nobody|can|could|cant|cannot|couldnt|will|wont|would|wouldnt|should|shall|do|dont|did"
            + @"|didnt|does|doesnt|never|not|always|ever|still|only|just|even|barely|hardly|might|may|must|actually|really|finally|also|let|lets|me|and i) )";
        /// <summary>"I'll see you", "we will see you", "hope to see you": still a goodbye.</summary>
        const string WillSee = @"\b(?:(?:i|we) (?:will|shall)|ill|well|(?:im|i am|were|we are) (?:gonna|going to)|hope to|hoping to) (?:probably |definitely )?";
        const string When = @"(?: (?:later|soon|around|round|tomorrow|tonight|next|then|there|again|another|sometime|when|after|once|at|on (?:mon|tues|wednes|thurs|fri|satur|sun)day"
            + @"|in (?:a (?:bit|while|few|minute|moment)|an hour|hell|the morning))\b)";

        static readonly Regex SeeYou = new Regex(
            "(?:" + PlainVerb + @"\b|" + WillSee + ")(?:see you" + Vocative + "(?:" + When + "|$)|(?:catch|talk to|speak to) you" + Vocative + When + ")");
        static readonly Regex ByeWords = new Regex(
            @"(?<!\b(?:dont|didnt|never|not) say )(?:\bgood ?bye\b|\bbye\b|(?<!\ba )\bgood ?night\b(?! (?:at|for|so far)\b)|\bhave a good ?night\b|\bnight night\b|\bcall it a night\b)");
        static readonly Regex GoWords = new Regex(
            @"(?<!\b(?:you|do i|they|he|she) )\b(?:gotta|got to|have to) go\b(?! (?:with|for|on|back)\b)"
            + @"|\b(?:im|i am) out\b(?! (?:of (?!here)|cold|for)\b)(?! of (?!here))"
            + @"|\b(?:im|i am|we are|(?<!\b(?:they|you|we) )were|be) (?:(?:just|really|actually|off) )?leaving\b(?! (?:it|that|this|my|the)\b)"
            + @"|^(?:(?:ok|okay|well|right|alright|so|and) )*leaving\b(?! (?:it|that|this|my|the|so|already)\b)(?!.*\?)");
        static readonly Regex JustLater = new Regex(
            @"^(?:(?:ok|okay|well|right|alright|anyway|thanks|cheers|until|till|so|and) )*laters?(?: then)?" + Vocative + "$");
        /// <summary>A bare "later" after one of these puts something off ("I'll pay. Later.").</summary>
        static readonly Regex PutsOff = new Regex(@"\b(?:pay|tip|settle|maybe|perhaps|not now|not yet|another|order|do it|ask|tell|drink it)\b");

        /// <summary>
        /// They say goodbye (2026-12-21 PC take 8: "Why can't I see you in that mirror?" was told "they're leaving: say
        /// goodnight" in all three takes). "see you" counts on its own or with a time ("see you around", "I'll see you tomorrow"), not
        /// as a verb with a subject ("can't I see you", "nice to see you", "I see you have"); "later" only as the whole clause
        /// or after see / catch / talk to you ("I'll pay later" isn't one); "I'm out" isn't "I'm out of chips".
        /// </summary>
        public static bool Goodbye(string text)
        {
            var clauses = Clauses(text);
            for (int i = 0; i < clauses.Count; i++)
            {
                string c = clauses[i];
                if (ByeWords.IsMatch(c) || GoWords.IsMatch(c) || SeeYou.IsMatch(c))
                    return true;
                if (JustLater.IsMatch(c) && (i == 0 || !PutsOff.IsMatch(clauses[i - 1])))
                    return true;
            }
            return false;
        }

        /// <summary>Their words by clause: lower case, no apostrophes, "ya" as "you"; a question keeps a " ?" at its end.</summary>
        static List<string> Clauses(string text)
        {
            var l = new List<string>();
            string t = Regex.Replace(text.ToLowerInvariant().Replace("'", "").Replace("’", ""), @"\s-+\s|--", ",");
            foreach (Match m in Regex.Matches(t, @"[^.,!?;:—–…\n]+\??"))
            {
                var sb = new StringBuilder();
                foreach (char ch in m.Value)
                    sb.Append((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') ? ch.ToString() : ch == '?' ? " ?" : " ");
                string c = Regex.Replace(Spaces.Replace(sb.ToString(), " ").Trim(), @"\bya\b", "you");
                if (c != "" && c != "?")
                    l.Add(c);
            }
            return l;
        }

        // ------------------------------------------------------------------ the mirror

        static readonly Regex MirrorAsk = new Regex(
            @"\b(?:see|seeing|find|spot|notice) (?:you|her)\b.*\b(?:mirrors?|reflection)\b"
            + @"|\bmirrors?\b.*\b(?:see|seeing|find|spot|show|shows|showing|reflect|reflects|catch|catches) (?:you|her)\b"
            + @"|\b(?:you|youre|you are|her|shes)\b(?: \w+){0,5} (?:in|on) (?:the|that|this|your|a|any)(?: \w+)? mirrors?\b"
            + @"|\byour (?:own )?reflection\b|\b(?:you|vampires?) (?:\w+ ){0,3}reflections?\b|\bno reflection\b");
        static readonly Regex MirrorOther = new Regex(
            @"\b(?:see|show|shows|showing) (?:me|myself)\b|\b(?:i|my|me|ive|im) (?:\w+ ){0,2}(?:no )?reflection\b|\byou (?:should|need|ought|ever|could|must)\b.*\blook(?:ed)?\b|\bhave you (?:ever )?(?:looked|seen)\b");

        /// <summary>They noticed she isn't in the mirror ("Why can't I see you in that mirror?", "You have no reflection."). Not a
        /// question about themselves ("How do I look in the mirror?"), nor "you should look in a mirror".</summary>
        public static bool AsksMirror(string text)
        {
            string t = string.Join(" ", Clauses(text)).Replace(" ?", "");
            return MirrorAsk.IsMatch(t) && !MirrorOther.IsMatch(t);
        }

        /// <summary>A mirror or a reflection is mentioned at all.</summary>
        public static bool MentionsMirror(string text) => Regex.IsMatch(text, @"\b(?:mirrors?|reflections?)\b", I);

        static readonly Regex MirrorDenied = new Regex(
            @"\b(?:broken|cracked|dirty|dusty|smudged|foggy|filthy) (?:old )?(?:mirror|glass)\b|\bmirror(?:'s| is) (?:just |only |so |a bit )?(?:broken|cracked|dirty|dusty|smudged|foggy|filthy)\b"
            + @"|\blook (?:closer|harder|again)\b|\bi(?:'m| am) (?:right |standing )?in (?:it|the mirror|that mirror)\b|\byou can see me (?:in|there)\b", I);

        /// <summary>Her line says the mirror does show her, or blames the glass: she has no reflection, and the lounge's mirror
        /// really doesn't show her.</summary>
        public static bool DeniesMirror(string say) => MirrorDenied.IsMatch(say.Replace('’', '\''));

        // ------------------------------------------------------------------ a refused tab says no

        const string Lent = @"(?:tabs?|credit|favou?rs?|ious?|loans?|free|on the house|promises)";
        const string Refusing = @"(?:no|not(?! what\b)|never|nothing|nobody|don't|won't|can't|wouldn't|doesn't|isn't|neither|nor)";
        static readonly Regex TabNo = new Regex(
            @"\b" + Refusing + @"\b(?:[^\w.?;]+[\w']+){0,5}?[^\w.?;]+" + Lent + @"\b"
            + @"|\b" + Lent + @"\b(?:[^\w.?;]+[\w']+){0,3}?[^\w.?;]+(?:closed|dead|no|never|isn't|doesn't|not(?! what\b))\b"
            + @"|\bchips? (?:first|on (?:the|my) (?:bar|counter)|up front|down|only|or|before)\b"
            + @"|\bpay (?:first|up|now|in chips|with chips|before)\b|\b(?:show|give|hand|bring) me (?:the |your |some )?chips\b"
            + @"|\bi (?:only |just )?(?:take|want|accept|pour for|work for) (?:only )?chips\b", I);
        static readonly Regex BareNo = new Regex(@"(?:^|[.?,]\s*)(?:no|nope|never|absolutely not|not a chance|not tonight|not here|not happening)\s*(?:[.,?!]|$)", I);
        static readonly Regex MoneyWord = new Regex(@"\b(?:tabs?|credit|chips?|pay|paid|paying|coins?|cash|free|debts?|ious?|loans?)\b", I);

        /// <summary>A refused tab the customer can't mistake (2026-12-21 PC take 8: "That's not what you said last night. You
        /// didn't ask for five Grandmas." never said no): no tab, no credit or chips first, or a plain no in a line about money.</summary>
        public static bool RefusesTab(string say)
        {
            string s = say.Replace('’', '\'');
            return TabNo.IsMatch(s) || (BareNo.IsMatch(s) && MoneyWord.IsMatch(s));
        }

        static readonly Regex SaysNo = new Regex(@"^\W*(?:no|nope|never|not)\b(?! (?:one|wonder|doubt|matter|what|bad|only)\b)", I);
        static readonly string[] ChipsFirst = { "Chips first.", "Pay in chips.", "I pour for chips." };

        /// <summary>A no that doesn't say to what, with the chips named after its first sentence; null when the line already
        /// refuses the tab or doesn't open with a no.</summary>
        public static string? MendTabNo(string say, int turn)
        {
            if (RefusesTab(say) || StockGaslight(say) || !SaysNo.IsMatch(say))
                return null;
            var first = Sentences(say)[0];
            return first.EndsWith("?", StringComparison.Ordinal) ? null : Ends(first) + " " + ChipsFirst[turn % ChipsFirst.Length];
        }

        static readonly Regex StockLine = new Regex(@"^\W*(?:(?:mm+|oh|funny|no|darling)\W+)?(?:that's|that is|that isn't|that wasn't|it's|this isn't) (?:not )?what you (?:said|told me)\b", I);

        /// <summary>Opens with her stock gaslight ("That's not what you said last night"): all three take-8 tab refusals did.</summary>
        public static bool StockGaslight(string say) => StockLine.IsMatch(say.Replace('’', '\''));

        /// <summary>The line without its stock gaslight sentence, or null when the rest doesn't stand.</summary>
        public static string? DropStockGaslight(string say)
        {
            var parts = Sentences(say);
            if (parts.Count < 2)
                return null;
            string rest = Tidy(string.Join(" ", parts.GetRange(1, parts.Count - 1)));
            return TooShort(rest) || Garbled(rest) != null || StockGaslight(rest) ? null : rest;
        }

        // ------------------------------------------------------------------ echoes, cuts, stray commas

        static List<string> Sentences(string say)
        {
            var l = new List<string>();
            foreach (Match m in SentenceSpan.Matches(say))
                if (m.Value.Trim() != "")
                    l.Add(m.Value.Trim());
            return l;
        }

        /// <summary>Nothing but their own words back as questions ("Candles? Velvet?", "The whole coffin showroom?").</summary>
        public static bool EchoOnly(string say, string heard)
        {
            var parts = Sentences(say);
            // (or as they said it: "Give me some advice." back at them; 2026-12-22)
            if (parts.Count > 0 && Normalize(say).Trim() == Normalize(heard).Trim() && WordCount(say) >= 3)
                return true;
            if (parts.Count == 0 || !parts.TrueForAll(p => p.EndsWith("?", StringComparison.Ordinal)))
                return false;
            var his = new HashSet<string>();
            foreach (var w in WordsOf(heard))
                his.Add(Stem(w));
            int content = 0;
            foreach (var w in WordsOf(say))
            {
                if (SmallWords.Contains(w) || w == "asking" || w == "saying" || w == "mean")
                    continue;
                if (!his.Contains(Stem(w)))
                    return false;
                content++;
            }
            return content > 0;
        }

        /// <summary>
        /// Leading one- or two-word questions made one ("Candles? Velvet? You've mistaken..." -> "Candles, velvet? You've
        /// mistaken..."). 2026-12-21 PC take 8: <see cref="Clean"/> keeps two sentences, so the two echoes were the whole
        /// reply and her answer was cut.
        /// </summary>
        public static string JoinEchoes(string say, string player = "")
        {
            var parts = Sentences(say);
            int n = 0;
            while (n < parts.Count && parts[n].EndsWith("?", StringComparison.Ordinal) && WordCount(parts[n]) <= 2)
                n++;
            if (n < 2 || n == parts.Count)
                return say;
            string s = parts[0].TrimEnd('?');
            for (int i = 1; i < n; i++)
            {
                string p = parts[i].TrimEnd('?');
                string first = Normalize(p.Split(' ')[0]);
                bool keep = first == "i" || first.StartsWith("i'", StringComparison.Ordinal) || DrinkWordSet.Contains(first) || first == Normalize(player);
                s += ", " + (keep ? p : char.ToLowerInvariant(p[0]) + p.Substring(1));
            }
            return s + "? " + string.Join(" ", parts.GetRange(n, parts.Count - n));
        }

        /// <summary><see cref="Clean"/>, but when it would cut the sentence the line must have (<paramref name="need"/>: the
        /// goodnight, the no), that one is kept after the first instead of the second.</summary>
        public static string CleanKeeping(string say, int maxWords, Predicate<string>? need)
        {
            string s = Clean(say, maxWords);
            if (need == null || need(s))
                return s;
            var parts = Sentences(say);
            for (int i = 2; i < parts.Count; i++)
                if (need(parts[i]))
                {
                    string kept = Clean(parts[0] + " " + parts[i], maxWords);
                    return need(kept) ? kept : Clean(parts[i], maxWords);
                }
            return s;
        }

        /// <summary>Dashes as commas, and no stray ones: ", ," is one comma, none before a stop.</summary>
        public static string Punct(string say)
        {
            // ("since 2 a.m. last night": those stops end no sentence; cut there it read "Crooked?m. Last night.")
            say = Regex.Replace(say, @"\b([ap])\.\s?m\b\.?", "$1m", I);
            string s = Regex.Replace(say, @"\s*[—–]+\s*|\s+-+\s+|--+", ", ");
            s = Regex.Replace(s, @"\s+([.?!,;:])", "$1");
            s = Regex.Replace(s, @",(?:\s*,)+", ",");
            s = Regex.Replace(s, @",\s*([.?!;:])", "$1");
            s = Regex.Replace(s, @"([.?!;:])\s*,", "$1");
            return Spaces.Replace(s, " ").Trim();
        }
    }
}
