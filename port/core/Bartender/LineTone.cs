using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// Dry, not poetic (2026-12-22, after the first variety round: "Like a ghost who forgot its own name, wandering off without a trace."
    /// to "My friend left without me."). Her approved lines are plain jokes about people; these checks keep the pictures of the night to
    /// one now and then, and her line hers: no hint read out, no order read back, nothing that isn't on the menu, nothing for free.
    /// </summary>
    public static partial class LineText
    {
        static readonly Regex Image = new Regex(
            @"\b(?:moon(?!\s+milk)\w*|blood\w*|bleed\w*|bled|shadow\w*|ghost\w*|silen\w+|velvet\w*|crimson|scarlet|candle\w*|flames?|graves?|tomb\w*|midnight|dream\w*|nightmare\w*|whisper\w*|abyss|void|ash|ashes|neon|smoke|sunsets?|sunrises?"
            + @"|stars?|starlight|dusk|dawn|veil|curse[ds]?|haunt\w*|darkness|embers?|storms?|souls?|eternity|eternal|oblivion|frost|mist|fog|heartbeats?|roses?|thorns?|petals?|moths?)\b", I);
        /// <summary>"like a ghost who ...", "as if the moon ...": a comparison. Not "like you", "you like it", "I like".</summary>
        static readonly Regex Simile = new Regex(@"(?:(?<!\b(?:i|you|we|they|i'd|you'd|don't|would|do|really|people|who) )\blike\s+(?:a|an|the|old|some|someone|something|it's|you're|they're|he's|she's|\w+ing)\b|\bas (?:if|though)\b|\bas \w+ as (?:a|an|the)\b)", I);

        /// <summary>The words that make a picture instead of a joke, for the cooldown.</summary>
        public static readonly string[] ImageWords =
        {
            "moon", "moonlight", "blood", "shadow", "shadows", "ghost", "ghosts", "silence", "silent", "velvet", "crimson", "candle", "flame", "grave", "midnight", "dream", "dreams", "whisper", "whispers",
            "void", "ash", "neon", "smoke", "sunset", "dawn", "dusk", "curse", "darkness", "soul", "souls", "storm", "mist", "regret", "regrets", "secrets", "secret",
        };

        /// <summary>Where her line turns to imagery or a comparison (not with their own word: "Do you believe in ghosts?"), or null.</summary>
        public static (int At, string Text)? Picture(string say, string heard)
        {
            string s = say.Replace('’', '\'');
            var his = new HashSet<string>();
            foreach (var w in WordsOf(heard))
                his.Add(Stem(w));
            Match? hit = null;
            foreach (Match m in Image.Matches(s))
                if (!his.Contains(Stem(Normalize(m.Value))))
                {
                    hit = m;
                    break;
                }
            var l = Simile.Match(s);
            if (l.Success && (hit == null || l.Index < hit.Index))
                hit = l;
            return hit == null ? ((int, string)?)null : (hit.Index, hit.Value);
        }

        static readonly Regex Free = new Regex(
            @"\b(?:no charge|(?:this|that|it|next|one|round|drinks?)(?:'s| is| are)? on me|on the house|free of charge|for free|my treat|i'?m buying|costs? you nothing|won'?t charge|(?:a|the|one|another|your) free (?:drink|one|round|refill|pour|shot|glass)|free (?:drinks?|refills?|rounds?|pours?))\b", I);

        /// <summary>She gives something away ("Ask for the last drink I served you, no charge."). A no in front of it is fine.</summary>
        public static (int At, string Text)? GivesAway(string say)
        {
            string s = say.Replace('’', '\'');
            foreach (Match m in Free.Matches(s))
            {
                int from = Math.Max(s.LastIndexOfAny(new[] { '.', '?', '!' }, Math.Max(0, m.Index - 1)), 0);
                if (!Regex.IsMatch(s.Substring(from, m.Index - from), @"\b(?:no|not|never|nothing|nobody|don't|isn't|wasn't|aren't|without|entitled|wants?|wanted|asking|beg|begging|expect|hoping|deserve|if)\b", I))
                    return (m.Index, m.Value);
            }
            return null;
        }

        /// <summary>A drink by a name nobody pours: "'Velvet Eclipse'", "the Midnight Blood", "Blood Moon" (two capitals, not one of
        /// <paramref name="names"/>), or a drink off the menu they didn't ask for.</summary>
        public static (int At, string Text)? InventedDrink(string say, string heard, string player)
        {
            string s = say.Replace('’', '\'');
            bool Menu(string t) => SmuckoDome.Core.Casino.BarMenu.NamedIn(t).Count > 0;
            foreach (Match m in Regex.Matches(s, @"(?<![\w])['‘""“]([A-Z][\w&' ]{2,30}?)['’""”](?![\w])"))
                if (!Menu(m.Value) && Regex.IsMatch(s, @"\b(?:board|menu|drink|pour|order|glass|try|served?)\b", I))
                    return (m.Index, m.Value);
            foreach (Match m in Regex.Matches(s, @"\b(?:the|a|an|my|our|some|order|try|have|pour|of)\s+([A-Z][a-z]+(?:\s+(?:&\s+|and\s+)?[A-Z][a-z]+)+)\b"))
                if (!Menu(m.Value) && m.Groups[1].Value.IndexOf(player == "" ? "\u0001" : player, StringComparison.OrdinalIgnoreCase) < 0 && !Regex.IsMatch(heard, Regex.Escape(m.Groups[1].Value), I))
                    return (m.Index, m.Value);
            string off = SmuckoDome.Core.Casino.BarMenu.OffMenuIn(s);
            if (off != "" && Regex.IsMatch(s, @"\b(?:have|pour\w*|order\w*|try|drink\w*|sip\w*|serve\w*|prefer|rather|glass of|bottle of|recommend|want|offer\w*|make you|get you|a|some)\s+(?:\w+\s+){0,3}" + Regex.Escape(off) + @"\b", I) && !(" " + Normalize(heard) + " ").Contains(" " + off + " "))
            {
                var at = AliasRegex(off).Match(s);
                return (at.Success ? at.Index : 0, off);
            }
            return null;
        }

        /// <summary>A sentence of hers that is their words read back ("The Swamp Juice, please. You're not wrong.", "I think I'm in love. So
        /// ..."): where it starts, or null. A question back in two or three words ("Fancy?") isn't one.</summary>
        public static (int At, string Text)? ReadsBack(string say, string heard)
        {
            var his = WordsOf(heard);
            if (his.Count < 2)
                return null;
            string all = " " + string.Join(" ", his) + " ";
            foreach (Match m in SentenceSpan.Matches(say))
            {
                var w = WordsOf(m.Value);
                bool order = w.Contains("please");
                bool asks = m.Value.TrimEnd().EndsWith("?", StringComparison.Ordinal);
                if ((asks && (w.Count < 3 || w.Count < his.Count)) || Shape(m.Value) == "drink")
                    continue;   // ("Fancy?", "Pretty please?", and the drink's name alone is how a pour opens)
                bool whole = w.Count == his.Count && !asks;   // ("You're beautiful." to "You're beautiful.")
                if (w.Count >= (order || whole ? 2 : 3) && all.Contains(" " + string.Join(" ", w) + " "))
                {
                    int at = m.Index;
                    while (at < say.Length && !char.IsLetter(say[at]))
                        at++;
                    return (at, m.Value.Trim());
                }
            }
            return null;
        }

        /// <summary>A pour that opens with the order read back ("The Moon Milk, then. ...", "A Bubbly, please. ..."): that sentence as just the
        /// drink's name.</summary>
        public static string OrderToName(string say, string heard, int drink)
        {
            var back = ReadsBack(say, heard);
            if (back == null || back.Value.At > 0 || !SmuckoDome.Core.Casino.BarMenu.NamedIn(back.Value.Text).Contains(drink))
                return say;
            string name = SmuckoDome.Core.Casino.BarMenu.Spoken(drink);
            return Tidy(char.ToUpperInvariant(name[0]) + name.Substring(1) + ". " + say.Substring(back.Value.Text.Length));
        }

        /// <summary>Opens with a bit of what they said as a question ("Fancy? ...", "A long week? ..."): how many of her lines began.</summary>
        public static bool AsksBack(string say, string heard)
        {
            var parts = Sentences(say);
            if (parts.Count < 2 || !parts[0].EndsWith("?", StringComparison.Ordinal))
                return false;
            var w = WordsOf(parts[0]);
            var his = new HashSet<string>();
            foreach (var x in WordsOf(heard))
                his.Add(Stem(x));
            return w.Count <= 6 && w.TrueForAll(x => SmallWords.Contains(x) || his.Contains(Stem(x)));
        }

        /// <summary>The line without that first question, or null when the rest is too little.</summary>
        public static string? DropAskBack(string say)
        {
            var parts = Sentences(say);
            string rest = Tidy(string.Join(" ", parts.GetRange(1, parts.Count - 1)));
            return WordCount(rest) < 4 || !CanGo(parts, 0) || Garbled(rest) != null ? null : rest;
        }

        static readonly HashSet<string> FrameHeads = new HashSet<string>(
            "youre youll youve youd thats its next always must you id ive im the because only just pour dont a another someone".Split(' '));

        /// <summary>
        /// The templates of a line: how each sentence sets off, without its drink ("You're not even trying." and "You're not from here." are
        /// both "youre not", "You're asking for ..." is "youre asking", "Next time, ..." is "next time"). A sentence of under four words has none, but "You're late."
        /// </summary>
        public static List<string> Frames(string say)
        {
            var l = new List<string>();
            foreach (var p in Sentences(say))
            {
                var w = WordsOf(p).ConvertAll(x => x.Replace("'", ""));
                w.RemoveAll(x => DrinkWordSet.Contains(x) || x == "darling" || Interjections.Contains(x));
                if (w.Count < 2 || !FrameHeads.Contains(w[0]) || (w[0] == "youre" ? w[1] == "welcome" : w.Count < 4))
                    continue;
                string f = w[0] + " " + w[1];
                if (!l.Contains(f))
                    l.Add(f);
            }
            return l;
        }

        /// <summary>Two texts about the same thing: an uncommon word in both.</summary>
        public static bool SameTalk(string a, string b)
        {
            var x = RareWords(a);
            x.UnionWith(ContentWords(a).ConvertAll(Stem));
            foreach (var w in ContentWords(b))
                if (x.Contains(Stem(w)))
                    return true;
            return false;
        }

        /// <summary>The line without the sentence whose template is <paramref name="resting"/>, or null when the rest is too little.</summary>
        public static string? DropFrame(string say, string resting)
        {
            var parts = Sentences(say);
            int k = parts.FindIndex(p => Frames(p).Contains(resting));
            if (k < 0 || parts.Count < 2 || !CanGo(parts, k))
                return null;
            parts.RemoveAt(k);
            string rest = Tidy(string.Join(" ", parts));
            return Enough(rest) && Garbled(rest) == null ? rest : null;
        }

        /// <summary>A five-word phrase of one of <paramref name="said"/>, or a whole sentence of it (three words and up: "That's a lovely
        /// shirt.", "You'd never manage it.").</summary>
        public static bool SaidBefore(string say, IEnumerable<string> said)
        {
            if (SharesPhrase(say, said, LongPhraseWords) != null)
                return true;
            var mine = new HashSet<string>();
            foreach (var p in Sentences(say))
                if (WordCount(p) >= 3 && Shape(p) != "drink")
                    mine.Add(Normalize(p).Trim());
            foreach (var l in said)
                foreach (var p in Sentences(l))
                    if (mine.Contains(Normalize(p).Trim()))
                        return true;
            return false;
        }

        /// <summary>The line without the sentence that was said before in one of <paramref name="said"/>, or the line.</summary>
        public static string DropSaid(string say, IEnumerable<string> said)
        {
            if (!SaidBefore(say, said))
                return say;
            var parts = Sentences(say);
            var keep = parts.FindAll(p => !SaidBefore(p, said));
            if (keep.Count == 0 || keep.Count == parts.Count)
                return say;
            for (int i = 0; i < parts.Count; i++)
                if (!keep.Contains(parts[i]) && !CanGo(parts, i))
                    return say;
            string rest = Tidy(string.Join(" ", keep));
            return TooShort(rest) || Garbled(rest) != null ? say : rest;
        }

        /// <summary>Tells about herself from outside ("Lilith's gaze lingers, sharp as a blade.").</summary>
        public static bool Narrates(string say, string name) => name != "" && Regex.IsMatch(say.Replace('’', '\''),
            @"\b" + Regex.Escape(name) + @"(?:'s\s+(?:gaze|eyes?|voice|smile|lips|hands?|fingers?|laugh)|\s+(?:smiles|leans|looks|smirks|sighs|pours|laughs|raises|tilts|wipes))\b", I);

        /// <summary>To a thank-you, nothing but "Thanks? You're welcome.": no joke in it.</summary>
        public static bool BareWelcome(string say, string heard)
        {
            if (!ThanksOnly(heard))
                return false;
            var his = new HashSet<string>(WordsOf(heard));
            return WordsOf(say).FindAll(w => !his.Contains(w) && Array.IndexOf(WelcomeWords, w) < 0 && !Interjections.Contains(w)).Count < 2;
        }

        static readonly string[] WelcomeWords = { "thanks", "thank", "you", "youre", "welcome", "very", "cheers", "anytime", "for", "the", "a", "so", "darling" };

        /// <summary>The hint said aloud ("Wicked advice: leave your shirt open."): a label with a colon, or four words in a row of
        /// <paramref name="angle"/>.</summary>
        public static (int At, string Text)? ReadsHint(string say, string angle)
        {
            var label = Regex.Match(say, @"^\s*[A-Z][a-z]+(?: [a-z]+){0,3}:\s");
            if (label.Success)
                return (0, label.Value.Trim());
            var a = WordsOf(angle);
            string s = " " + string.Join(" ", WordsOf(say)) + " ";
            for (int i = 0; i + 4 <= a.Count; i++)
            {
                string t = string.Join(" ", a.GetRange(i, 4));
                if (s.Contains(" " + t + " ") && a.GetRange(i, 4).Exists(w => !SmallWords.Contains(w)))
                    return (Math.Max(0, say.ToLowerInvariant().IndexOf(a[i], StringComparison.Ordinal)), t);
            }
            return null;
        }
    }
}
