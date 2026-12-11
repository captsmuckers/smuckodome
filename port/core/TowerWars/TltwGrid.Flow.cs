using System;
using System.Collections.Generic;
using System.Numerics;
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
        // batch 3 (P4-TW-16 / 17): the rest of the pest dictionary (team_line_tower_wars.gd:1193-1196 _spawn_creep)
        public int Id;
        public int K;              // its CREEPS kind
        public int St;             // who sent it: team 0 / 1, 2 = a neighborhood wave
        public double Y;
        public double Hp;
        public double Mx;
        public double Spd;
        public bool Air;
        public bool Boss;          // boss or heavy
        public double Armor;
        public double SlowT;
        public double SlowF;
        public TltwBounce? B;      // "b": mid-bounce (null = walking)
        public long From;          // the sender's pid (0 = nobody)
        public double Dot;
        public double DotT;
        public long DotBy;
        public double Amp;
        public double AmpT;
        public double StunT;
        public double StunImm;
    }

    /// <summary>A pest in the air after a trampoline (cr.b = {"t", "fx", "fz"}).</summary>
    public sealed class TltwBounce
    {
        public double T;
        public double Fx;
        public double Fz;
    }

    public static partial class TltwGrid
    {
        /// <summary>team_line_tower_wars.gd:863-883 _flow: steps from each cell to the patio (bottom row = 0), walking
        /// 4 ways round towers (-1 = no way). g: one byte per cell, 0 = open. extra: one more blocked cell (-1 = none).</summary>
        public static int[] Flow(byte[] g, int extra = -1)
        {
            var d = new int[N];
            for (int i = 0; i < N; i++)
                d[i] = -1;
            var q = new List<int>();
            for (int c = 0; c < Cols; c++)
            {
                int ci = (Rows - 1) * Cols + c;
                if (g[ci] == 0 && ci != extra)
                {
                    d[ci] = 0;
                    q.Add(ci);
                }
            }
            int h = 0;
            while (h < q.Count)
            {
                int ci = q[h];
                h += 1;
                int c = ci % Cols;
                int r = ci / Cols;
                // the neighbour order matters: up, down, left, right; a missing neighbour is -1 and skipped
                int nb = r > 0 ? ci - Cols : -1;
                if (nb >= 0 && d[nb] < 0 && g[nb] == 0 && nb != extra)
                {
                    d[nb] = d[ci] + 1;
                    q.Add(nb);
                }
                nb = r < Rows - 1 ? ci + Cols : -1;
                if (nb >= 0 && d[nb] < 0 && g[nb] == 0 && nb != extra)
                {
                    d[nb] = d[ci] + 1;
                    q.Add(nb);
                }
                nb = c > 0 ? ci - 1 : -1;
                if (nb >= 0 && d[nb] < 0 && g[nb] == 0 && nb != extra)
                {
                    d[nb] = d[ci] + 1;
                    q.Add(nb);
                }
                nb = c < Cols - 1 ? ci + 1 : -1;
                if (nb >= 0 && d[nb] < 0 && g[nb] == 0 && nb != extra)
                {
                    d[nb] = d[ci] + 1;
                    q.Add(nb);
                }
            }
            return d;
        }

        /// <summary>team_line_tower_wars.gd:886-890 _entry_open: any top-row cell still reaches the patio.</summary>
        public static bool EntryOpen(int[] d)
        {
            for (int c = 0; c < Cols; c++)
            {
                if (d[c] >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>team_line_tower_wars.gd:1213-1259 _next_wp: pick the pest's next waypoint. d = dist[cr.L] (its yard's
        /// flow). rnd = the global random generator (GDScript randi()). Returns false once the pest is already exiting.</summary>
        public static bool NextWp(TltwCreep cr, int[] d, GodotGlobalRandom rnd)
        {
            if (cr.Exit)
                return false;
            int ci = cr.Wc;
            int r = ci / Cols;
            int c = ci % Cols;
            if (r == Rows - 1)
            {
                cr.Exit = true;
                cr.Wx = cr.X;
                cr.Wz = GridBot + 0.6;
                cr.Prog = 0;
                return true;
            }
            int here = d[ci];
            int best = -1;
            int bestV = 1 << 30;
            var opts = new List<(int Cell, Vector2I Dir)>();
            Vector2I[] dvs = { new Vector2I(0, 1), new Vector2I(1, 0), new Vector2I(-1, 0), new Vector2I(0, -1) };
            foreach (Vector2I dv in dvs)
            {
                int nc = c + dv.X;
                int nr = r + dv.Y;
                if (nc < 0 || nc >= Cols || nr < 0 || nr >= Rows)
                    continue;
                int ni = nr * Cols + nc;
                int v = d[ni];
                if (v < 0)
                    continue;
                if (here >= 0 && v == here - 1)
                    opts.Add((ni, dv));
                else if (here < 0 && v < bestV)
                {
                    bestV = v;
                    best = ni;
                }
            }
            if (opts.Count > 0)
            {
                var pick = opts[(int)(rnd.Randi() % (uint)opts.Count)];
                foreach (var o in opts)
                {
                    if (o.Dir == cr.Dir)
                        pick = o;     // keep going straight when that's just as short
                }
                best = pick.Cell;
                cr.Dir = pick.Dir;
            }
            if (best < 0)
                return true;   // boxed in somehow (shouldn't happen): wait for a path
            cr.Wc = best;
            cr.Prog = d[best];
            Vector2 w = CellXz(cr.L, best);
            cr.Wx = w.X;
            cr.Wz = w.Y;
            return true;
        }
    }
}
