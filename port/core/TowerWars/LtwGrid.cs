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
            // c % Cols and c / Cols are int math (c >= 0); the rest is GDScript float (double) math,
            // each component cast to the 32-bit float Vector2 stores, once.
            return new Vector2((float)((c % Cols - (Cols - 1) * 0.5) * Cell), (float)(-HalfL + (c / Cols + 0.5) * Cell));
        }

        /// <summary>line_tower_wars.gd:231-236 cell_at: the cell under a lane-local point (-1 = off the lawn).</summary>
        public static int CellAt(double lx, double lz)
        {
            int col = (int)Math.Floor((lx + HalfW) / Cell);
            int row = (int)Math.Floor((lz + HalfL) / Cell);
            if (col < 0 || col >= Cols || row < 0 || row >= Rows)
                return -1;
            return row * Cols + col;
        }

        /// <summary>line_tower_wars.gd:254-297 compute_dist: walking distance to the back door from every cell
        /// (float.PositiveInfinity = blocked or cut off). kinds: one byte per cell, 0 = open lawn.</summary>
        public static float[] ComputeDist(byte[] kinds)
        {
            int n = Cols * Rows;
            var dist = new float[n];                    // PackedFloat32Array: 32-bit, like the golden
            for (int i = 0; i < n; i++)
                dist[i] = float.PositiveInfinity;       // dist.fill(INF)
            if (kinds[Exit] != 0)
                return dist;
            dist[Exit] = 0.0f;
            var open = new List<int> { Exit };          // the GDScript Array: duplicates allowed, order decides ties
            var done = new byte[n];
            while (open.Count > 0)
            {
                int bi = 0;                             // first smallest wins (strict <, j from 1), like the GDScript scan
                for (int j = 1; j < open.Count; j++)
                {
                    if (dist[open[j]] < dist[open[bi]])
                        bi = j;
                }
                int c = open[bi];
                open.RemoveAt(bi);
                if (done[c] == 1)
                    continue;
                done[c] = 1;
                int cx = c % Cols;
                int cy = c / Cols;
                for (int dy = -1; dy <= 1; dy++)        // dy OUTSIDE, dx inside, like the GDScript loops
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                            continue;
                        int nx = cx + dx;
                        int ny = cy + dy;
                        if (nx < 0 || nx >= Cols || ny < 0 || ny >= Rows)
                            continue;
                        int nc = ny * Cols + nx;
                        if (kinds[nc] != 0 || done[nc] == 1)
                            continue;
                        double step = 1.0;              // GDScript float is 64-bit: the step stays double
                        if (dx != 0 && dy != 0)
                        {
                            if (kinds[cy * Cols + nx] != 0 || kinds[ny * Cols + cx] != 0)
                                continue;               // no corner cutting: both side cells must be open
                            step = 1.4142;
                        }
                        double nd = dist[c] + step;     // the float widens to double, the sum is double
                        if (nd < dist[nc])              // compared in double
                        {
                            dist[nc] = (float)nd;       // stored back as 32-bit
                            open.Add(nc);
                        }
                    }
                }
            }
            return dist;
        }
    }
}
