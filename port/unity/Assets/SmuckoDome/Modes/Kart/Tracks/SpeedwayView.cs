using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// SMUCKODOME SPEEDWAY (2026-12-21, the owner: "like we're on an F1 track or something with seating"): Maple Court's place is a
    /// grand prix circuit on a bright day. The course and where its scenery has room are Core's <see cref="CourtTrack"/>. This file is
    /// the ground: mown grass, the asphalt with its racing line and skid marks, kerbs, gravel. .Stands the grandstands and their crowd,
    /// .Pits the pits and the paddock, .Dress the barriers, marshals, towers, balloons and the hills, .Live what moves (the crowd's
    /// cheer, the television camera on the big screen, the sky's traffic).
    /// Everything solid is a plain box, the same on every peer, 3 m or more off the road; the looks are made in code, with a few of
    /// the packs' pieces (cars, tents, trees, cones) that have a stand-in or are left out without them.
    /// </summary>
    public sealed partial class SpeedwayView : KitView
    {
        static readonly Color RedC = new Color(0.82f, 0.09f, 0.1f), WhiteC = new Color(0.93f, 0.93f, 0.9f), Steel = new Color(0.62f, 0.65f, 0.7f),
            DarkC = new Color(0.13f, 0.14f, 0.17f), ConcreteC = new Color(0.7f, 0.7f, 0.68f), Navy = new Color(0.1f, 0.18f, 0.36f), GoldC = new Color(1f, 0.74f, 0.12f), GlassC = new Color(0.18f, 0.36f, 0.5f);

        protected override void Define()
        {
            GroundC = Grass;
            Look["top"] = Col(0.1, 0.4, 0.9);
            Look["horizon"] = Col(0.62, 0.86, 1.0);
            Look["clouds"] = 0.25;
            Look["fog"] = Col(0.66, 0.84, 0.98);
            Look["fog_begin"] = 160.0;
            Look["fog_end"] = 900.0;
            Look["sun"] = 2.3;
            Look["sun_color"] = Col(1.0, 0.96, 0.86);
            Look["sun_rot"] = new List<object?> { -46.0, 38.0, 0.0 };
            Look["ambient"] = 1.1;
        }

        protected override void BuildScene()
        {
            Ground();
            foreach (var (what, at) in CourtTrack.ScenerySpots)
                Claim(at.GetCenter(), 0.1);
            Elsewhere(Edges);
            AfterAll(Asphalt_);   // (laid between them)
            Later(Kerbs);
            Later(Gravel);
            Stands_();
            Pits();
            Paddock();
            Barriers();
            Dressing();
        }

        /// <summary>No grandstands of the kit's by the grid: this track has its own.</summary>
        protected override void Stands() { }

        /// <summary>A scenery spot of Core's by name (the k-th of them).</summary>
        static Rect2 Spot(string what, int k = 0)
        {
            foreach (var (w, at) in CourtTrack.ScenerySpots)
                if (w == what && k-- == 0)
                    return at;
            throw new ArgumentException(what);
        }

        // ------------------------------------------------------------------ the ground

        /// <summary>One flat floor to stand on; what shows is mown grass, on past the walls to the hills.</summary>
        void Ground()
        {
            var e = K.Extent().Grow((float)K.Margin);
            var c = e.GetCenter();
            Collider(V3(e.Size.X, 1, e.Size.Y), V3(c.X, -0.5, c.Y));
            if (!Draws)
                return;
            var mat = Mats.Lit(Color.white, "speedway grass");
            mat.SetTexture("_BaseMap", GrassPic());
            mat.SetFloat("_Smoothness", 0.05f);
            const float Far = 480f, Step = 120f;
            for (float x = c.X - Far; x < c.X + Far; x += Step)
                for (float z = c.Y - Far; z < c.Y + Far; z += Step)
                {
                    var m = new RockMesh();
                    m.Quad(U(V(x, z)), U(V(x + Step, z)), U(V(x + Step, z + Step)), U(V(x, z + Step)), Vector3.up, 16f);
                    m.Commit(Root, "grass", mat, false);
                }
        }

        static Texture2D Pic(string name, int n, Func<int, int, Color> f, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            var sheet = new Pics.Sheet<Color32>(n * n, px =>
            {
                Pics.Rows(n, y =>
                {
                    for (int x = 0; x < n; x++)
                        px[y * n + x] = f(x, y);
                });
            });
            return Pics.Of(name, sheet, () => new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = wrap, anisoLevel = 8 });
        }

        /// <summary>Wrapping noise: `cells` across the picture.</summary>
        static float Noise(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            float fx = Mathf.SmoothStep(0, 1, x - i), fy = Mathf.SmoothStep(0, 1, y - j);
            float H(int a, int b) => RockMesh.Hash(a % cells, b % cells, seed);
            return Mathf.Lerp(Mathf.Lerp(H(i, j), H(i + 1, j), fx), Mathf.Lerp(H(i, j + 1), H(i + 1, j + 1), fx), fy);
        }

        /// <summary>16 m of lawn: two mown bands, blades and a little clover.</summary>
        static Texture2D GrassPic() => Pic("speedway grass", 512, (x, y) =>
        {
            float u = x / 512f, v = y / 512f;
            float band = u < 0.5f ? 1f : 0f;
            float n = 0.5f * Noise(u, v, 128, 1) + 0.3f * Noise(u, v, 40, 2) + 0.2f * Noise(u, v, 9, 3);
            float k = 0.78f + 0.4f * n;
            var c = Color.Lerp(new Color(0.2f, 0.47f, 0.13f), new Color(0.29f, 0.58f, 0.17f), band);
            c = new Color(c.r * k, c.g * k, c.b * k);
            return RockMesh.Hash(x / 2, y / 2, 8) > 0.996f ? Color.Lerp(c, new Color(0.7f, 0.8f, 0.4f), 0.35f) : c;
        });

        // ------------------------------------------------------------------ the road

        /// <summary>A point of a road edge: where, which way is off the road, how far along the edge, how far (m) from the nearest
        /// bend it's the inside of, and past the last one it's the outside of.</summary>
        sealed class Edge
        {
            public Vec2 P, N;
            public float S, In = 99f, Out = 99f;
        }

        /// <summary>The two edges (left, right), a point every 0.6 m or so, their bends rounded.</summary>
        readonly List<Edge>[] _edge = { new List<Edge>(), new List<Edge>() };
        /// <summary>The slips of asphalt the rounded insides add: the bend's sharp inside corner and its curve.</summary>
        readonly List<(Vec2 Tip, List<Vec2> Curve)> _fillets = new List<(Vec2, List<Vec2>)>();
        /// <summary>The racing line, a point every 2 m round the lap.</summary>
        readonly List<Vec2> _line = new List<Vec2>();

        static Vec2 Right(Vec2 d) => new Vec2(-d.Y, d.X);
        static float Turn(Vec2 a, Vec2 b) => (float)Math.Atan2(a.X * b.Y - a.Y * b.X, Vec2.Dot(a, b));

        void Edges()
        {
            int n = Wp.Count;
            float hw = (float)W * 0.5f;
            for (int q = 0; q < 2; q++)
            {
                float side = q == 0 ? -1f : 1f;
                var pts = _edge[q];
                var bends = new List<(int From, int To, bool In)>();
                for (int i = 0; i < n; i++)
                {
                    Vec2 a = Wp[(i + n - 1) % n], b = Wp[i], c = Wp[(i + 1) % n];
                    var d0 = Vec2.Normalize(b - a);
                    var d1 = Vec2.Normalize(c - b);
                    float turn = Turn(d0, d1);
                    Vec2 n0 = Right(d0) * side, n1 = Right(d1) * side;
                    int from = pts.Count;
                    if (turn * side > 0.01f)
                    {
                        // the inside: a curve across the corner
                        var tip = b + Vec2.Normalize(n0 + n1) * (hw / Mathf.Cos(turn * 0.5f));
                        float cut = Cut(turn, Mathf.Min(Vec2.Distance(a, b), Vec2.Distance(b, c)));
                        var curve = new List<Vec2>();
                        for (int k = 0; k <= 10; k++)
                        {
                            float t = k / 10f;
                            var p = Vec2.Lerp(Vec2.Lerp(tip - d0 * cut, tip, t), Vec2.Lerp(tip, tip + d1 * cut, t), t);
                            curve.Add(p);
                            Add(p, Vec2.Normalize(Vec2.Lerp(n0, n1, t)));
                        }
                        _fillets.Add((tip, curve));
                    }
                    else
                    {
                        int k1 = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(turn) * hw / 0.6f));
                        for (int k = 0; k <= k1; k++)
                        {
                            var o = Vec2.Normalize(Vec2.Lerp(n0, n1, (float)k / k1));
                            Add(b + o * hw, o);
                        }
                    }
                    if (Mathf.Abs(turn) > 0.3f)
                        bends.Add((from, pts.Count - 1, turn * side > 0f));
                    // the straight on from it (to where the next bend's own points start)
                    float len = Vec2.Distance(b, c), t0 = Bend(i, side), t1 = len - Bend((i + 1) % n, side);
                    for (float s = t0; s < t1; s += 0.6f)
                        Add(b + d1 * s + n1 * hw, n1);
                }
                void Add(Vec2 p, Vec2 o) => pts.Add(new Edge { P = p, N = o });
                float run = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    pts[i].S = run;
                    run += Vec2.Distance(pts[i].P, pts[(i + 1) % pts.Count].P);
                }
                foreach (var (from, to, inside) in bends)
                {
                    for (int i = from; i <= to; i++)
                        if (inside) pts[i].In = 0f; else pts[i].Out = 0f;
                    foreach (int way in new[] { -1, 1 })
                    {
                        float far = 0f;
                        int j = way < 0 ? from : to;
                        while (far < 16f)
                        {
                            int k = (j + way + pts.Count) % pts.Count;
                            far += Vec2.Distance(pts[j].P, pts[k].P);
                            j = k;
                            if (inside) pts[j].In = Mathf.Min(pts[j].In, far);
                            else if (way > 0) pts[j].Out = Mathf.Min(pts[j].Out, far);
                        }
                    }
                }
            }
            RacingLine();
        }

        /// <summary>How far each way from the inside corner's tip its curve starts: 4.5 m, less where the next bend is close.</summary>
        float Cut(float turn, float shorter) => Mathf.Clamp(shorter * 0.48f - (float)W * 0.5f * Mathf.Tan(Mathf.Abs(turn) * 0.5f), 0.4f, 4.5f);

        /// <summary>How much of the road's length from waypoint i its bend takes on this side.</summary>
        float Bend(int i, float side)
        {
            int n = Wp.Count;
            Vec2 a = Wp[(i + n - 1) % n], b = Wp[i], c = Wp[(i + 1) % n];
            float turn = Turn(b - a, c - b);
            return turn * side <= 0.01f ? 0.6f : 0.6f + (float)W * 0.5f * Mathf.Tan(turn * side * 0.5f) + Cut(turn, Mathf.Min(Vec2.Distance(a, b), Vec2.Distance(b, c)));
        }

        /// <summary>The way round a driver would take: the lap's centre line pulled tight like a string, kept 1.9 m off the edges.</summary>
        void RacingLine()
        {
            var mid = new List<Vec2>();
            var nrm = new List<Vec2>();
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % n];
                float len = Vec2.Distance(a, b);
                int k1 = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
                for (int k = 0; k < k1; k++)
                    mid.Add(Vec2.Lerp(a, b, (float)k / k1));
            }
            int m = mid.Count;
            for (int i = 0; i < m; i++)
                nrm.Add(Right(Vec2.Normalize(mid[(i + 1) % m] - mid[(i + m - 1) % m])));
            var off = new float[m];
            float lim = (float)W * 0.5f - 1.9f;
            for (int it = 0; it < 1500; it++)
                for (int i = 0; i < m; i++)
                {
                    Vec2 a = mid[(i + m - 1) % m] + nrm[(i + m - 1) % m] * off[(i + m - 1) % m], b = mid[(i + 1) % m] + nrm[(i + 1) % m] * off[(i + 1) % m];
                    float want = Vec2.Dot((a + b) * 0.5f - mid[i], nrm[i]);
                    off[i] = Mathf.Clamp(Mathf.Lerp(off[i], want, 0.8f), -lim, lim);
                }
            for (int i = 0; i < m; i++)
                _line.Add(mid[i] + nrm[i] * off[i]);
        }

        /// <summary>4 m of asphalt: grit, a few pale stones, old patches.</summary>
        static Material AsphaltMat()
        {
            var m = Mats.Lit(Color.white, "speedway asphalt");
            m.SetTexture("_BaseMap", Pic("speedway asphalt", 512, (x, y) =>
            {
                float u = x / 512f, v = y / 512f;
                float g = 0.39f + 0.05f * (Noise(u, v, 170, 21) - 0.5f) + 0.05f * (Noise(u, v, 60, 22) - 0.5f) + 0.05f * (Noise(u, v, 6, 23) - 0.5f);
                float h = RockMesh.Hash(x, y, 24);
                if (h > 0.985f) g += 0.13f;
                else if (h < 0.02f) g -= 0.07f;
                return new Color(g, g, g * 1.05f);
            }));
            m.SetFloat("_Smoothness", 0.18f);
            return m;
        }

        void Asphalt_()
        {
            var mat = AsphaltMat();
            float hw = (float)W * 0.5f;
            int n = Wp.Count;
            RockMesh m = new RockMesh();
            for (int i = 0; i < n; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % n];
                var r = Right(Vec2.Normalize(b - a)) * hw;
                m.Quad(U(a - r, 0.05), U(a + r, 0.05), U(b + r, 0.05), U(b - r, 0.05), Vector3.up, 4f);
                for (int q = 0; q < 28; q++)
                {
                    float a0 = q * Mathf.PI * 2f / 28f, a1 = (q + 1) * Mathf.PI * 2f / 28f;
                    m.Tri(U(a, 0.05), U(a + V(Math.Cos(a0), Math.Sin(a0)) * hw, 0.05), U(a + V(Math.Cos(a1), Math.Sin(a1)) * hw, 0.05), Vector3.up, 4f);
                }
                if (i % 6 == 5 || i == n - 1)
                {
                    m.Commit(Root, "road", mat, false);
                    m = new RockMesh();
                }
            }
            m = new RockMesh();
            foreach (var (tip, curve) in _fillets)
                for (int k = 0; k + 1 < curve.Count; k++)
                    m.Tri(U(tip, 0.049), U(curve[k], 0.049), U(curve[k + 1], 0.049), Vector3.up, 4f);
            // the pit lane and its ways in and out (only for looks)
            void Pad(params Vec2[] p)
            {
                for (int k = 1; k + 1 < p.Length; k++)
                    m.Tri(U(p[0], 0.035), U(p[k], 0.035), U(p[k + 1], 0.035), Vector3.up, 4f);
            }
            Pad(V(10, -72), V(18, -72), V(18, 16), V(10, 16));
            Pad(V(10, 16), V(18, 16), V(14, 30), V(5.8, 44), V(5.8, 32));
            Pad(V(10, -72), V(18, -72), V(12, -88), V(5.8, -96), V(5.8, -84));
            m.Commit(Root, "pit lane", mat, false);
            var p = new PaintMesh();
            foreach (var e in _edge)   // the white lines
                Ribbon(p, e, _ => true, -0.42f, -0.2f, 0.064f, 0.064f, _ => WhiteC);
            // the straight's edge of the pit lane, its boxes
            void Bar(Vec2 a, Vec2 b, float w, Color c) => p.At(U((a + b) * 0.5f), Dir(b - a)).Quad(new Vector3(-w / 2, 0.05f, -Vec2.Distance(a, b) / 2), new Vector3(w / 2, 0.05f, -Vec2.Distance(a, b) / 2),
                new Vector3(w / 2, 0.05f, Vec2.Distance(a, b) / 2), new Vector3(-w / 2, 0.05f, Vec2.Distance(a, b) / 2), Vector3.up, c);
            Bar(V(13.4, -72), V(13.4, 16), 0.15f, WhiteC);
            for (int k = 0; k < 10; k++)
            {
                double z = -64 + k * 8;
                foreach (double s in new[] { -2.2, 2.2 })
                    Bar(V(13.9, z + s), V(17.4, z + s), 0.12f, GoldC);
                Bar(V(13.9, z - 2.2), V(13.9, z + 2.2), 0.12f, GoldC);
            }
            p.Commit(Root, "lines", false);
            Rubber();
        }

        /// <summary>A direction on the ground, Unity space.</summary>
        static Vector3 Dir(Vec2 d) => new Vector3(d.X, 0f, -d.Y).normalized;

        /// <summary>A strip along an edge where `on`, from a to b metres off the road's edge, coloured by the edge's own length.</summary>
        void Ribbon(PaintMesh m, List<Edge> e, Func<Edge, bool> on, float a, float b, float ya, float yb, Func<Edge, Color> c)
        {
            m.At(Matrix4x4.identity);
            for (int i = 0; i < e.Count; i++)
            {
                Edge p = e[i], q = e[(i + 1) % e.Count];
                if (!on(p) || !on(q) || Vec2.DistanceSquared(p.P, q.P) < 1e-5f)
                    continue;
                m.Quad(U(p.P + p.N * a, ya), U(p.P + p.N * b, yb), U(q.P + q.N * b, yb), U(q.P + q.N * a, ya), Vector3.up, c(p));
            }
        }

        /// <summary>Red and white kerbs on the inside of every bend and where karts run wide after it, a green strip behind.</summary>
        void Kerbs()
        {
            var m = new PaintMesh();
            foreach (var e in _edge)
            {
                bool On(Edge x) => x.In < 6.5f || x.Out < 11f;
                // LARGE: red and white kerbs, twenty a second
                Color C(Edge x) => ((int)(x.S / 1.3f) & 1) == 0 ? (Calm.On ? new Color(0.62f, 0.34f, 0.3f) : RedC) : (Calm.On ? new Color(0.65f, 0.42f, 0.37f) : WhiteC);   // (still red and white to the eye, but close in brightness: they go by twenty times a second)
                Ribbon(m, e, On, -0.12f, 0.55f, 0.062f, 0.105f, C);
                Ribbon(m, e, On, 0.55f, 1.05f, 0.105f, 0.03f, C);
                Ribbon(m, e, x => x.Out < 9f, 1.05f, 1.9f, 0.03f, 0.02f, _ => new Color(0.12f, 0.42f, 0.3f));
            }
            m.Commit(Root, "kerbs", false);
        }

        /// <summary>The rubber the racing line has laid down, and skid marks into the slow bends.</summary>
        void Rubber()
        {
            var mat = Mats.Lit(new Color(1f, 1f, 1f, 0.99f), "rubber");
            mat.SetTexture("_BaseMap", Pic("rubber", 128, (x, y) =>
            {
                // across: two wheel tracks with soft sides; along: worn unevenly
                float u = (x + 0.5f) / 128f, v = y / 128f;
                float w = Mathf.Exp(-Mathf.Pow((Mathf.Abs(u - 0.5f) - 0.2f) / 0.13f, 2f));
                float edge = Mathf.Clamp01((0.5f - Mathf.Abs(u - 0.5f)) * 8f);
                float a = (0.35f + 0.65f * w) * edge * (0.75f + 0.5f * Noise(u, v, 32, 41) * Noise(u, v, 5, 42) * 2f);
                return new Color(0.03f, 0.03f, 0.035f, Mathf.Clamp01(a) * 0.72f);
            }));
            mat.SetFloat("_Smoothness", 0.35f);
            var v3 = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            void Strip(List<Vec2> pts, float width, double y, float u0, float u1)
            {
                float s = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    var d = Vec2.Normalize(pts[Math.Min(i + 1, pts.Count - 1)] - pts[Math.Max(i - 1, 0)]);
                    var r = Right(d) * width * 0.5f;
                    int k = v3.Count;
                    v3.Add(U(pts[i] - r, y)); v3.Add(U(pts[i] + r, y));
                    uv.Add(new Vector2(u0, s / 9f)); uv.Add(new Vector2(u1, s / 9f));
                    if (i > 0)
                        t.AddRange(new[] { k - 2, k - 1, k, k - 1, k + 1, k });
                    if (i + 1 < pts.Count)
                        s += Vec2.Distance(pts[i], pts[i + 1]);
                }
            }
            var loop = new List<Vec2>(_line) { _line[0] };
            Strip(loop, 3.0f, 0.056, 0f, 1f);
            // skids: a pair of wheels locked on the way into each sharper bend
            var rnd = new System.Random(4242);
            for (int i = 0; i < Wp.Count; i++)
            {
                Vec2 a = Wp[(i + Wp.Count - 1) % Wp.Count], b = Wp[i], c = Wp[(i + 1) % Wp.Count];
                if (Mathf.Abs(Turn(b - a, c - b)) < 0.5f)
                    continue;
                int at = 0;
                for (int k = 0; k < _line.Count; k++)
                    if (Vec2.DistanceSquared(_line[k], b) < Vec2.DistanceSquared(_line[at], b))
                        at = k;
                for (int s = 0; s < 3; s++)
                {
                    int from = at - 5 - rnd.Next(5), len = 4 + rnd.Next(5);
                    float side = (float)(rnd.NextDouble() - 0.5) * 3.4f, drift = (float)(rnd.NextDouble() - 0.5) * 1.6f;
                    foreach (float wheel in new[] { -0.6f, 0.6f })
                    {
                        var pts = new List<Vec2>();
                        for (int k = 0; k <= len; k++)
                        {
                            int j = ((from + k) % _line.Count + _line.Count) % _line.Count;
                            var d = Vec2.Normalize(_line[(j + 1) % _line.Count] - _line[j]);
                            pts.Add(_line[j] + Right(d) * (side + wheel + drift * k * k / (len * len)));
                        }
                        if (pts.TrueForAll(p => RoadDist(p) < W * 0.5 - 0.4))
                            Strip(pts, 0.24f, 0.0585, 0.27f, 0.33f);
                    }
                }
            }
            Flat(v3, uv, t, mat, "rubber", null);
        }

        /// <summary>The gravel traps: raked, with a ragged edge.</summary>
        void Gravel()
        {
            var mat = Mats.Lit(Color.white, "gravel");
            mat.SetTexture("_BaseMap", Pic("gravel", 256, (x, y) =>
            {
                float u = x / 256f, v = y / 256f;
                float g = 0.72f + 0.5f * (Noise(u, v, 85, 51) - 0.5f) + 0.12f * Mathf.Sin(v * Mathf.PI * 2f * 8f + Noise(u, v, 6, 52) * 2f);
                return new Color(0.8f * g, 0.68f * g, 0.46f * g);
            }));
            mat.SetFloat("_Smoothness", 0.05f);
            var m = new RockMesh();
            for (int g = 0; g < 4; g++)
            {
                var r = Spot("gravel", g);
                var c = r.GetCenter();
                var ring = new List<Vec2>();
                for (int k = 0; k < 48; k++)
                {
                    double a = k * Math.PI * 2 / 48, cs = Math.Cos(a), sn = Math.Sin(a);
                    // (a rounded rectangle, a little ragged)
                    double q = Math.Pow(Math.Pow(Math.Abs(cs), 5) + Math.Pow(Math.Abs(sn), 5), -0.2) * (0.95 + 0.07 * RockMesh.Hash(k, g, 61));
                    var p = c + V(cs * q * r.Size.X * 0.5, sn * q * r.Size.Y * 0.5);
                    double off = RoadDist(p) - (W * 0.5 + 0.6);
                    if (off < 0.0)   // (up to the kerb, never over it)
                        p += Vec2.Normalize(p - OnRoad(p)) * (float)-off;
                    ring.Add(p);
                }
                for (int k = 0; k < 48; k++)
                    m.Tri(U(c, 0.03), U(ring[k], 0.012), U(ring[(k + 1) % 48], 0.012), Vector3.up, 3f);
            }
            m.Commit(Root, "gravel", mat, false);
        }

        /// <summary>The centre line's nearest point.</summary>
        Vec2 OnRoad(Vec2 p)
        {
            int i = T.RoadDist(p).I;
            Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
            return Vec2.Lerp(a, b, Math.Clamp(Vec2.Dot(p - a, b - a) / Vec2.DistanceSquared(a, b), 0f, 1f));
        }

        /// <summary>The loose things by the kerbs: cones here (a trash can has no business on a race track).</summary>
        public override void ServerProps()
        {
            for (int k = 0; k < T.CurbProps.Count; k++)
                M.SpawnProp(G3(T.CanPos(k, k < T.CurbFlip.Count && T.CurbFlip[k]), 0.4), 0.0, new GdDict<string, object?>
                {
                    ["shape"] = "cyl", ["radius"] = 0.24, ["height"] = 0.75, ["mass"] = 3.0, ["fragility"] = 0.0,
                    ["color"] = KartRaceMode.ColorData(Col(1.0, 0.42, 0.08)), ["model"] = "kit/cone", ["name"] = "",
                });
        }
    }
}
