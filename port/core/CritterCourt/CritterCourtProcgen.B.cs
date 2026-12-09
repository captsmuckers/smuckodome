using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.CritterCourt
{
    /// <summary>
    /// games/critter_court/procgen.gd, part B (card L1-20b): generate() and the validator (_q :260-261, walk_of
    /// :265-277, check :281-343, sight_of :347-358, _lane_open :363-403, _lane_push :407-412). Uses
    /// port/core/Procgen/Walk.cs (scripts/procgen/walk.gd, card L1-17).
    /// </summary>
    public static partial class CritterCourtProcgen
    {
        /// <summary>procgen.gd:155-173 generate: a set for (seed, round, court size); s &lt;= 0 = classic, tries 0.</summary>
        public static CcCover Generate(long s, int roundN, int sizeI) => throw new NotImplementedException();

        /// <summary>procgen.gd:281-343 check: "" or why not (exact GDScript text, e.g. "spawn blocked (team 0, 3 players,
        /// at (-4.95, -5.5))"; str(Vector2) = GdFormat.Str). When it returns "", sight is sight_of (:347-358);
        /// otherwise sight = -1.0 (GDScript only writes out["sight"] on success).</summary>
        public static string Check(IReadOnlyList<CcItem> items, int sizeI, out double sight) => throw new NotImplementedException();
    }
}
