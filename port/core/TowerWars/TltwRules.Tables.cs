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
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:346-361 _ts: tower k's stats at level lvl (1-3, 4 / 5 = branch 0 / 1).</summary>
        public static GdDict<string, object?> Ts(int k, int lvl)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:410-416 _spent_at: gold a tower of kind k at level lvl cost in all.</summary>
        public static long SpentAt(int k, int lvl)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:384-387 kind_for: race r's tower in card slot s (-1: race 0 has only 4).</summary>
        public static int KindFor(int r, int s)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:390-391 race_of_kind.</summary>
        public static int RaceOfKind(int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:394-395 slot_of.</summary>
        public static int SlotOf(int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:398-399 race_slots.</summary>
        public static int RaceSlots(int r)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:404-407 role_kind: a bot role (0 wall, 1 slow, 2 damage, 3 special, 4 the far end) -> kind.</summary>
        public static int RoleKind(int r, int role)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:123-124 vis_of: the model a pest kind uses.</summary>
        public static int VisOf(int k)
        {
            throw new NotImplementedException();
        }
    }
}
