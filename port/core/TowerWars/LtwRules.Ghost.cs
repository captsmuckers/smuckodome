using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd 2146-2149 _would_block: a gadget on c cuts the path from the gate to the door.</summary>
        public static bool WouldBlock(byte[] kinds, int c)
        {
            var k2 = (byte[])kinds.Clone();
            k2[c] = 1;
            return float.IsPositiveInfinity(LtwGrid.ComputeDist(k2)[LtwGrid.Entry]);
        }

        /// <summary>
        /// line_tower_wars.gd 2958-2984 ghost_problem: why gadget k can't go on cell c of yard li, client side ("" = fine;
        /// the server checks again): you're out, something's there, the gate path, the money, the path blocked, a walking
        /// pest on it. pests: the drawn pests (kind, world x, world z); nLanes for the yard's x.
        /// </summary>
        public static string GhostProblem(LtwClient v, int li, int c, int k, IEnumerable<(int K, double X, double Z)> pests, int nLanes)
        {
            if (li >= v.Cl.Count || !v.Cl[li].Alive)
                return "You're out";
            var kinds = v.VisKinds[li];
            if (kinds[c] != 0)
                return "Something's already there";
            if (c == LtwGrid.Entry || c == LtwGrid.Exit)
                return "Keep the gate path clear";
            long gold = v.Cl[li].Gold;
            long cost = ((long[])LtwTables.Towers[k]["cost"]!)[0];
            if (gold < cost)
                return "Need $" + (cost - gold) + " more";
            if (WouldBlock(kinds, c))
                return "That would block the path";
            var cc = LtwGrid.CellCenter(c);
            double cx = LtwSetup.LaneX(li, nLanes);
            foreach (var (pk, x, z) in pests)
                if (!LtwTables.Creeps[pk].Fly && Math.Abs(x - cx - cc.X) < LtwGrid.Cell * 0.95 && Math.Abs(z - cc.Y) < LtwGrid.Cell * 0.95)
                    return "A pest is in the way";
            return "";
        }
    }
}
