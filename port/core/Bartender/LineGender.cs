using System;
using System.Text.RegularExpressions;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// She doesn't know who's playing, so no line guesses a customer's gender (2026-12-22, the coordinator after the PC's batch: "still
    /// ordering like a man who's never lost."; 40 of 735 lines had one). Fixed in place: "someone who's never lost". Other people keep
    /// theirs ("a dead man's portrait"), and so does a customer who has said it ("I'm a married man").
    /// </summary>
    public static partial class LineText
    {
        const string Who = @"(?:man|woman|boy|girl|guy|lad|bloke|gentleman|fellow|lady|gent|dude|king|queen)";
        const string NotThem = @"(?!(?:last|dead|old|other|first)\b)";
        /// <summary>"like a man", "says the man", "for a man", "you're a brave man", "keep a man", "another man".</summary>
        static readonly Regex GuessedOne = new Regex(
            @"(?<lead>\b(?:(?<!\b(?:portrait|painting|picture|sketch|photo|story|ghost|blood|head) )of(?= an? )|like|such|as|says|for|from|you're|you are|you were|you look|keep|serve|served|serving|watch|watching|watched|when|if|it's|is|takes|still|just|only|of course|to)\s+|^|[.?,]\s*)(?<det>a|an|the|another|my|one)\s+"
            + @"(?<adj>(?:" + NotThem + @"(?!of\b|in\b|with\b)[a-z'-]+\s+){0,2}?)" + Who + @"\b(?=(?:'s)?(?<after>\s+[a-z]+|[.?,]|$))", I);
        static readonly Regex GuessedKind = new Regex(@"\b(?<lead>kind|sort|type) of " + Who + @"\b", I);
        static readonly Regex GuessedLikeYou = new Regex(@"\b(?:(?<det>a|an|the|another)\s+)?(?<adj>(?:[a-z'-]+\s+)?)(?:" + Who + @"|(?<many>men|women|boys|girls|guys|gentlemen|ladies)) like (?<you>you|yourself)\b", I);
        static readonly Regex Better = new Regex(@"\b(better|worse|richer|luckier|braver|smarter|stronger) (?:men|women|boys|girls)(?= than you\b)", I);
        static readonly Regex Called = new Regex(@",\s+(?:my |old |big |good |poor |little |pretty |dear )*(?:man|boy|girl|sir|madam|ma'am|lad|son|mister|lady|gentleman|big guy|bro|dude|king|queen)(?=\s*[.?,])", I);
        static readonly Regex TheySaid = new Regex(
            @"\b(?:i(?:'?m| am)|as|being) (?:just |only |also )*(?:a|an|the|your) (?:[a-z-]+ ){0,2}(?:man|woman|boy|girl|guy|lad|bloke|gentleman|lady|dude|king|queen)\b|\bmy pronouns\b|\bi(?:'?m| am) (?:male|female)\b", I);

        /// <summary>Talks about the customer by name as a he or a she ("Vinny usually orders that when he thinks..."), or "a man who calls
        /// himself Vinny".</summary>
        public static bool NamesAsHeOrShe(string say, string player) => player.Length >= 2 && Regex.IsMatch(say.Replace('’', '\''),
            @"\b" + Regex.Escape(player) + @"\b[^.?]*\b(?:he|she|his|her|him|he's|she's|himself|herself)\b|\b(?:man|woman|guy|girl|boy)\b[^.?]*\b" + Regex.Escape(player) + @"\b", I);

        /// <summary>They've told her ("I'm a married man").</summary>
        public static bool SaysGender(string text) => TheySaid.IsMatch(text.Replace('’', '\''));

        /// <summary>The line with a guess at the customer's gender put neutrally, or unchanged. Not when <paramref name="heard"/> (their
        /// words) brought the man or woman up: "Who's the woman in that painting?".</summary>
        public static string Ungender(string say, string heard = "")
        {
            string s = say.Replace('’', '\''), t = s;
            if (Regex.IsMatch(heard, @"\b(?:the|that|a|this) (?:[a-z]+ )?" + Who + @"\b", I))
                return say;
            int from = int.MaxValue;
            t = GuessedLikeYou.Replace(t, m =>
            {
                from = Math.Min(from, m.Index);
                string det = m.Groups["det"].Value, adj = m.Groups["adj"].Value;
                if (m.Groups["many"].Success)
                    return Cap(m.Value, adj + "people like " + m.Groups["you"].Value);
                return Cap(m.Value, (det == "" ? adj + "someone" : adj == "" ? "someone" : det + " " + adj + "one") + " like " + m.Groups["you"].Value);
            });
            t = GuessedKind.Replace(t, m => { from = Math.Min(from, m.Index); return m.Groups["lead"].Value + " of person"; });
            t = GuessedOne.Replace(t, m =>
            {
                from = Math.Min(from, m.Index);
                string lead = m.Groups["lead"].Value, det = m.Groups["det"].Value, adj = m.Groups["adj"].Value;
                bool any = Regex.IsMatch(det, "^an?$", I);
                bool more = Regex.IsMatch(m.Groups["after"].Value, @"^\s+(?:who|with|that|in|on|without|about|after|too|so)\b", I) || m.Value.Length > 0 && t.Length > m.Index + m.Length && t[m.Index + m.Length] == '\'';
                string put = any && adj == "" ? "someone" : any && !more ? det + " " + adj + "soul" : det + " " + adj + "one";
                return lead + (lead == "" || lead.TrimEnd().EndsWith(".", StringComparison.Ordinal) || lead.TrimEnd().EndsWith("?", StringComparison.Ordinal)
                    ? char.ToUpperInvariant(put[0]) + put.Substring(1) : put);
            });
            // ("someone who thinks he's got the edge")
            var some = Regex.Match(t, @"\bsomeone who\b[^.?]*\b(?:he|she|his|her|him)\b[^.?]*", I);
            if (some.Success)
                from = Math.Min(from, some.Index);
            if (some.Success && t == s)
                t = t.Substring(0, some.Index) + Theirs(some.Value) + t.Substring(some.Index + some.Length);
            t = Better.Replace(t, "$1 people");
            t = Called.Replace(t, "");
            if (from < t.Length && t != s)
            {
                // (the rest of that sentence is about them too: "a bet he didn't know he was in")
                int end = t.IndexOfAny(new[] { '.', '?' }, from);
                end = end < 0 ? t.Length : end;
                t = t.Substring(0, from) + Theirs(t.Substring(from, end - from)) + t.Substring(end);
            }
            return t == s ? say : t;
        }

        static string Cap(string was, string now) => char.IsUpper(was[0]) ? char.ToUpperInvariant(now[0]) + now.Substring(1) : now;

        static string Theirs(string s)
        {
            s = Regex.Replace(s, @"\b(?:he|she)'s(?= (?:(?:never|just|already|finally) [a-z]+ed|(?:never |just |already |ever |finally |always )*(?:been|lost|won|had|got|seen|done|made|put|bet|left|spent|drunk|known|told|gone))\b)", "they've", I);
            s = Regex.Replace(s, @"\b(?:he|she)'s\b", "they're", I);
            s = Regex.Replace(s, @"\b(?:he|she)'(ll|d)\b", "they'$1", I);
            s = Regex.Replace(s, @"\b(?:he|she) (was|is|has|does)\b", m => "they " + (m.Groups[1].Value == "was" ? "were" : m.Groups[1].Value == "is" ? "are" : m.Groups[1].Value == "has" ? "have" : "do"), I);
            s = Regex.Replace(s, @"\b(?:he|she) (wasn't|isn't|hasn't|doesn't)\b", m => "they " + (m.Groups[1].Value == "wasn't" ? "weren't" : m.Groups[1].Value == "isn't" ? "aren't" : m.Groups[1].Value == "hasn't" ? "haven't" : "don't"), I);
            s = Regex.Replace(s, @"\b(?:he|she) ((?:still |never |always |only |just )?)([a-z]{2,}[^s\W])s\b", "they $1$2", I);
            s = Regex.Replace(s, @"\b(?:he|she)\b", "they", I);
            s = Regex.Replace(s, @"\b(?:himself|herself)\b", "themselves", I);
            s = Regex.Replace(s, @"\bhim\b", "them", I);
            return Regex.Replace(s, @"\b(?:his|her)\b", "their", I);
        }
    }
}
