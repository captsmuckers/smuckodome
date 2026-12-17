using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        public const int ManyMax = 64;   // line_tower_wars.gd:61 MANY_MAX

        /// <summary>
        /// line_tower_wars.gd 3040-3066 _ui_pick_box: the WC3 drag box. Your gadgets whose cell is inside the box (inBox:
        /// the caller's camera test) grouped by kind + level (in cell order); the biggest group wins, a tie goes to the later
        /// group unless its kind is a sprinkler (slot 0); at most ManyMax a group. Empty: nothing picked; else best[0] is
        /// the selection and the group is the many when it has more than one.
        /// </summary>
        public static List<int> PickBox(byte[] kinds, byte[] lvls, Func<int, bool> inBox)
        {
            var order = new List<int>();
            var groups = new Dictionary<int, List<int>>();
            for (int c = 0; c < kinds.Length; c++)
            {
                if (kinds[c] == 0 || !inBox(c))
                    continue;
                int key = kinds[c] * 16 + lvls[c];
                if (!groups.TryGetValue(key, out var g))
                {
                    groups[key] = g = new List<int>();
                    order.Add(key);
                }
                if (g.Count < ManyMax)
                    g.Add(c);
            }
            var best = new List<int>();
            foreach (int key in order)
            {
                var g = groups[key];
                if (g.Count > best.Count || (g.Count == best.Count && SlotOf(key / 16) != 0))
                    best = g;
            }
            return best;
        }
    }
}
