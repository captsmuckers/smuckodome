using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:419-420 _lv: a per-level value (an Array: element min(lvl, 3) - 1) or a scalar, as a float.</summary>
        public static double Lv(object? v, int lvl)
        {
            if (v is Array a)
                return TltwTables.Num(a.GetValue(Math.Min(lvl, 3) - 1));
            return TltwTables.Num(v);
        }

        /// <summary>team_line_tower_wars.gd:346-361 _ts: tower k's stats at level lvl (1-3, 4 / 5 = branch 0 / 1).</summary>
        public static GdDict<string, object?> Ts(int k, int lvl)
        {
            var u = TltwTables.Towers[k];
            var res = new GdDict<string, object?>
            {
                ["name"] = u["name"],
                ["blurb"] = u["blurb"],
                ["dmg"] = Lv(u["dmg"], lvl),
                ["rate"] = Lv(u["rate"], lvl),
                ["rng"] = TltwTables.Num(u["rng"]),
                ["air"] = u["air"],
                ["dt"] = u["dt"],
            };
            if (lvl >= 4 && k < 4)
            {
                // The backyard race's branches list every extra they keep.
                res.Merge(TltwTables.Branch[k][lvl - 4], true);
                return res;
            }
            foreach (var kv in u)
            {
                if (res.Has(kv.Key) || kv.Key == "cost" || kv.Key == "id")
                    continue;
                object? v = kv.Value;
                res[kv.Key] = v is Array a && kv.Key != "splash" ? a.GetValue(Math.Min(lvl, 3) - 1) : v;
            }
            if (res.Has("back"))
                res["back"] = (long)TltwTables.Num(res["back"]);
            if (lvl >= 4)
                res.Merge(TltwTables.Branch[k][lvl - 4], true);   // (the other races' branches keep the tower's extras)
            return res;
        }

        /// <summary>team_line_tower_wars.gd:410-416 _spent_at: gold a tower of kind k at level lvl cost in all.</summary>
        public static long SpentAt(int k, int lvl)
        {
            long n = 0;
            for (int i = 0; i < Math.Min(lvl, 3); i++)
                n += ((long[])TltwTables.Towers[k]["cost"]!)[i];
            if (lvl >= 4)
                n += (long)TltwTables.Branch[k][lvl - 4]["cost"]!;
            return n;
        }

        /// <summary>team_line_tower_wars.gd:384-387 kind_for: race r's tower in card slot s (-1: race 0 has only 4).</summary>
        public static int KindFor(int r, int s)
        {
            if (r <= 0)
                return s < 4 ? s : -1;
            return 4 + (r - 1) * Races.Slots + s;
        }

        /// <summary>team_line_tower_wars.gd:390-391 race_of_kind.</summary>
        public static int RaceOfKind(int k)
        {
            return k < 4 ? 0 : 1 + (k - 4) / Races.Slots;
        }

        /// <summary>team_line_tower_wars.gd:394-395 slot_of.</summary>
        public static int SlotOf(int k)
        {
            return k < 4 ? k : (k - 4) % Races.Slots;
        }

        /// <summary>team_line_tower_wars.gd:398-399 race_slots.</summary>
        public static int RaceSlots(int r)
        {
            return r <= 0 ? 4 : Races.Slots;
        }

        /// <summary>team_line_tower_wars.gd:404-407 role_kind: a bot role (0 wall, 1 slow, 2 damage, 3 special, 4 the far end) -> kind.</summary>
        public static int RoleKind(int r, int role)
        {
            if (r <= 0)
                return new[] { 0, 1, 2, 3, 2 }[role];
            return KindFor(r, new[] { 0, 3, 2, 4, 1 }[role]);
        }

        /// <summary>team_line_tower_wars.gd:123-124 vis_of: the model a pest kind uses.</summary>
        public static int VisOf(int k)
        {
            var c = TltwTables.Creeps[k];
            return c.Vis >= 0 ? c.Vis : k;
        }
    }
}