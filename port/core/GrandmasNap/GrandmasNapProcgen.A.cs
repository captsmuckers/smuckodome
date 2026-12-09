using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.GrandmasNap
{
    /// <summary>
    /// games/grandmas_nap/procgen.gd, part A (card L1-19a): the constants (procgen.gd:35-121), the walls, the hallway
    /// path, the cover generator and the pure helpers. Part B (GrandmasNapProcgen.B.cs, card L1-19b) has the walk-grid
    /// validator and generate(). The GDScript generate/gen_cover/measure are instance methods that use no instance
    /// state: here everything is static.
    /// </summary>
    public static partial class GrandmasNapProcgen
    {
        // L1-19a: port the constants of procgen.gd:35-121 here as public const / static readonly fields
        // (MaxAtt, Cell, BodyR, SightRange, Seats, ExpoW, PocketR, PocketCells, Band, BandP, PocketsMin, ExpoMin, ExpoMax,
        // SeenMin, SeenMax, PathCols, PathMinSteps, PathMaxRun, House, RoomZ, RoomX, SideDoor, WideDoor, HallGaps,
        // ArchPosts, Room, Grid, Fixed, Fort, FortC, JarFront, CoverRooms, DoorW, DoorE, Arch, Links, Kinds, Tall,
        // Classic, ClassicRows, ClassicSafe). Part B uses them.

        /// <summary>procgen.gd:126-140 wall_rects: the house's walls as Rect2 (x, z), in the GDScript order.</summary>
        public static List<Rect2> WallRects() => throw new NotImplementedException();

        /// <summary>procgen.gd:180-189 gen_rows: the hallway's silent path (Seeded(s, ["gn_path", att]), up to 60 tries,
        /// else a copy of CLASSIC_ROWS).</summary>
        public static List<int> GenRows(long s) => throw new NotImplementedException();

        /// <summary>procgen.gd:192-209 rows_ok.</summary>
        public static bool RowsOk(IReadOnlyList<int> rows) => throw new NotImplementedException();

        /// <summary>procgen.gd:214-257 gen_cover (with room_def :266-270 and _fits :273-286): each cover room's pieces;
        /// an EMPTY list if one does not fit.</summary>
        public static List<GnCover> GenCover(long s, int att) => throw new NotImplementedException();

        /// <summary>procgen.gd:260-263 foot: a piece's footprint (x, z) after its quarter turn.</summary>
        public static Rect2 Foot(GnCover c) => throw new NotImplementedException();

        /// <summary>procgen.gd:389-408 judge: "" if the numbers are fine, else the reason.</summary>
        public static string Judge(GnMeasure m) => throw new NotImplementedException();

        /// <summary>procgen.gd:412-429 seg_hits_rect: does segment a-b cross rect r (slab test).</summary>
        public static bool SegHitsRect(Vector2 a, Vector2 b, Rect2 r) => throw new NotImplementedException();
    }
}
