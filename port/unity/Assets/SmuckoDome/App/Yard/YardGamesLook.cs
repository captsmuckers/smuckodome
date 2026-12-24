using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using F = SmuckoDome.App.Yard.YardKit.Finish;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// How the yard's four games look (drawing peers only; every collider is <see cref="YardLayout"/>'s, as it always was): a cracked half-court with a
    /// welded hoop, a bowling lane laid from a bar's floor, a plank of cans before a shot-up tin wall, a cornhole board with an open mouth.
    /// And their loose things (<see cref="Register"/>), drawn as children of the bodies without a collider, so they're drawn between ticks
    /// (WalkDraw). Unity space about each game's own middle on the ground; whoever plays looks along +Z.
    /// Pictures: Resources/Yard/games_* (tools/gen_yard_games.py).
    /// </summary>
    public static class YardGamesLook
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 R(float r, float y) => new Vector2(r, y);
        static readonly float[] Sides = { -1f, 1f };

        // ------------------------------------------------------------------ pictures and meshes

        /// <summary>A place in games_things.png (pixels from its top left corner).</summary>
        static Rect Cell(float x, float y, float w, float h) => new Rect((x + 1f) / 1024f, 1f - (y + h - 1f) / 1024f, (w - 2f) / 1024f, (h - 2f) / 1024f);
        static readonly Rect Basket = Cell(0, 0, 512, 256), Marble = Cell(512, 0, 512, 256), Pin = Cell(0, 256, 256, 256), Leather = Cell(512, 512, 512, 256),
            Backboard = Cell(0, 768, 416, 256), Slate = Cell(416, 768, 256, 128), Glass = Cell(416, 896, 256, 128), Devils = Cell(672, 768, 352, 176),
            Rope = Cell(676, 956, 40, 40), Black = Cell(724, 956, 40, 40), Green = Cell(772, 956, 40, 40), Orange = Cell(868, 956, 40, 40);
        static readonly Rect[] Cans = { Cell(256, 256, 256, 128), Cell(256, 384, 256, 128), Cell(512, 256, 256, 128), Cell(512, 384, 256, 128), Cell(768, 384, 256, 128) };

        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        static Material Mat(string tex, float smooth, float glow = 0f, float dim = 1f)
        {
            string key = tex + smooth + " " + glow + " " + dim;
            if (_mats.TryGetValue(key, out var m) && m != null)
                return m;
            bool clear = tex == "line";
            var c = new Color(dim, dim, dim, clear ? 0.999f : 1f);
            m = glow > 0f ? Mats.Unlit(new Color(glow, glow, glow), "yard games " + key) : Mats.Lit(c, "yard games " + key);
            m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Yard/games_" + tex));
            if (glow <= 0f)
            {
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", 0f);
            }
            return _mats[key] = m;
        }

        /// <summary>The cans' and bottles' (small, and thrown at from fifteen metres off): their colours a little brighter than the evening makes them.</summary>
        static Material Target
        {
            get
            {
                if (_target != null)
                    return _target;
                var m = Mats.Glowing(Color.white, new Color(0.34f, 0.32f, 0.30f), "yard games target");
                var tex = Resources.Load<Texture2D>("Yard/games_things");
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_EmissionMap", tex);
                m.SetFloat("_Smoothness", 0.6f);
                return _target = m;
            }
        }

        static Material? _bulb, _ring, _target;
        static Material Bulb => _bulb != null ? _bulb : (_bulb = Mats.Unlit(new Color(3.0f, 1.9f, 0.85f, 1f), "yard games bulb"));
        /// <summary>The ring's enamel: it's what you aim at, so it's a little brighter than the evening makes it.</summary>
        static Material Enamel => _ring != null ? _ring : (_ring = Mats.Glowing(new Color(0.95f, 0.30f, 0.05f), new Color(0.30f, 0.07f, 0.01f), "yard games ring"));

        /// <summary>A mesh with its own pictures on it: flat pieces, balls, turned things.</summary>
        sealed class Pic
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<Vector2> _u = new List<Vector2>();
            readonly List<int> _t = new List<int>();

            public int Vert(Vector3 p, Vector3 n, Vector2 uv)
            {
                _v.Add(p);
                _n.Add(n.normalized);
                _u.Add(uv);
                return _v.Count - 1;
            }

            public void Tri(int a, int b, int c)
            {
                var x = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
                if (x.sqrMagnitude < 1e-16f)
                    return;
                bool ok = Vector3.Dot(x, _n[a] + _n[b] + _n[c]) >= 0f;
                _t.AddRange(new[] { a, ok ? b : c, ok ? c : b });
            }

            /// <summary>Corners in order (lower left, lower right, upper right, upper left of the picture), seen from n.</summary>
            public Pic Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Rect uv)
            {
                int i = Vert(a, n, uv.min), j = Vert(b, n, new Vector2(uv.xMax, uv.yMin)), k = Vert(c, n, uv.max), l = Vert(d, n, new Vector2(uv.xMin, uv.yMax));
                Tri(i, j, k);
                Tri(i, k, l);
                return this;
            }

            /// <summary>A grid nx by ny: at (u, v), 0..1, its place; smooth.</summary>
            public Pic Sheet(int nx, int ny, Rect uv, Func<float, float, Vector3> at, Vector3 toward)
            {
                int b = _v.Count;
                const float E = 0.002f;
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float u = i / (float)nx, v = j / (float)ny;
                        var n = Vector3.Cross(at(u + E, v) - at(u - E, v), at(u, v + E) - at(u, v - E)).normalized;
                        Vert(at(u, v), n.sqrMagnitude < 0.5f ? toward : Vector3.Dot(n, toward) < 0f ? -n : n, new Vector2(uv.xMin + u * uv.width, uv.yMin + v * uv.height));
                    }
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int q = b + j * (nx + 1) + i;
                        Tri(q, q + 1, q + nx + 2);
                        Tri(q, q + nx + 2, q + nx + 1);
                    }
                return this;
            }

            public Pic Ball(Vector3 c, float r, Rect uv, int seg = 28, float tall = 1f)
            {
                int rows = seg / 2, b = _v.Count;
                for (int j = 0; j <= rows; j++)
                    for (int i = 0; i <= seg; i++)
                    {
                        float la = (j / (float)rows - 0.5f) * Mathf.PI, lo = i * Mathf.PI * 2f / seg;
                        var d = V(Mathf.Cos(la) * Mathf.Cos(lo), Mathf.Sin(la), Mathf.Cos(la) * Mathf.Sin(lo));
                        Vert(c + V(d.x * r, d.y * r * tall, d.z * r), d, new Vector2(uv.xMin + uv.width * i / seg, uv.yMin + uv.height * j / rows));
                        if (i > 0 && j > 0)
                        {
                            int q = _v.Count - 1;
                            Tri(q, q - 1, q - seg - 2);
                            Tri(q, q - seg - 2, q - seg - 1);
                        }
                    }
                return this;
            }

            /// <summary>Turned round +Y: profile (radius, height) from the bottom up, the picture's height laid over the profile's; smooth where it bends gently.</summary>
            public Pic Turn(int seg, Rect uv, float y0, float y1, params Vector2[] p)
            {
                Vector2 Side(int i) { var d = (p[i + 1] - p[i]).normalized; return new Vector2(d.y, -d.x); }
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    Vector2 s = Side(i), a = s, z = s;
                    if (i > 0 && Vector2.Dot(Side(i - 1), s) > 0.6f) a = (Side(i - 1) + s).normalized;
                    if (i + 2 < p.Length && Vector2.Dot(Side(i + 1), s) > 0.6f) z = (Side(i + 1) + s).normalized;
                    for (int k = 0; k <= seg; k++)
                    {
                        float w = k * Mathf.PI * 2f / seg, c = Mathf.Cos(w), q = Mathf.Sin(w);
                        Vector2 U(float y) => new Vector2(uv.xMin + uv.width * k / seg, uv.yMin + uv.height * Mathf.InverseLerp(y0, y1, y));
                        Vert(V(p[i].x * c, p[i].y, p[i].x * q), V(a.x * c, a.y, a.x * q), U(p[i].y));
                        Vert(V(p[i + 1].x * c, p[i + 1].y, p[i + 1].x * q), V(z.x * c, z.y, z.x * q), U(p[i + 1].y));
                        if (k > 0)
                        {
                            int e = _v.Count - 1;
                            Tri(e - 1, e - 3, e - 2);
                            Tri(e - 1, e - 2, e);
                        }
                    }
                }
                return this;
            }

            /// <summary>Every point moved (a dent).</summary>
            public Pic Bend(Func<Vector3, Vector3> f)
            {
                for (int i = 0; i < _v.Count; i++)
                    _v[i] = f(_v[i]);
                return this;
            }

            public Mesh Done(string name)
            {
                var m = new Mesh { name = "yard " + name };
                m.SetVertices(_v);
                m.SetNormals(SmuckoDome.Game.World.MeshCheck.Heal(_v, _n, _t));
                m.SetUVs(0, _u);
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }

        static GameObject Show(string key, Transform t, Material mat, Action<Pic> draw, Vector3 at = default, bool shadow = false)
        {
            if (!_meshes.TryGetValue(key, out var m) || m == null)
            {
                var p = new Pic();
                draw(p);
                _meshes[key] = m = p.Done(key);
            }
            return YardKit.Show(m, mat, t, key, at, shadow);
        }

        static GameObject Bulbs(string key, Transform t, IReadOnlyList<Vector3> at, float r)
            => Show(key, t, Bulb, p => { foreach (var c in at) p.Ball(c, r, Rope, 8, 1.25f); });

        /// <summary>A game's root: its middle on the ground (yard metres).</summary>
        static Transform Root(Transform t, string name, Vec3 at)
        {
            var g = new GameObject(name).transform;
            g.SetParent(t, false);
            g.localPosition = SmuckoDome.Game.Space.GdSpace.ToUnity(at);
            return g;
        }

        /// <summary>A lamp in an enamel shade that looks along dir.</summary>
        static void Lamp(YardKit k, List<Vector3> bulbs, Vector3 at, Vector3 dir, float r = 0.17f, F f = F.Green)
        {
            var q = Quaternion.FromToRotation(Vector3.down, dir.normalized);
            k.Turn(f, at, q, 14, false, R(0.025f, 0.10f), R(0.05f, 0.09f), R(0.07f, 0.03f), R(r * 0.8f, -0.05f), R(r, -0.12f));
            k.Turn(F.Cream, at, q, 14, false, R(r * 0.98f, -0.119f), R(r * 0.78f, -0.045f), R(0.05f, 0.03f), R(0f, 0.03f));
            bulbs.Add(at + dir.normalized * 0.06f);
        }

        // ------------------------------------------------------------------ hoops

        /// <summary>The half-court about its middle: 13 x 12.5 m, the ring's middle at (0, 2.9, 5.4).</summary>
        public static void Hoops(Transform yard, Vec3 middle)
        {
            const float RimY = 2.9f, RingZ = 5.4f, BoardZ = 5.95f, PostZ = 6.45f, W = 6.5f, D = 6.25f, G = 0.016f;
            var t = Root(yard, "hoops", middle);
            for (int i = 0; i < 4; i++)   // (four pieces: the renderer lights each by its nearest lamps)
            {
                float x0 = i % 2 == 0 ? -W : 0f, z0 = i < 2 ? -D : 0f;
                Show("court" + i, t, Mat("court", 0.24f), p => p.Quad(V(x0, G, z0), V(x0 + W, G, z0), V(x0 + W, G, z0 + D), V(x0, G, z0 + D), Vector3.up,
                    new Rect((x0 + W) / 13f, (z0 + D) / 12.5f, 0.5f, 0.5f)));
            }
            var bulbs = new List<Vector3>();
            YardKit.Make("hoop post", t, "post", k =>
            {
                // drill pipe with a bend in it, sleeved where two lengths meet, on a plate with gussets
                k.Tube(F.Rust, 0.085f, 12, false, YardKit.Bend(4, V(0, 0, PostZ), V(0.012f, 1.2f, PostZ + 0.01f), V(-0.022f, 2.3f, PostZ + 0.012f), V(0.018f, 3.2f, PostZ), V(0.03f, 3.8f, PostZ - 0.005f)));
                k.Turn(F.Steel, V(-0.004f, 1.55f, PostZ), Quaternion.Euler(0, 0, 1.2f), 12, false, R(0.085f, 0), R(0.107f, 0.015f), R(0.107f, 0.27f), R(0.085f, 0.285f));
                k.Turn(F.Rust, V(0.03f, 3.79f, PostZ), Quaternion.identity, 12, false, R(0.1f, 0), R(0.1f, 0.03f), R(0f, 0.05f));
                k.Box(F.Steel, V(0, 0.03f, PostZ), V(0.52f, 0.03f, 0.52f));
                for (int i = 0; i < 4; i++)
                {
                    var q = Quaternion.Euler(0, i * 90f + 45f, 0);
                    k.Box(F.Rust, V(0, 0.17f, PostZ) + q * V(0.15f, 0, 0), V(0.16f, 0.26f, 0.018f), q, 0.004f, new Vector2(0.12f, 1f));
                    k.Turn(F.Steel, V(0, 0.044f, PostZ) + q * V(0.3f, 0, 0), q, 6, false, R(0.026f, 0), R(0.026f, 0.025f), R(0f, 0.03f));
                }
                // the arms that hold the board: two up top, a pipe from below
                foreach (float s in Sides)
                {
                    k.Tube(F.Rust, 0.032f, 8, false, V(s * 0.05f, 3.62f, PostZ - 0.02f), V(s * 0.45f, 3.66f, BoardZ + 0.12f), V(s * 0.5f, 3.66f, BoardZ + 0.05f));
                    k.Tube(F.Rust, 0.028f, 8, false, V(s * 0.05f, 2.55f, PostZ - 0.03f), V(s * 0.4f, 2.98f, BoardZ + 0.05f));
                    k.Box(F.Steel, V(s * 0.5f, 3.35f, BoardZ + 0.055f), V(0.06f, 1.06f, 0.03f), Quaternion.Euler(0, 0, -1.3f));
                }
                k.Rod(F.Steel, V(0, 3.05f, PostZ), V(0, 3.05f, BoardZ + 0.04f), 0.04f, 8);
                // the ring's bracket
                k.Box(F.Rust, V(0, RimY + 0.02f, BoardZ - 0.055f), V(0.22f, 0.2f, 0.03f), null, 0.006f);
                foreach (float s in Sides)
                {
                    k.Tube(F.Rust, 0.013f, 6, false, V(s * 0.08f, RimY - 0.06f, BoardZ - 0.05f), V(s * 0.15f, RimY - 0.025f, RingZ + 0.47f));
                    k.Turn(F.Chrome, V(s * 0.08f, RimY + 0.08f, BoardZ - 0.07f), Quaternion.Euler(-90, 0, 0), 6, false, R(0.018f, 0), R(0.018f, 0.014f), R(0f, 0.018f));
                }
                // angle iron round the board, two work lamps on stalks over it
                foreach (float s in Sides)
                {
                    k.Box(F.Rust, V(s * 0.905f, 3.35f, BoardZ), V(0.03f, 1.14f, 0.095f), Quaternion.Euler(0, 0, 0));
                    k.Box(F.Rust, V(0, 3.35f + s * 0.555f, BoardZ), V(1.84f, 0.03f, 0.095f));
                    k.Tube(F.Steel, 0.016f, 6, false, YardKit.Bend(4, V(s * 0.6f, 3.9f, BoardZ + 0.02f), V(s * 0.62f, 4.3f, BoardZ), V(s * 0.62f, 4.42f, BoardZ - 0.35f), V(s * 0.62f, 4.36f, BoardZ - 0.6f)));
                    Lamp(k, bulbs, V(s * 0.62f, 4.32f, BoardZ - 0.66f), V(-s * 0.12f, -1f, 0.12f));
                }
                k.Tube(F.Rubber, 0.012f, 5, false, V(0.62f, 4.3f, BoardZ + 0.02f), V(0.3f, 4.0f, BoardZ + 0.1f), V(0.12f, 3.6f, PostZ - 0.05f), V(0.1f, 2f, PostZ - 0.03f), V(0.1f, 0.05f, PostZ - 0.02f));
                k.Box(F.Tape, V(0.02f, 2.62f, PostZ), V(0.19f, 0.09f, 0.19f), Quaternion.Euler(0, 8f, 4f), 0.03f);
            });
            if (bulbs.Count == 0)   // (the post was made before: the lamps are where they were)
                foreach (float s in Sides)
                    bulbs.Add(V(s * 0.62f, 4.32f, BoardZ - 0.66f) + V(-s * 0.12f, -1f, 0.12f).normalized * 0.06f);
            var lit = Bulbs("hoop bulbs", t, bulbs, 0.055f);
            Show("backboard", t, Mat("things", 0.3f), p => p.Quad(V(-0.9f, 2.8f, BoardZ - 0.041f), V(0.9f, 2.8f, BoardZ - 0.041f), V(0.9f, 3.9f, BoardZ - 0.041f), V(-0.9f, 3.9f, BoardZ - 0.041f), Vector3.back, Backboard));
            YardKit.Make("backboard ply", t, "ply", k => k.Box(F.Wood, V(0, 3.35f, BoardZ), V(1.79f, 1.09f, 0.076f), null, 0.004f));
            if (!_meshes.TryGetValue("ring", out var ring) || ring == null)
                _meshes["ring"] = ring = Shapes.Torus(0.474f, 0.526f, 40, 8);
            var r = YardKit.Show(ring, Enamel, t, "ring", V(0, RimY, RingZ));
            var net = r.AddComponent<HoopNet>();
            net.Weave(Mat("things", 0.31f), Rope.center);
            // the best streak in chalk, on a slate wired to the fence under a lamp
            var s2 = V(4.3f, 2.0f, 6.9f);
            var lamp = new List<Vector3>();
            YardKit.Make("hoop slate", t, "slate", k =>
            {
                Lamp(k, lamp, V(0, 0.72f, -0.32f), V(0, -1f, 0.35f), 0.13f, F.Red);
                k.Tube(F.Steel, 0.014f, 6, false, YardKit.Bend(3, V(0, 0.4f, 0.03f), V(0, 0.8f, 0f), V(0, 0.88f, -0.2f), V(0, 0.78f, -0.31f)));
                k.Box(F.DarkWood, V(0, 0, 0.02f), V(1.62f, 0.82f, 0.03f));
                foreach (float s in Sides)
                {
                    k.Box(F.Wood, V(s * 0.8f, 0, 0), V(0.09f, 0.92f, 0.06f), Quaternion.Euler(0, 0, s * 0.6f));
                    k.Box(F.Wood, V(0, s * 0.415f, -0.004f), V(1.72f, 0.09f, 0.06f), Quaternion.Euler(0, 0, 0.4f));
                    k.Tube(F.Steel, 0.006f, 4, false, V(s * 0.7f, 0.44f, 0.02f), V(s * 0.55f, 1.55f, 0.16f));
                }
                k.Box(F.Cream, V(0.5f, -0.355f, -0.05f), V(0.1f, 0.022f, 0.022f), Quaternion.Euler(0, 12f, 0), 0.006f);   // a stub of chalk
            }, s2);
            Bulbs("slate bulb", t, new[] { s2 + V(0, 0.72f, -0.32f) + V(0, -1f, 0.35f).normalized * 0.05f }, 0.04f);
            Show("slate face", t, Mat("things", 0.3f), p => p.Quad(V(-0.77f, -0.38f, 0), V(0.77f, -0.38f, 0), V(0.77f, 0.38f, 0), V(-0.77f, 0.38f, 0), Vector3.back, Slate), s2);
            ScoreFace.On(t, s2 + V(0, 0, -0.012f), true);
            net.Greet(Lights.Omni(yard, middle + new Vec3(0, 3.9f, -RingZ + 1.5f), new Rgba(1f, 0.78f, 0.5f), 8.0, 7.0), lit.GetComponent<Renderer>());   // (from the two lamps: ring, board, whoever's under it)
        }

        // ------------------------------------------------------------------ bowling

        /// <summary>The lane about x 0 at the pit wall's line z 0 = the yard's own z 0: it runs from -21 (where you stand) to -6.2, the back wall at -5.</summary>
        public static void Lane(Transform yard, float laneX)
        {
            const float Z0 = -21f, Z1 = -6.2f, Wall = -5.125f, Top = 0.062f;
            var t = Root(yard, "lane", new Vec3(laneX, 0, 0));
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.Lerp(Z0, Z1, i / 4f), b = Mathf.Lerp(Z0, Z1, (i + 1) / 4f);
                Show("lane" + i, t, Mat("lane", 0.62f), p => p.Quad(V(-1, Top, a), V(1, Top, a), V(1, Top, b), V(-1, Top, b), Vector3.up, new Rect(0, i / 4f, 1, 0.25f)));
            }
            // the ball's seat: two old tyres, their hole a hand narrower than the ball
            var worn = Models.SizeOf("yard/tyre");
            bool tyres = worn != Vector3.zero;
            for (int i = 0; i < 2 && tyres; i++)
            {
                float d = 0.8f, thick = Mathf.Min(worn.x, worn.z) / worn.y * d;
                bool alongX = worn.x < worn.z;   // (its axle)
                float y = 0.5f - (1 - i) * 0.25f - thick * 0.5f;
                var lie = Quaternion.Euler(0, i * 50f, 0) * (alongX ? Quaternion.Euler(0, 0, 90f) : Quaternion.Euler(90f, 0, 0));
                Models.Place(t, "yard/tyre", V(2.2f, y, -21.5f) - lie * V(0, d * 0.5f, 0), lie, V(0, d, 0), false);
            }
            YardKit.Make("lane frame" + (tyres ? "" : " tyres"), t, "gutters", k =>
            {
                k.Box(F.DarkWood, V(0, 0.027f, Z0 - 0.02f), V(2.1f, 0.055f, 0.05f), null, 0.008f);
                k.Box(F.DarkWood, V(0, 0.03f, Z1 + 0.015f), V(2.0f, 0.06f, 0.03f), null, 0.004f);
                // rain gutters off somebody's roof, on a beam, one length lapped over the next
                var prof = new[] { V(-0.076f, 0.02f, 0), V(-0.078f, 0.30f, 0), V(-0.070f, 0.318f, 0), V(-0.060f, 0.306f, 0), V(-0.054f, 0.17f, 0), V(-0.03f, 0.125f, 0), V(0.03f, 0.125f, 0), V(0.054f, 0.17f, 0), V(0.060f, 0.306f, 0), V(0.070f, 0.318f, 0), V(0.078f, 0.30f, 0), V(0.076f, 0.02f, 0) };
                const int N = 10;
                const float L = 15.5f / N;
                foreach (float s in Sides)
                    for (int i = 0; i < N; i++)
                    {
                        float z = -20.5f + i * L, j = (i * 7 % 5 - 2) * 0.0018f;
                        Vector3[] Cut(float at, float grow) => Array.ConvertAll(prof, p => V(s * 1.08f + p.x * grow, p.y + j, at));
                        k.Loft(i % 4 == 2 ? F.Rust : F.Zinc, new[] { Cut(z, 1f), Cut(z + L + 0.02f, 0.985f) }, false, true, true);
                        k.Box(F.Steel, V(s * 1.08f, 0.165f, z + 0.02f), V(0.168f, 0.31f, 0.03f), null, 0.004f);
                        k.Box(F.DarkWood, V(s * 1.08f, 0.012f, z + L * 0.5f), V(0.2f, 0.022f, 0.12f));
                        k.Tube(F.Rubber, 0.007f, 4, false, V(s * 1.175f, 0.3f, z), V(s * 1.185f, 0.24f, z + L * 0.5f), V(s * 1.175f, 0.3f, z + L));
                    }
                // the pit's dark floor, the frame the picture hangs in, a tin lid on it
                foreach (float s in Sides)
                {
                    k.Box(F.DarkWood, V(s * 1.27f, 1.18f, Wall + 0.12f), V(0.12f, 2.36f, 0.12f));
                    k.Rod(F.Rust, V(s * 1.27f, 1.35f, Wall + 0.12f), V(s * 1.27f, 0f, Wall + 0.75f), 0.025f, 6);
                }
                k.Box(F.DarkWood, V(0, 1.23f, Wall + 0.12f), V(2.5f, 0.07f, 0.28f));
                k.Box(F.DarkWood, V(0, 1.92f, Wall - 0.03f), V(2.72f, 0.74f, 0.22f));
                foreach (float s in Sides)
                    k.Box(F.Red, V(0, 1.92f + s * 0.36f, Wall - 0.15f), V(2.76f, 0.06f, 0.07f));
                foreach (float x in new[] { -1.36f, 0.02f, 1.36f })
                    k.Box(F.Red, V(x, 1.92f, Wall - 0.15f), V(0.06f, 0.76f, 0.07f));
                k.Box(F.Rust, V(0, 2.36f, Wall - 0.1f), V(3.0f, 0.025f, 0.62f), Quaternion.Euler(7f, 0, 0.5f), 0.006f);
                k.Box(F.Zinc, V(0, 1.53f, Wall - 0.2f), V(2.3f, 0.05f, 0.14f));   // the strip lamp's tray
                // studs along the leather's edge
                for (int i = 0; i <= 24; i++)
                    foreach (float y in new[] { 0.05f, 1.16f })
                        k.Turn(F.Brass, V(-1.15f + i * 2.3f / 24f, y, Wall - 0.012f), Quaternion.Euler(-90, 0, 0), 6, false, R(0.016f, 0), R(0.011f, 0.008f), R(0, 0.011f));
                // two rails where the fallen ones wait, two tyres where the ball sits
                foreach (float s in Sides)
                    k.Box(F.Wood, V(2f + s * 0.15f, 0.062f, -7.65f), V(0.05f, 0.055f, 2.5f));
                foreach (float z in new[] { -8.7f, -7.65f, -6.6f })
                    k.Box(F.DarkWood, V(2f, 0.018f, z), V(0.46f, 0.036f, 0.1f));
                for (int i = 0; i < 2 && !tyres; i++)
                    k.Turn(F.Rubber, V(2.2f + i * 0.015f, 0.01f + i * 0.24f, -21.5f - i * 0.01f), Quaternion.identity, 22, true, R(0.2f, 0.03f), R(0.30f, 0.0f), R(0.365f, 0.03f), R(0.385f, 0.08f), R(0.385f, 0.16f), R(0.365f, 0.21f), R(0.30f, 0.24f), R(0.2f, 0.215f), R(0.185f, 0.12f));
                if (!tyres)
                    k.Turn(F.Red, V(2.215f, 0.25f, -21.51f), Quaternion.identity, 22, false, R(0.3865f, 0.09f), R(0.3865f, 0.15f));
                // what a night leaves lying in a gutter
                foreach (var (x, z, a, f) in new[] { (-1.08f, -17.3f, 4f, F.Green), (1.08f, -12.9f, -6f, F.Wood), (-1.08f, -9.7f, 8f, F.Wood) })
                    k.Turn(f, V(x, 0.165f, z), Quaternion.Euler(90f, a, 0), 10, false, R(0, 0), R(0.032f, 0.003f), R(0.032f, 0.13f), R(0.013f, 0.18f), R(0.013f, 0.23f), R(0, 0.232f));
            });
            // the back wall: a booth's back out of the same bar, buttoned
            Show("lane leather", t, Mat("things", 0.6f), p => p.Sheet(96, 40, Leather, (u, v) =>
            {
                float x = (u - 0.5f) * 2.36f, y = 0.02f + v * 1.17f, a = x / 0.30f, b = y / 0.30f;
                float d1 = Mathf.Abs(Mathf.Sin((a + b) * Mathf.PI * 0.5f)), d2 = Mathf.Abs(Mathf.Sin((a - b) * Mathf.PI * 0.5f));
                float puff = Mathf.Pow(Mathf.Clamp01(d1 * d2), 0.42f), rim = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u) * 14f, Mathf.Min(v, 1f - v) * 8f));
                return V(x, y, Wall + 0.045f - 0.06f * puff * rim);
            }, Vector3.back), default, false);
            YardKit.Make("lane back", t, "back", k => k.Box(F.DarkWood, V(0, 0.6f, Wall + 0.16f), V(2.4f, 1.2f, 0.17f)));
            Show("lane pit", t, Mat("things", 0.3f), p => p.Quad(V(-1.02f, 0.012f, Z1), V(1.02f, 0.012f, Z1), V(1.02f, 0.012f, Wall), V(-1.02f, 0.012f, Wall), Vector3.up, Black));
            // over the pins: devils, and who bowled last in lamps
            float fz = Wall - 0.142f;
            Show("lane devils", t, Mat("things", 0f, 1.15f), p => p.Quad(V(-1.33f, 1.59f, fz), V(-0.01f, 1.59f, fz), V(-0.01f, 2.25f, fz), V(-1.33f, 2.25f, fz), Vector3.back, Devils)
                .Quad(V(0.05f, 1.59f, fz), V(1.33f, 1.59f, fz), V(1.33f, 2.25f, fz), V(0.05f, 2.25f, fz), Vector3.back, Glass));
            ScoreFace.On(t, V(0.69f, 1.92f, fz - 0.012f), false);
            Show("lane strip", t, Bulb, p => p.Quad(V(-1.1f, 1.503f, fz - 0.12f), V(1.1f, 1.503f, fz - 0.12f), V(1.1f, 1.503f, fz), V(-1.1f, 1.503f, fz), Vector3.down, Rope));
            var bulbs = new List<Vector3>();
            foreach (float s in Sides)
                for (int i = 0; i <= 10; i++)
                    bulbs.Add(V(s * 1.175f, 0.33f, -20.5f + i * 1.55f));
            Bulbs("lane bulbs", t, bulbs, 0.035f);
            var white = new Rgba(1f, 0.86f, 0.66f);
            Lights.Omni(yard, new Vec3(laneX, 1.45f, -Wall + 1.5f), white, 5.5, 5.0);      // the strip over the pins
            Lights.Omni(yard, new Vec3(laneX, 2.8f, 17.5f), new Rgba(1f, 0.74f, 0.45f), 10.0, 14.0);   // the bulbs along the gutters
        }

        // ------------------------------------------------------------------ tin cans

        /// <summary>About the plank's middle on the ground: its top at 1 m, the tin wall 1.6 m behind it.</summary>
        public static void CanWall(Transform yard, Vec3 plank)
        {
            var at = new Vec3(plank.X, 0, plank.Z);
            var t = Root(yard, "cans", at);
            var bulbs = new List<Vector3>();
            YardKit.Make("can stand", t, "stand", k =>
            {
                k.Box(F.Wood, V(-0.01f, 0.951f, -0.118f), V(3.02f, 0.098f, 0.21f), Quaternion.Euler(0, 0.3f, 0));
                k.Box(F.Wood, V(0.02f, 0.950f, 0.112f), V(2.96f, 0.1f, 0.215f), Quaternion.Euler(0, -0.4f, 0));
                foreach (float s in Sides)
                {
                    var f = s < 0 ? F.Blue : F.Rust;
                    k.Turn(f, V(s * 1.2f, 0, 0), Quaternion.Euler(0, s * 40f, 0), 20, false, R(0, 0.02f), R(0.25f, 0.02f), R(0.262f, 0), R(0.262f, 0.02f), R(0.25f, 0.035f), R(0.25f, 0.29f), R(0.264f, 0.3f), R(0.264f, 0.315f), R(0.25f, 0.325f), R(0.25f, 0.57f), R(0.264f, 0.58f),
                        R(0.264f, 0.595f), R(0.25f, 0.605f), R(0.25f, 0.875f), R(0.262f, 0.885f), R(0.262f, 0.9f), R(0.245f, 0.9f), R(0.24f, 0.88f), R(0, 0.88f));
                    k.Box(F.DarkWood, V(s * 1.86f, 0.82f, 1.69f), V(0.1f, 1.7f, 0.08f), Quaternion.Euler(0, 0, s * 0.8f));
                    k.Rod(F.DarkWood, V(s * 1.7f, 1.2f, 1.7f), V(s * 1.75f, 0f, 2.35f), 0.035f, 6);
                    k.Tube(F.Steel, 0.016f, 6, false, YardKit.Bend(4, V(s * 1.1f, 1.5f, 1.66f), V(s * 1.1f, 2.05f, 1.64f), V(s * 1.1f, 2.2f, 1.3f), V(s * 1.1f, 2.1f, 1.0f)));
                    Lamp(k, bulbs, V(s * 1.1f, 2.06f, 0.95f), V(0, -1f, 0.1f), 0.19f, s < 0 ? F.Red : F.Green);
                }
                k.Box(F.DarkWood, V(0, 1.56f, 1.69f), V(3.9f, 0.09f, 0.07f), Quaternion.Euler(0, 0, 0.35f));
                k.Box(F.DarkWood, V(0, 0.45f, 1.69f), V(3.9f, 0.09f, 0.07f));
                k.Box(F.Rust, V(0, 0.8f, 1.645f), V(3.98f, 1.58f, 0.008f), null, 0.002f);   // (its back)
            });
            if (bulbs.Count == 0)
                foreach (float s in Sides)
                    bulbs.Add(V(s * 1.1f, 2.06f, 0.95f) + V(0, -1f, 0.1f).normalized * 0.06f);
            Bulbs("can bulbs", t, bulbs, 0.055f);
            Show("tin wall", t, Mat("tin", 0.4f, 0f, 0.85f), p => p.Sheet(264, 1, new Rect(0, 0, 1, 1), (u, v) => V((u - 0.5f) * 4f, v * 1.6f, 1.595f + 0.034f * Mathf.Sin(u * Mathf.PI * 2f * 33f)), Vector3.back), default, true);
            // what earlier rounds left at the foot of the wall
            var rnd = new System.Random(9);
            for (int i = 0; i < 7; i++)
            {
                var g = Show("can" + i % Targets, t, Mat("things", 0.6f), Can(i % Targets), V(-1.7f + i * 0.56f + (float)rnd.NextDouble() * 0.3f, 0.075f, 1.3f - (float)rnd.NextDouble() * 0.25f), true);
                g.transform.localRotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 90f);
            }
            Lights.Omni(yard, at + new Vec3(0, 2.0f, -0.55f), new Rgba(1f, 0.8f, 0.52f), 6.0, 5.5);   // (the two lamps: cans and wall)
        }

        // ------------------------------------------------------------------ cornhole

        /// <summary>The board about its middle (1.3 x 2.2 m, its top at 0.3 m, the hole 0.6 m behind the middle), and the line it's thrown from.</summary>
        public static void Cornhole(Transform yard, Vec3 middle, float lineX, float lineZ)
        {
            const float X = 0.65f, Z = 1.1f, Top = 0.303f, HoleZ = 0.6f, Hr = 0.222f;
            var t = Root(yard, "cornhole", middle);
            Vector2 U(Vector3 p) => new Vector2((p.x + X) / (2f * X), (p.z + Z) / (2f * Z));
            Show("board", t, Mat("board", 0.35f), p =>
            {
                // from the hole's edge straight out to the board's edge, all the way round, corners included
                var w = new List<float>();
                for (int i = 0; i < 48; i++)
                    w.Add(i * Mathf.PI / 24f);
                foreach (float cx in Sides)
                    foreach (float cz in Sides)
                        w.Add(Mathf.Repeat(Mathf.Atan2(cz * Z - HoleZ, cx * X), Mathf.PI * 2f));
                w.Sort();
                for (int i = 0; i <= w.Count; i++)
                {
                    float a = w[i % w.Count], c = Mathf.Cos(a), s = Mathf.Sin(a);
                    float far = Mathf.Min(X / Mathf.Max(Mathf.Abs(c), 1e-5f), (s > 0f ? Z - HoleZ : Z + HoleZ) / Mathf.Max(Mathf.Abs(s), 1e-5f));
                    Vector3 q0 = V(c * Hr, Top, HoleZ + s * Hr), q1 = V(c * far, Top, HoleZ + s * far);
                    int k = p.Vert(q0, Vector3.up, U(q0));
                    p.Vert(q1, Vector3.up, U(q1));
                    if (i > 0)
                    {
                        p.Tri(k - 2, k - 1, k + 1);
                        p.Tri(k - 2, k + 1, k);
                    }
                }
            }, default, true);
            // the plank's cut edge, and the dark under it
            Show("board hole", t, Mat("things", 0.3f), p =>
            {
                const int N = 32;
                for (int i = 0; i < N; i++)
                {
                    float a = i * Mathf.PI * 2f / N, b = (i + 1) * Mathf.PI * 2f / N;
                    Vector3 A = V(Mathf.Cos(a) * Hr, 0, HoleZ + Mathf.Sin(a) * Hr), B = V(Mathf.Cos(b) * Hr, 0, HoleZ + Mathf.Sin(b) * Hr), n = -V(Mathf.Cos((a + b) * 0.5f), 0, Mathf.Sin((a + b) * 0.5f)), up = Vector3.up;
                    p.Quad(A + up * 0.262f, B + up * 0.262f, B + up * Top, A + up * Top, n, Rope);
                    p.Quad(A + up * 0.012f, B + up * 0.012f, B + up * 0.262f, A + up * 0.262f, n, Black);
                }
                p.Quad(V(-0.3f, 0.012f, HoleZ - 0.3f), V(0.3f, 0.012f, HoleZ - 0.3f), V(0.3f, 0.012f, HoleZ + 0.3f), V(-0.3f, 0.012f, HoleZ + 0.3f), Vector3.up, Black);
            });
            var bulbs = new List<Vector3>();
            for (int i = 0; i < 8; i++)
                foreach (float s in Sides)
                    bulbs.Add(V(s * (X + 0.045f), 0.225f, -0.98f + i * 0.28f));
            for (int i = 0; i < 4; i++)
                foreach (float s in Sides)
                    bulbs.Add(V(-0.42f + i * 0.28f, 0.225f, s * (Z + 0.045f)));
            YardKit.Make("board frame", t, "frame", k =>
            {
                foreach (float s in Sides)
                {
                    k.Box(F.Wood, V(s * (X - 0.012f), 0.21f, 0), V(0.034f, 0.165f, 2.18f), null, 0.006f);
                    k.Box(F.DarkWood, V(s * (X - 0.02f), 0.075f, 0.02f), V(0.03f, 0.115f, 2.12f), Quaternion.Euler(0, 0, s), 0.006f);
                    k.Box(F.Wood, V(0, 0.21f, s * (Z - 0.012f)), V(1.29f, 0.165f, 0.034f), null, 0.006f);
                    k.Box(F.DarkWood, V(0, 0.075f, s * (Z - 0.02f)), V(1.24f, 0.115f, 0.03f), null, 0.006f);
                    foreach (float z in Sides)
                    {
                        k.Box(F.Rust, V(s * X, 0.2f, z * (Z - 0.07f)), V(0.02f, 0.2f, 0.16f), null, 0.004f);
                        k.Box(F.Rust, V(s * (X - 0.07f), 0.2f, z * Z), V(0.16f, 0.2f, 0.02f), null, 0.004f);
                    }
                }
                foreach (var b in bulbs)
                    k.Turn(F.Rubber, b - V(0, 0.045f, 0), Quaternion.identity, 6, false, R(0, -0.02f), R(0.018f, -0.02f), R(0.018f, 0.02f), R(0, 0.02f));
            });
            Bulbs("board bulbs", t, bulbs, 0.026f);
            Show("throw line", t, Mat("line", 0.2f), p => p.Quad(V(-6f, 0.014f, -0.06f), V(6f, 0.014f, -0.06f), V(6f, 0.014f, 0.06f), V(-6f, 0.014f, 0.06f), Vector3.up, new Rect(0, 0, 6f, 1f)),
                V(lineX - middle.X, 0, -(lineZ - middle.Z)));
            Lights.Omni(yard, middle + new Vec3(0, 1.7f, 0.2f), new Rgba(1f, 0.76f, 0.5f), 4.5, 3.8);
            // a post by the wall with two lamps on it: whoever throws, the sacks at their feet
            var post = V(-4.55f, 0, -7.6f);
            var lamps = new List<Vector3>();
            foreach (float s in Sides)
                lamps.Add(post + V(0.62f, 3.98f, s * 0.3f) + V(0.55f, -1f, s * 0.15f).normalized * 0.06f);
            YardKit.Make("line post", t, "line post", k =>
            {
                var none = new List<Vector3>();
                k.Box(F.DarkWood, post + V(0, 2.1f, 0), V(0.14f, 4.2f, 0.14f), Quaternion.Euler(0, 6f, 0.8f), 0.02f);
                foreach (float s in Sides)
                {
                    k.Tube(F.Steel, 0.018f, 6, false, YardKit.Bend(4, post + V(0.04f, 3.7f, s * 0.05f), post + V(0.2f, 4.1f, s * 0.2f), post + V(0.45f, 4.2f, s * 0.28f), post + V(0.6f, 4.06f, s * 0.3f)));
                    Lamp(k, none, post + V(0.62f, 3.98f, s * 0.3f), V(0.55f, -1f, s * 0.15f), 0.18f, s < 0 ? F.Yellow : F.Green);
                }
                k.Tube(F.Rubber, 0.012f, 4, false, post + V(0.08f, 3.7f, 0), post + V(0.085f, 0.1f, 0.02f));
                k.Box(F.Zinc, post + V(0.09f, 1.35f, 0), V(0.09f, 0.22f, 0.15f));
            });
            Bulbs("line post bulbs", t, lamps, 0.055f);
            Lights.Omni(yard, middle + new Vec3(post.x + 3.0f, 3.1f, -post.z), new Rgba(1f, 0.76f, 0.48f), 11.0, 9.0);
        }

        // ------------------------------------------------------------------ the loose things

        /// <summary>So many different things stand on the plank (three cans and two bottles).</summary>
        public const int Targets = 5;

        /// <summary>The i-th thing on the plank about its body's middle (the body: 0.22 m high, 0.07 m round). Cans are dented, each its own way.</summary>
        static Action<Pic> Can(int i) => p =>
        {
            if (i % 2 == 1)   // a stubby bottle
            {
                p.Turn(16, Cans[i], -0.11f, 0.125f, R(0, -0.104f), R(0.050f, -0.11f), R(0.058f, -0.10f), R(0.058f, 0.018f), R(0.050f, 0.045f), R(0.028f, 0.068f), R(0.022f, 0.085f), R(0.022f, 0.108f), R(0.027f, 0.110f), R(0.027f, 0.125f), R(0, 0.125f));
                return;
            }
            p.Turn(20, Cans[i], -0.11f, 0.11f, R(0, -0.100f), R(0.052f, -0.102f), R(0.056f, -0.11f), R(0.060f, -0.107f), R(0.068f, -0.092f), R(0.068f, -0.045f), R(0.068f, 0f), R(0.068f, 0.045f), R(0.068f, 0.086f), R(0.058f, 0.104f), R(0.055f, 0.11f), R(0.051f, 0.104f), R(0, 0.102f));
            float turn = i * 1.9f;
            p.Bend(q =>
            {
                var o = q;
                foreach (var (a, y, deep) in new[] { (turn, 0.02f, 0.017f), (turn + 2.4f, -0.05f, 0.011f), (turn + 4.1f, 0.055f, 0.009f) })
                {
                    var c = V(Mathf.Cos(a) * 0.068f, y, Mathf.Sin(a) * 0.068f);
                    o -= V(c.x, 0, c.z).normalized * (deep * Mathf.Exp(-(q - c).sqrMagnitude / 0.0012f));
                }
                return o;
            });
        };

        /// <summary>A sack of corn, 0.32 x 0.12 x 0.32 m: full in the middle, flat at the hem, lumpy.</summary>
        static Action<Pic> Sack(Rect cell) => p =>
        {
            foreach (float s in Sides)
                p.Sheet(16, 16, cell, (u, v) =>
                {
                    float x = u * 2f - 1f, z = v * 2f - 1f, edge = Mathf.Clamp01((1f - x * x) * (1f - z * z));
                    float pinch = 1f - 0.05f * (1f - Mathf.Abs(x * z)) * Mathf.Max(x * x, z * z);   // (the sides pulled in, the corners stand out)
                    float lump = 0.88f + 0.24f * Mathf.PerlinNoise(x * 2.3f + 5f, z * 2.3f + (s > 0 ? 3f : 11f));
                    return V(x * 0.163f * pinch, s * Mathf.Min(0.0595f, 0.004f + 0.056f * Mathf.Pow(edge, 0.42f) * lump), z * 0.163f * pinch);
                }, Vector3.up * s);
        };

        static readonly HashSet<Transform> _balls = new HashSet<Transform>();
        /// <summary>The basketballs as drawn (gone ones too: check for null).</summary>
        public static HashSet<Transform> Balls => _balls;

        /// <summary>Every peer that draws, before the first of them comes.</summary>
        public static void Register()
        {
            var made = PropBody.Made;
            if (made.ContainsKey("yard/basketball"))
                return;
            made["yard/basketball"] = t =>
            {
                Show("basketball", t, Mat("things", 0.36f), p => p.Ball(Vector3.zero, 0.19f, Basket), default, true);
                _balls.RemoveWhere(b => b == null);
                _balls.Add(t);
            };
            made["yard/bowling_ball"] = t => Show("bowling ball", t, Mat("things", 0.92f), p => p.Ball(Vector3.zero, 0.22f, Marble, 32), default, true);
            made["yard/bowling_pin"] = t => PinRest.On(t, Show("pin", t, Mat("things", 0.6f), p => p.Turn(20, Pin, -0.28f, 0.28f, R(0, -0.28f), R(0.048f, -0.28f), R(0.055f, -0.27f), R(0.077f, -0.22f), R(0.098f, -0.15f), R(0.109f, -0.08f), R(0.106f, -0.03f), R(0.090f, 0.035f),
                R(0.066f, 0.09f), R(0.050f, 0.135f), R(0.046f, 0.165f), R(0.051f, 0.195f), R(0.061f, 0.225f), R(0.062f, 0.245f), R(0.052f, 0.266f), R(0.030f, 0.278f), R(0, 0.28f)), default, true).transform);
            for (int i = 0; i < Targets; i++)
            {
                int n = i;
                made["yard/target_" + i] = t => Show("can" + n, t, Target, Can(n), default, true);
            }
            for (int i = 0; i < 2; i++)
            {
                int n = i;
                made["yard/sack_" + i] = t => Show("sack" + n, t, Mat("things", 0.12f), Sack(Cell(256 * n, 512, 256, 256)), default, true);
            }
        }
    }

    /// <summary>The pins swept aside for the second ball lie end to end in the rules, half inside each other: on their two rails they're drawn side by side
    /// instead, across them. Only where a pin is drawn: its body and the picture's own root (drawn between ticks) stay as they are.</summary>
    public sealed class PinRest : MonoBehaviour
    {
        Transform _pin = null!, _body = null!;
        bool _lies;

        public static void On(Transform root, Transform pin)
        {
            var r = root.gameObject.AddComponent<PinRest>();
            r._pin = pin;
            r._body = root.parent;
        }

        /// <summary>Is a pin at p (yard metres, x right, z toward the pins' end negative) with its head that way one of the swept?</summary>
        public static bool Swept(Vector3 p, Vector3 up)
            => Mathf.Abs(p.x - ((float)Core.Yard.YardGames.LaneX + 2f)) < 0.01f && Mathf.Abs(p.y - 0.2f) < 0.01f && Mathf.Abs(up.y) < 0.02f && Mathf.Abs(up.x) < 0.02f;

        void LateUpdate()
        {
            if (_body == null)
                return;
            bool lies = Swept(_body.position, _body.up);
            if (lies == _lies)
                return;
            _lies = lies;
            _pin.localRotation = lies ? Quaternion.AngleAxis(90f, Quaternion.Inverse(_body.rotation) * Vector3.up) : Quaternion.identity;
        }
    }
}
