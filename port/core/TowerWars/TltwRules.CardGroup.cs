using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3504-3549 _card_group (v.Many); returns the portrait.</summary>
        public static GdDict<string, object?> CardGroup(TltwClient v, GdDict<string, object?>?[] items, long gold)
        {
            int[] sel = v.Occ[v.Sel];
            int k = sel[2];
            int lvl = sel[3];
            var tk = TltwTables.Towers[k];
            var cost = (long[])tk["cost"]!;
            var mine = v.Cs.Me.Get(v.HasBody ? v.BodyPid : v.MyId, null!);   // (null = [])
            int res = MyRes(mine, k);
            int myL = mine != null ? mine.L : -1;
            long idle = 0;
            long own = 0;
            long back = 0;
            foreach (int key in v.Many)
            {
                int[] tw = v.Occ[key];
                int b = v.Busy(key);
                if (b == 0)
                    idle += 1;
                if (tw[4] == myL)
                {
                    own += 1;
                    // Still building / upgrading: the whole price comes back (cancel), not the sell value.
                    back += b == 0 ? (long)Math.Floor(SpentAt(k, tw[3]) * TltwTables.SellBack)
                        : b == 1 ? cost[0]
                        : tw[3] < 3 ? cost[Math.Min(tw[3], 2)]
                        : (long)TltwTables.Branch[k][0]["cost"]!;
                }
            }
            int n = v.Many.Count;
            if (lvl < 3)
            {
                long uc = cost[lvl];
                items[0] = new GdDict<string, object?>
                {
                    ["a"] = (long)LtwHudIds.AUpgrade,
                    ["glyph"] = "up",
                    ["c"] = LtwHudIds.Green,
                    ["name"] = GdFormat.F("UPGRADE ALL to level %d", lvl + 1),
                    ["cost"] = GdFormat.F("$%d", uc * idle),
                    ["note"] = GdFormat.F("x%d", idle),
                    ["state"] = idle == 0 ? 3L : (gold < uc ? 1L : 0L),
                    ["tip"] = new List<string>
                    {
                        GdFormat.F("Upgrade all %d to level %d: $%d each, as many as your gold covers.", idle, lvl + 1, uc),
                        GdFormat.F("Level %d: %s", lvl + 1, TowerTipLines(k, lvl + 1)[1]),
                    },
                    ["why"] = idle == 0 ? "They're all busy" : (gold < uc ? GdFormat.F("Need $%d for one", uc) : ""),
                };
            }
            else if (lvl == 3)
            {
                // WC3 tech tree: both level-4 branches, once researched.
                for (int b = 0; b < 2; b++)
                {
                    var B = TltwTables.Branch[k][b];
                    long uc = (long)B["cost"]!;
                    string bName = (string)B["name"]!;
                    items[b == 0 ? 0 : 2] = new GdDict<string, object?>
                    {
                        ["a"] = b == 0 ? (long)LtwHudIds.AUpgrade : (long)TltwIds.ABranchB,
                        ["icon"] = GdFormat.F("t%d_%d", k, b),
                        ["c"] = LtwHudIds.Green,
                        ["name"] = GdFormat.F("ALL to %s", bName),
                        ["cost"] = GdFormat.F("$%d", uc * idle),
                        ["note"] = GdFormat.F("x%d", idle),
                        ["state"] = res != 2 ? 2L : (idle == 0 ? 3L : (gold < uc ? 1L : 0L)),
                        ["tip"] = new List<string>
                        {
                            GdFormat.F("Turn all %d into %s: $%d each, as many as your gold covers.", idle, bName, uc),
                            Cap1((string)B["blurb"]!) + ".",
                        },
                        ["why"] = res != 2 ? GdFormat.F("Research %s first", (string)tk["name"]!) : (idle == 0 ? "They're all busy" : (gold < uc ? GdFormat.F("Need $%d for one", uc) : "")),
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
                ["note"] = GdFormat.F("x%d", own),
                ["state"] = own > 0 ? 0L : 3L,
                ["confirm"] = true,
                ["tip"] = new List<string> { GdFormat.F("Sell the %d you built for %d%% of what they cost (any still working: cancelled, all back).", own, (long)(TltwTables.SellBack * 100)) },
                ["why"] = own > 0 ? "" : "Only whoever built them can sell them",
            };
            items[5] = Back();
            var u = Ts(k, lvl);
            return new GdDict<string, object?>
            {
                ["icon"] = lvl < 4 ? GdFormat.F("t%d", k) : GdFormat.F("t%d_%d", k, lvl - 4),
                ["c"] = TltwTables.TowerCol[k],
                ["title"] = GdFormat.F("%d x %s", n, (string)u["name"]!),
                ["pips"] = new List<long> { 4, Math.Min(lvl, 4) },
                ["sub"] = "Group: every order goes to all of them",
                ["stats"] = new List<object?>
                {
                    new List<string> { "Selected", GdFormat.F("%d", n) },
                    new List<string> { "Busy", GdFormat.F("%d", n - idle) },
                    new List<string> { "Yours", GdFormat.F("%d", own) },
                    new List<string> { "Sell yours", GdFormat.F("$%d", back) },
                },
                ["bar"] = new List<object?>
                {
                    (double)idle / n,
                    GdFormat.F("%d ready for orders", idle),
                    new Rgba(0.85f, 0.65f, 0.15f),
                },
            };
        }
    }
}