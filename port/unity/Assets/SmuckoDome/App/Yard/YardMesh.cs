using System.Collections.Generic;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>Many small parts in one mesh (one draw): wires, bulbs, lit windows, odd wedges. Unity space but where a Vec3 (Godot) is asked for.</summary>
    public sealed class YardMesh
    {
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();

        void P(Vector3 v, Vector3 n, Vector2 uv = default) { _v.Add(v); _n.Add(n); _uv.Add(uv); }

        /// <summary>A triangle seen from the side n points to.</summary>
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Vector2 ua = default, Vector2 ub = default, Vector2 uc = default)
        {
            int o = _v.Count;
            P(a, n, ua); P(b, n, ub); P(c, n, uc);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f)
                _t.AddRange(new[] { o, o + 1, o + 2 });
            else
                _t.AddRange(new[] { o, o + 2, o + 1 });
        }

        /// <summary>A three-sided bar.</summary>
        public void Bar(Vector3 a, Vector3 b, float r)
        {
            var q = Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > 0.9f ? Vector3.right : Vector3.up);
            int o = _v.Count;
            for (int e = 0; e < 2; e++)
                for (int k = 0; k < 3; k++)
                {
                    var d = q * new Vector3(Mathf.Cos(k * 2.0944f), Mathf.Sin(k * 2.0944f), 0);
                    P((e == 0 ? a : b) + d * r, d);
                }
            for (int k = 0; k < 3; k++)
            {
                int c = (k + 1) % 3;
                _t.AddRange(new[] { o + k, o + c, o + 3 + k, o + c, o + 3 + c, o + 3 + k });
            }
        }

        /// <summary>A thin box (half sizes).</summary>
        public void Pane(Vector3 c, Vector3 e)
        {
            for (int ax = 0; ax < 3; ax++)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    n[ax] = sg;
                    u[(ax + 1) % 3] = e[(ax + 1) % 3];
                    v[(ax + 2) % 3] = e[(ax + 2) % 3];
                    var m = c + n * e[ax];
                    Tri(m - u - v, m + u - v, m + u + v, n);
                    Tri(m - u - v, m + u + v, m - u + v, n);
                }
        }

        /// <summary>A small bulb.</summary>
        public void Ball(Vector3 c, float r)
        {
            int o = _v.Count;
            P(c + Vector3.up * r, Vector3.up);
            P(c - Vector3.up * r * 1.3f, Vector3.down);
            for (int k = 0; k < 6; k++)
            {
                var d = new Vector3(Mathf.Cos(k * 1.0472f), 0, Mathf.Sin(k * 1.0472f));
                P(c + d * r, d);
            }
            for (int k = 0; k < 6; k++)
            {
                int a = o + 2 + k, b = o + 2 + (k + 1) % 6;
                _t.AddRange(new[] { o, b, a, o + 1, a, b });
            }
        }

        /// <summary>A beam or a plank (whole size): its picture laid in metres / tile, the grain (v) along its longest side, each from another part
        /// of the picture. rot turns it about its middle.</summary>
        public void Plank(Vector3 c, Vector3 size, float tile, Quaternion? rot = null)
        {
            var q = rot ?? Quaternion.identity;
            int lng = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            var off = new Vector2(Mathf.Repeat(c.x * 3.17f + c.y * 1.31f + c.z * 0.7f, 1f), Mathf.Repeat(c.x * 0.77f + c.y * 2.3f + c.z * 1.9f, 1f));
            for (int ax = 0; ax < 3; ax++)
            {
                int vAx = ax == lng ? (ax + 1) % 3 : lng, uAx = 3 - ax - vAx;
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    n[ax] = sg;
                    u[uAx] = size[uAx] * 0.5f;
                    v[vAx] = size[vAx] * 0.5f;
                    var m = n * (size[ax] * 0.5f);
                    float w = size[uAx] / tile, h = size[vAx] / tile;
                    Vector2 a = off, b = off + new Vector2(w, 0), d = off + new Vector2(0, h), e = off + new Vector2(w, h);
                    Tri(c + q * (m - u - v), c + q * (m + u - v), c + q * (m + u + v), q * n, a, b, e);
                    Tri(c + q * (m - u - v), c + q * (m + u + v), c + q * (m - u + v), q * n, a, e, d);
                }
            }
        }

        /// <summary>A curtain hanging from a rail, seen from -Z: its foot's middle, width, height, how many folds, how deep they are.</summary>
        public void Curtain(Vector3 foot, float w, float h, int folds, float deep)
        {
            int nx = folds * 8, ny = 6, o = _v.Count;
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = (float)i / nx, y = (float)j / ny, a = x * folds * 2f * Mathf.PI + Mathf.Sin(y * 2.2f + x * 9f) * 0.35f;
                    float d = deep * (0.55f + 0.45f * (1f - y)) * (1f + 0.25f * Mathf.Sin(x * 17f)), wide = w * (1f - 0.1f * Mathf.Sin(y * Mathf.PI) * 0.6f);
                    P(foot + new Vector3((x - 0.5f) * wide, y * h, Mathf.Cos(a) * d), new Vector3(-Mathf.Sin(a) * d * folds * 2f * Mathf.PI / w, 0f, -1f).normalized);
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = o + j * (nx + 1) + i, b = a + nx + 1;
                    _t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });   // (clockwise from -Z)
                }
        }

        /// <summary>Something turned: a cup, a bell (profile: radius and height from the foot up), its foot at `foot`, leaning by tilt; dents:
        /// how far it's been knocked about (0 none).</summary>
        public void Turn(Vector3 foot, Vector2[] profile, Quaternion tilt, float dents = 0f, int seed = 1, int sides = 18)
        {
            int o = _v.Count;
            for (int j = 0; j < profile.Length; j++)
            {
                var a = profile[Mathf.Max(0, j - 1)];
                var b = profile[Mathf.Min(profile.Length - 1, j + 1)];
                var slope = new Vector2(b.y - a.y, a.x - b.x).normalized;   // (outward)
                for (int k = 0; k <= sides; k++)
                {
                    float w = k % sides * 2f * Mathf.PI / sides;
                    var d = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
                    float push = dents * profile[j].x * Mathf.Max(0f, Mathf.PerlinNoise(seed * 7.3f + d.x * 1.3f, seed * 3.1f + d.z * 1.3f + profile[j].y * 4f) - 0.55f) * 2f;
                    P(foot + tilt * (d * (profile[j].x - push) + Vector3.up * profile[j].y), tilt * (d * slope.x + Vector3.up * slope.y));
                }
            }
            for (int j = 0; j + 1 < profile.Length; j++)
                for (int k = 0; k < sides; k++)
                {
                    int a = o + j * (sides + 1) + k, b = a + sides + 1;
                    _t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
        }

        /// <summary>A block on four corners (in turn round it), each with its own top height.</summary>
        public void Wedge(Vec3[] foot, float[] top)
        {
            var b = new Vector3[4];
            var h = new Vector3[4];
            var mid = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                b[i] = foot[i].ToUnity();
                h[i] = new Vec3(foot[i].X, top[i], foot[i].Z).ToUnity();
                mid += (b[i] + h[i]) / 8f;
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                var n = Vector3.Cross(b[j] - b[i], Vector3.up).normalized;
                if (Vector3.Dot(n, (b[i] + b[j]) * 0.5f - mid) < 0f)
                    n = -n;
                Tri(b[i], b[j], h[j], n);
                Tri(b[i], h[j], h[i], n);
            }
            var up = Vector3.Cross(h[1] - h[0], h[3] - h[0]).normalized;
            if (up.y < 0f)
                up = -up;
            Tri(h[0], h[1], h[2], up);
            Tri(h[0], h[2], h[3], up);
        }

        /// <summary>A flat board cut to an outline (seen from the front, -Z; it may have notches, but its middle sees every corner), thick
        /// thick, its picture on both faces; uv of each corner.</summary>
        public void Board(Vector2[] outline, Vector2[] uv, float thick)
        {
            Vector2 c = Vector2.zero, cu = Vector2.zero;
            for (int i = 0; i < outline.Length; i++)
            {
                c += outline[i] / outline.Length;
                cu += uv[i] / outline.Length;
            }
            float h = thick * 0.5f;
            Vector3 V(Vector2 p, float z) => new Vector3(p.x, p.y, z);
            for (int i = 0; i < outline.Length; i++)
            {
                int j = (i + 1) % outline.Length;
                Vector2 a = outline[i], b = outline[j];
                Tri(V(c, -h), V(a, -h), V(b, -h), Vector3.back, cu, uv[i], uv[j]);
                Tri(V(c, h), V(a, h), V(b, h), Vector3.forward, cu, uv[i], uv[j]);
                var n = new Vector3(b.y - a.y, a.x - b.x, 0f).normalized;
                if (Vector2.Dot(n, (a + b) * 0.5f - c) < 0f)
                    n = -n;
                Tri(V(a, -h), V(b, -h), V(b, h), n, uv[i], uv[j], uv[j]);
                Tri(V(a, -h), V(b, h), V(a, h), n, uv[i], uv[j], uv[i]);
            }
        }

        public GameObject Done(Transform t, string name, Material m, bool shadow = false)
        {
            var mesh = new Mesh { name = "yard " + name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_t, 0);
            var g = new GameObject(name);
            g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
    }
}
