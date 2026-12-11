using System;
using System.Numerics;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// Team Line Tower Wars' yards (scripts/modes/team_line_tower_wars.gd:66-76, 276-312): 2 x 8 yards of 7 x 16 cells
    /// either side of the street (RED, team 0, on -x; BLUE on +x). The GDScript functions are instance methods but
    /// only read constants. Golden: port/golden/tw_grid (tools/port_export/tw_grid.gd). Card P4-TW-02c (this file),
    /// P4-TW-02d (TltwGrid.Flow.cs).
    /// </summary>
    public static partial class TltwGrid
    {
        public const int Cols = 7;                            // :66 COLS
        public const int Rows = 16;                           // :67 ROWS
        public const int N = Cols * Rows;                     // :68 N
        public const double Cell = 1.5;                       // :69 CELL
        public const double Street = 7.0;                     // :70 STREET
        public const double Pitch = 13.0;                     // :71 PITCH
        public const double GridTop = -14.0;                  // :72 GRID_TOP
        public const double GridBot = GridTop + Rows * Cell;  // :73 GRID_BOT (10)
        public const int MaxLanes = 8;                        // :76 MAX_LANES

        /// <summary>team_line_tower_wars.gd:276-277 _f: -1.0 for team 0, else 1.0.</summary>
        public static double F(int t) => t == 0 ? -1.0 : 1.0;

        /// <summary>team_line_tower_wars.gd:280-281 _lane_x: the world x of yard L's middle.</summary>
        public static double LaneX(int lane)
        {
            // L / MAX_LANES and L % MAX_LANES are int math; the rest is double.
            return F(lane / MaxLanes) * (Street + Pitch * (lane % MaxLanes + 0.5));
        }

        /// <summary>team_line_tower_wars.gd:284-285 _cell_xz: the world (x, z) of cell ci of yard L.</summary>
        public static Vector2 CellXz(int lane, int ci)
        {
            // GDScript computes in double and stores into the 32-bit Vector2: cast to float once.
            double x = LaneX(lane) + (ci % Cols - 3) * Cell;
            double z = GridTop + (ci / Cols + 0.5) * Cell;
            return new Vector2((float)x, (float)z);
        }

        /// <summary>team_line_tower_wars.gd:294-302 _lane_at: the yard under a world x (or -1).</summary>
        public static int LaneAt(double x)
        {
            // x = -0.0: -0.0 < 0.0 is false, so t = 1 (same as GDScript).
            int t = x < 0.0 ? 0 : 1;
            double ax = Math.Abs(x) - Street;
            if (ax < 0.0)
                return -1;
            int i = (int)(ax / Pitch);   // truncates toward zero; ax >= 0 here, so this is floor
            if (i >= MaxLanes)
                return -1;
            return t * MaxLanes + i;
        }

        /// <summary>team_line_tower_wars.gd:306-311 _ci_at: the grid cell of yard L under a world point (or -1).</summary>
        public static int CiAt(int lane, double x, double z)
        {
            // int(floor(v)): floor first, then truncate (points left of the grid floor to -1, not 0).
            int c = (int)Math.Floor((x - LaneX(lane)) / Cell + 3.5);
            int r = (int)Math.Floor((z - GridTop) / Cell);
            if (c < 0 || c >= Cols || r < 0 || r >= Rows)
                return -1;
            return r * Cols + c;
        }
    }
}
