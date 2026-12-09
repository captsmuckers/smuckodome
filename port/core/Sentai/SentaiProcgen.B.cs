using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Sentai
{
    /// <summary>
    /// games/sentai/procgen.gd, part B (card L1-21b): generate(), the validator check() and its walk check
    /// (unreachable :302-328, walk_grid :332-340). Uses port/core/Procgen/Walk.cs (scripts/procgen/walk.gd, card L1-17).
    /// </summary>
    public static partial class SentaiProcgen
    {
        /// <summary>procgen.gd:60-77 generate: s &lt;= 0 = Classic() itself; else up to ATTEMPTS Gen + Check; all failing =
        /// a deep copy of the classic city with seed, attempt = ATTEMPTS, fallback = true, fails (hash NOT recomputed).</summary>
        public static SentaiLayout Generate(long s) => throw new NotImplementedException();

        /// <summary>procgen.gd:252-298 check: [] = fine, else the reasons in order ("alley", "spacing", "total", "hits",
        /// "near", "spawn", "reach").</summary>
        public static List<string> Check(SentaiLayout L) => throw new NotImplementedException();

        /// <summary>procgen.gd:302-328 unreachable: labels of the points the plaza can't walk to (exact GDScript text,
        /// e.g. "street x-30 z5", "building 12 face (1.0, 0.0)").</summary>
        public static List<string> Unreachable(SentaiLayout L) => throw new NotImplementedException();
    }
}
