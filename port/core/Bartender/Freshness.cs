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
        public const double PerUse = 1.2, PerOpener = 1.8, PerStart = 0.6, StartFloor = -2.5, Floor = -5.0, Never = -12.0;

        readonly GodotRng _rng;
        readonly List<string> _said = new List<string>();
        readonly Dictionary<string, List<string>> _decks = new Dictionary<string, List<string>>();

        public Freshness(GodotRng rng) { _rng = rng; }

        // Each makes a joke about them or their words, as her approved lines do (2026-12-22: the first deck asked for moods, "a soft
        // threat", "something from your centuries", and got moons and ghosts). Whole instructions, no label she could read out.
        // (An angle that names an outcome gets that outcome in the same words: "how they could really thank you: a tip" gave 56 tips in 1280
        // answers, "what they'll be like after it" gave "You'll be warm, slow." 21 times. So: what to do, never what to say. "" is none.)
        static readonly string[] Order =
        {
            "Doubt their taste.", "Doubt their nerve.", "Praise them so it isn't praise.", "Make fun of the way they said it.",
            "Be prouder of the glass than of the customer.", "Pretend to be impressed.", "Warn the drink about them.", "Wish them well without meaning it.", "Guess what went wrong today.", "Take it personally.", "",
            "", "",
        };
        static readonly string[] Talk =
        {
            "Take their words literally.", "Turn it back on them.", "Agree, then take it back.", "Find the flaw in it.",
            "Answer honestly, so they're sorry they spoke.", "Be unimpressed, for one good reason.", "Offer help you clearly won't give.", "Compliment them and ruin it.",
            "Blame them for it.", "Make it smaller than they think it is.", "Pretend to be moved.", "Give advice nobody should take.",
            "Tell them who might care.", "", "", "",
        };
        /// <summary>A question gets its answer first (2026-12-22: "What's your name?" got jokes and no name).</summary>
        static readonly string[] Question =
        {
            "Answer it honestly, so they're sorry they asked.", "Treat the answer as obvious.", "Answer it, then turn it on them.", "Answer it in three words, then one dig.",
            "Answer it and complain about it.", "Answer it with too much pride.", "Answer it, then change your mind.", "Answer it and lower their hopes.",
            "", "", "",
        };
        static readonly string[] Thanks =
        {
            "Doubt that they mean it.", "Accept it and add one dig.", "Say what you really did it for.", "Pretend it moved you.",
            "Be surprised that they know the word.", "Make it the last nice thing you say tonight.", "Correct their manners.", "Take all the credit.",
            "", "",
        };
        static readonly string[] Bye =
        {
            "Say who'll miss them.", "One last dig, then goodnight.", "Doubt that they'll find the door.", "Say goodnight and how the room improves.",
            "Make the goodnight sound final.", "Pretend you'll be lonely.", "", "",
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

        /// <summary>The next <paramref name="n"/> tone pairs, dealt like the angles; not one about what they're saying now (she'd copy it).</summary>
        public List<(string Said, string Line)> Tones(IReadOnlyList<(string Said, string Line)> all, int n, string now)
        {
            var l = new List<(string Said, string Line)>();
            for (int tries = 0; l.Count < n && l.Count < all.Count && tries < all.Count * 2; tries++)
            {
                if (_tones.Count == 0)
                {
                    for (int i = 0; i < all.Count; i++)
                        _tones.Add(i);
                    for (int i = _tones.Count - 1; i > 0; i--)
                    {
                        int j = _rng.RandiRange(0, i);
                        (_tones[i], _tones[j]) = (_tones[j], _tones[i]);
                    }
                }
                var t = all[_tones[_tones.Count - 1]];
                _tones.RemoveAt(_tones.Count - 1);
                if (!l.Contains(t) && !LineText.SameTalk(t.Said + " " + t.Line, now))
                    l.Add(t);
            }
            return l;
        }

        readonly List<int> _tones = new List<int>();

        /// <summary>Her lines to anyone in which a template rests ("You're not even ...", "Next time, ...", "You'll be ..."): by its shape
        /// (<see cref="LineText.Frames"/>), not its words.</summary>
        public const int FrameLines = 25;

        /// <summary>The first template of <paramref name="line"/> that's resting, or null.</summary>
        public string? Resting(string line)
        {
            foreach (var f in LineText.Frames(line))
                for (int i = Math.Max(0, _long.Count - FrameLines); i < _long.Count; i++)
                    if (LineText.Frames(_long[i]).Contains(f))
                        return f;
            return null;
        }

        /// <summary>What the model says to nearly everybody when nothing holds it back (the PC's batch: "You're not even trying to ..." 58 times in
        /// 1280, "You're asking ..." 45): a night starts with these said already, so they rest from the first customer on.</summary>
        public static readonly string[] Stock =
        {
            "You're asking for a lot tonight.", "You'll be warm, loud and sorry.", "That's the drink for quiet people.", "I'd say I'm impressed, but I'm not.", "Always a good choice for someone like you.",
            "Next time, bring a better excuse.", "You're just here to steal my attention.", "I'll pour you a glass of nothing.", "You're late.", "You're not the first to ask.", "You're not even trying to impress me.",
        };

        public void StartNight()
        {
            foreach (var l in Stock)
                Said(l);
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
            var starts = new Dictionary<string, double>();
            for (int i = 0; i < _said.Count; i++)
            {
                double w = 0.5 + 0.5 * (i + 1) / _said.Count;   // (the newest counts double)
                foreach (var x in LineText.CoolWords(_said[i], free))
                    heat[x] = (heat.TryGetValue(x, out double h) ? h : 0) + w * PerUse;
                // (a capital after a space starts a later sentence: " Next", " Always", " You")
                foreach (Match later in Regex.Matches(_said[i], @"(?<=[.?] )[A-Z][a-z]+"))
                    if (!free.Contains(later.Value.ToLowerInvariant()) && later.Value != "I")
                        starts[later.Value] = (starts.TryGetValue(later.Value, out double st) ? st : 0) + w * PerStart;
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
            // (her crutch, always: "You're not even ...". Nothing needs the word)
            if (!free.Contains("even"))
                bias.Add(new KeyValuePair<string, double>(" even", -4.0));
            foreach (var kv in starts)
                bias.Add(new KeyValuePair<string, double>(" " + kv.Key, Math.Max(StartFloor, -kv.Value)));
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
