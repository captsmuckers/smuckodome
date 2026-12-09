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
            throw new System.NotImplementedException();
        }

        /// <summary>terrain.gd:268-269 island_width: 80 m for 2 squads, 100 m for 4, 120 m for 6.</summary>
        public static double IslandWidth(int n) => throw new System.NotImplementedException();

        /// <summary>terrain.gd:274-328 gen_island: value-noise height profile, 2-3 islands cut by sea gaps, caves and
        /// rock pockets from 2D noise. Streams: Seeded(s, ["art_land"]) and Seeded(s, ["art_rock"]).
        /// The octave points, the heights and the 2D grids are PackedFloat32Arrays in GDScript: every value stored
        /// into them is rounded to float32.</summary>
        public void GenIsland(long s, int n)
        {
            throw new System.NotImplementedException();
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
            throw new System.NotImplementedException();
        }

        /// <summary>terrain.gd:401-407 _grid2: (int(wm / step) + 3) x (int(hm / step) + 3) draws of rng.f(0, 1).</summary>
        static NoiseGrid Grid2(Seeded rng, double wm, double hm, double step)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>terrain.gd:410-419 _vnoise2.</summary>
        static double VNoise2(NoiseGrid g, double x, double y)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>terrain.gd:425-445 stand_spots: surfaces with ~1.8 m of air above, flat-ish, above sea + 2.
        /// Scans x from 2.0 in 0.75 steps, y from the top down in 0.25 steps.</summary>
        public List<Vector2> StandSpots(double sea = Sea0)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>terrain.gd:459-463 _flat.</summary>
        bool Flat(double x, double y)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>terrain.gd:466-471 _clear.</summary>
        bool Clear(double x, double y)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>terrain.gd:476-507 spawns: spawn spots for n_squads x units, spread out (stream
        /// Seeded(s, ["art_spawns", n_squads, units])); returns one list of positions per squad.</summary>
        public List<List<Vector2>> Spawns(long s, int nSquads, int units)
        {
            throw new System.NotImplementedException();
        }
    }
}
