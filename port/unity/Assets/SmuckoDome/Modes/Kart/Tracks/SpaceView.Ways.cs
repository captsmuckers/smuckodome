using System;
using System.Collections.Generic;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Star Station's corridors as drawn: ribbed, eight-sided, each its own colour and its own kind of mess; the airlock; the waste
    /// chute.</summary>
    public sealed partial class SpaceView
    {
        sealed class Style
        {
            public Color Wall, Low, Rib, Light, Ambient = new Color(0.3f, 0.31f, 0.37f);
            public double RibEvery = 6.0;
            /// <summary>Windows: every how many ribs (0 = none), on which side (0 = both).</summary>
            public int Window, Side;
        }

        static readonly Dictionary<string, Style> Styles = new Dictionary<string, Style>
        {
            ["avenue"] = new Style { Wall = new Color(0.86f, 0.66f, 0.34f), Low = new Color(0.35f, 0.4f, 0.46f), Rib = new Color(0.5f, 0.5f, 0.55f), Light = Warm, Window = 2, Side = -1 },
            ["spoke"] = new Style { Wall = new Color(0.62f, 0.68f, 0.72f), Low = new Color(0.8f, 0.42f, 0.16f), Rib = new Color(0.95f, 0.5f, 0.16f), Light = Amber, RibEvery = 4.2 },
            ["vents"] = new Style { Wall = new Color(0.5f, 0.6f, 0.46f), Low = new Color(0.3f, 0.32f, 0.3f), Rib = new Color(0.36f, 0.4f, 0.36f), Light = Lime, Ambient = new Color(0.22f, 0.26f, 0.24f), RibEvery = 5.0 },
            ["airlock"] = new Style { Wall = new Color(0.85f, 0.87f, 0.9f), Low = new Color(0.75f, 0.76f, 0.8f), Rib = new Color(0.7f, 0.72f, 0.78f), Light = Cold, RibEvery = 5.0 },
            ["service"] = new Style { Wall = new Color(0.45f, 0.6f, 0.68f), Low = new Color(0.7f, 0.5f, 0.2f), Rib = new Color(0.55f, 0.4f, 0.26f), Light = Amber, Window = 3, Side = -1 },
        };

        /// <summary>A corridor's wall from its foot to its ceiling: (metres in from the wall, part of its height).</summary>
        static readonly (float In, float Up)[] Profile = { (0f, 0f), (0f, 0.13f), (0f, 0.62f), (1.7f, 0.86f), (3.6f, 1f) };

        /// <summary>A spot on a corridor's wall: side -1 / 1, k along the profile.</summary>
        Vector3 OnWall(Corridor c, double u, float side, float inward, double y) => U(By(u, side * (WallOff - inward)), RoadY(u) + y);

        void Ways()
        {
            foreach (var c in _ways)
            {
                var st = Styles[c.Place];
                foreach (float side in new[] { -1f, 1f })
                    CorridorWall(c, st, side, side < 0 ? c.L0 : c.R0, side < 0 ? c.L1 : c.R1);
                CorridorTop(c, st, Math.Min(c.L0, c.R0), Math.Max(c.L1, c.R1));
            }
            AvenueDress();
            SpokeDress();
            VentsDress();
            AirlockDress();
            ServiceDress();
            Chute();
        }

        IEnumerable<(double U0, double U1)> Steps(double u0, double u1, double step)
        {
            for (int i = (int)Math.Floor(u0 + 1e-6); i < u1 - 1e-6; i++)
            {
                double a = Math.Max(i, u0), b = Math.Min(i + 1, u1);
                int n = Math.Max(1, (int)Math.Round(SegLen(i) * (b - a) / step));
                for (int k = 0; k < n; k++)
                    yield return (a + (b - a) * k / n, a + (b - a) * (k + 1) / n);
            }
        }

        bool ChuteMouth(string place, Vec2 p) => place == "service" && ByChute(p, 1.3);

        void CorridorWall(Corridor c, Style st, float side, double u0, double u1)
        {
            var m = new StationMesh(_lampPlan) { Ambient = st.Ambient };
            float h = (float)c.High;
            int bay = 0;
            double s = 0;
            foreach (var (a, b) in Steps(u0, u1, st.RibEvery))
            {
                bay++;
                bool window = st.Window > 0 && bay % st.Window == 0 && side == st.Side;
                double len = Vec2.Distance(By(a, side * WallOff), By(b, side * WallOff));
                if (len < 0.05)
                    continue;
                var road = U(By((a + b) * 0.5, 0), RoadY((a + b) * 0.5) + h * 0.5);
                for (int k = 0; k < Profile.Length - 1; k++)
                {
                    var (i0, y0) = Profile[k];
                    var (i1, y1) = Profile[k + 1];
                    int kk = k, nv = k == 1 ? 3 : 1;
                    float high = Mathf.Sqrt((i1 - i0) * (i1 - i0) + (y1 - y0) * (y1 - y0) * h * h);
                    if (window && k == 1)
                    {
                        Window(m, c, side, a, b, y0 * h, y1 * h, st);
                        continue;
                    }
                    m.Sheet(3, nv, (float)len / 4f, high / 4f, (u, v) => OnWall(c, a + (b - a) * u, side, Mathf.Lerp(i0, i1, v), Mathf.Lerp(y0, y1, v) * h),
                        p => road - p, (u, v) => (kk == 0 ? st.Low : st.Wall) * (0.92f + 0.12f * Hs(bay, kk * 7 + (int)(v * 3), 9401)),
                        (u, v) => ChuteMouth(c.Place, By(a + (b - a) * u, side * WallOff)) && (Profile[kk].Up + (y1 - y0) * v) * h < 6.9f);
                }
                if (!ChuteMouth(c.Place, By(a, side * WallOff)))
                    Rib(m, c, st, a, side);
                s += len;
            }
            Rib(m, c, st, u1, side);
            m.Commit(Root, c.Place + " wall", _wall);
        }

        /// <summary>A rib up the wall and over to the middle, with a line of light down its face.</summary>
        void Rib(StationMesh m, Corridor c, Style st, double u, float side)
        {
            float h = (float)c.High;
            var f = U(Way(u)) - U(Vec2.Zero);
            for (int k = 1; k < Profile.Length; k++)
            {
                var (i0, y0) = Profile[k == 1 ? 0 : k - 1 == 1 ? 1 : k - 1];
                var (i1, y1) = Profile[k];
                Vector3 a = OnWall(c, u, side, i0 + 0.12f, y0 * h), b = OnWall(c, u, side, i1 + 0.12f, y1 * h);
                var d = (b - a).normalized;
                // LARGE: ribs and their lights overhead, six a second
                m.Box((a + b) * 0.5f, new Vector3(0.5f, Vector3.Distance(a, b) + 0.25f, 0.55f), Quaternion.LookRotation(f, d), (Calm.On ? Color.Lerp(st.Rib, st.Wall, 0.75f) : st.Rib), 2f, true);   // (close to the wall's own colour: six ribs go by in a second)
                if (k is 2 or 3)
                {
                    var into = (OnWall(c, u, side, i0 + 1f, y0 * h) - OnWall(c, u, side, i0, y0 * h)).normalized * 0.3f + (k == 3 ? Vector3.down * 0.12f : Vector3.zero);
                    Tube(c.Place + (int)u, (Calm.On ? st.Light * 0.12f : st.Light), a + into + d * 0.3f, b + into - d * 0.3f, 0.055f);
                }
            }
        }

        void Window(StationMesh m, Corridor c, float side, double a, double b, float y0, float y1, Style st)
        {
            Vector3 P(double t, float y, float inn = 0f) => OnWall(c, a + (b - a) * t, side, inn, y);
            var road = P(0.5, y0, 4f) - P(0.5, y0);
            float lo = y0 + 0.5f, hi = y1 - 0.4f;
            // a deep frame round it
            foreach (var (p, q, r, s) in new[] { (P(0, y0), P(1, y0), P(1, lo), P(0, lo)), (P(0, hi), P(1, hi), P(1, y1), P(0, y1)), (P(0, lo), P(0.1, lo), P(0.1, hi), P(0, hi)), (P(0.9, lo), P(1, lo), P(1, hi), P(0.9, hi)) })
                m.Quad(p, q, r, s, road, st.Rib, Vector2.zero, new Vector2(1, 0), new Vector2(1, 0.2f), new Vector2(0, 0.2f));
            foreach (var (p, q, n) in new[] { (P(0.1, lo), P(0.9, lo), Vector3.up), (P(0.1, hi), P(0.9, hi), Vector3.down), (P(0.1, lo), P(0.1, hi), P(1, lo) - P(0, lo)), (P(0.9, lo), P(0.9, hi), P(0, lo) - P(1, lo)) })
                m.Quad(p, q, q - road.normalized * 0.5f, p - road.normalized * 0.5f, n, st.Rib * 0.7f, Vector2.zero, new Vector2(1, 0), new Vector2(1, 0.1f), new Vector2(0, 0.1f));
            var g = new RockMesh();
            g.Quad(P(0.1, lo, -0.4f), P(0.9, lo, -0.4f), P(0.9, hi, -0.4f), P(0.1, hi, -0.4f), road);
            g.Commit(Root, "window", _glass, false);
        }

        void CorridorTop(Corridor c, Style st, double u0, double u1)
        {
            var m = new StationMesh(_lampPlan) { Ambient = st.Ambient };
            float h = (float)c.High;
            float edge = WallOff - Profile[^1].In;
            foreach (var (a, b) in Steps(u0, u1, 3.0))
            {
                m.Sheet(4, 1, edge * 2f / 4f, 0.75f, (u, v) => U(By(a + (b - a) * v, Mathf.Lerp(-edge, edge, u)), RoadY(a + (b - a) * v) + h), _ => Vector3.down, (_, _) => st.Wall * 0.7f);
                // a line of light down the middle
                double q = Calm.On ? b : a + (b - a) * 0.82;   // (calm: one line without gaps)
                if (Calm.On || Hs((int)(a * 97), 1, 9402) > 0.12f)   // (one in eight has gone)
                    Tube(c.Place + (int)a, Calm.On ? st.Light * 0.7f : st.Light, U(By(a, -0.5), RoadY(a) + h - 0.18), U(By(q, -0.5), RoadY(q) + h - 0.18), 0.13f);
            }
            // pipes along both corners
            foreach (var (off, y, r, tint) in new[] { (-edge - 0.7, h - 1.25, 0.24f, new Color(0.7f, 0.36f, 0.2f)), (-edge - 0.15, h - 0.75, 0.15f, new Color(0.75f, 0.75f, 0.7f)), (edge + 0.6, h - 1.2, 0.3f, new Color(0.35f, 0.5f, 0.55f)) })
            {
                var pts = new List<Vector3>();
                foreach (var (a, b) in Steps(Math.Max(c.L0, c.R0), Math.Min(c.L1, c.R1), 3.0))
                {
                    if (pts.Count == 0)
                        pts.Add(U(By(a, off), RoadY(a) + y));
                    pts.Add(U(By(b, off), RoadY(b) + y));
                }
                m.Pipe(pts, r, tint);
            }
            m.Commit(Root, c.Place + " ceiling", _wall);
        }

        /// <summary>Where a thing by the wall stands: its foot, facing the road.</summary>
        Matrix4x4 Beside(double u, double off, double y = 0.0)
        {
            var p = By(u, off);
            var to = Right(Way(u)) * (off > 0 ? -1f : 1f);
            return Matrix4x4.TRS(U(p, RoadY(u) + y), Quaternion.LookRotation(U(to) - U(Vec2.Zero), Vector3.up), Vector3.one);
        }

        static void Crate(ToyMesh m, Vector3 at, float s, C c, float yaw)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            m.Box(at + Vector3.up * s * 0.5f, new Vector3(s, s, s * 1.2f), c, q);
            foreach (float y in new[] { 0.06f, 0.94f })
                m.Box(at + Vector3.up * s * y, new Vector3(s * 1.06f, s * 0.1f, s * 1.26f), C.Dark, q);
            m.Box(at + q * new Vector3(0, s * 0.55f, s * 0.61f), new Vector3(s * 0.3f, s * 0.2f, 0.03f), C.Cream, q);
        }

        void AvenueDress()
        {
            var m = new ToyMesh();
            // lockers with coats hanging out, a drinks machine, a bench somebody sleeps on, trolleys
            for (int k = 0; k < 5; k++)
            {
                double u = 1.02 + k * 0.085;
                m.At = Beside(u, WallOff - 0.45);
                for (int q = 0; q < 3; q++)
                    m.Box(new Vector3(-0.75f + q * 0.75f, 1.1f, 0), new Vector3(0.7f, 2.2f, 0.7f), (k + q) % 4 == 0 ? C.Rust : C.Teal).Box(new Vector3(-0.75f + q * 0.75f + 0.22f, 1.15f, 0.37f), new Vector3(0.05f, 0.25f, 0.05f), C.Silver)
                        .Box(new Vector3(-0.75f + q * 0.75f, 1.85f, 0.36f), new Vector3(0.4f, 0.18f, 0.02f), C.Black);
                if (k == 1)
                    m.Box(new Vector3(0, 1.2f, 0.5f), new Vector3(0.6f, 1.0f, 0.16f), C.Orange, Quaternion.Euler(0, 0, 6));
            }
            foreach (double u in new[] { 1.55, 1.62, 2.08 })
            {
                m.At = Beside(u, -WallOff + 0.6);
                m.Box(new Vector3(0, 1.15f, 0), new Vector3(1.3f, 2.3f, 0.9f), u < 1.6 ? C.Red : C.Navy).Box(new Vector3(-0.15f, 1.45f, 0.47f), new Vector3(0.8f, 1.2f, 0.03f), u < 1.6 ? C.Sign : C.Cold).Box(new Vector3(0, 0.42f, 0.46f), new Vector3(0.8f, 0.25f, 0.04f), C.Black).Box(new Vector3(0.48f, 1.4f, 0.47f), new Vector3(0.12f, 0.5f, 0.04f), C.Silver);
            }
            m.At = Matrix4x4.identity;
            m.Put(Root, "avenue things", false);
        }

        void SpokeDress()
        {
            var m = new ToyMesh();
            foreach (double u in new[] { 13.35, 13.75, 14.3, 14.75, 15.1 })
            {
                m.At = Beside(u, -WallOff + 0.8);
                Crate(m, Vector3.zero, 1.2f, C.Beige, 8);
                if (u > 14)
                    Crate(m, new Vector3(0.15f, 1.2f, 0), 0.9f, C.Teal, -14);
                m.Rod(new Vector3(1.5f, 0.45f, 0), new Vector3(1.5f, 0.45f, 0.9f), 0.45f, C.Red, 12).Rod(new Vector3(1.5f, 0.45f, -0.05f), new Vector3(1.5f, 0.45f, 0.95f), 0.12f, C.Dark, 8);
            }
            m.At = Matrix4x4.identity;
            m.Put(Root, "spoke things", false);
        }

        /// <summary>The vents: where the specimen comes out, on the wall nearest each of its spots: a big round grille, hanging by one hinge.</summary>
        readonly List<(Vec2 Spot, Transform? Grille, Vector3 At, Quaternion Face)> _ventMouths = new List<(Vec2, Transform?, Vector3, Quaternion)>();

        void VentsDress()
        {
            var sp = T.Hazards.Find(h => h.Id == "specimen")!;
            var ring = new ToyMesh();
            var hole = new RockMesh();
            foreach (var spot in sp.Spots!)
            {
                double best = 1e9, bu = 21.5;
                for (double u = 21.0; u < 23.1; u += 0.01)
                {
                    double d = Vec2.Distance(By(u, 0), spot);
                    if (d < best) { best = d; bu = u; }
                }
                float side = Vec2.Dot(spot - By(bu, 0), Right(Way(bu))) > 0 ? 1f : -1f;
                var f = Beside(bu, side * (WallOff - 0.08), 2.1);
                for (int k = 0; k < 16; k++)
                {   // (its rim)
                    float a = k * Mathf.PI / 8f, b = (k + 1) * Mathf.PI / 8f;
                    ring.At = f;
                    ring.Rod(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 1.75f, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * 1.75f, 0.17f, k % 4 == 0 ? C.Yellow : C.Grey, 6);
                    hole.Tri(f.MultiplyPoint3x4(new Vector3(0, 0, 0.03f)), f.MultiplyPoint3x4(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.02f) * 1.72f), f.MultiplyPoint3x4(new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0.02f) * 1.72f), f.MultiplyVector(Vector3.forward));
                }
                var hinge = Node("grille");
                hinge.localPosition = f.MultiplyPoint3x4(new Vector3(0, 1.6f, 0.12f));
                hinge.localRotation = f.rotation;
                var g = new ToyMesh();
                for (int k = -4; k <= 4; k++)
                {
                    float x = k * 0.36f, w = Mathf.Sqrt(Mathf.Max(0.01f, 1.62f * 1.62f - x * x));
                    g.Box(new Vector3(x, -1.6f, 0), new Vector3(0.11f, w * 2f, 0.06f), C.Silver);
                }
                g.Box(new Vector3(0, -1.6f, 0.02f), new Vector3(3.1f, 0.14f, 0.07f), C.Rust);
                g.Put(hinge, "grille", false);
                _ventMouths.Add((spot, hinge, f.MultiplyPoint3x4(Vector3.zero), f.rotation));
                // scratches and something green running down from it
                for (int k = 0; k < 5; k++)
                {
                    float x = -1.1f + 0.5f * k + 0.2f * Hs(k, (int)(bu * 9), 9411), l = 0.5f + 1.0f * Hs(k, 2 + (int)(bu * 9), 9411);
                    var a = f.MultiplyPoint3x4(new Vector3(x, -1.5f, 0.1f));
                    Tube("slime", new Color(0.5f, 1.35f, 0.25f), a, a + Vector3.down * Mathf.Min(l, 0.55f), 0.05f + 0.05f * Hs(k, 7, 9411));
                }
            }
            ring.At = Matrix4x4.identity;
            // tanks along the walls between them, each with something pale in it
            for (int k = 0; k < 6; k++)
            {
                double u = 21.18 + k * 0.33;
                float side = k % 2 == 0 ? -1f : 1f;
                var p = By(u, side * (WallOff - 0.9));
                if (_ventMouths.Exists(v => Vector3.Distance(v.At, U(p, RoadY(u) + 2)) < 3.4f) || InHall(p) || RoadDist(p) < 7.6)
                    continue;
                ring.At = Beside(u, side * (WallOff - 0.9));
                ring.Lathe(Vector3.zero, C.Dark, new[] { (0f, 0f), (0.85f, 0f), (0.85f, 0.5f), (0.7f, 0.6f), (0f, 0.6f) }, 12).Lathe(new Vector3(0, 3.3f, 0), C.Dark, new[] { (0f, 0f), (0.75f, 0f), (0.85f, 0.15f), (0.6f, 0.7f), (0f, 0.75f) }, 12);
                var tank = new RockMesh();
                for (int q = 0; q < 14; q++)
                {
                    float a = q * Mathf.PI / 7f, b = (q + 1) * Mathf.PI / 7f;
                    Vector3 X(float an, float y) => ring.At.MultiplyPoint3x4(new Vector3(Mathf.Cos(an) * 0.68f, y, Mathf.Sin(an) * 0.68f));
                    tank.Quad(X(a, 0.6f), X(b, 0.6f), X(b, 3.3f), X(a, 3.3f), X((a + b) * 0.5f, 2) - ring.At.MultiplyPoint3x4(Vector3.up * 2));
                }
                tank.Commit(Root, "tank", _tank ??= SmuckoDome.Game.World.Mats.Unlit(new Color(0.45f, 1.25f, 0.55f, 0.32f), "star_tank", true), false);
                ring.Ball(new Vector3(0, 1.9f, 0), 0.32f, C.GatorPale, 1.25f).Rod(new Vector3(0, 1.6f, 0), new Vector3(0.12f, 0.95f, 0.1f), 0.12f, C.GatorPale).Ball(new Vector3(0.1f, 2f, 0.26f), 0.08f, C.Eye);
            }
            ring.At = Matrix4x4.identity;
            ring.Put(Root, "vents", false);
            hole.Commit(Root, "vent holes", _dark, false);
        }

        Material? _tank;

        void AirlockDress()
        {
            var m = new StationMesh(_lampPlan) { Ambient = new Color(0.4f, 0.41f, 0.46f) };
            var toy = new ToyMesh();
            foreach (double u in new[] { 23.12, 23.96 })
            {
                // a great round door frame, its two leaves drawn back into the walls either side
                var f = Beside(u, 0.0, 0.0);
                f = Matrix4x4.TRS(U(By(u, 0), RoadY(u)), Quaternion.LookRotation(U(Way(u)) - U(Vec2.Zero), Vector3.up), Vector3.one);
                const int N = 28;
                const float R0 = 8.3f, R1 = 12.5f, Cy = 3.6f;
                Vector3 P(float a, float r, float z)
                {
                    float x = Mathf.Cos(a) * r, y = Cy + Mathf.Sin(a) * r;
                    if (r > R0 + 0.1f) { x = Mathf.Clamp(x, -8.7f, 8.7f); y = Mathf.Min(y, 9.6f); }
                    return f.MultiplyPoint3x4(new Vector3(x, Mathf.Max(y, -0.4f), z));
                }
                for (int k = 0; k < N; k++)
                {
                    float a = Mathf.Lerp(-0.45f, Mathf.PI + 0.45f, (float)k / N), b = Mathf.Lerp(-0.45f, Mathf.PI + 0.45f, (k + 1f) / N);
                    foreach (float z in new[] { -0.5f, 0.5f })
                        m.Quad(P(a, R0 - 1.6f * Mathf.Max(0, Mathf.Sin(a)), z), P(b, R0 - 1.6f * Mathf.Max(0, Mathf.Sin(b)), z), P(b, R1, z), P(a, R1, z), f.MultiplyVector(new Vector3(0, 0, z)), new Color(0.95f, 0.95f, 0.95f),
                            new Vector2(k * 0.55f, 0), new Vector2(k * 0.55f + 0.55f, 0), new Vector2(k * 0.55f + 0.55f, 1.1f), new Vector2(k * 0.55f, 1.1f));
                    m.Quad(P(a, R0 - 1.6f * Mathf.Max(0, Mathf.Sin(a)), -0.5f), P(b, R0 - 1.6f * Mathf.Max(0, Mathf.Sin(b)), -0.5f), P(b, R0 - 1.6f * Mathf.Max(0, Mathf.Sin(b)), 0.5f), P(a, R0 - 1.6f * Mathf.Max(0, Mathf.Sin(a)), 0.5f),
                        f.MultiplyPoint3x4(new Vector3(0, Cy, 0)) - P((a + b) * 0.5f, R0, 0), Color.white, new Vector2(k * 0.5f, 0), new Vector2(k * 0.5f + 0.5f, 0), new Vector2(k * 0.5f + 0.5f, 0.5f), new Vector2(k * 0.5f, 0.5f));
                }
                toy.At = f;
                foreach (float x in new[] { -1f, 1f })
                    toy.Lathe(new Vector3(x * 5.2f, 8.1f, 0), C.Dark, new[] { (0f, 0f), (0.32f, 0f), (0.32f, 0.15f), (0f, 0.16f) }, 10, Quaternion.Euler(180, 0, 0));
            }
            m.Commit(Root, "airlock doors", _stripe);
            // suits on hooks, a rack of helmets, a bench
            for (int k = 0; k < 7; k++)
            {
                double u = 23.28 + k * 0.09;
                toy.At = Beside(u, WallOff - 0.5);
                var c = k % 3 == 0 ? C.Orange : C.White;
                if (k == 4)
                    continue;   // (somebody's out)
                toy.Lathe(new Vector3(0, 0.75f, 0), c, new[] { (0.2f, 0f), (0.32f, 0.25f), (0.36f, 0.8f), (0.2f, 1.05f), (0f, 1.07f) }, 10, null, 0.7f).Rod(new Vector3(-0.17f, 0.8f, 0), new Vector3(-0.2f, 0.1f, 0.05f), 0.15f, c).Rod(new Vector3(0.17f, 0.8f, 0), new Vector3(0.2f, 0.1f, 0.05f), 0.15f, c)
                    .Rod(new Vector3(-0.33f, 1.6f, 0), new Vector3(-0.45f, 0.95f, 0.1f), 0.12f, c).Rod(new Vector3(0.33f, 1.6f, 0), new Vector3(0.45f, 0.95f, 0.1f), 0.12f, c)
                    .Ball(new Vector3(0, 2.05f, 0.02f), 0.3f, C.White).Ball(new Vector3(0, 2.05f, 0.12f), 0.25f, C.Glass).Box(new Vector3(0, 2.45f, -0.2f), new Vector3(0.9f, 0.08f, 0.5f), C.Grey);
            }
            toy.At = Matrix4x4.identity;
            toy.Put(Root, "airlock things", false);
        }

        void ServiceDress()
        {
            var m = new ToyMesh();
            for (int k = 0; k < 26; k++)
            {
                double u = 31.9 + k * 0.165;
                float side = k % 3 == 0 ? 1f : -1f;
                var p = By(u, side * (WallOff - 0.9));
                if (u > 36 || ByChute(p, 2.4) || RoadDist(p) < 7.3 || InDomeWall(p))
                    continue;
                m.At = Beside(u, side * (WallOff - 0.85));
                switch (k % 5)
                {
                    case 0: case 3:
                        Crate(m, Vector3.zero, 1.25f, k % 2 == 0 ? C.Orange : C.Beige, 10 * Hs(k, 1, 9421));
                        Crate(m, new Vector3(0.1f, 1.25f, -0.05f), 0.8f, C.Green, 30);
                        break;
                    case 1:
                        foreach (float x in new[] { -0.6f, 0.3f })
                            m.Lathe(new Vector3(x, 0, 0), x < 0 ? C.Blue : C.Yellow, new[] { (0f, 0f), (0.38f, 0f), (0.38f, 0.45f), (0.41f, 0.48f), (0.38f, 0.51f), (0.38f, 1.0f), (0f, 1.02f) }, 12);
                        break;
                    case 2:   // (a coil of hose and a mop in its bucket)
                        m.Lathe(Vector3.zero, C.Grey, new[] { (0f, 0f), (0.25f, 0f), (0.32f, 0.45f), (0.28f, 0.45f), (0.24f, 0.1f), (0f, 0.1f) }, 10).Rod(new Vector3(0, 0.2f, 0), new Vector3(0.3f, 1.7f, -0.3f), 0.03f, C.Tan, 5);
                        break;
                    default:
                        m.Box(new Vector3(0, 0.55f, 0), new Vector3(1.6f, 1.1f, 0.8f), C.Teal).Box(new Vector3(0, 1.15f, 0), new Vector3(1.7f, 0.1f, 0.9f), C.Dark).Box(new Vector3(-0.4f, 0.65f, 0.42f), new Vector3(0.4f, 0.3f, 0.03f), C.Sign).Ball(new Vector3(0.35f, 0.7f, 0.42f), 0.09f, C.TailLamp);
                        break;
                }
            }
            m.At = Matrix4x4.identity;
            m.Put(Root, "service things", false);
        }

        // ------------------------------------------------------------------ the chute

        void Chute()
        {
            var pts = ChutePts;
            var m = new StationMesh(_lampPlan) { Ambient = new Color(0.3f, 0.34f, 0.3f) };
            var junk = new ToyMesh();
            // a dented eight-sided pipe, from where it's clear of the hull road to where it opens on the service deck
            var line = new List<(Vec2 P, Vec2 D)>();
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var d = Vec2.Normalize(pts[i + 1] - pts[i]);
                float len = Vec2.Distance(pts[i], pts[i + 1]);
                int n = Math.Max(1, (int)Math.Round(len / 2.0));
                for (int k = 0; k < n + (i == pts.Count - 2 ? 1 : 0); k++)
                    line.Add((pts[i] + d * (len * k / n), d));
            }
            for (int i = 1; i < line.Count - 1; i++)
                line[i] = (line[i].P, Vec2.Normalize(line[i + 1].P - line[i - 1].P));
            var ring = new[] { (-1f, 0f), (-1f, 0.55f), (-0.55f, 1f), (0.55f, 1f), (1f, 0.55f), (1f, 0f) };
            Vector3 At(int i, int k)
            {
                var (p, d) = line[i];
                var (x, y) = ring[k];
                float dent = 0.3f * (Hs(i, k, 9431) - 0.4f);
                return U(p + Right(d) * (x * (ChuteOff + (k == 0 || k == 5 ? 0f : dent))), Lie(p) + y * (ChuteHigh + dent));
            }
            for (int i = 0; i < line.Count - 1; i++)
            {
                var mid = (line[i].P + line[i + 1].P) * 0.5f;
                var core = U(mid, Lie(mid) + 3.0);
                for (int k = 0; k < 5; k++)
                {
                    var q = (At(i, k) + At(i + 1, k + 1)) * 0.5f;
                    var g = Flat(q);
                    if (RoadDist(g) < W * 0.5 + 3.4)
                        continue;
                    m.Quad(At(i, k), At(i, k + 1), At(i + 1, k + 1), At(i + 1, k), core - q, new Color(0.62f, 0.66f, 0.5f) * (0.8f + 0.3f * Hs(i, k, 9432)), new Vector2(k * 0.9f, i * 0.5f), new Vector2(k * 0.9f + 0.9f, i * 0.5f), new Vector2(k * 0.9f + 0.9f, i * 0.5f + 0.5f), new Vector2(k * 0.9f, i * 0.5f + 0.5f));
                }
                // its floor, and what's stuck to it
                Vector3 F(int j, float x) => L(line[j].P + Right(line[j].D) * (x * ChuteOff), 0.03);
                for (int x = -2; x < 2; x++)
                    m.Quad(F(i, x * 0.5f), F(i, x * 0.5f + 0.5f), F(i + 1, x * 0.5f + 0.5f), F(i + 1, x * 0.5f), Vector3.up, new Color(0.55f, 0.52f, 0.42f), new Vector2(x * 0.45f, i * 0.5f), new Vector2(x * 0.45f + 0.45f, i * 0.5f), new Vector2(x * 0.45f + 0.45f, i * 0.5f + 0.5f), new Vector2(x * 0.45f, i * 0.5f + 0.5f));
                if (i % 3 == 0 && RoadDist(mid) > W * 0.5 + 5)
                {
                    for (int k = 0; k < 5; k++)
                        Tube("chute", Lime, Vector3.Lerp(At(i, k), core, 0.03f), Vector3.Lerp(At(i, k + 1), core, 0.03f), 0.06f);
                    float a = Hs(i, 4, 9433) * 2f - 1f;
                    junk.At = Matrix4x4.TRS(Vector3.Lerp(At(i, a > 0 ? 4 : 1), core, 0.08f), Quaternion.Euler(Hs(i, 5, 9433) * 360, Hs(i, 6, 9433) * 360, 0), Vector3.one);
                    switch (i % 4)
                    {
                        case 0: junk.Lathe(Vector3.zero, C.Cream, new[] { (0f, 0f), (0.3f, 0.05f), (0.1f, 0.12f), (0.12f, 0.4f), (0f, 0.42f) }, 8); break;
                        case 1: junk.Box(Vector3.zero, new Vector3(0.5f, 0.05f, 0.5f), C.Tan).Ball(new Vector3(0.1f, 0.05f, 0), 0.1f, C.Red); break;
                        case 2: junk.Rod(Vector3.zero, new Vector3(0, 0.8f, 0), 0.14f, C.Orange).Box(new Vector3(0, 0.85f, 0.1f), new Vector3(0.2f, 0.12f, 0.4f), C.Dark); break;   // (a boot)
                        default: junk.Ball(Vector3.zero, 0.25f, C.GatorPale, 0.5f).Rod(Vector3.zero, new Vector3(0, -0.5f, 0), 0.05f, C.GatorPale); break;
                    }
                }
            }
            junk.At = Matrix4x4.identity;
            junk.Put(Root, "stuck", false);
            m.Commit(Root, "chute", _wall);
        }
    }
}
