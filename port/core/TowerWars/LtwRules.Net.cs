using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:2019-2043 _send_creeps: the pest packet (10 bytes a pest, then the shots); clears the shots. The sending is left out.</summary>
        public static byte[] PackCreeps(LtwMatch m)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:2055-2060 _res_left: research seconds left per card slot.</summary>
        public static List<long> ResLeft(LtwLane l)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:2064-2067 _race_shown.</summary>
        public static int RaceShown(LtwMatch m, LtwLane l)
        {
            throw new NotImplementedException();
        }
    }
}
