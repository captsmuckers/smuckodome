using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>A walking pest's waypoint state (the keys team_line_tower_wars.gd _next_wp reads and writes).</summary>
    public sealed class TltwCreep
    {
        public bool Exit;          // "exit": past the last row, walking out
        public int L;              // "L": its yard
        public int Wc;             // "wc": the cell it walks to
        public double X;           // "x", "z": where it is
        public double Z;
        public double Wx;          // "wx", "wz": the waypoint
        public double Wz;
        public long Prog;          // "prog": steps left (the flow value of wc)
        public Vector2I Dir;       // "dir": the last step (Vector2i)
    }

    public static partial class TltwGrid
    {
        /// <summary>team_line_tower_wars.gd:863-883 _flow: steps from each cell to the patio (bottom row = 0), walking
        /// 4 ways round towers (-1 = no way). g: one byte per cell, 0 = open. extra: one more blocked cell (-1 = none).</summary>
        public static int[] Flow(byte[] g, int extra = -1)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:886-890 _entry_open: any top-row cell still reaches the patio.</summary>
        public static bool EntryOpen(int[] d)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1213-1259 _next_wp: pick the pest's next waypoint. d = dist[cr.L] (its yard's
        /// flow). rnd = the global random generator (GDScript randi()). Returns false once the pest is already exiting.</summary>
        public static bool NextWp(TltwCreep cr, int[] d, GodotGlobalRandom rnd)
        {
            throw new NotImplementedException();
        }
    }
}
