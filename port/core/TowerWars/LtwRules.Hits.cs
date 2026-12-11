using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1343-1366 _on_hit: the race specials a hit leaves on a pest (chill, dot, amp, stun).
        /// s = the gadget's Stat(); creeps = the server's live pests (id -> pest); li = the shooter's yard. The
        /// `Net.lab == "ltw_races"` counting branch (:1348-1351) is lab-only: leave it out.</summary>
        public static void OnHit(LtwPest d, GdDict<string, object?> s, double mul, int li, GdDict<int, LtwPest> creeps)
        {
            if (!creeps.Has(d.Id))
                return;
            var cd = LtwTables.Creeps[d.K];
            bool heavy = cd.Heavy;
            double chill = LtwTables.Num(s.Get("chill", 0.0));
            if (chill > 0.0)
            {
                d.Slow = Math.Max(d.SlowT > 0.0 ? d.Slow : 0.0, chill * (heavy ? 0.5 : 1.0));
                d.SlowT = 1.5;
            }
            double dot = LtwTables.Num(s.Get("dot", 0.0));
            if (dot > 0.0)
            {
                double dps = dot * mul;   // (poison / burns ignore armour types)
                if (d.DotT <= 0.0 || dps >= d.Dot)
                {
                    d.Dot = dps;
                    d.DotBy = li;
                }
                d.DotT = Races.DotT;
            }
            double amp = LtwTables.Num(s.Get("amp", 0.0));
            if (amp > 0.0)
            {
                d.Amp = Math.Max(amp, d.AmpT > 0.0 ? d.Amp : 0.0);
                d.AmpT = Races.AmpT;
            }
            double stun = LtwTables.Num(s.Get("stun", 0.0));
            if (stun > 0.0 && !cd.Boss && d.StunImm <= 0.0)
            {
                d.StunT = Math.Max(d.StunT, stun * (heavy ? 0.5 : 1.0));
                d.StunImm = d.StunT + Races.StunImmune;   // the NEW StunT, as the GDScript re-reads it
            }
        }

        /// <summary>line_tower_wars.gd:1503-1529 _bounce: throw a pest n cells back up the path (trampolines).</summary>
        public static void Bounce(LtwPest d, LtwLane l, int n)
        {
            int c = LtwGrid.CellAt(d.X, d.Z);
            if (c < 0)
                return;
            for (int s = 0; s < n; s++)
            {
                int cx = c % LtwGrid.Cols;
                int cy = c / LtwGrid.Cols;
                int best = -1;
                double bd = l.Dist[c];
                for (int dy = -1; dy <= 1; dy++)        // dy OUTSIDE, dx inside, like the GDScript loops
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                            continue;
                        int nx = cx + dx;
                        int ny = cy + dy;
                        if (nx < 0 || nx >= LtwGrid.Cols || ny < 0 || ny >= LtwGrid.Rows)
                            continue;
                        int nc = ny * LtwGrid.Cols + nx;
                        if (l.Kinds[nc] == 0 && !float.IsPositiveInfinity(l.Dist[nc]) && l.Dist[nc] > bd)
                        {
                            bd = l.Dist[nc];
                            best = nc;
                        }
                    }
                }
                if (best < 0)
                    break;
                c = best;
            }
            Vector2 cc = LtwGrid.CellCenter(c);
            d.X = cc.X;
            d.Z = cc.Y;
            d.Hop = 0.6;
            d.Imm = LtwTables.BounceImmune;   // (two trampolines can't juggle a pest forever)
        }
    }
}