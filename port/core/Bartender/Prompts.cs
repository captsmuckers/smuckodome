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
        public long Tab { get; init; }
    }

    /// <summary>One remembered exchange. History is kept as actions, never her prose (halo: prose history makes the
    /// model narrate actions instead of picking them). Said is kept only for the repeat check.</summary>
    public sealed record HistoryEntry(string Heard, string Action, string Said);

    /// <summary>The two prompts of the split: a persona-free action picker (low temperature, JSON enum) and the persona
    /// line (high temperature), which is told what her body is doing. Ported from brain.py.</summary>
    public static class Prompts
    {
        public static readonly string ActionSystem =
            "You control the body of a bartender NPC in a casino game. Pick exactly one action for her " +
            "in response to the customer.\n" +
            "pour: the customer orders or asks for a drink and has chips to pay.\n" +
            "slide_drink: a drink was already poured for them (last order is set) and they want it, or they ask for 'another'.\n" +
            "refuse: they want credit, a tab, a free drink, or cannot pay (0 chips).\n" +
            "lean_in: they flirt or compliment her.\n" +
            "wipe_glass: small talk, complaints, insults, or anything else.\n" +
            "none: they say goodbye or leave.\n" +
            "Also name the drink they ask for, if it is on the menu (its id; \"\" if none or not on the menu). The menu: " +
            SmuckoDome.Core.Casino.BarMenu.Text() + "\n" +
            "Answer with JSON: {\"action\": \"...\", \"drink\": \"...\"}";

        /// <summary>brain.py _state_text: "customer: Vinny, chips: 420, last order: whiskey sour, recently: ..., unpaid tab: 50".</summary>
        public static string StateText(string player, BarState s)
        {
            var bits = new List<string> { "customer: " + player };
            if (s.Chips >= 0) bits.Add("chips: " + GdFormat.Str(s.Chips));
            if (s.LastOrder != "") bits.Add("last order: " + s.LastOrder);
            if (s.Recent != "") bits.Add("recently: " + s.Recent);
            if (s.Tab != 0) bits.Add("unpaid tab: " + GdFormat.Str(s.Tab));
            return string.Join(", ", bits);
        }

        /// <summary>Python repr() of a short string as brain.py printed it: single quotes unless the text has one.</summary>
        public static string Repr(string s)
        {
            if (s.Contains("'") && !s.Contains("\""))
                return "\"" + s.Replace("\\", "\\\\") + "\"";
            return "'" + s.Replace("\\", "\\\\").Replace("'", "\\'") + "'";
        }

        public static string HistoryText(IReadOnlyList<HistoryEntry> history, int turns)
        {
            string t = "";
            for (int i = System.Math.Max(0, history.Count - turns); i < history.Count; i++)
                t += "\n[earlier] customer said: " + Repr(history[i].Heard) + " -> you did: " + history[i].Action;
            return t;
        }

        public static string ActionUser(string player, BarState s, IReadOnlyList<HistoryEntry> h, int turns, string text)
            => StateText(player, s) + HistoryText(h, turns) + "\ncustomer says: " + Repr(text);

        public static string LineUser(string player, BarState s, IReadOnlyList<HistoryEntry> h, int turns, string text, string bodyDoes)
            => ActionUser(player, s, h, turns, text) + "\nWhat you do: " + bodyDoes;

        /// <summary>brain.py _persona_system: brief + style rules + the rotated example lines + the JSON instruction.</summary>
        public static string PersonaSystem(Persona p, IReadOnlyList<string> examples)
        {
            string sys = p.Brief.Replace("{name}", p.Name).Replace("{venue}", p.Venue) + " " + p.StyleRules;
            if (examples.Count > 0)
                sys += "\nThe kind of thing you say (never repeat these):\n- " + string.Join("\n- ", examples);
            sys += "\nAnswer with JSON: {\"say\": \"...\", \"mood\": one of " + string.Join("|", p.Moods) + "}";
            return sys;
        }

        /// <summary>The drink ids the action call may name, and "" (none).</summary>
        static List<string> DrinkIds()
        {
            var l = new List<string> { "" };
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
                ["drink"] = new GdDict<string, object?> { ["enum"] = Enum(DrinkIds()) },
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
        public static string ChatBody(string system, string user, GdDict<string, object?> schema, double temperature, int maxTokens, bool stream, int slot)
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
            return Json.Write(body);
        }
    }
}
