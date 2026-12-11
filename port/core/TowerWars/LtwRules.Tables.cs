using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// Line Tower Wars' pure rules (scripts/modes/line_tower_wars.gd), one partial file per card. Data: LtwTables.cs.
    /// Golden: port/golden/ltw_rules (tools/port_export/ltw_rules.gd). This file: card P4-TW-03 (stats and kinds).
    /// </summary>
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:674-689 stat: a gadget's stats at grid level byte lv (1-3 = levels, 4 / 5 = branch
        /// 0 / 1). Values: string, bool, double or long (never an array).</summary>
        public static GdDict<string, object?> Stat(int k, int lv)
        {
            var T = LtwTables.Towers[k];
            int i = Math.Clamp(lv - 1, 0, 2);
            if (lv >= 4 && k <= Races.Slots)
            {
                // The backyard race's branches list every extra they keep (the pool's keep its pulse).
                var out0 = new GdDict<string, object?>
                {
                    ["name"] = T["name"],
                    ["dmg"] = ((double[])T["dmg"]!)[i],
                    ["cd"] = ((double[])T["cd"]!)[i],
                    ["rng"] = ((double[])T["rng"]!)[i],
                    ["dt"] = T["dt"],
                    ["air"] = T["air"],
                    ["tip"] = T["tip"],
                };
                out0.Merge(LtwTables.Branch[k][lv - 4], true);
                return out0;
            }
            var res = new GdDict<string, object?>();
            foreach (var kv in T)
            {
                if (kv.Key == "cost")
                    continue;
                object? v = kv.Value;
                res[kv.Key] = v is double[] da ? da[i] : v is long[] la ? la[i] : v;
            }
            if (lv >= 4)
                res.Merge(LtwTables.Branch[k][lv - 4], true);   // (the other races' branches keep the gadget's extras)
            return res;
        }

        /// <summary>line_tower_wars.gd:738-744 spent_at: gold put into a gadget at level byte lv.</summary>
        public static long SpentAt(int k, int lv)
        {
            long n = 0;
            for (int j = 0; j < Math.Min(lv, 3); j++)
                n += ((long[])LtwTables.Towers[k]["cost"]!)[j];
            if (lv >= 4)
                n += (long)LtwTables.Branch[k][lv - 4]["cost"]!;
            return n;
        }

        /// <summary>line_tower_wars.gd:713-714 kind_for: race r's gadget in slot s (0-4).</summary>
        public static int KindFor(int r, int s)
        {
            return 1 + r * Races.Slots + s;
        }

        /// <summary>line_tower_wars.gd:717-718 race_of_kind.</summary>
        public static int RaceOfKind(int k)
        {
            return (k - 1) / Races.Slots;
        }

        /// <summary>line_tower_wars.gd:721-722 slot_of.</summary>
        public static int SlotOf(int k)
        {
            return (k - 1) % Races.Slots;
        }

        /// <summary>line_tower_wars.gd:139-140 vis_of: the tier-I pest a send is drawn as.</summary>
        public static int VisOf(int k)
        {
            var c = LtwTables.Creeps[k];
            return c.Vis >= 0 ? c.Vis : k;
        }

        /// <summary>line_tower_wars.gd:1159-1163 bold_at: pest HP factor at match time t.</summary>
        public static double BoldAt(double t)
        {
            double b = 1.0 + Math.Min(t, LtwTables.OvertimeAt) / LtwTables.BoldT;
            if (t > LtwTables.OvertimeAt)
                b *= Math.Pow(2.0, (t - LtwTables.OvertimeAt) / LtwTables.OvertimeT);
            return b;
        }
    }
}
