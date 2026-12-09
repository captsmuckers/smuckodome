using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.GrandmasNap
{
    /// <summary>
    /// games/grandmas_nap/procgen.gd, part B (card L1-19b): the walk-grid validator (grid :290-298, Sight :302-319,
    /// measure :323-386, _safe_route :433-478), generate() and bot_route(). Uses port/core/Procgen/Walk.cs
    /// (scripts/procgen/walk.gd, card L1-17).
    /// </summary>
    public static partial class GrandmasNapProcgen
    {
        /// <summary>procgen.gd:145-176 generate: seed 0 = the classic house; else rows, safe, then up to MAX_ATT cover
        /// attempts judged by measure(); all failing = the classic cover with fallback = true.</summary>
        public static GnLayout Generate(long s) => throw new NotImplementedException();

        /// <summary>procgen.gd:323-386 measure.</summary>
        public static GnMeasure Measure(IReadOnlyList<GnCover> cover, bool full = false) => throw new NotImplementedException();

        /// <summary>procgen.gd:482-489 bot_route: every 4th point of the walk path (and the last), (x, z).</summary>
        public static List<Vector2> BotRoute(IReadOnlyList<GnCover> cover) => throw new NotImplementedException();
    }
}
