using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// What keeps her from telling the same joke all night (2026-12-22): a new angle for each line, dealt like a shuffled deck, and a
    /// cooldown on the words of her last lines to anyone. The cooldown is a logit bias on the line call, so it costs no prompt, no
    /// retry and never shows her the word she should leave alone.
    /// </summary>
    public sealed class Freshness
    {
        /// <summary>Her lines (to anyone) that cool words down, and how many words at most go in a request.</summary>
        public const int Lines = 14, MaxWords = 24;
        /// <summary>The bias for one use (it adds up, less for older lines), and the floor.</summary>
        public const double PerUse = 1.2, PerOpener = 1.8, Floor = -5.0, Never = -12.0;

        readonly GodotRng _rng;
        readonly List<string> _said = new List<string>();
        readonly Dictionary<string, List<string>> _decks = new Dictionary<string, List<string>>();

        public Freshness(GodotRng rng) { _rng = rng; }

        // Each makes a joke about them or their words, as her approved lines do (2026-12-22: the first deck asked for moods, "a soft
        // threat", "something from your centuries", and got moons and ghosts). Whole instructions, no label she could read out.
        static readonly string[] Order =
        {
            "Say what choosing this drink says about them.", "Doubt that they can handle it.", "Praise their taste in a way that isn't praise.", "Make fun of how they asked.",
            "Tell them what they'll be like after it.", "Say what kind of customer picks this.", "Be proud of the pour and not of the customer.", "Say which problem of theirs this drink is for.",
        };
        static readonly string[] Talk =
        {
            "Take their words literally.", "Turn what they said back on them.", "Agree, then take it back.", "Find the flaw in what they said.", "Answer honestly, so they're sorry they asked.",
            "Say what that tells you about them.", "Be unimpressed by it, for one good reason.", "Guess why they're really telling you.", "Offer help you clearly won't give.", "Compliment them and ruin it.",
        };
        /// <summary>A question gets its answer first (2026-12-22: "What's your name?" got jokes and no name).</summary>
        static readonly string[] Question =
        {
            "Answer it honestly, so they're sorry they asked.", "Answer it, then turn it on them.", "Answer it as if it were obvious.", "Answer it, and say why that's beyond them.",
            "Answer it in three words, then one dig.", "Answer it, then say what asking it says about them.",
        };
        static readonly string[] Thanks =
        {
            "Doubt that they mean it.", "Say how they could really thank you: a tip.", "Accept it and add one dig.", "Say what you'd do for a better tip.",
        };
        static readonly string[] Bye =
        {
            "Say who'll miss them, and it isn't you.", "One last dig, then goodnight.", "Doubt that they'll find the door.", "Say goodnight and how the room improves.",
        };

        /// <summary>The next angle for an intent (BartenderBrain.IntentOf, or "thanks"), "" none (an insult has its comeback shapes).</summary>
        public string Angle(string intent)
        {
            string[]? all = intent == "order" ? Order : intent == "question" ? Question : intent == "talk" || intent == "compliment" ? Talk : intent == "thanks" ? Thanks : intent == "goodbye" ? Bye : null;
            if (all == null)
                return "";
            string key = all == Talk ? "talk" : intent;
            if (!_decks.TryGetValue(key, out var deck) || deck.Count == 0)
            {
                string last = _decks.TryGetValue(key + " last", out var l) ? l[0] : "";
                deck = new List<string>(all);
                for (int i = deck.Count - 1; i > 0; i--)
                {
                    int j = _rng.RandiRange(0, i);
                    (deck[i], deck[j]) = (deck[j], deck[i]);
                }
                if (deck[deck.Count - 1] == last)
                    (deck[0], deck[deck.Count - 1]) = (deck[deck.Count - 1], deck[0]);
                _decks[key] = deck;
            }
            string a = deck[deck.Count - 1];
            deck.RemoveAt(deck.Count - 1);
            _decks[key + " last"] = new List<string> { a };
            return a;
        }

        readonly Dictionary<string, bool> _single = new Dictionary<string, bool>();

        /// <summary>Only the entries that are one token (asked once a word, a local call of about a millisecond); none when the
        /// server can't say.</summary>
        public async Task<List<KeyValuePair<string, double>>> WholeTokensAsync(List<KeyValuePair<string, double>> bias, ITokens tokens, CancellationToken ct)
        {
            var ask = new List<string>();
            foreach (var kv in bias)
                if (!_single.ContainsKey(kv.Key))
                    ask.Add(kv.Key);
            if (ask.Count > 0)
            {
                try
                {
                    var one = await tokens.SingleAsync(ask, ct).ConfigureAwait(false);
                    foreach (var a in ask)
                        _single[a] = one.Contains(a);
                }
                catch (Exception) when (!ct.IsCancellationRequested) { }
            }
            return bias.FindAll(kv => _single.TryGetValue(kv.Key, out bool s) && s);
        }

        /// <summary>Lines in which one picture is enough.</summary>
        public const int PictureWindow = 10;

        /// <summary>How many of her last <paramref name="n"/> lines had imagery or a comparison.</summary>
        public int Pictures(int n)
        {
            int c = 0;
            for (int i = Math.Max(0, _said.Count - n); i < _said.Count; i++)
                c += LineText.Picture(_said[i], "") != null ? 1 : 0;
            return c;
        }

        readonly List<string> _long = new List<string>();

        /// <summary>Her lines to anyone checked for a four-word phrase said again ("I've poured you the strong one", three times in a
        /// night on the PC).</summary>
        public const int PhraseLines = 80;
        public IReadOnlyList<string> PhrasesSaid => _long;

        /// <summary>How many of her last <paramref name="n"/> lines opened with this interjection ("mm").</summary>
        public int OpenedWith(string opener, int n)
        {
            int c = 0;
            for (int i = Math.Max(0, _said.Count - n); i < _said.Count; i++)
                c += LineText.OpenerOf(_said[i]) == opener ? 1 : 0;
            return c;
        }

        public void Said(string line)
        {
            _long.Add(line);
            if (_long.Count > PhraseLines)
                _long.RemoveAt(0);
            _said.Add(line);
            if (_said.Count > Lines)
                _said.RemoveAt(0);
        }

        /// <summary>The cooldown for the next line: token text -> bias. <paramref name="free"/> are words it must be able to say (their
        /// words now, the drink, the customer's name).</summary>
        /// <param name="never">Openings to keep off this time (their name, "Another", a drink's name for the third pour in a row): each
        /// was a retry before (2026-12-22, the PC: 69 of 332).</param>
        public List<KeyValuePair<string, double>> Cooldown(ICollection<string> free, ICollection<string>? never = null)
        {
            var heat = new Dictionary<string, double>();
            var open = new Dictionary<string, double>();
            for (int i = 0; i < _said.Count; i++)
            {
                double w = 0.5 + 0.5 * (i + 1) / _said.Count;   // (the newest counts double)
                foreach (var x in LineText.CoolWords(_said[i], free))
                    heat[x] = (heat.TryGetValue(x, out double h) ? h : 0) + w * PerUse;
                var m = Regex.Match(_said[i], @"^[A-Za-z]+");
                if (m.Success && !free.Contains(m.Value.ToLowerInvariant()))
                    open[m.Value] = (open.TryGetValue(m.Value, out double o) ? o : 0) + w * PerOpener;
            }
            var hot = new List<KeyValuePair<string, double>>(heat);
            hot.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            var bias = new List<KeyValuePair<string, double>>();
            // (the first word of a line has no space before it, so this only bites on the opening)
            if (never != null)
                foreach (var n in never)
                {
                    open.Remove(n);
                    bias.Add(new KeyValuePair<string, double>(n, Never));
                }
            // (pictures of the night are kept rare all the time, and further off after one)
            bool pictured = _said.Count > 0 && Pictures(PictureWindow) > 0;
            foreach (var w in LineText.ImageWords)
                if (!free.Contains(w))
                {
                    heat.Remove(w);
                    bias.Add(new KeyValuePair<string, double>(" " + w, pictured ? Floor : -2.0));
                }
            hot.RemoveAll(kv => !heat.ContainsKey(kv.Key));
            bias.Add(new KeyValuePair<string, double>("Like", Floor));   // (only as an opening: " like" is a verb too)
            foreach (var kv in open)
                bias.Add(new KeyValuePair<string, double>(kv.Key, Math.Max(Floor, -kv.Value)));
            for (int i = 0; i < hot.Count && i < MaxWords; i++)
            {
                double b = Math.Max(Floor, -hot[i].Value);
                bias.Add(new KeyValuePair<string, double>(" " + hot[i].Key, b));
                bias.Add(new KeyValuePair<string, double>(" " + char.ToUpperInvariant(hot[i].Key[0]) + hot[i].Key.Substring(1), b));
            }
            return bias;
        }
    }
}
