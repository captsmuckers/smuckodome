using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// Line Tower Wars' lawn grid (scripts/modes/line_tower_wars.gd:22-30, 218-349): 11 x 18 cells, pests walk from the
    /// gate (row 0, col 5) to the back door (last row, col 5), 8 directions, no corner cutting. Golden:
    /// port/golden/tw_grid (tools/port_export/tw_grid.gd). Card P4-TW-02a (this file), P4-TW-02b (LtwGrid.Path.cs).
    /// </summary>
    public static partial class LtwGrid
    {
        public const int Cols = 11;                         // :22 COLS
        public const int Rows = 18;                         // :23 ROWS
        public const double Cell = 1.3;                     // :24 CELL
        public const double HalfW = Cols * Cell * 0.5;      // :26 HALF_W (7.15)
        public const double HalfL = Rows * Cell * 0.5;      // :27 HALF_L (11.7)
        public const int Entry = 5;                         // :28 ENTRY (row 0, col 5)
        public const int Exit = (Rows - 1) * Cols + 5;      // :29 EXIT (last row, col 5)

        /// <summary>line_tower_wars.gd:226-227 cell_center: the lane-local centre of cell c (x, z).</summary>
        public static Vector2 CellCenter(int c)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:231-236 cell_at: the cell under a lane-local point (-1 = off the lawn).</summary>
        public static int CellAt(double lx, double lz)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:254-297 compute_dist: walking distance to the back door from every cell
        /// (float.PositiveInfinity = blocked or cut off). kinds: one byte per cell, 0 = open lawn.</summary>
        public static float[] ComputeDist(byte[] kinds)
        {
            throw new NotImplementedException();
        }
    }
}
