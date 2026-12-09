// Shared by WalletRulesTests and WalletStoreTests (cards L1-26a/b): golden wallet dictionaries <-> Economy.Wallet,
// and golden JSON as loose GDScript values. Not a test class.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Economy
{
    internal static class WalletTestData
    {
        /// <summary>A golden in-memory wallet dictionary (ints as ints) as a Wallet, field by field.</summary>
        public static Wallet ToWallet(JsonElement d)
        {
            var w = new Wallet
            {
                Coins = d.Long("coins"),
                Owned = d.StrList("owned"),
                Earned = d.Long("earned"),
                Name = d.Str("name"),
                Rev = d.Long("rev"),
                Chips = d.Long("chips"),
                ChipsDay = d.Str("chips_day"),
                PityT = d.Long("pity_t"),
                ChipsBought = d.Long("chips_bought"),
                ChipsBoughtDay = d.Str("chips_bought_day"),
                ChipsCashed = d.Long("chips_cashed"),
                ChipsCashedDay = d.Str("chips_cashed_day"),
                ChipsGift = d.Long("chips_gift"),
            };
            foreach (var p in d.Get("outfit").EnumerateObject())
                w.Outfit[p.Name] = p.Value.GetString()!;
            return w;
        }

        /// <summary>A Wallet as the GDScript dictionary's keys (compared against golden "out").</summary>
        public static object FromWallet(Wallet w) => new Dictionary<string, object?>
        {
            ["coins"] = w.Coins,
            ["owned"] = w.Owned,
            ["outfit"] = w.Outfit,
            ["earned"] = w.Earned,
            ["name"] = w.Name,
            ["rev"] = w.Rev,
            ["chips"] = w.Chips,
            ["chips_day"] = w.ChipsDay,
            ["pity_t"] = w.PityT,
            ["chips_bought"] = w.ChipsBought,
            ["chips_bought_day"] = w.ChipsBoughtDay,
            ["chips_cashed"] = w.ChipsCashed,
            ["chips_cashed_day"] = w.ChipsCashedDay,
            ["chips_gift"] = w.ChipsGift,
        };

        /// <summary>
        /// JSON text the way Godot's JSON.parse_string sees it: objects -> GdDict&lt;string, object?&gt;, arrays -> List&lt;object?&gt;,
        /// EVERY number -> double, strings, bools, null. Returns the parsed root (not necessarily a dictionary).
        /// </summary>
        public static object? ParseLikeGodot(string text)
        {
            using var doc = JsonDocument.Parse(text);
            return Godotish(doc.RootElement);
        }

        static object? Godotish(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object:
                    var d = new GdDict<string, object?>();
                    foreach (var p in e.EnumerateObject())
                        d[p.Name] = Godotish(p.Value);
                    return d;
                case JsonValueKind.Array:
                    return e.EnumerateArray().Select(Godotish).ToList();
                case JsonValueKind.Number:
                    return e.GetDouble();
                case JsonValueKind.String:
                    return e.GetString();
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                default:
                    return null;
            }
        }
    }
}
