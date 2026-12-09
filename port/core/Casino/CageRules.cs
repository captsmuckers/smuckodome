using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>One catalog row the prize counter reads (scripts/cosmetics.gd ITEMS: id, currency(), price(), "model"
    /// or the id).</summary>
    public sealed record CageItem(string Id, string Currency, long Price, string Model);

    /// <summary>
    /// scripts/lobby/casino/cage.gd: the prize counter (card L1-39 cage, ported): which catalog items it sells for
    /// chips, in what order, and the models it preloads. The catalog is passed in (Core/Cosmetics owns ITEMS).
    /// Left out: trade() (it goes through Net._wallets and Net.shop_do: phase 5 with the wallet port; its rules are
    /// "owned: wear / take off", "chips_of &lt; price: chips", "spend refused: chips", else buy and wear), the
    /// ledge and desk geometry (ledge_c, desk_n, desk_d, spot, prize_at), the buttons, LED and client labels.
    /// </summary>
    public static class CageRules
    {
        /// <summary>cage.gd:40-46 model_names: the model of every chips item, in catalog order ("wear/" + the name
        /// unless it already names a kit folder).</summary>
        public static List<string> ModelNames(IReadOnlyList<CageItem> items)
        {
            var output = new List<string>();
            foreach (var it in items)
                if (it.Currency == "chips")
                    output.Add(it.Model.Contains("/") ? it.Model : "wear/" + it.Model);
            return output;
        }

        /// <summary>cage.gd:51-53 (build) the prizes: the chips items, cheapest first (Godot's sort_custom on the price).</summary>
        public static List<string> Prizes(IReadOnlyList<CageItem> items)
        {
            var price = new Dictionary<string, long>();
            var prizes = new List<string>();
            foreach (var it in items)
            {
                price[it.Id] = it.Price;
                if (it.Currency == "chips")
                    prizes.Add(it.Id);
            }
            GdSort.Custom(prizes, (a, b) => price[a] < price[b]);
            return prizes;
        }
    }
}
