using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Trees, bark, rock and timber made in code (port-only, Stampede Valley): one mesh and one material whatever they are. Each
    /// vertex points into a small painted atlas, a strip per stuff, dark at its foot and lit at its top, with dabs of paint for
    /// leaves, streaks for bark, layers for rock. Whole trees are made once and copied (<see cref="Add"/>) into the wood's blocks.
    /// Unity space, local to the parent. Looks only.
    /// </summary>
    public sealed class WildMesh
    {
        public enum S { Gold, Yellow, Orange, Red, Russet, Olive, Pine, Fir, Bark, Birch, Redwood, Heart, Rock, Tan, Straw, Plank, Paint, Trim, Snow, Dark, Canvas1, Canvas2, Canvas3, Rope,
            Jungle, Lime, Deep, Fern, Ruin, Mossy, Bloom, Mud,
            Sail, Plaster, Rose, Slate, Tar, Ochre, Kraken, Sucker }   // (Pirate Cove's)

        const int Strips = 40, StripW = 64, TexH = 512;
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();

        public int Verts => _v.Count;
        /// <summary>Where the next shapes go.</summary>
        public Matrix4x4 At = Matrix4x4.identity;

        static float H(int a, int b, int seed) => RockMesh.Hash(a, b, seed);

        /// <summary>u goes across a strip and back; shade 0 (its foot) .. 1 (its top).</summary>
        static Vector2 Uv(S s, float u, float shade)
            => new Vector2(((int)s + 0.14f + 0.72f * Mathf.PingPong(u, 1f)) / Strips, Mathf.Lerp(0.02f, 0.98f, Mathf.Clamp01(shade)));

        /// <summary>A spot on the paint, for a mesh somebody else makes (drawn with <see cref="Mat"/>).</summary>
        public static Vector2 Paint(S s, float u, float shade) => Uv(s, u, shade);

        public int Vertex(Vector3 p, Vector3 n, S s, float u, float shade)
        {
            _v.Add(At.MultiplyPoint3x4(p));
            _n.Add(At.MultiplyVector(n).normalized);
            _uv.Add(Uv(s, u, shade));
            return _v.Count - 1;
        }

        /// <summary>A triangle turned to face its own normals.</summary>
        public void Index(int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), _n[a] + _n[b] + _n[c]) < 0f)
                (b, c) = (c, b);
            _t.Add(a); _t.Add(b); _t.Add(c);
        }

        /// <summary>A flat four-sided face toward `face`; its strip runs up it (sh0 at a and b, sh1 at c and d).</summary>
        public WildMesh Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 face, S s, float sh0 = 0.35f, float sh1 = 0.8f, float u0 = 0f, float u1 = 1f)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f)
                n = Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(n, face) < 0f)
                n = -n;
            int i = Vertex(a, n, s, u0, sh0);
            Vertex(b, n, s, u1, sh0); Vertex(c, n, s, u1, sh1); Vertex(d, n, s, u0, sh1);
            Index(i, i + 1, i + 2);
            Index(i, i + 2, i + 3);
            return this;
        }

        public WildMesh Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 face, S s, float sh0 = 0.4f, float sh1 = 0.8f)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, face) < 0f)
                n = -n;
            int i = Vertex(a, n, s, 0f, sh0);
            Vertex(b, n, s, 1f, sh0); Vertex(c, n, s, 0.5f, sh1);
            Index(i, i + 1, i + 2);
            return this;
        }

        public WildMesh Box(Vector3 mid, Vector3 size, S s, Quaternion? rot = null, float sh = 0.6f)
        {
            var q = rot ?? Quaternion.identity;
            var h = size * 0.5f;
            Vector3 P(float x, float y, float z) => mid + q * new Vector3(x * h.x, y * h.y, z * h.z);
            float us = Mathf.Max(1f, Mathf.Max(size.x, size.z) * 0.6f);
            Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), q * Vector3.up, s, sh + 0.12f, sh + 0.25f, 0, us);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), q * Vector3.down, s, sh - 0.4f, sh - 0.4f);
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), q * Vector3.forward, s, sh - 0.2f, sh + 0.12f, 0, us);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), q * Vector3.back, s, sh - 0.2f, sh + 0.12f, 0, us);
            Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), q * Vector3.right, s, sh - 0.25f, sh + 0.05f, 0, us);
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), q * Vector3.left, s, sh - 0.25f, sh + 0.05f, 0, us);
            return this;
        }

        /// <summary>A round bar (a trunk, a branch, a log) from a to b, radius ra to rb; wob: how far from round it is.</summary>
        public WildMesh Limb(Vector3 a, Vector3 b, float ra, float rb, S s, int sides = 7, int seed = 0, float wob = 0f, bool caps = false, float sh0 = 0.25f, float sh1 = 0.8f)
        {
            var d = (b - a).normalized;
            var x = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var y = Vector3.Cross(d, x);
            int i = _v.Count;
            for (int k = 0; k <= sides; k++)
            {
                float t = k * Mathf.PI * 2f / sides, w = 1f - wob * H(k % sides, 1, seed);
                var o = x * Mathf.Cos(t) + y * Mathf.Sin(t);
                Vertex(a + o * (ra * w), o, s, k, sh0);
                Vertex(b + o * (rb * w), o, s, k, sh1);
            }
            for (int k = 0; k < sides; k++)
            {
                Index(i + k * 2, i + k * 2 + 1, i + k * 2 + 3);
                Index(i + k * 2, i + k * 2 + 3, i + k * 2 + 2);
            }
            if (caps)
                foreach (var (c, r, n) in new[] { (a, ra, -d), (b, rb, d) })
                {
                    int m = Vertex(c, n, S.Heart, 0.5f, 0.95f);
                    for (int k = 0; k <= sides; k++)
                    {
                        float t = k * Mathf.PI * 2f / sides;
                        Vertex(c + (x * Mathf.Cos(t) + y * Mathf.Sin(t)) * r * 0.97f, n, S.Heart, 0.5f, 0.1f);
                    }
                    for (int k = 0; k < sides; k++)
                        Index(m, m + 1 + k, m + 2 + k);
                }
            return this;
        }

        /// <summary>A lump of leaves (or a boulder: lump high, flat): smooth, shaded sh0 at its underside to sh1 on top; `from`: the
        /// crown's middle, which its light bends round.</summary>
        public WildMesh Blob(Vector3 c, Vector3 r, S s, int seed, float lump = 0.22f, float sh0 = 0.05f, float sh1 = 1f, Vector3? from = null, int nu = 9, int nv = 6)
        {
            int i0 = _v.Count;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float th = Mathf.PI * j / nv, ph = Mathf.PI * 2f * (i % nu) / nu + (j % 2) * Mathf.PI / nu;
                    var n = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    float w = 1f - lump * (j == 0 || j == nv ? 0.4f : H(i % nu, j, seed));
                    var p = c + Vector3.Scale(n, r) * w;
                    var o = from is Vector3 f ? (n + (p - f).normalized * 1.2f).normalized : n;
                    Vertex(p, o, s, i * 0.5f + seed * 0.37f, Mathf.Lerp(sh0, sh1, 0.5f + 0.5f * n.y) + 0.12f * (H(i % nu, j, seed + 3) - 0.5f));
                }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = i0 + j * (nu + 1) + i, b = a + 1, e = a + nu + 1, f = e + 1;
                    if (j > 0) Index(a, b, f);
                    if (j < nv - 1) Index(a, f, e);
                }
            return this;
        }

        /// <summary>A skirt of needles: a cone from its ragged hem up to its tip.</summary>
        public WildMesh Skirt(Vector3 hem, float r, float h, S s, int seed, float sh0, float sh1, int sides = 10)
        {
            int tip = Vertex(hem + Vector3.up * h, Vector3.up, s, 0.5f, sh1);
            for (int k = 0; k <= sides; k++)
            {
                int q = k % sides;
                float a = k * Mathf.PI * 2f / sides, w = q % 2 == 0 ? 1f : 0.78f + 0.1f * H(q, 2, seed);
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vertex(hem + o * (r * w) + Vector3.down * (h * 0.13f * w + 0.1f * H(q, 1, seed)), (o + Vector3.up * 0.55f).normalized, s, k * 0.5f + seed, sh0 + 0.1f * H(q, 3, seed));
            }
            for (int k = 0; k < sides; k++)
                Index(tip, tip + 1 + k, tip + 2 + k);
            int m = Vertex(hem + Vector3.up * h * 0.2f, Vector3.down, s, 0.5f, 0f);   // (its dark underside)
            for (int k = 0; k <= sides; k++)
                Vertex(_inv(_v[tip + 1 + k]), Vector3.down, s, 0.5f, 0.02f);
            for (int k = 0; k < sides; k++)
                Index(m, m + 1 + k, m + 2 + k);
            return this;
        }

        Vector3 _inv(Vector3 p) => At.inverse.MultiplyPoint3x4(p);

        /// <summary>A crag: a ragged faceted column, squarish, narrowing to `top` of its foot (as RockMesh.Butte, in this atlas).</summary>
        public WildMesh Crag(Vector3 foot, float rx, float rz, float h, float yawDeg, int seed, S s = S.Rock, int sides = 7, float top = 0.6f, float sh0 = 0.15f, float sh1 = 0.85f)
        {
            const int Rings = 3;
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            var p = new Vector3[Rings + 1, sides];
            for (int j = 0; j <= Rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + 0.5f * H(i, 0, seed)) * Mathf.PI * 2f / sides, f = (float)j / Rings;
                    float sq = 1f / Mathf.Max(Mathf.Abs(Mathf.Cos(a)), Mathf.Abs(Mathf.Sin(a)));
                    float k = Mathf.Lerp(1f, sq, 0.5f) * Mathf.Lerp(1f, top, f * f) * (0.84f + 0.32f * H(i, j, seed + 7));
                    float y = h * f + (j == 0 ? -0.8f : (H(i, j, seed + 13) - 0.5f) * h * 0.2f);
                    p[j, i] = foot + rot * new Vector3(Mathf.Cos(a) * rx * k, y, Mathf.Sin(a) * rz * k);
                }
            var mid = foot + Vector3.up * h * 0.5f;
            for (int j = 0; j < Rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int i2 = (i + 1) % sides;
                    var o = (p[j, i] + p[j, i2]) * 0.5f - mid;
                    o.y = 0f;
                    float tone = 0.16f * (H(i, j, seed + 21) - 0.5f), a = Mathf.Lerp(sh0, sh1, j / (float)Rings) + tone, b = Mathf.Lerp(sh0, sh1, (j + 1f) / Rings) + tone;
                    Quad(p[j, i], p[j, i2], p[j + 1, i2], p[j + 1, i], o, s, a, b, H(i, j, seed), H(i, j, seed) + 1.6f);
                }
            var cap = foot + Vector3.up * (h * 1.05f);
            for (int i = 0; i < sides; i++)
                Tri(p[Rings, i], p[Rings, (i + 1) % sides], cap, Vector3.up, s, sh1, sh1 + 0.1f);
            return this;
        }

        /// <summary>A tuft of grass: a few blades leaning out.</summary>
        public WildMesh Tuft(Vector3 c, float h, S s, int seed, int blades = 6)
        {
            for (int k = 0; k < blades; k++)
            {
                float a = k * 2.4f + H(k, 1, seed), l = h * (0.6f + 0.5f * H(k, 2, seed));
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-o.z, 0f, o.x) * (0.05f + 0.05f * h);
                var root = c + o * (0.1f * h);
                var n = (Vector3.up + o * 0.4f).normalized;
                int i = Vertex(root - side, n, s, 0.2f, 0.15f);
                Vertex(root + side, n, s, 0.8f, 0.15f);
                Vertex(root + o * (l * 0.45f) + Vector3.up * l, n, s, 0.5f, 0.95f);
                Index(i, i + 1, i + 2);
            }
            return this;
        }

        /// <summary>A copy of everything in o, placed by m.</summary>
        public void Add(WildMesh o, Matrix4x4 m)
        {
            int k = _v.Count;
            for (int i = 0; i < o._v.Count; i++)
            {
                _v.Add(m.MultiplyPoint3x4(o._v[i]));
                _n.Add(m.MultiplyVector(o._n[i]).normalized);
                _uv.Add(o._uv[i]);
            }
            foreach (int i in o._t)
                _t.Add(k + i);
        }

        /// <summary>How many corners and indices `first` and these copies come to (Grove.cs).</summary>
        internal static (int V, int T) Count(WildMesh? first, List<(WildMesh Of, Matrix4x4 M)> put)
        {
            int v = first?._v.Count ?? 0, t = first?._t.Count ?? 0;
            foreach (var (o, _) in put)
            {
                v += o._v.Count;
                t += o._t.Count;
            }
            return (v, t);
        }

        /// <summary>`first`, then a copy of each placed by its matrix (as <see cref="Add"/> would), into arrays that are long enough.</summary>
        internal static void Write(WildMesh? first, List<(WildMesh Of, Matrix4x4 M)> put, Vector3[] v, Vector3[] n, Vector2[] uv, int[] t)
        {
            int nv = 0, nt = 0;
            if (first != null)
            {
                first._v.CopyTo(v);
                first._n.CopyTo(n);
                first._uv.CopyTo(uv);
                first._t.CopyTo(t);
                (nv, nt) = (first._v.Count, first._t.Count);
            }
            foreach (var (o, m) in put)
            {
                int k = nv;
                for (int i = 0; i < o._v.Count; i++, nv++)
                {
                    v[nv] = m.MultiplyPoint3x4(o._v[i]);
                    n[nv] = m.MultiplyVector(o._n[i]).normalized;
                    uv[nv] = o._uv[i];
                }
                foreach (int i in o._t)
                    t[nt++] = k + i;
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(SmuckoDome.Game.World.MeshCheck.Heal(_v, _n, _t));
            m.SetUVs(0, _uv);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            return m;
        }

        public GameObject? Commit(Transform parent, string name, bool shadow = true)
        {
            if (_t.Count == 0)
                return null;
            if (!Away.On)
                return Build.Draws ? RockMesh.Put(parent, name, ToMesh(name), Mat, shadow) : null;
            Away.Post(() => RockMesh.Put(parent, name, ToMesh(name), Mat, shadow));
            return null;
        }

        // ------------------------------------------------------------------ the paint

        static Material? _mat;

        static WildMesh() => Pics.Dropped += () => _mat = _leaves = null;

        public static Material Mat
        {
            get
            {
                if (_mat != null)
                    return _mat;
                _mat = Mats.Lit(Color.white, "wild");
                _mat.SetTexture("_BaseMap", Atlas());
                _mat.SetFloat("_Smoothness", 0.04f);
                _mat.SetFloat("_Cull", (float)CullMode.Off);
                return _mat;
            }
        }

        static Material? _leaves;

        /// <summary>The same paint for trees and undergrowth: cut away right in front of the camera (Leaves.shader), so a chase camera
        /// goes through a crown without a black screen. The toon looks (--art=A|B) and the old one keep <see cref="Mat"/>.</summary>
        public static Material Leaves
        {
            get
            {
                if (_leaves != null)
                    return _leaves;
                var from = SmuckoDome.Game.World.ArtLook.On && !SmuckoDome.Game.World.ArtLook.Toon ? Resources.Load<Material>(Mats.Dir + "Leaves") : null;
                if (from == null || from.shader == null || !from.shader.isSupported)
                    return _leaves = Mat;
                _leaves = new Material(from) { name = "wild leaves" };
                _leaves.SetTexture("_BaseMap", Mat.GetTexture("_BaseMap"));
                _leaves.SetColor("_BaseColor", Mat.GetColor("_BaseColor"));
                foreach (var f in new[] { "_Smoothness", "_Metallic", "_Cull" })
                    _leaves.SetFloat(f, Mat.GetFloat(f));
                return _leaves;
            }
        }

        static readonly (Color Foot, Color Mid, Color Top, int Kind)[] Paints =
        {   // (kind: 0 leaves, 1 bark, 2 rock, 3 plain, 4 birch bark, 5 a cut log's rings)
            (new Color(0.42f, 0.2f, 0.04f), new Color(0.86f, 0.5f, 0.07f), new Color(1f, 0.76f, 0.2f), 0),        // gold
            (new Color(0.5f, 0.3f, 0.05f), new Color(0.93f, 0.68f, 0.12f), new Color(1f, 0.89f, 0.36f), 0),       // yellow
            (new Color(0.4f, 0.12f, 0.03f), new Color(0.88f, 0.34f, 0.05f), new Color(1f, 0.58f, 0.14f), 0),      // orange
            (new Color(0.28f, 0.04f, 0.03f), new Color(0.68f, 0.11f, 0.05f), new Color(0.93f, 0.28f, 0.1f), 0),   // red
            (new Color(0.24f, 0.1f, 0.04f), new Color(0.54f, 0.25f, 0.09f), new Color(0.78f, 0.44f, 0.18f), 0),   // russet
            (new Color(0.16f, 0.15f, 0.04f), new Color(0.4f, 0.38f, 0.1f), new Color(0.68f, 0.62f, 0.2f), 0),     // olive
            (new Color(0.03f, 0.08f, 0.07f), new Color(0.08f, 0.21f, 0.15f), new Color(0.22f, 0.4f, 0.24f), 0),   // pine
            (new Color(0.05f, 0.1f, 0.06f), new Color(0.14f, 0.27f, 0.13f), new Color(0.36f, 0.48f, 0.22f), 0),   // fir (the redwoods')
            (new Color(0.17f, 0.11f, 0.08f), new Color(0.36f, 0.24f, 0.16f), new Color(0.5f, 0.36f, 0.25f), 1),   // bark
            (new Color(0.5f, 0.45f, 0.38f), new Color(0.82f, 0.78f, 0.7f), new Color(0.93f, 0.9f, 0.82f), 4),     // birch
            (new Color(0.22f, 0.07f, 0.04f), new Color(0.47f, 0.17f, 0.09f), new Color(0.66f, 0.3f, 0.17f), 1),   // redwood
            (new Color(0.42f, 0.2f, 0.09f), new Color(0.8f, 0.52f, 0.28f), new Color(0.88f, 0.64f, 0.38f), 5),    // heartwood
            (new Color(0.2f, 0.17f, 0.17f), new Color(0.43f, 0.38f, 0.35f), new Color(0.68f, 0.6f, 0.52f), 2),    // rock
            (new Color(0.34f, 0.2f, 0.13f), new Color(0.66f, 0.43f, 0.27f), new Color(0.88f, 0.66f, 0.44f), 2),   // tan rock
            (new Color(0.4f, 0.26f, 0.08f), new Color(0.76f, 0.56f, 0.2f), new Color(0.97f, 0.82f, 0.42f), 0),    // straw
            (new Color(0.24f, 0.14f, 0.08f), new Color(0.5f, 0.32f, 0.18f), new Color(0.7f, 0.49f, 0.3f), 1),     // plank
            (new Color(0.24f, 0.03f, 0.03f), new Color(0.56f, 0.09f, 0.06f), new Color(0.74f, 0.17f, 0.11f), 1),  // barn paint
            (new Color(0.5f, 0.46f, 0.4f), new Color(0.84f, 0.8f, 0.72f), new Color(0.96f, 0.93f, 0.86f), 1),     // white trim
            (new Color(0.5f, 0.56f, 0.72f), new Color(0.84f, 0.88f, 0.96f), new Color(1f, 0.99f, 0.96f), 2),      // snow
            (new Color(0.02f, 0.015f, 0.015f), new Color(0.05f, 0.04f, 0.04f), new Color(0.1f, 0.08f, 0.07f), 3), // dark
            (new Color(0.5f, 0.2f, 0.05f), new Color(0.9f, 0.42f, 0.1f), new Color(1f, 0.62f, 0.25f), 3),         // canvas
            (new Color(0.05f, 0.2f, 0.24f), new Color(0.1f, 0.42f, 0.46f), new Color(0.25f, 0.6f, 0.6f), 3),
            (new Color(0.4f, 0.32f, 0.2f), new Color(0.78f, 0.68f, 0.48f), new Color(0.93f, 0.85f, 0.66f), 3),
            (new Color(0.3f, 0.24f, 0.14f), new Color(0.62f, 0.52f, 0.34f), new Color(0.8f, 0.7f, 0.5f), 3),      // rope
            (new Color(0.02f, 0.1f, 0.03f), new Color(0.11f, 0.4f, 0.09f), new Color(0.42f, 0.74f, 0.16f), 0),    // jungle leaves
            (new Color(0.08f, 0.22f, 0.02f), new Color(0.36f, 0.62f, 0.07f), new Color(0.8f, 0.92f, 0.26f), 0),   // lime
            (new Color(0.01f, 0.06f, 0.04f), new Color(0.03f, 0.2f, 0.11f), new Color(0.12f, 0.42f, 0.18f), 0),   // deep shade
            (new Color(0.03f, 0.14f, 0.05f), new Color(0.13f, 0.5f, 0.17f), new Color(0.5f, 0.84f, 0.34f), 3),    // big smooth leaves
            (new Color(0.2f, 0.17f, 0.12f), new Color(0.56f, 0.49f, 0.35f), new Color(0.84f, 0.76f, 0.56f), 2),   // carved stone
            (new Color(0.08f, 0.13f, 0.06f), new Color(0.32f, 0.38f, 0.2f), new Color(0.44f, 0.6f, 0.18f), 2),    // mossy stone
            (new Color(0.4f, 0.02f, 0.14f), new Color(0.9f, 0.1f, 0.34f), new Color(1f, 0.55f, 0.3f), 3),         // flowers
            (new Color(0.08f, 0.05f, 0.03f), new Color(0.26f, 0.17f, 0.09f), new Color(0.42f, 0.3f, 0.17f), 0),   // mud
            (new Color(0.5f, 0.4f, 0.28f), new Color(0.86f, 0.75f, 0.56f), new Color(1f, 0.94f, 0.78f), 1),       // sailcloth
            (new Color(0.52f, 0.42f, 0.3f), new Color(0.88f, 0.78f, 0.6f), new Color(0.97f, 0.9f, 0.75f), 6),     // plaster
            (new Color(0.46f, 0.2f, 0.14f), new Color(0.82f, 0.45f, 0.32f), new Color(0.95f, 0.62f, 0.46f), 6),   // rose plaster
            (new Color(0.08f, 0.11f, 0.16f), new Color(0.2f, 0.27f, 0.36f), new Color(0.4f, 0.5f, 0.58f), 2),     // slate
            (new Color(0.05f, 0.035f, 0.03f), new Color(0.15f, 0.1f, 0.08f), new Color(0.3f, 0.21f, 0.16f), 1),   // tarred timber
            (new Color(0.42f, 0.24f, 0.05f), new Color(0.85f, 0.56f, 0.13f), new Color(1f, 0.82f, 0.36f), 3),     // gilt
            (new Color(0.3f, 0.05f, 0.18f), new Color(0.48f, 0.09f, 0.23f), new Color(0.78f, 0.24f, 0.26f), 0),  // the kraken's hide
            (new Color(0.55f, 0.22f, 0.24f), new Color(0.92f, 0.56f, 0.46f), new Color(1f, 0.82f, 0.68f), 3),     // its suckers
        };

        static Texture2D Atlas()
        {
            int w = Strips * StripW;
            var sheet = new Pics.Sheet<Color>(w * TexH, px =>
            {
                Pics.Rows(Strips, s =>
                {
                    var (foot, mid, top, kind) = Paints[Mathf.Min(s, Paints.Length - 1)];
                    for (int y = 0; y < TexH; y++)
                        for (int x = 0; x < StripW; x++)
                        {
                            float f = (y + 0.5f) / TexH, k = 1f;
                            if (kind == 0)
                            {   // dabs: the nearest of a scatter of points, each its own tone
                                float best = 9f, tone = 0f;
                                int cx = x / 8, cy = y / 40;
                                for (int j = -1; j <= 1; j++)
                                    for (int i = -1; i <= 1; i++)
                                    {
                                        int gx = (cx + i + 8) % 8, gy = cy + j;
                                        float dx = (cx + i + H(gx, gy, 9100 + s)) * 8f - x, dy = ((gy + H(gx, gy, 9130 + s)) * 40f - y) * 0.2f, d = dx * dx + dy * dy;
                                        if (d < best || best > 8.9f && i == -1 && j == -1) { best = d; tone = H(gx, gy, 9160 + s); }
                                    }
                                f += 0.26f * (tone - 0.5f);
                                k = 0.94f + 0.12f * tone;
                            }
                            else if (kind == 1)
                                k = 0.8f + 0.3f * H(x / 4, y / 128, 9200 + s) + 0.08f * H(x / 2, y / 18, 9210 + s) - (H(x / 6, y / 192, 9220 + s) < 0.22f && x % 6 < 2 ? 0.28f : 0f);
                            else if (kind == 2)
                                k = 0.88f + 0.16f * H(0, y / 28, 9300 + s) + 0.1f * H(x / 8, y / 10, 9310 + s) - (H(0, y / 28, 9320 + s) < 0.3f && y % 28 < 4 ? 0.16f : 0f);
                            else if (kind == 4)
                                k = H(x / 18, y / 10, 9400) < 0.2f && y % 10 < 6 ? 0.28f : 0.94f + 0.08f * H(x, y / 4, 9410);
                            else if (kind == 6)
                                k = 0.93f + 0.09f * H(x / 7, y / 36, 9330 + s) + 0.04f * H(x / 2, y / 6, 9340 + s) - (H(x / 9, y / 44, 9350 + s) < 0.07f ? 0.14f : 0f);
                            else if (kind == 5)
                                k = 0.9f + 0.16f * Mathf.Sin(y * 0.28f);
                            f = Mathf.Clamp01(f);
                            var c = f < 0.5f ? Color.Lerp(foot, mid, f * 2f) : Color.Lerp(mid, top, f * 2f - 1f);
                            px[y * w + s * StripW + x] = new Color(c.r * k, c.g * k, c.b * k, 1f);
                        }
                });
            });
            return Pics.Of("wild atlas", sheet, () => new Texture2D(w, TexH, TextureFormat.RGBA32, 4, false) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 });
        }

        // ------------------------------------------------------------------ trees (about life size, their foot at 0)

        /// <summary>A broad tree: its trunk forks under a crown of lumps. Leaves start 5 m up or more.</summary>
        public static WildMesh Broad(S leaf, S under, int seed, float tall = 14f)
        {
            var m = new WildMesh();
            float crown = tall * 0.36f, mid = tall - crown * 1.02f;
            var fork = new Vector3(0.3f * (H(1, 1, seed) - 0.5f), tall * 0.4f, 0.3f * (H(1, 2, seed) - 0.5f));
            m.Limb(Vector3.down * 0.5f, new Vector3(0, tall * 0.09f, 0), 0.85f, 0.46f, S.Bark, 8, seed, 0.25f, false, 0f, 0.35f);
            m.Limb(new Vector3(0, tall * 0.085f, 0), fork, 0.46f, 0.34f, S.Bark, 8, seed, 0.2f, false, 0.35f, 0.7f);
            var c = new Vector3(0, mid, 0);
            for (int k = 0; k < 4; k++)
            {
                float a = k * 1.7f + seed;
                m.Limb(fork, c + new Vector3(Mathf.Cos(a) * crown * 0.6f, crown * (0.05f + 0.25f * H(k, 3, seed)), Mathf.Sin(a) * crown * 0.6f), 0.24f, 0.09f, S.Bark, 5, k, 0f, false, 0.4f, 0.6f);
            }
            m.Blob(c + Vector3.up * crown * 0.32f, Vector3.one * crown * 0.72f, leaf, seed, 0.2f, 0.15f, 1f, c);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f + 0.7f * H(k, 4, seed), r = crown * (0.42f + 0.12f * H(k, 5, seed)), y = crown * (-0.22f + 0.42f * H(k, 6, seed));
                m.Blob(c + new Vector3(Mathf.Cos(a) * crown * 0.62f, y, Mathf.Sin(a) * crown * 0.62f), new Vector3(r, r * 0.86f, r), k % 3 == 2 ? under : leaf, seed + 11 * k, 0.26f, 0f, 0.62f + 0.3f * (y / crown + 0.3f), c, 8, 5);
            }
            return m;
        }

        /// <summary>A birch or an aspen: a slim pale trunk, a tall narrow crown.</summary>
        public static WildMesh Slim(S leaf, int seed, float tall = 13f)
        {
            var m = new WildMesh();
            var lean = new Vector3((H(1, 1, seed) - 0.5f) * 1.2f, 0, (H(1, 2, seed) - 0.5f) * 1.2f);
            m.Limb(Vector3.down * 0.5f, lean * 0.4f + Vector3.up * tall * 0.45f, 0.3f, 0.2f, S.Birch, 7, seed, 0.1f, false, 0f, 0.55f);
            m.Limb(lean * 0.4f + Vector3.up * tall * 0.45f, lean + Vector3.up * tall * 0.9f, 0.2f, 0.06f, S.Birch, 6, seed, 0f, false, 0.55f, 1f);
            var c = lean * 0.7f + Vector3.up * tall * 0.68f;
            for (int k = 0; k < 9; k++)
            {
                float f = k / 8f, r = tall * (0.125f - 0.05f * Mathf.Abs(f - 0.3f) * 1.6f), a = k * 2.3f + seed;
                m.Blob(lean * (0.45f + 0.5f * f) + new Vector3(Mathf.Cos(a) * r * 0.7f, tall * (0.44f + 0.48f * f), Mathf.Sin(a) * r * 0.7f), new Vector3(r, r * 1.1f, r), leaf, seed + 7 * k, 0.24f, 0.1f + 0.25f * f, 0.7f + 0.3f * f, c, 8, 5);
            }
            return m;
        }

        /// <summary>A pine (or a larch gone gold).</summary>
        public static WildMesh Conifer(S leaf, int seed, float tall = 17f)
        {
            var m = new WildMesh();
            m.Limb(Vector3.down * 0.5f, Vector3.up * tall * 0.5f, 0.42f, 0.24f, S.Bark, 7, seed, 0.15f, false, 0.1f, 0.6f);
            const int N = 6;
            for (int k = 0; k < N; k++)
            {
                float f = (float)k / N, y = tall * (0.28f + 0.6f * f);
                m.Skirt(new Vector3(0, y, 0), tall * 0.2f * (1f - 0.8f * f) + 0.35f, tall * (0.24f - 0.06f * f), leaf, seed + 5 * k, 0.05f + 0.3f * f, 0.55f + 0.42f * f);
            }
            return m;
        }

        /// <summary>A redwood of the grove: a fluted trunk, bare for half its height, short heavy boughs over that.</summary>
        public static WildMesh Giant(int seed, float tall = 44f, float r = 1.7f)
        {
            var m = new WildMesh();
            m.Limb(Vector3.down, Vector3.up * tall * 0.05f, r * 1.55f, r * 1.05f, S.Redwood, 12, seed, 0.28f, false, 0f, 0.3f);
            m.Limb(Vector3.up * tall * 0.045f, Vector3.up * tall * 0.55f, r * 1.05f, r * 0.72f, S.Redwood, 12, seed, 0.2f, false, 0.3f, 0.8f);
            m.Limb(Vector3.up * tall * 0.55f, Vector3.up * tall * 0.97f, r * 0.72f, r * 0.14f, S.Redwood, 8, seed, 0.1f, false, 0.5f, 0.9f);
            for (int k = 0; k < 16; k++)
            {
                float f = k / 15f, a = k * 2.4f + seed, y = tall * (0.46f + 0.5f * f), l = tall * 0.13f * (1.05f - 0.8f * f);
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Blob(new Vector3(0, y, 0) + o * l * 0.8f, new Vector3(l, l * 0.52f, l), S.Fir, seed + 3 * k, 0.3f, 0.02f + 0.2f * f, 0.6f + 0.38f * f, new Vector3(0, y - l * 0.6f, 0), 8, 4);
            }
            return m;
        }
    }
}
