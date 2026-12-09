using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.PropHunt
{
    /// <summary>
    /// games/prop_hunt/procgen.gd ("Just a Lamp": a fresh house every round). Part A (this file): the constants and
    /// tables (:44-151), the state (:153-163), _init, room_of/region_of, _make_clusters, the plan functions (:261-413),
    /// is_home/_index_homes (:723-739), obb_overlap (:777-795) and count_spots (:800-810).
    /// Part B (PropHuntProcgen.Generate.cs): generate, _try, _relocate, _fits, validate, reachable, grid.
    /// Every GDScript Vector2 is a System.Numerics.Vector2 (32-bit float); GDScript float is double.
    /// </summary>
    public sealed partial class PropHuntProcgen
    {
        // procgen.gd:44 enum (kind ids; rows hold them as ints)
        public const int Chair = 0, Lamp = 1, Toilet = 2, Bin = 3, Plant = 4, Box = 5, Fridge = 6, Stove = 7, Washer = 8, Tv = 9,
            Speaker = 10, Barrel = 11, Bucket = 12, Cone = 13, Tire = 14, Gnome = 15, Grill = 16, Lounger = 17, Microwave = 18;
        public const int NKinds = 19;            // :45

        public const int MaxAtt = 16;            // :47
        public const double Link = 1.4;          // :48 m: same-kind pieces this close are one cluster
        public const double WallD = 1.0;         // :49 m: every member this close to one wall line: a wall cluster
        public const double SwapP = 0.5;         // :50
        public const double SlideMax = 3.0;      // :51
        public const int SlideTries = 8;         // :52
        public const double Jitter = 0.6;        // :53
        public const double YawJit = 15.0;       // :54
        public const double YawJitTop = 5.0;     // :55
        public const double YawJitWall = 6.0;    // :56 (against a wall: a big turn pokes a corner into it)
        public const double CountVar = 0.15;     // :57
        public const double TotalVar = 0.12;     // :58
        public const int MinCopies = 2;          // :59
        public const double Gap = 0.03;          // :60 m: two footprints may touch / overlap this much
        public const double WallGap = 0.08;      // :61 m: the same against a wall
        public const double HomeEps = 0.02;      // :64
        public const double RelocP = 0.35;       // :65
        public const double MoveRoomP = 0.3;     // :66
        public const int RelocTries = 24;        // :67
        public const double GroupP = 0.8;        // :68
        public const double DoorP = 0.6;         // :69
        public const double SpotR = 3.5;         // :70
        public const double SpotsMin = 0.7;      // :71
        public const double ReachR = 1.6;        // :72

        /// <summary>:75 FAMILIES.</summary>
        public static readonly int[][] Families = { new[] { Lamp, Plant, Speaker }, new[] { Box, Bucket, Bin } };

        /// <summary>:77-83 SUITS (only looked up; "patio" is not a key: rooms come from room_of).</summary>
        public static readonly Dictionary<string, int[]> Suits = new Dictionary<string, int[]>
        {
            { "living", new[] { Chair, Lamp, Plant, Tv, Speaker, Box } },
            { "bath", new[] { Toilet, Plant, Bin, Bucket } },
            { "kitchen", new[] { Stove, Fridge, Microwave, Chair, Bin, Plant } },
            { "garage", new[] { Box, Barrel, Tire, Bucket, Cone, Washer, Bin, Lamp, Toilet, Chair, Speaker } },
            { "yard", new[] { Grill, Lounger, Chair, Plant, Gnome, Bin, Bucket, Cone } },
        };

        /// <summary>:84 REGIONS (in this order).</summary>
        public static readonly string[] Regions = { "living", "bath", "kitchen", "garage", "patio", "yard" };

        public const double X0 = -17.0;   // :87
        public const double X1 = 17.0;    // :88
        public const double ZB = -13.0;   // :89
        public const double ZF = -1.0;    // :90
        public const double ZY = 13.0;    // :91
        public const double T = 0.2;      // :92 wall thickness

        static Rect2 R(double x, double y, double w, double h) => new Rect2((float)x, (float)y, (float)w, (float)h);

        /// <summary>:94-100 WALLS (Rect2 x, z; the sums are done in double, then stored as float like Godot).</summary>
        public static readonly Rect2[] Walls =
        {
            R(X0, ZB - 0.1, X1 - X0, T), R(X0 - 0.1, ZB, T, ZF - ZB), R(X1 - 0.1, ZB, T, ZF - ZB),
            R(X0, ZF - 0.1, 3.5, T), R(-10.5, ZF - 0.1, 7.0, T), R(-0.5, ZF - 0.1, 7.0, T), R(13.5, ZF - 0.1, 3.5, T),
            R(-7.1, ZB, T, 5.0), R(-7.1, -6.0, T, 5.0), R(2.9, ZB, T, 5.0), R(2.9, -6.0, T, 5.0),
            R(X0, -9.1, 2.4, T), R(-13.1, ZB, T, 4.0),
            R(X0 - 0.1, ZF, T, ZY - ZF), R(X1 - 0.1, ZF, T, ZY - ZF), R(X0, ZY - 0.1, X1 - X0, T),
        };

        /// <summary>:102-108 FIXTURES [centre x, z, size x, z] (doubles).</summary>
        public static readonly FixtureBox[] Fixtures =
        {
            new FixtureBox(-12.0, -12.6, 2.0, 0.62), new FixtureBox(-12.0, -6.6, 3.0, 1.1), new FixtureBox(-16.6, -11.6, 0.6, 1.0), new FixtureBox(-15.0, -12.4, 2.2, 1.05),
            new FixtureBox(-5.525, -12.5, 2.15, 0.9), new FixtureBox(-1.5, -12.5, 2.1, 0.9), new FixtureBox(-2.0, -6.5, 2.0, 1.05),
            new FixtureBox(6.0, -12.6, 5.0, 0.7), new FixtureBox(11.5, -7.2, 1.9, 4.2), new FixtureBox(12.2, -12.5, 2.4, 0.8),
            new FixtureBox(-6.0, 1.7, 1.2, 1.2), new FixtureBox(-14.5, 10.0, 0.7, 0.7), new FixtureBox(-3.5, 11.9, 1.5, 1.2), new FixtureBox(-1.5, 12.0, 1.5, 1.2), new FixtureBox(0.5, 11.9, 1.5, 1.2),
            new FixtureBox(15.0, -0.4, 1.2, 0.3), new FixtureBox(-9.2, 7.0, 1.2, 0.3),
        };

        /// <summary>:109 TABLES (KITCHEN_TABLE, PATIO_TABLE).</summary>
        public static readonly Vector2[] Tables = { new Vector2(-2.0f, -6.5f), new Vector2(-6.0f, 1.7f) };

        /// <summary>:112-116 KEEP.</summary>
        public static readonly Rect2[] Keep =
        {
            R(-13.5, ZF - 1.2, 3.0, 2.4), R(-3.5, ZF - 1.2, 3.0, 2.4), R(6.5, ZF - 1.2, 7.0, 2.4),
            R(-14.9, -10.3, 2.2, 2.6),
            R(7.0, 8.6, 6.5, 4.0), R(-4.6, 4.6, 9.2, 4.4),
        };

        /// <summary>:118-122 LINES.</summary>
        public static readonly LineDef[] Lines =
        {
            new LineDef(0, ZB, X0, X1), new LineDef(1, X0, ZB, ZF), new LineDef(1, X1, ZB, ZF), new LineDef(1, -7.0, ZB, ZF), new LineDef(1, 3.0, ZB, ZF),
            new LineDef(0, -9.0, X0, -13.0), new LineDef(1, -13.0, ZB, -9.0), new LineDef(0, ZF, X0, X1),
            new LineDef(1, X0, ZF, ZY), new LineDef(1, X1, ZF, ZY), new LineDef(0, ZY, X0, X1),
        };

        /// <summary>:126-135 GROUPS.</summary>
        public static readonly FurnitureGroup[] Groups =
        {
            new FurnitureGroup("living", new[] { 0, 1 }, new Vector2(-12.0f, -9.6f),
                new[] { new[] { -12.0, -9.6, 0.0 }, new[] { -10.3, -4.0, -90.0 }, new[] { -13.7, -6.0, 90.0 }, new[] { -9.0, -4.4, 180.0 } }),
            new FurnitureGroup("ktable", new[] { 6 }, new Vector2(-2.0f, -6.5f),
                new[] { new[] { -2.0, -6.5, 0.0 }, new[] { -4.4, -4.2, 0.0 }, new[] { -0.2, -4.4, 90.0 }, new[] { -2.0, -9.4, 0.0 }, new[] { -4.6, -8.8, 90.0 } }),
            new FurnitureGroup("ptable", new[] { 10 }, new Vector2(-6.0f, 1.7f),
                new[] { new[] { -6.0, 1.7, 0.0 }, new[] { -2.2, 2.6, 0.0 }, new[] { -10.6, 1.9, 0.0 } }),
            new FurnitureGroup("car", new[] { 8 }, new Vector2(11.5f, -7.2f),
                new[] { new[] { 11.5, -7.2, 0.0 }, new[] { 8.8, -7.4, 0.0 }, new[] { 13.4, -6.2, 0.0 }, new[] { 10.6, -5.6, 90.0 } }),
        };

        /// <summary>:137-142.</summary>
        public static readonly double[] InnerX = { -7.0, 3.0 };
        public static readonly double[] DoorZ = { -10.4, -7.0, -3.6 };
        public const double DoorW = 2.0;
        public const int NCarpet = 5, NTile = 4, NWall = 5;

        /// <summary>:144-147 ROOM_RECTS.</summary>
        public static readonly Dictionary<string, Rect2> RoomRects = new Dictionary<string, Rect2>
        {
            { "living", R(X0, ZB, 10.0, ZF - ZB) }, { "bath", R(X0, ZB, 4.0, 4.0) }, { "kitchen", R(-7.0, ZB, 10.0, ZF - ZB) },
            { "garage", R(3.0, ZB, 14.0, ZF - ZB) }, { "yard", R(X0, ZF, X1 - X0, ZY - ZF) },
        };

        /// <summary>:149-151.</summary>
        public static readonly int[] ClassicPlan = { 0, 0, 0, 0, 1, 1, 0, 0, 0 };
        public const int PDoor = 4;
        public const int PColor = 6;

        // ------------------------------------------------------------ state (:153-163, :731)
        /// <summary>:153 classic: LAYOUT rows normalised.</summary>
        public readonly List<PieceRow> Classic = new List<PieceRow>();
        /// <summary>:154 sizes: kind -&gt; Vector2(size x, size z).</summary>
        public readonly List<Vector2> Sizes = new List<Vector2>();
        /// <summary>:155 clusters.</summary>
        public readonly List<PieceCluster> Clusters = new List<PieceCluster>();
        /// <summary>:156 walk_points.</summary>
        public List<Vector3> WalkPoints = new List<Vector3>();
        /// <summary>:157 cell (validator grid).</summary>
        public double Cell = 0.25;
        /// <summary>:158 spots_classic.</summary>
        public int SpotsClassic;
        /// <summary>:160 var fixtures (this plan's; the const is <see cref="Fixtures"/>).</summary>
        public List<FixtureBox> CurFixtures = new List<FixtureBox>(Fixtures);
        /// <summary>:161 var walls (this plan's; the const is <see cref="Walls"/>).</summary>
        public List<Rect2> CurWalls = new List<Rect2>(Walls);
        /// <summary>:162 keep_strict.</summary>
        public List<Rect2> KeepStrict = new List<Rect2>();
        /// <summary>:163 points.</summary>
        public List<Vector3> Points = new List<Vector3>();

        /// <summary>:166-177 _init. layout = game.gd LAYOUT rows (4 or 5 numbers: kind, x, z, yaw[, base_y]);
        /// kindSizes = game.gd KINDS[k]["size"]; pts = game.gd walk_points().</summary>
        public PropHuntProcgen(IReadOnlyList<IReadOnlyList<double>> layout, IReadOnlyList<Vector3> kindSizes, IReadOnlyList<Vector3> pts)
            => throw new NotImplementedException();

        /// <summary>:180-185 room_of.</summary>
        public static string RoomOf(double x, double z) => throw new NotImplementedException();

        /// <summary>:188-190 region_of.</summary>
        public static string RegionOf(double x, double z) => throw new NotImplementedException();

        /// <summary>:266-292 gen_plan (leaves this plan in use, like the GDScript). Empty = a group fits nowhere.</summary>
        public List<int> GenPlan(long s, int att) => throw new NotImplementedException();

        /// <summary>:296-311 group_foot.</summary>
        public List<Foot> GroupFoot(IReadOnlyList<int> plan, int gi) => throw new NotImplementedException();

        /// <summary>:317-340 group_fits.</summary>
        public bool GroupFits(IReadOnlyList<Foot> fp, IReadOnlyList<Foot> taken, bool home = false) => throw new NotImplementedException();

        /// <summary>:344-353 plan_ok (null = not an Array).</summary>
        public static bool PlanOk(IReadOnlyList<int>? plan) => throw new NotImplementedException();

        /// <summary>:357-360 group_xf.</summary>
        public static GroupTransform GroupXf(IReadOnlyList<int> plan, int gi) => throw new NotImplementedException();

        /// <summary>:363-366 move_pt.</summary>
        public static Vector2 MovePt(GroupTransform xf, Vector2 p) => throw new NotImplementedException();

        /// <summary>:370-381 plan_fixtures.</summary>
        public static List<FixtureBox> PlanFixtures(IReadOnlyList<int> plan) => throw new NotImplementedException();

        /// <summary>:385-391 inner_walls.</summary>
        public static List<InnerWallSpan> InnerWalls(IReadOnlyList<int> plan) => throw new NotImplementedException();

        /// <summary>:395-399 doors.</summary>
        public static List<Vector2> Doors(IReadOnlyList<int> plan) => throw new NotImplementedException();

        /// <summary>:402-412 _use_plan (public for the tests).</summary>
        public void UsePlan(IReadOnlyList<int> plan) => throw new NotImplementedException();

        /// <summary>:724-728 is_home (uses the index built by _index_homes :731-739).</summary>
        public bool IsHome(double x, double z) => throw new NotImplementedException();

        /// <summary>:778-795 obb_overlap.</summary>
        public static bool ObbOverlap(Vector2 c1, Vector2 h1, double y1, Vector2 c2, Vector2 h2, double y2, double gap = 0.0)
            => throw new NotImplementedException();

        /// <summary>:801-810 count_spots.</summary>
        public static int CountSpots(IReadOnlyList<PieceRow> rows) => throw new NotImplementedException();
    }
}
