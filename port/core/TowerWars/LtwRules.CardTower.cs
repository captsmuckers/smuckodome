using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:3473-3537 _card_tower: a gadget selected: upgrade / branches, sell, select all, back (or cancel while building); returns the portrait.</summary>
        public static GdDict<string, object?> CardTower(LtwClient v, GdDict<string, object?>?[] items, long gold, int li, int c)
        {
            int tk = v.VisKinds[li][c];
            int lv = v.VisLvls[li][c];
            var T = LtwTables.Towers[tk];
            long spent = SpentAt(tk, lv);
            var me = v.Cl[li];
            int res = (int)me.Res[SlotOf(tk)];
            int busy = v.VisBusy[li][c];
            int like = 0;
            for (int j = 0; j < LtwGrid.Cols * LtwGrid.Rows; j++)
            {
                if (v.VisKinds[li][j] == tk && v.VisLvls[li][j] == lv)
                    like++;
            }
            var S = Stat(tk, lv);
            items[3] = new GdDict<string, object?>
            {
                ["a"] = (long)LtwHudIds.AAll,
                ["glyph"] = "all",
                ["c"] = LtwTables.TowerCol[tk],
                ["name"] = "SELECT ALL",
                ["cost"] = GdFormat.F("x%d", (long)like),
                ["state"] = like > 1 ? 0L : 3L,
                ["tip"] = new List<string>
                {
                    GdFormat.F("Select every %s at this level in your alley (%d), then upgrade or sell them all at once.", (string)S["name"]!, (long)like),
                    "Mouse: double-click or Ctrl+click one, or drag a box over them.",
                },
                ["why"] = like <= 1 ? "It's the only one" : "",
            };
            if (busy != 0)
            {
                // WC3: a construction site / an upgrade in progress can only be cancelled (the whole price back).
                double left = v.WorkLeft(li, c);
                long cl = (long)Math.Ceiling(left);
                long pay = busy == 1 ? ((long[])T["cost"]!)[0] : (lv < 3 ? ((long[])T["cost"]!)[lv] : (long)LtwTables.Branch[tk][0]["cost"]!);
                items[0] = new GdDict<string, object?>
                {
                    ["a"] = (long)LtwHudIds.AUpgrade,
                    ["glyph"] = "up",
                    ["c"] = LtwHudIds.Green,
                    ["name"] = busy == 1 ? "BUILDING" : "UPGRADING",
                    ["cost"] = GdFormat.F("%ds", cl),
                    ["state"] = 3L,
                    ["tip"] = new List<string> { GdFormat.F("%s: %d s left. It doesn't shoot until it's done.", busy == 1 ? "Under construction" : "Upgrading", cl) },
                    ["why"] = GdFormat.F("%s: %ds left", busy == 1 ? "Building" : "Upgrading", cl),
                };
                items[1] = new GdDict<string, object?>
                {
                    ["a"] = (long)LtwHudIds.ASell,
                    ["glyph"] = "cancel",
                    ["c"] = LtwHudIds.Red,
                    ["name"] = "CANCEL",
                    ["cost"] = GdFormat.F("+$%d", pay),
                    ["state"] = 0L,
                    ["tip"] = new List<string> { GdFormat.F("Cancel the %s: all $%d back.", busy == 1 ? "construction" : "upgrade", pay) },
                };
                items[5] = BackItem();
                double tt = busy == 1 ? LtwTables.BuildT : LtwTables.UpT[Math.Min(lv + 1, 4)];   // work_time(busy, lv)
                return new GdDict<string, object?>
                {
                    ["icon"] = lv < 4 ? GdFormat.F("t%d", tk) : GdFormat.F("t%d_%d", tk, lv - 4),
                    ["c"] = LtwTables.TowerCol[tk],
                    ["title"] = (string)S["name"]!,
                    ["pips"] = new List<long> { 4, Math.Min(lv, 4) },
                    ["sub"] = busy == 1 ? "Under construction" : "Upgrading",
                    ["stats"] = new List<object?>
                    {
                        new List<string> { "Level", GdFormat.F("%d", (long)Math.Min(lv, 4)) },
                        new List<string> { "Cancel", GdFormat.F("+$%d", pay) },
                    },
                    ["bar"] = new List<object?>
                    {
                        Math.Clamp(1.0 - left / tt, 0.0, 1.0),
                        GdFormat.F("%s  %ds", busy == 1 ? "Building" : "Upgrading", cl),
                        new Rgba(0.45f, 0.9f, 0.5f),
                    },
                };
            }
            if (lv < 3)
            {
                long uc = ((long[])T["cost"]!)[lv];
                items[0] = new GdDict<string, object?>
                {
                    ["a"] = (long)LtwHudIds.AUpgrade,
                    ["glyph"] = "up",
                    ["c"] = LtwHudIds.Green,
                    ["name"] = GdFormat.F("UPGRADE to level %d", lv + 1),
                    ["cost"] = GdFormat.F("$%d", uc),
                    ["state"] = gold < uc ? 1L : 0L,
                    ["tip"] = new List<string> { GdFormat.F("Level %d: %s", lv + 1, TowerTipLines(tk, lv + 1)[1]) },
                    ["why"] = gold < uc ? GdFormat.F("Need $%d more", uc - gold) : "",
                };
            }
            else if (lv == 3)
            {
                // WC3 tech tree: two level-4 branches, once researched (the RESEARCH page).
                for (int b = 0; b < 2; b++)
                {
                    var B = LtwTables.Branch[tk][b];
                    long uc = (long)B["cost"]!;
                    int stt = res != 2 ? 2 : (gold < uc ? 1 : 0);
                    var tip = TowerTipLines(tk, 4 + b);
                    if (res != 2)
                        tip.Add(GdFormat.F("Needs %s research (RESEARCH page).", (string)T["name"]!));
                    items[b == 0 ? 0 : 2] = new GdDict<string, object?>
                    {
                        ["a"] = (long)(b == 0 ? LtwHudIds.AUpgrade : LtwHudIds.ABranchB),
                        ["icon"] = GdFormat.F("t%d_%d", tk, b),
                        ["c"] = LtwHudIds.Green,
                        ["name"] = GdFormat.F("UPGRADE to %s", (string)B["name"]!),
                        ["cost"] = GdFormat.F("$%d", uc),
                        ["state"] = (long)stt,
                        ["note"] = res == 0 ? "RES" : (res == 1 ? GdFormat.F("%ds", me.ResLeft[SlotOf(tk)]) : ""),
                        ["tip"] = tip,
                        ["why"] = res != 2 ? GdFormat.F("Research %s first", (string)T["name"]!) : (gold < uc ? GdFormat.F("Need $%d more", uc - gold) : ""),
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
                    ["tip"] = new List<string> { GdFormat.F("%s is the top of the tree.", (string)S["name"]!) },
                    ["why"] = "Already maxed",
                };
            }
            items[1] = new GdDict<string, object?>
            {
                ["a"] = (long)LtwHudIds.ASell,
                ["glyph"] = "sell",
                ["c"] = LtwHudIds.Gold,
                ["name"] = "SELL",
                ["cost"] = GdFormat.F("+$%d", (long)Math.Floor(spent * LtwTables.SellBack)),
                ["state"] = 0L,
                ["confirm"] = true,
                ["tip"] = new List<string> { GdFormat.F("Sell it for %d%% of what it cost.", (long)(LtwTables.SellBack * 100)) },
            };
            items[5] = BackItem();
            var stats = new List<object?>
            {
                new List<string> { "Damage", GdFormat.F("%d", (long)LtwTables.Num(S["dmg"])) },
                new List<string> { "Range", GdFormat.F("%.1f", LtwTables.Num(S["rng"])) },
                new List<string> { "Rate", GdFormat.F("%.2f s", LtwTables.Num(S["cd"])) },
                new List<string> { "Type", (string)S["dt"]! },
                new List<string> { "Hits", (bool)S["air"]! ? "air + ground" : "ground" },
            };
            if (S.Has("slow"))
                stats.Add(new List<string> { "Slow", GdFormat.F("%d%%", (long)(LtwTables.Num(S["slow"]) * 100)) });
            if (S.Has("chill"))
                stats.Add(new List<string> { "Chill", GdFormat.F("%d%%", (long)(LtwTables.Num(S["chill"]) * 100)) });
            if (S.Has("back"))
                stats.Add(new List<string> { "Bounce", GdFormat.F("%d tiles%s", (long)LtwTables.Num(S["back"]), (bool)S.Get("multi", false)! ? " (all)" : "") });
            if (S.Has("splash"))
                stats.Add(new List<string> { "Splash", GdFormat.F("%.1f m", LtwTables.Num(S["splash"])) });
            if (S.Has("chain"))
                stats.Add(new List<string> { "Chain", GdFormat.F("%d", (long)LtwTables.Num(S["chain"])) });
            string barT = lv < 3 ? GdFormat.F("Upgrade to level %d: $%d", lv + 1, ((long[])T["cost"]!)[lv]) : (lv == 3 ? "Pick a branch" : "MAX");
            return new GdDict<string, object?>
            {
                ["icon"] = lv < 4 ? GdFormat.F("t%d", tk) : GdFormat.F("t%d_%d", tk, lv - 4),
                ["c"] = LtwTables.TowerCol[tk],
                ["title"] = (string)S["name"]!,
                ["pips"] = new List<long> { 4, Math.Min(lv, 4) },
                ["sub"] = lv >= 4 ? Cap1(GdFormat.Str(S["tip"])) : LtwTables.Role[tk],
                ["stats"] = stats,
                ["bar"] = new List<object?> { Math.Min(lv, 4) / 4.0, barT, new Rgba(0.85f, 0.65f, 0.15f) },
            };
        }

        /// <summary>line_tower_wars.gd:3497 / :3522: the BACK item (used twice).</summary>
        static GdDict<string, object?> BackItem() => new GdDict<string, object?>
        {
            ["a"] = (long)LtwHudIds.ADeselect,
            ["glyph"] = "back",
            ["c"] = LtwHudIds.Muted,
            ["name"] = "BACK",
            ["cost"] = "",
            ["state"] = 0L,
            ["tip"] = new List<string> { "Back to building (or RMB / Esc)." },
        };
    }
}