// scripts/modes/lunch_items.gd 129-245 (buy / sell / use) -> port/core/LunchWars/LunchItems.Shop.cs (P4-LW-07) and
// scripts/modes/lunch_heroes.gd 1051-1226 (bot_cast / bot_items) -> LunchHeroes.Bots.cs (P4-LW-08), against
// golden/lunch_heroes shop / bots (tools/port_export/lunch_heroes.gd: the real scripts against a recording fake mode).
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.LunchWars
{
    public partial class LunchItemsTests
    {
        [Test]
        public void Buy() => Golden.Run("lunch_heroes", "shop", item => LunchScenario.Run(item));

        [Test]
        public void BotCast() => Golden.Run("lunch_heroes", "bots", item => LunchScenario.Run(item));
    }
}
