using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// The made-up past the older checks let through (2026-12-22: about one calm reply in ten told a player what they'd done:
    /// "Still chasing ghosts, are we?", "You've been staring at my glass for ten minutes.", "I've seen you order those before."). The
    /// owner's rule: she may make up history only when she snaps. Part of <see cref="HistoryClaim"/>, so it's cut in place where the
    /// rest of the line stands. A comparison ("like someone who's never lost") claims nothing.
    /// </summary>
    public static partial class LineText
    {
        const string Num = @"(?:\d+|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|a dozen|twenty|thirty|forty|fifty)";
        /// <summary>"Still chasing the edge, are we?": the same claim as "you're still ...", without its "you".</summary>
        static readonly Regex BareStill = new Regex(@"(?:^|[.?,]\s*)(?:(?:mm+|and|but|so|darling|cheers|thanks)[,.]?\s+)?still(?<rest>(?:\s+[\w']+){1,4})", I);
        static readonly Regex BeenDoing = new Regex(@"\b(?:you've|you have|you'd|you had)\s+(?:\w+\s+)?been\s+(?<rest>[a-z']+(?:\s+[\w']+){0,3})", I);
        static readonly Regex Watched = new Regex(@"\bi(?:'ve| have|'d)?\s+(?:seen|saw|watched|been watching|been counting|caught|heard)\s+(?:you\b(?!\s+(?:here|now|in there)\b)|your\s+(?!kind|type|sort))", I);
        static readonly Regex HowLong = new Regex(
            @"\b" + Num + @"\s+(?:\w+\s+)?(?:nights?|hands?|rounds?|times|hours?|minutes?|days?|weeks?|drinks?|beers?|bets?|losses|shots?)\s+(?:in a row|in|deep|straight|running|ago|past|late)\b"
            + @"|\bfor\s+(?:the (?:last|past)\s+)?(?:" + Num + @"|an|all)\s+(?:\w+\s+)?(?:hours?|minutes?|nights?|days?|weeks?|night|day|week|evening)\b"
            + @"|\bsince\s+(?:last\b|you (?:walked|came|sat|arrived|got|first|started)|" + Num + @"\b|monday|tuesday|wednesday|thursday|friday|saturday|sunday|the first (?:hand|drink|round|bet))|\ball week\b", I);
        static readonly Regex Keeps = new Regex(@"\byou\s+keep\s+(?<rest>[a-z]+ing(?:\s+[\w']+){0,2})", I);
        static readonly Regex Back = new Regex(@"\b(?:you're|you are|so you're|look who's|you came|crawl(?:ed|ing)|keep coming)\s+back\b(?!\s*(?:to the wall|at it))|(?:^|[.?]\s*)back\s+(?:for|with|to)\b", I);
        static readonly Regex YouDid = new Regex(
            @"\b(?:you|who)\s+(?:just\s+|already\s+|once\s+|nearly\s+|almost\s+|finally\s+)?(?<rest>(?:left|spilled|spilt|tried|ruined|pushed|broke|danced|walked|sat|came|showed|paid|forgot|missed|cried|sang|kissed|threw|dropped|stole|spent|started|stumbled|fell|used"
            + @"|(?:didn't|did not)(?! (?:even )?(?:ask|say|answer|mean|come here to))|were\s+(?!saying|born|always)|weren't|owe|owes|owed)(?:\s+[\w']+){0,3})", I);
        static readonly Regex TheirLast = new Regex(
            @"\byour\s+(?:last|first|second|third|previous|usual|favou?rite|old)\s+(?!few\b|one\b|chips?\b|breath\b|chance\b|words?\b|name\b|call\b|coins?\b|hope\b)(?<rest>[a-z']+)", I);
        static readonly Regex Company = new Regex(@"\byour\s+(?<rest>ex|wife|husband|boss|mother|father|mum|mom|dad|girlfriend|boyfriend|friends?|buddy|brother|sister|kids?)\b", I);
        static readonly Regex SomeoneWho = new Regex(
            @"(?<!\blike\s)\bsomeone\s+who(?:'s| has| had)?\s+(?:already\s+|just\s+|still\s+)?(?<rest>(?:lost|spent|bet|won|blew|begged|spilled|betting|losing|playing|counting|been)\b(?:\s+[\w']+){0,3})", I);
        static readonly Regex HadCount = new Regex(@"\byou(?:'ve| have)?\s+(?:already\s+)?(?:had|drunk|drank|downed|finished)\s+(?<n>" + Num + @"|both|your (?:first|second|third|fourth))\b", I);
        /// <summary>"you remember how I knew what to say", "just like the last four times", "to the night you thought you could outlast me",
        /// "just how you like it", "served five times tonight".</summary>
        static readonly Regex Memory = new Regex(
            @"\b(?:still\s+)?owes? me\s+(?:\d+|" + Num + @"|money|chips)\b|(?<!\b(?:do|if|will|would|can|should|don't|won't) )\byou\s+(?:still\s+)?remember\s+(?:how|when|what|that|the|my|me)\b|\b(?:the|these)\s+(?:last|past|other)\s+(?:" + Num + @"|few|couple of|dozen)\s+times\b"
            + @"|\b(?:to|since|like|after) the (?:night|time|day|first time)\s+(?:when\s+|that\s+)?you\b|\b(?:just|exactly)?\s*(?:like|how|the way) you (?:like|love|always|prefer) (?:it|them|your)\b"
            + @"|\b(?:served|poured|ordered|asked|seen|heard|said)\s+(?:\w+\s+){0,2}?" + Num + @"\s+times\b", I);
        /// <summary>"Your chips are gone.", "The shot was already gone.", "Your glass is already dry.": how their things are.</summary>
        static readonly Regex TheirThings = new Regex(
            @"\b(?:your|the)\s+(?:last\s+)?(?<what>chips?|money|wallet|pockets?|glass|drink|shot|beer|bottle)\s+(?:is|are|was|were)\s+(?:\w+\s+)?(?:gone|empty|dry|finished|done|spent|over|mine|warm|flat)\b", I);
        /// <summary>"You're the first to say my name in centuries.", "the only one who...": who else did what. "Not the first" is fine.</summary>
        static readonly Regex FirstToDo = new Regex(@"\b(?:you're|you are|that's)\s+(?:certainly\s+|only\s+)?the\s+(?:very\s+)?(?:first|second|third|only)\s+(?:one\s+|person\s+|customer\s+)?(?:to|who|that|in|tonight|all)\b", I);
        static readonly Regex Spent = new Regex(@"\b(?:spend|spent|paid|blew|dropped|burned)\s+(?:only\s+|just\s+)?(?<n>\d+|" + Num + @"(?:[ -](?:hundred|" + Num + @"))*)\s+chips?\b", I);
        /// <summary>A number of chips told to them as theirs ("your chips are down to 370", "with three chips left").</summary>
        static readonly Regex ChipCount = new Regex(@"\b(?:down to|only|just|got|have|with|your last|are)\s+(?<n>\d+|[a-z]+(?:[ -](?:hundred|" + Num + @"))*)(?:\s+chips?\b(?!\s+(?:first|on))|\s+left\b)"
            + @"|\bchips?\s+(?:are|is|just\s+\w+)\s+(?:\w+\s+)?(?:down to|at)\s+(?<n>\d+|[a-z]+)\b", I);

        static readonly HashSet<string> HereNow = new HashSet<string>
        {
            "here", "there", "standing", "sitting", "talking", "drinking", "waiting", "awake", "breathing", "alive", "upright", "smiling", "looking", "asking",
        };

        static readonly Regex Compared = new Regex(@"\b(?:like|of|as|than)\s+(?:a\s+(?:\w+\s+)?(?:man|woman|person|guy|customer)|someone|somebody|people|the kind)\s+(?:who|that)?[^.?]*", I);

        /// <summary>Inside a comparison ("the grace of someone who's just won at roulette"): it claims nothing about them.</summary>
        static bool InComparison(string s, int at)
        {
            foreach (Match m in Compared.Matches(s))
                if (at >= m.Index && at < m.Index + m.Length)
                    return true;
            return false;
        }

        /// <summary>What her line says they did or keep doing that tonight doesn't show, as (where it starts, the words), or null.</summary>
        public static (int At, string Text)? MadeUpPast(string s, TonightFacts f)
        {
            // (what follows is theirs: in their words tonight, or plain to see at a bar)
            bool Known(string rest)
            {
                var w = WordsOf(rest);
                if (w.Count == 0 || (f.Turns > 0 && HereNow.Contains(w[0])))
                    return true;
                var c = ContentWords(rest);
                return c.Count > 0 && InHisWords(c, f);
            }
            (int, string)? best = null;
            void Hit(Match m)
            {
                if (InComparison(s, m.Index))
                    return;
                int at = m.Index;
                while (at < s.Length && !char.IsLetter(s[at]))
                    at++;
                if (best == null || at < best.Value.Item1)
                    best = (at, m.Value.Trim());
            }
            foreach (var re in new[] { BeenDoing, Keeps, YouDid, TheirLast, Company, SomeoneWho })
                foreach (Match m in re.Matches(s))
                    if ((re == YouDid || re == BeenDoing) && (f.KnockedOut > 0 || f.JustWokeUp))
                        continue;   // (they passed out: that they did, and what it looked like, is a fact)
                    else if (re == TheirLast && EventStems.IsMatch(m.Groups["rest"].Value))
                        continue;   // ("your last bet": CasinoEvent's)
                    else if (re == TheirLast && f.Served.Count > 0 && Regex.IsMatch(m.Groups["rest"].Value, "^(?:order|drink|round|glass|one)$", I))
                        continue;
                    else
                    if (!Known(m.Groups["rest"].Value) && !Regex.IsMatch(s.Substring(0, m.Index), @"\b(?:if|when|until|before|once|did|what|why|how)\s*$", I))
                        Hit(m);
            foreach (Match m in BareStill.Matches(s))
                if (AboutStill(m.Groups["rest"].Value) && !Known(m.Groups["rest"].Value))
                    Hit(m);
            foreach (Match m in Watched.Matches(s))
                if (!InHisWords(ContentWords(After(s, m.Index + m.Length, 4)), f))
                    Hit(m);
            foreach (Match m in Memory.Matches(s))
                Hit(m);
            foreach (Match m in FirstToDo.Matches(s))
                Hit(m);
            foreach (Match m in TheirThings.Matches(s))
                if (!(f.Chips == 0 && Regex.IsMatch(m.Groups["what"].Value, "^(?:chips?|money|wallet|pockets?)$", I)) && !InHisWords(ContentWords(m.Value), f))
                    Hit(m);
            foreach (Match m in Spent.Matches(s))
                if (AboutThem(s, m.Index) && Count(m.Groups["n"].Value) != f.Tab)
                    Hit(m);
            foreach (Match m in HowLong.Matches(s))
                if (AboutThem(s, m.Index) && f.KnockedOut == 0 && !f.JustWokeUp && !InHisWords(ContentWords(m.Value), f))
                    Hit(m);
            if (!f.LeftBefore && !f.AnyRepeat && !f.JustWokeUp)
                foreach (Match m in Back.Matches(s))
                    Hit(m);
            foreach (Match m in HadCount.Matches(s))
                if (Count(m.Groups["n"].Value) != f.Served.Count)
                    Hit(m);
            foreach (Match m in ChipCount.Matches(s))
            {
                int n = Count(m.Groups["n"].Value);
                if (n > 0 && AboutThem(s, m.Index) && n != f.Chips && !Regex.IsMatch(f.Now, @"\b" + Regex.Escape(m.Groups["n"].Value) + @"\b", I))
                    Hit(m);
            }
            return best;
        }

        /// <summary>"Still chasing ...", "Still not ...", "Still full of fire" are about them; "Still, I'll pour", "Still the best" not.</summary>
        static bool AboutStill(string rest)
        {
            var w = WordsOf(rest);
            return w.Count > 0 && (w[0].EndsWith("ing", StringComparison.Ordinal) || w[0] == "not" || w[0] == "full" || w[0] == "think" || w[0] == "trying");
        }

        /// <summary>A number in digits or words (up to the hundreds), "both" 2, "your second" 2; -1 for none.</summary>
        static int Count(string words)
        {
            int total = 0, part = 0;
            bool any = false;
            foreach (var w0 in words.ToLowerInvariant().Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string w = w0;
                if (int.TryParse(w, out int d))
                {
                    part += d;
                    any = true;
                    continue;
                }
                int o = Array.IndexOf(new[] { "your", "first", "second", "third", "fourth" }, w);
                int u = w == "both" ? 2 : o > 0 ? o : Array.IndexOf(Units, w);
                int t = Array.IndexOf(Tens, w);
                if (w == "hundred")
                    part = Math.Max(1, part) * 100;
                else if (u >= 0)
                    part += u;
                else if (t >= 0)
                    part += (t + 2) * 10;
                else if (o != 0 && w != "and")
                    return -1;
                any |= o != 0;
            }
            total += part;
            return any ? total : -1;
        }

        static readonly string[] Units = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
        static readonly string[] Tens = { "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };
    }
}
