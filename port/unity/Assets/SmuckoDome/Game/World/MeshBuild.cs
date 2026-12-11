using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// S-BLD-MESH (PHASE4 6.4): procedural meshes built in code, Godot's SurfaceTool + MeshInstance3D / HeightMapShape3D
    /// (scripts/modes/kart/park.gd:221-395: the heightmap ground, the road and trail draped over it). Positions are Godot
    /// space; <see cref="Commit"/> converts through GdSpace and makes one vertex-coloured mesh (and, when asked, a static
    /// MeshCollider from the same triangles). The mirror (Godot z = Unity -z) reverses a triangle's winding, so triangles
    /// are flipped on the way in: what faces up in Godot faces up here.
    /// </summary>
    public sealed class MeshBuilder
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<int> _t = new List<int>();

        public int Triangles => _t.Count / 3;

        /// <summary>One vertex (Godot space) with its colour and normal (Godot space).</summary>
        public int Vertex(Vec3 p, Rgba col, Vec3 normal)
        {
            _v.Add(p.ToUnity());
            _c.Add(col.ToUnity());
            _n.Add(normal.ToUnity());
            return _v.Count - 1;
        }

        /// <summary>A triangle as Godot's SurfaceTool takes it (st.add_vertex a, b, c; Godot's front faces wind clockwise).</summary>
        public void Tri(int a, int b, int c)
        {
            // (Godot clockwise -> mirrored -> counter-clockwise in Unity: swap two to keep the same face in front)
            _t.Add(a);
            _t.Add(c);
            _t.Add(b);
        }

        /// <summary>A triangle that always faces up (park.gd:314-324 _tri: the winding is fixed so it's never culled from
        /// above), flat normal Up, one colour.</summary>
        public void TriUp(Rgba col, Vec3 a, Vec3 b, Vec3 c)
        {
            var ua = a.ToUnity();
            var ub = b.ToUnity();
            var uc = c.ToUnity();
            // Unity: clockwise seen from the front, i.e. cross(b - a, c - a) points to the viewer (up)
            if (Vector3.Cross(ub - ua, uc - ua).y < 0f)
            {
                var t = ub;
                ub = uc;
                uc = t;
            }
            int i = _v.Count;
            _v.Add(ua); _v.Add(ub); _v.Add(uc);
            var cc = col.ToUnity();
            _c.Add(cc); _c.Add(cc); _c.Add(cc);
            _n.Add(Vector3.up); _n.Add(Vector3.up); _n.Add(Vector3.up);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        /// <summary>A quad (two up-facing triangles a-b-c, a-c-d).</summary>
        public void QuadUp(Rgba col, Vec3 a, Vec3 b, Vec3 c, Vec3 d)
        {
            TriUp(col, a, b, c);
            TriUp(col, a, c, d);
        }

        static Material? _vcMat;

        /// <summary>A lit material that draws the vertex colours (StandardMaterial3D vertex_color_use_as_albedo).</summary>
        public static Material VertexColorMaterial()
        {
            if (_vcMat != null)
                return _vcMat;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _vcMat = new Material(sh) { name = "vertex_colours" };
            if (_vcMat.HasProperty("_Cull"))
                _vcMat.SetFloat("_Cull", 0f);   // (two-sided: a draped strip reads the same from any side)
            return _vcMat;
        }

        /// <summary>The mesh under <paramref name="parent"/>: drawn when something draws (no shadow casting, as the
        /// GDScript sets), solid when <paramref name="collider"/> (a static MeshCollider, Godot layer 1). Null when there is
        /// nothing to make.</summary>
        public GameObject? Commit(Transform parent, string name, bool collider = false)
        {
            if (_t.Count == 0 || (!collider && !Build.Draws))
                return null;
            var mesh = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(_v);
            mesh.SetColors(_c);
            mesh.SetNormals(_n);
            mesh.SetTriangles(_t, 0);
            mesh.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            if (Build.Draws)
            {
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = g.AddComponent<MeshRenderer>();
                mr.sharedMaterial = VertexColorMaterial();
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (collider)
                g.AddComponent<MeshCollider>().sharedMesh = mesh;
            return g;
        }
    }

    /// <summary>S-BLD-MESH helpers: a heightmap ground and a cone (kit.gd:216-229 cone: CylinderMesh with two radii).</summary>
    public static class MeshBuild
    {
        /// <summary>park.gd:221-233 HeightMapShape3D: a static collider over a grid of nx x nz heights (row-major, x
        /// fastest: h[iz * nx + ix]) with cell size `cell`, its first corner at (origin.x, *, origin.y). Godot's heightmap
        /// splits each cell into two triangles; so does this mesh (along the same diagonal: (0,0)-(1,1)).</summary>
        public static GameObject HeightField(Transform parent, float[] h, int nx, int nz, double cell, Vec2 origin)
        {
            var verts = new Vector3[nx * nz];
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                    verts[iz * nx + ix] = new Vec3((float)(origin.X + ix * cell), h[iz * nx + ix], (float)(origin.Y + iz * cell)).ToUnity();
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int k = 0;
            for (int iz = 0; iz < nz - 1; iz++)
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    int a = iz * nx + ix, b = a + 1, c = a + nx + 1, d = a + nx;
                    // up-facing in Unity (z mirrored): Unity's face normal is cross(b - a, c - a); a-b-c and a-c-d point up.
                    // (MeshCollider rays don't hit back faces: Physics.queriesHitBackfaces is off)
                    tris[k++] = a; tris[k++] = b; tris[k++] = c;
                    tris[k++] = a; tris[k++] = c; tris[k++] = d;
                }
            var mesh = new Mesh { name = "heightfield", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            var g = new GameObject("heightfield");
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshCollider>().sharedMesh = mesh;
            return g;
        }

        /// <summary>kit.gd:216-229 cone: a cylinder mesh from r_bottom to r_top, `h` tall, standing on pos (visual only;
        /// pair it with a collider if karts can reach it). 24 sides.</summary>
        public static GameObject? Cone(Transform parent, double rBottom, double rTop, double h, Vec3 pos, Rgba c)
        {
            if (!Build.Draws)
                return null;
            var mb = new MeshBuilder();
            const int seg = 24;
            for (int i = 0; i < seg; i++)
            {
                double a0 = GdMath.TAU * i / seg, a1 = GdMath.TAU * (i + 1) / seg;
                Vec3 P(double a, double r, double y) => pos + new Vec3((float)(Math.Cos(a) * r), (float)y, (float)(Math.Sin(a) * r));
                var b0 = P(a0, rBottom, 0); var b1 = P(a1, rBottom, 0);
                var t0 = P(a0, rTop, h); var t1 = P(a1, rTop, h);
                var n0 = new Vec3((float)Math.Cos(a0), (float)((rBottom - rTop) / Math.Max(h, 0.001)), (float)Math.Sin(a0)).Normalized();
                var n1 = new Vec3((float)Math.Cos(a1), n0.Y, (float)Math.Sin(a1)).Normalized();
                int i0 = mb.Vertex(b0, c, n0), i1 = mb.Vertex(b1, c, n1), i2 = mb.Vertex(t1, c, n1), i3 = mb.Vertex(t0, c, n0);
                // outward faces (Godot clockwise seen from outside)
                mb.Tri(i0, i3, i2);
                mb.Tri(i0, i2, i1);
                if (rTop > 0.0)
                    mb.TriUp(c, pos + new Vec3(0, (float)h, 0), t0, t1);
            }
            return mb.Commit(parent, "cone");
        }
    }
}
