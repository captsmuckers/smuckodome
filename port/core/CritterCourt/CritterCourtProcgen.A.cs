using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.CritterCourt
{
    /// <summary>procgen.gd:28-32 one SIZES row: {"hx", "hz", "gold", "pen_r"} (court half-extents, golden rocket
    /// count, Pen radius).</summary>
    public sealed record CcSize(double Hx, double Hz, int Gold, double PenR);

    /// <summary>procgen.gd:53-59 one KINDS row: {"size": Vector3 footprint (x, height, z before the turn)}. Only
    /// "size" is needed by procgen.gd (mass / color / model / y are not used there).</summary>
    public sealed record CcKind(Vector3 Size);

    /// <summary>
    /// games/critter_court/procgen.gd, part A (card L1-20a): constants (procgen.gd:28-61), court geometry, footprints,
    /// the Pen fence, mirroring and RED's half generator. Part B (CritterCourtProcgen.B.cs, card L1-20b): the walk
    /// validator check() and generate().
    /// </summary>
    public static partial class CritterCourtProcgen
    {
        // (copies of game.gd's court constants: cc_procgen checks they still agree)

        /// <summary>procgen.gd:28-32 SIZES: one row per court size.</summary>
        public static readonly CcSize[] Sizes =
        {
            new CcSize(9.0, 7.0, 2, 4.0),
            new CcSize(12.0, 9.0, 4, 5.0),
            new CcSize(15.0, 11.0, 6, 6.0),
        };

        /// <summary>procgen.gd:33 EDGE_Z.</summary>
        public const double EdgeZ = -11.0;

        /// <summary>procgen.gd:34 GOLD_X.</summary>
        public const double GoldX = 2.6;

        /// <summary>procgen.gd:35 PEN (float32, like Godot's Vector3).</summary>
        public static readonly Vector3 Pen = new Vector3(0f, 0f, -20f);

        /// <summary>procgen.gd:36 MUD_R.</summary>
        public const double MudR = 9.5;

        /// <summary>procgen.gd:38 BODY: validator body radius (animal capsule 0.42).</summary>
        public const double Body = 0.45;

        /// <summary>procgen.gd:39 CELL.</summary>
        public const double Cell = 0.25;

        /// <summary>procgen.gd:40 NET_GAP: pieces keep this far from the net (x = 0).</summary>
        public const double NetGap = 1.25;

        /// <summary>procgen.gd:41-42 EDGE_GAP: ...and from the hedges (both multiples of 0.25: every position is exact
        /// in float32, so a Vector2 / Vector3 copy of a piece is still its exact mirror).</summary>
        public const double EdgeGap = 1.25;

        /// <summary>procgen.gd:43 PIECE_GAP: between two pieces.</summary>
        public const double PieceGap = 1.4;

        /// <summary>procgen.gd:44 GOLD_GAP.</summary>
        public const double GoldGap = 1.0;

        /// <summary>procgen.gd:45 JITTER: round_spawn's random x.</summary>
        public const double Jitter = 0.6;

        /// <summary>procgen.gd:46 TRIES.</summary>
        public const int Tries = 30;

        /// <summary>procgen.gd:47 PLACE_TRIES.</summary>
        public const int PlaceTries = 60;

        /// <summary>procgen.gd:48 COUNTS.</summary>
        public static readonly int[][] Counts = { new[] { 2, 3 }, new[] { 3, 4 }, new[] { 3, 5 } };

        /// <summary>procgen.gd:49 TEAM_MAX: team sizes checked per court size (spawn lines).</summary>
        public static readonly int[] TeamMax = { 4, 6, 8 };

        /// <summary>procgen.gd:50 YAW_JIT: radians (~14 degrees).</summary>
        public const double YawJit = 0.25;

        /// <summary>procgen.gd:53-59 KINDS: the pieces (footprint size before the turn). Only "size" is needed here;
        /// mass / color / model / y are not used by procgen.gd. Looked up by kind, never iterated (KIND_LIST is the
        /// order), so a plain Dictionary.</summary>
        public static readonly Dictionary<string, CcKind> Kinds = new Dictionary<string, CcKind>
        {
            { "bush", new CcKind(new Vector3(2.0f, 1.0f, 0.6f)) },
            { "chair", new CcKind(new Vector3(0.75f, 0.85f, 1.4f)) },
            { "shrub", new CcKind(new Vector3(1.1f, 0.95f, 1.1f)) },
            { "logs", new CcKind(new Vector3(1.8f, 0.8f, 1.0f)) },
            { "crate", new CcKind(new Vector3(1.0f, 1.0f, 1.0f)) },
        };

        /// <summary>procgen.gd:60 KIND_LIST.</summary>
        public static readonly string[] KindList = { "bush", "chair", "shrub", "logs", "crate" };

        /// <summary>procgen.gd:61 KIND_W.</summary>
        public static readonly double[] KindW = { 3.0, 2.0, 3.0, 2.0, 2.0 };

        /// <summary>procgen.gd:64-65 side: -1.0 for team 0, else 1.0.</summary>
        public static double Side(int t) => t == 0 ? -1.0 : 1.0;

        /// <summary>procgen.gd:68-76 geom. SIZES is indexed with clampi(size_i, 0, 2) but TEAM_MAX with size_i
        /// itself (as written).</summary>
        public static CcGeom Geom(int sizeI)
        {
            CcSize s = Sizes[Math.Clamp(sizeI, 0, Sizes.Length - 1)];
            double hx = s.Hx;
            double hz = s.Hz;
            double row = TeamMax[sizeI] > 6 ? 1.5 : 0.0;
            double sx = hx * 0.55;
            return new CcGeom
            {
                I = sizeI,
                Hx = hx,
                Hz = hz,
                Cz = EdgeZ + hz,
                Gold = (int)s.Gold,
                Band = new Vector2((float)(sx - row - Jitter - Body - 0.1), (float)(sx + row + Jitter + Body + 0.1)),
            };
        }

        /// <summary>procgen.gd:79-85 spawns: spawn centres (x, z) of team t with n players.</summary>
        public static List<Vector2> Spawns(CcGeom g, int t, int n)
        {
            var outp = new List<Vector2>();
            for (int k = 0; k < n; k++)
            {
                double z = g.Cz + ((k + 0.5) / n * 2.0 - 1.0) * (g.Hz - 1.5);
                double row = n <= 6 ? 0.0 : (k % 2 == 0 ? 1.5 : -1.5);
                outp.Add(new Vector2((float)(Side(t) * (g.Hx * 0.55 + row)), (float)z));
            }
            return outp;
        }

        /// <summary>procgen.gd:89-95 golds: golden rockets (x, z) of team t. `n / 2` is int division (the loop
        /// count), `n / 4.0` and `maxf(n / 2.0, 1.0)` are double.</summary>
        public static List<Vector2> Golds(CcGeom g, int t)
        {
            var outp = new List<Vector2>();
            int n = g.Gold;
            for (int k = 0; k < n / 2; k++)
            {
                double z = g.Cz + (k + 0.5 - n / 4.0) * (g.Hz * 1.6 / Math.Max(n / 2.0, 1.0));
                outp.Add(new Vector2((float)(Side(t) * GoldX), (float)z));
            }
            return outp;
        }

        /// <summary>procgen.gd:99-101 landing: the three comeback / sprinkler points (x, z).</summary>
        public static List<Vector2> Landing(CcGeom g, int t)
        {
            double x = Side(t) * g.Hx * 0.5;
            return new List<Vector2>
            {
                new Vector2((float)x, (float)(g.Cz - 2.0)),
                new Vector2((float)x, (float)g.Cz),
                new Vector2((float)x, (float)(g.Cz + 2.0)),
            };
        }

        /// <summary>procgen.gd:105-111 classic: the seed-0 set.</summary>
        public static List<CcItem> Classic(CcGeom g)
        {
            var outp = new List<CcItem>();
            for (int t = 0; t < 2; t++)
            {
                foreach (double k in new[] { -1.0, 1.0 })
                    outp.Add(new CcItem("bush", Side(t) * g.Hx * 0.45, g.Cz + k * g.Hz * 0.45, Math.PI * 0.5));
                outp.Add(new CcItem("chair", Side(t) * g.Hx * 0.72, g.Cz, Side(t) * Math.PI * 0.5));
            }
            return outp;
        }

        /// <summary>procgen.gd:115-119 rect_of: the item's footprint AABB (x, z). s is a float32 Vector3, c / n are
        /// double cos / sin, e is a float32 Vector2, and the Rect2 math is float32.</summary>
        public static Rect2 RectOf(CcItem it)
        {
            Vector3 s = Kinds[it.K].Size;
            double c = Math.Cos(it.Yaw);
            double n = Math.Sin(it.Yaw);
            var e = new Vector2(
                (float)(Math.Abs(s.X * 0.5 * c) + Math.Abs(s.Z * 0.5 * n)),
                (float)(Math.Abs(s.X * 0.5 * n) + Math.Abs(s.Z * 0.5 * c)));
            return new Rect2(new Vector2((float)it.X, (float)it.Z) - e, e * 2f);
        }

        /// <summary>procgen.gd:137-152 fence_boxes (uses Seeded.mirror_x / yaw_mirror_x, seeded.gd:142-178). Built
        /// for x &gt;= 0 and mirrored, so the grid stays exactly symmetric; a mirrored box only when |c.x| &gt; 0.001.</summary>
        public static List<CcBox> FenceBoxes()
        {
            var outp = new List<CcBox>();
            var right = new List<CcBox>();
            foreach (int a in new[] { 0, 1, 2, 3 })
            {
                double ang = GdMath.TAU * a / 12.0;
                Vector3 p = Pen + new Vector3((float)Math.Cos(ang), 0f, (float)Math.Sin(ang)) * (float)(MudR + 0.3);
                if (p.Z + 2.6 < EdgeZ)
                    continue;
                right.Add(new CcBox { C = new Vector2(p.X, p.Z), S = new Vector2(5.2f, 0.6f), Yaw = -ang + Math.PI * 0.5 });
            }
            foreach (CcBox b in right)
            {
                outp.Add(b);
                if (Math.Abs(b.C.X) > 0.001)
                    outp.Add(new CcBox { C = Seeded.MirrorX(b.C), S = b.S, Yaw = Seeded.YawMirrorX(b.Yaw) });
            }
            return outp;
        }

        /// <summary>procgen.gd:176-181 mirrored: RED's half (copied) + its mirror, in that order. The mirror's x went
        /// through Seeded.mirror_x(Vector3), so it is a float32 value stored back in the double X; z is the original
        /// double; yaw = -yaw.</summary>
        public static List<CcItem> Mirrored(IReadOnlyList<CcItem> half)
        {
            var outp = new List<CcItem>(half.Count * 2);
            foreach (CcItem it in half)
                outp.Add(new CcItem(it.K, it.X, it.Z, it.Yaw));
            foreach (CcItem it in half)
            {
                Vector3 m = Seeded.MirrorX(new Vector3((float)it.X, 0f, (float)it.Z));
                outp.Add(new CcItem(it.K, m.X, it.Z, Seeded.YawMirrorX(it.Yaw)));
            }
            return outp;
        }

        /// <summary>procgen.gd:185-247 _half (with _gap :123-126, _pt_gap :129-132, _box_rect :250-255): RED's pieces
        /// drawn from r; an EMPTY list if they don't fit. Draw order per try: kind (PickWeighted), then Chance(0.5)
        /// and F (both always drawn), then u, then z (OnGrid).</summary>
        public static List<CcItem> Half(Seeded r, CcGeom g)
        {
            double hx = g.Hx;
            double hz = g.Hz;
            Vector2 band = g.Band;
            int[] cnt = Counts[g.I];
            int n = r.I(cnt[0], cnt[1]);
            List<Vector2> gl = Golds(g, 0);
            var fence = new List<Rect2>();
            foreach (CcBox b in FenceBoxes())
                fence.Add(BoxRect(b));
            var outp = new List<CcItem>();
            var rects = new List<Rect2>();
            int front = 0;
            int back = 0;
            for (int k = 0; k < n; k++)
            {
                bool placed = false;
                for (int t = 0; t < PlaceTries; t++)
                {
                    string kind = KindList[r.PickWeighted(KindW)];
                    double yaw = (r.Chance(0.5) ? Math.PI * 0.5 : 0.0) + r.F((float)-YawJit, (float)YawJit);
                    double u = r.OnGrid(NetGap, hx - EdgeGap, 0.25);
                    double z = r.OnGrid(EdgeZ + EdgeGap, EdgeZ + hz * 2.0 - EdgeGap, 0.25);
                    // the last pieces fill whichever zone is still empty
                    string need = "";
                    if (k == n - 1 && front == 0)
                        need = "front";
                    else if (k == n - 1 && back == 0)
                        need = "back";
                    else if (k == n - 2 && front == 0 && back == 0)
                        need = "front";
                    var it = new CcItem(kind, -u, z, yaw);
                    Rect2 rc = RectOf(it);
                    double umin = -rc.End.X;
                    double umax = -rc.Position.X;
                    if (umin < NetGap || umax > hx - EdgeGap || rc.Position.Y < EdgeZ + EdgeGap || rc.End.Y > EdgeZ + hz * 2.0 - EdgeGap)
                        continue;
                    if (umax > band.X && umin < band.Y)
                        continue;
                    bool isFront = umax <= band.X;
                    if (need == "front" && !isFront || need == "back" && isFront)
                        continue;
                    bool ok = true;
                    foreach (Vector2 p in gl)
                    {
                        if (PtGap(rc, p) < GoldGap)
                            ok = false;
                    }
                    foreach (Rect2 fr in fence)
                    {
                        if (Gap(rc, fr) < Body * 2.0)
                            ok = false;
                    }
                    foreach (Rect2 o in rects)
                    {
                        if (Gap(rc, o) < PieceGap)
                            ok = false;
                    }
                    if (!ok)
                        continue;
                    outp.Add(it);
                    rects.Add(rc);
                    if (isFront)
                        front++;
                    else
                        back++;
                    placed = true;
                    break;
                }
                if (!placed)
                    return new List<CcItem>();
            }
            return outp;
        }

        /// <summary>procgen.gd:123-126 _gap: the distance between two footprint rects (Vector2(gx, gz).length() is
        /// float32 math, as in Godot).</summary>
        static double Gap(Rect2 a, Rect2 b)
        {
            double gx = Math.Max(Math.Max((double)a.Position.X - b.End.X, (double)b.Position.X - a.End.X), 0.0);
            double gz = Math.Max(Math.Max((double)a.Position.Y - b.End.Y, (double)b.Position.Y - a.End.Y), 0.0);
            return new Vector2((float)gx, (float)gz).LengthGd();
        }

        /// <summary>procgen.gd:129-132 _pt_gap: the distance from a point to a footprint rect (float32 length).</summary>
        static double PtGap(Rect2 r, Vector2 p)
        {
            double gx = Math.Max(Math.Max((double)r.Position.X - p.X, (double)p.X - r.End.X), 0.0);
            double gz = Math.Max(Math.Max((double)r.Position.Y - p.Y, (double)p.Y - r.End.Y), 0.0);
            return new Vector2((float)gx, (float)gz).LengthGd();
        }

        /// <summary>procgen.gd:250-255 _box_rect: a fence box's footprint AABB (same float pattern as rect_of, but
        /// the size is a Vector2 and the centre is b.C).</summary>
        static Rect2 BoxRect(CcBox b)
        {
            Vector2 s = b.S;
            double c = Math.Cos(b.Yaw);
            double n = Math.Sin(b.Yaw);
            var e = new Vector2(
                (float)(Math.Abs(s.X * 0.5 * c) + Math.Abs(s.Y * 0.5 * n)),
                (float)(Math.Abs(s.X * 0.5 * n) + Math.Abs(s.Y * 0.5 * c)));
            return new Rect2(b.C - e, e * 2f);
        }
    }
}