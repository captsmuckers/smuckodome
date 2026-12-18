using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// Chunky code-made meshes for the art style test (ArtLook, StyleProps): a chamfered box whose bevel stays the same
    /// width in metres however the box is scaled, and a lathe (barrels, drums, stools). Unity space, flat-shaded faces.
    /// </summary>
    public static class ArtMesh
    {
        static readonly Dictionary<Vector3Int, Mesh> _boxes = new Dictionary<Vector3Int, Mesh>();

        /// <summary>A unit cube (-0.5..0.5, as the Cube primitive) with chamfered edges for a box of this size: drawn at
        /// localScale = size, every edge has a `bevel`-metre chamfer (at most a third of the thinnest side).</summary>
        public static Mesh Box(Vector3 size, float bevel = 0.11f)
        {
            size = new Vector3(Mathf.Max(Mathf.Abs(size.x), 0.001f), Mathf.Max(Mathf.Abs(size.y), 0.001f), Mathf.Max(Mathf.Abs(size.z), 0.001f));
            float r = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.3f);
            var key = new Vector3Int(Mathf.RoundToInt(size.x * 200), Mathf.RoundToInt(size.y * 200), Mathf.RoundToInt(size.z * 200));
            if (_boxes.TryGetValue(key, out var cached) && cached != null)
                return cached;
            var h = size * 0.5f;
            var hi = h - Vector3.one * r;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            // a point in metres on the chamfered box: sign s per axis, which axes are pushed fully out (the rest inner)
            Vector3 P(Vector3 s, bool ox, bool oy, bool oz) => new Vector3(s.x * (ox ? h.x : hi.x), s.y * (oy ? h.y : hi.y), s.z * (oz ? h.z : hi.z));
            void Poly(Vector3 nTrue, params Vector3[] ps)
            {
                // to unit space (/size); the normal so that Unity's inverse-transpose at scale `size` gives nTrue back
                var nu = Vector3.Scale(nTrue, size).normalized;
                int b = v.Count;
                foreach (var p in ps)
                {
                    v.Add(new Vector3(p.x / size.x, p.y / size.y, p.z / size.z));
                    n.Add(nu);
                }
                for (int i = 1; i + 1 < ps.Length; i++)
                {
                    var c = Vector3.Cross(ps[i] - ps[0], ps[i + 1] - ps[0]);
                    if (Vector3.Dot(c, nTrue) >= 0)
                        t.AddRange(new[] { b, b + i, b + i + 1 });
                    else
                        t.AddRange(new[] { b, b + i + 1, b + i });
                }
            }
            // faces
            for (int ax = 0; ax < 3; ax++)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    var nn = Vector3.zero; nn[ax] = sg;
                    int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                    var q = new Vector3[4];
                    int k = 0;
                    foreach (var (u, w) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    {
                        var p = Vector3.zero;
                        p[ax] = sg * h[ax]; p[a1] = u * hi[a1]; p[a2] = w * hi[a2];
                        q[k++] = p;
                    }
                    Poly(nn, q);
                }
            // edges (12): along axis `ax`, at signs (s1, s2) of the other two
            for (int ax = 0; ax < 3; ax++)
            {
                int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                for (int s1 = -1; s1 <= 1; s1 += 2)
                    for (int s2 = -1; s2 <= 1; s2 += 2)
                    {
                        var q = new Vector3[4];
                        int k = 0;
                        foreach (var (e, out1) in new[] { (-1, true), (1, true), (1, false), (-1, false) })
                        {
                            var p = Vector3.zero;
                            p[ax] = e * hi[ax];
                            p[a1] = s1 * (out1 ? h[a1] : hi[a1]);
                            p[a2] = s2 * (out1 ? hi[a2] : h[a2]);
                            q[k++] = p;
                        }
                        var nn = Vector3.zero; nn[a1] = s1; nn[a2] = s2;
                        Poly(nn.normalized, q);
                    }
            }
            // corners (8)
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        var s = new Vector3(sx, sy, sz);
                        Poly(s.normalized, P(s, true, false, false), P(s, false, true, false), P(s, false, false, true));
                    }
            var m = new Mesh { name = "bevel box" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return _boxes[key] = m;
        }

        /// <summary>A lathe round the Y axis: profile points (radius, y) bottom to top, `seg` sides, smooth round the
        /// circumference, a hard edge at every profile point; closed with flat caps at the ends when their radius &gt; 0.</summary>
        public static Mesh Lathe(IList<Vector2> prof, int seg = 14, string name = "lathe")
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i + 1 < prof.Count; i++)
            {
                var a = prof[i];
                var b = prof[i + 1];
                var d = b - a;
                var pn = new Vector2(d.y, -d.x).normalized;   // (outward for a profile going up)
                int b0 = v.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float ang = s * Mathf.PI * 2f / seg;
                    float c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    v.Add(new Vector3(a.x * c, a.y, a.x * sn));
                    v.Add(new Vector3(b.x * c, b.y, b.x * sn));
                    var nn = new Vector3(pn.x * c, pn.y, pn.x * sn);
                    n.Add(nn); n.Add(nn);
                }
                for (int s = 0; s < seg; s++)
                {
                    int p = b0 + s * 2;
                    t.AddRange(new[] { p, p + 1, p + 3, p, p + 3, p + 2 });
                }
            }
            void Cap(Vector2 e, bool top)
            {
                if (e.x <= 0.0001f)
                    return;
                int c0 = v.Count;
                v.Add(new Vector3(0, e.y, 0));
                n.Add(top ? Vector3.up : Vector3.down);
                for (int s = 0; s <= seg; s++)
                {
                    float ang = s * Mathf.PI * 2f / seg;
                    v.Add(new Vector3(e.x * Mathf.Cos(ang), e.y, e.x * Mathf.Sin(ang)));
                    n.Add(top ? Vector3.up : Vector3.down);
                }
                for (int s = 0; s < seg; s++)
                    t.AddRange(top ? new[] { c0, c0 + s + 2, c0 + s + 1 } : new[] { c0, c0 + s + 1, c0 + s + 2 });
            }
            Cap(prof[0], false);
            Cap(prof[prof.Count - 1], true);
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
