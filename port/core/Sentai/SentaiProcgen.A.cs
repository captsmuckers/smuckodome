using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Sentai
{
    /// <summary>
    /// games/sentai/procgen.gd, part A (card L1-21a): constants (procgen.gd:22-50), the classic city (RandomNumberGenerator
    /// seed 7041), the generator _gen, _finish (totals + layout_hash) and the helpers. Part B (SentaiProcgen.B.cs,
    /// card L1-21b): generate(), check(), unreachable() (walk grid).
    /// </summary>
    public static partial class SentaiProcgen
    {
        // L1-21a: port the constants of procgen.gd:22-50 here as public const / static readonly fields
        // (Block, Alley, WalkHalf, KaijuSpawn, Streets, Tints, TowerH, TowerTint, ClassicRng, ClassicSpread, GenSpread,
        // Attempts, BodyR, Cell, Grid, TotalTol, NearR, NearCap, Spacing, SpawnClear, Types, TypeW, MaxLots, Trim,
        // HitsTol, BigHp). Part B uses them.

        /// <summary>procgen.gd:81-117 classic: the classic city, draw for draw (GodotRng seed 7041), built once and
        /// cached (procgen.gd:52 _classic): every call returns the same object.</summary>
        public static SentaiLayout Classic() => throw new NotImplementedException();

        /// <summary>procgen.gd:121-217 _gen: the city for seed s, attempt a (before check()).</summary>
        public static SentaiLayout Gen(long s, int a) => throw new NotImplementedException();

        /// <summary>procgen.gd:221-237 _finish: total, near, hits and hash (Seeded.LayoutHash of the key array).</summary>
        public static void Finish(SentaiLayout L) => throw new NotImplementedException();

        /// <summary>procgen.gd:346-350 spawn_spots.</summary>
        public static List<Vector3> SpawnSpots(SentaiLayout L) => throw new NotImplementedException();

        /// <summary>procgen.gd:354-356 spawn_at (Seeded.rotate_n, seeded.gd:188-210).</summary>
        public static Vector3 SpawnAt(SentaiLayout L, int k, int n) => throw new NotImplementedException();

        /// <summary>procgen.gd:361-362 bhp.</summary>
        public static int Bhp(double h) => throw new NotImplementedException();

        /// <summary>procgen.gd:365-366 value.</summary>
        public static double Value(Vector3 s) => throw new NotImplementedException();

        /// <summary>procgen.gd:369-370 block_of.</summary>
        public static Vector2I BlockOf(Vector3 p) => throw new NotImplementedException();

        /// <summary>procgen.gd:373-374 block_center.</summary>
        public static Vector3 BlockCenter(Vector2I b) => throw new NotImplementedException();

        /// <summary>procgen.gd:377-378 cheb.</summary>
        public static int Cheb(Vector2I a, Vector2I b) => throw new NotImplementedException();

        /// <summary>procgen.gd:382-385 fdist.</summary>
        public static double Fdist(Vector3 at, Vector3 s, Vector3 p) => throw new NotImplementedException();

        /// <summary>procgen.gd:389-392 gap.</summary>
        public static double Gap(Vector3 a, Vector3 sa, Vector3 b, Vector3 sb) => throw new NotImplementedException();
    }
}
