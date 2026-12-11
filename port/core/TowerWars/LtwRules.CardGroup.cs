using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:3542-3582 _card_group: a group selected (v.Many): upgrade all / both branches / MAX, sell all, back; returns the portrait.</summary>
        public static GdDict<string, object?> CardGroup(LtwClient v, GdDict<string, object?>?[] items, long gold, int li)
        {
            int tk = v.VisKinds[li][v.Sel];
            int lv = v.VisLvls[li][v.Sel];
            var T = LtwTables.Towers[tk];
            var me = v.Cl[li];
            int res = (int)me.Res[SlotOf(tk)];
            var cost = (long[])T["cost"]!;
            long idle = 0;
            long back = 0;
            foreach (int c in v.Many)
            {
                int b = v.VisBusy[li][c];
                int l2 = v.VisLvls[li][c];
                if (b == 0)
                {
                    idle += 1;
                    back += (long)Math.Floor(SpentAt(tk, l2) * LtwTables.SellBack);
                }
                else
                {
                    // Still building / upgrading: the whole price comes back (cancel), not the sell value.
                    back += b == 1 ? cost[0] : (l2 < 3 ? cost[l2] : (long)LtwTables.Branch[tk][0]["cost"]!);
                }
            }
            int n = v.Many.Count;
            if (lv < 3)
            {
                long uc = cost[lv];
                items[0] = new GdDict<string, object?>
                {
                    ["a"] = (long)LtwHudIds.AUpgrade,
                    ["glyph"] = "up",
                    ["c"] = LtwHudIds.Green,
                    ["name"] = GdFormat.F("UPGRADE ALL to level %d", lv + 1),
                    ["cost"] = GdFormat.F("$%d", uc * idle),
                    ["note"] = GdFormat.F("x%d", idle),
                    ["state"] = idle == 0 ? 3L : (gold < uc ? 1L : 0L),
                    ["tip"] = new List<string>
                    {
                        GdFormat.F("Upgrade all %d to level %d: $%d each, as many as your gold covers.", idle, lv + 1, uc),
                        GdFormat.F("Level %d: %s", lv + 1, TowerTipLines(tk, lv + 1)[1]),
                    },
                    ["why"] = idle == 0 ? "They're all busy" : (gold < uc ? GdFormat.F("Need $%d for one", uc) : ""),
                };
            }
            else if (lv == 3)
            {
                // WC3 tech tree: both level-4 branches, once researched.
                for (int b = 0; b < 2; b++)
                {
                    var B = LtwTables.Branch[tk][b];
                    long uc = (long)B["cost"]!;
                    string bName = (string)B["name"]!;
                    items[b == 0 ? 0 : 2] = new GdDict<string, object?>
                    {
                        ["a"] = (long)(b == 0 ? LtwHudIds.AUpgrade : LtwHudIds.ABranchB),
                        ["icon"] = GdFormat.F("t%d_%d", tk, b),
                        ["c"] = LtwHudIds.Green,
                        ["name"] = GdFormat.F("ALL to %s", bName),
                        ["cost"] = GdFormat.F("$%d", uc * idle),
                        ["note"] = GdFormat.F("x%d", idle),
                        ["state"] = res != 2 ? 2L : (idle == 0 ? 3L : (gold < uc ? 1L : 0L)),
                        ["tip"] = new List<string>
                        {
                            GdFormat.F("Turn all %d into %s: $%d each, as many as your gold covers.", idle, bName, uc),
                            Cap1(GdFormat.Str(B["tip"])) + ".",
                        },
                        ["why"] = res != 2 ? GdFormat.F("Research %s first", (string)T["name"]!) : (idle == 0 ? "They're all busy" : (gold < uc ? GdFormat.F("Need $%d for one", uc) : "")),
                    };
                }
            }
            else
            {
                items[0] = new GdDict<string, object?>
                {
                    ["a"] = (long)LtwHudIds.AUpgrade,
                    ["glyph"] = "up",
                    ["c"] = LtwHudIds.Green,
                    ["name"] = "UPGRADE",
                    ["cost"] = "MAX",
                    ["state"] = 3L,
                    ["tip"] = new List<string> { "Top of the tree." },
                    ["why"] = "Already maxed",
                };
            }
            items[1] = new GdDict<string, object?>
            {
                ["a"] = (long)LtwHudIds.ASell,
                ["glyph"] = "sell",
                ["c"] = LtwHudIds.Gold,
                ["name"] = "SELL ALL",
                ["cost"] = GdFormat.F("+$%d", back),
                ["note"] = GdFormat.F("x%d", n),
                ["state"] = 0L,
                ["confirm"] = true,
                ["tip"] = new List<string> { GdFormat.F("Sell all %d for %d%% of what they cost (any still building or upgrading: cancelled, all back).", n, (long)(LtwTables.SellBack * 100)) },
            };
            items[5] = BackItem();
            var S = Stat(tk, lv);
            return new GdDict<string, object?>
            {
                ["icon"] = lv < 4 ? GdFormat.F("t%d", tk) : GdFormat.F("t%d_%d", tk, lv - 4),
                ["c"] = LtwTables.TowerCol[tk],
                ["title"] = GdFormat.F("%d x %s", n, (string)S["name"]!),
                ["pips"] = new List<long> { 4, Math.Min(lv, 4) },
                ["sub"] = "Group: every order goes to all of them",
                ["stats"] = new List<object?>
                {
                    new List<string> { "Selected", GdFormat.F("%d", n) },
                    new List<string> { "Busy", GdFormat.F("%d", n - idle) },
                    new List<string> { "Damage", GdFormat.F("%d each", (long)LtwTables.Num(S["dmg"])) },
                    new List<string> { "Sell all", GdFormat.F("$%d", back) },
                },
                ["bar"] = new List<object?> { (double)idle / n, GdFormat.F("%d ready for orders", idle), new Rgba(0.85f, 0.65f, 0.15f) },
            };
        }
    }
}