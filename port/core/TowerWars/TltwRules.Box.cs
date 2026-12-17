using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        public const int ManyMax = 48;   // team_line_tower_wars.gd:63 MANY_MAX

        /// <summary>
        /// team_line_tower_wars.gd 2908-2934 _ui_pick_box: the drag box. Your team's towers (occ, in its order) whose cell
        /// is inside the box (inBox: the caller's camera test) grouped by yard + kind + level; the biggest group wins, a tie
        /// goes to the later group unless its kind is 0; at most ManyMax a group. best[0] is the selection.
        /// </summary>
        public static List<int> PickBox(Gd.GdDict<int, int[]> occ, int team, Func<int, bool> inBox)
        {
            var order = new List<int>();
            var groups = new Dictionary<int, List<int>>();
            foreach (var kv in occ)
            {
                int key = kv.Key;
                if ((key / TltwGrid.N) / TltwGrid.MaxLanes != team || !inBox(key))
                    continue;
                int g = (key / TltwGrid.N) * 64 + kv.Value[2] * 8 + kv.Value[3];
                if (!groups.TryGetValue(g, out var arr))
                {
                    groups[g] = arr = new List<int>();
                    order.Add(g);
                }
                if (arr.Count < ManyMax)
                    arr.Add(key);
            }
            var best = new List<int>();
            foreach (int g in order)
            {
                var arr = groups[g];
                if (arr.Count > best.Count || (arr.Count == best.Count && (g / 8) % 8 != 0))
                    best = arr;
            }
            return best;
        }
    }
}
