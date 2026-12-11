using System;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:985-1010 upgrade: levels 1-3, then (researched) branch b as level 4.
        /// "" = started, else why not. The game.fx line is left out.</summary>
        public static string Upgrade(LtwMatch m, int i, int c, int b)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1014-1029 research: pay now for gadget k's level-4 branches.</summary>
        public static string Research(LtwMatch m, int i, int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1032-1039 _research_tick.</summary>
        public static void ResearchTick(LtwMatch m, double dt)
        {
            throw new NotImplementedException();
        }
    }
}
