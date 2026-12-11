using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1938-1954 _sim: one server step of the match (the bots through m.BotsTick).</summary>
        public static void Sim(LtwMatch m, double dt)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1957-1976 _check_end: is there a winner?</summary>
        public static void CheckEnd(LtwMatch m)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1980-1985 _last_out: everyone left went out on the same tick: who held out longest.</summary>
        public static int LastOut(LtwMatch m)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1988-1995 _best_of: the most lives, then the best income.</summary>
        public static int BestOf(LtwMatch m, List<int> ids)
        {
            throw new NotImplementedException();
        }
    }
}
