// scripts/lobby/casino/chips.gd -> ChipsRules in port/core/Economy/Economy.cs, against golden/economy
// (tools/port_export/economy.gd). Wallets are built here directly (not through WalletRules.FromJson).
using System;
using System.Collections.Generic;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Economy
{
    public class ChipsRulesTests
    {
        static Wallet MakeWallet(JsonElement d) => new Wallet
        {
            Chips = d.Long("chips"),
            ChipsDay = d.Str("chips_day"),
            PityT = d.Long("pity_t"),
            ChipsGift = d.Long("chips_gift"),
            Earned = d.Long("earned"),
        };

        static object Dump(Wallet w) => new
        {
            chips = w.Chips,
            chips_day = w.ChipsDay,
            pity_t = w.PityT,
            chips_gift = w.ChipsGift,
            earned = w.Earned,
        };

        [Test]
        public void WalletOps() => Golden.Run("economy", "wallet_ops", item =>
        {
            var w = MakeWallet(item.In.Get("wallet"));
            var results = new List<long>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "top_up": results.Add(ChipsRules.TopUp(w, op.Str(1), op.Long(2))); break;
                    case "pity": results.Add(ChipsRules.PityStack(w, op.Long(1))); break;
                    case "gift_of": results.Add(ChipsRules.GiftOf(w, op.Long(1))); break;
                    case "norm": ChipsRules.Norm(w, op.Long(1)); results.Add(w.ChipsGift); break;
                    case "cashable": results.Add(ChipsRules.Cashable(w)); break;
                    case "free_in": results.Add(ChipsRules.FreeIn(w)); break;
                    case "take_free":
                        w.Chips -= op.Long(1);   // the chips already left the wallet
                        results.Add(ChipsRules.TakeFree(w, op.Long(1), op.Long(2)));
                        break;
                    case "receive": ChipsRules.Receive(w, op.Long(1), op.Long(2)); results.Add(w.Chips); break;
                    case "board_stack": results.Add(ChipsRules.BoardStack(w)); break;
                    case "add": w.Chips += op.Long(1); results.Add(w.Chips); break;
                    default: throw new ArgumentException("unknown op " + op.Str(0));
                }
            }
            return new { results, wallet = Dump(w) };
        });

        [Test]
        public void DayId() => Golden.Run("economy", "day_id", item =>
            ChipsRules.DayId(item.In.Double("unix"), item.In.Int("bias")));

        [Test]
        public void Fmt() => Golden.Run("economy", "fmt", item =>
            ChipsRules.Fmt(item.In.Long("n")));

        [Test]
        public void Night() => Golden.Run("economy", "night", item =>
        {
            var night = new NightBoard { Night = "2026-12-02" };
            foreach (var op in item.In.List("ops"))
            {
                if (op.Str(0) == "row")
                {
                    var r = ChipsRules.Row(night, op.Str(1), op.Str(2));
                    Assert.That(r, Is.SameAs(night.Rows[op.Str(1)]), item.Where + ": row() must return the stored row");
                    continue;
                }
                var row = night.Rows[op.Str(1)];
                switch (op.Str(2))
                {
                    case "stack": row.Stack = op.Long(3); break;
                    case "lost": row.Lost = op.Long(3); break;
                    case "won": row.Won = op.Long(3); break;
                    case "best": row.Best = op.Long(3); break;
                    case "drinks": row.Drinks = op.Long(3); break;
                    case "played": row.Played = op[3].GetBoolean(); break;
                    default: throw new ArgumentException("unknown field " + op.Str(2));
                }
            }
            var rows = new List<object>();
            foreach (var kv in night.Rows)
            {
                var r = kv.Value;
                rows.Add(new object[] { kv.Key, r.Name, r.Stack, r.Lost, r.Won, r.Best, r.Drinks, r.Played });
            }
            return new { rows, payout = ChipsRules.NightPayout(night), board_text = ChipsRules.BoardText(night) };
        });
    }
}
