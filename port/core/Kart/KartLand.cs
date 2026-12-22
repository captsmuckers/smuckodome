using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>A heightmap the road lies in (port-only: Pirate Cove, Frostbite Pass; the park has its own, older one, the same shape):
    /// the road's height is planned round the lap, rounded off, and pressed into the land; the land between follows the road's heights, the
    /// nearer the more; then the track shapes it (the sea, a cliff). One height per spot: no road over road.</summary>
    public sealed class KartLand
    {
        /// <summary>The heightmap: metres between points, where the first one is, how many, the heights (x fastest).</summary>
        public double Cell = 3.0;
        public Vector2 Origin;
        public int NX, NZ;
        public float[] H = new float[0];
        /// <summary>Road height every 2 m along the lap.</summary>
        public List<double> ProfTab = new List<double>();
        /// <summary>Flat to this far past a lane's edge; back to the land by that far.</summary>
        public double Shelf = 3.2, Blend = 12.0;
        /// <summary>How softly the heights of two lanes as near as each other run together (m).</summary>
        public double Soft = 1.0;
        /// <summary>The planned heights (m round, m up), straight between, are rounded off over this many metres either way.</summary>
        public int Round = 14;

        List<Vector2> _wp = new List<Vector2>();
        List<double> _cum = new List<double>();
        readonly List<(Vector2 A, Vector2 B, double Ya, double Yb, double Hw, int Road)> _lanes = new List<(Vector2, Vector2, double, double, double, int)>();

        /// <summary>Plan the road: knots from 0 to past the lap's end, plus what add gives at each lap distance (bumps, 0 = none).</summary>
        public void Plan(List<Vector2> wp, double w, (double S, double Y)[] knots, Func<double, double>? add = null)
        {
            _wp = wp;
            _cum = new List<double> { 0.0 };
            for (int i = 0; i < wp.Count; i++)
                _cum.Add(_cum[i] + wp[i].DistanceTo(wp[(i + 1) % wp.Count]));
            double lap = _cum[wp.Count];
            ProfTab = new List<double>();
            for (int n = 0; n * 2.0 < lap; n++)
            {
                double acc = 0.0, ws = 0.0;
                for (int k = -Round; k <= Round; k++)
                {
                    double g = 1.0 - Math.Abs(k) / (Round + 1.0), x = GdMath.FPosMod(n * 2.0 + k, lap);
                    int i = 0;
                    while (knots[i + 1].S <= x)
                        i++;
                    acc += g * GdMath.Lerp(knots[i].Y, knots[i + 1].Y, (x - knots[i].S) / (knots[i + 1].S - knots[i].S));
                    ws += g;
                }
                ProfTab.Add(acc / ws + (add == null ? 0.0 : add(n * 2.0)));
            }
            _lanes.Clear();
            for (int i = 0; i < wp.Count; i++)
                _lanes.Add((wp[i], wp[(i + 1) % wp.Count], _cum[i], _cum[i + 1], w * 0.5, i));
        }

        /// <summary>The road's planned height s metres along the lap.</summary>
        public double ProfAt(double s)
        {
            int n = ProfTab.Count;
            double f = GdMath.FPosMod(s, _cum[_wp.Count]) / 2.0;
            int j = (int)Math.Floor(f);
            return GdMath.Lerp(ProfTab[j % n], ProfTab[(j + 1) % n], j == n - 1 ? (f - j) * 2.0 / (_cum[_wp.Count] - j * 2.0) : f - j);
        }

        /// <summary>The road's planned height where it's nearest p.</summary>
        public double RoadY(Vector2 p)
        {
            double bd = 1e9, s = 0.0;
            for (int i = 0; i < _wp.Count; i++)
            {
                var r = KartTrack.Seg(p, _wp[i], _wp[(i + 1) % _wp.Count]);
                if (r.D < bd)
                {
                    bd = r.D;
                    s = GdMath.Lerp(_cum[i], _cum[i + 1], r.T);
                }
            }
            return ProfAt(s);
        }

        /// <summary>A lane w m wide pressed in along pts, its height going evenly from ya to yb.</summary>
        public void Lane(double w, double ya, double yb, params Vector2[] pts)
        {
            double len = 0.0, s = 0.0;
            for (int i = 0; i < pts.Length - 1; i++)
                len += pts[i].DistanceTo(pts[i + 1]);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                double e = s + pts[i].DistanceTo(pts[i + 1]);
                _lanes.Add((pts[i], pts[i + 1], GdMath.Lerp(ya, yb, s / len), GdMath.Lerp(ya, yb, e / len), w * 0.5, -1));
                s = e;
            }
        }

        /// <summary>Make the heights. shape(p, land, edge): the land's height at p, edge metres past the nearest lane's edge, as the track wants
        /// it (it must leave it alone up to <see cref="Shelf"/>); null = as it is.</summary>
        public void Make(Vector2 origin, int nx, int nz, Func<Vector2, double, double, double>? shape = null)
        {
            Origin = origin;
            NX = nx;
            NZ = nz;
            double lap = _cum[_wp.Count];
            var near = new List<(double X, double Z, double Y)>();
            int seg = 0;
            for (double s = 0.0; s < lap; s += 6.0)
            {
                while (_cum[seg + 1] <= s)
                    seg++;
                var p = _wp[seg].Lerp(_wp[(seg + 1) % _wp.Count], (s - _cum[seg]) / (_cum[seg + 1] - _cum[seg]));
                near.Add((p.X, p.Y, ProfAt(s)));
            }
            H = new float[nx * nz];
            double[] es = new double[_lanes.Count], ts = new double[_lanes.Count];
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    var p = new Vector2((float)(origin.X + ix * Cell), (float)(origin.Y + iz * Cell));
                    double a = 0.0, b = 0.0;
                    foreach (var (x, z, h) in near)
                    {
                        double q = (p.X - x) * (p.X - x) + (p.Y - z) * (p.Y - z) + 60.0, w = 1.0 / (q * Math.Sqrt(q));
                        a += w * h;
                        b += w;
                    }
                    // the lane it's nearest; on the inside of a bend, and where a shortcut leaves, two are as near: a blend of them, not a step
                    double y = a / b, best = 1e9, acc = 0.0, ws = 0.0;
                    for (int k = 0; k < _lanes.Count; k++)
                    {
                        var r = KartTrack.Seg(p, _lanes[k].A, _lanes[k].B);
                        es[k] = r.D - _lanes[k].Hw;
                        ts[k] = r.T;
                        best = Math.Min(best, es[k]);
                    }
                    for (int k = 0; k < _lanes.Count; k++)
                    {
                        if (es[k] > best + 6.0)
                            continue;
                        var l = _lanes[k];
                        double w = Math.Exp((best - es[k]) / Soft);
                        acc += w * (l.Road >= 0 ? ProfAt(GdMath.Lerp(l.Ya, l.Yb, ts[k])) : GdMath.Lerp(l.Ya, l.Yb, ts[k]));
                        ws += w;
                    }
                    double want = acc / ws;
                    y = GdMath.Lerp(want, y, GdMath.SmoothStep(Shelf, Blend, best));
                    H[iz * nx + ix] = (float)(shape == null ? y : shape(p, y, best));
                }
        }

        /// <summary>The land's height at p: bilinear, and the edge's height beyond the edge.</summary>
        public double At(Vector2 p)
        {
            double fx = ((double)p.X - Origin.X) / Cell, fz = ((double)p.Y - Origin.Y) / Cell;
            int ix = Math.Clamp((int)Math.Floor(fx), 0, NX - 2), iz = Math.Clamp((int)Math.Floor(fz), 0, NZ - 2);
            double tx = GdMath.Clamp(fx - ix, 0.0, 1.0), tz = GdMath.Clamp(fz - iz, 0.0, 1.0);
            int k = iz * NX + ix;
            return GdMath.Lerp(GdMath.Lerp(H[k], H[k + 1], tx), GdMath.Lerp(H[k + NX], H[k + NX + 1], tx), tz);
        }
    }
}
