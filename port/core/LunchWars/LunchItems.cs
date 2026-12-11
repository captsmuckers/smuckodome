using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>An item's active (lunch_items.gd:16-44 "active": name, cd seconds, tip).</summary>
    public sealed record ItemActive
    {
        public string Name { get; init; } = "";
        public double Cd { get; init; }
        public string Tip { get; init; } = "";
    }

    /// <summary>
    /// One SNACK SHACK item (lunch_items.gd:16-44 ITEMS values). Fee = the item's own price (a finished item's total adds
    /// its parts). Stats keep the GDScript key order (chips() lists them in that order). Stack 0 = no "stack" key.
    /// Active null = no "active" key.
    /// </summary>
    public sealed record LunchItem
    {
        public string Name { get; init; } = "";
        public long Fee { get; init; }
        public string[] Parts { get; init; } = Array.Empty<string>();
        public GdDict<string, double> Stats { get; init; } = new GdDict<string, double>();
        public long Stack { get; init; }
        public ItemActive? Active { get; init; }
        public Rgba C { get; init; }
    }

    /// <summary>
    /// A filled item slot of a kid: lunch_items.gd:5-6 {"k": key, "n": stacks, "cd": clock when the active is ready}.
    /// An empty slot (GDScript {}) is null in the slot list. Mutable, like the Dictionary.
    /// </summary>
    public sealed class ItemSlot
    {
        public string K = "";
        public long N = 1;
        public double Cd;
    }

    /// <summary>price() result (lunch_items.gd:108-126): [price, [slot indexes]].</summary>
    public sealed record ShopPrice(long Cost, List<int> Used);

    /// <summary>bot_step() result (lunch_items.gd:292-337): ["buy", key], ["sell", slot] or [] (Action "").</summary>
    public sealed record BotShopStep(string Action, string Key, int Slot)
    {
        public static readonly BotShopStep None = new BotShopStep("", "", -1);
        public static BotShopStep Buy(string key) => new BotShopStep("buy", key, -1);
        public static BotShopStep Sell(int slot) => new BotShopStep("sell", "", slot);
    }

    /// <summary>
    /// scripts/modes/lunch_items.gd, the pure part: Lunch Wars' SNACK SHACK tables, prices, stat sums and the bot builds.
    /// The GDScript functions take the kid Dictionary <c>d</c> and read <c>d.items</c> (6 slots); here they take that slot
    /// list directly (null = empty slot). buy / sell / use / tick (lunch_items.gd:129-243) drive the hero module and stay
    /// with the Lunch Wars mode (not in this card).
    /// </summary>
    public static partial class LunchItems
    {
        public const int Slots = 6;              // lunch_items.gd:8
        public const double SellBack = 0.5;      // :9
        public const long BandaidMax = 9;        // :10
        public const int BotBandaidsUntil = 3;   // :259 keep a BAND-AIDS stack until this many finished items

        /// <summary>lunch_items.gd:55-56 idx(key): position in ORDER, -1 if not there.</summary>
        public static int Idx(string key) => Array.IndexOf(Order, key);

        /// <summary>lunch_items.gd:59-64 total(key): fee plus the totals of its parts (recursive).</summary>
        public static long Total(string key)
        {
            LunchItem it = Items[key];
            long c = it.Fee;
            foreach (string pk in it.Parts)
                c += Total(pk);
            return c;
        }

        /// <summary>lunch_items.gd:67-82 chips(key): stat chips for tooltips, e.g. ["+22 DMG", "+40% VS TOYS"].</summary>
        public static List<string> Chips(string key)
        {
            var outList = new List<string>();
            GdDict<string, double> st = Items[key].Stats;
            foreach (var kv in st)
            {
                string s = kv.Key;
                double v = kv.Value;
                string f = StatNames.Get(s, s);
                if (s == "sour")
                    outList.Add(f);   // the format string is added AS IS: the text keeps its literal %% ("HITS: -50%% HEALS 3 s")
                else if (s == "spd" || s == "cdr" || s == "toys" || s == "armor" || s == "apow" || s == "aspd" || s == "crit" || s == "cleave" || s == "thorns")
                    outList.Add(GdFormat.F(f, (long)GdMath.Round(v * 100.0)));
                else if (s == "hpreg" || s == "enreg" || s == "reach")
                    outList.Add(GdFormat.F(f, GdFormat.Str(GdMath.Snapped(v, 0.1))));
                else
                    outList.Add(GdFormat.F(f, (long)v));
            }
            return outList;
        }

        /// <summary>lunch_items.gd:85-90 stat(d, key): the sum of one stat over the filled slots (0.0 if none has it).</summary>
        public static double Stat(IReadOnlyList<ItemSlot?> items, string key)
        {
            double v = 0.0;
            foreach (ItemSlot? sl in items)
                if (sl != null)
                    v += Items[sl.K].Stats.Get(key, 0.0);
            return v;
        }

        /// <summary>lunch_items.gd:93-98 count(d): filled slots.</summary>
        public static int Count(IReadOnlyList<ItemSlot?> items)
        {
            int n = 0;
            foreach (ItemSlot? sl in items)
                if (sl != null)
                    n++;
            return n;
        }

        /// <summary>lunch_items.gd:101-105 has(d, key): the first slot holding key, -1 if none.</summary>
        public static int Has(IReadOnlyList<ItemSlot?> items, string key)
        {
            for (int i = 0; i < Slots; i++)
            {
                ItemSlot? sl = items[i];
                if (sl != null && sl.K == key)
                    return i;
            }
            return -1;
        }

        /// <summary>lunch_items.gd:108-126 price(d, key): what buying key costs this kid now, and the slots its owned parts free.</summary>
        public static ShopPrice Price(IReadOnlyList<ItemSlot?> items, string key)
        {
            LunchItem it = Items[key];
            if (it.Parts.Length == 0)
                return new ShopPrice(it.Fee, new List<int>());
            var used = new List<int>();
            long cost = it.Fee;
            foreach (string pk in it.Parts)
            {
                int found = -1;
                for (int i = 0; i < Slots; i++)
                {
                    ItemSlot? sl = items[i];
                    if (sl != null && sl.K == pk && !used.Contains(i))
                    {
                        found = i;
                        break;
                    }
                }
                if (found >= 0)
                    used.Add(found);
                else
                    cost += Total(pk);
            }
            return new ShopPrice(cost, used);
        }

        /// <summary>lunch_items.gd:262-273 bot_plan(hero_id, fed): the finished items this bot builds, in order (GOALIE PADS
        /// moved up to the third buy against a fed enemy). Unknown hero: kev's build. Returns a new list.</summary>
        public static List<string> BotPlan(string heroId, bool fed = false)
        {
            var plan = new List<string>(BotBuilds.Get(heroId, BotBuilds["kev"]));
            if (fed)
            {
                int i = plan.IndexOf("pads");
                if (i < 0)
                {
                    plan[plan.Count - 1] = "pads";
                    i = plan.Count - 1;
                }
                if (i > 2)
                {
                    plan.RemoveAt(i);
                    plan.Insert(2, "pads");
                }
            }
            return plan;
        }

        /// <summary>lunch_items.gd:276-281 _finished_owned(d, plan).</summary>
        static int FinishedOwned(IReadOnlyList<ItemSlot?> items, List<string> plan)
        {
            int n = 0;
            foreach (string k in plan)
                if (Has(items, k) >= 0)
                    n++;
            return n;
        }

        /// <summary>lunch_items.gd:284-289 bot_next(d, hero_id, fed): the next finished item on the plan this bot doesn't
        /// have, or "" (build done).</summary>
        public static string BotNext(IReadOnlyList<ItemSlot?> items, string heroId, bool fed = false)
        {
            foreach (string k in BotPlan(heroId, fed))
                if (Has(items, k) < 0)
                    return k;
            return "";
        }

        /// <summary>lunch_items.gd:292-337 bot_step(d, hero_id, wallet, fed): the bot's next shop step.</summary>
        public static BotShopStep BotStep(IReadOnlyList<ItemSlot?> items, string heroId, double wallet, bool fed = false)
        {
            List<string> plan = BotPlan(heroId, fed);
            int nfin = FinishedOwned(items, plan);
            int bj = Has(items, "bandaids");
            bool bandLow = bj < 0;
            if (bj >= 0)
            {
                ItemSlot? sl = items[bj];   // Has() only returns an index for a filled slot
                bandLow = sl != null && sl.N <= 1;
            }
            if (nfin < BotBandaidsUntil && bandLow && Count(items) < Slots)
                return wallet >= (double)Items["bandaids"].Fee ? BotShopStep.Buy("bandaids") : BotShopStep.None;
            string target = BotNext(items, heroId, fed);
            if (target == "")
                return BotShopStep.None;
            // Parts of the target still missing (a recipe may need the same part twice).
            var missing = new List<string>();
            var want = new GdDict<string, long>();
            foreach (string pk in Items[target].Parts)
            {
                want[pk] = want.Get(pk, 0) + 1;
                int have = 0;
                foreach (ItemSlot? sl in items)
                    if (sl != null && sl.K == pk)
                        have++;
                if (have < want[pk])
                    missing.Add(pk);
            }
            int free = Slots - Count(items);
            if (missing.Count > 0 && free >= missing.Count)
            {
                // The cheapest missing part (SNEAKERS first: boots early).
                string best = missing[0];
                foreach (string pk in missing)
                    if (best != "sneakers" && (pk == "sneakers" || Total(pk) < Total(best)))
                        best = pk;
                return wallet >= (double)Total(best) ? BotShopStep.Buy(best) : BotShopStep.None;
            }
            ShopPrice pr = Price(items, target);
            if (wallet < (double)pr.Cost)
                return BotShopStep.None;
            // Room for the finished item? (its owned parts free their slots)
            if (Count(items) - pr.Used.Count < Slots)
                return BotShopStep.Buy(target);
            // No room: sell something that isn't on the plan and isn't a part of the target (BAND-AIDS first).
            int junk = -1;
            for (int i = 0; i < Slots; i++)
            {
                ItemSlot? sl = items[i];
                if (sl == null || plan.Contains(sl.K) || Array.IndexOf(Items[target].Parts, sl.K) >= 0)
                    continue;
                if (junk < 0 || sl.K == "bandaids")
                    junk = i;
            }
            return junk >= 0 ? BotShopStep.Sell(junk) : BotShopStep.None;
        }

        // ------------------------------------------------------------------ tables (data, filled in)

        /// <summary>lunch_items.gd:12-44 ITEMS: key -> item, in the GDScript order.</summary>
        public static readonly GdDict<string, LunchItem> Items = new GdDict<string, LunchItem>
        {
            ["candy"] = new LunchItem { Name = "CANDY BAR", Fee = 50, Parts = new string[] { }, Stats = new GdDict<string, double> { ["dmg"] = 8.0 }, C = new Rgba(0.85f, 0.45f, 0.25f) },
            ["helmet"] = new LunchItem { Name = "BIKE HELMET", Fee = 60, Parts = new string[] { }, Stats = new GdDict<string, double> { ["hp"] = 70.0 }, C = new Rgba(0.95f, 0.35f, 0.35f) },
            ["juice"] = new LunchItem { Name = "JUICE BOX", Fee = 45, Parts = new string[] { }, Stats = new GdDict<string, double> { ["hpreg"] = 2.5 }, C = new Rgba(1.0f, 0.75f, 0.3f) },
            ["sneakers"] = new LunchItem { Name = "SNEAKERS", Fee = 50, Parts = new string[] { }, Stats = new GdDict<string, double> { ["spd"] = 0.08 }, C = new Rgba(0.95f, 0.95f, 0.95f) },
            ["drink"] = new LunchItem { Name = "ENERGY DRINK", Fee = 45, Parts = new string[] { }, Stats = new GdDict<string, double> { ["en"] = 25.0, ["enreg"] = 1.0 }, C = new Rgba(0.5f, 1.0f, 0.4f) },
            ["stopwatch"] = new LunchItem { Name = "STOPWATCH", Fee = 70, Parts = new string[] { }, Stats = new GdDict<string, double> { ["cdr"] = 0.08 }, C = new Rgba(0.75f, 0.8f, 0.9f) },
            ["bat"] = new LunchItem { Name = "FOAM BAT", Fee = 70, Parts = new string[] { "candy", "candy" }, Stats = new GdDict<string, double> { ["dmg"] = 22.0, ["toys"] = 0.4, ["cleave"] = 0.35 }, C = new Rgba(1.0f, 0.55f, 0.3f) },
            ["noodle"] = new LunchItem { Name = "POOL NOODLE", Fee = 60, Parts = new string[] { "candy", "sneakers" }, Stats = new GdDict<string, double> { ["dmg"] = 12.0, ["reach"] = 0.8, ["range"] = 2.0, ["spd"] = 0.08 }, C = new Rgba(0.3f, 0.85f, 0.95f) },
            ["squirt"] = new LunchItem { Name = "SQUIRT GUN", Fee = 75, Parts = new string[] { "candy", "drink" }, Stats = new GdDict<string, double> { ["dmg"] = 12.0, ["enreg"] = 1.0 }, Active = new ItemActive { Name = "SOAK", Cd = 20.0, Tip = "6 m cone: 60 damage, 30% slow for 2 s." }, C = new Rgba(0.35f, 0.6f, 1.0f) },
            ["pads"] = new LunchItem { Name = "GOALIE PADS", Fee = 90, Parts = new string[] { "helmet", "helmet" }, Stats = new GdDict<string, double> { ["hp"] = 180.0, ["armor"] = 0.12 }, Active = new ItemActive { Name = "BRACE", Cd = 40.0, Tip = "Take 50% less damage for 3 s." }, C = new Rgba(0.95f, 0.6f, 0.2f) },
            ["skates"] = new LunchItem { Name = "ROLLER SKATES", Fee = 65, Parts = new string[] { "sneakers", "juice" }, Stats = new GdDict<string, double> { ["spd"] = 0.15, ["hpreg"] = 2.5 }, Active = new ItemActive { Name = "ZOOM", Cd = 25.0, Tip = "Dash 6 m along your aim." }, C = new Rgba(1.0f, 0.45f, 0.75f) },
            ["walkie"] = new LunchItem { Name = "WALKIE-TALKIE", Fee = 60, Parts = new string[] { "sneakers", "drink" }, Stats = new GdDict<string, double> { ["spd"] = 0.08, ["en"] = 25.0 }, Active = new ItemActive { Name = "COMING!", Cd = 60.0, Tip = "3 s channel, then appear next to your team's tower or toy nearest your crosshair." }, C = new Rgba(0.4f, 0.4f, 0.45f) },
            ["firstaid"] = new LunchItem { Name = "FIRST-AID KIT", Fee = 80, Parts = new string[] { "juice", "drink" }, Stats = new GdDict<string, double> { ["hpreg"] = 2.5, ["enreg"] = 1.5 }, Active = new ItemActive { Name = "PATCH UP", Cd = 30.0, Tip = "Heal the teammate nearest your crosshair (else you) 150 over 5 s." }, C = new Rgba(0.95f, 0.95f, 0.95f) },
            ["glass"] = new LunchItem { Name = "MAGNIFYING GLASS", Fee = 90, Parts = new string[] { "stopwatch", "candy" }, Stats = new GdDict<string, double> { ["apow"] = 0.2, ["cdr"] = 0.18 }, C = new Rgba(0.6f, 0.85f, 1.0f) },
            ["penny"] = new LunchItem { Name = "LUCKY PENNY", Fee = 75, Parts = new string[] { "sneakers", "sneakers" }, Stats = new GdDict<string, double> { ["crit"] = 0.3, ["aspd"] = 0.15, ["spd"] = 0.05 }, C = new Rgba(0.95f, 0.7f, 0.3f) },
            ["sour"] = new LunchItem { Name = "SOUR WARHEADS", Fee = 60, Parts = new string[] { "candy", "juice" }, Stats = new GdDict<string, double> { ["dmg"] = 15.0, ["sour"] = 1.0 }, C = new Rgba(0.7f, 0.95f, 0.3f) },
            ["timeout"] = new LunchItem { Name = "TIME-OUT CARD", Fee = 90, Parts = new string[] { "helmet", "stopwatch" }, Stats = new GdDict<string, double> { ["hp"] = 100.0, ["cdr"] = 0.1 }, Active = new ItemActive { Name = "TIME OUT", Cd = 75.0, Tip = "1.5 s frozen in place: nothing can hurt you, you can't act." }, C = new Rgba(0.95f, 0.85f, 0.35f) },
            ["backpack"] = new LunchItem { Name = "SPIKY BACKPACK", Fee = 70, Parts = new string[] { "helmet", "juice" }, Stats = new GdDict<string, double> { ["hp"] = 150.0, ["thorns"] = 0.25 }, C = new Rgba(0.55f, 0.45f, 0.85f) },
            ["bandaids"] = new LunchItem { Name = "BAND-AIDS", Fee = 25, Parts = new string[] { }, Stats = new GdDict<string, double> { }, Stack = 3, Active = new ItemActive { Name = "BAND-AID", Cd = 2.0, Tip = "Heal 100 over 6 s; a hit from a kid stops it." }, C = new Rgba(1.0f, 0.8f, 0.65f) },
        };

        /// <summary>lunch_items.gd:45-47 ORDER: the shop panel's order (parts, the consumable, finished items).</summary>
        public static readonly string[] Order = { "candy", "helmet", "juice", "sneakers", "drink", "stopwatch", "bandaids", "bat", "noodle", "squirt", "pads", "skates", "walkie", "firstaid", "glass", "penny", "sour", "timeout", "backpack" };

        /// <summary>lunch_items.gd:48-49 SHOP_ROWS.</summary>
        public static readonly int[] ShopRows = { 7, 6, 6 };

        /// <summary>lunch_items.gd:50-52 STAT_NAMES: GDScript format strings for chips() (note "sour" is used as-is, unformatted).</summary>
        public static readonly GdDict<string, string> StatNames = new GdDict<string, string>
        {
            ["dmg"] = "+%d DMG",
            ["hp"] = "+%d HP",
            ["hpreg"] = "+%s HP/s",
            ["spd"] = "+%d%% SPEED",
            ["en"] = "+%d ENERGY",
            ["enreg"] = "+%s EN/s",
            ["cdr"] = "-%d%% COOLDOWNS",
            ["toys"] = "+%d%% VS TOYS",
            ["reach"] = "+%s m REACH",
            ["range"] = "+%d m RANGE",
            ["armor"] = "-%d%% DAMAGE TAKEN",
            ["apow"] = "+%d%% ABILITIES",
            ["aspd"] = "+%d%% ATTACK SPEED",
            ["crit"] = "%d%% CRIT (x1.75)",
            ["cleave"] = "%d%% SPLASH (MELEE)",
            ["sour"] = "HITS: -50%% HEALS 3 s",
            ["thorns"] = "%d%% HITS BACK",
        };

        /// <summary>lunch_items.gd:249-258 BOT_BUILDS: hero id -> the six finished items it builds, in order.</summary>
        public static readonly GdDict<string, string[]> BotBuilds = new GdDict<string, string[]>
        {
            ["kev"] = new[] { "skates", "pads", "walkie", "backpack", "bat", "firstaid" },
            ["bri"] = new[] { "walkie", "firstaid", "pads", "glass", "skates", "squirt" },
            ["sadie"] = new[] { "skates", "noodle", "penny", "bat", "glass", "pads" },
            ["pip"] = new[] { "skates", "bat", "sour", "glass", "noodle", "pads" },
            ["finn"] = new[] { "walkie", "glass", "timeout", "pads", "firstaid", "skates" },
            ["bea"] = new[] { "skates", "bat", "walkie", "pads", "glass", "firstaid" },
            ["bo"] = new[] { "walkie", "firstaid", "glass", "pads", "skates", "squirt" },
            ["wes"] = new[] { "skates", "pads", "glass", "walkie", "firstaid", "bat" },
        };

    }
}
