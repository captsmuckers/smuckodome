using System;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:909-929 build: yard i builds gadget `kind` on cell c ("" = done, else why not).
        /// The GDScript's game.fx line is left out (Core has no effects).</summary>
        public static string Build(LtwMatch m, int i, int c, int kind)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:933-942 _start_work: start a construction / upgrade (to = the level byte it ends at,
        /// pay = what a cancel gives back).</summary>
        public static void StartWork(LtwMatch m, LtwLane l, int c, double t, int to, long pay)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:946-963 _finish_work: the gadget takes its new level.</summary>
        public static void FinishWork(LtwMatch m, LtwLane l, int c, bool sync = true)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:967-976 _work_tick: count down construction and upgrades.</summary>
        public static void WorkTick(LtwMatch m, double dt)
        {
            throw new NotImplementedException();
        }
    }
}
