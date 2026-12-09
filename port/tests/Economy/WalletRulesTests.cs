// scripts/wallet.gd pure rules -> port/core/Economy/Economy.cs WalletRules, against golden/wallet
// (tools/port_export/wallet.gd). Card L1-26a. Uses the real catalogue Players.Cosmetics (card L1-25).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Players;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Economy.WalletTestData;

namespace SmuckoDome.Core.Tests.Economy
{
    public class WalletRulesTests
    {
        static readonly ICosmeticsCatalog Cat = Cosmetics.Catalog;

        [Test]
        public void PerAward() => Golden.Run("wallet", "per_award", item => WalletRules.PerAward(item.In.Str("kind")));

        [Test]
        public void Earnings() => Golden.Run("wallet", "earnings", item =>
        {
            var aw = item.In.List("awarded").Select(a => new Award(a.Int(0), a.Str(1), a.Str(2))).ToList();
            return WalletRules.Earnings(item.In.Int("pid"), aw);
        });

        [Test]
        public void LengthPay() => Golden.Run("wallet", "length_pay", item => new
        {
            length_pay = WalletRules.LengthPay(item.In.Double("seconds")),
            mvp_pay = WalletRules.MvpPay(item.In.Double("seconds")),
        });

        [Test]
        public void Buy() => Golden.Run("wallet", "buy", item =>
        {
            var w = ToWallet(item.In.Get("w"));
            string r = WalletRules.Buy(w, item.In.Str("id"), Cat);
            return new { result = r, w = FromWallet(w) };
        });

        [Test]
        public void Wear() => Golden.Run("wallet", "wear", item =>
        {
            var w = ToWallet(item.In.Get("w"));
            string r = WalletRules.Wear(w, item.In.Str("slot"), item.In.Str("id"), Cat);
            return new { result = r, w = FromWallet(w) };
        });

        [Test]
        public void Chips() => Golden.Run("wallet", "chips", item =>
        {
            var w = ToWallet(item.In.Get("w"));
            long coins = item.In.Long("coins"), rate = item.In.Long("rate"), cap = item.In.Long("cap");
            string day = item.In.Str("day");
            string r = item.In.Str("op") == "buy"
                ? WalletRules.BuyChips(w, coins, day, rate, cap)
                : WalletRules.CashOutChips(w, coins, day, rate, cap, item.In.Long("floor"));
            return new { result = r, w = FromWallet(w) };
        });

        [Test]
        public void FromJson() => Golden.Run("wallet", "from_json", item =>
        {
            var d = ParseLikeGodot(item.In.Str("text")) as GdDict<string, object?>;
            return FromWallet(WalletRules.FromJson(d, Cat));
        });

        /// <summary>ToJson gives the same dictionary GDScript held (same 14 keys, same values).</summary>
        [Test]
        public void ToJson() => Golden.Run("wallet", "from_json", item =>
        {
            var d = ParseLikeGodot(item.In.Str("text")) as GdDict<string, object?>;
            return WalletRules.ToJson(WalletRules.FromJson(d, Cat));
        });
    }
}
