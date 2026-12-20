using System;
using System.Collections.Generic;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// The no-LLM bartender: the prerender tier's chat replies and every live tier's fallback (LLM down or timing out).
    /// A keyword intent picks the same actions the LLM would, then a line from persona "scripted" (each line is also
    /// pre-rendered, so fallback replies still have her voice). Lines rotate like a shuffled deck: nothing repeats until
    /// the set is used up, and never the same line twice in a row.
    /// </summary>
    public sealed class ScriptedBartender
    {
        static readonly string[] Bye = { "bye", "goodbye", "goodnight", "good night", "see you", "see ya", "later", "leaving", "im out", "i am out", "night night", "gotta go" };
        static readonly string[] Credit = { "tab", "credit", "free", "owe", "on the house", "loan", "spot me", "pay you back", "pay later", "lend" };
        static readonly string[] Order = { "drink", "pour", "beer", "whiskey", "whisky", "wine", "vodka", "gin", "rum", "tequila", "shot", "cocktail", "sour", "martini", "another", "get me", "can i get", "can i have", "ill have", "ill take", "give me", "one more", "refill", "strongest", "blood" };
        static readonly string[] Flirt = { "gorgeous", "beautiful", "pretty", "cute", "hot", "sexy", "love", "eyes", "date", "kiss", "amazing", "babe", "darling", "handsome", "stunning", "marry", "number" };
        static readonly string[] MyDrink = { "my drink", "another", "one more", "same again", "refill", "the usual", "my usual" };

        readonly Persona _p;
        readonly GodotRng _rng;
        readonly Dictionary<string, List<string>> _decks = new Dictionary<string, List<string>>();
        readonly Dictionary<string, string> _last = new Dictionary<string, string>();

        public ScriptedBartender(Persona persona, GodotRng rng)
        {
            _p = persona;
            _rng = rng;
        }

        static bool Has(string norm, string[] words)
        {
            foreach (var w in words)
                if ((" " + norm + " ").Contains(" " + w + " "))
                    return true;
            return false;
        }

        /// <summary>Saying goodbye?</summary>
        public static bool SaysBye(string text) => Has(LineText.Normalize(text.Replace("'", "")).Trim(), Bye);

        /// <summary>Asks for credit, a tab or something free?</summary>
        public static bool AsksCredit(string text) => Has(LineText.Normalize(text.Replace("'", "")).Trim(), Credit);

        /// <summary>Asks for a drink (any drink, on the menu or not)?</summary>
        public static bool AsksForDrink(string text) => Has(LineText.Normalize(text.Replace("'", "")).Trim(), Order);

        /// <summary>Insults or threatens her (the snap to annoyed).</summary>
        public static bool Insults(string text) => Has(LineText.Normalize(text.Replace("'", "")).Trim(), Insult);

        static readonly string[] Haggle = { "discount", "cheaper", "too expensive", "too much", "half price", "knock off", "rip off", "ripoff", "overpriced", "deal", "haggle", "for less", "special price", "how much" };
        static readonly string[] Push = { "hurry", "hurry up", "faster", "chop chop", "move it", "right now", "taking forever", "whats taking", "still waiting", "pay attention", "wake up", "come on", "not paying", "wont pay", "im not paying", "no tip", "not tipping", "make me", "do your job" };

        /// <summary>Haggles over a price.</summary>
        public static bool Haggles(string text) => Has(LineText.Normalize(text.Replace("'", "")).Trim(), Haggle);

        /// <summary>Pushes her around (hurry up, do your job) or refuses to pay / tip.</summary>
        public static bool Pushy(string text) => Has(AsksToMake.Replace(" " + LineText.Normalize(text.Replace("'", "")).Trim() + " ", " ").Trim(), Push);

        /// <summary>"make me something sad" / "make me a Suds" is an order, not pushing her (2026-12-20 PC take 5: it counted as
        /// pushy, and she answered with an eye roll). "Don't make me ask twice" still is.</summary>
        static readonly System.Text.RegularExpressions.Regex AsksToMake = new System.Text.RegularExpressions.Regex(
            @" make me (something|a|an|one|another|the|my|some|whatever|anything|your|us|me|drink) ");

        static readonly string[] Insult = { "lousy", "stupid", "ugly", "idiot", "hate you", "you suck", "worst", "terrible", "useless", "shut up", "old hag", "hag", "witch", "bitch", "boring", "slow", "dumb", "loser", "pathetic", "rude", "creepy", "gross" };

        /// <summary>The insult words in a line ("lousy", "slow"...), what she must not agree to (LineText.Concedes).</summary>
        public static List<string> InsultWords(string text)
        {
            string n = " " + LineText.Normalize(text.Replace("'", "")).Trim() + " ";
            var l = new List<string>();
            foreach (var w in Insult)
                if (n.Contains(" " + w + " "))
                    l.Add(w);
            return l;
        }

        static readonly string[] Praise = { "amazing", "incredible", "gorgeous", "beautiful", "stunning", "best", "great", "perfect", "wonderful", "lovely", "fantastic", "delicious", "awesome", "brilliant", "pretty", "cute", "sexy", "love", "loved", "good job", "nice job", "well done" };

        /// <summary>Pays her (or her drink) a compliment ("that last drink was incredible", "you're kind of amazing").</summary>
        public static bool Compliments(string text) => !Insults(text) && Has(LineText.Normalize(text.Replace("'", "")).Trim(), Praise);

        /// <summary>The action for a chat line, the same rules as the LLM's action prompt. Ordering is by talking
        /// (2026-12-20): a drink on the menu (Core Casino.BarMenu) is poured when they can pay for it (a free one always);
        /// asking for a drink that isn't on the menu gets "ask_menu" (her scripted "read the board" lines).</summary>
        public static string Intent(string text, BarState state)
        {
            string n = LineText.Normalize(text.Replace("'", "")).Trim();
            if (Has(n, Bye))
                return "none";
            int d = SmuckoDome.Core.Casino.BarMenu.Match(text);
            if (d >= 0)
            {
                int price = SmuckoDome.Core.Casino.BarRules.Drinks[d].Price;
                if (price == 0)
                    return "pour";
                if (Has(n, Credit) || (state.Chips >= 0 && state.Chips < price))
                    return "refuse";
                return "pour";
            }
            if (Has(n, Credit))
                return "refuse";
            if (state.LastOrder != "" && Has(n, MyDrink))
                return state.Chips == 0 ? "refuse" : "slide_drink";
            if (Has(n, Order))
            {
                if (state.Chips == 0)
                    return "refuse";
                return "ask_menu";
            }
            if (Has(n, Flirt))
                return "lean_in";
            return "wipe_glass";
        }

        /// <summary>Next line from a set ("scripted:pour", "event:won_big"); null when the set is empty.</summary>
        public string? Next(string key, LineSet? set)
        {
            if (set == null || set.Lines.Count == 0)
                return null;
            if (!_decks.TryGetValue(key, out var deck) || deck.Count == 0)
            {
                deck = new List<string>(set.Lines);
                for (int i = deck.Count - 1; i > 0; i--)
                {
                    int j = _rng.RandiRange(0, i);
                    (deck[i], deck[j]) = (deck[j], deck[i]);
                }
                if (deck.Count > 1 && _last.TryGetValue(key, out var last) && deck[deck.Count - 1] == last)
                    (deck[0], deck[deck.Count - 1]) = (deck[deck.Count - 1], deck[0]);
                _decks[key] = deck;
            }
            string line = deck[deck.Count - 1];
            deck.RemoveAt(deck.Count - 1);
            _last[key] = line;
            return line;
        }

        /// <summary>The reply with the AI off or failing: the keyword intent, then the same order plan as the live brain
        /// (BartenderBrain.Plan: the words' drink, off-menu asks order nothing, a drink that can't be served is refused up
        /// front with its reason's lines); an insult gets her "insult" comebacks (the body still wipes a glass).</summary>
        public BrainReply Reply(string text, BarState state, string why)
        {
            var plan = BartenderBrain.Plan(text, Intent(text, state), "", state);
            var r = plan.Action == "refuse" ? ForRefusal(plan.Refusal, why)
                : plan.Action == "wipe_glass" && Insults(text) && _p.Scripted.ContainsKey("insult") ? ForAction("insult", why) with { Action = "wipe_glass" }
                : ForAction(plan.Action, why);
            bool pours = plan.Action == "pour" || plan.Action == "slide_drink";
            return r with { Drink = pours && plan.Drink >= 0 ? SmuckoDome.Core.Casino.BarRules.Drinks[plan.Drink].Id : "", Refusal = plan.Refusal };
        }

        /// <summary>A refusal line for its reason ("chips", "cut", "cheat", "queued", "credit"): persona "refuse_&lt;reason&gt;",
        /// else "refuse". Also what the server says when an order she took fails after all (BarTalk).</summary>
        public BrainReply ForRefusal(string reason, string why)
        {
            string key = reason != "" && _p.Scripted.ContainsKey("refuse_" + reason) ? "refuse_" + reason : "refuse";
            return ForAction(key, why) with { Action = "refuse", Refusal = reason };
        }

        public BrainReply ForAction(string action, string why)
        {
            _p.Scripted.TryGetValue(action, out var set);
            string? line = Next("scripted:" + action, set);
            return new BrainReply
            {
                Say = line ?? "Mm.", Mood = set?.Mood ?? "sultry", Action = action, Fallback = why,
            };
        }

        /// <summary>A game-event bark (greet, won_big, lost_big, broke, order_ready, idle). Null for an unknown event.</summary>
        public BrainReply? Bark(string eventId)
        {
            if (!_p.Events.TryGetValue(eventId, out var set))
                return null;
            string? line = Next("event:" + eventId, set);
            if (line == null)
                return null;
            return new BrainReply { Say = line, Mood = set.Mood, Action = "none", Fallback = "event" };
        }

        /// <summary>Every scripted and event line: what the prerender step renders.</summary>
        public static List<string> AllLines(Persona p)
        {
            var all = new List<string>();
            foreach (var kv in p.Scripted)
                foreach (var l in kv.Value.Lines)
                    if (!all.Contains(l)) all.Add(l);
            foreach (var kv in p.Events)
                foreach (var l in kv.Value.Lines)
                    if (!all.Contains(l)) all.Add(l);
            return all;
        }
    }
}
