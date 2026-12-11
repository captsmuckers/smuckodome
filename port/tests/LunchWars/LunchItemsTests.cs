// scripts/modes/lunch_items.gd (tables, idx, total, chips, stat, count, has, price, bot_plan, bot_next, bot_step)
// -> port/core/LunchWars/Items.cs, against golden/lunch_wars (tools/port_export/lunch_wars.gd). Card L1-12.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.LunchWars
{
    public partial class LunchItemsTests
    {
        static List<ItemSlot?> Slots(JsonElement input) => input.List("items").Select(e =>
            e.EnumerateObject().Any() ? new ItemSlot { K = e.Str("k"), N = e.Long("n"), Cd = e.Double("cd") } : null).ToList();

        static List<object?> PriceRow(ShopPrice p) => new List<object?> { p.Cost, p.Used };

        static List<object?> StepRow(BotShopStep s) => s.Action switch
        {
            "" => new List<object?>(),
            "buy" => new List<object?> { "buy", s.Key },
            _ => new List<object?> { s.Action, s.Slot },
        };

        [Test]
        public void Tables() => Golden.Run("lunch_wars", "tables", item => new
        {
            SLOTS = LunchItems.Slots, SELL_BACK = LunchItems.SellBack, BANDAID_MAX = LunchItems.BandaidMax,
            items = LunchItems.Items.Select(kv => new Dictionary<string, object?>
            {
                ["key"] = kv.Key, ["name"] = kv.Value.Name, ["fee"] = kv.Value.Fee, ["parts"] = kv.Value.Parts,
                ["stats"] = kv.Value.Stats.Select(s => new List<object?> { s.Key, s.Value }).ToList(),
                ["c"] = new List<double> { kv.Value.C.R, kv.Value.C.G, kv.Value.C.B, kv.Value.C.A },
                ["stack"] = kv.Value.Stack,
                ["active"] = kv.Value.Active == null ? null : new { name = kv.Value.Active.Name, cd = kv.Value.Active.Cd, tip = kv.Value.Active.Tip },
            }).ToList(),
            ORDER = LunchItems.Order, SHOP_ROWS = LunchItems.ShopRows,
            STAT_NAMES = LunchItems.StatNames.Select(s => new List<object?> { s.Key, s.Value }).ToList(),
            BOT_BUILDS = LunchItems.BotBuilds.Select(s => new List<object?> { s.Key, s.Value }).ToList(),
            BOT_BANDAIDS_UNTIL = LunchItems.BotBandaidsUntil,
        });

        [Test]
        public void ItemFunctions() => Golden.Run("lunch_wars", "items", item =>
        {
            string key = item.In.Str("key");
            if (!item.Out.Has("total"))
                return new { idx = LunchItems.Idx(key) };
            return (object)new { idx = LunchItems.Idx(key), total = LunchItems.Total(key), chips = LunchItems.Chips(key) };
        });

        [Test]
        public void SlotFunctions() => Golden.Run("lunch_wars", "slots", item =>
        {
            var slots = Slots(item.In);
            var stat = new Dictionary<string, object?>();
            foreach (var p in item.Out.Get("stat").EnumerateObject())   // the stat keys asked (inputs)
                stat[p.Name] = LunchItems.Stat(slots, p.Name);
            var has = new Dictionary<string, object?>();
            var price = new Dictionary<string, object?>();
            foreach (var kv in LunchItems.Items)
            {
                has[kv.Key] = LunchItems.Has(slots, kv.Key);
                price[kv.Key] = PriceRow(LunchItems.Price(slots, kv.Key));
            }
            return new { count = LunchItems.Count(slots), stat, has, price };
        });

        [Test]
        public void BotPlan() => Golden.Run("lunch_wars", "bot_plan", item =>
            LunchItems.BotPlan(item.In.Str("hero"), item.In.Bool("fed")));

        [Test]
        public void BotPlanIsACopy()
        {
            var plan = LunchItems.BotPlan("kev", true);
            plan.Clear();
            Assert.That(LunchItems.BotPlan("kev"), Is.EqualTo(LunchItems.BotBuilds["kev"]));
        }

        [Test]
        public void BotStep() => Golden.Run("lunch_wars", "bot_step", item =>
        {
            var slots = Slots(item.In);
            string hero = item.In.Str("hero");
            bool fed = item.In.Bool("fed");
            return new
            {
                step = StepRow(LunchItems.BotStep(slots, hero, item.In.Double("wallet"), fed)),
                next = LunchItems.BotNext(slots, hero, fed),
            };
        });
    }
}
