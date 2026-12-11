using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:1414-1438 _auras: per tower key, Vector2(damage x, cooldown x) from workbench / lifeguard towers.</summary>
        public static void Auras(TltwMatch m)
        {
            m.AuraDirty = false;
            m.Aura.Clear();
            var src = new List<(int L, Vector2 Pos, double Rng, double Aura, double Haste, int Key)>();
            foreach (var kv in m.Towers)
            {
                int key = kv.Key;
                TltwTower tw = kv.Value;
                if (tw.K < 4 || IsBusy(tw))
                    continue;
                var u = Ts(tw.K, tw.Lvl);
                double aura = TltwTables.Num(u.Get("aura", 0.0));
                double haste = TltwTables.Num(u.Get("haste", 0.0));
                if (aura > 0.0 || haste > 0.0)
                    src.Add((tw.L, tw.Pos, TltwTables.Num(u["rng"]), aura, haste, key));
            }
            if (src.Count == 0)
                return;
            foreach (var kv in m.Towers)
            {
                int key = kv.Key;
                TltwTower tw = kv.Value;
                double a = 0.0;
                double h = 0.0;
                foreach (var e in src)
                {
                    // Godot's Vector2 distance is 32-bit: widen the float result, compare in double.
                    if (e.L == tw.L && e.Key != key && tw.Pos.DistanceTo(e.Pos) <= e.Rng + 0.01)
                    {
                        a = Math.Max(a, e.Aura);
                        h = Math.Max(h, e.Haste);
                    }
                }
                if (a > 0.0 || h > 0.0)
                    m.Aura[key] = new Vector2((float)(1.0 + a), (float)(1.0 / (1.0 + h)));
            }
        }

        /// <summary>team_line_tower_wars.gd:1560-1589 _bounce: a trampoline throws a walking pest back up its yard.</summary>
        public static void Bounce(TltwMatch m, TltwCreep cr, int back)
        {
            int L = cr.L;
            int[] d = m.Dist[L];
            int ci = TltwGrid.CiAt(L, cr.X, cr.Z);
            if (ci < 0 || d[ci] < 0)
                return;
            Vector2I[] dvs = { new Vector2I(0, -1), new Vector2I(1, 0), new Vector2I(-1, 0), new Vector2I(0, 1) };
            for (int k = 0; k < back; k++)
            {
                int c = ci % TltwGrid.Cols;
                int r = ci / TltwGrid.Cols;
                int nxt = -1;
                foreach (Vector2I dv in dvs)
                {
                    int nc = c + dv.X;
                    int nr = r + dv.Y;
                    if (nc < 0 || nc >= TltwGrid.Cols || nr < 0 || nr >= TltwGrid.Rows)
                        continue;
                    int ni = nr * TltwGrid.Cols + nc;
                    if (d[ni] == d[ci] + 1)
                    {
                        nxt = ni;
                        break;
                    }
                }
                if (nxt < 0)
                    break;
                ci = nxt;
            }
            var w = TltwGrid.CellXz(L, ci);
            cr.B = new TltwBounce { T = 0.0, Fx = cr.X, Fz = cr.Z };
            cr.Wc = ci;
            cr.Wx = w.X;
            cr.Wz = w.Y;
            cr.Exit = false;
            cr.Prog = d[ci];
        }
    }
}