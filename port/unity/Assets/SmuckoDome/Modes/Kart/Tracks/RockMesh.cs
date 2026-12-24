using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Chunky, faceted rock made in code (port-only, Mount Kaboom's rework): flat-shaded triangles with their texture laid in
    /// metres, the same on every run (the bumps are a hash of the grid, no random draws). Also the lava's meshes
    /// (ribbons whose vertex alpha is how much lava there is: LavaFlow.shader). Visual only: whoever builds a wall makes
    /// its colliders as plain boxes, on every peer. Positions are Unity space, local to the parent.
    /// </summary>
    public sealed class RockMesh
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Color> _c = new List<Color>();
        readonly List<int> _t = new List<int>();

        /// <summary>0..1 from two grid numbers and a seed (the same everywhere).</summary>
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269504);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / (float)0x1000000;
            }
        }

        /// <summary>One row of a pattern of scattered points that repeats after n cells: the 25 round a cell, worked out when the cell changes and not
        /// at every pixel (<see cref="Hash"/>; lo and wide: where in its cell a point may lie). In rows of the cells, as a picture asks for them.</summary>
        public ref struct Scatter
        {
            readonly Span<double> _x, _y;   // (double: what a sum in one go carries along, so the pictures are the same to the last pixel)
            readonly int _n, _seed;
            readonly float _lo, _wide;
            int _cx, _cy;
            /// <summary>The nearest point's cell, and how far it and the next are.</summary>
            public int Gx, Gy;
            public float D1, D2, Dx, Dy;

            public Scatter(Span<double> fifty, int n, int seed, float lo, float wide)
            {
                _x = fifty.Slice(0, 25);
                _y = fifty.Slice(25, 25);
                (_n, _seed, _lo, _wide) = (n, seed, lo, wide);
                _cx = _cy = int.MinValue;
                Gx = Gy = 0;
                D1 = D2 = Dx = Dy = 0f;
            }

            public void At(float fx, float fy)
            {
                int cx = (int)fx, cy = (int)fy;
                if (cx != _cx || cy != _cy)
                {
                    (_cx, _cy) = (cx, cy);
                    for (int j = -2, k = 0; j <= 2; j++)
                        for (int i = -2; i <= 2; i++, k++)
                        {
                            int gx = (cx + i + _n) % _n, gy = (cy + j + _n) % _n;
                            _x[k] = (double)(cx + i) + _lo + (double)_wide * Hash(gx, gy, _seed);
                            _y[k] = (double)(cy + j) + _lo + (double)_wide * Hash(gx, gy, _seed + 1);
                        }
                }
                float d1 = 9f, d2 = 9f, far = 82f;   // (far: past the second nearest so far, squared: no root needed to know)
                int best = 0;
                for (int k = 0; k < 25; k++)
                {
                    float dx = (float)(_x[k] - fx), dy = (float)(_y[k] - fy), d = dx * dx + dy * dy;
                    if (d > far)
                        continue;
                    d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < d1) { d2 = d1; d1 = d; best = k; }
                    else if (d < d2) d2 = d;
                    else continue;
                    far = d2 * d2 * 1.001f;
                }
                D1 = d1;
                D2 = d2;
                Dx = (float)(_x[best] - fx);
                Dy = (float)(_y[best] - fy);
                Gx = (cx + best % 5 - 2 + _n) % _n;
                Gy = (cy + best / 5 - 2 + _n) % _n;
            }
        }

        /// <summary>A flat triangle facing the side of `face` (its winding is turned to suit).</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 face, float tile = 6f)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f)
                return;
            if (Vector3.Dot(n, face) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }
            n.Normalize();
            // the texture from the side the triangle faces most, in metres
            var an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            Vector2 P(Vector3 p) => (an.y > an.x && an.y > an.z ? new Vector2(p.x, p.z) : an.x > an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / tile;
            void Corner(Vector3 p)
            {
                _t.Add(_v.Count);
                _v.Add(p);
                _n.Add(n);
                _uv.Add(P(p));
                _c.Add(Color.white);
            }
            Corner(a);
            Corner(b);
            Corner(c);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 face, float tile = 6f)
        {
            Tri(a, b, c, face, tile);
            Tri(a, c, d, face, tile);
        }

        /// <summary>One smooth vertex (lava: uv in metres, cover = how much lava).</summary>
        public int Vertex(Vector3 p, Vector3 n, Vector2 uv, float cover)
        {
            _v.Add(p);
            _n.Add(n);
            _uv.Add(uv);
            _c.Add(new Color(1f, 1f, 1f, cover));
            return _v.Count - 1;
        }

        public void Index(int a, int b, int c)
        {
            _t.Add(a);
            _t.Add(b);
            _t.Add(c);
        }

        /// <summary>A lava sheet: nu x nv vertices of at(u, v) (u, v 0..1; u across, v along the flow), wide and long metres in
        /// its texture, cover(u, v) lava.</summary>
        public void Sheet(int nu, int nv, float wide, float length, Func<float, float, Vector3> at, Func<float, float, float> cover)
        {
            int k = _v.Count;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    float u = (float)i / (nu - 1), v = (float)j / (nv - 1);
                    Vertex(at(u, v), Vector3.up, new Vector2(u * wide, v * length), Mathf.Clamp01(cover(u, v)));
                }
            for (int j = 0; j < nv - 1; j++)
                for (int i = 0; i < nu - 1; i++)
                {
                    int a = k + j * nu + i, b = a + 1, c = a + nu, d = c + 1;
                    Index(a, c, b);
                    Index(b, c, d);
                }
        }

        /// <summary>A butte: a ragged column of rock standing on the ground, `sides` round, narrowing to `top` of its foot.</summary>
        public void Butte(Vector3 foot, float rx, float rz, float h, float yawDeg, int seed, int sides = 8, float top = 0.62f)
        {
            const int Rings = 4;
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            var p = new Vector3[Rings + 1, sides];
            for (int j = 0; j <= Rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + 0.5f * Hash(i, 0, seed)) * Mathf.PI * 2f / sides;
                    float f = (float)j / Rings;
                    // (squarish, so a row of them is a wall; bulging a little low down)
                    float sq = 1f / Mathf.Max(Mathf.Abs(Mathf.Cos(a)), Mathf.Abs(Mathf.Sin(a)));
                    float k = Mathf.Lerp(1f, sq, 0.6f) * Mathf.Lerp(1f, top, f * f) * (0.86f + 0.28f * Hash(i, j, seed + 7));
                    float y = h * f + (j == 0 ? -0.6f : (Hash(i, j, seed + 13) - 0.5f) * h * 0.16f);
                    p[j, i] = foot + rot * new Vector3(Mathf.Cos(a) * rx * k, y, Mathf.Sin(a) * rz * k);
                }
            var mid = foot + Vector3.up * h * 0.5f;
            for (int j = 0; j < Rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int i2 = (i + 1) % sides;
                    var o = (p[j, i] + p[j, i2]) * 0.5f - mid;
                    o.y = 0f;
                    Quad(p[j, i], p[j, i2], p[j + 1, i2], p[j + 1, i], o);
                }
            var cap = foot + Vector3.up * (h * (1.02f + 0.08f * Hash(3, 3, seed)));
            for (int i = 0; i < sides; i++)
                Tri(p[Rings, i], p[Rings, (i + 1) % sides], cap, Vector3.up);
        }

        /// <summary>A pointed rock (a stalactite with h &lt; 0).</summary>
        public void Spike(Vector3 root, float r, float h, int seed, int sides = 6)
        {
            var tip = root + new Vector3((Hash(1, 0, seed) - 0.5f) * r, h, (Hash(2, 0, seed) - 0.5f) * r);
            for (int i = 0; i < sides; i++)
            {
                Vector3 R(int k, float s, float y)
                {
                    float a = (k % sides) * Mathf.PI * 2f / sides;
                    float q = r * s * (0.8f + 0.4f * Hash(k % sides, (int)(y * 3f), seed));
                    return root + new Vector3(Mathf.Cos(a) * q, h * y, Mathf.Sin(a) * q);
                }
                var a0 = R(i, 1f, 0f);
                var a1 = R(i + 1, 1f, 0f);
                var b0 = R(i, 0.55f, 0.4f);
                var b1 = R(i + 1, 0.55f, 0.4f);
                var o = (a0 + a1) * 0.5f - root;
                Quad(a0, a1, b1, b0, o);
                Tri(b0, b1, tip, o);
            }
        }

        /// <summary>A small round thing (a head), added to this mesh.</summary>
        public void Blob(Vector3 c, float r)
        {
            const int Nu = 7, Nv = 5;
            Vector3 N(int i, int j)
            {
                float th = Mathf.PI * j / Nv, ph = Mathf.PI * 2f * (i % Nu) / Nu;
                return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
            }
            for (int j = 0; j < Nv; j++)
                for (int i = 0; i < Nu; i++)
                    Quad(c + N(i, j) * r, c + N(i + 1, j) * r, c + N(i + 1, j + 1) * r, c + N(i, j + 1) * r, N(i, j) + N(i + 1, j + 1), 1f);
        }

        /// <summary>A lumpy ball, radius 1 at the origin (a boulder, a bomb, a puff of smoke): lump 0 = round.</summary>
        public static Mesh Ball(int seed, float lump, bool smooth, int nu = 9, int nv = 6)
        {
            var b = new RockMesh();
            Vector3 P(int i, int j)
            {
                float th = Mathf.PI * j / nv, ph = Mathf.PI * 2f * (i % nu) / nu;
                float r = 1f - lump * (j == 0 || j == nv ? 0.5f : Hash(i % nu, j, seed));
                return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * r;
            }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    Vector3 p = P(i, j), q = P(i + 1, j), r = P(i + 1, j + 1), s = P(i, j + 1);
                    b.Quad(p, q, r, s, p + r, 1f);
                }
            var m = b.ToMesh("rock ball");
            if (smooth)
            {
                var n = new Vector3[b._v.Count];
                for (int i = 0; i < n.Length; i++)
                    n[i] = b._v[i].normalized;
                m.normals = n;
            }
            return m;
        }

        /// <summary>A cartoon cloud, about 1 in radius: a bunch of round puffs (steam, dust, smoke).</summary>
        public static Mesh Cloud(int seed)
        {
            var b = new RockMesh();
            var ns = new List<Vector3>();
            const int Nu = 9, Nv = 6;
            for (int k = 0; k < 7; k++)
            {
                float a = k * 2.399f + seed, up = -0.35f + 0.8f * Hash(k, 1, seed);
                var c = k == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a) * 0.55f, up * 0.7f, Mathf.Sin(a) * 0.55f);
                float r = k == 0 ? 0.68f : 0.36f + 0.2f * Hash(k, 2, seed);
                Vector3 N(int i, int j)
                {
                    float th = Mathf.PI * j / Nv, ph = Mathf.PI * 2f * (i % Nu) / Nu;
                    return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                }
                for (int j = 0; j < Nv; j++)
                    for (int i = 0; i < Nu; i++)
                    {
                        b.Quad(c + N(i, j) * r, c + N(i + 1, j) * r, c + N(i + 1, j + 1) * r, c + N(i, j + 1) * r, N(i, j) + N(i + 1, j + 1), 1f);
                        while (ns.Count < b._v.Count)
                            ns.Add((b._v[ns.Count] - c).normalized);
                    }
            }
            var m = b.ToMesh("cloud");
            m.SetNormals(ns);
            return m;
        }

        /// <summary>A flat ring on the ground, radius 1 outside and `inner` inside (0 = a disc), facing up; cover 1.</summary>
        public static Mesh Ring(float inner, int sides = 40)
        {
            var b = new RockMesh();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                b.Vertex(d * inner, Vector3.up, new Vector2(d.x, d.z) * inner * 2f, 1f);
                b.Vertex(d, Vector3.up, new Vector2(d.x, d.z) * 2f, 1f);
            }
            for (int i = 0; i < sides; i++)
            {
                b.Index(i * 2, i * 2 + 2, i * 2 + 1);
                b.Index(i * 2 + 1, i * 2 + 2, i * 2 + 3);
            }
            return b.ToMesh("ring");
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(SmuckoDome.Game.World.MeshCheck.Heal(_v, _n, _t));
            m.SetUVs(0, _uv);
            m.SetColors(_c);
            m.SetTriangles(_t, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The mesh under parent, drawn with mat (null when there is nothing in it or nothing draws).</summary>
        public GameObject? Commit(Transform parent, string name, Material mat, bool shadow = true)
        {
            if (_t.Count == 0)
                return null;
            if (!Away.On)
                return Put(parent, name, ToMesh(name), mat, shadow);
            Away.Post(() => Put(parent, name, ToMesh(name), mat, shadow));
            return null;
        }

        public static GameObject? Put(Transform parent, string name, Mesh mesh, Material mat, bool shadow)
        {
            if (!Build.Draws)
                return null;
            Crew.MainOnly("putting up " + name);
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }

        // ------------------------------------------------------------------ the rock's texture

        /// <summary>Tiling basalt, light grey (a material tints it): soft patches, layers, a net of dark cracks.</summary>
        public static Texture2D Basalt()
        {
            if (Pics.Find("kaboom_basalt") is { } had)
                return had;
            const int N = 256;
            var sheet = new Pics.Sheet<Color32>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = (float)x / N, v = (float)y / N;
                        float n = 0.5f * Noise(u, v, 4, 31) + 0.3f * Noise(u, v, 12, 32) + 0.2f * Noise(u, v, 40, 33);
                        // cracks: where two cells of a wrapping point set meet
                        float d1 = 9f, d2 = 9f;
                        const int C = 5;
                        float cx = u * C + 0.25f * (Noise(u, v, 8, 40) - 0.5f), cy = v * C + 0.25f * (Noise(u, v, 8, 41) - 0.5f);
                        int ix = Mathf.FloorToInt(cx), iy = Mathf.FloorToInt(cy);
                        for (int b = -1; b <= 1; b++)
                            for (int a = -1; a <= 1; a++)
                            {
                                int gx = ((ix + a) % C + C) % C, gy = ((iy + b) % C + C) % C;
                                float qx = ix + a + 0.15f + 0.7f * Hash(gx, gy, 51) - cx, qy = iy + b + 0.15f + 0.7f * Hash(gx, gy, 52) - cy;
                                float d = Mathf.Sqrt(qx * qx + qy * qy);
                                if (d < d1) { d2 = d1; d1 = d; }
                                else if (d < d2) d2 = d;
                            }
                        float crack = Mathf.SmoothStep(0.35f, 1f, Mathf.Clamp01((d2 - d1) / 0.09f));
                        float g = Mathf.Clamp01((0.55f + 0.6f * (n - 0.35f)) * crack);
                        byte c = (byte)(g * 255f);
                        px[y * N + x] = new Color32(c, c, c, 255);
                    }
                });
            });
            return Pics.Of("kaboom_basalt", sheet, () => new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 });
        }

        /// <summary>Value noise at (u, v) in [0, 1) on a wrapping lattice of `period` cells.</summary>
        static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float H(int i, int j) => Hash(((i % period) + period) % period, ((j % period) + period) % period, seed);
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }
    }
}
