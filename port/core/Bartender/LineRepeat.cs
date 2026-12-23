using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// What she has said tonight, to anyone (2026-12-23): an opening, a three-word phrase, a whole sentence or one more "You're ..." rests for
    /// a while. Only a check on her finished line: her persona, her hints and her words stay as they were. (Three rounds that changed the
    /// prompt made her repeat herself less and sound less like herself.)
    /// </summary>
    public sealed class NightMemory
    {
        /// <summary>Lines an opening and a phrase rest for; lines a whole sentence or five words in a row do.</summary>
        public const int Rest = 20, LongRest = 80;
        /// <summary>At most this many of her last <see cref="YoureWindow"/> lines have a sentence that begins "You're".</summary>
        public const int YoureMax = 1, YoureWindow = 8;

        /// <summary>How most of her lines began or went on in the PC's 2560 lines of today's build ("so you" 71, "so you're" 57, "you're not even" 44,
        /// "darling you're" 34, "for someone who's" 32, "how about" 31, "so eager to" 30, "of course" 29, "such a" 26): a night starts as if
        /// they'd just been said.</summary>
        public static readonly string[] Stock =
        {
            "So you noticed.", "So you're back for more.", "How about a quiet one.", "Of course you did.", "Such a bold choice for someone who's broke.",
            "Always so eager to lose.", "Darling, you're not even trying.",
        };

        public NightMemory()
        {
            _said.AddRange(Stock);
        }

        /// <summary>Openings that are one token of her model (a bias on a word of several lands on its pieces and garbles others).</summary>
        static readonly HashSet<string> Whole = new HashSet<string>("So You Mm The A Such Always Still How Of Not Oh And I It Only That This Then Just What No Yes But".Split(' '));

        /// <summary>A light bias for the next line: the words her last lines opened with, and "You" while a "You're" rests. It never touches a
        /// word inside a sentence, so her words stay hers; it saves the retry.</summary>
        public List<KeyValuePair<string, double>> Openings()
        {
            var n = new Dictionary<string, int>();
            foreach (var l in Last(Rest))
            {
                var m = Regex.Match(l, @"^[A-Z][a-z]*");
                if (m.Success && Whole.Contains(m.Value))
                    n[m.Value] = n.TryGetValue(m.Value, out int k) ? k + 1 : 1;
            }
            var bias = new List<KeyValuePair<string, double>>();
            foreach (var kv in n)
                bias.Add(new KeyValuePair<string, double>(kv.Key, Math.Max(-3.0, -0.8 * kv.Value)));
            int youre = 0;
            foreach (var l in Last(YoureWindow))
                youre += LineText.BeginsYoure(l) ? 1 : 0;
            if (youre >= YoureMax)
                bias.Add(new KeyValuePair<string, double>(" You", -2.0));   // (a capital after a space: a later sentence)
            return bias;
        }

        readonly List<string> _said = new List<string>();
        public IReadOnlyList<string> Lines => _said;

        public void Said(string line)
        {
            _said.Add(line);
            if (_said.Count > LongRest)
                _said.RemoveAt(0);
        }

        IEnumerable<string> Last(int n)
        {
            for (int i = Math.Max(0, _said.Count - n); i < _said.Count; i++)
                yield return _said[i];
        }

        /// <summary>A sentence of it, or five words in a row, came tonight.</summary>
        public bool WordForWord(string say) => LineText.SaidBefore(say, _said);

        /// <summary>Why this line is too much like one she said lately (a reason for the retry), or null.</summary>
        public string? Tired(string say, string heard)
        {
            if (WordForWord(say))
                return BartenderBrain.SaidTonightWhy;
            string o = LineText.OpeningWords(say);
            var g = LineText.Threes(say, heard);
            int youre = 0, at = 0;
            foreach (var l in Last(Rest))
            {
                if (o != "" && LineText.OpeningWords(l) == o)
                    return BartenderBrain.OpeningRestsWhy;
                if (g.Overlaps(LineText.Threes(l, "")))
                    return BartenderBrain.PhraseRestsWhy;
                if (at++ >= Math.Min(_said.Count, Rest) - YoureWindow && LineText.BeginsYoure(l))
                    youre++;
            }
            return youre >= YoureMax && LineText.BeginsYoure(say) ? BartenderBrain.YoureRestsWhy : null;
        }
    }

    public static partial class LineText
    {
        static List<string> WithoutDrinks(string s)
        {
            var w = WordsOf(s);
            w.RemoveAll(x => DrinkWordSet.Contains(x) || x == "the");
            return w;
        }

        /// <summary>The first two words, drinks skipped ("Suds. So bold, ..." opens "so bold").</summary>
        public static string OpeningWords(string say)
        {
            var w = WithoutDrinks(say);
            return w.Count < 2 ? "" : w[0] + " " + w[1];
        }

        /// <summary>Three words in a row, with a real word among them, and not all of them theirs (<paramref name="heard"/>).</summary>
        public static HashSet<string> Threes(string say, string heard)
        {
            var w = WithoutDrinks(say);
            var his = new HashSet<string>(WordsOf(heard));
            var set = new HashSet<string>();
            for (int i = 0; i + 3 <= w.Count; i++)
            {
                var t = w.GetRange(i, 3);
                if (t.Exists(x => !SmallWords.Contains(x)) && !t.TrueForAll(x => his.Contains(x) || SmallWords.Contains(x)))
                    set.Add(string.Join(" ", t));
            }
            return set;
        }

        /// <summary>A sentence of it begins "You're" (not "You're welcome").</summary>
        public static bool BeginsYoure(string say) => Regex.IsMatch(say.Replace('’', '\''), @"(?:^|[.?]\s+)You're\b(?! (?:very )?welcome\b)");

        /// <summary>A whole sentence of <paramref name="said"/> again (three words and up, not just a drink), or five words in a row.</summary>
        public static bool SaidBefore(string say, IEnumerable<string> said)
        {
            if (SharesPhrase(say, said, LongPhraseWords) != null)
                return true;
            var mine = new HashSet<string>();
            foreach (var p in Sentences(say))
                if (WordCount(p) >= 3 && RepeatForm(p).Trim('#', ' ') != "" && ShapeWords(p).Exists(w => w != "drink" && w != "n" && !SmallWords.Contains(w)))
                    mine.Add(Normalize(p).Trim());
            foreach (var l in said)
                foreach (var p in Sentences(l))
                    if (mine.Contains(Normalize(p).Trim()))
                        return true;
            return false;
        }
    }
}
