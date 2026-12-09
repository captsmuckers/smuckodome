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
        // procgen.gd:22-50
        public const double Block = 12.0;
        public const double Alley = 1.2;               // the narrowest gap between two buildings (a body is 0.76 m wide)
        public const double WalkHalf = 4.4;            // half a block's sidewalk square (BLOCK - 3.2) / 2: buildings stay on it
        public static readonly Vector3 KaijuSpawn = new Vector3(0, 1, -26);
        public static readonly double[] Streets = { -30.0, -18.0, -6.0, 6.0, 18.0, 30.0 };
        public static readonly Rgba[] Tints =
        {
            new Rgba(0.78f, 0.62f, 0.42f), new Rgba(0.7f, 0.55f, 0.38f), new Rgba(0.82f, 0.78f, 0.7f),
            new Rgba(0.72f, 0.74f, 0.78f), new Rgba(0.85f, 0.7f, 0.55f), new Rgba(0.6f, 0.66f, 0.72f),
        };
        public const double TowerH = 10.5;
        public static readonly Rgba TowerTint = new Rgba(0.75f, 0.75f, 0.8f);
        public const long ClassicRng = 7041;
        public const double ClassicSpread = 16.0;     // two kaiju: this far apart along their edge (classic)
        public const double GenSpread = 12.0;         // (generated: +-6 m, the streets either side of the spawn block: never in a building)

        public const int Attempts = 10;
        public const double BodyR = 0.38;             // the walk check's body radius (a player is 0.76 m wide)
        public const double Cell = 0.25;
        public static readonly Rect2 Grid = new Rect2(-33.125f, -33.125f, 66.25f, 66.25f);   // the base board; cell centres on multiples of 0.25 m
        public const double TotalTol = 0.08;          // the city's total value within +-8% of the classic city's
        public const double NearR = 15.0;             // "near the kaiju": footprint within this of its spawn
        public const double NearCap = 1.1;            // ... and the value there at most this x the classic city's
        public const int Spacing = 2;                 // SMUCKO TOWER and the parks: at least this many blocks apart (Chebyshev)
        public const double SpawnClear = 0.5;         // no building footprint this close to a kaiju spawn spot
        public static readonly string[] Types = { "cluster", "long", "office", "parking" };
        public static readonly double[] TypeW = { 0.6, 0.22, 0.1, 0.08 };   // (mostly clusters: the city keeps about as many buildings to knock down)
        public const int MaxLots = 2;
        public static readonly double[] Trim = { 0.85, 1.15 };       // generated heights are scaled (within this) toward the classic total
        public const double HitsTol = 0.12;           // the city's hit points (blows to flatten it all) within +-12% of the classic city's
        public const double BigHp = 10.24;            // a long building or an office takes as many blows as the classic 3.2 x 3.2 m buildings

        // procgen.gd:52 static var _classic := {}
        static SentaiLayout? _classic;

        /// <summary>procgen.gd:81-117 classic: the classic city, draw for draw (GodotRng seed 7041), built once and
        /// cached (procgen.gd:52 _classic): every call returns the same object.</summary>
        public static SentaiLayout Classic()
        {
            if (_classic != null)
                return _classic;
            var blocks = new List<SentaiBlock>();
            var bld = new List<SentaiBuilding>();
            var rng = new GodotRng(ClassicRng);
            for (int bx = -2; bx <= 2; bx++)
            {
                for (int bz = -2; bz <= 2; bz++)
                {
                    var c = new Vector3((float)(bx * Block), 0, (float)(bz * Block));
                    int bi = blocks.Count;
                    if (bx == 0 && bz == 0)
                    {
                        blocks.Add(new SentaiBlock { B = new Vector2I(bx, bz), T = "plaza" });
                        continue;
                    }
                    if ((bx == -1 && bz == 1) || (bx == 2 && bz == -1))
                    {
                        blocks.Add(new SentaiBlock { B = new Vector2I(bx, bz), T = "park" });
                        continue;
                    }
                    if (bx == 1 && bz == -1)
                    {
                        blocks.Add(new SentaiBlock { B = new Vector2I(bx, bz), T = "tower" });
                        bld.Add(new SentaiBuilding
                        {
                            At = c,
                            S = new Vector3(6.0f, (float)TowerH, 6.0f),
                            Tint = TowerTint,
                            Kind = "tower",
                            Blk = bi,
                            Hp = Bhp(TowerH),
                        });
                        continue;
                    }
                    blocks.Add(new SentaiBlock { B = new Vector2I(bx, bz), T = "cluster" });
                    for (int lx = -1; lx <= 1; lx += 2)
                    {
                        for (int lz = -1; lz <= 1; lz += 2)
                        {
                            float fpX = rng.RandfRange(2.6f, 3.8f);
                            float fpZ = rng.RandfRange(2.6f, 3.8f);
                            double h = rng.RandfRange(2.0f, 7.0f) * (Math.Abs(bx) + Math.Abs(bz) <= 2 ? 1.25 : 1.0);
                            // (2026-12-05: centred 2.2 m out, the wide ones left alleys as narrow as 0.6 m between a block's
                            // four buildings, narrower than a body (0.76 m): a launcher could knock the small kaiju into the
                            // middle of a block where nobody could walk in or out. A wide building now sits further out, so
                            // every alley is at least ALLEY wide; its outer wall still ends on the block's sidewalk.)
                            var at = c + new Vector3(
                                (float)(lx * Math.Max(2.2, (Alley + fpX) * 0.5)), 0,
                                (float)(lz * Math.Max(2.2, (Alley + fpZ) * 0.5)));
                            var tint = Tints[(int)(rng.Randi() % 6u)];
                            bld.Add(new SentaiBuilding
                            {
                                At = at,
                                S = new Vector3(fpX, (float)h, fpZ),
                                Tint = tint,
                                Kind = "b",
                                Blk = bi,
                                Hp = Bhp(h),
                            });
                        }
                    }
                }
            }
            var L = new SentaiLayout
            {
                Seed = 0,
                Attempt = 0,
                Fallback = false,
                Rot = 0,
                Spawn = KaijuSpawn,
                Spread = ClassicSpread,
                Blocks = blocks,
                Bld = bld,
                Fails = new GdDict<string, int>(),
            };
            Finish(L);
            _classic = L;
            return L;
        }

        /// <summary>procgen.gd:121-217 _gen: the city for seed s, attempt a (before check()).</summary>
        public static SentaiLayout Gen(long s, int a)
        {
            var P = new Seeded(s, new object[] { "plan", a });
            int rot = P.I(0, 3);
            Vector3 spawn = Seeded.RotateN(KaijuSpawn, rot, 4);
            Vector2I sb = BlockOf(spawn);
            var cells = new List<Vector2I>();
            for (int bx = -2; bx <= 2; bx++)
                for (int bz = -2; bz <= 2; bz++)
                    if (bx != 0 || bz != 0)
                        cells.Add(new Vector2I(bx, bz));
            var towerCells = new List<Vector2I>();
            foreach (var b in cells)
                if (b != sb)
                    towerCells.Add(b);
            Vector2I tower = P.Pick(towerCells);
            var parks = new List<Vector2I>();
            for (int n = 0; n < 2; n++)
            {
                var ok = new List<Vector2I>();
                foreach (var b in cells)
                    if (b != sb && Cheb(b, tower) >= Spacing && AllParksFar(parks, b))
                        ok.Add(b);
                if (ok.Count == 0)
                {
                    ok = new List<Vector2I>();
                    foreach (var b in cells)
                        if (b != sb && b != tower && !parks.Contains(b))
                            ok.Add(b);
                }
                parks.Add(P.Pick(ok));
            }
            var blocks = new List<SentaiBlock>();
            int lots = 0;
            for (int bx = -2; bx <= 2; bx++)
            {
                for (int bz = -2; bz <= 2; bz++)
                {
                    var b = new Vector2I(bx, bz);
                    string t;
                    if (b == Vector2I.Zero)
                        t = "plaza";
                    else if (b == tower)
                        t = "tower";
                    else if (parks.Contains(b))
                        t = "park";
                    else if (b == sb)   // (the kaiju's spawn block: one with a clear middle)
                        t = P.Chance(0.25) ? "parking" : "cluster";
                    else
                        t = Types[P.PickWeighted(TypeW)];
                    if (t == "parking")
                    {
                        if (lots >= MaxLots)
                            t = "cluster";
                        else
                            lots++;
                    }
                    blocks.Add(new SentaiBlock { B = b, T = t });
                }
            }
            var bld = new List<SentaiBuilding>();
            for (int bi = 0; bi < blocks.Count; bi++)
            {
                var b = blocks[bi].B;
                string t = blocks[bi].T;
                var c = new Vector3((float)(b.X * Block), 0, (float)(b.Y * Block));
                var B = new Seeded(s, new object[] { "block", b.X, b.Y, a });
                double near = Math.Abs(b.X) + Math.Abs(b.Y) <= 2 ? 1.25 : 1.0;
                switch (t)
                {
                    case "tower":
                        bld.Add(new SentaiBuilding
                        {
                            At = c,
                            S = new Vector3(6.0f, (float)TowerH, 6.0f),
                            Tint = TowerTint,
                            Kind = "tower",
                            Blk = bi,
                        });
                        break;
                    case "cluster":
                        {
                            for (int lx = -1; lx <= 1; lx += 2)
                            {
                                for (int lz = -1; lz <= 1; lz += 2)
                                {
                                    float fpX = B.F(2.6f, 3.8f);
                                    float fpZ = B.F(2.6f, 3.8f);
                                    double h = B.F(2.0f, 7.0f) * near;
                                    var at = c + new Vector3(
                                        (float)(lx * Math.Max(2.2, (Alley + fpX) * 0.5)), 0,
                                        (float)(lz * Math.Max(2.2, (Alley + fpZ) * 0.5)));
                                    bld.Add(new SentaiBuilding
                                    {
                                        At = at,
                                        S = new Vector3(fpX, (float)h, fpZ),
                                        Tint = B.Pick(Tints),
                                        Kind = "b",
                                        Blk = bi,
                                    });
                                }
                            }
                        }
                        break;
                    case "long":   // two long buildings side by side, an alley between them
                        {
                            bool alongX = B.Chance(0.5);
                            for (int side = -1; side <= 1; side += 2)
                            {
                                float wd = B.F(2.6f, 3.6f);
                                float ln = B.F(6.4f, (float)(WalkHalf * 2.0));
                                double sl = B.F(-1.0f, 1.0f) * (WalkHalf * 2.0 - ln) * 0.5;
                                double h = B.F(2.5f, 6.0f) * near;
                                double off = side * Math.Max(2.2, (Alley + wd) * 0.5);
                                var at = c + (alongX ? new Vector3((float)sl, 0, (float)off) : new Vector3((float)off, 0, (float)sl));
                                var sz = alongX ? new Vector3(ln, (float)h, wd) : new Vector3(wd, (float)h, ln);
                                bld.Add(new SentaiBuilding
                                {
                                    At = at,
                                    S = sz,
                                    Tint = B.Pick(Tints),
                                    Kind = "b",
                                    Big = true,
                                    Blk = bi,
                                });
                            }
                        }
                        break;
                    case "office":   // one big block of an office
                        {
                            float fx = B.F(5.2f, 7.0f);
                            float fz = B.F(5.2f, 7.0f);
                            double h = B.F(5.0f, 8.5f) * (near > 1.0 ? 1.1 : 1.0);
                            var at = c + new Vector3(
                                (float)(B.F(-1.0f, 1.0f) * (WalkHalf * 2.0 - fx) * 0.5), 0,
                                (float)(B.F(-1.0f, 1.0f) * (WalkHalf * 2.0 - fz) * 0.5));
                            bld.Add(new SentaiBuilding
                            {
                                At = at,
                                S = new Vector3(fx, (float)h, fz),
                                Tint = B.Pick(Tints),
                                Kind = "b",
                                Big = true,
                                Blk = bi,
                            });
                        }
                        break;
                    case "parking":   // a car park: the attendant's booth in one corner (the lot is paint)
                        {
                            float cornerX = B.Pick(new float[] { -1.0f, 1.0f });
                            float cornerZ = B.Pick(new float[] { -1.0f, 1.0f });
                            blocks[bi].Lot = B.Chance(0.5);   // (stripes along x or z)
                            bld.Add(new SentaiBuilding
                            {
                                At = c + new Vector3(cornerX * 3.0f, 0, cornerZ * 3.0f),
                                S = new Vector3(2.0f, 2.4f, 1.6f),
                                Tint = B.Pick(Tints),
                                Kind = "booth",
                                Blk = bi,
                            });
                        }
                        break;
                }
            }
            // Height trim: scale the ordinary buildings so the city's value lands near the classic city's (sizes and
            // block types stay; the tower and the booths keep theirs).
            double fixedSum = 0.0;
            double scal = 0.0;
            foreach (var e in bld)
            {
                if (e.Kind == "b")
                    scal += Value(e.S);
                else
                    fixedSum += Value(e.S);
            }
            double f = GdMath.Clamp((Classic().Total - fixedSum) / Math.Max(scal, 0.001), Trim[0], Trim[1]);
            foreach (var e in bld)
            {
                if (e.Kind == "b")
                {
                    var sz = e.S;
                    e.S = new Vector3(sz.X, (float)(sz.Y * f), sz.Z);
                }
            }
            foreach (var e in bld)
            {
                var sz = e.S;
                e.Hp = e.Big ? (int)GdMath.RoundI((double)Bhp(sz.Y) * sz.X * sz.Z / BigHp) : Bhp(sz.Y);
            }
            var L = new SentaiLayout
            {
                Seed = s,
                Attempt = a,
                Fallback = false,
                Rot = rot,
                Spawn = spawn,
                Spread = GenSpread,
                Blocks = blocks,
                Bld = bld,
                Fails = new GdDict<string, int>(),
                Trim = f,
            };
            Finish(L);
            return L;
        }

        static bool AllParksFar(List<Vector2I> parks, Vector2I b)
        {
            foreach (var q in parks)
                if (Cheb(b, q) < Spacing)
                    return false;
            return true;
        }

        /// <summary>procgen.gd:221-237 _finish: total, near, hits and hash (Seeded.LayoutHash of the key array).</summary>
        public static void Finish(SentaiLayout L)
        {
            double total = 0.0;
            double near = 0.0;
            int hits = 0;
            foreach (var e in L.Bld)
            {
                double v = Value(e.S);
                total += v;
                hits += e.Hp;
                if (Fdist(e.At, e.S, L.Spawn) < NearR)
                    near += v;
            }
            L.Total = total;
            L.Near = near;
            L.Hits = hits;
            var key = new List<object?> { L.Seed, (long)L.Attempt, (long)L.Rot, L.Spawn, L.Spread };
            foreach (var b in L.Blocks)
                key.Add(new List<object?> { b.B, b.T, b.Lot });
            foreach (var e in L.Bld)
                key.Add(new List<object?> { e.At, e.S, e.Tint, e.Kind, (long)e.Blk, (long)e.Hp });
            L.Hash = Seeded.LayoutHash(key);
        }

        /// <summary>procgen.gd:346-350 spawn_spots.</summary>
        public static List<Vector3> SpawnSpots(SentaiLayout L)
        {
            var outList = new List<Vector3> { L.Spawn };
            for (int k = 0; k < 2; k++)
                outList.Add(SpawnAt(L, k, 2));
            return outList;
        }

        /// <summary>procgen.gd:354-356 spawn_at (Seeded.rotate_n, seeded.gd:188-210).</summary>
        public static Vector3 SpawnAt(SentaiLayout L, int k, int n)
        {
            double x = (k - (n - 1) * 0.5) * L.Spread;
            Vector3 off = Seeded.RotateN(new Vector3((float)x, 0, 0), L.Rot, 4);
            return L.Spawn + off;
        }

        /// <summary>procgen.gd:361-362 bhp.</summary>
        public static int Bhp(double h) => 2 + (int)(h / 3.5);

        /// <summary>procgen.gd:365-366 value.</summary>
        public static double Value(Vector3 s) => (double)s.Y * ((double)s.X * s.Z) / 10.0;

        /// <summary>procgen.gd:369-370 block_of.</summary>
        public static Vector2I BlockOf(Vector3 p) => new Vector2I((int)GdMath.RoundI(p.X / Block), (int)GdMath.RoundI(p.Z / Block));

        /// <summary>procgen.gd:373-374 block_center.</summary>
        public static Vector3 BlockCenter(Vector2I b) => new Vector3((float)(b.X * Block), 0, (float)(b.Y * Block));

        /// <summary>procgen.gd:377-378 cheb.</summary>
        public static int Cheb(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

        /// <summary>procgen.gd:382-385 fdist.</summary>
        public static double Fdist(Vector3 at, Vector3 s, Vector3 p)
        {
            double dx = Math.Max(0.0, Math.Abs((double)p.X - at.X) - s.X * 0.5);
            double dz = Math.Max(0.0, Math.Abs((double)p.Z - at.Z) - s.Z * 0.5);
            return new Vector2((float)dx, (float)dz).LengthGd();
        }

        /// <summary>procgen.gd:389-392 gap.</summary>
        public static double Gap(Vector3 a, Vector3 sa, Vector3 b, Vector3 sb)
        {
            double gx = Math.Max(0.0, Math.Abs((double)a.X - b.X) - ((double)sa.X + sb.X) * 0.5);
            double gz = Math.Max(0.0, Math.Abs((double)a.Z - b.Z) - ((double)sa.Z + sb.Z) * 0.5);
            return new Vector2((float)gx, (float)gz).LengthGd();
        }
    }
}