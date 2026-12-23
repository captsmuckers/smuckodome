using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>What the game tells her about the customer (brain.py _state_text input). Chips -1 = unknown.</summary>
    public sealed record BarState
    {
        public long Chips { get; init; } = -1;
        public string LastOrder { get; init; } = "";
        /// <summary>A short note on what just happened ("lost 300 at blackjack").</summary>
        public string Recent { get; init; } = "";
        /// <summary>Chips they've spent at the bar tonight (BarOrders.Tab: already paid). Told to her line only when it's
        /// relevant (they ask for credit or can't pay): 2026-12-20 PC take 2, "unpaid tab: N" in every prompt made her bring
        /// up what he "owes" in 10 of 15 lines.</summary>
        public long Tab { get; init; }
        /// <summary>Woke from passing out less than BarRules.JustWoke seconds ago (the server fills it: Unity BarTalk.StateOf).
        /// Her line mocks the nap, and a boozy order now gets an insult (the owner 2026-12-20: no cut-off, she mocks instead).</summary>
        public bool JustWokeUp { get; init; }
        /// <summary>How many times they've passed out at the bar tonight (buzz reached LEGLESS): tonight's fact, so "you were face
        /// down on my bar five minutes ago" is true even on a calm turn.</summary>
        public int KnockedOut { get; init; }
        /// <summary>Caught cheating today: no Grandma (BarOrders.Cheats).</summary>
        public bool Cheat { get; init; }
        /// <summary>Has an order waiting already (in BarOrders.Queue: the drink she's making has left the queue). One waiting
        /// order per player is allowed on top of the one she's making ("And a Suds while I wait" is taken, 2026-12-20 PC
        /// take 4, a decision); with one already waiting, the next is refused as "queued".</summary>
        public bool Waiting { get; init; }
        /// <summary>How drunk they are (BarRules.LevelNames: "SOBER" ... "LEGLESS"; "" unknown). Told to her line as material
        /// (2026-12-20 PC take 5: real facts instead of an invented past). The server fills it (Unity BarTalk.StateOf).</summary>
        public string Buzz { get; init; } = "";
    }

    /// <summary>One remembered exchange. History is kept as actions, never her prose (halo: prose history makes the
    /// model narrate actions instead of picking them). Said is kept only for the repeat check.</summary>
    /// <remarks>Drink (BarRules.Drinks index, -1 none) and Refusal ("" none) are what that exchange ordered: the facts her
    /// history claims are checked against (2026-12-20 PC take 5).</remarks>
    public sealed record HistoryEntry(string Heard, string Action, string Said, string Mood = "", int Drink = -1, string Refusal = "", int Also = -1);

    /// <summary>The two prompts of the split: a persona-free action picker (low temperature, JSON enum) and the persona
    /// line (high temperature), which is told what her body is doing. Ported from brain.py.</summary>
    public static class Prompts
    {
        public static readonly string ActionSystem =
            "You control the body of a bartender NPC in a casino game. Pick exactly one action for her " +
            "in response to the customer.\n" +
            "pour: the customer orders a drink from the menu (or leaves the choice to her) and has chips to pay.\n" +
            "slide_drink: a drink was already poured for them (last order is set) and they want it, or they ask for 'another'.\n" +
            "refuse: ONLY when they want credit, a tab or a free drink, or cannot pay for what they ordered. " +
            "Complaints about the dealers, the tables, cheating or their luck are NOT a refusal: that is wipe_glass.\n" +
            "ask_menu: they ask for a drink that is not on the menu (a whiskey sour, wine...): drink is null.\n" +
            "lean_in: they flirt or compliment her.\n" +
            "wipe_glass: small talk, complaints, insults, or anything else.\n" +
            "none: they say goodbye or leave.\n" +
            "drink: the menu drink she pours (its id), or null when she pours nothing. Only menu drinks exist. " +
            "If they leave the choice to her, she picks one: 'the strongest' is grandma, 'surprise me' is swamp, " +
            "'something sad' or 'something sweet' is moon. The menu: " + SmuckoDome.Core.Casino.BarMenu.Text() + "\n" +
            "Answer with JSON: {\"action\": \"...\", \"drink\": \"...\" or null}";

        /// <summary>brain.py _state_text: "customer: Vinny, chips: 420, last order: suds, recently: ...", plus ", paid for drinks
        /// tonight: 50 chips (all paid, nothing owed)" only when <paramref name="tab"/> (it's relevant: credit asked, can't pay).
        /// 2026-12-20 PC take 3: "spent at the bar tonight: 60" next to a credit ask came out as "Chips don't owe debts. The
        /// Grandma's already on your tab": it says plainly that nothing is owed.</summary>
        public static string StateText(string player, BarState s, bool tab = false, bool lastOrder = true)
        {
            var bits = new List<string> { "customer: " + player };
            if (s.Chips >= 0) bits.Add("chips: " + GdFormat.Str(s.Chips));
            // (2026-12-20 PC take 5: "last order: hot" in the line prompt made "Just a Suds, then." come out as "The hot sauce
            // shot again.": the line call gets it only when it's this exchange's drink or they ask what they ordered)
            if (s.LastOrder != "" && lastOrder) bits.Add("last order: " + s.LastOrder);
            if (s.Buzz != "") bits.Add("how drunk: " + s.Buzz.ToLowerInvariant());
            if (s.Recent != "") bits.Add("recently: " + s.Recent);
            if (tab && s.Tab != 0) bits.Add("paid for drinks tonight: " + GdFormat.Str(s.Tab) + " chips (all paid, nothing owed)");
            return string.Join(", ", bits);
        }

        /// <summary>Python repr() of a short string as brain.py printed it: single quotes unless the text has one.</summary>
        public static string Repr(string s)
        {
            if (s.Contains("'") && !s.Contains("\""))
                return "\"" + s.Replace("\\", "\\\\") + "\"";
            return "'" + s.Replace("\\", "\\\\").Replace("'", "\\'") + "'";
        }

        /// <summary>The last turns. The action call gets actions only (prose there makes the model narrate instead of
        /// pick); the line call (<paramref name="said"/>) also gets what she said last, so she doesn't echo the customer's last
        /// line back (2026-12-20 PC live test: her goodbye repeated the player's previous line in 2/2 runs). Only her last
        /// line: older ones made the prompt longer and she copied them (PC take 2); the brain checks her recent lines itself.</summary>
        public static string HistoryText(IReadOnlyList<HistoryEntry> history, int turns, bool said = false)
        {
            string t = "";
            for (int i = System.Math.Max(0, history.Count - turns); i < history.Count; i++)
            {
                t += "\n[earlier] customer said: " + Repr(history[i].Heard) + " -> you did: " + history[i].Action
                    + (history[i].Refusal != "" ? " (" + RefusalText(history[i].Refusal) + ")" : "");
                if (said && i == history.Count - 1 && history[i].Said != "")
                    t += ", you said: " + Repr(history[i].Said);
            }
            return t;
        }

        /// <summary>A refusal reason as the prompt says it.</summary>
        public static string RefusalText(string reason) => reason switch
        {
            "chips" => "they couldn't pay",
            "cheat" => "no Grandma for cheats",
            "queued" => "one already waiting",
            "credit" => "they asked for credit",
            _ => reason,
        };

        public static string ActionUser(string player, BarState s, IReadOnlyList<HistoryEntry> h, int turns, string text)
            => StateText(player, s) + HistoryText(h, turns) + "\ncustomer says: " + Repr(text);

        /// <summary>The line call's user message: the state, the last few turns (their words and her actions only), what her
        /// body does, then their words now, last and marked as the thing to answer, with the per-intent instruction
        /// (<paramref name="answer"/>, BartenderBrain.AnswerHint). 2026-12-20 PC take 4: with their words in the middle and her
        /// last line in the history, old context leaked into the answer.</summary>
        /// <param name="facts">Tonight's facts about them (BartenderBrain.FactsText): all she may claim about their past.</param>
        /// <param name="lastOrder">Show their last order (only when it's this exchange's drink or they ask what they ordered).</param>
        /// <param name="turns">Earlier exchanges shown: 0 once they've moved on (<see cref="Ties"/>), or she goes back to them.</param>
        /// <param name="chips">Their chip count too: only when it matters, or she reads it out to them (2026-12-22).</param>
        /// <param name="said">Her last reply too: only when their words are about it ("Really?").</param>
        public static string LineUser(string player, BarState s, IReadOnlyList<HistoryEntry> h, int turns, string text, string bodyDoes, bool tab = false, string answer = "",
            string facts = "", bool lastOrder = true, bool said = false, bool chips = true)
            => StateText(player, chips ? s : s with { Chips = -1 }, tab, lastOrder) + (facts != "" ? "\n" + facts : "") + HistoryText(h, turns, said) + "\nWhat you do: " + bodyDoes
                + "\nThey say now (answer this): " + Repr(text) + (answer != "" ? "\n" + answer : "");

        /// <summary>What she knows about a customer (2026-12-20 PC take 5: 6 of 20 lines invented a past: "You said that last week
        /// too", "just like last time" on a first order). In the system prompt, so it stays in llama-server's cached prefix.</summary>
        /// <remarks>2026-12-20 owner: the one exception is when she snaps (an insult, a credit ask, pushing her around): then
        /// she may gaslight, obviously ("That's not what you said last night..."). Take 6: she also mustn't bend tonight's facts
        /// ("spent seventy chips on a whiskey sour" he never got; "thinks their eyes are gorgeous" when he said hers).</remarks>
        public const string FactsRule =
            "Only tonight's facts are true: claim no past or bets they don't show (last time, again, always, you said), bend none; "
            + "tease with those. When you snap, you may gaslight: \"That's not what you said last night...\"";

        /// <summary>brain.py _persona_system: brief + style rules + the rotated example lines + the JSON instruction.</summary>
        public static string PersonaSystem(Persona p, IReadOnlyList<string> examples)
        {
            string sys = p.Brief.Replace("{name}", p.Name).Replace("{venue}", p.Venue) + " " + p.StyleRules;
            if (p.MoodRules != "")
                sys += " " + p.MoodRules;
            sys += " " + FactsRule;
            if (p.Tone.Count == 0 && examples.Count > 0)
                sys += "\nThe kind of thing you say (never repeat these):\n- " + string.Join("\n- ", examples);
            sys += "\nAnswer with JSON: {\"say\": \"...\", \"mood\": one of " + string.Join("|", p.Moods) + "}";
            return sys;
        }

        /// <summary>A few of the persona's tone pairs, in front of the line call's user message: they change with every answer, so they stay
        /// out of the cached system prompt.</summary>
        public static string ToneText(IReadOnlyList<(string Said, string Line)> pairs)
        {
            if (pairs.Count == 0)
                return "";
            string t = "Your tone, from other nights (new words now):";
            foreach (var (said, line) in pairs)
                t += "\n" + Repr(said) + " -> " + Repr(line);
            return t + "\n\n";
        }

        /// <summary>The drink ids the action call may name, or null (none).</summary>
        static List<object?> DrinkEnum()
        {
            var l = new List<object?> { null };
            foreach (var d in SmuckoDome.Core.Casino.BarRules.Drinks)
                l.Add(d.Id);
            return l;
        }

        static List<object?> Enum(IEnumerable<string> values)
        {
            var l = new List<object?>();
            foreach (var v in values) l.Add(v);
            return l;
        }

        public static GdDict<string, object?> ActionSchema(Persona p) => new GdDict<string, object?>
        {
            ["type"] = "object",
            ["properties"] = new GdDict<string, object?>
            {
                ["action"] = new GdDict<string, object?> { ["enum"] = Enum(p.Actions) },
                ["drink"] = new GdDict<string, object?> { ["enum"] = DrinkEnum() },
            },
            ["required"] = new List<object?> { "action" },
        };

        public static GdDict<string, object?> LineSchema(Persona p) => new GdDict<string, object?>
        {
            ["type"] = "object",
            ["properties"] = new GdDict<string, object?>
            {
                ["say"] = new GdDict<string, object?> { ["type"] = "string", ["maxLength"] = 220L },
                ["mood"] = new GdDict<string, object?> { ["enum"] = Enum(p.Moods) },
            },
            ["required"] = new List<object?> { "say", "mood" },
        };

        /// <summary>A llama-server /v1/chat/completions body: JSON-schema constrained, thinking off, prompt cache on,
        /// a fixed slot per call kind so each prefix stays cached.</summary>
        public static string ChatBody(string system, string user, GdDict<string, object?> schema, double temperature, int maxTokens, bool stream, int slot,
            IReadOnlyList<KeyValuePair<string, double>>? bias = null)
        {
            var body = new GdDict<string, object?>
            {
                ["id_slot"] = (long)slot,
                ["cache_prompt"] = true,
                ["messages"] = new List<object?>
                {
                    new GdDict<string, object?> { ["role"] = "system", ["content"] = system },
                    new GdDict<string, object?> { ["role"] = "user", ["content"] = user },
                },
                ["temperature"] = temperature,
                ["top_p"] = 0.95,
                ["max_tokens"] = (long)maxTokens,
                ["response_format"] = new GdDict<string, object?>
                {
                    ["type"] = "json_schema",
                    ["json_schema"] = new GdDict<string, object?> { ["name"] = "out", ["schema"] = schema },
                },
                ["chat_template_kwargs"] = new GdDict<string, object?> { ["enable_thinking"] = false },
                ["stream"] = stream,
            };
            if (bias != null && bias.Count > 0)
            {
                var l = new List<object?>();
                foreach (var kv in bias)
                    l.Add(new List<object?> { kv.Key, System.Math.Round(kv.Value, 2) });
                body["logit_bias"] = l;   // (llama-server takes words: every token of the text gets the bias)
            }
            return Json.Write(body);
        }
    }
}
