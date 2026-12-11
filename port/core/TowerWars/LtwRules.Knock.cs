using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1309-1314 _alive_lanes: the indexes of the yards still in.</summary>
        public static List<int> AliveLanes(LtwMatch m)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1296-1306 _catch_up: WC3 catch-up gold for yard `victim` when `old` is knocked out.</summary>
        public static void CatchUp(LtwMatch m, int victim, LtwLane old)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1277-1291 _knock_out: yard l is overrun. The game.fx line is left out;
        /// game.announce(text, true) -> m.Said.Add(text).</summary>
        public static void KnockOut(LtwMatch m, LtwLane l)
        {
            throw new NotImplementedException();
        }
    }
}
