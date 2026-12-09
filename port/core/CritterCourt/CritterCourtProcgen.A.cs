using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.CritterCourt
{
    /// <summary>
    /// games/critter_court/procgen.gd, part A (card L1-20a): constants (procgen.gd:28-61), court geometry, footprints,
    /// the Pen fence, mirroring and RED's half generator. Part B (CritterCourtProcgen.B.cs, card L1-20b): the walk
    /// validator check() and generate().
    /// </summary>
    public static partial class CritterCourtProcgen
    {
        // L1-20a: port the constants of procgen.gd:28-61 here as public const / static readonly fields
        // (Sizes, EdgeZ, GoldX, Pen, MudR, Body, Cell, NetGap, EdgeGap, PieceGap, GoldGap, Jitter, Tries, PlaceTries,
        // Counts, TeamMax, YawJit, Kinds (only "size" is needed: Vector3), KindList, KindW). Part B uses them.

        /// <summary>procgen.gd:64-65 side: -1.0 for team 0, else 1.0.</summary>
        public static double Side(int t) => throw new NotImplementedException();

        /// <summary>procgen.gd:68-76 geom.</summary>
        public static CcGeom Geom(int sizeI) => throw new NotImplementedException();

        /// <summary>procgen.gd:79-85 spawns: spawn centres (x, z) of team t with n players.</summary>
        public static List<Vector2> Spawns(CcGeom g, int t, int n) => throw new NotImplementedException();

        /// <summary>procgen.gd:89-95 golds: golden rockets (x, z) of team t.</summary>
        public static List<Vector2> Golds(CcGeom g, int t) => throw new NotImplementedException();

        /// <summary>procgen.gd:99-101 landing: the three comeback / sprinkler points (x, z).</summary>
        public static List<Vector2> Landing(CcGeom g, int t) => throw new NotImplementedException();

        /// <summary>procgen.gd:105-111 classic: the seed-0 set.</summary>
        public static List<CcItem> Classic(CcGeom g) => throw new NotImplementedException();

        /// <summary>procgen.gd:115-119 rect_of: the item's footprint AABB (x, z).</summary>
        public static Rect2 RectOf(CcItem it) => throw new NotImplementedException();

        /// <summary>procgen.gd:137-152 fence_boxes (uses Seeded.mirror_x / yaw_mirror_x, seeded.gd:142-178).</summary>
        public static List<CcBox> FenceBoxes() => throw new NotImplementedException();

        /// <summary>procgen.gd:176-181 mirrored: RED's half (copied) + its mirror, in that order.</summary>
        public static List<CcItem> Mirrored(IReadOnlyList<CcItem> half) => throw new NotImplementedException();

        /// <summary>procgen.gd:185-247 _half (with _gap :123-126, _pt_gap :129-132, _box_rect :250-255): RED's pieces
        /// drawn from r; an EMPTY list if they don't fit.</summary>
        public static List<CcItem> Half(Seeded r, CcGeom g) => throw new NotImplementedException();
    }
}
