using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3610-3649 _card_hoa: the HOA page's bottom row; returns the portrait.</summary>
        public static GdDict<string, object?> CardHoa(TltwClient v, GdDict<string, object?>?[] items, int t, long gold, TltwTeamRow tm)
        {
            long[] fund = tm.Fund;
            long give = Math.Min(TltwTables.Chip, gold);
            long lv = tm.Pressure;
            long pu = v.Cs.PartyUnl;
            long ts = v.Cs.Ts;
            var defs = new (string Key, string Value, string Name, bool Full, long Price, long Fund, List<string> Tip)[]
            {
                ("glyph", "water", GdFormat.F("WATER PRESSURE %d", Math.Min(3L, lv + 1)), lv >= 3,
                    HoaPrice(TltwTables.PressureCost[(int)Math.Min(lv, 2L)], ts), fund[0],
                    new List<string> { GdFormat.F("All your team's towers hit %d%% harder.", (long)(TltwTables.PressureBonus * 100)) }),
                ("icon", "flamingo", "MORE FLAMINGOS", tm.Flamingos >= TltwTables.FlamingoMax,
                    HoaPrice(TltwTables.FlamingoCost, ts), fund[1],
                    new List<string> { GdFormat.F("+%d flamingos (team lives).", TltwTables.FlamingoAdd) }),
                ("glyph", "party", "BLOCK PARTY", false,
                    HoaPrice(TltwTables.PartyCost, ts), fund[2],
                    new List<string> { "Pests into every enemy yard at once.", "Raises your income too." }),
                ("glyph", "gift", "HELP A NEIGHBOR", false, 0, 0,
                    new List<string> { GdFormat.F("Gives $%d to your poorest teammate.", TltwTables.Gift) }),
            };
            for (int k = 0; k < 4; k++)
            {
                var d = defs[k];
                bool locked = k == 2 && pu > 0;
                long stt = d.Full ? 3 : (locked ? 2 : (gold <= 0 ? 1 : 0));
                var tip = new List<string>(d.Tip);
                if (k < 3 && !d.Full)
                    tip.Add(GdFormat.F("Team fund: $%d / $%d  (you chip in $%d)", d.Fund, d.Price, give));
                items[6 + k] = new GdDict<string, object?>
                {
                    ["a"] = (long)(TltwIds.AHoa + k),
                    [d.Key] = d.Value,
                    ["c"] = TltwTables.HoaCol[k],
                    ["name"] = d.Name,
                    ["cost"] = GdFormat.F("$%d", k < 3 ? give : Math.Min(TltwTables.Gift, gold)),
                    ["state"] = stt,
                    ["note"] = Mmss(pu),
                    ["tip"] = tip,
                    ["why"] = locked ? GdFormat.F("Opens in %s", Mmss(pu)) : (d.Full ? "Full" : (gold <= 0 ? "You're broke" : "")),
                };
            }
            items[11] = new GdDict<string, object?>
            {
                ["a"] = (long)LtwHudIds.APage,
                ["glyph"] = "back",
                ["c"] = LtwHudIds.Muted,
                ["name"] = "BACK",
                ["cost"] = "",
                ["state"] = 0L,
                ["tip"] = new List<string> { "Back to the sends." },
            };
            int pk = 0;
            if (v.CurView >= TltwIds.AHoa && v.CurView < TltwIds.AHoa + 4)
                pk = v.CurView - TltwIds.AHoa;
            var d0 = defs[pk];
            var port = new GdDict<string, object?>
            {
                [d0.Key] = d0.Value,
                ["c"] = TltwTables.HoaCol[pk],
                ["title"] = d0.Name,
                ["sub"] = GdFormat.F("%s HOA BOARD  ·  the whole team chips in", TltwTables.TeamNames[t]),
                ["stats"] = new List<object?>
                {
                    new List<string> { "Water", GdFormat.F("level %d", lv) },
                    new List<string> { "Flamingos", GdFormat.F("+%d bought", tm.Flamingos * TltwTables.FlamingoAdd) },
                },
                ["pips"] = new List<long> { 3L, lv },
            };
            if (pk < 3 && !d0.Full)
                port["bar"] = new List<object?> { (double)d0.Fund / d0.Price, GdFormat.F("Fund $%d / $%d", d0.Fund, d0.Price), TltwTables.HoaCol[pk].Darkened(0.2) };
            return port;
        }
    }
}