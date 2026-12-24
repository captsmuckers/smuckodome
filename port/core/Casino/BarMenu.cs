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
            new[] { "moon milk", "milk", "something sad", "something sweet" },
            new[] { "the grandma", "grandma", "grandmas punch", "grandma punch", "granny", "strongest", "the strongest", "something strong" },
            new[] { "water", "h2o", "agua", "glass of water" },
            new[] { "coffee", "espresso", "latte", "cup of joe", "cappuccino" },
            new[] { "pickle juice", "pickle", "pickles", "brine" },
            new[] { "scratcher", "scratch card", "scratchcard", "scratchie", "lottery ticket", "lotto", "scratch ticket" },
        };

        /// <summary>Phrases that contain a drink word but don't order one ("I'll take a shot at blackjack", "in a pickle"):
        /// blanked out before matching (2026-12-20 PC take 2 code reading). Normalised like <see cref="Normalize"/>.</summary>
        public static readonly string[] NotOrders =
        {
            "shot at", "give it a shot", "long shot", "big shot", "cheap shot", "shot in the dark", "call the shots",
            "calling the shots", "shot down", "mug shot", "parting shot", "your shot", "my shot", "take a shot at",
            "in a pickle", "crying over spilled milk", "spilt milk", "milk it", "milking", "over the moon", "the moon",
            "water under the bridge", "in hot water", "hot water", "cold water", "wake up and smell the coffee",
            "throw in the towel", "my choice", "no choice", "strongest hand", "strongest player",
        };

        /// <summary>Drinks that are not on the menu (normalised words): an ask that names one of these and no menu drink orders
        /// nothing and gets her "read the board" (action ask_menu). 2026-12-20 PC take 2: "whiskey sour" quietly became SUDS
        /// because the brain's drink call filled the gap.</summary>
        public static readonly string[] OffMenu =
        {
            "whiskey", "whisky", "bourbon", "scotch", "rye", "vodka", "gin", "rum", "tequila", "mezcal", "brandy", "cognac",
            "absinthe", "sake", "soju", "wine", "red wine", "white wine", "merlot", "chardonnay", "sangria",
            "martini", "margarita", "mojito", "cosmo", "cosmopolitan", "daiquiri", "sour", "whiskey sour", "old fashioned",
            "negroni", "manhattan", "mai tai", "pina colada", "long island", "bloody mary", "mimosa", "spritz", "aperol",
            "cider", "stout", "ipa", "soda", "cola", "coke", "pepsi", "sprite", "lemonade", "orange juice", "tea", "milkshake",
            "smoothie", "blood", "a glass of blood", "energy drink", "red bull", "hot chocolate",
        };

        /// <summary>Off-menu words she uses for other things ("a sour face", "blood", "tea" as gossip): not counted as her
        /// naming an off-menu drink (<see cref="OffMenuIn"/>).</summary>
        public static readonly string[] NotDrinkInHerMouth = { "sour", "blood", "a glass of blood", "tea", "rye", "stout", "soda", "port" };

        /// <summary>The off-menu drink a line of hers names ("I pour bourbon"), or "".</summary>
        public static string OffMenuIn(string line)
        {
            string n = Blank(Normalize(line)), best = "";
            foreach (var w in OffMenu)
                if (w.Length > best.Length && Array.IndexOf(NotDrinkInHerMouth, w) < 0 && HasWord(n, w))
                    best = w;
            return best;
        }

        /// <summary>Aliases that leave the choice to her or describe a drink without naming it: they order (from a customer)
        /// but don't count as her naming the drink in her line (<see cref="NamedIn"/>).</summary>
        public static readonly string[] Choice =
        {
            "surprise me", "dealers choice", "bartenders choice", "your choice", "mystery drink", "mystery", "something sad",
            "something sweet", "strongest", "the strongest", "something strong", "shot", "a cold one", "bubbles", "fizz", "sparkling",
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
            string n = Blank(Normalize(text));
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

        /// <summary>What may stand between two drinks of one order ("a beer <c>and then a</c> shot"); it needs one of the joiners.</summary>
        static readonly HashSet<string> Between = new HashSet<string>(
            ("and plus with also then n a an the some one please uh um er oh maybe can could i ill have take get want me give bring pour grab for my "
            + "friend buddy glass shot cup pint bottle of to go on side as well too").Split(' '));
        static readonly string[] Joiners = { "and", "plus", "with", "also", "then", "n" };

        /// <summary>
        /// The second drink of one order ("a beer and a shot" is both; 2026-12-22), or -1: the next menu drink after the one
        /// <see cref="Match"/> finds, joined to it by "and", "plus", "with", "then"... or a comma and nothing but small words. "A beer or a
        /// shot", "a beer, no, a shot" and a drink talked about are one order.
        /// </summary>
        public static int MatchSecond(string text)
        {
            int first = Match(text);
            if (first < 0)
                return -1;
            string n = Blank(Normalize((text ?? "").Replace(",", " commajoin ").Replace("&", " and ")));
            var hits = new List<(int At, int End, int D)>();
            for (int d = 0; d < Aliases.Length && d < BarRules.Drinks.Length; d++)
                foreach (var a in Aliases[d])
                {
                    string k = " " + a + " ";
                    for (int at = n.IndexOf(k, StringComparison.Ordinal); at >= 0; at = n.IndexOf(k, at + 1, StringComparison.Ordinal))
                        if (!(a == "shot" && string.CompareOrdinal(n, at + k.Length, "of ", 0, 3) == 0))   // ("a shot of coffee" is a coffee)
                            hits.Add((at, at + k.Length, d));
                }
            hits.RemoveAll(h => hits.Exists(o => o.At <= h.At && o.End >= h.End && o.End - o.At > h.End - h.At));
            hits.Sort((x, y) => x.At.CompareTo(y.At));
            int from = hits.FindIndex(h => h.D == first);
            for (int i = from; i >= 0 && i + 1 < hits.Count; i++)
            {
                if (hits[i + 1].At + 1 < hits[i].End)
                    return -1;
                var mid = n.Substring(hits[i].End - 1, hits[i + 1].At + 1 - (hits[i].End - 1)).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                bool joined = false;
                foreach (var w in mid)
                {
                    if (w == "commajoin" || Array.IndexOf(Joiners, w) >= 0)
                        joined = true;
                    else if (!Between.Contains(w))
                        return -1;
                }
                if (hits[i + 1].D != first)
                    return joined ? hits[i + 1].D : -1;
            }
            return -1;
        }

        /// <summary>"Thanks for the beer" doesn't order another (2026-12-22).</summary>
        static readonly System.Text.RegularExpressions.Regex ThanksFor = ThanksForRegex();

        static System.Text.RegularExpressions.Regex ThanksForRegex()
        {
            var all = new List<string>();
            foreach (var row in Aliases)
                all.AddRange(row);
            all.Sort((x, y) => y.Length.CompareTo(x.Length));
            return new System.Text.RegularExpressions.Regex(@"(?<= )((?:thanks|thank you|cheers)(?: \w+){0,2} for (?:the|that|this|my) )(" + string.Join("|", all) + ")(?= )");
        }

        /// <summary>The normalised text with every <see cref="NotOrders"/> phrase blanked out.</summary>
        static string Blank(string n)
        {
            n = ThanksFor.Replace(n, m => m.Groups[1].Value + new string('_', m.Groups[2].Length));
            n = n.Replace(" moon milk ", " moon_milk ");   // ("Moon Milk. It won't help.": not "milk it"; 2026-12-22)
            foreach (var p in NotOrders)
            {
                string k = " " + p + " ";
                int at;
                while ((at = n.IndexOf(k, StringComparison.Ordinal)) >= 0)
                    n = n.Substring(0, at) + " " + new string('_', p.Length) + " " + n.Substring(at + k.Length);
            }
            n = n.Replace(" moon_milk ", " moon milk ");
            return n;
        }

        static bool HasWord(string n, string w) => n.IndexOf(" " + w + " ", StringComparison.Ordinal) >= 0;

        /// <summary>The off-menu drink a line names ("whiskey sour"), or "" (longest one first).</summary>
        public static string OffMenuDrink(string text)
        {
            string n = Blank(Normalize(text)), best = "";
            foreach (var w in OffMenu)
                if (w.Length > best.Length && HasWord(n, w))
                    best = w;
            return best;
        }

        /// <summary>Asks for a drink that isn't on the menu (names an off-menu drink and no menu drink)?</summary>
        public static bool AsksOffMenu(string text) => Match(text) < 0 && OffMenuDrink(text) != "";

        /// <summary>
        /// The menu drinks a line of hers names (her line, not a customer's: the <see cref="Choice"/> phrases don't count),
        /// each once. An alias inside a longer one ("beer" in "bottle of beer") counts only as the longer one's drink.
        /// </summary>
        public static List<int> NamedIn(string line)
        {
            string n = Blank(Normalize(line));
            var hits = new List<(int At, int End, int D)>();
            for (int d = 0; d < Aliases.Length && d < BarRules.Drinks.Length; d++)
                foreach (var a in Aliases[d])
                {
                    if (Array.IndexOf(Choice, a) >= 0)
                        continue;
                    string k = " " + a + " ";
                    for (int at = n.IndexOf(k, StringComparison.Ordinal); at >= 0; at = n.IndexOf(k, at + 1, StringComparison.Ordinal))
                        hits.Add((at, at + k.Length, d));
                }
            var named = new List<int>();
            foreach (var h in hits)
            {
                bool inside = false;
                foreach (var o in hits)
                    if (o.D != h.D && o.At <= h.At && o.End >= h.End && o.End - o.At > h.End - h.At)
                        inside = true;
                if (!inside && !named.Contains(h.D))
                    named.Add(h.D);
            }
            return named;
        }

        /// <summary>How she says a drink's name: "Swamp Juice", "the Grandma", "Suds".</summary>
        public static string Spoken(int d)
        {
            if (d < 0 || d >= BarRules.Drinks.Length)
                return "";
            var words = BarRules.Drinks[d].Name.ToLowerInvariant().Split(' ');
            for (int i = 0; i < words.Length; i++)
                if (!(i == 0 && words[i] == "the") && words[i].Length > 0)
                    words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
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
        /// What one exchange orders, decided before her line is written (2026-12-20 PC take 2: her line named a different
        /// drink from the one rung up). Returns the drink (-1 none) and the action she takes:
        /// <list type="bullet">
        /// <item>they're leaving (action "none"): nothing;</item>
        /// <item>they order (her action pours or points at the board, or her brain named a drink) a drink that isn't on the
        /// menu and no menu drink ("a whiskey sour"): nothing, and "ask_menu" (whatever her brain's drink call said);</item>
        /// <item>the drink their words name (<see cref="Match"/>), else the one her brain named (live AI: the action call's
        /// "drink"), else, asking for another (or her action "slide_drink") with a last order, that drink again;</item>
        /// <item>she refuses or points at the board ("refuse" / "ask_menu"): that action, and the drink only to name it;</item>
        /// <item>a drink with any other action: "pour" ("slide_drink" stays); "pour" with no drink at all: "ask_menu".</item>
        /// </list>
        /// </summary>
        public static (int Drink, string Action) Decide(string heard, string action, string brainDrink, string lastOrder)
        {
            heard ??= "";
            if (action == "none")
                return (-1, action);
            int m = Match(heard);
            bool ordering = action == "pour" || action == "slide_drink" || action == "ask_menu" || !string.IsNullOrEmpty(brainDrink);
            if (m < 0 && ordering && OffMenuDrink(heard) != "")
                return (-1, "ask_menu");
            int d = m >= 0 ? m : ById(brainDrink ?? "");
            if (d < 0 && (action == "slide_drink" || AsksAgain(heard)) && !string.IsNullOrEmpty(lastOrder))
                d = ById(lastOrder);
            if (action == "refuse" || action == "ask_menu")
                return (d, action);
            if (d >= 0)
                return (d, action == "slide_drink" ? action : "pour");
            return (-1, action == "pour" || action == "slide_drink" ? "ask_menu" : action);
        }

        /// <summary>The order in one exchange (the server, when her reply is ready), or -1 for none: <see cref="Decide"/>'s drink
        /// when its action pours ("pour" / "slide_drink").</summary>
        public static int Resolve(string heard, string action, string brainDrink, string lastOrder)
        {
            var (d, a) = Decide(heard, action, brainDrink, lastOrder);
            return a == "pour" || a == "slide_drink" ? d : -1;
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
