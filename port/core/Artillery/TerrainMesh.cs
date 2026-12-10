using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>One chunk's triangle arrays (terrain_mesh.gd build: ARRAY_VERTEX / ARRAY_NORMAL / ARRAY_COLOR, three
    /// vertices per triangle, no index buffer, all three arrays the same length). Godot coordinates and winding (x right,
    /// y up, the front face at z = Z_FRONT facing +z); the Unity view converts for its own handedness.</summary>
    public sealed class TerrainChunkMesh
    {
        public Vector3[] Vertices = Array.Empty<Vector3>();
        public Vector3[] Normals = Array.Empty<Vector3>();
        public Rgba[] Colors = Array.Empty<Rgba>();
    }

    /// <summary>games/artillery/terrain_mesh.gd:46-203 (card P4-ART-05): the density grid drawn in 3D, one mesh per
    /// CHUNK x CHUNK block. Marching squares on the cell-centre samples gives the filled shape; the front face sits at
    /// Z_FRONT and the contour is extruded back to Z_BACK as the cut ground face, grass where it faces up. Fully solid
    /// runs of cells are merged into one quad per row. The material (terrain_mesh.gd:22-45) is the view's (P4-ART-10).
    /// Bit-exact with Godot: Vector2/Vector3/Color math in float32, the GDScript scalars in double.</summary>
    public static class TerrainMesh
    {
        public const double ZFront = 1.0;   // terrain_mesh.gd:10
        public const double ZBack = -5.0;   // :11
        public static readonly Rgba SoilC = C3(0.6, 0.38, 0.2);
        public static readonly Rgba RockC = C3(0.46, 0.45, 0.47);
        public static readonly Rgba SteelC = C3(0.36, 0.4, 0.45);
        public static readonly Rgba GrassC = C3(0.34, 0.56, 0.2);
        public static readonly Rgba CutC = C3(0.45, 0.28, 0.15);
        public static readonly Rgba CaveC = C3(0.16, 0.1, 0.06);

        static Rgba C3(double r, double g, double b) => new Rgba((float)r, (float)g, (float)b);

        static Vector3 V3(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        sealed class Buf
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Rgba> C = new List<Rgba>();
        }

        /// <summary>terrain_mesh.gd:46-111 build: the arrays of chunk cid, null if it is all air.</summary>
        public static TerrainChunkMesh? Build(Terrain t, int cid)
        {
            int cxn = t.ChunksX();
            int i0 = (cid % cxn) * Terrain.Chunk;
            int j0 = (cid / cxn) * Terrain.Chunk;
            int i1 = Math.Min(t.W - 1, i0 + Terrain.Chunk);
            int j1 = Math.Min(t.H - 1, j0 + Terrain.Chunk);
            var o = new Buf();
            const double C = Terrain.Cell;
            double thr = Terrain.Solid;
            // each column's highest solid cell: air below it is a cave or tunnel and gets a dark back wall
            var tops = new List<int>();
            for (int i = i0; i <= i1; i++)
            {
                int top = -1;
                for (int jj = t.H - 1; jj >= 0; jj--)
                {
                    if (t.D[jj * t.W + i] >= Terrain.Solid)
                    {
                        top = jj;
                        break;
                    }
                }
                tops.Add(top);
            }
            var nz = new Vector3(0, 0, 1);
            for (int j = j0; j < j1; j++)
            {
                double yb = (j + 0.5) * C;
                double yt = yb + C;
                int runStart = -1;
                for (int i = i0; i <= i1; i++)
                {
                    bool full = false;
                    int a = 0, b = 0, c = 0, e = 0;
                    if (i < i1)
                    {
                        a = t.Dens(i, j);
                        b = t.Dens(i + 1, j);
                        c = t.Dens(i + 1, j + 1);
                        e = t.Dens(i, j + 1);
                        full = a >= Terrain.Solid && b >= Terrain.Solid && c >= Terrain.Solid && e >= Terrain.Solid;
                    }
                    if (full)
                    {
                        if (runStart < 0)
                            runStart = i;
                        continue;
                    }
                    if (runStart >= 0)   // close a run of full squares: one quad
                    {
                        double xl = (runStart + 0.5) * C;
                        double xr = (i + 0.5) * C;
                        var cl = FrontCol(t, runStart, j);
                        var cr = FrontCol(t, i, j);
                        Quad(o, V3(xl, yt, ZFront), V3(xr, yt, ZFront), V3(xr, yb, ZFront), V3(xl, yb, ZFront), nz, cl, cr, cr, cl);
                        runStart = -1;
                    }
                    if (i >= i1)
                        break;
                    if (j + 1 < Math.Min(tops[i - i0], tops[i + 1 - i0]))
                    {
                        var bc = CaveC;
                        Quad(o, V3(i * C + 0.5 * C, yt, ZBack), V3((i + 1.5) * C, yt, ZBack), V3((i + 1.5) * C, yb, ZBack),
                            V3((i + 0.5) * C, yb, ZBack), nz, bc, bc, bc, bc);
                    }
                    int cs = (a >= Terrain.Solid ? 1 : 0) | (b >= Terrain.Solid ? 2 : 0) | (c >= Terrain.Solid ? 4 : 0) | (e >= Terrain.Solid ? 8 : 0);
                    if (cs == 0)
                        continue;
                    Square(t, o, i, j, a, b, c, e, thr, C);
                }
            }
            if (o.V.Count == 0)
                return null;
            return new TerrainChunkMesh { Vertices = o.V.ToArray(), Normals = o.N.ToArray(), Colors = o.C.ToArray() };
        }

        /// <summary>Godot Vector2::lerp (real_t math).</summary>
        static Vector2 Lerp(Vector2 p, Vector2 q, float w) => new Vector2(p.X + (q.X - p.X) * w, p.Y + (q.Y - p.Y) * w);

        /// <summary>terrain_mesh.gd:114-169 _square: one marching square (filled polygon + the extruded contour).</summary>
        static void Square(Terrain t, Buf o, int i, int j, int va0, int vb0, int vc0, int ve0, double thr, double C)
        {
            double x0 = (i + 0.5) * C;
            double y0 = (j + 0.5) * C;
            var corners = new[]
            {
                new Vector2((float)x0, (float)y0), new Vector2((float)(x0 + C), (float)y0),
                new Vector2((float)(x0 + C), (float)(y0 + C)), new Vector2((float)x0, (float)(y0 + C)),
            };
            int[] vals = { va0, vb0, vc0, ve0 };
            var pts = new List<Vector2>(8);
            var cross = new List<bool>(8);
            for (int k = 0; k < 4; k++)
            {
                double va = vals[k];
                double vb = vals[(k + 1) % 4];
                bool ina = va >= thr;
                bool inb = vb >= thr;
                if (ina)
                {
                    pts.Add(corners[k]);
                    cross.Add(false);
                }
                if (ina != inb)
                {
                    double tt = GdMath.Clamp((thr - va) / (vb - va), 0.0, 1.0);
                    pts.Add(Lerp(corners[k], corners[(k + 1) % 4], (float)tt));
                    cross.Add(true);
                }
            }
            if (pts.Count < 3)
                return;
            var fc = FrontCol(t, i, j);
            var nz = new Vector3(0, 0, 1);
            float zf = (float)ZFront;
            Vector2 p0 = pts[0];
            for (int k = 1; k < pts.Count - 1; k++)
            {
                Vector2 p1 = pts[k];
                Vector2 p2 = pts[k + 1];
                o.V.Add(new Vector3(p0.X, p0.Y, zf));
                o.V.Add(new Vector3(p2.X, p2.Y, zf));
                o.V.Add(new Vector3(p1.X, p1.Y, zf));
                for (int n = 0; n < 3; n++)
                {
                    o.N.Add(nz);
                    o.C.Add(fc);
                }
            }
            // the contour (crossing -> crossing edges, solid on the left): extrude it backwards
            int np = pts.Count;
            for (int k = 0; k < np; k++)
            {
                if (!(cross[k] && cross[(k + 1) % np]))
                    continue;
                Vector2 p = pts[k];
                Vector2 q2 = pts[(k + 1) % np];
                Vector2 dd = q2 - p;
                float len = MathF.Sqrt(dd.X * dd.X + dd.Y * dd.Y);
                if ((double)len < 0.0001)
                    continue;
                // Vector2(dd.y, -dd.x).normalized(): Godot divides each component by the float length
                float ox = dd.Y, oy = -dd.X;
                float l2 = ox * ox + oy * oy;
                if (l2 != 0f)
                {
                    float l = MathF.Sqrt(l2);
                    ox /= l;
                    oy /= l;
                }
                var n3 = new Vector3(ox, oy, 0f);
                bool up = (double)oy > 0.45;
                int raw = t.Mat(i, j) | t.Mat(i + 1, j) | t.Mat(i, j + 1) | t.Mat(i + 1, j + 1);
                int mt = t.Mat(i, j) & Terrain.MatMask;
                bool scorched = (raw & Terrain.Scorch) != 0;
                if (scorched)
                    up = false;   // (a crater's fresh cut: bare dirt, no grass)
                Rgba cf = up && mt == Terrain.Soil ? GrassC : (mt == Terrain.Rock ? RockC.Darkened(0.2) : (mt == Terrain.Steel ? SteelC : CutC));
                Rgba cb = cf.Darkened(0.45);
                double zb = ZBack;
                Quad(o, new Vector3(p.X, p.Y, zf), new Vector3(q2.X, q2.Y, zf), new Vector3(q2.X, q2.Y, (float)zb), new Vector3(p.X, p.Y, (float)zb),
                    n3, cf, cf, cb, cb);
                if (up && mt == Terrain.Soil)   // a grass lip on the front face
                {
                    var g = GrassC.Darkened(0.12);
                    double z = ZFront + 0.02;
                    Quad(o, V3(p.X, p.Y - 0.3, z), V3(q2.X, q2.Y - 0.3, z), V3(q2.X, q2.Y, z), V3(p.X, p.Y, z), nz, g, g, g, g);
                }
            }
        }

        /// <summary>terrain_mesh.gd:172-189 _quad: two triangles a-b-c, a-c-d.</summary>
        static void Quad(Buf o, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Rgba c0, Rgba c1, Rgba c2, Rgba c3)
        {
            o.V.Add(a);
            o.V.Add(b);
            o.V.Add(c);
            o.V.Add(a);
            o.V.Add(c);
            o.V.Add(d);
            for (int k = 0; k < 6; k++)
                o.N.Add(n);
            o.C.Add(c0);
            o.C.Add(c1);
            o.C.Add(c2);
            o.C.Add(c0);
            o.C.Add(c2);
            o.C.Add(c3);
        }

        /// <summary>terrain_mesh.gd:193-203 _front_col: the cell's material, darker deeper down, a little seeded speckle.</summary>
        public static Rgba FrontCol(Terrain t, int i, int j)
        {
            int mt = t.Mat(i, j) & Terrain.MatMask;
            Rgba c = mt == Terrain.Soil ? SoilC : (mt == Terrain.Rock ? RockC : SteelC);
            long hsh = (((long)i * 73856093L) ^ ((long)j * 19349663L)) & 1023L;
            double k = 0.92 + 0.12 * (double)hsh / 1023.0;
            double depth = GdMath.Clamp(j * Terrain.Cell / 30.0, 0.0, 1.0);
            double l = 0.72 + (1.0 - 0.72) * depth;
            return new Rgba((float)(c.R * k * l), (float)(c.G * k * l), (float)(c.B * k * l));
        }
    }
}
