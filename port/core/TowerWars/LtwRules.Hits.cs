using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1343-1368 _on_hit: the race specials a hit leaves on a pest (chill, dot, amp, stun).
        /// s = the gadget's Stat(); creeps = the server's live pests (id -> pest); li = the shooter's yard. The
        /// `Net.lab == "ltw_races"` counting branch (:1349-1352) is lab-only: leave it out.</summary>
        public static void OnHit(LtwPest d, GdDict<string, object?> s, double mul, int li, GdDict<int, LtwPest> creeps)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1503-1531 _bounce: throw a pest n cells back up the path (trampolines).</summary>
        public static void Bounce(LtwPest d, LtwLane l, int n)
        {
            throw new NotImplementedException();
        }
    }
}
