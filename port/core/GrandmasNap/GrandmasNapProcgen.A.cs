using System;
using System.Collections.Generic;
using System.Linq;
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
        // ------------------------------------------------------------------ constants (procgen.gd:35-121)

        /// <summary>procgen.gd:35.</summary>
        public const int MaxAtt = 40;
        /// <summary>procgen.gd:36 the validator cell size (m).</summary>
        public const double Cell = 0.25;
        /// <summary>procgen.gd:37.</summary>
        public const double BodyR = 0.3;
        /// <summary>procgen.gd:38 game.gd SIGHT_RANGE.</summary>
        public const double SightRange = 12.0;
        /// <summary>procgen.gd:39 game.gd SEATS (x, z).</summary>
        public static readonly Vector2[] Seats = { new Vector2(0f, -1.5f), new Vector2(17f, 2.5f) };
        /// <summary>procgen.gd:40 Dijkstra: a seen cell costs this much more than a hidden one.</summary>
        public const double ExpoW = 4.0;
        /// <summary>procgen.gd:41.</summary>
        public const double PocketR = 1.0;
        /// <summary>procgen.gd:42 0.25 m2 of standing room in a piece's shadow.</summary>
        public const int PocketCells = 4;
        /// <summary>procgen.gd:43 z range by the cover route (the doors are at z -4.25).</summary>
        public static readonly Vector2 Band = new Vector2(-5.75f, -2.75f);
        /// <summary>procgen.gd:44.</summary>
        public const double BandP = 0.75;
        // Calibrated on the classic house (gn_procgen prints it).
        /// <summary>procgen.gd:46.</summary>
        public const int PocketsMin = 2;
        /// <summary>procgen.gd:47 less: walking past Grandma is nearly free (too safe).</summary>
        public const double ExpoMin = 3.0;
        /// <summary>procgen.gd:48 more: no way across without a long dash in the open (too exposed).</summary>
        public const double ExpoMax = 8.0;
        /// <summary>procgen.gd:49 she sees less of the room: too many hiding places.</summary>
        public const double SeenMin = 0.78;
        /// <summary>procgen.gd:50 more: the room is bare.</summary>
        public const double SeenMax = 0.95;

        /// <summary>procgen.gd:52.</summary>
        public const int PathCols = 12;
        /// <summary>procgen.gd:53 the silent path changes row at least this often...</summary>
        public const int PathMinSteps = 4;
        /// <summary>procgen.gd:54 ...stays on one row at most this many columns.</summary>
        public const int PathMaxRun = 3;

        // ------------------------------------------------------------------ the house (game.gd builds from these)

        /// <summary>procgen.gd:57 x -19..18, z -8..4.</summary>
        public static readonly Rect2 House = new Rect2(-19f, -8f, 37f, 12f);
        /// <summary>procgen.gd:58 the rooms' z range; the hallway is z 1..4.</summary>
        public static readonly Vector2 RoomZ = new Vector2(-8f, 1f);
        /// <summary>procgen.gd:59 bedroom | playroom | living | dining | kitchen.</summary>
        public static readonly double[] RoomX = { -19.0, -11.0, -4.0, 4.0, 11.0, 18.0 };
        /// <summary>procgen.gd:60 z range of the doors between rooms...</summary>
        public static readonly Vector2 SideDoor = new Vector2(-5f, -3.5f);
        /// <summary>procgen.gd:61 ...and of the living room's two (wide: she sees through).</summary>
        public static readonly Vector2 WideDoor = new Vector2(-5.5f, -3f);
        /// <summary>procgen.gd:62 x ranges in the z = 1 wall (-1..1: the arch).</summary>
        public static readonly double[][] HallGaps =
        {
            new[] { -16.0, -14.5 }, new[] { -9.0, -7.5 }, new[] { -1.0, 1.0 }, new[] { 5.0, 6.5 }, new[] { 13.0, 14.5 },
        };
        /// <summary>procgen.gd:63.</summary>
        public static readonly Rect2[] ArchPosts =
        {
            new Rect2(-1.18f, 0.85f, 0.18f, 0.3f), new Rect2(1f, 0.85f, 0.18f, 0.3f),
        };

        /// <summary>procgen.gd:66 the living room (x -4..4, z -8..1): Grandma's room. The sight numbers are measured here.</summary>
        public static readonly Rect2 Room = new Rect2(-4f, -8f, 8f, 9f);
        /// <summary>procgen.gd:67 the validator grid: the whole house.</summary>
        public static readonly Rect2 Grid = new Rect2(-19.5f, -8.5f, 38f, 13f);

        /// <summary>procgen.gd:71-79 FIXED: fixed things that block walking (and sight where "sight"): the TV cabinet,
        /// Grandma's recliner, the beds, the fort's posts, the bedroom bookcase, the dining table and chairs, the hutch,
        /// the kitchen counter, stove, fridge, Grandpa's recliner (game.gd _build_*).</summary>
        public static readonly GnFixed[] Fixed =
        {
            new GnFixed(new Rect2(-0.8f, -7.85f, 1.6f, 0.5f), false), new GnFixed(new Rect2(-0.5f, -2f, 1f, 1f), false),
            new GnFixed(new Rect2(-12.5f, -8f, 1f, 2f), false), new GnFixed(new Rect2(-18.9f, -2f, 1f, 2f), false),
            new GnFixed(new Rect2(-11.65f, -1.2f, 0.5f, 1.4f), true), new GnFixed(new Rect2(-4.85f, -6.85f, 0.5f, 0.5f), false),
            new GnFixed(new Rect2(6.2f, -3f, 1.6f, 1f), false), new GnFixed(new Rect2(5.65f, -2.75f, 0.5f, 0.5f), false),
            new GnFixed(new Rect2(7.85f, -2.75f, 0.5f, 0.5f), false), new GnFixed(new Rect2(6.8f, -7.85f, 1.4f, 0.5f), true),
            new GnFixed(new Rect2(14f, -8f, 4f, 1.2f), false), new GnFixed(new Rect2(12.95f, -7.85f, 0.9f, 0.8f), false),
            new GnFixed(new Rect2(17.05f, -5.8f, 0.8f, 0.8f), true), new GnFixed(new Rect2(16.5f, 2f, 1f, 1f), false),
        };

        /// <summary>procgen.gd:80 game.gd FORT_LO / FORT_HI.</summary>
        public static readonly Rect2 Fort = new Rect2(-17f, -7f, 3f, 3f);
        /// <summary>procgen.gd:81.</summary>
        public static readonly Vector2 FortC = new Vector2(-15.5f, -5.5f);
        /// <summary>procgen.gd:82.</summary>
        public static readonly Vector2 JarFront = new Vector2(16.75f, -6.2f);

        /// <summary>procgen.gd:84-93 COVER_ROOMS: rooms with procedural cover: the area cover stays in, how many
        /// pieces, which kinds, what it keeps clear.</summary>
        public static readonly GnCoverRoom[] CoverRooms =
        {
            new GnCoverRoom("living", new Rect2(-3.9f, -7.9f, 7.8f, 8.8f), new[] { 4, 6 }, new[] { 2, 4 },
                new[] { "clock", "bookcase", "plant", "sofa", "table" },
                new[]
                {
                    new Rect2(-4f, -5.8f, 0.9f, 3.1f), new Rect2(3.1f, -5.8f, 0.9f, 3.1f), new Rect2(-1.5f, -0.7f, 3f, 1.7f),
                    new Rect2(-1.3f, -2.9f, 2.6f, 2.6f), new Rect2(-2.1f, -1.7f, 1f, 1f), new Rect2(-0.5f, -4f, 1f, 1f),
                    new Rect2(-1f, -8f, 2f, 1f),
                }),
            new GnCoverRoom("play", new Rect2(-10.9f, -7.9f, 6.8f, 8.8f), new[] { 2, 4 }, new[] { 1, 2 },
                new[] { "bookcase", "plant", "clock", "toybox", "table" },
                new[]
                {
                    new Rect2(-11f, -5.4f, 0.9f, 2.3f), new Rect2(-4.9f, -5.8f, 0.9f, 3.1f), new Rect2(-9.4f, -0.6f, 2.3f, 1.6f),
                    new Rect2(-5.1f, -7f, 1f, 1f), new Rect2(-8.4f, -6f, 0.8f, 0.8f), new Rect2(-6.4f, -5f, 0.8f, 0.8f),
                    new Rect2(-10f, -3.4f, 0.8f, 0.8f),   // (doors, hallway door, the vase's table, the toys)
                }),
            new GnCoverRoom("dining", new Rect2(4.1f, -7.9f, 6.8f, 8.8f), new[] { 2, 3 }, new[] { 1, 2 },
                new[] { "clock", "plant", "bookcase", "table" },
                new[]
                {
                    new Rect2(4f, -5.8f, 0.9f, 3.1f), new Rect2(10.1f, -5.4f, 0.9f, 2.3f), new Rect2(4.6f, -0.6f, 2.3f, 1.6f),
                    new Rect2(5.2f, -3.6f, 3.6f, 2.2f), new Rect2(6.6f, -8f, 1.8f, 1f),
                }),
        };

        /// <summary>procgen.gd:94 the living room's west door (from the playroom).</summary>
        public static readonly Vector2 DoorW = new Vector2(-4.4f, -4.25f);
        /// <summary>procgen.gd:95 its east door (to the dining room).</summary>
        public static readonly Vector2 DoorE = new Vector2(4.4f, -4.25f);
        /// <summary>procgen.gd:96.</summary>
        public static readonly Vector2 Arch = new Vector2(0f, 0.6f);

        /// <summary>procgen.gd:98-100 LINKS: points that must all connect: the fort, the jar, every room door, the
        /// hallway doors, the arch.</summary>
        public static readonly Vector2[] Links =
        {
            new Vector2(-15.5f, -5.5f), new Vector2(16.75f, -6.2f), new Vector2(-11.6f, -4.25f), new Vector2(-10.4f, -4.25f),
            new Vector2(-4.4f, -4.25f), new Vector2(4.4f, -4.25f), new Vector2(10.4f, -4.25f), new Vector2(11.6f, -4.25f),
            new Vector2(0f, 0.6f), new Vector2(0f, 2.5f), new Vector2(-15.25f, 0.4f), new Vector2(-15.25f, 2.5f),
            new Vector2(-8.25f, 0.4f), new Vector2(5.75f, 0.4f), new Vector2(13.75f, 0.4f), new Vector2(13.75f, 2.5f),
        };

        /// <summary>procgen.gd:102-109 KINDS: cover kinds: footprint (x, z at yaw 0), height, tall (hides you), the
        /// most of it in a room.</summary>
        public static readonly Dictionary<string, GnKindDef> Kinds = new Dictionary<string, GnKindDef>
        {
            { "clock", new GnKindDef(new Vector3(0.7f, 2.2f, 0.5f), true, 2) },
            { "bookcase", new GnKindDef(new Vector3(1.4f, 2f, 0.5f), true, 2) },
            { "plant", new GnKindDef(new Vector3(0.6f, 1.9f, 0.6f), true, 2) },
            { "sofa", new GnKindDef(new Vector3(2f, 0.8f, 0.8f), false, 1) },
            { "table", new GnKindDef(new Vector3(0.5f, 0.55f, 0.5f), false, 2) },
            { "toybox", new GnKindDef(new Vector3(1f, 0.6f, 0.6f), false, 2) },
        };

        /// <summary>procgen.gd:110.</summary>
        public static readonly string[] Tall = { "clock", "bookcase", "plant" };

        /// <summary>procgen.gd:112-119 CLASSIC: the classic cover: {k, p (x, z), yaw (degrees), r (room id)}. The
        /// living room's is the old classic one. Callers that duplicate() it hand out Clone()s.</summary>
        public static readonly List<GnCover> Classic = new List<GnCover>
        {
            new GnCover("clock", new Vector2(-2.6f, -4.2f), 0.0, "living"), new GnCover("bookcase", new Vector2(2.6f, -6.6f), 0.0, "living"),
            new GnCover("plant", new Vector2(2.3f, -3f), 0.0, "living"), new GnCover("table", new Vector2(-2.4f, -1.4f), 0.0, "living"),
            new GnCover("sofa", new Vector2(2.6f, -0.3f), 180.0, "living"),
            new GnCover("bookcase", new Vector2(-8.6f, -7.6f), 0.0, "play"), new GnCover("toybox", new Vector2(-6.4f, -7.55f), 0.0, "play"),
            new GnCover("plant", new Vector2(-6.8f, -2.2f), 0.0, "play"),
            new GnCover("clock", new Vector2(9.6f, -7.6f), 0.0, "dining"), new GnCover("plant", new Vector2(5f, -6.9f), 0.0, "dining"),
        };

        /// <summary>procgen.gd:120 game.gd PATH_ROWS.</summary>
        public static readonly int[] ClassicRows = { 0, 0, 1, 2, 2, 1, 0, 0, 1, 2, 2, 1 };
        /// <summary>procgen.gd:121.</summary>
        public const int ClassicSafe = 1;

        static Rect2 R(double x, double y, double w, double h) => new Rect2((float)x, (float)y, (float)w, (float)h);

        /// <summary>procgen.gd:126-140 wall_rects: the house's walls as Rect2 (x, z), in the GDScript order. The
        /// sums are done in double (GDScript float), then stored as float32 in the Rect2.</summary>
        public static List<Rect2> WallRects()
        {
            var outList = new List<Rect2>
            {
                R((double)House.Position.X - 0.1, (double)House.Position.Y - 0.1, (double)House.Size.X + 0.2, 0.2),
                R((double)House.Position.X - 0.1, (double)House.End.Y - 0.1, (double)House.Size.X + 0.2, 0.2),
                R((double)House.Position.X - 0.1, (double)House.Position.Y, 0.2, (double)House.Size.Y),
                R((double)House.End.X - 0.1, (double)House.Position.Y, 0.2, (double)House.Size.Y),
            };
            for (int i = 1; i < RoomX.Length - 1; i++)
            {
                double x = RoomX[i];
                Vector2 d = Math.Abs(x) < 5.0 ? WideDoor : SideDoor;
                outList.Add(R(x - 0.1, (double)RoomZ.X, 0.2, (double)d.X - (double)RoomZ.X));
                outList.Add(R(x - 0.1, (double)d.Y, 0.2, (double)RoomZ.Y - (double)d.Y));
            }
            double x0 = House.Position.X;
            foreach (var g in HallGaps)
            {
                outList.Add(R(x0, (double)RoomZ.Y - 0.1, g[0] - x0, 0.2));
                x0 = g[1];
            }
            outList.Add(R(x0, (double)RoomZ.Y - 0.1, (double)House.End.X - x0, 0.2));
            outList.AddRange(ArchPosts);
            return outList;
        }

        /// <summary>procgen.gd:180-189 gen_rows: the hallway's silent path (Seeded(s, ["gn_path", att]), up to 60
        /// tries, else a copy of CLASSIC_ROWS).</summary>
        public static List<int> GenRows(long s)
        {
            for (int att = 0; att < 60; att++)
            {
                var r = new Seeded(s, new object[] { "gn_path", att });
                var rows = new List<int> { r.I(0, 2) };
                for (int c = 1; c < PathCols; c++)
                {
                    int prev = rows[rows.Count - 1];
                    rows.Add((int)GdMath.ClampI(prev + r.Pick(new[] { -1, 0, 1 }), 0, 2));
                }
                if (RowsOk(rows))
                    return rows;
            }
            return new List<int>(ClassicRows);
        }

        /// <summary>procgen.gd:192-209 rows_ok.</summary>
        public static bool RowsOk(IReadOnlyList<int> rows)
        {
            if (rows.Count != PathCols)
                return false;
            int steps = 0;
            int run = 1;
            for (int c = 1; c < rows.Count; c++)
            {
                int d = Math.Abs(rows[c] - rows[c - 1]);
                if (d > 1)
                    return false;
                if (d == 1)
                {
                    steps += 1;
                    run = 1;
                }
                else
                {
                    run += 1;
                    if (run > PathMaxRun)
                        return false;
                }
            }
            return steps >= PathMinSteps && rows.Contains(0) && rows.Contains(1) && rows.Contains(2);
        }

        /// <summary>procgen.gd:214-257 gen_cover (with room_def :266-270 and _fits :273-286): each cover room's
        /// pieces; an EMPTY list if one does not fit. The living room draws first on its own stream.</summary>
        public static List<GnCover> GenCover(long s, int att)
        {
            var outList = new List<GnCover>();
            foreach (var room in CoverRooms)
            {
                string rid = room.Id;
                var r = new Seeded(s, rid == "living" ? new object[] { "gn_cover", att } : new object[] { "gn_cover_" + rid, att });
                int n = r.I(room.N[0], room.N[1]);
                int nTall = r.I(room.Tall[0], Math.Min(room.Tall[1], n));
                var allowed = room.Kinds;
                var kinds = new List<string>();
                var cnt = new Dictionary<string, int>();
                for (int i = 0; i < n; i++)
                {
                    // filter keeps the order of allowed; TALL.has(k) == (i < n_tall)
                    var pool = new List<string>();
                    foreach (var k in allowed)
                        if (Tall.Contains(k) == (i < nTall))
                            pool.Add(k);
                    var ok = new List<string>();
                    foreach (var k in pool)
                        if (Cnt(cnt, k) < Kinds[k].Max)
                            ok.Add(k);
                    if (ok.Count == 0)
                    {
                        foreach (var k in allowed)
                            if (Tall.Contains(k) && Cnt(cnt, k) < Kinds[k].Max)
                                ok.Add(k);
                    }
                    string kind = r.Pick(ok);
                    cnt[kind] = Cnt(cnt, kind) + 1;
                    kinds.Add(kind);
                }
                var inner = room.Inner;
                foreach (var k in kinds)
                {
                    bool placed = false;
                    for (int t = 0; t < 40; t++)
                    {
                        double yaw = r.Pick(new[] { 0, 90, 180, 270 });
                        var p = new Vector2(
                            (float)r.OnGrid((double)inner.Position.X + 0.4, (double)inner.End.X - 0.4, 0.25),
                            (float)r.OnGrid((double)inner.Position.Y + 0.4, (double)inner.End.Y - 0.4, 0.25));
                        if (rid == "living" && Tall.Contains(k) && r.Chance(BandP))   // by the door-to-door walk (cover pockets)
                        {
                            p = new Vector2((float)r.OnGrid(-3.25, 3.25, 0.25), (float)r.OnGrid((double)Band.X, (double)Band.Y, 0.25));
                        }
                        if (k == "bookcase" && r.Chance(0.7))   // against a wall, its back to it
                        {
                            int side = r.I(0, 2);
                            double hd = Kinds[k].S.Z * 0.5 + 0.02;
                            if (side == 0)
                            {
                                p = new Vector2(
                                    (float)r.OnGrid((double)inner.Position.X + 0.8, (double)inner.End.X - 0.8, 0.25),
                                    (float)((double)inner.Position.Y + hd));
                                yaw = 0.0;
                            }
                            else
                            {
                                double px = side == 1 ? (double)inner.Position.X + hd : (double)inner.End.X - hd;
                                p = new Vector2((float)px, (float)r.OnGrid((double)inner.Position.Y + 0.7, (double)inner.End.Y - 0.7, 0.25));
                                yaw = side == 1 ? 90.0 : -90.0;
                            }
                        }
                        var c = new GnCover(k, p, yaw, rid);
                        if (Fits(c, room, outList))
                        {
                            outList.Add(c);
                            placed = true;
                            break;
                        }
                    }
                    if (!placed)
                        return new List<GnCover>();
                }
            }
            return outList;
        }

        /// <summary>procgen.gd:260-263 foot: a piece's footprint (x, z) after its quarter turn. round() is half away
        /// from zero; the yaw math is double, the Vector2 is float32.</summary>
        public static Rect2 Foot(GnCover c)
        {
            Vector3 s = Kinds[c.K].S;
            int q = (int)GdMath.Round(Math.Abs(c.Yaw) / 90.0);
            Vector2 sz = q % 2 == 0 ? new Vector2(s.X, s.Z) : new Vector2(s.Z, s.X);
            return new Rect2(c.P - sz * 0.5f, sz);
        }

        /// <summary>procgen.gd:389-408 judge: "" if the numbers are fine, else the reason.</summary>
        public static string Judge(GnMeasure m)
        {
            if (!m.Doors)
                return "doors";
            if (m.Keep)
                return "keep";
            if (m.Sealed > 0)
                return "sealed";
            if (m.Route.Count == 0)
                return "no_route";
            if (m.Pockets < PocketsMin)
                return "pockets";
            if (m.ExpoM < ExpoMin)
                return "too_safe";
            if (m.ExpoM > ExpoMax)
                return "too_exposed";
            if (m.SeenFrac < SeenMin)
                return "seen_low";
            if (m.SeenFrac > SeenMax)
                return "seen_high";
            return "";
        }

        /// <summary>procgen.gd:412-429 seg_hits_rect: does segment a-b cross rect r (slab test). d = b - a is a
        /// float32 Vector2; lo, hi, ta, tb, t0, t1 are double.</summary>
        public static bool SegHitsRect(Vector2 a, Vector2 b, Rect2 r)
        {
            Vector2 d = b - a;
            double t0 = 0.0;
            double t1 = 1.0;
            for (int ax = 0; ax < 2; ax++)
            {
                double lo = ax == 0 ? r.Position.X : r.Position.Y;
                double hi = ax == 0 ? r.End.X : r.End.Y;
                double da = ax == 0 ? d.X : d.Y;
                double aa = ax == 0 ? a.X : a.Y;
                if (Math.Abs(da) < 1e-9)
                {
                    if (aa < lo || aa > hi)
                        return false;
                    continue;
                }
                double ta = (lo - aa) / da;
                double tb = (hi - aa) / da;
                t0 = Math.Max(t0, Math.Min(ta, tb));
                t1 = Math.Min(t1, Math.Max(ta, tb));
                if (t0 > t1)
                    return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>procgen.gd:266-270 room_def: the COVER_ROOMS row with this id, else the first.</summary>
        static GnCoverRoom RoomDef(string rid)
        {
            foreach (var r in CoverRooms)
                if (r.Id == rid)
                    return r;
            return CoverRooms[0];
        }

        /// <summary>procgen.gd:273-286 _fits: inside the room's inner rect, clear of the keep rects, the FIXED
        /// rects (grown 0.45) and the pieces already placed (grown 0.45: 0.9 m between pieces, a kid always fits
        /// through).</summary>
        static bool Fits(GnCover c, GnCoverRoom room, List<GnCover> placed)
        {
            Rect2 f = Foot(c);
            if (!Encloses(room.Inner, f))
                return false;
            foreach (var k in room.Keep)
                if (k.Intersects(f))
                    return false;
            foreach (var fx in Fixed)
                if (fx.Rect.Grow(0.45f).Intersects(f))
                    return false;
            foreach (var q in placed)
                if (Foot(q).Grow(0.45f).Intersects(f))
                    return false;
            return true;
        }

        /// <summary>Rect2::encloses (procgen.gd:275): inner fully contains f, inclusive of all four edges.</summary>
        static bool Encloses(Rect2 inner, Rect2 f)
            => inner.Position.X <= f.Position.X && inner.Position.Y <= f.Position.Y
               && f.End.X <= inner.End.X && f.End.Y <= inner.End.Y;

        /// <summary>cnt.get(k, 0) (procgen.gd:226).</summary>
        static int Cnt(Dictionary<string, int> cnt, string k) => cnt.TryGetValue(k, out int v) ? v : 0;
    }

    /// <summary>procgen.gd:71-79 FIXED row: {"rect": Rect2, "sight": bool}.</summary>
    public sealed record GnFixed(Rect2 Rect, bool Sight);

    /// <summary>procgen.gd:84-93 COVER_ROOMS row: {"id", "inner", "n", "tall", "kinds", "keep"}.</summary>
    public sealed record GnCoverRoom(string Id, Rect2 Inner, int[] N, int[] Tall, string[] Kinds, Rect2[] Keep);

    /// <summary>procgen.gd:102-109 KINDS value: {"s": Vector3 (footprint x, y, z at yaw 0), "tall": bool, "max": int}.</summary>
    public sealed record GnKindDef(Vector3 S, bool Tall, int Max);
}