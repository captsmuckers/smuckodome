using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:761-766 _lane_of_pid (the server half): pid's yard, or -1.</summary>
        public static int LaneOfPid(LtwMatch m, long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:535-546 _bot_race: a bot's pick, leaning toward races nobody has yet (global random: m.Rand).</summary>
        public static int BotRace(LtwMatch m)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:552-563 _srv_pick: pid picks race r (Races.Random = RANDOM). "" = picked, else why not.</summary>
        public static string SrvPick(LtwMatch m, long pid, int r)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:566-580 _pick_tick: bots pick a few seconds in; the pick ends when time's up or every human has picked.</summary>
        public static void PickTick(LtwMatch m, double dt)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:583-592 _end_pick: whoever hasn't picked gets a random race. The print line is left out.</summary>
        public static void EndPick(LtwMatch m)
        {
            throw new NotImplementedException();
        }
    }
}
