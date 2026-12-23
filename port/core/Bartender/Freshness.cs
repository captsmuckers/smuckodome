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
        public const int Lines = 14, MaxWords = 60;
        /// <summary>The bias for one use (it adds up, less for older lines), and the floor.</summary>
        public const double PerUse = 1.6, PerOpener = 1.8, Floor = -5.0, Never = -12.0;

        readonly GodotRng _rng;
        readonly List<string> _said = new List<string>();
        readonly Dictionary<string, List<string>> _decks = new Dictionary<string, List<string>>();

        public Freshness(GodotRng rng) { _rng = rng; }

        // (No vivid nouns: "a threat in velvet" gets her velvet.) Each is about her, the drink, the room or what they just said: things she knows. None asks for their past.
        static readonly string[] Order =
        {
            "judge the drink itself, not the drinker", "say what this drink does to people", "a mock toast", "a soft warning about the drink",
            "how you pour it, proud of your hands", "gossip about the drink as if it were a guest", "admit what you think of it", "a dare",
            "insult it fondly", "its colour, its cold or its smell",
        };
        static readonly string[] Talk =
        {
            "dry understatement", "a mock compliment", "something from your centuries", "a soft threat", "ask them something back", "bored honesty",
            "wicked advice", "an absurd comparison", "pretend to be touched", "boast about yourself", "blame the house", "a small confession of yours",
        };
        static readonly string[] Thanks =
        {
            "wave it off", "manners surprise you", "be briefly, suspiciously kind", "one dry sentence", "accept it as your due",
        };
        static readonly string[] Bye =
        {
            "a curse dressed as a blessing", "mock relief", "warn them about the dark outside", "let them dream of you", "be glad of the quiet",
        };

        /// <summary>The next angle for an intent (BartenderBrain.IntentOf, or "thanks"), "" none (an insult has its comeback shapes).</summary>
        public string Angle(string intent)
        {
            string[]? all = intent == "order" ? Order : intent == "question" || intent == "talk" || intent == "compliment" ? Talk : intent == "thanks" ? Thanks : intent == "goodbye" ? Bye : null;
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

        public void Said(string line)
        {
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
