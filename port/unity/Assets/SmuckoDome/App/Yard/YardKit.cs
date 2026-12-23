using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// What the yard's code-made things are welded together from: bars, plates, turned parts and bent tubes, each in a finish (worn
    /// enamel, rust, steel, wood...) out of ONE picture (Resources/Yard/garage_paint, tools/gen_yard_garage.py), so a whole vehicle is one mesh and
    /// one material. Unity space, metres. Drawing only: never a collider.
    /// </summary>
    public sealed class YardKit
    {
        /// <summary>The picture's 4 x 4 places, row by row from the top.</summary>
        public enum Finish { Red, Green, Yellow, Cream, Steel, Chrome, Rubber, Vinyl, Rust, Zinc, Wood, DarkWood, Brass, Tape, Blue, Sack }

        /// <summary>This much of a thing fits in a finish's place (m); anything longer is squeezed.</summary>
        const float Span = 1.1f, Rim = 0.03f;
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();
        int _seed;
        /// <summary>Everything added from now on is put here (a wheel's or a tilted part's own frame).</summary>
        public Matrix4x4 At = Matrix4x4.identity;

        public int Triangles => _t.Count / 3;

        static Material? _mat;
        public static Material Mat
        {
            get
            {
                if (_mat != null)
                    return _mat;
                var m = new Material(Mats.Template(Mats.LitName)) { name = "yard garage" };
                var c = Resources.Load<Texture2D>("Yard/garage_paint");
                var g = Resources.Load<Texture2D>("Yard/garage_gloss");
                m.color = Color.white;
                m.SetTexture("_BaseMap", c);
                m.SetFloat("_Metallic", 0.1f);
                if (g != null)
                {
                    m.SetTexture("_MetallicGlossMap", g);
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetFloat("_Smoothness", 1f);
                }
                return _mat = m;
            }
        }

        /// <summary>The triangles from vertex b0 / index t0 on get their place in the finish: uv given in metres.</summary>
        void Skin(Finish f, int b0)
        {
            var lo = new Vector2(1e9f, 1e9f);
            var hi = -lo;
            for (int i = b0; i < _uv.Count; i++)
            {
                lo = Vector2.Min(lo, _uv[i]);
                hi = Vector2.Max(hi, _uv[i]);
            }
            var size = hi - lo;
            var k = new Vector2(Mathf.Min(1f / Span, 1f / Mathf.Max(size.x, 1e-4f)), Mathf.Min(1f / Span, 1f / Mathf.Max(size.y, 1e-4f)));
            // (each piece somewhere else in the finish, the same on every peer)
            _seed++;
            var free = Vector2.one - Vector2.Scale(size, k);
            var off = new Vector2(Mathf.Repeat(_seed * 0.618f, 1f) * free.x, Mathf.Repeat(_seed * 0.379f, 1f) * free.y);
            int c = (int)f % 4, r = 3 - (int)f / 4;
            for (int i = b0; i < _uv.Count; i++)
            {
                var p = Vector2.Scale(_uv[i] - lo, k) + off;
                _uv[i] = new Vector2((c + Rim + p.x * (1f - 2f * Rim)) / 4f, (r + Rim + p.y * (1f - 2f * Rim)) / 4f);
            }
        }

        int Vert(Vector3 p, Vector3 n, Vector2 uv)
        {
            _v.Add(At.MultiplyPoint3x4(p));
            _n.Add(At.MultiplyVector(n).normalized);
            _uv.Add(uv);
            return _v.Count - 1;
        }

        /// <summary>A triangle that faces the way its corners' normals do.</summary>
        void Tri(int a, int b, int c)
        {
            var x = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
            if (x.sqrMagnitude < 1e-14f)
                return;
            _t.Add(a);
            bool ok = Vector3.Dot(x, _n[a] + _n[b] + _n[c]) >= 0f;
            _t.Add(ok ? b : c);
            _t.Add(ok ? c : b);
        }

        void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>A box with its edges taken off. top: the upper face shrunk to this much of the lower one (x, z).</summary>
        public YardKit Box(Finish f, Vector3 c, Vector3 size, Quaternion? rot = null, float bevel = 0.012f, Vector2? top = null)
        {
            var q = rot ?? Quaternion.identity;
            var h = size * 0.5f;
            float r = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.6f);
            var tp = top ?? Vector2.one;
            int b0 = _v.Count;
            Vector3 Out(Vector3 p)
            {
                float k = Mathf.InverseLerp(-h.y, h.y, p.y);
                return c + q * new Vector3(p.x * Mathf.Lerp(1f, tp.x, k), p.y, p.z * Mathf.Lerp(1f, tp.y, k));
            }
            void Face(Vector3 n, Vector3 a, Vector3 b, Vector3 d, Vector3 e)
            {
                bool flat = Mathf.Abs(n.y) > 0.8f, side = !flat && Mathf.Abs(n.x) > Mathf.Abs(n.z);
                Vector2 U(Vector3 p)
                {
                    var m = flat ? new Vector2(p.x, p.z) : side ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    return size.x > size.y * 2.5f && size.x > size.z ? new Vector2(flat ? p.z : p.y, p.x) : m;   // (the grain runs along it)
                }
                Vector3 pa = Out(a), pb = Out(b), pd = Out(d), pe = Out(e);
                var g = Vector3.Cross(pb - pa, pd - pa);
                var nn = (tp == Vector2.one || g.sqrMagnitude < 1e-12f ? q * n : g.normalized * Mathf.Sign(Vector3.Dot(g, q * n)));
                Quad(Vert(pa, nn, U(a)), Vert(pb, nn, U(b)), Vert(pd, nn, U(d)), Vert(pe, nn, U(e)));
            }
            for (int ax = 0; ax < 3; ax++)
            {
                int u = (ax + 1) % 3, w = (ax + 2) % 3;
                Vector3 P(float x, float y, float z) { var p = Vector3.zero; p[ax] = x; p[u] = y; p[w] = z; return p; }
                for (int s = -1; s <= 1; s += 2)
                {
                    Face(P(s, 0, 0), P(s * h[ax], -h[u] + r, -h[w] + r), P(s * h[ax], h[u] - r, -h[w] + r), P(s * h[ax], h[u] - r, h[w] - r), P(s * h[ax], -h[u] + r, h[w] - r));
                    for (int s2 = -1; s2 <= 1; s2 += 2)   // the edge along w between the faces (ax, s) and (u, s2)
                        Face(P(s, s2, 0).normalized, P(s * h[ax], s2 * (h[u] - r), -h[w] + r), P(s * (h[ax] - r), s2 * h[u], -h[w] + r),
                            P(s * (h[ax] - r), s2 * h[u], h[w] - r), P(s * h[ax], s2 * (h[u] - r), h[w] - r));
                }
            }
            for (int i = 0; i < 8; i++)
            {
                var s = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1);
                var n = q * s.normalized;
                Vector3 K(int ax) { var p = Vector3.Scale(s, h - Vector3.one * r); p[ax] = s[ax] * h[ax]; return p; }
                Tri(Vert(Out(K(0)), n, Vector2.zero), Vert(Out(K(1)), n, new Vector2(r, 0)), Vert(Out(K(2)), n, new Vector2(0, r)));
            }
            Skin(f, b0);
            return this;
        }

        /// <summary>A turned part round rot's up axis: profile (radius, height) from the bottom up, or round a ring's section when
        /// closed; smooth where the profile bends less than 40 degrees.</summary>
        public YardKit Turn(Finish f, Vector3 at, Quaternion rot, int seg, bool closed, params Vector2[] prof)
        {
            int b0 = _v.Count, n = prof.Length, spans = closed ? n : n - 1;
            Vector2 Dir(int i) => (prof[(i + 1) % n] - prof[i % n]).normalized;
            Vector2 Side(int i) { var d = Dir(i); return new Vector2(d.y, -d.x); }
            Vector2 Norm(int span, int corner)   // the normal of this span at that end
            {
                int other = corner == 0 ? span - 1 : span + 1;
                if (closed)
                    other = (other + n) % n;
                else if (other < 0 || other >= spans)
                    return Side(span);
                return Vector2.Dot(Dir(span), Dir(other)) > 0.76f ? (Side(span) + Side(other)).normalized : Side(span);
            }
            float along = 0f;
            for (int i = 0; i < spans; i++)
            {
                Vector2 a = prof[i], b = prof[(i + 1) % n], na = Norm(i, 0), nb = Norm(i, 1);
                float len = (b - a).magnitude, rr = Mathf.Max(a.x, b.x);
                int s0 = _v.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float w = s * Mathf.PI * 2f / seg, cs = Mathf.Cos(w), sn = Mathf.Sin(w), u = w * Mathf.Min(rr, 0.35f);
                    Vert(at + rot * new Vector3(a.x * cs, a.y, a.x * sn), rot * new Vector3(na.x * cs, na.y, na.x * sn), new Vector2(u, along));
                    Vert(at + rot * new Vector3(b.x * cs, b.y, b.x * sn), rot * new Vector3(nb.x * cs, nb.y, nb.x * sn), new Vector2(u, along + len));
                }
                along += len;
                for (int s = 0; s < seg; s++)
                    Quad(s0 + s * 2, s0 + s * 2 + 1, s0 + s * 2 + 3, s0 + s * 2 + 2);
            }
            Skin(f, b0);
            return this;
        }

        /// <summary>A round bar between two points, with ends.</summary>
        public YardKit Rod(Finish f, Vector3 a, Vector3 b, float r, int seg = 8, float r2 = -1f)
        {
            float len = (b - a).magnitude;
            return Turn(f, a, Quaternion.FromToRotation(Vector3.up, (b - a) / Mathf.Max(len, 1e-5f)), seg, false,
                new Vector2(0, 0), new Vector2(r, 0), new Vector2(r2 < 0f ? r : r2, len), new Vector2(0, len));
        }

        /// <summary>A bent tube through the points (a wire basket's wire, a frame, a hose).</summary>
        public YardKit Tube(Finish f, float r, int sides, bool closed, params Vector3[] p)
        {
            int b0 = _v.Count, n = p.Length;
            var up = Vector3.zero;
            float along = 0f;
            for (int i = 0; i < n + (closed ? 1 : 0); i++)
            {
                int k = i % n;
                var d = ((closed || k < n - 1 ? p[(k + 1) % n] - p[k] : Vector3.zero).normalized + (closed || k > 0 ? p[k] - p[(k + n - 1) % n] : Vector3.zero).normalized).normalized;
                if (up == Vector3.zero)
                    up = Vector3.Cross(d, Mathf.Abs(d.y) > 0.8f ? Vector3.right : Vector3.up);
                up = Vector3.ProjectOnPlane(up, d).normalized;
                var side = Vector3.Cross(d, up);
                if (i > 0)
                    along += (p[k] - p[(k + n - 1) % n]).magnitude;
                for (int s = 0; s <= sides; s++)
                {
                    float w = s * Mathf.PI * 2f / sides;
                    var o = up * Mathf.Cos(w) + side * Mathf.Sin(w);
                    Vert(p[k] + o * r, o, new Vector2(w * r, along));
                    if (i > 0 && s > 0)
                        Quad(_v.Count - 1, _v.Count - 2, _v.Count - 3 - sides, _v.Count - 2 - sides);
                }
            }
            Skin(f, b0);
            return this;
        }

        /// <summary>Points on a smooth curve through p (for <see cref="Tube"/>).</summary>
        public static Vector3[] Bend(int steps, params Vector3[] p)
        {
            var o = new List<Vector3>();
            for (int i = 0; i + 1 < p.Length; i++)
                for (int s = 0; s < steps; s++)
                {
                    Vector3 a = p[Mathf.Max(i - 1, 0)], b = p[i], c = p[i + 1], d = p[Mathf.Min(i + 2, p.Length - 1)];
                    float t = s / (float)steps;
                    o.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
                }
            o.Add(p[p.Length - 1]);
            return o.ToArray();
        }

        /// <summary>A skin over rings of as many points each (a tub, a mudguard, a hood); round: each ring is closed. out: the side it's seen
        /// from is away from the rings' middles (else towards them); both: from either side.</summary>
        public YardKit Loft(Finish f, IList<Vector3[]> rings, bool round, bool outward = true, bool both = false)
        {
            for (int pass = 0; pass < (both ? 2 : 1); pass++)
            {
                bool o = pass == 0 ? outward : !outward;
                int b0 = _v.Count, m = rings[0].Length, w = round ? m + 1 : m;
                Vector3 G(int i, int j) => rings[Mathf.Clamp(i, 0, rings.Count - 1)][round ? (j + m) % m : Mathf.Clamp(j, 0, m - 1)];
                float v = 0f;
                for (int i = 0; i < rings.Count; i++)
                {
                    var mid = Vector3.zero;
                    foreach (var p in rings[i])
                        mid += p / m;
                    if (i > 0)
                        v += (G(i, 0) - G(i - 1, 0)).magnitude;
                    float u = 0f;
                    for (int j = 0; j < w; j++)
                    {
                        var nn = Vector3.Cross(G(i + 1, j) - G(i - 1, j), G(i, j + 1) - G(i, j - 1)).normalized;
                        // (which way is out: once for the whole skin, by its first ring's middle)
                        _hint = i == 0 && j == 0 ? Mathf.Sign(Vector3.Dot(nn, G(0, 0) - mid) + 1e-6f) : _hint;
                        if (j > 0)
                            u += (G(i, j) - G(i, j - 1)).magnitude;
                        Vert(G(i, j), nn * (_hint * (o ? 1f : -1f)), new Vector2(u, v));
                        if (i > 0 && j > 0)
                            Quad(_v.Count - 1, _v.Count - 2, _v.Count - 2 - w, _v.Count - 1 - w);
                    }
                }
                Skin(f, b0);
            }
            return this;
        }
        float _hint = 1f;

        /// <summary>A ring of a rounded rectangle, level, n points; sharp: 2 = an ellipse, more = squarer.</summary>
        public static Vector3[] Ring(Vector3 mid, float hx, float hz, int n, float sharp = 4f)
        {
            var o = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float w = i * Mathf.PI * 2f / n, c = Mathf.Cos(w), s = Mathf.Sin(w), k = 2f / sharp;
                o[i] = mid + new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), k) * hx, 0f, Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), k) * hz);
            }
            return o;
        }

        /// <summary>A tyre on its rim round the x axis, at the middle.</summary>
        public YardKit Wheel(float r, float width, Finish rim, int seg = 16, bool lugs = false)
        {
            var q = Quaternion.Euler(0, 0, -90f);
            float h = width * 0.5f, i = r * 0.58f;
            Turn(Finish.Rubber, Vector3.zero, q, seg, false, new Vector2(i, -h * 0.75f), new Vector2(r * 0.86f, -h), new Vector2(r * 0.97f, -h * 0.72f), new Vector2(r, 0f),
                new Vector2(r * 0.97f, h * 0.72f), new Vector2(r * 0.86f, h), new Vector2(i, h * 0.75f));
            foreach (float s in new[] { -1f, 1f })
                Turn(rim, Vector3.zero, s > 0 ? q : Quaternion.Euler(0, 0, 90f), Mathf.Max(8, seg * 3 / 4), false, new Vector2(i * 1.04f, h * 0.78f), new Vector2(i * 0.9f, h * 0.8f), new Vector2(i * 0.8f, h * 0.35f),
                    new Vector2(i * 0.35f, h * 0.45f), new Vector2(i * 0.3f, h * 0.85f), new Vector2(0f, h * 0.9f));
            if (lugs)
                for (int k = 0; k < seg; k++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var turn = Quaternion.Euler((k + (s > 0 ? 0.5f : 0f)) * 360f / seg, 0, 0);
                        Box(Finish.Rubber, turn * new Vector3(s * h * 0.5f, r * 0.985f, 0), new Vector3(h * 0.95f, r * 0.07f, r * 0.12f), turn * Quaternion.Euler(0, s * 28f, 0), 0.004f);
                    }
            return this;
        }

        static readonly Dictionary<string, Mesh> _made = new Dictionary<string, Mesh>();

        /// <summary>The thing called key under parent: put together by `weld` the first time, its mesh kept for the next (the yard is built
        /// anew after every match).</summary>
        public static GameObject Make(string key, Transform parent, string name, System.Action<YardKit> weld, Vector3 at = default, bool shadow = true)
        {
            if (!_made.TryGetValue(key, out var m) || m == null)
            {
                var k = new YardKit();
                weld(k);
                _made[key] = m = k.Done("yard " + key);
            }
            return Show(m, Mat, parent, name, at, shadow);
        }

        Mesh Done(string name)
        {
            var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(SmuckoDome.Game.World.MeshCheck.Heal(_v, _n, _t));
            m.SetUVs(0, _uv);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }

        public static GameObject Show(Mesh m, Material mat, Transform parent, string name, Vector3 at = default, bool shadow = true)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }
    }
}
