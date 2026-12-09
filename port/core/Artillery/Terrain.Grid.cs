using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>
    /// games/artillery/terrain.gd: the destructible terrain, a 2D density grid in the x-y plane (terrain.gd:1-12).
    /// Cells are <see cref="Cell"/> m square; <see cref="D"/> holds a density byte per cell (0 = air, 255 = solid, the
    /// surface is where it crosses <see cref="Solid"/>); <see cref="M"/> a material byte (SOIL / ROCK / STEEL, plus the
    /// SCORCH flag). World: x from 0 to WidthM(), y from 0 (seabed) up.
    /// This file (card L1-08a): the grid, sampling, stamps, chunks, hashes, the hand-built test map, top_at / top_y.
    /// Terrain.Gen.cs (card L1-08b): generate(), the seeded island generator, noise, stand spots, spawns.
    /// Not ported: pack()/unpack() (terrain.gd:239-251, deflate transfer): engine/network code, phase 6.
    /// </summary>
    public sealed partial class Terrain
    {
        public const double Cell = 0.25;    // terrain.gd:16
        public const double Inv = 4.0;      // :17 (1 / CELL)
        public const int Chunk = 64;        // :18 cells per chunk side (16 m)
        public const int Solid = 128;       // :19
        public const int Soil = 0;          // :20
        public const int Rock = 1;          // :21
        public const int Steel = 2;         // :22
        public const int MatMask = 3;       // :23
        public const int Scorch = 16;       // :24 flag: a blast's rim
        public const double RockK = 0.55;   // :25 a blast cuts rock to this share of its radius
        public const double Sea0 = 6.0;     // :26 the sea's starting level (m)
        public const double HeightM = 64.0; // :27

        /// <summary>terrain.gd:29 cells across.</summary>
        public int W;
        /// <summary>terrain.gd:30 cells up.</summary>
        public int H;
        /// <summary>terrain.gd:31 density per cell, index j * W + i.</summary>
        public byte[] D = new byte[0];
        /// <summary>terrain.gd:32 material per cell.</summary>
        public byte[] M = new byte[0];
        /// <summary>terrain.gd:33 last terrain event applied.</summary>
        public long Seq;
        public string MapId = "";   // :34
        public long SeedN;          // :35
        public int Squads;          // :36

        /// <summary>terrain.gd:39-48 setup: an all-air, all-SOIL grid of wc x hc cells; seq = 0.</summary>
        public void Setup(int wc, int hc)
        {
            W = wc;
            H = hc;
            D = new byte[W * H];   // d.fill(0): air
            M = new byte[W * H];   // m.fill(SOIL): SOIL is 0
            Seq = 0;
        }

        /// <summary>terrain.gd:51-52 width_m.</summary>
        public double WidthM() => W * Cell;

        /// <summary>terrain.gd:55-56 height_m (renamed: the constant HEIGHT_M is <see cref="HeightM"/>).</summary>
        public double HeightMeters() => H * Cell;

        /// <summary>terrain.gd:59-60 chunks_x (int division).</summary>
        public int ChunksX() => (W + Chunk - 1) / Chunk;

        /// <summary>terrain.gd:63-64 chunks_y.</summary>
        public int ChunksY() => (H + Chunk - 1) / Chunk;

        /// <summary>terrain.gd:67-70 dens: 0 outside the grid.</summary>
        public int Dens(int i, int j)
        {
            if (i < 0 || j < 0 || i >= W || j >= H)
                return 0;
            return D[j * W + i];
        }

        /// <summary>terrain.gd:73-76 mat: SOIL outside the grid (the raw byte, SCORCH flag included).</summary>
        public int Mat(int i, int j)
        {
            if (i < 0 || j < 0 || i >= W || j >= H)
                return Soil;
            return M[j * W + i];
        }

        /// <summary>terrain.gd:80-94 sample: the density field at a point (bilinear between cell centres), 0..255.</summary>
        public double Sample(double x, double y)
        {
            double fx = x * Inv - 0.5;
            double fy = y * Inv - 0.5;
            int i0 = (int)Math.Floor(fx);
            int j0 = (int)Math.Floor(fy);
            double tx = fx - i0;
            double ty = fy - j0;
            if (i0 < 0 || j0 < 0 || i0 + 1 >= W || j0 + 1 >= H)
            {
                double a = Dens(i0, j0);
                double b = Dens(i0 + 1, j0);
                double c = Dens(i0, j0 + 1);
                double e = Dens(i0 + 1, j0 + 1);
                return GdMath.Lerp(GdMath.Lerp(a, b, tx), GdMath.Lerp(c, e, tx), ty);
            }
            int k = j0 * W + i0;
            return GdMath.Lerp(GdMath.Lerp(D[k], D[k + 1], tx), GdMath.Lerp(D[k + W], D[k + W + 1], tx), ty);
        }

        /// <summary>terrain.gd:97-98 solid (the method; the constant SOLID is <see cref="Solid"/>).</summary>
        public bool IsSolid(double x, double y) => Sample(x, y) >= Solid;

        /// <summary>terrain.gd:102-105 normal: outward surface normal from the density gradient (a Vector2: float32 math).
        /// Flat field: Vector2.UP, which in Godot is (0, -1) (2D y-down convention; here y is up, so it points into the ground:
        /// GODOT-BUG? kept as is).</summary>
        public Vector2 Normal(double x, double y)
        {
            const double e = 0.3;
            var n = new Vector2((float)(Sample(x - e, y) - Sample(x + e, y)), (float)(Sample(x, y - e) - Sample(x, y + e)));
            return n.LengthGd() > 0.001 ? n.Normalized() : new Vector2(0, -1);
        }

        /// <summary>terrain.gd:111-140 crater_q: blast a round hole, centre (qx, qy) and radius qr in 1/16 m.
        /// Returns the chunk ids it touched.</summary>
        public List<int> CraterQ(int qx, int qy, int qr)
        {
            double r = qr / 16.0;
            double cx = qx / 16.0;
            double cy = qy / 16.0;
            int i0 = Math.Max(0, (int)Math.Floor((cx - r - 0.5) * Inv));
            int i1 = Math.Min(W - 1, (int)Math.Ceiling((cx + r + 0.5) * Inv));
            int j0 = Math.Max(0, (int)Math.Floor((cy - r - 0.5) * Inv));
            int j1 = Math.Min(H - 1, (int)Math.Ceiling((cy + r + 0.5) * Inv));
            if (i0 > i1 || j0 > j1)
                return new List<int>();
            for (int j = j0; j <= j1; j++)
            {
                int my = j * 4 + 2 - qy;
                int row = j * W;
                for (int i = i0; i <= i1; i++)
                {
                    int k = row + i;
                    int cur = D[k];
                    if (cur == 0)
                        continue;
                    int mt = M[k] & MatMask;
                    if (mt == Steel)
                        continue;
                    int mx = i * 4 + 2 - qx;
                    double dist = Math.Sqrt((double)(mx * mx + my * my)) / 16.0;
                    double rr = r * (mt == Rock ? RockK : 1.0);
                    int f = (int)GdMath.Clamp(128.0 + (dist - rr) * 512.0, 0.0, 255.0);
                    if (f < cur)
                        D[k] = (byte)f;
                    if (dist < rr + 0.75)
                        M[k] = (byte)(M[k] | Scorch);
                }
            }
            return ChunksIn(i0, j0, i1, j1);
        }

        /// <summary>terrain.gd:145-167 plate_q: add a plate of hard ground, centre (qx, qy), half sizes qhw x qhh, in 1/16 m.
        /// Returns the chunk ids it touched.</summary>
        public List<int> PlateQ(int qx, int qy, int qhw, int qhh)
        {
            double cx = qx / 16.0;
            double cy = qy / 16.0;
            double hw = qhw / 16.0;
            double hh = qhh / 16.0;
            int i0 = Math.Max(0, (int)Math.Floor((cx - hw - 0.5) * Inv));
            int i1 = Math.Min(W - 1, (int)Math.Ceiling((cx + hw + 0.5) * Inv));
            int j0 = Math.Max(0, (int)Math.Floor((cy - hh - 0.5) * Inv));
            int j1 = Math.Min(H - 1, (int)Math.Ceiling((cy + hh + 0.5) * Inv));
            if (i0 > i1 || j0 > j1)
                return new List<int>();
            for (int j = j0; j <= j1; j++)
            {
                double my = Math.Abs(j * 4 + 2 - qy) / 16.0;
                for (int i = i0; i <= i1; i++)
                {
                    double mx = Math.Abs(i * 4 + 2 - qx) / 16.0;
                    double inside = Math.Min(hw - mx, hh - my);
                    int f = (int)GdMath.Clamp(128.0 + inside * 512.0, 0.0, 255.0);
                    int k = j * W + i;
                    if (f > D[k])
                    {
                        D[k] = (byte)f;
                        if (f >= Solid)
                            M[k] = (byte)Rock;
                    }
                }
            }
            return ChunksIn(i0, j0, i1, j1);
        }

        /// <summary>terrain.gd:171-177 chunks_in: chunk ids covering the cell box, one cell of margin (int division
        /// truncates toward zero: (-1) / 64 == 0).</summary>
        public List<int> ChunksIn(int i0, int j0, int i1, int j1)
        {
            var outList = new List<int>();
            int cxn = ChunksX();
            for (int cy = Math.Max(0, (j0 - 1) / Chunk); cy <= Math.Min(ChunksY() - 1, (j1 + 1) / Chunk); cy++)
            {
                for (int cx = Math.Max(0, (i0 - 1) / Chunk); cx <= Math.Min(cxn - 1, (i1 + 1) / Chunk); cx++)
                {
                    outList.Add(cy * cxn + cx);
                }
            }
            return outList;
        }

        /// <summary>terrain.gd:180-181 q: metres to 1/16 m, rounded half away from zero.</summary>
        public static int Q(double v) => (int)GdMath.RoundI(v * 16.0);

        /// <summary>terrain.gd:187-188 chunk_hash. NOT Godot's hash(): a peer-consistency check only, so the C# build
        /// uses FNV-1a 32 over <see cref="ChunkBytes"/> (offset basis 2166136261, prime 16777619, each byte XORed then
        /// multiplied, modulo 2^32), returned as an unchecked int. Every C# peer must agree; Godot peers never compare
        /// with C# ones.</summary>
        public int ChunkHash(int cid) => unchecked((int)Fnv1a(ChunkBytes(cid)));

        /// <summary>FNV-1a 32 of a byte array (see <see cref="ChunkHash"/>).</summary>
        public static uint Fnv1a(byte[] b)
        {
            uint h = 2166136261;
            foreach (byte x in b)
                h = unchecked((h ^ x) * 16777619);
            return h;
        }

        /// <summary>terrain.gd:191-202 chunk_bytes: the chunk's density rows, then its material rows.</summary>
        public byte[] ChunkBytes(int cid)
        {
            int cxn = ChunksX();
            int cx = cid % cxn;
            int cy = cid / cxn;
            int i0 = cx * Chunk;
            int i1 = Math.Min(W, i0 + Chunk);
            int rows = Math.Min(H, cy * Chunk + Chunk) - cy * Chunk;
            var outBytes = new byte[rows * (i1 - i0) * 2];
            int o = 0;
            for (int j = cy * Chunk; j < cy * Chunk + rows; j++)
            {
                Array.Copy(D, j * W + i0, outBytes, o, i1 - i0);
                o += i1 - i0;
            }
            for (int j = cy * Chunk; j < cy * Chunk + rows; j++)
            {
                Array.Copy(M, j * W + i0, outBytes, o, i1 - i0);
                o += i1 - i0;
            }
            return outBytes;
        }

        /// <summary>terrain.gd:205-224 set_chunk_bytes: ignored when the size is wrong.</summary>
        public void SetChunkBytes(int cid, byte[] b)
        {
            int cxn = ChunksX();
            int cx = cid % cxn;
            int cy = cid / cxn;
            int i0 = cx * Chunk;
            int n = Math.Min(W, i0 + Chunk) - i0;
            int rows = Math.Min(H, cy * Chunk + Chunk) - cy * Chunk;
            if (b.Length != n * rows * 2)
                return;
            int o = 0;
            for (int r = 0; r < rows; r++)
            {
                int j = cy * Chunk + r;
                for (int i = 0; i < n; i++)
                {
                    D[j * W + i0 + i] = b[o];
                    o++;
                }
            }
            for (int r = 0; r < rows; r++)
            {
                int j = cy * Chunk + r;
                for (int i = 0; i < n; i++)
                {
                    M[j * W + i0 + i] = b[o];
                    o++;
                }
            }
        }

        /// <summary>terrain.gd:227-231 all_hashes: <see cref="ChunkHash"/> of every chunk, in chunk id order.</summary>
        public int[] AllHashes()
        {
            int total = ChunksX() * ChunksY();
            var outArr = new int[total];
            for (int cid = 0; cid < total; cid++)
                outArr[cid] = ChunkHash(cid);
            return outArr;
        }

        /// <summary>terrain.gd:234-235 full_hash: hash(d) ^ (hash(m) * 31), with <see cref="Fnv1a"/> as the hash
        /// (as unsigned 32-bit values widened to long).</summary>
        public long FullHash() => (long)Fnv1a(D) ^ ((long)Fnv1a(M) * 31);

        /// <summary>terrain.gd:333-361 gen_test: the hand-built test map (two hills with a tunnel, a bridge over a sea
        /// gap, a mountain with a cave, a rock pillar). 104 m wide.</summary>
        public void GenTest()
        {
            Setup((int)(104.0 * Inv), (int)(HeightM * Inv));
            var prof = new (int X, int Y)[]
            {
                (0, -2), (6, 12), (14, 16), (24, 17), (29, 24), (34, 25), (38, 15), (42, 14), (45, 2), (53, 2),
                (56, 15), (64, 18), (68, 28), (72, 29), (76, 18), (86, 16), (93, 19), (98, 10), (104, -2),
            };
            for (int i = 0; i < W; i++)
            {
                double x = (i + 0.5) * Cell;
                double hh = 0.0;
                for (int k = 0; k < prof.Length - 1; k++)
                {
                    var a = prof[k];
                    var b = prof[k + 1];
                    if (x >= a.X && x <= b.X)
                    {
                        double t = (x - a.X) / (double)(b.X - a.X);
                        t = t * t * (3.0 - 2.0 * t);
                        hh = GdMath.Lerp(a.Y, b.Y, t);
                        break;
                    }
                }
                int jt = Math.Min(H, (int)Math.Ceiling((hh + 0.5) * Inv));
                for (int j = 0; j < jt; j++)
                {
                    double y = (j + 0.5) * Cell;
                    D[j * W + i] = (byte)(int)GdMath.Clamp(128.0 + (hh - y) * 512.0, 0.0, 255.0);
                }
            }
            AddRect(new Rect2(41.0f, 20.0f, 16.0f, 1.5f));     // the bridge over the gap
            AddRect(new Rect2(41.0f, 14.0f, 1.5f, 6.5f));      // its piers
            AddRect(new Rect2(55.5f, 14.0f, 1.5f, 6.5f));
            AddCircle(new Vector2(89.0f, 18.0f), 3.5);
            for (int k = 0; k < 11; k++)   // the tunnel through the first hill
                CarveCircle(new Vector2((float)(14.0 + k), (float)(11.5 + k * 0.08)), 1.5);
            CarveCircle(new Vector2(70.0f, 21.0f), 3.0);     // the cave in the mountain
            for (int j = (int)(17.0 * Inv); j < (int)(26.0 * Inv); j++)   // a rock pillar
                for (int i = (int)(30.0 * Inv); i < (int)(32.5 * Inv); i++)
                    M[j * W + i] = (byte)Rock;
        }

        /// <summary>terrain.gd:364-373 _add_rect (Rect2 is float32: position/end are floats).</summary>
        void AddRect(Rect2 r)
        {
            for (int j = Math.Max(0, (int)((r.Position.Y - 1.0) * Inv)); j < Math.Min(H, (int)((r.End.Y + 1.0) * Inv)); j++)
            {
                for (int i = Math.Max(0, (int)((r.Position.X - 1.0) * Inv)); i < Math.Min(W, (int)((r.End.X + 1.0) * Inv)); i++)
                {
                    double x = (i + 0.5) * Cell;
                    double y = (j + 0.5) * Cell;
                    double inside = Math.Min(Math.Min(x - r.Position.X, r.End.X - x), Math.Min(y - r.Position.Y, r.End.Y - y));
                    int v = (int)GdMath.Clamp(128.0 + inside * 512.0, 0.0, 255.0);
                    int k = j * W + i;
                    if (v > D[k])
                        D[k] = (byte)v;
                }
            }
        }

        /// <summary>terrain.gd:376-383 _add_circle (p and c are Vector2: distance_to is float32).</summary>
        void AddCircle(Vector2 c, double r)
        {
            for (int j = Math.Max(0, (int)((c.Y - r - 1.0) * Inv)); j < Math.Min(H, (int)((c.Y + r + 1.0) * Inv)); j++)
            {
                for (int i = Math.Max(0, (int)((c.X - r - 1.0) * Inv)); i < Math.Min(W, (int)((c.X + r + 1.0) * Inv)); i++)
                {
                    var p = new Vector2((float)((i + 0.5) * Cell), (float)((j + 0.5) * Cell));
                    int v = (int)GdMath.Clamp(128.0 + (r - p.DistanceTo(c)) * 512.0, 0.0, 255.0);
                    int k = j * W + i;
                    if (v > D[k])
                        D[k] = (byte)v;
                }
            }
        }

        /// <summary>terrain.gd:386-387 _carve_circle.</summary>
        void CarveCircle(Vector2 c, double r) => CraterQ(Q(c.X), Q(c.Y), Q(r));

        /// <summary>terrain.gd:449-456 _refine: the surface between a solid y_lo and an air y_hi (5 bisections).</summary>
        double Refine(double x, double yLo, double yHi)
        {
            for (int k = 0; k < 5; k++)
            {
                double mid = (yLo + yHi) * 0.5;
                if (IsSolid(x, mid))
                    yLo = mid;
                else
                    yHi = mid;
            }
            return yHi;
        }

        /// <summary>terrain.gd:511-515 top_at: the top surface at x (the first solid point from the sky down).</summary>
        public double TopAt(double x)
        {
            double y = HeightMeters() - 0.5;
            while (y > 0.0 && !IsSolid(x, y))
                y -= 0.25;
            return Refine(x, y, y + 0.25);
        }

        /// <summary>terrain.gd:519-525 top_y: the highest solid point on the map (cell top), 0.0 when none.</summary>
        public double TopY()
        {
            for (int j = H - 1; j >= 0; j--)
            {
                int row = j * W;
                for (int i = 0; i < W; i++)
                {
                    if (D[row + i] >= Solid)
                        return (j + 1) * Cell;
                }
            }
            return 0.0;
        }
    }
}