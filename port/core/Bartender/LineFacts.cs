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
        /// <summary>Their chips (-1 unknown): the only count she may tell them.</summary>
        public long Chips { get; init; } = -1;
        /// <summary>What they've spent here tonight.</summary>
        public long Tab { get; init; }
        /// <summary>The drink of each earlier order (served or refused; BarRules.Drinks index), oldest first.</summary>
        public List<int> Asked { get; init; } = new List<int>();
        /// <summary>Why earlier orders were refused ("chips", "credit"...).</summary>
        public List<string> Refusals { get; init; } = new List<string>();
        /// <summary>This exchange's drink (-1 none) and refusal ("" none).</summary>
        public int Drink { get; init; } = -1;
        public string Refusal { get; init; } = "";
        /// <summary>They said goodbye earlier tonight (so "back again" can be true).</summary>
        public bool LeftBefore { get; init; }
        /// <summary>The drinks really served to them tonight (poured or slid, not refused), oldest first, counting this
        /// exchange's pour: what she may say they bought, drank or spent chips on (2026-12-20 PC take 6: "spent seventy chips on
        /// a whiskey sour", a drink he never got).</summary>
        public List<int> Served { get; init; } = new List<int>();
        /// <summary>She snaps this exchange: an annoyed line on an insult, a credit ask or pushing her around (owner, 2026-12-20).
        /// Then, and only then, she may invent a past and gaslight them ("That's not what you said last night..."): the history
        /// check lets everything through. On orders, flirting, compliments and goodbyes she sticks to tonight's facts.</summary>
        public bool Snapping { get; init; }
        /// <summary>What the game told her just happened to them ("lost 300 at blackjack": BarState.Recent; a bark's event,
        /// "won big"): the only casino events of theirs she may name (2026-12-20 PC take 7: "just like your first bet tonight" on
        /// his first words, "a rare win in the poker room", neither ever happened).</summary>
        public string Recent { get; init; } = "";
        /// <summary>How drunk they are (BarState.Buzz: "TIPSY" ... "LEGLESS"; "" sober or unknown): "you're still drunk" is true
        /// only then (take 7).</summary>
        public string Buzz { get; init; } = "";
        /// <summary>Times they've passed out at the bar tonight (BarState.KnockedOut): "you were face down on my bar" is a fact
        /// then, on any turn (the owner 2026-12-20: no cut-off, she mocks them for it instead).</summary>
        public int KnockedOut { get; init; }
        /// <summary>They woke from passing out a moment ago (BarState.JustWokeUp).</summary>
        public bool JustWokeUp { get; init; }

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
        /// <summary>(Take 7: "You asked for something worse last time." on a calm refusal: "you asked for / ordered" is a quote
        /// too, checked like one; a drink named after it is <see cref="BentPurchase"/>'s.)</summary>
        static readonly Regex Quote = new Regex(
            @"\b(you (said|told me|promised|swore|claimed|called me|begged( me)?|bragged|boasted|asked( me)? for|ordered)|remember you (saying|telling me|swearing|promising|bragging|begging))\b", I);
        /// <summary>A habit of theirs: true only when a drink has been ordered twice tonight.</summary>
        static readonly Regex Habit = new Regex(
            @"\b(you(?:'ve|'re| are| have)? (?:always|never|usually)|always the same|as always|like always|same as always|every (?:single )?time|each time|as usual|your usual|the usual|same old)\b", I);
        static readonly Regex Twice = new Regex(@"\b(twice|second time|third time|(?:two|three|four) times)\b", I);
        static readonly Regex AgainWord = new Regex(@"\b(back again|once again|again)\b", I);
        /// <summary>"again" that claims no past: an order to do it again now ("Say it again, slower.", "Count your chips again")
        /// or the future ("it won't happen again"). Scripted lines say both (persona insult / lean_in / refuse_chips / won_big).</summary>
        static readonly Regex AgainNoPast = new Regex(
            @"(^|[.?,;]\s*)(?:(?:so|now|go on|well)\s*,?\s+)?(say|count|try|read|ask|check|tell|do|show|run)\b[^.?;]*$|\b(won'?t|will not|never|don'?t let (it|that))\s+(\w+\s+){0,2}$", I);
        /// <summary>"you're still ...": a state that has lasted (the words after it are checked).</summary>
        static readonly Regex StillClaim = new Regex(@"\b(?:you|you're|you are|you've|you have|who|he|he's|he is)\s+still\b((?:[^\w.?]+[\w']+){0,4})", I);

        static readonly HashSet<string> StateWords = new HashSet<string>
        {
            "here", "there", "standing", "sitting", "talking", "drinking", "awake", "waiting", "around", "alive", "going", "breathing",
            "upright", "conscious", "sober", "thirsty",
        };
        /// <summary>A drunk state: "you're still drunk / wobbling / seeing double" is true only when <see cref="TonightFacts.Buzz"/>
        /// says they've been drinking (take 7).</summary>
        static readonly HashSet<string> DrunkWords = new HashSet<string>
        {
            "drunk", "tipsy", "buzzed", "wasted", "legless", "swaying", "wobbling", "wobbly", "slurring", "seeing", "standing", "upright",
            "sloshed", "hammered", "plastered", "smashed", "drinking",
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
        /// <remarks>2026-12-20 owner: when she snaps (<see cref="TonightFacts.Snapping"/>) she may gaslight, so nothing is a
        /// claim then. Take 6 adds two bent facts: a drink named as their purchase that wasn't served (<see cref="BentPurchase"/>)
        /// and their compliment to her turned into one about them (<see cref="FlippedWords"/>).</remarks>
        public static (int At, string Text)? HistoryClaim(string say, TonightFacts f)
        {
            if (f.Snapping)
                return null;
            string s = say.Replace('’', '\'');
            var bent = BentPurchase(s, f) ?? FlippedWords(s, f);
            if (bent != null)
                return bent;
            var m = Invented.Match(s);
            if (m.Success && AboutThem(s, m.Index))   // ("I saw one last night" is hers)
                return (m.Index, m.Value);
            var ev = CasinoEvent(s, f) ?? KnockoutClaim(s, f);
            if (ev != null)
                return ev;
            foreach (Match q in Quote.Matches(s))
            {
                var content = ContentWords(After(s, q.Index + q.Length, 8));
                if (content.Count > 0 && !InHisWords(content, f))
                    return (q.Index, q.Value);
            }
            m = LastTime.Match(s);
            // (take 7: "No, darling. You asked for something worse last time." refusing his second Suds: on a refusal "last time"
            // is never a fact she has, whatever was ordered before)
            if (m.Success && (!f.DrinkBefore || f.Refusal != ""))
                return (m.Index, m.Value);
            m = Habit.Match(s);
            if (m.Success && !(f.AnyRepeat && f.Turns >= 2))
                return (m.Index, m.Value);
            m = Twice.Match(s);
            // (take 6: "I'm not wiping that twice" is about her: a "twice" claim is one in a sentence about them)
            if (m.Success && !f.AnyRepeat && AboutThem(s, m.Index))
                return (m.Index, m.Value);
            foreach (Match a in AgainWord.Matches(s))
            {
                if (!a.Value.StartsWith("back", StringComparison.OrdinalIgnoreCase) && AgainNoPast.IsMatch(s.Substring(0, a.Index)))
                    continue;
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
                // (take 7: "You're still dancing on the edge of oblivion" passed on its "on": a state is the word right after
                // "still" ("still here", "still standing"); "broke" within three words ("still can't afford")
                string first = next.Count > 0 ? next[0] : "";
                bool ok = f.Turns > 0 && (InHisWords(ContentWords(string.Join(" ", next)), f)
                    || StateWords.Contains(first)
                    || (f.Buzz != "" && DrunkWords.Contains(first))
                    || (f.Refusals.Contains("chips") && next.GetRange(0, Math.Min(3, next.Count)).Exists(w => BrokeWords.Contains(w))));
                if (!ok)
                    return (st.Index, st.Value.Trim());
            }
            return MadeUpPast(s, f);
        }

        // ------------------------------------------------------------------ casino events (take 7)

        /// <summary>A bet, a win or a loss: what happened at the tables.</summary>
        const string EventWord = @"(?:bets?|betting|wagers?|wagered|wins?|won(?!['’]t)|winnings|winning|winner|lost|losses|loss|losing|jackpots?|streak|busted|folded|cashed out|all in)";
        /// <summary>Where it happened.</summary>
        const string PlaceWord = @"(?:poker|roulette|blackjack|slots?|craps|tables?|wheel|cards|dealers?|casino floor|card room)";
        /// <summary>"your first bet", "your winnings", "his losing streak": their bet, win or loss.</summary>
        static readonly Regex TheirEvent = new Regex(@"\b(?:your|his)\s+(?:[a-z']+\s+){0,2}?(?:bets?|wagers?|wins?|winnings|losses|loss|jackpots?|streak)\b", I);
        /// <summary>"you lost", "you've just won", "you bet everything": something they did at the tables.</summary>
        static readonly Regex TheyDid = new Regex(
            @"\b(?:you|you've|you have|you'd|you had)\s+(?:just\s+|already\s+|finally\s+|really\s+)?(?:won(?!['’]t)|lost(?!\s+(?:your\s+(?:mind|marbles|touch|way|nerve|charm|edge)|me\b|track|count|interest))|wagered|folded|busted|gambled|cashed out|went all in|hit the jackpot|bet (?:it|everything|all|big|your|the|on))\b", I);
        /// <summary>"a rare win in the poker room", "lost it all at roulette": an event at a place (in one sentence).</summary>
        static readonly Regex EventAt = new Regex(
            @"\b" + EventWord + @"\b[^.?!;]{0,40}?\b(?:at|in|on|from)\s+(?:the\s+|that\s+|a\s+)?" + PlaceWord + @"\b", I);

        static readonly Regex EventStems = new Regex(
            @"\b(bets?|betting|wager\w*|wins?|won|winning\w*|winner|lost|lose|loses|losing|loss\w*|jackpots?|streak|bust\w*|fold\w*|cash\w*|broke|poker|roulette|blackjack|slots?|craps|tables?|wheel|cards?|dealers?)\b", I);

        /// <summary>
        /// A casino event of theirs that tonight doesn't show (2026-12-20 PC take 7, calm turns: "Pacifico. So bold, so reckless,
        /// just like your first bet tonight." on his first words; "a rare win in the poker room" to a compliment): their bet, win
        /// or loss ("your first bet", "you lost"), or a bet, win or loss at a table ("a win in the poker room"). True only when his
        /// words tonight or what the game told her (<see cref="TonightFacts.Recent"/>) have a bet, a win, a loss or a table in
        /// them ("I just lost everything at Roulette"). As (where it starts, the words), or null.
        /// </summary>
        public static (int At, string Text)? CasinoEvent(string say, TonightFacts f)
        {
            string s = say.Replace('’', '\'');
            Match? hit = null;
            foreach (var re in new[] { TheirEvent, TheyDid, EventAt })
            {
                var m = re.Match(s);
                if (m.Success && !InComparison(s, m.Index) && (hit == null || m.Index < hit.Index))
                    hit = m;
            }
            if (hit == null)
                return null;
            var told = new List<string>(f.Heard) { f.Now, f.Recent };
            foreach (var line in told)
                if (line != "" && EventStems.IsMatch(line))
                    return null;
            return (hit.Index, hit.Value);
        }

        // ------------------------------------------------------------------ the knockout (no cut-off, 2026-12-20)

        /// <summary>"you passed out", "face down on my bar", "your nap", "woke up": that they passed out (past forms only: "before
        /// you pass out" is a tease about now, not a claim).</summary>
        static readonly Regex Knockout = new Regex(
            @"\b(passed out|blacked out|face[- ]down (on|across|in)|face first (on|into)|fell asleep|dozed off|nodded off|woke up|you'?ve woken|napped"
            + @"|your (little )?(nap|snooze|beauty sleep)|snored|drooled|keeled over|collapsed|sleeping beauty|back from the dead|out cold)\b", I);

        /// <summary>
        /// A knockout tonight doesn't show: "you were face down on my bar five minutes ago" when they never passed out. True when
        /// they have (<see cref="TonightFacts.KnockedOut"/> or <see cref="TonightFacts.JustWokeUp"/>), on calm turns too: it's
        /// tonight's fact (the owner 2026-12-20). As (where it starts, the words), or null.
        /// </summary>
        public static (int At, string Text)? KnockoutClaim(string say, TonightFacts f)
        {
            if (f.KnockedOut > 0 || f.JustWokeUp)
                return null;
            var m = Knockout.Match(say.Replace('’', '\''));
            return m.Success && AboutThem(say, m.Index) ? (m.Index, m.Value) : null;
        }

        // ------------------------------------------------------------------ bent facts (take 6)

        /// <summary>Every drink name she might say, menu (not the "surprise me" kind) and off-menu, longest first, as one regex
        /// alternative (words with any non-letters between).</summary>
        static readonly string DrinkAlt = BuildDrinkAlt();

        static string BuildDrinkAlt()
        {
            var names = new List<string>();
            foreach (var row in SmuckoDome.Core.Casino.BarMenu.Aliases)
                foreach (var a in row)
                    if (Array.IndexOf(SmuckoDome.Core.Casino.BarMenu.Choice, a) < 0 && !names.Contains(a))
                        names.Add(a);
            foreach (var a in SmuckoDome.Core.Casino.BarMenu.OffMenu)
                if (Array.IndexOf(SmuckoDome.Core.Casino.BarMenu.NotDrinkInHerMouth, a) < 0 && !names.Contains(a))
                    names.Add(a);
            names.Sort((x, y) => y.Length.CompareTo(x.Length));
            var alts = new List<string>();
            foreach (var a in names)
                alts.Add(AliasRegex(a).ToString().Replace(@"\b", ""));
            return "(?:" + string.Join("|", alts) + ")";
        }

        static readonly string Det = @"(?:(?:a|an|the|that|this|your|his|their|another|those|these|two|three|four|five)\s+)?";
        /// <summary>"spent seventy chips on a whiskey sour", "paid for the Grandma", "wasted ... on Suds": a purchase.</summary>
        static readonly Regex SpentOn = new Regex(
            @"\b(spent|spends|spending|paid|pays|paying|blew|blown|wasted|wastes|wasting|threw away|dropped|dumped)\b[^.?;]{0,40}?\b(?:on|for)\s+" + Det + "(" + DrinkAlt + @")(?:['’]?s)?\b", I);
        /// <summary>"you bought / drank / had / ordered a Suds", "the man who downed two Grandmas".</summary>
        static readonly Regex HadDrink = new Regex(
            @"\b(?:you|you've|you have|you'd|who|he|he's|he has)\s+(?:just\s+|already\s+|finally\s+)?(bought|buys|drank|drink|downed|had|finished|got|ordered|orders|asked for|wanted|begged for)\s+" + Det + "(" + DrinkAlt + @")(?:['’]?s)?\b", I);

        /// <summary>
        /// A drink named as theirs that tonight doesn't back (2026-12-20 PC take 6: "Says the man who spent seventy chips on a
        /// whiskey sour", he was sent to the board for it): bought, drank, spent chips on a drink that wasn't served to them
        /// (<see cref="TonightFacts.Served"/>; an off-menu drink never is), or ordered / asked for one they never asked for
        /// (not in their words or orders tonight). As (where it starts, the words), or null.
        /// </summary>
        public static (int At, string Text)? BentPurchase(string say, TonightFacts f)
        {
            string s = say.Replace('’', '\'');
            foreach (Match m in SpentOn.Matches(s))
                if (!Served(m.Groups[2].Value, f))
                    return (m.Index, m.Value);
            foreach (Match m in HadDrink.Matches(s))
            {
                string verb = m.Groups[1].Value.ToLowerInvariant();
                bool asked = verb == "ordered" || verb == "orders" || verb == "asked for" || verb == "wanted" || verb == "begged for";
                if (asked ? !AskedFor(m.Groups[2].Value, f) : !Served(m.Groups[2].Value, f))
                    return (m.Index, m.Value);
            }
            return null;
        }

        static int MenuDrink(string name)
        {
            var named = SmuckoDome.Core.Casino.BarMenu.NamedIn(name);
            return named.Count > 0 ? named[0] : -1;
        }

        static bool Served(string name, TonightFacts f)
        {
            int d = MenuDrink(name);
            return d >= 0 && f.Served.Contains(d);
        }

        static bool AskedFor(string name, TonightFacts f)
        {
            int d = MenuDrink(name);
            if (d >= 0 && (f.Asked.Contains(d) || f.Drink == d))
                return true;
            string n = " " + Normalize(name) + " ";
            foreach (var line in f.Heard)
                if ((" " + Normalize(line) + " ").Contains(n))
                    return true;
            return (" " + Normalize(f.Now) + " ").Contains(n);
        }

        /// <summary>Their words about her: "you've got gorgeous eyes", "your eyes are gorgeous", "your gorgeous eyes" (adjective,
        /// noun).</summary>
        static readonly Regex TheyPraised = new Regex(
            @"\b(?:you'?ve got|you have|you got|you've|your)\s+(?:such\s+|really\s+|very\s+|so\s+)?([a-z]+)\s+([a-z]+)\b|\byour\s+([a-z]+)\s+(?:is|are|look|looks)\s+(?:so\s+|really\s+|very\s+)?([a-z]+)\b", I);

        /// <summary>
        /// Their words about her turned into words about them (2026-12-20 PC take 6: "Anyone ever tell you you've got gorgeous
        /// eyes?" came back as "someone who thinks their eyes are gorgeous"): her line gives "your / their / his" the noun and
        /// adjective they gave her ("your eyes are gorgeous", "their gorgeous eyes"). A cheap check, only that pair. As (where it
        /// starts, the words), or null.
        /// </summary>
        public static (int At, string Text)? FlippedWords(string say, TonightFacts f)
        {
            var pairs = new List<(string Adj, string Noun)>();
            var lines = new List<string>(f.Heard) { f.Now };
            foreach (var line in lines)
                foreach (Match m in TheyPraised.Matches(line.Replace('’', '\'')))
                {
                    if (m.Groups[1].Success)
                        pairs.Add((m.Groups[1].Value.ToLowerInvariant(), m.Groups[2].Value.ToLowerInvariant()));
                    else
                        pairs.Add((m.Groups[4].Value.ToLowerInvariant(), m.Groups[3].Value.ToLowerInvariant()));
                }
            foreach (var (adj, noun) in pairs)
            {
                if (adj.Length < 3 || noun.Length < 3 || SmallWords.Contains(adj) || SmallWords.Contains(noun) || Verbs.Contains(adj))
                    continue;
                string a = Regex.Escape(Stem(adj)) + @"\w*", n = Regex.Escape(Stem(noun)) + @"\w*";
                var flip = new Regex(@"\b(your|their|his)\s+(?:" + a + @"\s+" + n + "|" + n + @"\s+(?:is|are|look|looks|were|was)\s+(?:so\s+|really\s+|very\s+)?" + a + @")\b", I);
                var m = flip.Match(say.Replace('’', '\''));
                if (m.Success)
                    return (m.Index, m.Value);
            }
            return null;
        }

        static readonly Regex SentenceSpan = new Regex(@"[^.?]*[.?]+|[^.?]+$");

        static readonly Regex YouWords = new Regex(@"\b(you|your|you're|you've|you'd|you'll|yours|he|his|he's)\b", I);

        /// <summary>The sentence around <paramref name="at"/> is about them (you / your / he).</summary>
        static bool AboutThem(string s, int at)
        {
            foreach (Match m in SentenceSpan.Matches(s))
                if (at >= m.Index && at < m.Index + m.Length)
                    return YouWords.IsMatch(m.Value);
            return true;
        }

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
                // drop the clause from its comma to the sentence's end, keeping its stop. (A clause from the middle left nonsense: "you've got
                // the grace of someone who's just won, and lost their wallet" became "Oh, and lost their wallet."; 2026-12-22.)
                if (sentence.IndexOf(',', rel) > 0)
                {
                    if (spans.Count < 2)
                        return null;
                    string rest = Tidy(say.Substring(0, start) + say.Substring(end));
                    return Enough(rest) && !(end < say.Length && LeansBack.IsMatch(say.Substring(end))) ? rest : null;
                }
                int next = -1;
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
                if (spans.Count < 2 || (end < say.Length && LeansBack.IsMatch(say.Substring(end))))
                    return null;
                result = say.Substring(0, start) + say.Substring(end);
            }
            result = Tidy(result);
            return Enough(result) ? result : null;
        }

        static readonly Regex LeansBack = new Regex(@"^\W*(?:it|it's|its|that|that's|they|they're|them|he|he's|she|she's|which|still|because|and|but|or)\b", I);

        /// <summary>The sentence at <paramref name="k"/> can go: the next one doesn't lean on it ("Tell it to the ice. It's been waiting all
        /// night." kept only its second half; 2026-12-22).</summary>
        static bool CanGo(IReadOnlyList<string> parts, int k) => k + 1 >= parts.Count || !LeansBack.IsMatch(parts[k + 1]);

        /// <summary>Whether a cut kept the first sentence (a question back in front of it may go).</summary>
        public static bool KeepsFirst(string say, string cut)
        {
            foreach (var p in Sentences(say))
                if (!p.EndsWith("?", StringComparison.Ordinal))
                {
                    var w = WordsOf(p);
                    return Normalize(cut).Contains(string.Join(" ", w.GetRange(0, Math.Min(3, w.Count))));
                }
            return true;
        }

        /// <summary>What a cut leaves still says something: three words that aren't a question back ("My phone died?") or a drink.</summary>
        static bool Enough(string rest)
        {
            int n = 0;
            foreach (var p in Sentences(rest))
                if (!p.EndsWith("?", StringComparison.Ordinal) || WordCount(p) > 5)
                    n += ShapeWords(p).FindAll(w => w != "drink" && w != "n" && !Interjections.Contains(w)).Count;
            return n >= 3 || (n > 0 && SmuckoDome.Core.Casino.BarMenu.NamedIn(rest).Count > 0 && n >= 2);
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
        static readonly Regex HalfList = new Regex(@"\b(?:be|is|are|you're|it's|feel|look) (?:\w+ly )?[a-z]+, (?:\w+ly )?(?!(?:darling|sweetheart|sweetie|handsome|gorgeous|honey|sweet|then|too|though|now|tonight|again|really|right|honestly|actually|sir|lover|babe|sugar|doll|thanks|please|yes|no|isn|aren)\b)[a-z]+[.?]");
        /// <summary>"I don't it. I it.": a subject straight into its object.</summary>
        static readonly Regex VerbGone = new Regex(
            @"(?:^|[.?,;]\s*|\b(?:and|but|so|because)\s+)(?:(?:i|we|they)(?:\s+(?:don't|won't|can't|didn't|never|just|only|really|always|still))*|you\s+(?:don't|won't|can't|didn't|never|just|really|always))\s+(?:it|them|him|us|me|this place|the)\b(?!\s+(?:is|are|was)\b)", I);
        /// <summary>A sentence cut off before its point ("It was just.", "That was.", "How very.", "Like?"), or a tag question with
        /// nothing in front of it ("Suds. Oh, aren't you?"): 2026-12-22, the PC's live lines.</summary>
        static readonly Regex Unfinished = new Regex(
            @"(?:^|[.?]\s+)next time\s*[.?]|\b(?:just|because|if|while|such|how very|how of you|is only|was only)\s*[.?]|(?:^|[.?]\s+)(?:that|it|this|he|she|they|you|i|we)(?: (?:was|were|is|are|am|have|had|will|would|can)|'(?:s|re|m|ve|ll|d))\s*[.?]"
            + @"|(?:^|[.?]\s+)(?:like|and|or|but|you know(?: what)?)\s*\?(?=\s*$)|(?:^|[.?]\s+)(?:(?:oh|mm+|well),?\s+)?(?:aren't|isn't|don't|doesn't|didn't|haven't|wasn't|won't|can't) (?:you|it|they|we|i|he|she)\s*\?", I);
        /// <summary>"I'm afraid I only wear when I'm not being watched." (take 8: a verb that needs an object, straight into the next
        /// clause). "What do you wear when..." and "the dress I wear when..." have theirs in front.</summary>
        static readonly Regex MissingObject = new Regex(
            @"(?:^|[.?,;]\s*|\b(?:and|but|because|so|afraid|think|say|admit|promise)\s+)(?:i|you|we|they|he|she)\s+(?:(?:only|just|never|always|usually|rarely|even)\s+)*"
            + @"(?:wear|wears|wore|bring|brings|own|owns|need|needs|put|puts|buy|buys|bought|lack|lacks)\s+(?:when|while|because|unless|until|before|after)\b", I);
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
            // ("You'll be warm, slow.": a list that lost its end; "you said 'Ha. So, did you...": a quote that never closes)
            if (HalfList.IsMatch(s))
                return "half a list";
            if (Regex.Matches(s, @"(?<![\w])'(?=\w)").Count > Regex.Matches(s, @"(?<=[\w.?!,])'(?!\w)").Count)
                return "a quote that doesn't close";
            if (VerbGone.IsMatch(s))
                return "a verb is missing";
            if (Unfinished.IsMatch(s))
                return "an unfinished sentence";
            if (DanglingAdjective.IsMatch(s))
                return "an adjective without its noun";
            if (MissingObject.IsMatch(s))
                return "a verb without its object";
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

        /// <summary>A real farewell (2026-12-20 PC take 6: "The door's always open..." passed on "door"): goodnight / night,
        /// go / leave / off you go, see you, sleep, dream, bye, until... No "door", "home", "tomorrow", "out" any more. Take 8:
        /// "You're going to sing now?" passed on "going": going to do something isn't leaving, nor is "leave it", "what a night"
        /// or a song that goes on.</summary>
        static readonly Regex FarewellWords = new Regex(
            @"(?<!\ba )\bgood ?night\b|\bhave a good night\b|(?:^|[.?,]\s*)(?:night|nighty)\b|\bnight,? night\b|\b(?:goodbye|bye|farewell|run along|take care|sweet dreams"
            + @"|off (?:you go|with you|to bed)|(?:to|in) bed|see you(?! (?:have|had|like|think|brought|found|got|want|put))|see ya|sleep|sleeps|dreams?"
            + @"|(?<!\b(?:it|that|songs?|music|tables?|they|chips) )go(?! (?:to your|with|for|wrong|well|on(?!,? (?:then|home)))\b)"
            + @"|get going|going(?: (?:already|so soon|home|to bed|now|then|somewhere)\b|(?=\s*[.?,]))"
            + @"|(?:leave|leaves|leaving)(?! (?:it|that|the (?:song|music|jukebox|singing|choosing|pouring)|your (?:chips|glass|drink|money))\b)"
            + @"|(?:until|till) (?:next|tomorrow|then|you|we|i|the (?:moon|next|dark|sun|night)))\b", I);

        /// <summary>Says goodbye (2026-12-20 PC take 5: "Stay awhile. The moon's just rising."; take 6: "The door's always open,
        /// but only for those who remember how to look at me properly."): a real farewell word somewhere (night, go, leave, off
        /// you go, see you, sleep, dream, bye, until...).</summary>
        public static bool Farewell(string say) => FarewellWords.IsMatch(say.Replace('’', '\''));

        /// <summary>A goodbye may not open with "Mm." (take 6). The in-place fix is <see cref="StripInterjection"/>.</summary>
        public static bool MmOpener(string say) => OpenerOf(say) == "mm";

        // ------------------------------------------------------------------ a fresh opener in place (take 6)

        static readonly Regex SaysTheMan = new Regex(@"^\s*says the (man|guy|one|boy|fellow|gentleman|customer) (who|that)\b", I);
        static readonly Regex YouSaid = new Regex(@"^\s*you said\b", I);

        /// <summary>
        /// The line made to open differently, no LLM call (2026-12-20 PC take 6: both insult replies fell back to scripted
        /// lines after 2 retries for "you opened a recent line the same way", throwing away the comebacks). <paramref name="taken"/>
        /// says an opener was used lately. Tries, in order: the leading interjection cut ("Mm. ..."), "Says the man who" as
        /// "This from the man who", "You said" as "Funny, you said", the two sentences swapped, the first sentence dropped
        /// (4+ words left). Each must open freshly and read whole (not garbled, 3+ words). Returns the line (unchanged when its
        /// opener is fresh), or null when nothing works.
        /// </summary>
        public static string? FreshOpener(string say, Func<string, bool> taken)
        {
            if (!taken(OpenerOf(say)))
                return say;
            var tries = new List<string> { StripInterjection(say) };
            string t = say.Replace('’', '\'').Trim();
            if (SaysTheMan.IsMatch(t))
                tries.Add(SaysTheMan.Replace(t, m => "This from the " + m.Groups[1].Value.ToLowerInvariant() + " " + m.Groups[2].Value.ToLowerInvariant(), 1));
            if (YouSaid.IsMatch(t))
                tries.Add(YouSaid.Replace(t, "Funny, you said", 1));
            var parts = new List<string>();
            foreach (Match m in SentenceSpan.Matches(t))
                if (m.Value.Trim() != "")
                    parts.Add(m.Value.Trim());
            if (parts.Count == 2 && WordCount(parts[0]) >= 3 && WordCount(parts[1]) >= 3)
                tries.Add(Tidy(Ends(parts[1]) + " " + Ends(parts[0])));
            if (parts.Count >= 2)
            {
                string rest = Tidy(string.Join(" ", parts.GetRange(1, parts.Count - 1)));
                if (WordCount(rest) >= 4)
                    tries.Add(rest);
            }
            foreach (var c in tries)
                if (c != say && !TooShort(c) && Garbled(c) == null && !taken(OpenerOf(c)))
                    return c;
            return null;
        }

        static string Ends(string sentence) =>
            sentence.EndsWith(".", StringComparison.Ordinal) || sentence.EndsWith("?", StringComparison.Ordinal) ? sentence : sentence + ".";

        // ------------------------------------------------------------------ content words said again (take 6)

        /// <summary>Lines an uncommon noun or adjective may come once in (the line itself and the 5 before it; 2026-12-20 PC take 6:
        /// "fool" in #8 and #12, "persistent" in #8 and #18).</summary>
        public const int ContentWindow = 6;

        /// <summary>Words too common to count as a repeat: everyday nouns and adjectives, the bar's own words.</summary>
        static readonly HashSet<string> CommonWords = new HashSet<string>(
            ("time times night nights tonight evening today chip chips money drink drinks glass glasses board menu stool stools table tables "
            + "house bar place thing things people person man men woman women girl guy guys boy someone somebody anyone anybody nobody "
            + "everyone everybody life world hand hands face eyes eye heart mouth head luck game games bet bets card cards dealer dealers "
            + "wheel roulette blackjack poker slot slots good great better best bad worse worst little big small long short old new first "
            + "last next few many more most less least other others same such own sure real right wrong nice fine free full whole kind "
            + "sort lot lots bit way ways day days week year hour hours minute minutes moment second seconds home door name word words "
            + "choice order orders pour shot shots customer customers bartender price prices tip tips tab ice water bottle while "
            + "enough even ever never always still again already just only also very really quite rather maybe perhaps probably "
            + "almost course least yourself myself himself themselves something nothing anything everything though although because "
            + "before after since until unless whether which whose while where there here them they their those these this that "
            + "with without from into onto upon over under about above below between through around again against yours mine ours "
            + "theirs what when then than once twice please thank thanks okay yes yeah well sweet dear love lovely pretty")
            .Split(' '));

        /// <summary>The content words of a line that count for <see cref="RepeatedWord"/>: 4+ letters, not a common or small word,
        /// a verb (from the short list, -ed / -ing), an adverb (-ly), a drink, a pet name, a leaned-on word or the customer's name.</summary>
        static HashSet<string> RareWords(string say, string player = "")
        {
            var set = new HashSet<string>();
            string me = Normalize(player);
            foreach (var w in WordsOf(say))
            {
                if (w.Length < 4 || SmallWords.Contains(w) || ClaimSmall.Contains(w) || CommonWords.Contains(w) || Verbs.Contains(w)
                    || DrinkWordSet.Contains(w) || w == me || w.EndsWith("ly", StringComparison.Ordinal)
                    || (w.Length >= 5 && (w.EndsWith("ed", StringComparison.Ordinal) || w.EndsWith("ing", StringComparison.Ordinal)))
                    || Array.IndexOf(Overused, w) >= 0 || PetsIn(w).Count > 0 || char.IsDigit(w[0]) || Array.IndexOf(NumberWords, w) >= 0)
                    continue;
                set.Add(Stem(w));
            }
            return set;
        }

        /// <summary>An uncommon noun or adjective of <paramref name="say"/> that one of her last <see cref="ContentWindow"/> - 1
        /// lines has too ("fool" twice in 5 lines), not counting their words now (she may answer them in their words), or null.
        /// Returns the word as it's written in <paramref name="say"/>.</summary>
        public static string? RepeatedWord(string say, IReadOnlyList<string> own, string heard = "", string player = "")
        {
            var mine = RareWords(say, player);
            if (mine.Count == 0)
                return null;
            var his = new HashSet<string>();
            foreach (var w in WordsOf(heard))
                his.Add(Stem(w));
            var recent = new HashSet<string>();
            for (int i = Math.Max(0, own.Count - (ContentWindow - 1)); i < own.Count; i++)
                foreach (var w in RareWords(own[i], player))
                    recent.Add(w);
            foreach (var w in WordsOf(say))
                if (mine.Contains(Stem(w)) && recent.Contains(Stem(w)) && !his.Contains(Stem(w)))
                    return w;
            return null;
        }

        /// <summary>Words that can't be the noun after an adjective (<see cref="SwapWord"/>).</summary>
        static readonly HashSet<string> NotANoun = new HashSet<string>(
            ("when while because before after until till unless since though although if whether where who whom whose which why how "
            + "over under through around without within behind between against during across along near past off onto upon away back "
            + "tonight today again still already always never ever even only also anyway instead enough together alone once very quite "
            + "these those his her their our my mine yours each every both either neither").Split(' '));

        static readonly Regex AdjectiveEnd = new Regex(@"(?:ent|ant|ous|ful|less|ive|able|ible|ic|al|ish|ary|some|y)$", I);

        /// <summary>A word that reads as an adjective: by its ending, or one of the stand-in list's.</summary>
        static bool LooksAdjective(string w) =>
            AdjectiveEnd.IsMatch(w) || Array.IndexOf(PlainAdjectives, w.ToLowerInvariant()) >= 0;

        static readonly string[] PlainAdjectives = { "another", "bold", "brave", "cute", "broke", "desperate", "cruel", "sweet", "cheap", "loud", "grim", "bleak", "smug", "vain" };

        /// <summary>Stand-ins for the words she leans on (take 6), tried when the word can't just be dropped.</summary>
        static readonly Dictionary<string, string[]> Synonyms = new Dictionary<string, string[]>
        {
            ["fool"] = new[] { "clown", "dreamer" }, ["fools"] = new[] { "clowns", "dreamers" }, ["clown"] = new[] { "fool", "dreamer" },
            ["idiot"] = new[] { "clown", "fool" }, ["persistent"] = new[] { "stubborn", "relentless" }, ["stubborn"] = new[] { "persistent", "relentless" },
            ["predictable"] = new[] { "transparent", "easy to read" }, ["attentive"] = new[] { "devoted", "eager" }, ["adorable"] = new[] { "precious", "cute" },
            ["pathetic"] = new[] { "tragic", "sad" }, ["tragic"] = new[] { "pathetic", "sad" }, ["desperate"] = new[] { "hungry", "needy" },
            ["charming"] = new[] { "disarming", "cute" }, ["broke"] = new[] { "skint", "penniless" }, ["entitled"] = new[] { "spoiled", "presumptuous" },
            ["bold"] = new[] { "brave", "daring" }, ["brave"] = new[] { "bold", "daring" }, ["cute"] = new[] { "adorable", "precious" },
            ["gorgeous"] = new[] { "stunning", "lovely" }, ["darkness"] = new[] { "shadows", "dark" }, ["pride"] = new[] { "vanity", "ego" },
        };

        /// <summary>
        /// The line without the repeated word, no LLM call: an adjective right before another word is dropped ("persistent fool"
        /// -> "fool"); else a stand-in from a short list that she hasn't used lately either ("fool" -> "clown"). Null when neither
        /// gives a whole line (then a retry).
        /// </summary>
        public static string? SwapWord(string say, string word, IReadOnlyList<string> own, string heard = "", string player = "")
        {
            string s = say.Replace('’', '\'');
            var at = new Regex(@"\b" + Regex.Escape(word) + @"\b", I);
            var m = at.Match(s);
            if (!m.Success)
                return null;
            var tries = new List<string>();
            // an adjective before a noun: the next thing is a word (not a stop, a comma or the end)
            var after = Regex.Match(s.Substring(m.Index + m.Length), @"^\s+([A-Za-z']+)");
            // (take 8: "I only wear velvet when I'm not being watched." lost its "velvet": the word must look like an adjective and
            // the next one must be able to be its noun)
            if (after.Success && LooksAdjective(word) && !SmallWords.Contains(after.Groups[1].Value.ToLowerInvariant())
                && !Verbs.Contains(after.Groups[1].Value.ToLowerInvariant()) && !NotANoun.Contains(after.Groups[1].Value.ToLowerInvariant()))
                tries.Add(Tidy(s.Substring(0, m.Index) + s.Substring(m.Index + m.Length)));
            if (Synonyms.TryGetValue(word.ToLowerInvariant(), out var subs))
                foreach (var sub in subs)
                {
                    string w = char.IsUpper(word[0]) ? char.ToUpperInvariant(sub[0]) + sub.Substring(1) : sub;
                    tries.Add(s.Substring(0, m.Index) + w + s.Substring(m.Index + m.Length));
                }
            foreach (var c in tries)
                if (!TooShort(c) && Garbled(c) == null && RepeatedWord(c, own, heard, player) == null)
                    return Regex.Replace(c, @"\b(a)\s+(?=[aeiou])", "an ", I);
            return null;
        }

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

        /// <summary>Two sentences the other way round ("Suds, darling. Cold as a grave." -> "Cold as a grave. Suds, darling."), or null.</summary>
        public static string? SwapSentences(string say)
        {
            var parts = Sentences(say);
            if (parts.Count != 2 || WordCount(parts[1]) < 3)
                return null;
            // (just the name reads as a word to them there: "Your Suds.", "The Grandma.")
            string tail = Shape(parts[0]) != "drink" || parts[0].StartsWith("the ", StringComparison.OrdinalIgnoreCase) || parts[0].StartsWith("a ", StringComparison.OrdinalIgnoreCase) ? parts[0]
                : Normalize(parts[0]).Trim() == "grandma" ? "The " + parts[0] : "Your " + parts[0];
            string s = Tidy(Ends(parts[1]) + " " + Ends(tail));
            return Garbled(s) == null ? s : null;
        }

        /// <summary>"Another Hot Sauce Shot. Bold." -> "Hot Sauce Shot. Bold." (a menu drink right after it), else unchanged.</summary>
        public static string DropAnother(string say)
        {
            var m = Regex.Match(say, @"^\s*(?:(?:ah|oh|mm+|well|so)\b[.,]?\s+)?another\s+(?=\S)", I);
            if (!m.Success)
                return say;
            string rest = say.Substring(m.Length);
            return Shape(rest).StartsWith("drink", StringComparison.Ordinal) ? char.ToUpperInvariant(rest[0]) + rest.Substring(1) : say;
        }

        /// <summary>
        /// A tired opener ("Another Grandma. ...", "One more? ...", their name; <see cref="BadOpener"/>) fixed in place: the first
        /// sentence dropped (only the name, for a name) when what's left reads whole (3+ words, not broken) and opens freshly. Null when it can't be (a retry). Take 7:
        /// "Another Grandma. You're still dancing..." was kept after a retry for it.
        /// </summary>
        public static string? DropTiredOpener(string say, string player)
        {
            // (2026-12-22: "Ah, Rosa. ..." only lost its "Ah" in the clean-up, after this, and was the most common retry)
            var lead = Regex.Match(say, @"^\s*(?:ah+|oh+|mm+|well|so)\b[.,]?\s+", I);
            if (lead.Success && BadOpener(say.Substring(lead.Length), player))
                say = say.Substring(lead.Length);
            if (!BadOpener(say, player))
                return say;
            string t = say.Replace('’', '\'').Trim();
            if (player != "" && t.StartsWith(player, StringComparison.OrdinalIgnoreCase))
            {
                // their name first: just the name goes ("Vinny, the dealer is fine." -> "The dealer is fine.")
                string bare = Regex.Replace(t.Substring(player.Length), @"^[\s,.!?…:;-]+", "");
                if (bare == "" || TooShort(bare))
                    return null;
                bare = char.ToUpperInvariant(bare[0]) + bare.Substring(1);
                return Garbled(bare) != null || BadOpener(bare, player) ? null : bare;
            }
            var parts = new List<string>();
            foreach (Match m in SentenceSpan.Matches(say.Replace('’', '\'').Trim()))
                if (m.Value.Trim() != "")
                    parts.Add(m.Value.Trim());
            if (parts.Count < 2)
                return null;
            string rest = Tidy(string.Join(" ", parts.GetRange(1, parts.Count - 1)));
            return TooShort(rest) || Garbled(rest) != null || BadOpener(rest, player) ? null : rest;
        }
    }
}
