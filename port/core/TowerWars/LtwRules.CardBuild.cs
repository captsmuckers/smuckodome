using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:3422-3437 _card_build: the top row, nothing selected (fills items[0..5]); returns the portrait ({} = none).</summary>
        public static GdDict<string, object?> CardBuild(LtwClient v, GdDict<string, object?>?[] items, long gold)
        {
            int li = v.MyLane;
            int slot1 = v.Placing >= 0 ? v.Placing - LtwHudIds.ABuild : -1;
            for (int s = 1; s <= Races.Slots; s++)
            {
                int k = v.CardKind(li, s);
                var T = LtwTables.Towers[k];
                long cost = ((long[])T["cost"]!)[0];
                bool poor = gold < cost;
                items[s - 1] = new GdDict<string, object?>
                {
                    ["a"] = (long)(LtwHudIds.ABuild + s),
                    ["icon"] = GdFormat.F("t%d", k),
                    ["c"] = LtwTables.TowerCol[k],
                    ["name"] = T["name"],
                    ["cost"] = GdFormat.F("$%d", cost),
                    ["state"] = poor ? 1L : 0L,
                    ["tip"] = TowerTipLines(k, 1),
                    ["why"] = poor ? GdFormat.F("Need $%d more", cost - gold) : "",
                };
            }
            items[5] = new GdDict<string, object?>
            {
                ["a"] = (long)(LtwHudIds.APage + 1),
                ["glyph"] = "research",
                ["c"] = new Rgba(0.55f, 0.9f, 1.0f),
                ["name"] = "RESEARCH",
                ["cost"] = "",
                ["state"] = 0L,
                ["tip"] = new List<string> { "Research a gadget's level-4 branches: two ways to upgrade a level-3 gadget in place." },
            };
            if (slot1 < 1 || slot1 > Races.Slots)
                return new GdDict<string, object?>();
            int placing = v.CardKind(li, slot1);
            var Tp = LtwTables.Towers[placing];
            long cost0 = ((long[])Tp["cost"]!)[0];
            var dmg = (double[])Tp["dmg"]!;
            var rng = (double[])Tp["rng"]!;
            var cd = (double[])Tp["cd"]!;
            return new GdDict<string, object?>
            {
                ["icon"] = GdFormat.F("t%d", placing),
                ["c"] = LtwTables.TowerCol[placing],
                ["title"] = Tp["name"],
                ["sub"] = LtwTables.Role[placing],
                ["pips"] = new List<long> { 3, 1 },
                ["stats"] = new List<object?>
                {
                    new List<string> { "Damage", GdFormat.F("%d", (long)dmg[0]) },
                    new List<string> { "Range", GdFormat.F("%.1f", rng[0]) },
                    new List<string> { "Rate", GdFormat.F("%.2f s", cd[0]) },
                    new List<string> { "Type", (string)Tp["dt"]! },
                    new List<string> { "Hits", (bool)Tp["air"]! ? "air + ground" : "ground" },
                },
                ["bar"] = new List<object?>
                {
                    Math.Min(1.0, (double)gold / cost0),
                    GdFormat.F("$%d / $%d", Math.Min(gold, cost0), cost0),
                    gold >= cost0 ? new Rgba(0.3f, 0.7f, 0.35f) : new Rgba(0.75f, 0.3f, 0.3f),
                },
            };
        }

        /// <summary>line_tower_wars.gd:3444-3466 _card_research: the RESEARCH page's top row; returns the portrait.</summary>
        public static GdDict<string, object?> CardResearch(LtwClient v, GdDict<string, object?>?[] items, long gold, LtwClRow me)
        {
            var res = me.Res;      // (by card slot 0-4: your race's gadgets)
            var left = me.ResLeft;
            int li = v.MyLane;
            int busy = -1;
            int busyS = 0;
            for (int s = 0; s < Races.Slots; s++)
            {
                int k = v.CardKind(li, s + 1);
                long cost = LtwTables.ResearchCost[k];
                int st = (int)res[s];
                var B = LtwTables.Branch[k];
                var tip = new List<string>
                {
                    GdFormat.F("Lets a level-3 %s become:", (string)LtwTables.Towers[k]["name"]!),
                    GdFormat.F("%s: %s", (string)B[0]["name"]!, (string)B[0]["tip"]!),
                    GdFormat.F("%s: %s", (string)B[1]["name"]!, (string)B[1]["tip"]!),
                    GdFormat.F("Takes %d s.", (long)LtwTables.ResearchT),
                };
                if (st == 1)
                {
                    busy = k;
                    busyS = s;
                }
                items[s] = new GdDict<string, object?>
                {
                    ["a"] = (long)(LtwHudIds.AResearch + s + 1),
                    ["icon"] = GdFormat.F("t%d", k),
                    ["c"] = LtwTables.TowerCol[k],
                    ["name"] = GdFormat.F("RESEARCH %s", (string)LtwTables.Towers[k]["name"]!),
                    ["cost"] = st == 2 ? "DONE" : GdFormat.F("$%d", cost),
                    ["state"] = st == 2 ? 3L : (st == 1 ? 2L : (gold < cost ? 1L : 0L)),
                    ["tip"] = tip,
                    ["note"] = st == 1 ? GdFormat.F("%ds", left[s]) : "",
                    ["sel"] = st == 1,
                    ["why"] = st == 2 ? "" : (st == 1 ? GdFormat.F("Researching: %ds", left[s]) : (gold < cost ? GdFormat.F("Need $%d more", cost - gold) : "")),
                };
            }
            items[5] = new GdDict<string, object?>
            {
                ["a"] = (long)(LtwHudIds.APage + 0),
                ["glyph"] = "back",
                ["c"] = LtwHudIds.Muted,
                ["name"] = "BACK",
                ["cost"] = "",
                ["state"] = 0L,
                ["tip"] = new List<string> { "Back to building." },
            };
            if (busy < 0)
            {
                long done = 0;
                foreach (var r in res)
                    if (r == 2)
                        done++;
                return new GdDict<string, object?>
                {
                    ["glyph"] = "research",
                    ["c"] = new Rgba(0.55f, 0.9f, 1.0f),
                    ["title"] = "RESEARCH",
                    ["sub"] = "Unlock level-4 branches",
                    ["stats"] = new List<object?> { new List<string> { "Done", GdFormat.F("%d / 5", done) } },
                };
            }
            return new GdDict<string, object?>
            {
                ["icon"] = GdFormat.F("t%d", busy),
                ["c"] = LtwTables.TowerCol[busy],
                ["title"] = GdFormat.F("Researching %s", (string)LtwTables.Towers[busy]["name"]!),
                ["sub"] = GdFormat.F("%s or %s", (string)LtwTables.Branch[busy][0]["name"]!, (string)LtwTables.Branch[busy][1]["name"]!),
                ["bar"] = new List<object?>
                {
                    1.0 - (double)left[busyS] / LtwTables.ResearchT,
                    GdFormat.F("%ds", left[busyS]),
                    new Rgba(0.4f, 0.75f, 1.0f),
                },
            };
        }
    }
}