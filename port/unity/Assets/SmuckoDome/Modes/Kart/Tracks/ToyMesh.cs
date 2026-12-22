using System;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Cartoon people, animals and machines made in code (port-only): one mesh and one material each, whatever the colours (they're
    /// cells of one small palette texture; the second half of it glows). Boxes and lathed shapes, placed by <see cref="At"/>.
    /// </summary>
    public sealed class ToyMesh
    {
        readonly RockMesh _m = new RockMesh();
        /// <summary>Where the next shapes go.</summary>
        public Matrix4x4 At = Matrix4x4.identity;

        public enum C
        {
            Black, Dark, Grey, White, Yellow, Red, Green, Blue, Brown, Tan, Skin1, Skin2, Skin3, Orange, Navy, Teal,
            Purple, Pink, Silver, Gold, Gator, GatorPale, Cream, Rust, Lamp, TailLamp, Glass, Eye, Sign, Cold, Beige, Wine,
        }

        static readonly Color[] Colours =
        {
            new Color(0.05f, 0.05f, 0.06f), new Color(0.15f, 0.15f, 0.18f), new Color(0.42f, 0.42f, 0.45f), new Color(0.88f, 0.86f, 0.82f),
            new Color(0.95f, 0.66f, 0.08f), new Color(0.72f, 0.12f, 0.1f), new Color(0.13f, 0.42f, 0.24f), new Color(0.16f, 0.32f, 0.66f),
            new Color(0.33f, 0.2f, 0.12f), new Color(0.68f, 0.52f, 0.35f), new Color(0.93f, 0.7f, 0.55f), new Color(0.68f, 0.44f, 0.29f),
            new Color(0.36f, 0.22f, 0.15f), new Color(0.93f, 0.42f, 0.08f), new Color(0.1f, 0.13f, 0.27f), new Color(0.1f, 0.45f, 0.45f),
            new Color(0.38f, 0.2f, 0.45f), new Color(0.85f, 0.42f, 0.5f), new Color(0.66f, 0.7f, 0.74f), new Color(0.8f, 0.56f, 0.2f),
            new Color(0.24f, 0.42f, 0.14f), new Color(0.72f, 0.74f, 0.42f), new Color(0.92f, 0.84f, 0.66f), new Color(0.45f, 0.24f, 0.14f),
            new Color(1f, 0.93f, 0.7f), new Color(0.9f, 0.1f, 0.06f), new Color(0.35f, 0.5f, 0.6f), new Color(1f, 0.85f, 0.2f),
            new Color(1f, 0.7f, 0.25f), new Color(0.75f, 0.92f, 1f), new Color(0.6f, 0.54f, 0.46f), new Color(0.4f, 0.07f, 0.13f),
        };

        static Material? _mat;

        public static Material Mat
        {
            get
            {
                if (_mat != null)
                    return _mat;
                const int N = 32;
                var px = new Color[N * 4];
                var gl = new Color[N * 4];
                for (int i = 0; i < px.Length; i++)
                {
                    px[i] = Colours[i % N];
                    var c = (C)(i % N);
                    gl[i] = c == C.Lamp || c == C.TailLamp || c == C.Eye || c == C.Sign || c == C.Cold ? Colours[i % N] : c == C.Glass ? Colours[i % N] * 0.35f : Color.black;
                }
                Texture2D Tex(string name, Color[] p)
                {
                    var t = new Texture2D(N, 4, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                    t.SetPixels(p);
                    t.Apply(false, true);
                    return t;
                }
                _mat = Mats.Glowing(Color.white, Color.white * 2.2f, "toy");
                _mat.SetTexture("_BaseMap", Tex("toy_colours", px));
                _mat.SetTexture("_EmissionMap", Tex("toy_glow", gl));
                _mat.SetFloat("_Smoothness", 0.35f);
                return _mat;
            }
        }

        static Vector2 Uv(C c) => new Vector2(((int)c + 0.5f) / 32f, 0.5f);

        public ToyMesh Box(Vector3 mid, Vector3 size, C c, Quaternion? rot = null)
        {
            var q = At * Matrix4x4.TRS(mid, rot ?? Quaternion.identity, size * 0.5f);
            for (int ax = 0; ax < 3; ax++)
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    n[ax] = s;
                    u[(ax + 1) % 3] = 1f;
                    v[(ax + 2) % 3] = 1f;
                    var wn = q.MultiplyVector(n).normalized;
                    int i = 0;
                    var p = new[] { n - u - v, n + u - v, n + u + v, n - u + v };
                    for (int k = 0; k < 4; k++)
                        i = _m.Vertex(q.MultiplyPoint3x4(p[k]), wn, Uv(c), 1f);
                    i -= 3;
                    if (s > 0f) { _m.Index(i, i + 1, i + 2); _m.Index(i, i + 2, i + 3); }
                    else { _m.Index(i, i + 2, i + 1); _m.Index(i, i + 3, i + 2); }
                }
            return this;
        }

        /// <summary>A shape turned round y at foot: (radius, height) from the bottom up; squash scales it front to back.</summary>
        public ToyMesh Lathe(Vector3 foot, C c, (float R, float Y)[] prof, int sides = 10, Quaternion? rot = null, float squash = 1f)
        {
            var q = At * Matrix4x4.TRS(foot, rot ?? Quaternion.identity, new Vector3(1f, 1f, squash));
            int first = -1;
            for (int j = 0; j < prof.Length; j++)
            {
                var (r0, y0) = prof[Math.Max(0, j - 1)];
                var (r1, y1) = prof[Math.Min(prof.Length - 1, j + 1)];
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var n = d * (y1 - y0) + Vector3.up * (r0 - r1);
                    int v = _m.Vertex(q.MultiplyPoint3x4(d * prof[j].R + Vector3.up * prof[j].Y), q.MultiplyVector(n.sqrMagnitude < 1e-8f ? Vector3.up : n).normalized, Uv(c), 1f);
                    if (first < 0)
                        first = v;
                }
            }
            for (int j = 0; j < prof.Length - 1; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = first + j * (sides + 1) + i, b = a + 1, e = a + sides + 1, f = e + 1;
                    _m.Index(a, e, b);
                    _m.Index(b, e, f);
                }
            return this;
        }

        public ToyMesh Ball(Vector3 mid, float r, C c, float tall = 1f)
        {
            var p = new (float, float)[6];
            for (int k = 0; k < 6; k++)
            {
                float a = Mathf.PI * (k / 5f - 0.5f);
                p[k] = (Mathf.Max(0f, Mathf.Cos(a)) * r, Mathf.Sin(a) * r * tall);
            }
            return Lathe(mid, c, p);
        }

        /// <summary>A round bar from a to b.</summary>
        public ToyMesh Rod(Vector3 a, Vector3 b, float r, C c, int sides = 7)
            => Lathe(a, c, new[] { (0f, 0f), (r, 0f), (r, Vector3.Distance(a, b)), (0f, Vector3.Distance(a, b)) }, sides, Quaternion.FromToRotation(Vector3.up, b - a));

        public Mesh Done(string name) => _m.ToMesh(name);

        public Transform? Put(Transform parent, string name, bool shadow = true)
        {
            var g = RockMesh.Put(parent, name, _m.ToMesh(name), Mat, shadow);
            return g != null ? g.transform : null;
        }
    }
}
