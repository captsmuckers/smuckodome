using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1607-1625 _bot_plan: the classic serpentine maze, [cell, kind] in build order (global random: m.Rand).</summary>
        public static List<(int Cell, int Kind)> BotPlan(LtwMatch m, int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1861-1878 _defence_vs: what yard tl's gadgets do to each armour on average (empty with no damage).</summary>
        public static GdDict<string, double> DefenceVs(LtwLane tl)
        {
            throw new NotImplementedException();
        }
    }
}
