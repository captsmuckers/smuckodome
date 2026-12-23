using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>What a customer's words have to do with what was said before (<see cref="LineText.TiesTo"/>).</summary>
    public enum Ties
    {
        /// <summary>Nothing: they've moved on (or said something whole), so her line call gets no earlier words.</summary>
        None,
        /// <summary>Unclear ("Are you any good?"): she gets the last exchange.</summary>
        Last,
        /// <summary>They mean the last thing said ("Why not?", "Is it yours?"): she gets it with her own reply.</summary>
        Back,
    }

    /// <summary>
    /// The subject checks (2026-12-22, the owner: she got stuck on the mirror for a couple of replies after he'd moved on to
    /// ordering). Every line call carried their last two lines whatever they said now, so a question stayed in the prompt for two
    /// more replies, and a 4B model answers what it's shown.
    /// </summary>
    public static partial class LineText
    {
        /// <summary>Small talk before the words that matter, and speech-to-text's fillers.</summary>
        static readonly Regex LeadIn = new Regex(
            @"^(?:(?:ok|okay|but|and|so|well|oh|um|uh|er|hm+|wait|hang on|hold on|hey|yeah|yes|no|right|alright|seriously|come on|wow|ha|lol|look|lilith|sorry|like i said) )+(?=\S)");

        static readonly Regex Dropped = new Regex(
            @"\b(?:never ?mind|forget (?:it|that|about it)|any ?ways?|moving on|change (?:of|the) subject|whatever|speaking of|by the way)\b");

        /// <summary>Whole lines that only make sense after another one.</summary>
        static readonly Regex Bare = new Regex(
            @"^(?:why|why not|why so \w+|why is that|how|how come|how so|how much|how many|how long|how old|really|really now|seriously|honestly|are you sure|you sure|since when|says who|for real|who|who is|when|where|what|what then|then what"
            + @"|which|which one|huh|pardon|sorry|excuse me|go on|tell me more|what else|who else|and then|is that so|no way|prove it|meaning|yes|no|yeah|nope|yep|maybe|i guess|i suppose|sure"
            + @"|do you|dont you|did you|didnt you|are you|arent you|were you|have you|can you|cant you|would you|you do|you did|you are|you dont|you didnt|you can|you cant|i do|i did|i dont|i can|i cant|i dont get it|i dont believe you|you wish|same|me too|you too|liar)$");

        /// <summary>Openers that hang on the line before ("Like when you eat?", "Anything from the eighties?", "Because of you?").</summary>
        static readonly Regex Hanging = new Regex(
            @"^(?:like|because|cause|any|anything|anyone|anybody|even|not even|not really|just|only|or|than|with|without|from|for|about|in|on|at|what about|how about|what do you mean|what does)\b");

        /// <summary>"It", "that", "them"... used for something else than the last thing said, taken out first.</summary>
        static readonly Regex Idle = new Regex(
            @"\b(?:hows it going|what time is it|(?:is )?its? (?:is |was |been )?(?:always |so |really |too |pretty |kinda |a bit |getting |all )*(?:my \w+|your \w+|loud|quiet|late|early|cold|hot|warm|raining|snowing|busy|dead|packed|friday|saturday|sunday|monday|tuesday|wednesday|thursday|tonight|time)"
            + @"|is it (?:always |usually |ever )?(?:this|that|so) \w+|(?:this|that) (?:place|bar|casino|town|guy|game|dealer|table|evening|morning|week)|this|that (?:hits the spot|does it)|thats (?:it|all|great|perfect|good|nice|better)|i think (?:that )?|did you know that"
            + @"|(?:one|some|any) of (?:them|those|these))\b");

        static readonly Regex PointsBack = new Regex(
            @"\b(?:it|its|itll|itd|that|thats|thatll|thatd|those|them|they|theyre|theyd|their|he|hes|him|his|she|shes|her)\b");

        static readonly Regex JustThanks = new Regex(
            @"^(?:(?:thanks?|thank you|thx|ta|cheers|perfect|great|good|nice|cool|lovely|ok|okay|wonderful|a lot|a bunch|so much|very much|much appreciated|appreciate it|thats|great|youre|the best|a star|a lifesaver|that|hits the spot|for (?:the|that) \w+(?: \w+){0,2}$|for (?:the|that) \w+|for that|lilith|darling|gorgeous|babe|love|mate|got|it|got it|yeah|oh|well|and|lovely|good stuff|my dear|dear)(?: |$))+$");

        static string Flat(string text) => string.Join(" ", Clauses(text)).Replace(" ?", "");

        /// <summary>Only a thank you ("Thanks, that hits the spot.").</summary>
        public static bool ThanksOnly(string text)
        {
            string t = Flat(text);
            return JustThanks.IsMatch(t) && Regex.IsMatch(t, @"\b(?:thank|thanks|thx|ta|cheers|perfect|great|appreciate\w*|lovely|wonderful|hits the spot)\b");
        }

        /// <summary>
        /// Whether their words now (which order nothing: the caller knows) still belong to the last exchange. An answer to "Why
        /// not?" needs it; one to "Do you like cats?" only gets pulled back by it.
        /// </summary>
        public static Ties TiesTo(string text, string lastHeard, string lastSaid = "")
        {
            string t = Flat(text);
            if (lastHeard == "" || t == "" || Dropped.IsMatch(t))
                return Ties.None;
            string core = LeadIn.Replace(t, "");
            if (Bare.IsMatch(t) || Bare.IsMatch(core) || core == "" || Regex.IsMatch(core, @"^(?:really|seriously|honestly)\b"))
                return Ties.Back;
            var mine = RareWords(t);
            mine.UnionWith(Subjects(t, ""));
            // (a word of the last exchange, theirs or hers: "Dead? You look alive to me.")
            var last = RareWords(Flat(lastHeard) + " " + Flat(lastSaid));
            last.UnionWith(Subjects(lastHeard, ""));
            foreach (var w in mine)
                if (last.Contains(w))
                    return Ties.Back;
            string bare = Idle.Replace(core, " ");
            if (Hanging.IsMatch(core) || PointsBack.IsMatch(bare))
                return Ties.Back;
            return mine.Count > 0 ? Ties.None : Ties.Last;
        }

        /// <summary>
        /// An order answered with little more than the drink's name ("Hot Sauce Shot.", "Bubbly. Mm.", "Suds, darling. Beer?") or
        /// their own words ("Suds. Never mind that."): fewer than two words of her own.
        /// </summary>
        public static bool BareOrder(string say, string heard)
        {
            var his = new HashSet<string>(ShapeWords(heard));
            if (his.Contains("what") || his.Contains("whats") || his.Contains("which"))
                return false;   // ("What's the strongest you pour?": the name is the answer)
            int own = 0;
            foreach (var w in RepeatForm(say).Split(' '))
                if (w != "" && w != "#" && !his.Contains(w) && !Interjections.Contains(w) && Array.IndexOf(OrderFiller, w) < 0)
                    own++;
            return own < 2;
        }

        static readonly string[] OrderFiller = { "a", "an", "the", "and", "then", "another", "again", "of", "course", "yes", "here", "your", "for", "you", "its", "is" };

        /// <summary>The first uncommon noun or adjective of <paramref name="say"/> whose stem is in <paramref name="stale"/> (a
        /// subject they've left), as (where it starts, the word), or null.</summary>
        public static (int At, string Word)? StaleSubject(string say, ICollection<string> stale)
        {
            if (stale.Count == 0)
                return null;
            foreach (Match m in Regex.Matches(say.Replace('’', '\''), @"[A-Za-z']+"))
                if (stale.Contains(Stem(Normalize(m.Value))))
                    return (m.Index, m.Value);
            return null;
        }

        static readonly Regex ThingInIng = new Regex(@"\b(?:the|that|this|those|these|a|your|my|any) ([a-z]{3,}ings?)\b");

        /// <summary>What a line of theirs is about, as word stems: its uncommon nouns ("mirror", "painting"), not adjectives, money
        /// or the tables (hers to tease them with all night).</summary>
        static HashSet<string> Subjects(string text, string player)
        {
            string t = Flat(text);
            var set = new HashSet<string>();
            foreach (var w in WordsOf(t))
                if (!LooksAdjective(w) && !FactWords.Contains(w) && !EventStems.IsMatch(w))
                    set.Add(Stem(w));
            set.IntersectWith(RareWords(t, player));
            set.RemoveWhere(w => SmallWords.Contains(w) || CommonWords.Contains(w) || ClaimSmall.Contains(w) || Verbs.Contains(w));   // ("whats", "tells")
            foreach (Match m in ThingInIng.Matches(t))
                if (!SmallWords.Contains(m.Groups[1].Value) && !CommonWords.Contains(m.Groups[1].Value) && !ClaimSmall.Contains(m.Groups[1].Value))
                    set.Add(Stem(m.Groups[1].Value));
            return set;
        }

        static readonly HashSet<string> NeverCool = new HashSet<string>(
            ("goodnight board menu credit vampire like love loves enjoy hope mean means care cares help helps thank seem seems start starts stop stops turn turns live lives serve serves drown try tries wait waits "
            + "smile win wins lose loses matter matters remember forget forgets sound sounds talk talks watch notice deserve").Split(' '));
        /// <summary>Not rare, but she leans on them.</summary>
        static readonly HashSet<string> Leaned = new HashSet<string>("still always never already again luck chips darling bold eager quaint sweet lovely house welcome predictable charming bet bets lovely".Split(' '));

        /// <summary>The words of a line that cool down after it (<see cref="Freshness"/>): the colourful ones (uncommon nouns and adjectives)
        /// and the few she leans on. Never a common verb or a small word: with "like" and "love" cooled, "Do you like it here?" got "I
        /// don't it. I it." on the PC (2026-12-22). Nor a drink, or a word in <paramref name="free"/>.</summary>
        public static IEnumerable<string> CoolWords(string say, ICollection<string> free)
        {
            var seen = new HashSet<string>();
            var rare = RareWords(say);
            foreach (var w in WordsOf(say))
                if ((Leaned.Contains(w) || (rare.Contains(Stem(w)) && !CommonWords.Contains(w) && !SmallWords.Contains(w) && !Verbs.Contains(w)))
                    && !NeverCool.Contains(w) && !DrinkWordSet.Contains(w) && !free.Contains(w) && seen.Add(w))
                    yield return w;
        }

        /// <summary>Their words name a thing of their own ("that painting", "the jukebox"), not just her.</summary>
        public static bool AboutAThing(string text) => Regex.IsMatch(Flat(text), @"\b(?:the|that|this|those|these|my)\b") && Subjects(text, "").Count > 0;

        /// <summary>
        /// The subjects they've left: the uncommon words of what they said in <paramref name="earlier"/>, not the ones in
        /// <paramref name="now"/> (their words now, and the last exchange when they're still on it).
        /// </summary>
        public static HashSet<string> LeftBehind(IEnumerable<string> earlier, string now, string player = "")
        {
            var set = new HashSet<string>();
            foreach (var l in earlier)
                set.UnionWith(Subjects(l, player));
            foreach (var w in WordsOf(now))
                set.Remove(Stem(w));
            return set;
        }
    }
}
