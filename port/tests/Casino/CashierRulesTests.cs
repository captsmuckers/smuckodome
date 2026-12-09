// Card L1-39 cashier: scripts/lobby/casino/cashier.gd rules -> port/core/Casino/CashierRules.cs,
// against golden/casino_cashier (tools/port_export/casino_cashier.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class CashierRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_cashier", "consts", item =>
        {
            var rows = new List<object>();
            foreach (var o in CashierRules.Options())
                rows.Add(new { kind = o.Kind, coins = o.Coins, bid = CashierRules.BidOf(o), chips = CashierRules.ChipsFor(o.Kind, o.Coins) });
            return new
            {
                rate = CashierRules.Rate,
                daily_cap = CashierRules.DailyCap,
                amounts = CashierRules.Amounts,
                cashout_rate = CashierRules.CashoutRate,
                cashout_daily_cap = CashierRules.CashoutDailyCap,
                cashout_floor = CashierRules.CashoutFloor,
                cashout_amounts = CashierRules.CashoutAmounts,
                buy_gap = CashierRules.BuyGap,
                options = rows,
            };
        });

        [Test]
        public void ChipsFor() => Golden.Run("casino_cashier", "chips_for", item =>
            CashierRules.ChipsFor(item.In.Str("kind"), item.In.Long("coins")));

        [Test]
        public void LeftToday() => Golden.Run("casino_cashier", "left_today", item =>
        {
            var w = new GdDict<string, object?>();
            foreach (var kv in (Dictionary<string, object?>)item.In.Get("w").ToObject()!)
                w[kv.Key] = kv.Value;
            string day = item.In.Str("day");
            return new { left = CashierRules.LeftToday(w, day), cashout_left = CashierRules.CashoutLeftToday(w, day) };
        });

        [Test]
        public void Cashable() => Golden.Run("casino_cashier", "cashable", item =>
            CashierRules.Cashable(item.In.Long("chips")));
    }
}
