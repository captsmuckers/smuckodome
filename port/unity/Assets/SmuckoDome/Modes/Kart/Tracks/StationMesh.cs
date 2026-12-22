using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Star Station's surfaces (port-only): sheets with their light painted into their corners. A lamp here is a place, a colour and a
    /// reach; every sheet cut from <see cref="Sheet"/> asks <see cref="Lamps"/> how bright and what colour each corner is, so a
    /// hundred pools of light cost nothing to draw. Drawn with the vertex-coloured material times a tiling picture
    /// (<see cref="Pictures"/>), all made in code.
    /// </summary>
    public sealed class StationMesh
    {
        /// <summary>The station's lamps, looked up by where they reach.</summary>
        public sealed class Lamps
        {
            const float Cell = 14f;
            readonly Dictionary<(int, int), List<(Vector3 P, Color C, float R)>> _by = new Dictionary<(int, int), List<(Vector3, Color, float)>>();
            public int Count { get; private set; }

            public void Add(Vector3 p, Color c, float r)
            {
                Count++;
                for (int x = Mathf.FloorToInt((p.x - r) / Cell); x <= Mathf.FloorToInt((p.x + r) / Cell); x++)
                    for (int z = Mathf.FloorToInt((p.z - r) / Cell); z <= Mathf.FloorToInt((p.z + r) / Cell); z++)
                    {
                        if (!_by.TryGetValue((x, z), out var l))
                            _by[(x, z)] = l = new List<(Vector3, Color, float)>();
                        l.Add((p, c, r));
                    }
            }

            public Color At(Vector3 p, Vector3 n, Color ambient)
            {
                var o = ambient;
                if (_by.TryGetValue((Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)), out var l))
                    foreach (var (q, c, r) in l)
                    {
                        var d = q - p;
                        float k = 1f - d.sqrMagnitude / (r * r);
                        if (k <= 0f)
                            continue;
                        o += c * (k * k * (0.3f + 0.7f * Mathf.Max(0f, Vector3.Dot(n, d.normalized))));
                    }
                return o;
            }
        }

        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Color> _c = new List<Color>();
        readonly List<int> _t = new List<int>();
        readonly Lamps? _lamps;
        /// <summary>The light where no lamp reaches.</summary>
        public Color Ambient = new Color(0.3f, 0.32f, 0.38f);

        public StationMesh(Lamps? lamps) => _lamps = lamps;

        public int Verts => _v.Count;

        Color Lit(Vector3 p, Vector3 n, Color tint)
        {
            var l = _lamps != null ? _lamps.At(p, n, Ambient) : Color.white;
            return new Color(Mathf.Min(1f, tint.r * l.r), Mathf.Min(1f, tint.g * l.g), Mathf.Min(1f, tint.b * l.b), 1f);
        }

        /// <summary>One four-sided face a b c d toward `face`; its picture's corners in tiles.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 face, Color tint, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            var n = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a);
            if (n.sqrMagnitude < 1e-9f)
                return;
            n.Normalize();
            bool turn = Vector3.Dot(n, face) < 0f;
            if (turn)
                n = -n;
            int k = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _uv.Add(ud);
            foreach (var p in new[] { a, b, c, d })
            {
                _n.Add(n);
                _c.Add(Lit(p, n, tint));
            }
            if (turn) { _t.Add(k); _t.Add(k + 2); _t.Add(k + 1); _t.Add(k); _t.Add(k + 3); _t.Add(k + 2); }
            else { _t.Add(k); _t.Add(k + 1); _t.Add(k + 2); _t.Add(k); _t.Add(k + 2); _t.Add(k + 3); }
        }

        /// <summary>nu x nv faces of at(u, v), u and v 0..1; wide and high: its size in tiles; tint by the face's middle.</summary>
        public void Sheet(int nu, int nv, float wide, float high, Func<float, float, Vector3> at, Func<Vector3, Vector3> face, Func<float, float, Color> tint, Func<float, float, bool>? skip = null)
        {
            nu = Mathf.Max(1, nu);
            nv = Mathf.Max(1, nv);
            var p = new Vector3[(nu + 1) * (nv + 1)];
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                    p[j * (nu + 1) + i] = at((float)i / nu, (float)j / nv);
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    float mu = (i + 0.5f) / nu, mv = (j + 0.5f) / nv;
                    if (skip != null && skip(mu, mv))
                        continue;
                    int k = j * (nu + 1) + i;
                    Vector3 a = p[k], b = p[k + 1], c = p[k + nu + 2], d = p[k + nu + 1];
                    float u0 = wide * i / nu, u1 = wide * (i + 1) / nu, v0 = high * j / nv, v1 = high * (j + 1) / nv;
                    Quad(a, b, c, d, face((a + c) * 0.5f), tint(mu, mv), new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                }
        }

        /// <summary>A box, its picture laid in metres / tile.</summary>
        public void Box(Vector3 mid, Vector3 size, Quaternion rot, Color tint, float tile = 4f, bool foot = false)
        {
            var h = size * 0.5f;
            for (int ax = 0; ax < 3; ax++)
                foreach (float s in new[] { -1f, 1f })
                {
                    if (ax == 1 && s < 0f && !foot)
                        continue;
                    int e = (ax + 1) % 3, f = (ax + 2) % 3;
                    if (ax != 1 && e == 1)
                        (e, f) = (f, e);   // (the picture stands up on its sides)
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    n[ax] = s * h[ax];
                    u[e] = h[e];
                    v[f] = h[f];
                    Vector3 W(Vector3 q) => mid + rot * q;
                    float w = size[e] / tile, g = size[f] / tile;
                    Quad(W(n - u - v), W(n + u - v), W(n + u + v), W(n - u + v), rot * n, tint, Vector2.zero, new Vector2(w, 0), new Vector2(w, g), new Vector2(0, g));
                }
        }

        /// <summary>A round pipe through pts.</summary>
        public void Pipe(IReadOnlyList<Vector3> pts, float r, Color tint, int sides = 8, float tile = 2f)
        {
            float run = 0f;
            var ring = new Vector3[2, sides + 1];
            for (int k = 0; k < pts.Count; k++)
            {
                var d = (pts[Mathf.Min(pts.Count - 1, k + 1)] - pts[Mathf.Max(0, k - 1)]).normalized;
                var u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var w = Vector3.Cross(u, d);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    ring[1, i] = pts[k] + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * r;
                }
                if (k > 0)
                {
                    float len = Vector3.Distance(pts[k], pts[k - 1]);
                    for (int i = 0; i < sides; i++)
                        Quad(ring[0, i], ring[0, i + 1], ring[1, i + 1], ring[1, i], (ring[0, i] + ring[1, i + 1]) * 0.5f - (pts[k] + pts[k - 1]) * 0.5f, tint,
                            new Vector2((float)i / sides, run), new Vector2((i + 1f) / sides, run), new Vector2((i + 1f) / sides, run + len / tile), new Vector2((float)i / sides, run + len / tile));
                    run += len / tile;
                }
                for (int i = 0; i <= sides; i++)
                    ring[0, i] = ring[1, i];
            }
        }

        public GameObject? Commit(Transform parent, string name, Material mat, bool shadow = false)
        {
            if (_t.Count == 0 || !Build.Draws)
                return null;
            var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetUVs(0, _uv);
            m.SetColors(_c);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            return RockMesh.Put(parent, name, m, mat, shadow);
        }

        // ------------------------------------------------------------------ the pictures

        /// <summary>Tiling pictures of a station nobody looks after, pale (a tint colours them).</summary>
        public static class Pictures
        {
            const int N = 512;
            static readonly Dictionary<string, Texture2D> _made = new Dictionary<string, Texture2D>();

            static float H(int x, int y, int s) => RockMesh.Hash(x, y, s);

            sealed class Paint
            {
                public readonly float[] G = new float[N * N];
                /// <summary>How rusty, 0..1.</summary>
                public readonly float[] R = new float[N * N];
                static int W(int x) => ((x % N) + N) % N;

                public void Noise(float baseG, float amp, int seed)
                {
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                            G[y * N + x] = baseG + amp * (0.5f * Soft(x, y, 64, seed) + 0.3f * Soft(x, y, 16, seed + 1) + 0.2f * H(x, y, seed + 2) - 0.5f);
                }

                /// <summary>Wrapping smooth noise, cell px to a bump.</summary>
                public static float Soft(int x, int y, int cell, int seed)
                {
                    int n = N / cell, x0 = x / cell, y0 = y / cell;
                    float fx = (float)(x % cell) / cell, fy = (float)(y % cell) / cell;
                    fx = fx * fx * (3f - 2f * fx);
                    fy = fy * fy * (3f - 2f * fy);
                    float Q(int i, int j) => H(((i % n) + n) % n, ((j % n) + n) % n, seed);
                    return Mathf.Lerp(Mathf.Lerp(Q(x0, y0), Q(x0 + 1, y0), fx), Mathf.Lerp(Q(x0, y0 + 1), Q(x0 + 1, y0 + 1), fx), fy);
                }

                public void Mul(int x, int y, float k) => G[W(y) * N + W(x)] *= k;

                public void Rust(int x, int y, float k)
                {
                    int i = W(y) * N + W(x);
                    R[i] = Mathf.Clamp01(R[i] + k);
                }

                /// <summary>A plate: a dark seam round it, light on its top edge, its own shade, bolts, rust running down from them.</summary>
                public void Plate(int x0, int y0, int w, int h, float shade, int seed, bool bolts = true, bool streaks = true)
                {
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            int e = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                            float k = shade;
                            if (e < 2) k *= 0.42f;
                            else if (y > h - 6 || x < 5) k *= 1.13f;
                            else if (y < 5 || x > w - 6) k *= 0.82f;
                            Mul(x0 + x, y0 + y, k);
                            if (e < 7 && H(x0 + x >> 2, y0 + y >> 2, seed) > 0.8f)
                                Rust(x0 + x, y0 + y, 0.5f);
                        }
                    if (!bolts)
                        return;
                    foreach (int bx in new[] { 12, w - 13 })
                        foreach (int by in new[] { 12, h - 13 })
                        {
                            for (int j = -4; j <= 4; j++)
                                for (int i = -4; i <= 4; i++)
                                    if (i * i + j * j <= 16)
                                        Mul(x0 + bx + i, y0 + by + j, j > 1 ? 1.25f : i * i + j * j > 9 ? 0.55f : 0.9f);
                            if (!streaks || H(bx + x0, by + y0, seed + 5) < 0.45f)
                                continue;
                            int len = 20 + (int)(70 * H(bx + x0, by + y0, seed + 6));
                            for (int j = 0; j < len; j++)
                                for (int i = -3; i <= 3; i++)
                                    Rust(x0 + bx + i + (int)(2f * Mathf.Sin(j * 0.2f)), y0 + by - 4 - j, 0.55f * (1f - (float)j / len) * (1f - Mathf.Abs(i) / 4f));
                        }
                }

                public void Bar(int x0, int y0, int w, int h, float k)
                {
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                            Mul(x0 + x, y0 + y, k);
                }

                public Texture2D Done(string name)
                {
                    var px = new Color[N * N];
                    var rust = new Color(0.62f, 0.33f, 0.16f);
                    for (int i = 0; i < px.Length; i++)
                    {
                        float g = Mathf.Clamp01(G[i]);
                        var c = Color.Lerp(new Color(g, g, g), rust * (0.4f + 0.7f * g), Mathf.Min(0.85f, R[i]));
                        c.a = 1f;
                        px[i] = c;
                    }
                    var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
                    t.SetPixels(px);
                    t.Apply(true, true);
                    return t;
                }
            }

            static Texture2D Get(string name, Action<Paint> how)
            {
                if (_made.TryGetValue(name, out var t) && t != null)
                    return t;
                var p = new Paint();
                how(p);
                return _made[name] = p.Done("station_" + name);
            }

            /// <summary>Deck plates, 4 m to the picture: two rows of them, a raised pattern worn off where everyone walks, scuffs.</summary>
            public static Texture2D Deck() => Get("deck", p =>
            {
                p.Noise(0.86f, 0.22f, 9101);
                for (int j = 0; j < 4; j++)
                    for (int i = 0; i < 2; i++)
                        p.Plate(i * 256 + (j % 2) * 128, j * 128, 256, 128, 0.86f + 0.14f * H(i, j, 9102), 9103 + i + j * 2, true, false);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {   // (a tread: little bars, one way and the other)
                        int cx = x / 16, cy = y / 16, dx = x % 16 - 8, dy = y % 16 - 8;
                        bool a = (cx + cy) % 2 == 0;
                        int u = a ? dx + dy : dx - dy, v = a ? dx - dy : dx + dy;
                        float worn = Paint.Soft(x, y, 128, 9110);
                        if (Math.Abs(u) < 3 && Math.Abs(v) < 10 && worn < 0.62f)
                            p.Mul(x, y, u > 0 ? 1.16f : 0.86f);
                    }
                for (int k = 0; k < 16; k++)
                {   // (tyre marks and drag marks)
                    float x = H(k, 1, 9111) * N, y = H(k, 2, 9111) * N, a = (H(k, 3, 9111) - 0.5f) * 0.9f + Mathf.PI * 0.5f;
                    int len = 60 + (int)(200 * H(k, 4, 9111));
                    for (int s = 0; s < len; s++)
                        for (int i = -5; i <= 5; i++)
                            p.Mul((int)(x + Mathf.Cos(a) * s) + i, (int)(y + Mathf.Sin(a) * s), 1f - 0.16f * Mathf.Sin(Mathf.PI * s / len));
                }
                for (int k = 0; k < 7; k++)
                {   // (spills)
                    int cx = (int)(H(k, 5, 9112) * N), cy = (int)(H(k, 6, 9112) * N), r = 14 + (int)(30 * H(k, 7, 9112));
                    for (int j = -r; j <= r; j++)
                        for (int i = -r; i <= r; i++)
                            if (i * i + j * j < r * r * (0.55f + 0.45f * Paint.Soft(cx + i + N, cy + j + N, 8, 9113)))
                                p.Mul(cx + i, cy + j, 0.8f);
                }
            });

            /// <summary>Wall panels, 4 m to the picture: a kick plate, two rows of panels, a grille, a cable tray.</summary>
            public static Texture2D Wall() => Get("wall", p =>
            {
                p.Noise(0.9f, 0.16f, 9121);
                p.Plate(0, 0, 256, 96, 0.7f, 9122);
                p.Plate(256, 0, 256, 96, 0.66f, 9123);
                for (int i = 0; i < 2; i++)
                    p.Plate(i * 256, 96, 256, 190, 0.98f - 0.06f * i, 9124 + i);
                p.Plate(0, 286, 170, 170, 0.92f, 9126);
                p.Plate(170, 286, 172, 170, 1f, 9127);
                p.Plate(342, 286, 170, 170, 0.9f, 9128);
                for (int k = 0; k < 9; k++)   // (a grille)
                {
                    p.Bar(200, 312 + k * 13, 112, 6, 0.35f);
                    p.Bar(200, 318 + k * 13, 112, 2, 1.2f);
                }
                p.Bar(0, 456, N, 56, 0.55f);
                foreach (int y in new[] { 464, 477, 490 })
                {
                    p.Bar(0, y, N, 7, 0.75f);
                    p.Bar(0, y + 7, N, 3, 1.5f);
                }
                // (a hatch with a handle; a small dial)
                p.Plate(36, 130, 120, 120, 0.9f, 9130, false);
                p.Bar(120, 176, 22, 8, 0.4f);
                for (int j = -16; j <= 16; j++)
                    for (int i = -16; i <= 16; i++)
                    {
                        int d = i * i + j * j;
                        if (d <= 256)
                            p.Mul(420 + i, 200 + j, d > 180 ? 0.4f : i == j || i == j + 1 ? 0.3f : 1.15f);
                    }
            });

            /// <summary>The outside: patchwork plating, 8 m to the picture.</summary>
            public static Texture2D Hull() => Get("hull", p =>
            {
                p.Noise(0.84f, 0.12f, 9141);
                void Split(int x, int y, int w, int h, int d)
                {
                    if (d == 0 || w < 48 || h < 48 || H(x, y, 9142 + d) < 0.12f)
                    {
                        p.Plate(x, y, w, h, 0.78f + 0.24f * H(x, y, 9150), 9151, w > 60 && h > 60, false);
                        if (H(y, x, 9152) < 0.25f && w > 40 && h > 40)
                            for (int k = 0; k < 4; k++)
                                p.Bar(x + 12, y + 12 + k * (h - 24) / 4, w - 24, 4, 0.5f);
                        return;
                    }
                    if (w > h) { int a = (int)(w * (0.35f + 0.3f * H(x, h, 9143 + d))) / 8 * 8; Split(x, y, a, h, d - 1); Split(x + a, y, w - a, h, d - 1); }
                    else { int a = (int)(h * (0.35f + 0.3f * H(w, y, 9144 + d))) / 8 * 8; Split(x, y, w, a, d - 1); Split(x, y + a, w, h - a, d - 1); }
                }
                Split(0, 0, N, N, 6);
            });

            /// <summary>Wet earth with leaves trodden into it, 4 m to the picture.</summary>
            public static Texture2D Soil() => Get("soil", p =>
            {
                p.Noise(0.72f, 0.5f, 9171);
                for (int k = 0; k < 900; k++)
                {
                    float a = H(k, 1, 9172) * 6.28f, l = 4f + 7f * H(k, 2, 9172), ca = Mathf.Cos(a), sa = Mathf.Sin(a), g = 0.7f + 0.75f * H(k, 5, 9172);
                    int ox = (int)(H(k, 3, 9172) * N), oy = (int)(H(k, 4, 9172) * N);
                    for (int j = -11; j <= 11; j++)
                        for (int i = -11; i <= 11; i++)
                        {
                            float u = (i * ca + j * sa) / l, v = (-i * sa + j * ca) / (l * 0.4f);
                            if (Mathf.Abs(u) + v * v < 1f)
                                p.Mul(ox + i, oy + j, Mathf.Abs(v) < 0.15f ? g * 0.8f : g);
                        }
                }
            });

            /// <summary>Slanting yellow and black, 2 m to the picture, chipped.</summary>
            public static Texture2D Stripes()
            {
                if (_made.TryGetValue("stripes", out var t) && t != null)
                    return t;
                const int M = 256;
                var px = new Color[M * M];
                for (int y = 0; y < M; y++)
                    for (int x = 0; x < M; x++)
                    {
                        bool yel = ((x + y) / 64) % 2 == 0;
                        float g = 0.85f + 0.15f * H(x / 3, y / 3, 9161);
                        var c = yel ? new Color(0.98f, 0.68f, 0.08f) : new Color(0.1f, 0.1f, 0.11f);
                        if (H(x / 7, y / 7, 9162) > 0.93f)
                            c = new Color(0.5f, 0.48f, 0.46f);
                        px[y * M + x] = c * g + new Color(0, 0, 0, 1);
                    }
                t = new Texture2D(M, M, TextureFormat.RGBA32, true) { name = "station_stripes", wrapMode = TextureWrapMode.Repeat, anisoLevel = 6 };
                t.SetPixels(px);
                t.Apply(true, true);
                return _made["stripes"] = t;
            }
        }
    }
}
