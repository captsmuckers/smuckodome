using System;
using System.Collections.Generic;
using System.Text;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// Ordering at LILITH'S by talking (the owner, 2026-12-20: no drink buttons; players order by push-to-talk or by typing
    /// to her, so they have to deal with her). The game server works out which drink a player asked for from their words
    /// (typed, or the speech-to-text of their voice) with this deterministic matcher, plus the drink her brain's action
    /// call names when the AI is live. Server-side only: what a client says is only words.
    /// </summary>
    public static class BarMenu
    {
        /// <summary>Words that name each drink (normalised: lower case, letters, digits and single spaces), in
        /// <see cref="BarRules.Drinks"/> order. Its own name and id come first.</summary>
        public static readonly string[][] Aliases =
        {
            new[] { "suds", "beer", "draft", "draught", "lager", "pint", "a cold one", "brewski", "tap beer" },
            new[] { "pacifico", "bottle of beer", "bottled beer", "beer bottle", "cerveza" },
            new[] { "bubbly", "champagne", "prosecco", "sparkling", "bubbles", "fizz", "cava" },
            new[] { "swamp juice", "swamp", "mystery drink", "mystery", "surprise me", "dealers choice", "bartenders choice", "your choice" },
            new[] { "hot sauce shot", "hot sauce", "hot shot", "fire shot", "spicy shot", "shot" },
            new[] { "moon milk", "moon", "milk", "something sad", "something sweet" },
            new[] { "the grandma", "grandma", "grandmas punch", "grandma punch", "granny", "strongest", "the strongest", "something strong" },
            new[] { "water", "h2o", "agua", "glass of water" },
            new[] { "coffee", "espresso", "latte", "cup of joe", "cappuccino" },
            new[] { "pickle juice", "pickle", "pickles", "brine" },
            new[] { "scratcher", "scratch card", "scratchcard", "scratchie", "scratch", "lottery ticket", "lotto", "ticket" },
        };

        /// <summary>Words that ask for the same again (with a last order: that drink).</summary>
        public static readonly string[] Again = { "another", "same again", "one more", "the usual", "my usual", "refill", "same thing", "another one" };

        /// <summary>Lower case, apostrophes dropped ("grandma's" -> "grandmas"), anything else not a letter or digit a
        /// space, spaces collapsed, padded with one space at each end.</summary>
        public static string Normalize(string text)
        {
            var sb = new StringBuilder(" ");
            bool space = true;
            foreach (char ch0 in text ?? "")
            {
                if (ch0 == '\'' || ch0 == '’')
                    continue;
                char ch = char.ToLowerInvariant(ch0);
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
                {
                    sb.Append(ch);
                    space = false;
                }
                else if (!space)
                {
                    sb.Append(' ');
                    space = true;
                }
            }
            if (!space)
                sb.Append(' ');
            return sb.ToString();
        }

        /// <summary>The drink a line names (<see cref="BarRules.Drinks"/> index), or -1: the alias that starts earliest in the
        /// words wins, a longer one on a tie ("hot sauce shot" over "shot"). Whole words only ("hotel" is not "hot").</summary>
        public static int Match(string text)
        {
            string n = Normalize(text);
            int best = -1, bestAt = int.MaxValue, bestLen = 0;
            for (int d = 0; d < Aliases.Length && d < BarRules.Drinks.Length; d++)
                foreach (var a in Aliases[d])
                {
                    int at = n.IndexOf(" " + a + " ", StringComparison.Ordinal);
                    if (at < 0)
                        continue;
                    if (at < bestAt || (at == bestAt && a.Length > bestLen))
                    {
                        best = d;
                        bestAt = at;
                        bestLen = a.Length;
                    }
                }
            return best;
        }

        /// <summary>The drink with this id ("suds") or name ("SUDS", "the grandma"), or -1.</summary>
        public static int ById(string idOrName)
        {
            string n = Normalize(idOrName).Trim();
            if (n == "")
                return -1;
            for (int d = 0; d < BarRules.Drinks.Length; d++)
                if (n == BarRules.Drinks[d].Id || n == Normalize(BarRules.Drinks[d].Name).Trim())
                    return d;
            return -1;
        }

        /// <summary>Asks for the same again?</summary>
        public static bool AsksAgain(string text)
        {
            string n = Normalize(text);
            foreach (var a in Again)
                if (n.Contains(" " + a + " "))
                    return true;
            return false;
        }

        /// <summary>
        /// The order in one exchange (the server, when her reply is ready), or -1 for none:
        /// <list type="bullet">
        /// <item>she refuses, points them at the board, or they're leaving (action "refuse" / "ask_menu" / "none"): nothing;</item>
        /// <item>the drink her brain named (live AI: the action call's "drink"), when it is on the menu;</item>
        /// <item>else the drink their words name (<see cref="Match"/>);</item>
        /// <item>else, asking for another (or her action "slide_drink") with a last order: that drink again.</item>
        /// </list>
        /// </summary>
        public static int Resolve(string heard, string action, string brainDrink, string lastOrder)
        {
            if (action == "refuse" || action == "none" || action == "ask_menu")
                return -1;
            int d = ById(brainDrink ?? "");
            if (d >= 0)
                return d;
            d = Match(heard ?? "");
            if (d >= 0)
                return d;
            if ((action == "slide_drink" || AsksAgain(heard ?? "")) && !string.IsNullOrEmpty(lastOrder))
                return ById(lastOrder);
            return -1;
        }

        /// <summary>The menu as her action call is told it: "suds (SUDS, 10 chips), ...".</summary>
        public static string Text()
        {
            var parts = new List<string>();
            foreach (var d in BarRules.Drinks)
                parts.Add(d.Id + " (" + d.Name + ", " + (d.Price == 0 ? "free" : d.Price + " chips") + ")");
            return string.Join(", ", parts);
        }

        /// <summary>The menu board's lines (the bar's wall): "SUDS  10" ... (FREE for no price).</summary>
        public static List<string> BoardLines()
        {
            var l = new List<string>();
            foreach (var d in BarRules.Drinks)
                l.Add(d.Name + "  " + (d.Price == 0 ? "FREE" : d.Price.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            return l;
        }
    }
}
