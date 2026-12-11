using System;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1101-1106 target_of: the next yard still alive after yard i (wrapping), or -1.</summary>
        public static int TargetOf(LtwMatch m, int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1109-1110 unlocked.</summary>
        public static bool Unlocked(LtwMatch m, int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1113-1137 send: yard i sends pest kind k at its target. "" = sent, else why not
        /// (player-visible text, exactly as the GDScript formats it).</summary>
        public static string Send(LtwMatch m, int i, int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1141-1150 _stock_tick: WC3 send stock refills one at a time once unlocked.</summary>
        public static void StockTick(LtwMatch m, double dt)
        {
            throw new NotImplementedException();
        }
    }
}
