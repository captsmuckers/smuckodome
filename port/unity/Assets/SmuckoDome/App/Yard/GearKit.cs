using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.App.Yard
{
    /// <summary>One thing made of many small parts: chamfered boxes, turned shapes, bent tubes, one mesh with a few materials (Unity space).
    /// Textures are laid in metres, so wood has the same grain on a crate and on a plank.</summary>
    sealed class GearKit
    {
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Material> _mats = new List<Material>();
        readonly List<List<int>> _t = new List<List<int>>();
        public Matrix4x4 At = Matrix4x4.identity;

        List<int> Of(Material m)
        {
            int i = _mats.IndexOf(m);
            if (i < 0)
            {
                i = _mats.Count;
                _mats.Add(m);
                _t.Add(new List<int>());
            }
            return _t[i];
        }

        int Add(Vector3 p, Vector3 n, Vector2 uv)
        {
            _v.Add(At.MultiplyPoint3x4(p));
            _n.Add(At.MultiplyVector(n).normalized);
            _uv.Add(uv);
            return _v.Count - 1;
        }

        void Face(List<int> t, Vector3 n, params Vector3[] ps)
        {
            Vector3 u = Mathf.Abs(n.y) > 0.8f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized, w = Vector3.Cross(n, u);
            int b = _v.Count;
            foreach (var p in ps)
                Add(p, n, new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)) + _shift);
            bool turn = Vector3.Dot(Vector3.Cross(ps[1] - ps[0], ps[2] - ps[0]), n) < 0f;
            for (int i = 1; i + 1 < ps.Length; i++)
                if (turn) { t.Add(b); t.Add(b + i + 1); t.Add(b + i); }
                else { t.Add(b); t.Add(b + i); t.Add(b + i + 1); }
        }

        /// <summary>A box with chamfered edges.</summary>
        public GearKit Box(Material m, Vector3 c, Vector3 size, Quaternion? rot = null, float bevel = 0.012f)
        {
            var was = At;
            At = At * Matrix4x4.TRS(c, rot ?? Quaternion.identity, Vector3.one);
            _shift = new Vector2(Mathf.Repeat(c.x * 7.31f + c.z * 3.17f, 1f), Mathf.Repeat(c.y * 5.77f + c.x * 2.39f + c.z * 1.93f, 1f)) * 2f;   // (no two boards from the same place in the picture)
            var t = Of(m);
            var h = size * 0.5f;
            float r = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.3f);
            var hi = h - Vector3.one * r;
            for (int ax = 0; ax < 3; ax++)
            {
                int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                Vector3 V(float x, float y, float z) { var p = Vector3.zero; p[ax] = x; p[a1] = y; p[a2] = z; return p; }
                foreach (float s in Two)
                {
                    Face(t, V(s, 0, 0), V(s * h[ax], -hi[a1], -hi[a2]), V(s * h[ax], hi[a1], -hi[a2]), V(s * h[ax], hi[a1], hi[a2]), V(s * h[ax], -hi[a1], hi[a2]));
                    foreach (float q in Two)   // the long edges along a2
                        Face(t, V(s, q, 0).normalized, V(s * h[ax], q * hi[a1], -hi[a2]), V(s * hi[ax], q * h[a1], -hi[a2]), V(s * hi[ax], q * h[a1], hi[a2]), V(s * h[ax], q * hi[a1], hi[a2]));
                }
            }
            foreach (float x in Two)
                foreach (float y in Two)
                    foreach (float z in Two)
                        Face(t, new Vector3(x, y, z).normalized, new Vector3(x * h.x, y * hi.y, z * hi.z), new Vector3(x * hi.x, y * h.y, z * hi.z), new Vector3(x * hi.x, y * hi.y, z * h.z));
            At = was;
            _shift = Vector2.zero;
            return this;
        }
        Vector2 _shift;

        public static readonly float[] Two = { -1f, 1f };

        /// <summary>Turned round the axis `up` through c: radius and height, from one end to the other. Smooth, but where the profile bends sharply.</summary>
        public GearKit Turn(Material m, Vector3 c, Vector3 up, int seg, params float[] rh)
        {
            var t = Of(m);
            var q = Quaternion.FromToRotation(Vector3.up, up);
            int n = rh.Length / 2;
            float run = 0f;
            for (int i = 0; i + 1 < n; i++)
            {
                Vector2 a = new Vector2(rh[i * 2], rh[i * 2 + 1]), b = new Vector2(rh[i * 2 + 2], rh[i * 2 + 3]), d = b - a;
                Vector2 N(int k)
                {
                    if (k < 0 || k + 1 >= n)
                        return Vector2.zero;
                    var e = new Vector2(rh[k * 2 + 2] - rh[k * 2], rh[k * 2 + 3] - rh[k * 2 + 1]).normalized;
                    return new Vector2(e.y, -e.x);
                }
                Vector2 me = N(i), na = Vector2.Dot(me, N(i - 1)) > 0.6f ? (me + N(i - 1)).normalized : me, nb = Vector2.Dot(me, N(i + 1)) > 0.6f ? (me + N(i + 1)).normalized : me;
                float round = Mathf.Max(1f, Mathf.Round(Mathf.PI * 2f * Mathf.Max(a.x, b.x) * 1.0f / 0.5f)) * 0.5f;
                int o = _v.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float ang = s * Mathf.PI * 2f / seg, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    Add(c + q * new Vector3(a.x * cs, a.y, a.x * sn), q * new Vector3(na.x * cs, na.y, na.x * sn), new Vector2(round * s / seg, run));
                    Add(c + q * new Vector3(b.x * cs, b.y, b.x * sn), q * new Vector3(nb.x * cs, nb.y, nb.x * sn), new Vector2(round * s / seg, run + d.magnitude));
                }
                for (int s = 0; s < seg; s++)
                {
                    int p = o + s * 2;
                    t.Add(p); t.Add(p + 1); t.Add(p + 3); t.Add(p); t.Add(p + 3); t.Add(p + 2);
                }
                run += d.magnitude;
            }
            return this;
        }

        /// <summary>A flat round sheet facing up, its picture laid across it.</summary>
        public GearKit Sheet(Material m, float r, int seg)
        {
            var t = Of(m);
            int o = Add(Vector3.zero, Vector3.up, Vector2.zero);
            for (int s = 0; s <= seg; s++)
            {
                float a = s * Mathf.PI * 2f / seg;
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                Add(p, Vector3.up, new Vector2(p.x, p.z));
            }
            for (int s = 0; s < seg; s++) { t.Add(o); t.Add(o + s + 2); t.Add(o + s + 1); }
            return this;
        }

        /// <summary>A ball, or an egg.</summary>
        public GearKit Ball(Material m, Vector3 c, Vector3 r, int seg = 14, int rings = 8)
        {
            var t = Of(m);
            int o = _v.Count;
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg, b = Mathf.PI * j / rings - Mathf.PI * 0.5f;
                    var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                    Add(c + Vector3.Scale(d, r), new Vector3(d.x / r.x, d.y / r.y, d.z / r.z), new Vector2((float)i / seg, (float)j / rings));
                }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int p = o + j * (seg + 1) + i, q = p + seg + 1;
                    t.Add(p); t.Add(q); t.Add(q + 1); t.Add(p); t.Add(q + 1); t.Add(p + 1);
                }
            return this;
        }

        /// <summary>A tube along the points.</summary>
        public GearKit Tube(Material m, float r, int seg, params Vector3[] ps)
        {
            var t = Of(m);
            int o = _v.Count;
            float run = 0f;
            Vector3 side = Vector3.zero;
            for (int k = 0; k < ps.Length; k++)
            {
                var d = (k == 0 ? ps[1] - ps[0] : k == ps.Length - 1 ? ps[k] - ps[k - 1] : (ps[k + 1] - ps[k]).normalized + (ps[k] - ps[k - 1]).normalized).normalized;
                side = k == 0 ? Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized : (side - d * Vector3.Dot(side, d)).normalized;
                var up = Vector3.Cross(side, d);
                if (k > 0)
                    run += Vector3.Distance(ps[k], ps[k - 1]);
                for (int s = 0; s <= seg; s++)
                {
                    float a = s * Mathf.PI * 2f / seg;
                    var n = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    Add(ps[k] + n * r, n, new Vector2(s * r * 6.283f / seg, run));
                }
            }
            for (int k = 0; k + 1 < ps.Length; k++)
                for (int s = 0; s < seg; s++)
                {
                    int p = o + k * (seg + 1) + s, q = p + seg + 1;
                    t.Add(p); t.Add(p + 1); t.Add(q + 1); t.Add(p); t.Add(q + 1); t.Add(q);
                }
            foreach (int end in new[] { 0, ps.Length - 1 })
            {
                var d = end == 0 ? (ps[0] - ps[1]).normalized : (ps[end] - ps[end - 1]).normalized;
                var ring = new Vector3[seg];
                for (int s = 0; s < seg; s++)
                    ring[s] = At.inverse.MultiplyPoint3x4(_v[o + end * (seg + 1) + s]);
                Face(t, d, ring);
            }
            return this;
        }

        /// <summary>A flat shape with a thickness, in the plane of x and y (corners in order round it, seen from +z; it may have notches: fanned from `heart`).</summary>
        public GearKit Plate(Material face, Material edge, Vector3 c, float thick, Vector2 heart, params Vector2[] ps)
        {
            var t = Of(face);
            for (int i = 0; i < ps.Length; i++)
            {
                Vector2 a = ps[i], b = ps[(i + 1) % ps.Length];
                Vector3 A(Vector2 p, float z) => c + new Vector3(p.x, p.y, z * thick * 0.5f);
                foreach (float z in Two)
                    Face(t, Vector3.forward * z, A(heart, z), A(a, z), A(b, z));
                var n = new Vector3(b.y - a.y, a.x - b.x, 0).normalized;
                if (Vector2.Dot(n, (a + b) * 0.5f - heart) < 0f)
                    n = -n;
                Face(Of(edge), n, A(a, -1), A(b, -1), A(b, 1), A(a, 1));
            }
            return this;
        }

        public GameObject Done(Transform parent, string name, bool shadow = true)
        {
            var mesh = new Mesh { name = "yard " + name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, subMeshCount = _t.Count };
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            for (int i = 0; i < _t.Count; i++)
                mesh.SetTriangles(_t[i], i);
            mesh.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterials = _mats.ToArray();
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }
    }

    /// <summary>What the yard's gear is made of: a few small pictures painted once, and materials with them (no pack needed).</summary>
    static class GearMats
    {
        static readonly Dictionary<string, Material> _m = new Dictionary<string, Material>();
        static readonly Dictionary<string, Texture2D> _p = new Dictionary<string, Texture2D>();

        static float H(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269504);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65536f;
            }
        }

        /// <summary>Noise that repeats: nx by ny bumps over the picture.</summary>
        static float N(float u, float v, int nx, int ny, int seed)
        {
            float x = u * nx, y = v * ny;
            int x0 = (int)x, y0 = (int)y;
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float A(int i, int j) => H((x0 + i) % nx, (y0 + j) % ny, seed);
            return Mathf.Lerp(Mathf.Lerp(A(0, 0), A(1, 0), fx), Mathf.Lerp(A(0, 1), A(1, 1), fx), fy);
        }

        static Texture2D Pic(string name, Func<float, float, Color> at, int size = 256)
        {
            if (_p.TryGetValue(name, out var t) && t != null)
                return t;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = at((x + 0.5f) / size, (y + 0.5f) / size);
            t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "yard " + name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            t.SetPixels(px);
            t.Apply(true, true);
            return _p[name] = t;
        }

        static Color G(float g) => new Color(g, g, g, 1f);

        /// <summary>Grain along u, a knot here and there, weathered.</summary>
        static Texture2D Grain() => Pic("grain", (u, v) =>
        {
            float bend = 0.05f * N(u, v, 3, 3, 1), g = N(u, (v + bend) % 1f, 3, 40, 2) * 0.5f + N(u, (v + bend) % 1f, 6, 90, 3) * 0.5f;
            float crack = N(u, (v + bend) % 1f, 4, 64, 4) > 0.86f ? 0.55f : 1f;
            return G(Mathf.Clamp01((0.5f + 0.55f * g) * crack * (0.86f + 0.2f * N(u, v, 5, 5, 5))));
        });
        /// <summary>Paint or bare metal that has been knocked about.</summary>
        static Texture2D Worn() => Pic("worn", (u, v) =>
        {
            float g = 0.86f + 0.14f * N(u, v, 6, 6, 11);
            float chip = N(u, v, 14, 14, 12) * 0.65f + N(u, v, 37, 37, 13) * 0.35f;
            if (chip > 0.8f)
                return new Color(0.5f, 0.4f, 0.34f, 1f);
            if (N(u, v, 5, 80, 14) > 0.9f)
                g *= 0.8f;
            return G(g);
        });
        static Texture2D Rusty() => Pic("rusty", (u, v) =>
        {
            float a = N(u, v, 7, 7, 21) * 0.55f + N(u, v, 23, 23, 22) * 0.3f + N(u, v, 61, 61, 23) * 0.15f, drip = N(u, v, 26, 3, 24);
            var c = Color.Lerp(new Color(0.24f, 0.12f, 0.07f), new Color(0.62f, 0.3f, 0.14f), a);
            return Color.Lerp(c, new Color(0.36f, 0.34f, 0.33f), Mathf.Clamp01((drip * 0.6f + a * 0.5f - 0.62f) * 5f));
        });
        static Texture2D Rubbery() => Pic("rubber", (u, v) => G(0.72f + 0.2f * N(u, v, 9, 9, 31) + 0.12f * N(u, v, 70, 70, 32)));
        static Texture2D Cloth() => Pic("cloth", (u, v) =>
        {
            float w = 0.5f + 0.25f * Mathf.Sin(u * 6.2832f * 48f) + 0.25f * Mathf.Sin(v * 6.2832f * 48f);
            return G(0.7f + 0.16f * w + 0.18f * (N(u, v, 5, 5, 41) - 0.4f));
        });

        static Material Make(string name, Func<Texture2D> pic, Color c, float smooth, float metal, float tile)
        {
            if (_m.TryGetValue(name, out var m) && m != null)
                return m;
            m = Mats.Lit(c, "yard " + name);
            m.SetTexture("_BaseMap", pic());
            m.SetTextureScale("_BaseMap", Vector2.one / tile);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return _m[name] = m;
        }

        static Texture2D Card() => Pic("card", (u, v) => G(0.86f + 0.05f * Mathf.Sin(u * 6.2832f * 60f) + 0.1f * N(u, v, 4, 4, 61) + (N(u, v, 6, 5, 62) > 0.86f ? -0.16f : 0f)));
        /// <summary>Light on the bottom of a tank: a bright net.</summary>
        static Texture2D Net() => Pic("net", (u, v) =>
        {
            float a = 1f - Mathf.Abs(N(u, v, 6, 6, 71) * 2f - 1f), b = 1f - Mathf.Abs(N(u, v, 11, 11, 72) * 2f - 1f), k = Mathf.Pow(Mathf.Clamp01(a * 0.62f + b * 0.42f), 9f);
            return Color.Lerp(new Color(0.02f, 0.13f, 0.17f), new Color(0.2f, 0.62f, 0.66f), k);
        });
        public static Material Cardboard => Make("cardboard", Card, new Color(0.7f, 0.5f, 0.32f), 0.08f, 0f, 0.6f);
        public static Material Water
        {
            get
            {
                var m = Make("water", Net, Color.white, 0.97f, 0f, 1.6f);
                Mats.Glow(m, new Color(0.2f, 0.2f, 0.2f));
                m.SetTexture("_EmissionMap", Net());
                return m;
            }
        }

        public static Material Wood => Make("wood", Grain, new Color(0.72f, 0.5f, 0.32f), 0.12f, 0f, 0.8f);
        public static Material OldWood => Make("old wood", Grain, new Color(0.46f, 0.36f, 0.3f), 0.08f, 0f, 0.8f);
        public static Material Steel => Make("steel", Worn, new Color(0.62f, 0.64f, 0.68f), 0.55f, 0.7f, 0.6f);
        public static Material Dark => Make("dark steel", Worn, new Color(0.17f, 0.17f, 0.19f), 0.5f, 0.4f, 0.6f);
        public static Material Rust => Make("rust", Rusty, Color.white, 0.18f, 0.1f, 1.2f);
        public static Material Rubber => Make("rubber", Rubbery, new Color(0.085f, 0.085f, 0.09f), 0.3f, 0f, 0.5f);
        public static Material Mat => Make("mat", Cloth, new Color(0.12f, 0.12f, 0.14f), 0.25f, 0f, 0.4f);
        /// <summary>Old roofing, two of a kind and dull: what lies in front of it is to be seen.</summary>
        public static Material Tin(int i) => Make("tin " + i, Worn, i == 0 ? new Color(0.3f, 0.29f, 0.3f) : new Color(0.33f, 0.23f, 0.19f), 0.3f, 0.2f, 1.1f);
        public static Material Canvas => Make("canvas", Cloth, new Color(0.8f, 0.76f, 0.66f), 0.05f, 0f, 0.4f);
        public static Material Sack => Make("sack", Cloth, new Color(0.78f, 0.6f, 0.4f), 0.05f, 0f, 0.3f);
        public static Material Tape => Make("tape", Worn, new Color(0.66f, 0.67f, 0.7f), 0.45f, 0f, 0.4f);
        public static Material Glass => Make("bottle", Rubbery, new Color(0.28f, 0.12f, 0.03f), 0.92f, 0f, 0.3f);

        /// <summary>Knocked-about paint in a colour.</summary>
        public static Material Paint(Color c, float smooth = 0.5f) => Make("paint " + ColorUtility.ToHtmlStringRGB(c) + smooth, Worn, c, smooth, 0f, 0.7f);
        /// <summary>Clean and shiny, in a colour (balloons, plastic).</summary>
        public static Material Shiny(Color c)
        {
            string k = "shiny " + ColorUtility.ToHtmlStringRGB(c);
            if (_m.TryGetValue(k, out var m) && m != null)
                return m;
            m = Mats.Lit(c, "yard " + k);
            m.SetFloat("_Smoothness", 0.86f);
            return _m[k] = m;
        }
        public static Material Glow(string name, Color c, Color light) => _m.TryGetValue(name, out var m) && m != null ? m : _m[name] = Mats.Glowing(c, light, "yard " + name);

        /// <summary>A beach ball's panels round a ball's own uv: a colour and an old white, scuffed.</summary>
        public static Material Panels(string name, Color c)
        {
            if (_m.TryGetValue(name, out var m) && m != null)
                return m;
            m = Mats.Lit(Color.white, "yard " + name);
            m.SetTexture("_BaseMap", Pic(name, (u, v) =>
            {
                float p = u * 6f, edge = Mathf.Abs(p - Mathf.Round(p));
                var k = (int)p % 2 == 0 ? c : new Color(0.9f, 0.85f, 0.74f);
                if (v > 0.93f || v < 0.07f)
                    k = new Color(0.12f, 0.12f, 0.14f);
                else if (edge < 0.025f)
                    k *= 0.55f;
                k *= 0.84f + 0.2f * N(u, v, 8, 6, 51);
                if (N(u, v, 20, 16, 52) * 0.6f + N(u, v, 50, 40, 53) * 0.4f > 0.72f)
                    k = Color.Lerp(k, new Color(0.3f, 0.2f, 0.14f), 0.6f);
                k.a = 1f;
                return k;
            }));
            m.SetFloat("_Smoothness", 0.55f);
            return _m[name] = m;
        }
    }
}
