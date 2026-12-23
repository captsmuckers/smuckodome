using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:3125-3137 pest_tip (cel = _cel, the clock the client has).</summary>
        public static LtwTip PestTip(int k, double hp, long cel)
        {
            var cd = LtwTables.Creeps[k];
            long mx = (long)(cd.Hp * BoldAt(cel));
            var weak = new List<string>();
            foreach (var kv in Races.Mult)
                if (kv.Value.Get(cd.Arm, 1.0) > 1.05)
                    weak.Add(kv.Key);
            var lines = new List<string>
            {
                Cap1(cd.Tip) + ".",
                GdFormat.F("HP %d / %d · speed %.1f", (long)(mx * hp), mx, cd.Spd),
                GdFormat.F("Costs %d li%s%s", cd.Lives, cd.Lives == 1 ? "fe" : "ves", weak.Count == 0 ? "" : " · weak to " + string.Join(", ", weak)),
            };
            if (cd.Heavy)
                lines.Add("Heavy: no bouncing, half slow");
            return new LtwTip { Title = cd.Name, C = LtwTables.CreepCol[VisOf(k)], Lines = lines, Cost = GdFormat.F("Bounty $%d", cd.Bounty) };
        }

        /// <summary>line_tower_wars.gd:3107-3117 tower_tip, with its inputs passed in: k / lv = _vis_kinds / _vis_lvls[li][c], mine = li == _my_lane(), selected = _sel == c, owner = _cl[li][1] (or "?").</summary>
        public static LtwTip TowerTip(int k, int lv, bool mine, bool selected, string owner)
        {
            long spent = SpentAt(k, lv);
            var lines = TowerTipLines(k, lv);
            var T = LtwTables.Towers[k];
            string cost = lv < 3 ? GdFormat.F("Upgrade $%d", ((long[])T["cost"]!)[lv])
                : lv == 3 ? "Branches at level 4" : "Max level";
            cost += GdFormat.F(" · sells $%d", (long)Math.Floor(spent * LtwTables.SellBack));
            return new LtwTip
            {
                Title = lv < 4 ? GdFormat.F("%s  lv %d", (string)T["name"]!, lv) : GdFormat.Str(Stat(k, lv)["name"]),
                C = LtwTables.TowerCol[k],
                Lines = lines,
                Cost = mine ? cost : GdFormat.F("%s's alley", owner),
                Hint = mine && !selected ? "Click to select" : "",
            };
        }

        /// <summary>line_tower_wars.gd:3275-3276 _mmss.</summary>
        public static string Mmss(long s)
        {
            return GdFormat.F("%d:%02d", s / 60, s % 60);
        }

        /// <summary>line_tower_wars.gd:2109-2132 hud(): the base HUD's lines.</summary>
        public static LtwHudView Hud(LtwMatch m)
        {
            if (m.Picking)
                return new LtwHudView { Title = "", Timer = -1.0, Lines = new List<string>(), Center = "" };   // (the race card has the screen)
            var lines = new List<string> { "WHO SENDS TO WHOM (lives):" };
            var ring = new List<string>();
            foreach (var l in m.Lanes)
                ring.Add(GdFormat.F("%s %s", Left(GdStrings.TrimPrefix(l.Name, "Bot "), 9), l.Alive ? GdFormat.F("%d", l.Lives) : "OUT"));
            for (int j = 0; j < ring.Count; j += 3)
            {
                var chunk = ring.GetRange(j, Math.Min(3, ring.Count - j));
                lines.Add("  " + string.Join(" > ", chunk) + (j + 3 < ring.Count ? " >" : GdFormat.F(" > %s", GdStrings.GetSlice(ring[0], " ", 0))));
            }
            lines.Add(GdFormat.F("Income every %d s  (next in %d s)", (long)LtwTables.IncomeT, (long)Math.Ceiling(m.IncomeT)));
            string nxt = "";
            for (int k = 0; k < LtwTables.Creeps.Length; k++)
            {
                if (!Unlocked(m, k))
                {
                    long s = (long)(LtwTables.Creeps[k].Unlock - m.Clock);
                    nxt = GdFormat.F("Next unlock: %s in %d:%02d", LtwTables.Creeps[k].Name, s / 60, s % 60);
                    break;
                }
            }
            if (nxt != "")
                lines.Add(nxt);
            if (m.Clock >= LtwTables.RushAt)
                lines.Add(GdFormat.F("RUSH HOUR: free pests for everyone every %d s", (long)LtwTables.RushT));
            return new LtwHudView { Title = Title, Timer = m.TimeLeft, Lines = lines, Center = "" };
        }

        /// <summary>String.left(n) (line_tower_wars.gd:2117): the first n code points, the whole string if shorter.</summary>
        static string Left(string s, int n)
        {
            if (n >= s.Length)
                return s;
            int count = 0, i = 0;
            while (i < s.Length && count < n)
            {
                i += char.IsHighSurrogate(s[i]) && i + 1 < s.Length ? 2 : 1;
                count++;
            }
            return s.Substring(0, i);
        }
    }
}