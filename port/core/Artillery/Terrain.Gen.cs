using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>
    /// games/artillery/terrain.gd, second half (card L1-08b): generate(), the seeded island generator and its noise,
    /// stand spots and spawns. The grid itself is Terrain.Grid.cs.
    /// </summary>
    public sealed partial class Terrain
    {
        /// <summary>terrain.gd:257-264 generate: "island" from the seed (seed 0 or map "test" = the hand-built map).
        /// squads is clamped to 2..6.</summary>
        public void Generate(string map, long s, int nSquads)
        {
            MapId = map;
            SeedN = s;
            Squads = (int)GdMath.ClampI(nSquads, 2, 6);
            if (map == "test" || s == 0)
                GenTest();
            else
                GenIsland(s, Squads);
        }

        /// <summary>terrain.gd:268-269 island_width: 80 m for 2 squads, 100 m for 4, 120 m for 6.</summary>
        public static double IslandWidth(int n) => 60.0 + 10.0 * GdMath.ClampI(n, 2, 6);

        /// <summary>terrain.gd:274-328 gen_island: value-noise height profile, 2-3 islands cut by sea gaps, caves and
        /// rock pockets from 2D noise. Streams: Seeded(s, ["art_land"]) and Seeded(s, ["art_rock"]).
        /// The octave points, the heights and the 2D grids are PackedFloat32Arrays in GDScript: every value stored
        /// into them is rounded to float32.</summary>
        public void GenIsland(long s, int n)
        {
            double wm = IslandWidth(n);
            Setup((int)(wm * Inv), (int)(HeightM * Inv));
            var rng = new Seeded(s, new object[] { "art_land" });
            var oct = new List<(double O0, float[] Pts)>();
            double[] o0s = { 24.0, 9.0, 3.2 };
            double[] o1s = { 7.0, 2.8, 0.9 };
            for (int oi = 0; oi < 3; oi++)
            {
                double o0 = o0s[oi];
                double o1 = o1s[oi];
                int count = (int)(wm / o0) + 3;
                var pts = new float[count];
                for (int k = 0; k < count; k++)
                    pts[k] = (float)(rng.F(-1.0f, 1.0f) * o1);
                oct.Add((o0, pts));
            }
            double baseH = rng.F(18.0f, 23.0f);   // terrain.gd: `base`
            // islands: k gaps through the land, roughly evenly spaced
            int islands = (int)GdMath.ClampI(n / 2 + rng.I(0, 1), 2, 3);
            var gaps = new List<(double Gx, double Hw)>();
            for (int g = 0; g < islands - 1; g++)
            {
                double gx = wm * (g + 1) / islands + rng.F(-0.06f, 0.06f) * wm;
                gaps.Add((gx, rng.F(2.0f, 3.5f)));
            }
            var heights = new float[W];
            for (int i = 0; i < W; i++)
            {
                double x = (i + 0.5) * Cell;
                double hh = baseH;
                foreach (var o in oct)
                    hh += VNoise1(o.Pts, x / o.O0);
                foreach (var g in gaps)
                {
                    double dx = Math.Abs(x - g.Gx);
                    double hw = g.Hw;
                    if (dx < hw + 4.5)
                    {
                        double t = GdMath.Clamp((dx - hw) / 4.5, 0.0, 1.0);
                        hh = GdMath.Lerp(Sea0 - 4.0, hh, t * t * (3.0 - 2.0 * t));
                    }
                }
                double edge = Math.Min(x, wm - x);
                if (edge < 8.0)
                {
                    double t2 = GdMath.Clamp((edge - 2.0) / 6.0, 0.0, 1.0);
                    hh = GdMath.Lerp(Sea0 - 4.0, hh, t2 * t2 * (3.0 - 2.0 * t2));
                }
                heights[i] = (float)GdMath.Clamp(hh, 1.0, HeightM - 14.0);
            }
            // 2D noise: caves and rock
            var cave = Grid2(rng, wm, HeightM, 5.0);
            var rock = Grid2(new Seeded(s, new object[] { "art_rock" }), wm, HeightM, 7.0);
            for (int i = 0; i < W; i++)
            {
                double x = (i + 0.5) * Cell;
                double hh = heights[i];
                int jt = Math.Min(H, (int)Math.Ceiling((hh + 0.5) * Inv));
                for (int j = 0; j < jt; j++)
                {
                    double y = (j + 0.5) * Cell;
                    double depth = hh - y;
                    double v = GdMath.Clamp(128.0 + depth * 512.0, 0.0, 255.0);
                    if (depth > 2.5 && y > Sea0 + 1.0)
                    {
                        double cn = VNoise2(cave, x / 5.0, y / 5.0);
                        double wgt = GdMath.Clamp((depth - 2.5) / 1.5, 0.0, 1.0);
                        double cv = GdMath.Clamp(128.0 + (0.7 - cn) * 1400.0, 0.0, 255.0);   // (caves where the noise is high: ~20% of the deep ground)
                        v = Math.Min(v, GdMath.Lerp(255.0, cv, wgt));
                    }
                    int k = j * W + i;
                    D[k] = (byte)(int)v;
                    if (depth > 3.0 && VNoise2(rock, x / 7.0, y / 7.0) > 0.45)
                        M[k] = (byte)Rock;
                }
            }
        }

        /// <summary>A 2D value-noise grid (terrain.gd:401-407 returns {"w", "h", "v"}).</summary>
        public sealed class NoiseGrid
        {
            public int W;
            public int H;
            /// <summary>PackedFloat32Array in GDScript.</summary>
            public float[] V = new float[0];
        }

        /// <summary>terrain.gd:392-398 _vnoise1.</summary>
        static double VNoise1(float[] pts, double t)
        {
            int i = (int)Math.Floor(t);
            double f = t - i;
            f = f * f * (3.0 - 2.0 * f);
            double a = pts[(int)GdMath.ClampI(i, 0, pts.Length - 1)];
            double b = pts[(int)GdMath.ClampI(i + 1, 0, pts.Length - 1)];
            return GdMath.Lerp(a, b, f);
        }

        /// <summary>terrain.gd:401-407 _grid2: (int(wm / step) + 3) x (int(hm / step) + 3) draws of rng.f(0, 1).</summary>
        static NoiseGrid Grid2(Seeded rng, double wm, double hm, double step)
        {
            int gw = (int)(wm / step) + 3;
            int gh = (int)(hm / step) + 3;
            var v = new float[gw * gh];
            for (int k = 0; k < gw * gh; k++)
                v[k] = rng.F(0.0f, 1.0f);
            return new NoiseGrid { W = gw, H = gh, V = v };
        }

        /// <summary>terrain.gd:410-419 _vnoise2.</summary>
        static double VNoise2(NoiseGrid g, double x, double y)
        {
            int i = (int)GdMath.ClampI((long)Math.Floor(x), 0, g.W - 2);
            int j = (int)GdMath.ClampI((long)Math.Floor(y), 0, g.H - 2);
            double fx = GdMath.Clamp(x - i, 0.0, 1.0);
            double fy = GdMath.Clamp(y - j, 0.0, 1.0);
            fx = fx * fx * (3.0 - 2.0 * fx);
            fy = fy * fy * (3.0 - 2.0 * fy);
            float[] v = g.V;
            int gw = g.W;
            return GdMath.Lerp(GdMath.Lerp(v[j * gw + i], v[j * gw + i + 1], fx),
                GdMath.Lerp(v[(j + 1) * gw + i], v[(j + 1) * gw + i + 1], fx), fy);
        }

        /// <summary>terrain.gd:425-445 stand_spots: surfaces with ~1.8 m of air above, flat-ish, above sea + 2.
        /// Scans x from 2.0 in 0.75 steps, y from the top down in 0.25 steps.</summary>
        public List<Vector2> StandSpots(double sea = Sea0)
        {
            var outList = new List<Vector2>();
            double x = 2.0;
            while (x < WidthM() - 2.0)
            {
                double y = HeightMeters() - 1.0;
                bool wasAir = true;
                double airRun = 0.0;
                while (y > sea + 2.0)
                {
                    bool s = IsSolid(x, y);
                    if (s && wasAir && airRun >= 1.8)
                    {
                        double top = Refine(x, y, y + 0.25);
                        if (Flat(x, top) && Clear(x, top))
                            outList.Add(new Vector2((float)x, (float)top));
                    }
                    if (s)
                        airRun = 0.0;
                    else
                        airRun += 0.25;
                    wasAir = !s;
                    y -= 0.25;
                }
                x += 0.75;
            }
            return outList;
        }

        /// <summary>terrain.gd:459-463 _flat.</summary>
        bool Flat(double x, double y)
        {
            double[] dxs = { -0.5, 0.5 };
            foreach (double dx in dxs)
            {
                if (IsSolid(x + dx, y + 0.5) || !IsSolid(x + dx, y - 0.9))
                    return false;
            }
            return true;
        }

        /// <summary>terrain.gd:466-471 _clear.</summary>
        bool Clear(double x, double y)
        {
            double[] yys = { 0.4, 0.9, 1.4 };
            double[] xxs = { -0.25, 0.0, 0.25 };
            foreach (double yy in yys)
                foreach (double xx in xxs)
                    if (IsSolid(x + xx, y + yy))
                        return false;
            return true;
        }

        /// <summary>terrain.gd:476-507 spawns: spawn spots for n_squads x units, spread out (stream
        /// Seeded(s, ["art_spawns", n_squads, units])); returns one list of positions per squad.</summary>
        public List<List<Vector2>> Spawns(long s, int nSquads, int units)
        {
            var cands = StandSpots();
            var rng = new Seeded(s, new object[] { "art_spawns", nSquads, units });
            cands = rng.Shuffled(cands);
            int need = nSquads * units;
            var picked = new List<Vector2>();
            double gap = 9.0;
            while (picked.Count < need && gap > 1.0)
            {
                foreach (var c in cands)
                {
                    if (picked.Count >= need)
                        break;
                    bool ok = true;
                    foreach (var p in picked)
                    {
                        if (p.DistanceTo(c) < gap)
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (ok)
                        picked.Add(c);
                }
                gap *= 0.7;
            }
            while (picked.Count < need)   // (a broken map: stack them; the lab flags it)
                picked.Add(new Vector2((float)(WidthM() * 0.5), (float)(HeightMeters() - 4.0)));
            GdSort.Custom(picked, (a, b) => a.X < b.X);
            var order = new List<int>();
            for (int k = 0; k < need; k++)
                order.Add(k % nSquads);
            order = rng.Shuffled(order);
            var outList = new List<List<Vector2>>();
            for (int k = 0; k < nSquads; k++)
                outList.Add(new List<Vector2>());
            for (int k = 0; k < need; k++)
                outList[order[k]].Add(picked[k]);
            return outList;
        }
    }
}