using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3434-3501 _card_tower (me = the body: v.HasBody / BodyPid); returns the portrait.</summary>
        public static GdDict<string, object?> CardTower(TltwClient v, GdDict<string, object?>?[] items, long gold, int myL)
        {
            var tw = v.Occ[v.Sel];
            int k = tw[2];
            int lvl = tw[3];
            var tk = TltwTables.Towers[k];
            bool own = tw[4] == myL;
            long spent = SpentAt(k, lvl);
            var mine = v.Cs.Me.Get(v.HasBody ? v.BodyPid : v.MyId, null!);   // (null = [])
            int res = MyRes(mine, k);
            var u = Ts(k, lvl);
            string uname = (string)u["name"]!;
            string icon = lvl < 4 ? GdFormat.F("t%d", k) : GdFormat.F("t%d_%d", k, lvl - 4);
            int like = 0;
            foreach (var kv in v.Occ)
            {
                var occ = kv.Value;
                if (kv.Key / TltwGrid.N == v.Sel / TltwGrid.N && occ[2] == k && occ[3] == lvl)
                    like++;
            }
            items[3] = new GdDict<string, object?>
            {
                ["a"] = (long)LtwHudIds.AAll,
                ["glyph"] = "all",
                ["c"] = TltwTables.TowerCol[k],
                ["name"] = "SELECT ALL",
                ["cost"] = GdFormat.F("x%d", like),
                ["state"] = like > 1 ? 0L : 3L,
                ["tip"] = new List<string>
                {
                    GdFormat.F("Select every %s at this level in this alley (%d), then upgrade or sell them all at once.", uname, like),
                    "Mouse: double-click or Ctrl+click one, or drag a box over them.",
                },
                ["why"] = like <= 1 ? "It's the only one" : "",
            };
            int busy = v.Busy(v.Sel);
            if (busy != 0)
            {
                // WC3: a construction site / an upgrade in progress can only be cancelled (whoever paid: all back).
                double left = v.WorkLeft(v.Sel);
                long pay = busy == 1 ? ((long[])tk["cost"]!)[0] : (lvl < 3 ? ((long[])tk["cost"]!)[lvl] : (long)TltwTables.Branch[k][0]["cost"]!);
                long cl = (long)Math.Ceiling(left);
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
                    ["tip"] = new List<string> { GdFormat.F("Cancel the %s: whoever paid gets all $%d back.", busy == 1 ? "construction" : "upgrade", pay) },
                };
                items[5] = Back();
                double tt = busy == 1 ? TltwTables.BuildT : TltwTables.UpT[Math.Min(lvl + 1, 4)];
                return new GdDict<string, object?>
                {
                    ["icon"] = icon,
                    ["c"] = TltwTables.TowerCol[k],
                    ["title"] = uname,
                    ["pips"] = new List<long> { 4, Math.Min(lvl, 4) },
                    ["sub"] = busy == 1 ? "Under construction" : "Upgrading",
                    ["stats"] = new List<object?>
                    {
                        new List<string> { "Level", GdFormat.F("%d", (long)Math.Min(lvl, 4)) },
                        new List<string> { "Cancel", GdFormat.F("+$%d", pay) },
                    },
                    ["bar"] = new List<object?>
                    {
                        GdMath.Clamp(1.0 - left / tt, 0.0, 1.0),
                        GdFormat.F("%s  %ds", busy == 1 ? "Building" : "Upgrading", cl),
                        new Rgba(0.45f, 0.9f, 0.5f),
                    },
                };
            }
            if (lvl == 3)
            {
                // WC3 tech tree: two level-4 branches, once YOU researched it (the RESEARCH page).
                for (int b = 0; b < 2; b++)
                {
                    var B = TltwTables.Branch[k][b];
                    long uc = (long)B["cost"]!;
                    var tip = TowerTipLines(k, 4 + b);
                    if (res != 2)
                        tip.Add(GdFormat.F("Needs your %s research (RESEARCH page).", (string)tk["name"]!));
                    items[b == 0 ? 0 : 2] = new GdDict<string, object?>
                    {
                        ["a"] = b == 0 ? (long)LtwHudIds.AUpgrade : (long)TltwIds.ABranchB,
                        ["icon"] = GdFormat.F("t%d_%d", k, b),
                        ["c"] = LtwHudIds.Green,
                        ["name"] = GdFormat.F("UPGRADE to %s", (string)B["name"]!),
                        ["cost"] = GdFormat.F("$%d", uc),
                        ["state"] = res != 2 ? 2L : (gold < uc ? 1L : 0L),
                        ["note"] = res == 0 ? "RES" : (res == 1 ? GdFormat.F("%ds", mine!.ResLeft[SlotOf(k)]) : ""),
                        ["tip"] = tip,
                        ["why"] = res != 2 ? GdFormat.F("Research %s first", (string)tk["name"]!) : (gold < uc ? GdFormat.F("Need $%d more", uc - gold) : ""),
                    };
                }
            }
            else if (lvl < 3)
            {
                long uc = ((long[])tk["cost"]!)[lvl];
                var nxt = TowerTipLines(k, lvl + 1);
                items[0] = new GdDict<string, object?>
                {
                    ["a"] = (long)LtwHudIds.AUpgrade,
                    ["glyph"] = "up",
                    ["c"] = LtwHudIds.Green,
                    ["name"] = GdFormat.F("UPGRADE to level %d", lvl + 1),
                    ["cost"] = GdFormat.F("$%d", uc),
                    ["state"] = gold < uc ? 1L : 0L,
                    ["tip"] = new List<string> { GdFormat.F("Level %d: %s", lvl + 1, nxt[1]), "Anyone on the team can pay for it." },
                    ["why"] = gold < uc ? GdFormat.F("Need $%d more", uc - gold) : "",
                };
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
                    ["tip"] = new List<string> { GdFormat.F("%s is the top of the tree.", uname) },
                    ["why"] = "Already maxed",
                };
            }
            long sells = (long)Math.Floor(spent * TltwTables.SellBack);
            items[1] = new GdDict<string, object?>
            {
                ["a"] = (long)LtwHudIds.ASell,
                ["glyph"] = "sell",
                ["c"] = LtwHudIds.Gold,
                ["name"] = "SELL",
                ["cost"] = GdFormat.F("+$%d", sells),
                ["state"] = own ? 0L : 3L,
                ["confirm"] = true,
                ["tip"] = new List<string> { GdFormat.F("Sell it for %d%% of what it cost.", (long)(TltwTables.SellBack * 100)) },
                ["why"] = own ? "" : "Only whoever built it can sell it",
            };
            items[5] = Back();
            var stats = new List<object?>
            {
                new List<string> { "Damage", GdFormat.F("%d", (long)TltwTables.Num(u["dmg"])) },
                new List<string> { "Range", GdFormat.F("%.1f", TltwTables.Num(u["rng"])) },
                new List<string> { "Rate", GdFormat.F("%.2f s", TltwTables.Num(u["rate"])) },
                new List<string> { "Type", (string)u["dt"]! },
                new List<string> { "Hits", (bool)u["air"]! ? "air + ground" : "ground" },
            };
            if (u.Has("slow"))
                stats.Add(new List<string> { "Slow", GdFormat.F("%d%%", (long)(TltwTables.Num(u["slow"]) * 100)) });
            if (u.Has("chill"))
                stats.Add(new List<string> { "Chill", GdFormat.F("%d%%", (long)(TltwTables.Num(u["chill"]) * 100)) });
            if (u.Has("back"))
                stats.Add(new List<string> { "Bounce", GdFormat.F("%d squares%s", (long)TltwTables.Num(u["back"]), u.Has("multi") && (bool)u["multi"]! ? " (all)" : "") });
            if (u.Has("chain"))
                stats.Add(new List<string> { "Chain", GdFormat.F("%d", (long)TltwTables.Num(u["chain"])) });
            stats.Add(new List<string> { "Sells for", GdFormat.F("$%d", sells) });
            string barT = lvl < 3 ? GdFormat.F("Upgrade to level %d: $%d", lvl + 1, ((long[])tk["cost"]!)[lvl]) : (lvl == 3 ? "Pick a branch" : "MAX");
            return new GdDict<string, object?>
            {
                ["icon"] = icon,
                ["c"] = TltwTables.TowerCol[k],
                ["title"] = uname,
                ["pips"] = new List<long> { 4, Math.Min(lvl, 4) },
                ["sub"] = GdFormat.F("Built by %s", OwnerL(v, tw)),
                ["stats"] = stats,
                ["bar"] = new List<object?>
                {
                    Math.Min(lvl, 4) / 4.0,
                    barT,
                    new Rgba(0.85f, 0.65f, 0.15f),
                },
            };
        }

        /// <summary>team_line_tower_wars.gd:3460 / 3485: the BACK item (identical in both branches).</summary>
        static GdDict<string, object?> Back() => new GdDict<string, object?>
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