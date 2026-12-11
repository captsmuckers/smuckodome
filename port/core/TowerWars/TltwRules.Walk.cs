using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:1352-1354 _tw_pid: who gets a tower's bounty.</summary>
        public static long TwPid(TltwMatch m, TltwTower tw)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:816-820 _owner_name.</summary>
        public static string OwnerName(TltwMatch m, int L)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1322-1348 _leak. game.sfx / game.fx are left out; game.announce -&gt; m.Said.</summary>
        public static void Leak(TltwMatch m, TltwCreep cr)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1262-1319 _creeps_tick: the gates, then every pest's timers and walk.</summary>
        public static void CreepsTick(TltwMatch m, double dt)
        {
            throw new NotImplementedException();
        }
    }
}
