using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwGrid
    {
        /// <summary>line_tower_wars.gd:301-329 compute_next: the next cell on the way to the door from every cell
        /// (-1 = none).</summary>
        public static int[] ComputeNext(byte[] kinds, float[] dist)
        {
            var nxt = new int[Cols * Rows];               // PackedInt32Array().resize(COLS * ROWS)
            for (int i = 0; i < nxt.Length; i++)
                nxt[i] = -1;                              // nxt.fill(-1)
            for (int c = 0; c < Cols * Rows; c++)
            {
                if (kinds[c] != 0 || float.IsPositiveInfinity(dist[c]) || c == Exit)
                    continue;
                int cx = c % Cols;
                int cy = c / Cols;
                int best = -1;
                double bd = dist[c];                      // GDScript float is 64-bit: the 32-bit float widens to double
                for (int dy = -1; dy <= 1; dy++)          // dy OUTSIDE, dx inside, like the GDScript loops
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
                        if (kinds[nc] != 0)
                            continue;
                        if (dx != 0 && dy != 0 && (kinds[cy * Cols + nx] != 0 || kinds[ny * Cols + cx] != 0))
                            continue;                     // no corner cutting: both side cells must be open
                        double step = (dx != 0 && dy != 0) ? 1.4142 : 1.0;
                        if (dist[nc] + step <= bd + 0.001 && (best < 0 || dist[nc] < dist[best]))
                            best = nc;                    // bd stays dist[c]: best is NOT updated in bd
                    }
                }
                nxt[c] = best;
            }
            return nxt;
        }

        /// <summary>line_tower_wars.gd:333-343 path_cells: the cells a walking pest takes from the gate to the door.</summary>
        public static List<int> PathCells(int[] nxt)
        {
            var outCells = new List<int>();               // GDScript `out` is a C# keyword
            int c = Entry;
            int guard = 0;
            while (c >= 0 && guard < Cols * Rows)
            {
                outCells.Add(c);
                if (c == Exit)
                    break;
                c = nxt[c];
                guard += 1;
            }
            return outCells;
        }

        /// <summary>line_tower_wars.gd:346-347 path_len: the walking distance from the gate.</summary>
        public static double PathLen(float[] dist)
        {
            return dist[Entry];                           // the 32-bit float widens to double (can be infinity)
        }
    }
}
