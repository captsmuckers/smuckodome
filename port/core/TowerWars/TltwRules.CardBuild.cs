using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3367-3370 _my_race.</summary>
        public static int MyRace(TltwClient v)
        {
            var mine = v.Cs.Me.Get(v.MyId, null!);
            return mine != null ? Math.Clamp(mine.Race, 0, Races.N - 1) : 0;
        }

        /// <summary>team_line_tower_wars.gd:3373-3377 _card_kind.</summary>
        public static int CardKind(TltwClient v, int j)
        {
            if (j < 0 || j >= Races.Slots)
                return -1;
            return KindFor(MyRace(v), j);
        }

        /// <summary>team_line_tower_wars.gd:3380-3384 _my_res (mine null = []).</summary>
        public static int MyRes(TltwMeRow? mine, int k)
        {
            if (mine == null || RaceOfKind(k) != Math.Clamp(mine.Race, 0, Races.N - 1))
                return 0;
            return (int)mine.Res[SlotOf(k)];
        }

        /// <summary>team_line_tower_wars.gd:3387-3404 _card_build; returns the portrait ({} = none).</summary>
        public static GdDict<string, object?> CardBuild(TltwClient v, GdDict<string, object?>?[] items, long gold)
        {
            int placing = v.Placing >= 0 ? CardKind(v, v.Placing - LtwHudIds.ABuild) : -1;
            int race = MyRace(v);
            for (int j = 0; j < RaceSlots(race); j++)
            {
                int k = KindFor(race, j);
                var tk = TltwTables.Towers[k];
                long cost = ((long[])tk["cost"]!)[0];
                bool poor = gold < cost;
                items[j] = new GdDict<string, object?>
                {
                    ["a"] = (long)(LtwHudIds.ABuild + j),
                    ["icon"] = GdFormat.F("t%d", k),
                    ["c"] = TltwTables.TowerCol[k],
                    ["name"] = (string)tk["name"]!,
                    ["cost"] = GdFormat.F("$%d", cost),
                    ["state"] = poor ? 1L : 0L,
                    ["tip"] = TowerTipLines(k, 1),
                    ["why"] = poor ? GdFormat.F("Need $%d more", cost - gold) : "",
                };
            }
            items[5] = new GdDict<string, object?>
            {
                ["a"] = (long)(LtwHudIds.APage + 3),
                ["glyph"] = "research",
                ["c"] = new Rgba(0.55f, 0.9f, 1.0f),
                ["name"] = "RESEARCH",
                ["cost"] = "",
                ["state"] = 0L,
                ["tip"] = new List<string> { "Research a tower's level-4 branches: two ways to upgrade a level-3 tower in place (your own research)." },
            };
            if (placing < 0 || placing >= TltwTables.Towers.Count)
                return new GdDict<string, object?>();
            var tp = TltwTables.Towers[placing];
            long cost0 = ((long[])tp["cost"]!)[0];
            return new GdDict<string, object?>
            {
                ["icon"] = GdFormat.F("t%d", placing),
                ["c"] = TltwTables.TowerCol[placing],
                ["title"] = (string)tp["name"]!,
                ["sub"] = Cap1((string)tp["blurb"]!),
                ["pips"] = new List<long> { 3, 1 },
                ["stats"] = new List<object?>
                {
                    new List<string> { "Damage", GdFormat.F("%d", (long)Lv(tp["dmg"], 1)) },
                    new List<string> { "Range", GdFormat.F("%.1f", TltwTables.Num(tp["rng"])) },
                    new List<string> { "Rate", GdFormat.F("%.2f s", Lv(tp["rate"], 1)) },
                    new List<string> { "Hits", (bool)tp["air"]! ? "air + ground" : "ground" },
                },
                ["bar"] = new List<object?>
                {
                    Math.Min(1.0, (double)gold / cost0),
                    GdFormat.F("$%d / $%d", Math.Min(gold, cost0), cost0),
                    gold >= cost0 ? new Rgba(0.3f, 0.7f, 0.35f) : new Rgba(0.75f, 0.3f, 0.3f),
                },
            };
        }

        /// <summary>team_line_tower_wars.gd:3407-3431 _card_research; returns the portrait.</summary>
        public static GdDict<string, object?> CardResearch(TltwClient v, GdDict<string, object?>?[] items, long gold, TltwMeRow? mine)
        {
            var res = mine?.Res ?? new List<long> { 0, 0, 0, 0, 0 };   // (by card slot: your race's towers)
            var left = mine?.ResLeft ?? new List<long> { 0, 0, 0, 0, 0 };
            int race = MyRace(v);
            int busy = -1;
            int busyJ = 0;
            for (int j = 0; j < RaceSlots(race); j++)
            {
                int k = KindFor(race, j);
                long cost = TltwTables.ResearchCost[k];
                int st = (int)res[j];
                var b = TltwTables.Branch[k];
                if (st == 1)
                {
                    busy = k;
                    busyJ = j;
                }
                items[j] = new GdDict<string, object?>
                {
                    ["a"] = (long)(TltwIds.AResearch + j),
                    ["icon"] = GdFormat.F("t%d", k),
                    ["c"] = TltwTables.TowerCol[k],
                    ["name"] = GdFormat.F("RESEARCH %s", (string)TltwTables.Towers[k]["name"]!),
                    ["cost"] = st == 2 ? "DONE" : GdFormat.F("$%d", cost),
                    ["state"] = st == 2 ? 3L : (st == 1 ? 2L : (gold < cost ? 1L : 0L)),
                    ["tip"] = new List<string>
                    {
                        GdFormat.F("Lets a level-3 %s become:", (string)TltwTables.Towers[k]["name"]!),
                        GdFormat.F("%s: %s", (string)b[0]["name"]!, (string)b[0]["blurb"]!),
                        GdFormat.F("%s: %s", (string)b[1]["name"]!, (string)b[1]["blurb"]!),
                        GdFormat.F("Takes %d s.", (long)TltwTables.ResearchT),
                    },
                    ["note"] = st == 1 ? GdFormat.F("%ds", left[j]) : "",
                    ["sel"] = st == 1,
                    ["why"] = st == 2 ? "" : (st == 1 ? GdFormat.F("Researching: %ds", left[j]) : (gold < cost ? GdFormat.F("Need $%d more", cost - gold) : "")),
                };
            }
            items[5] = new GdDict<string, object?>
            {
                ["a"] = (long)(LtwHudIds.APage + 2),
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
                    ["stats"] = new List<object?> { new List<string> { "Done", GdFormat.F("%d / %d", done, RaceSlots(race)) } },
                };
            }
            return new GdDict<string, object?>
            {
                ["icon"] = GdFormat.F("t%d", busy),
                ["c"] = TltwTables.TowerCol[busy],
                ["title"] = GdFormat.F("Researching %s", (string)TltwTables.Towers[busy]["name"]!),
                ["sub"] = GdFormat.F("%s or %s", (string)TltwTables.Branch[busy][0]["name"]!, (string)TltwTables.Branch[busy][1]["name"]!),
                ["bar"] = new List<object?>
                {
                    1.0 - (double)left[busyJ] / Math.Max(1.0, TltwTables.ResearchT / v.Cs.Pace),
                    GdFormat.F("%ds", left[busyJ]),
                    new Rgba(0.4f, 0.75f, 1.0f),
                },
            };
        }
    }
}