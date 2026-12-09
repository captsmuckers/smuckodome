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
        {
            foreach (var row in layout)
                Classic.Add(new PieceRow((int)row[0], row[1], row[2], row[3], row.Count > 4 ? row[4] : 0.0));
            foreach (var s in kindSizes)
                Sizes.Add(new Vector2(s.X, s.Z));
            WalkPoints = new List<Vector3>(pts);
            IndexHomes();
            MakeClusters();
            SpotsClassic = CountSpots(Classic);
            UsePlan(ClassicPlan);
        }

        /// <summary>:180-185 room_of.</summary>
        public static string RoomOf(double x, double z)
        {
            if (z >= ZF)
                return "yard";
            if (x < -7.0)
                return x < -13.0 && z < -9.0 ? "bath" : "living";
            return x < 3.0 ? "kitchen" : "garage";
        }

        /// <summary>:188-190 region_of.</summary>
        public static string RegionOf(double x, double z)
        {
            string r = RoomOf(x, z);
            return r == "yard" && z < 4.5 ? "patio" : r;
        }

        /// <summary>:193-252 _make_clusters.</summary>
        void MakeClusters()
        {
            int n = Classic.Count;
            var parent = new List<int>();
            for (int i = 0; i < n; i++)
                parent.Add(i);
            for (int a = 0; a < n; a++)
            {
                for (int b = a + 1; b < n; b++)
                {
                    var ra = Classic[a];
                    var rb = Classic[b];
                    if (ra.K != rb.K || RoomOf(ra.X, ra.Z) != RoomOf(rb.X, rb.Z) || (ra.BaseY > 0.0) != (rb.BaseY > 0.0))
                        continue;
                    if (new Vector2((float)(ra.X - rb.X), (float)(ra.Z - rb.Z)).LengthGd() < Link)
                    {
                        int pa = Root(parent, a);
                        int pb = Root(parent, b);
                        if (pa != pb)
                            parent[Math.Max(pa, pb)] = Math.Min(pa, pb);
                    }
                }
            }
            var byRoot = new Dictionary<int, PieceCluster>();
            for (int i = 0; i < n; i++)
            {
                int r = Root(parent, i);
                if (!byRoot.TryGetValue(r, out var c))
                {
                    c = new PieceCluster();
                    byRoot[r] = c;
                    Clusters.Add(c);
                }
                c.M.Add(i);
            }
            foreach (var c in Clusters)
            {
                var m = c.M;
                string mode = "free";
                foreach (int i in m)
                    if (Classic[i].BaseY > 0.0)
                        mode = "top";
                var r0 = Classic[m[0]];
                if (mode == "free" && r0.K == Chair)
                {
                    foreach (var t in Tables)
                        if (new Vector2((float)r0.X, (float)r0.Z).DistanceTo(t) < 1.8)
                            mode = "table";
                }
                if (mode == "free")
                {
                    int best = -1;
                    double bd = WallD;
                    for (int li = 0; li < Lines.Length; li++)
                    {
                        var l = Lines[li];
                        double worst = 0.0;
                        foreach (int i in m)
                        {
                            double along = l.Axis == 0 ? Classic[i].X : Classic[i].Z;
                            double across = l.Axis == 0 ? Classic[i].Z : Classic[i].X;
                            double d = Math.Abs(across - l.At);
                            if (along < l.Lo - 0.5 || along > l.Hi + 0.5)
                                d = double.PositiveInfinity;
                            worst = Math.Max(worst, d);
                        }
                        if (worst <= bd)
                        {
                            bd = worst;
                            best = li;
                        }
                    }
                    if (best >= 0)
                    {
                        mode = "wall";
                        c.Line = best;
                    }
                }
                c.Mode = mode;
                c.Group = -1;
                var p0 = new Vector2((float)r0.X, (float)r0.Z);
                for (int gi = 0; gi < Groups.Length; gi++)
                {
                    foreach (int fi in Groups[gi].Fix)
                    {
                        var f = Fixtures[fi];
                        var r = R(f.X - f.SizeX * 0.5, f.Z - f.SizeZ * 0.5, f.SizeX, f.SizeZ);
                        if (mode == "top" && r.HasPoint(p0) || mode == "table" && r.Grow(1.6f).HasPoint(p0))
                            c.Group = gi;
                    }
                }
            }
        }

        /// <summary>:255-258 _root.</summary>
        static int Root(List<int> parent, int i)
        {
            while (parent[i] != i)
                i = parent[i];
            return i;
        }

        /// <summary>:266-292 gen_plan (leaves this plan in use, like the GDScript). Empty = a group fits nowhere.</summary>
        public List<int> GenPlan(long s, int att)
        {
            var r = new Seeded(s, new object[] { "ph_plan", att });
            var output = new List<int>();
            for (int g = 0; g < Groups.Length; g++)
                output.Add(0);
            for (int k = 0; k < InnerX.Length; k++)
                output.Add(r.Chance(DoorP) ? r.Pick(new[] { 0, 2 }) : 1);
            output.Add(r.I(0, NCarpet - 1));
            output.Add(r.I(0, NTile - 1));
            output.Add(r.I(0, NWall - 1));
            UsePlan(output);   // (the doorways: keep_strict, walls)
            var taken = new List<Foot>();
            for (int gi = 0; gi < Groups.Length; gi++)
            {
                int n = Groups[gi].Opts.Length;
                var rest = new List<int>();
                for (int o = 1; o < n; o++)
                    rest.Add(o);
                var order = r.Chance(GroupP) ? r.Shuffled(rest) : new List<int>();
                order.Add(0);
                bool ok = false;
                foreach (int o in order)
                {
                    output[gi] = o;
                    var fp = GroupFoot(output, gi);
                    if (GroupFits(fp, taken, o == 0))
                    {
                        taken.AddRange(fp);
                        ok = true;
                        break;
                    }
                }
                if (!ok)
                    return new List<int>();
            }
            return output;
        }

        /// <summary>:296-311 group_foot.</summary>
        public List<Foot> GroupFoot(IReadOnlyList<int> plan, int gi)
        {
            var output = new List<Foot>();
            var xf = GroupXf(plan, gi);
            var fx = PlanFixtures(plan);
            foreach (int fi in Groups[gi].Fix)
            {
                var f = fx[fi];
                var c0 = Fixtures[fi];
                output.Add(new Foot { C = new Vector2((float)f.X, (float)f.Z), Half = new Vector2((float)f.SizeX, (float)f.SizeZ) * 0.5f, Yaw = 0.0, Room = RoomOf(c0.X, c0.Z) });
            }
            foreach (var c in Clusters)
            {
                if (c.Group != gi || c.Mode == "top")
                    continue;
                foreach (int i in c.M)
                {
                    var row = Classic[i];
                    var q = MovePt(xf, new Vector2((float)row.X, (float)row.Z));
                    output.Add(new Foot { C = q, Half = Sizes[row.K] * 0.5f, Yaw = GdMath.DegToRad(row.Yaw + xf.Turn), Room = RoomOf(row.X, row.Z) });
                }
            }
            return output;
        }

        /// <summary>:317-340 group_fits.</summary>
        public bool GroupFits(IReadOnlyList<Foot> fp, IReadOnlyList<Foot> taken, bool home = false)
        {
            var moving = new List<int>();
            foreach (var g in Groups)
                moving.AddRange(g.Fix);
            var keeps = new List<Rect2>(KeepStrict);
            if (!home)
                keeps.AddRange(Keep);
            foreach (var a in fp)
            {
                var p = a.C;
                if (RoomOf(p.X, p.Y) != a.Room || p.X < X0 + 0.2 || p.X > X1 - 0.2 || p.Y < ZB + 0.2 || p.Y > ZY - 0.2)
                    return false;
                foreach (var w in CurWalls)
                    if (!home && ObbOverlap(p, a.Half, a.Yaw, w.GetCenter(), w.Size * 0.5f, 0.0, WallGap))
                        return false;
                foreach (var r in keeps)
                    if (ObbOverlap(p, a.Half, a.Yaw, r.GetCenter(), r.Size * 0.5f, 0.0, 0.0))
                        return false;
                for (int fi = 0; fi < Fixtures.Length; fi++)
                {
                    if (moving.Contains(fi))
                        continue;
                    var f = Fixtures[fi];
                    if (ObbOverlap(p, a.Half, a.Yaw, new Vector2((float)f.X, (float)f.Z), new Vector2((float)f.SizeX, (float)f.SizeZ) * 0.5f, 0.0, Gap))
                        return false;
                }
                foreach (var b in taken)
                    if (ObbOverlap(p, a.Half, a.Yaw, b.C, b.Half, b.Yaw, Gap))
                        return false;
            }
            return true;
        }

        /// <summary>:344-353 plan_ok (null = not an Array).</summary>
        public static bool PlanOk(IReadOnlyList<int>? plan)
        {
            if (plan == null || plan.Count != ClassicPlan.Length)
                return false;
            for (int gi = 0; gi < Groups.Length; gi++)
                if (plan[gi] < 0 || plan[gi] >= Groups[gi].Opts.Length)
                    return false;
            for (int k = 0; k < InnerX.Length; k++)
                if (plan[PDoor + k] < 0 || plan[PDoor + k] >= DoorZ.Length)
                    return false;
            return plan[PColor] >= 0 && plan[PColor] < NCarpet && plan[PColor + 1] >= 0 && plan[PColor + 1] < NTile
                && plan[PColor + 2] >= 0 && plan[PColor + 2] < NWall;
        }

        /// <summary>:357-360 group_xf.</summary>
        public static GroupTransform GroupXf(IReadOnlyList<int> plan, int gi)
        {
            var g = Groups[gi];
            var o = g.Opts[plan[gi]];
            return new GroupTransform { Pivot = g.Pivot, To = new Vector2((float)o[0], (float)o[1]), Turn = o[2] };
        }

        /// <summary>:363-366 move_pt.</summary>
        public static Vector2 MovePt(GroupTransform xf, Vector2 p)
        {
            Vector2 d = p - xf.Pivot;
            var v = new Vector3(d.X, 0, d.Y).Rotated(GdVec.Up, GdMath.DegToRad(xf.Turn));
            return xf.To + new Vector2(v.X, v.Z);
        }

        /// <summary>:370-381 plan_fixtures.</summary>
        public static List<FixtureBox> PlanFixtures(IReadOnlyList<int> plan)
        {
            var output = new List<FixtureBox>(Fixtures);
            for (int gi = 0; gi < Groups.Length; gi++)
            {
                if (plan[gi] == 0)
                    continue;
                var xf = GroupXf(plan, gi);
                bool quarter = GdMath.RoundI(Math.Abs(xf.Turn) / 90.0) % 2 == 1;
                foreach (int fi in Groups[gi].Fix)
                {
                    var f = Fixtures[fi];
                    var c = MovePt(xf, new Vector2((float)f.X, (float)f.Z));
                    output[fi] = new FixtureBox(c.X, c.Y, quarter ? f.SizeZ : f.SizeX, quarter ? f.SizeX : f.SizeZ);
                }
            }
            return output;
        }

        /// <summary>:385-391 inner_walls.</summary>
        public static List<InnerWallSpan> InnerWalls(IReadOnlyList<int> plan)
        {
            var output = new List<InnerWallSpan>();
            for (int k = 0; k < InnerX.Length; k++)
            {
                double dz = DoorZ[plan[PDoor + k]];
                output.Add(new InnerWallSpan(InnerX[k], ZB, dz - DoorW * 0.5));
                output.Add(new InnerWallSpan(InnerX[k], dz + DoorW * 0.5, ZF));
            }
            return output;
        }

        /// <summary>:395-399 doors.</summary>
        public static List<Vector2> Doors(IReadOnlyList<int> plan)
        {
            var output = new List<Vector2>();
            for (int k = 0; k < InnerX.Length; k++)
                output.Add(new Vector2((float)InnerX[k], (float)DoorZ[plan[PDoor + k]]));
            return output;
        }

        /// <summary>:402-412 _use_plan (public for the tests).</summary>
        public void UsePlan(IReadOnlyList<int> plan)
        {
            CurFixtures = PlanFixtures(plan);
            CurWalls = new List<Rect2>();
            for (int i = 0; i < Walls.Length; i++)
                if (i < 7 || i >= 11)   // (WALLS 7..10 are the classic inner walls)
                    CurWalls.Add(Walls[i]);
            foreach (var w in InnerWalls(plan))
                CurWalls.Add(R(w.X - T * 0.5, w.Z0, T, w.Z1 - w.Z0));
            KeepStrict = new List<Rect2>();
            Points = new List<Vector3>(WalkPoints);
            foreach (var d in Doors(plan))
            {
                KeepStrict.Add(R(d.X - 1.3, d.Y - 1.2, 2.6, 2.4));
                Points.Add(new Vector3((float)(d.X - 0.9), 0, d.Y));
                Points.Add(new Vector3((float)(d.X + 0.9), 0, d.Y));
            }
        }

        /// <summary>:724-728 is_home (uses the index built by _index_homes :731-739).</summary>
        public bool IsHome(double x, double z)
        {
            if (!_homes.TryGetValue((GdMath.RoundI(x), GdMath.RoundI(z)), out var list))
                return false;
            foreach (var c in list)
                if (Math.Abs(c.X - x) < HomeEps && Math.Abs(c.Z - z) < HomeEps)
                    return true;
            return false;
        }

        /// <summary>:731 _homes: Vector2i(round x, round z) -&gt; LAYOUT rows near there (only looked up).</summary>
        readonly Dictionary<(long, long), List<PieceRow>> _homes = new Dictionary<(long, long), List<PieceRow>>();

        /// <summary>:732-739 _index_homes.</summary>
        void IndexHomes()
        {
            foreach (var c in Classic)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        var k = (GdMath.RoundI(c.X) + dx, GdMath.RoundI(c.Z) + dz);
                        if (!_homes.TryGetValue(k, out var list))
                        {
                            list = new List<PieceRow>();
                            _homes[k] = list;
                        }
                        list.Add(c);
                    }
                }
            }
        }

        /// <summary>:778-795 obb_overlap. Godot math: Vector2 ops (dot, length, distance_squared_to) are 32-bit float;
        /// cos/sin and the sums of their results are double.</summary>
        public static bool ObbOverlap(Vector2 c1, Vector2 h1, double y1, Vector2 c2, Vector2 h2, double y2, double gap = 0.0)
        {
            float dx = c1.X - c2.X, dy = c1.Y - c2.Y;
            double ds = dx * dx + dy * dy;                       // distance_squared_to: float math
            double rr = (double)h1.LengthGd() + h2.LengthGd();   // length(): float, the sum in double
            if (ds > rr * rr)
                return false;   // (far apart: the bounding circles don't touch)
            var axes = new Vector2[]
            {
                new Vector2((float)Math.Cos(y1), (float)-Math.Sin(y1)), new Vector2((float)Math.Sin(y1), (float)Math.Cos(y1)),
                new Vector2((float)Math.Cos(y2), (float)-Math.Sin(y2)), new Vector2((float)Math.Sin(y2), (float)Math.Cos(y2)),
            };
            Vector2 u1 = axes[0], v1 = axes[1], u2 = axes[2], v2 = axes[3];
            Vector2 d = c2 - c1;
            foreach (var a in axes)
            {
                double r1 = h1.X * Math.Abs((double)u1.Dot(a)) + h1.Y * Math.Abs((double)v1.Dot(a));
                double r2 = h2.X * Math.Abs((double)u2.Dot(a)) + h2.Y * Math.Abs((double)v2.Dot(a));
                if (Math.Abs((double)d.Dot(a)) >= r1 + r2 - gap)
                    return false;
            }
            return true;
        }

        /// <summary>:801-810 count_spots.</summary>
        public static int CountSpots(IReadOnlyList<PieceRow> rows)
        {
            int n = 0;
            foreach (var a in rows)
            {
                int near = 0;
                foreach (var b in rows)
                    if (!a.SameAs(b) && a.K == b.K && new Vector2((float)(a.X - b.X), (float)(a.Z - b.Z)).LengthGd() < SpotR)
                        near++;
                if (near >= 2)
                    n++;
            }
            return n;
        }
    }
}
