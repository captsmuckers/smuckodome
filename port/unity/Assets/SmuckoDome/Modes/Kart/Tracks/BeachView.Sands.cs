using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The sand between it all: the bar under its thatch, the helter-skelter, the chair-o-plane going round with people asleep in it, huts, deckchairs, stalls
    /// with their shutters down, palms that came from a catalogue.</summary>
    public sealed partial class BeachView
    {
        Transform? _chairs;
        readonly List<Transform> _swings = new List<Transform>();
        /// <summary>Where people can be: round the bar, at its tables, in the deckchairs (spot, height, which way they face, what they're doing).</summary>
        readonly List<(Vec2 P, double Y, Vec2 Face, bool Sit)> _seats = new List<(Vec2, double, Vec2, bool)>();
        readonly List<(Vec2 P, double Y, Vec2 Face)> _beds = new List<(Vec2, double, Vec2)>();

        void Sands()
        {
            var m = new PaintMesh();
            BeachBar(m);
            Skelter();
            ChairOPlane();
            Huts(m);
            Deckchairs(m);
            Stalls(m);
            Palms(m);
            m.Commit(Root, "sands");
            _fab.Commit(Root, "sands");
            // over the sand road, the last of the Illuminations; and one where it comes back up to the front
            Illumination(Sm(26, 0.55), "pint", 6.0f, 7.2f, 10.6, 0.0);
            Illumination(Sm(10, 0.55), "gull", 6.0f, 7.2f);
        }

        // ------------------------------------------------------------------ the bar

        void BeachBar(PaintMesh m)
        {
            var r = BeachTrack.Bar;
            Vec2 c = r.GetCenter(), s = r.Size;
            float hx = s.X * 0.5f, hz = s.Y * 0.5f;
            Vector3 A(double x, double y, double z) => U(c + V(x, z), y);
            const float Floor = 0.35f;
            _fab.Box(_oldWood, A(0, Floor - 0.2, 0), new Vector3(s.X, 0.4f, s.Y));
            for (int k = 0; k < 5; k++)
                foreach (float z in new[] { -hz + 0.6f, hz - 0.6f })
                {
                    double x = -hx + 0.7 + k * (s.X - 1.4) / 4;
                    _fab.Tube(_oldWood, A(x, Floor, z), A(x, 4.2, z), 0.17f, 8);
                    if (k < 4)
                        Festoon(A(x, 3.9, z * 1.02f), A(x + (s.X - 1.4) / 4, 3.9, z * 1.02f), 0.5f, 0.5f, null, 0.09f);
                }
            // thatch: four slopes and a cocked ridge
            Vector3 e0 = A(-hx - 1, 3.9, hz + 1), e1 = A(hx + 1, 3.9, hz + 1), e2 = A(hx + 1, 3.9, -hz - 1), e3 = A(-hx - 1, 3.9, -hz - 1), t0 = A(-hx * 0.5, 7.4, 0), t1 = A(hx * 0.5, 7.8, 0);
            var roof = new RockMesh();
            void Slope(Vector3 a, Vector3 b, Vector3 d, Vector3 e)
            {
                const int N = 8, K = 4;
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < K; j++)
                    {
                        Vector3 G(int x, int y) { float v = (float)y / K; return Vector3.Lerp(Vector3.Lerp(a, b, (float)x / N), Vector3.Lerp(e, d, (float)x / N), v) + Vector3.down * (0.5f * Mathf.Sin(v * Mathf.PI)) + Vector3.up * (0.12f * (Hs(x, y, 261) - 0.5f)); }
                        roof.Quad(G(i, j), G(i + 1, j), G(i + 1, j + 1), G(i, j + 1), Vector3.up, 3f);
                    }
            }
            Slope(e0, e1, t1, t0); Slope(e2, e3, t0, t1); Slope(e3, e0, t0, t0); Slope(e1, e2, t1, t1);
            roof.Commit(Root, "thatch", _thatch);
            for (int k = 0; k < 46; k++)
            {   // (its ragged hem)
                float u = k / 46f * 4f, f = u % 1f;
                Vector3 p = u < 1 ? Vector3.Lerp(e0, e1, f) : u < 2 ? Vector3.Lerp(e1, e2, f) : u < 3 ? Vector3.Lerp(e2, e3, f) : Vector3.Lerp(e3, e0, f);
                m.At(p, Quaternion.Euler(0, k * 40, 0)).Bar(Vector3.up * 0.1f, new Vector3(0.06f, -0.34f - 0.2f * Hs(k, 1, 262), 0.03f), 0.2f, 0.05f, C3(0.72, 0.52, 0.28), 5);
            }
            // the counter, round the back wall of bottles
            _fab.Box(Painted(Teal), A(0, Floor + 0.55, -0.4), new Vector3(9.4f, 1.1f, 3.6f));
            _fab.Box(_oldWood, A(0, Floor + 1.14, -0.4), new Vector3(10f, 0.12f, 4.2f));
            _fab.Box(_oldWood, A(0, Floor + 2.3, -0.4), new Vector3(6.4f, 2.4f, 0.24f));
            foreach (float side in new[] { -1f, 1f })
                for (int row = 0; row < 3; row++)
                {
                    _fab.Box(_oldWood, A(0, Floor + 1.5 + 0.62 * row, -0.4 + side * 0.28), new Vector3(6.2f, 0.06f, 0.34f));
                    for (int k = 0; k < 17; k++)
                    {
                        m.At(A(-2.9 + 0.36 * k, Floor + 1.53 + 0.62 * row, -0.4 + side * 0.3), Quaternion.identity);
                        var bc = new[] { C3(0.16, 0.5, 0.26), C3(0.9, 0.5, 0.1), C3(0.8, 0.14, 0.16), C3(0.9, 0.88, 0.8), C3(0.2, 0.42, 0.72), C3(0.5, 0.26, 0.1) }[(int)(Hs(k, row, 263) * 5.99f)];
                        float h = 0.24f + 0.12f * Hs(k, row, 264);
                        m.Bar(Vector3.zero, Vector3.up * h, 0.085f, 0.085f, bc, 7);
                        m.Bar(Vector3.up * h, Vector3.up * (h + 0.15f), 0.04f, 0.03f, bc, 6, true);
                    }
                }
            for (int k = 0; k < 5; k++)
            {   // pumps
                m.At(A(-1.6 + 0.8 * k, Floor + 1.2, 1.3), Quaternion.identity);
                m.Bar(Vector3.zero, Vector3.up * 0.55f, 0.05f, 0.09f, k % 2 == 0 ? Coral : C3(0.95, 0.68, 0.22), 8, true);
            }
            foreach (double x in new[] { -5.0, 5.0 })
                Lit(A(x, 3.3, 1), new Color(1f, 0.7f, 0.38f), 13, 34);
            Drawing("pint", A(0, 9.6, 1.5), Way(V(0, 1)), 4.4f, 0.26f, 0.1f);
            Drawing("pint", A(-hx * 0.7, 9.0, 0), Way(V(-1, 0)), 3.4f, 0.26f, 0.09f);
            // stools round it, tables under umbrellas out on the sand toward the road
            for (int k = 0; k < 9; k++)
            {
                double x = -4.4 + 1.1 * k;
                foreach (double z in new[] { 2.45, -3.2 })
                {
                    m.At(A(x, Floor, z), Quaternion.identity);
                    m.Bar(Vector3.zero, Vector3.up * 0.72f, 0.05f, C3(0.4, 0.38, 0.4));
                    m.Bar(Vector3.up * 0.7f, Vector3.up * 0.8f, 0.2f, 0.2f, Coral, 10, true);
                    if (z > 0 && k % 2 == 0 || z < 0 && k % 4 == 1)
                        _seats.Add((c + V(x, z), Floor + 0.02, V(0, -Math.Sign(z)), true));
                }
            }
            int n = 0;
            foreach (var (x, z) in new[] { (-14.5, 5.0), (-16.5, -3.0), (13.6, 3.0), (-8.5, 8.6), (3.5, 8.4), (10.2, 8.0) })
            {
                var p = c + V(x, z);
                if (RoadDist(p) < 11.6 || ShortcutDist(p) < 6)
                    continue;
                double y = Low(p);
                m.At(U(p, y), Quaternion.Euler(0, n * 50, 0));
                m.Bar(Vector3.up * 0.7f, Vector3.up * 0.76f, 0.72f, 0.72f, WhiteP, 14, true);
                m.Bar(Vector3.zero, Vector3.up * 0.7f, 0.05f, Navy);
                Umbrella(m, 0.0f, 2.6f, 1.7f, new[] { Coral, Teal, Butter, Rose }[n % 4]);
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 2.1f + n;
                    var q = p + V(Math.Cos(a) * 1.25, Math.Sin(a) * 1.25);
                    m.At(U(q, y), Way(Vec2.Normalize(p - q)));
                    Chair(m, new[] { Coral, Teal, Butter }[k]);
                    m.At(U(p + (q - p) * 0.4f, y + 0.76), Quaternion.identity);
                    m.Bar(Vector3.zero, Vector3.up * 0.22f, 0.06f, 0.075f, C3(0.95, 0.62, 0.14), 8);
                    m.Ball(Vector3.up * 0.23f, new Vector3(0.085f, 0.04f, 0.085f), WhiteP, 7, 4);
                    if (k < 2)
                        _seats.Add((q, y - 0.32, Vec2.Normalize(p - q), true));
                }
                n++;
            }
            foreach (var (x, z) in new[] { (-6.0, 6.4), (-2.6, 6.8), (6.6, 6.2), (-11.6, 1.0) })
                _seats.Add((c + V(x, z), Math.Max(0.0, Low(c + V(x, z))), Vec2.Normalize(V(0.2 * x / 6, 1)), false));
        }

        /// <summary>An umbrella of eight gores on a pole (in the mesh's frame).</summary>
        static void Umbrella(PaintMesh m, float x, float h, float r, Color c)
        {
            m.Bar(new Vector3(x, 0, 0), new Vector3(x, h, 0), 0.035f, WhiteP);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f, b = a + Mathf.PI / 4f;
                Vector3 p = new Vector3(x + Mathf.Cos(a) * r, h - 0.5f, Mathf.Sin(a) * r), q = new Vector3(x + Mathf.Cos(b) * r, h - 0.5f, Mathf.Sin(b) * r), t = new Vector3(x, h + 0.08f, 0), n = Vector3.Cross(q - p, t - p).normalized;
                if (n.y < 0f) n = -n;
                var col = k % 2 == 0 ? c : WhiteP;
                m.Quad(p, q, t, t, n, col);
                m.Quad(p, q, t, t, -n, col * 0.75f);
                m.Sheet(p, q, q - Vector3.up * 0.16f, p - Vector3.up * 0.16f, col);
            }
        }

        // ------------------------------------------------------------------ the helter-skelter

        void Skelter()
        {
            var c = BeachTrack.HelterSkelter;
            const float H = 17f, R0 = 3.4f, R1 = 1.9f;
            var m = new PaintMesh();
            m.At(U(c, -0.2), Quaternion.identity);
            const int N = 24;
            for (int k = 0; k < N; k++)
                for (int j = 0; j < 12; j++)
                {
                    float a = k * Mathf.PI * 2f / N, b = (k + 1) * Mathf.PI * 2f / N, f0 = j / 12f, f1 = (j + 1) / 12f;
                    Vector3 D(float q, float f) { float r = Mathf.Lerp(R0, R1, f); return new Vector3(Mathf.Cos(q) * r, f * H, Mathf.Sin(q) * r); }
                    var col = (k + j * 2) / 3 % 2 == 0 ? Coral : Cream;   // (stripes winding up it)
                    if (j == 0) col = Navy;
                    m.Quad(D(a, f0), D(b, f0), D(b, f1), D(a, f1), new Vector3(Mathf.Cos((a + b) * 0.5f), 0.09f, Mathf.Sin((a + b) * 0.5f)), col * (0.9f + 0.1f * Hs(k, j, 271)));
                }
            for (int k = 0; k < 4; k++)
                m.Box(new Vector3(Mathf.Cos(k * 1.7f) * 2.2f, H * (0.3f + 0.16f * k), Mathf.Sin(k * 1.7f) * 2.2f), new Vector3(1f, 1.2f, 1f), C3(1.0, 0.8, 0.45));
            m.Bar(new Vector3(0, H, 0), new Vector3(0, H + 0.3f, 0), 2.7f, 2.7f, WhiteP, N, true);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                m.Bar(new Vector3(Mathf.Cos(a) * 2.5f, H + 0.3f, Mathf.Sin(a) * 2.5f), new Vector3(Mathf.Cos(a) * 2.3f, H + 2.6f, Mathf.Sin(a) * 2.3f), 0.08f, WhiteP);
            }
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8f, b = a + Mathf.PI / 8f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 3.0f, H + 2.5f, Mathf.Sin(a) * 3.0f), q = new Vector3(Mathf.Cos(b) * 3.0f, H + 2.5f, Mathf.Sin(b) * 3.0f), t = new Vector3(0, H + 6.2f, 0), n = Vector3.Cross(q - p, t - p).normalized;
                if (n.y < 0f) n = -n;
                m.Quad(p, q, t, t, n, k % 2 == 0 ? Teal : WhiteP);
                Bulb(U(c, -0.2) + p - Vector3.up * 0.1f, 0.17f, k % 2 == 0 ? Warm : RedB, k % 3);
            }
            m.Bar(new Vector3(0, H + 6f, 0), new Vector3(0, H + 8.4f, 0), 0.06f, Navy);
            m.Sheet(new Vector3(0, H + 8.4f, 0), new Vector3(0, H + 7.4f, 0), new Vector3(1.9f, H + 7.6f, 0.3f), new Vector3(1.9f, H + 8.2f, 0.3f), Coral);
            // the slide, three times round
            Vector3 S(float u) { float a = u * Mathf.PI * 2f * 3.2f, f = 1f - u, r = Mathf.Lerp(R0, R1, f) + 0.75f; return new Vector3(Mathf.Cos(a) * r, f * (H - 0.4f) + 0.5f, Mathf.Sin(a) * r); }
            const int M = 90;
            for (int k = 0; k < M; k++)
            {
                Vector3 a = S((float)k / M), b = S((k + 1f) / M), oa = new Vector3(a.x, 0, a.z).normalized, ob = new Vector3(b.x, 0, b.z).normalized;
                m.Sheet(a - oa * 0.7f, b - ob * 0.7f, b + ob * 0.6f, a + oa * 0.6f, C3(0.86, 0.62, 0.3));
                m.Sheet(a + oa * 0.6f, b + ob * 0.6f, b + ob * 0.66f + Vector3.up * 0.55f, a + oa * 0.66f + Vector3.up * 0.55f, k / 3 % 2 == 0 ? Coral : WhiteP);
                if (k % 2 == 0)
                    Bulb(U(c, -0.2) + a + oa * 0.7f + Vector3.up * 0.66f, 0.12f, Warm, k / 2 % 3);
            }
            m.Commit(Root, "helter-skelter");
        }

        // ------------------------------------------------------------------ the chair-o-plane

        static readonly Vec2 PlaneAt = V(27, 1);

        void ChairOPlane()
        {
            double g = Low(PlaneAt);
            var m = new PaintMesh();
            m.At(U(PlaneAt, g), Quaternion.identity);
            m.Bar(Vector3.zero, Vector3.up * 0.4f, 3.2f, 3.0f, Teal, 16, true);
            m.Bar(Vector3.up * 0.4f, Vector3.up * 8.2f, 0.7f, 0.55f, WhiteP, 12);
            for (int k = 0; k < 6; k++)
                m.Bar(Vector3.up * (1.2f + 1.2f * k), Vector3.up * (1.5f + 1.2f * k), 0.74f, k % 2 == 0 ? Coral : C3(0.95, 0.68, 0.22), 12);
            m.Commit(Root, "chair-o-plane");
            _chairs = Node("chair-o-plane top");
            _chairs.localPosition = U(PlaneAt, g + 8.2);
            var t = new PaintMesh();
            t.At(Matrix4x4.identity);
            const int N = 24;
            for (int k = 0; k < N; k++)
            {
                float a = k * Mathf.PI * 2f / N, b = (k + 1) * Mathf.PI * 2f / N;
                Vector3 D(float q, float r, float y) => new Vector3(Mathf.Cos(q) * r, y, Mathf.Sin(q) * r);
                var col = k % 2 == 0 ? Coral : WhiteP;
                Vector3 p = D(a, 4.8f, 0), q2 = D(b, 4.8f, 0), tip = new Vector3(0, 2.7f, 0), n = Vector3.Cross(q2 - p, tip - p).normalized;
                if (n.y < 0f) n = -n;
                t.Quad(p, q2, tip, tip, n, col);
                t.Quad(p, q2, D(b, 0.5f, -0.6f), D(a, 0.5f, -0.6f), Vector3.down, k % 2 == 0 ? C3(0.5, 0.2, 0.2) : Cream * 0.8f);
                t.Sheet(p, q2, D(b, 4.9f, 0.75f), D(a, 4.9f, 0.75f), k % 2 == 0 ? Teal : C3(0.95, 0.68, 0.22));
            }
            t.Commit(_chairs, "top");
            var bulbs = new PaintMesh();
            bulbs.At(Matrix4x4.identity);
            for (int k = 0; k < 36; k++)
                if (Hs(k, 1, 281) > 0.2f)
                    bulbs.Ball(new Vector3(Mathf.Cos(k * 0.1745f) * 4.95f, k % 2 == 0 ? 0.75f : 0.02f, Mathf.Sin(k * 0.1745f) * 4.95f), Vector3.one * 0.13f, k % 3 == 0 ? RedB : Warm, 5, 3);
            bulbs.Commit(_chairs, "top bulbs", false, _bulbM[3]);
            for (int k = 0; k < 10; k++)
            {
                var arm = Node("swing", _chairs);
                arm.localRotation = Quaternion.Euler(0, k * 36f, 0);
                var s = Node("chair", arm);
                s.localPosition = new Vector3(4.4f, -0.1f, 0);
                var cm = new PaintMesh();
                cm.At(Matrix4x4.identity);
                foreach (float z in new[] { -0.3f, 0.3f })
                    cm.Bar(new Vector3(0, 0, z * 0.6f), new Vector3(0, -4.6f, z), 0.015f, C3(0.25, 0.22, 0.24), 4);
                cm.Box(new Vector3(0, -5.0f, 0), new Vector3(0.5f, 0.06f, 0.6f), k % 2 == 0 ? Coral : Teal, true);
                cm.Box(new Vector3(-0.26f, -4.72f, 0), new Vector3(0.05f, 0.5f, 0.6f), k % 2 == 0 ? Coral : Teal, true);
                cm.Commit(s, "chair");
                _swings.Add(s);
            }
        }

        void SandsFrame(double t)
        {
            if (_chairs == null)
                return;
            _chairs.localRotation = Quaternion.Euler(3f * Mathf.Sin((float)(t % 600.0) * 0.9f), (float)(t * 34.0 % 360.0), 0);
            foreach (var s in _swings)
                s.localRotation = Quaternion.Euler(0, 0, 27f);
        }

        // ------------------------------------------------------------------ huts, chairs, stalls, palms

        void Huts(PaintMesh m)
        {
            Color[] cs = { Coral, Mint, Butter, Sky_, Rose, WhiteP, Lilac, Teal };
            int n = 0;
            void Hut(Vec2 p, Vec2 f)
            {
                if (RoadDist(p) < 13.2 || Out(p) > -2.4)
                    return;
                double y = Low(p) + 0.35;
                var q = Along(f);
                Color c = cs[n % cs.Length];
                Vector3 A(float x, float yy, float z) => U(p, y) + q * new Vector3(x, yy, z);
                for (int k = 0; k < 4; k++)
                    _fab.Box(_oldWood, A(k % 2 == 0 ? -1 : 1, -0.4f, k < 2 ? -1.1f : 1.1f), new Vector3(0.2f, 0.9f, 0.2f), q);
                _fab.Box(Painted(c), A(0, 1.15f, 0), new Vector3(2.5f, 2.3f, 2.8f), q);
                m.At(U(p, y), Way(f));
                foreach (float z in new[] { 1.41f, -1.41f })
                    m.Quad(new Vector3(-1.25f, 2.3f, z), new Vector3(1.25f, 2.3f, z), new Vector3(0, 3.35f, z), new Vector3(0, 3.35f, z), Vector3.forward * Mathf.Sign(z), c);
                foreach (float s in new[] { -1f, 1f })
                    m.Sheet(new Vector3(s * 1.55f, 2.1f, -1.7f), new Vector3(s * 1.55f, 2.1f, 1.8f), new Vector3(0, 3.48f, 1.8f), new Vector3(0, 3.48f, -1.7f), n % 2 == 0 ? WhiteP : C3(0.5, 0.26, 0.22));
                // its doors: some stand open
                bool open = Hs(n, 1, 291) < 0.3f;
                m.Box(new Vector3(0, 1.0f, 1.42f), new Vector3(1.3f, 1.9f, 0.04f), open ? C3(0.14, 0.09, 0.1) : WhiteP);
                if (open)
                    foreach (float s in new[] { -1f, 1f })
                        m.Box(new Vector3(s * 0.95f, 1.0f, 1.7f), new Vector3(0.62f, 1.85f, 0.05f), WhiteP, true);
                else
                    for (int k = 0; k < 3; k++)
                        m.Box(new Vector3(-0.42f + 0.42f * k, 1.0f, 1.45f), new Vector3(0.2f, 1.86f, 0.03f), c);
                m.Box(new Vector3(0, 1.7f, 1.46f), new Vector3(0.3f, 0.3f, 0.03f), C3(0.95, 0.68, 0.22));
                n++;
            }
            for (double s = Ghosts.S1 + 4; s < SHome + 3; s += 3.3)
                Hut(LineAt(s, -14.2 - 0.8 * Math.Sin(s)), Vec2.Normalize(LineAt(s, 0) - LineAt(s, -14)));
            for (int k = 0; k < 13; k++)   // and a row up the sand behind the promenade's rail
                Hut(V(14.2 + 0.5 * (k % 2), -56 + 3.4 * k), V(-1, 0.05));
        }

        void Deckchairs(PaintMesh m)
        {
            int n = 0;
            void Bed(Vec2 p, Vec2 f)
            {
                if (RoadDist(p) < 10.8 || Out(p) > -3.0 || BeachTrack.Bar.Grow(1.5f).HasPoint(p) || Vec2.Distance(p, PlaneAt) < 11 || Vec2.Distance(p, BeachTrack.HelterSkelter) < 6)
                    return;
                double y = Low(p);
                m.At(U(p, y), Way(f));
                Color c = new[] { Coral, Teal, Butter, Navy, Rose }[n % 5];
                // canvas slung low, in stripes, on a wooden frame
                for (int k = 0; k < 5; k++)
                    for (int j = 0; j < 5; j++)
                    {
                        Vector3 G(int i, int q) { float v = q / 5f, z = Mathf.Lerp(0.75f, -0.75f, v), yy = Mathf.Lerp(0.38f, 1.0f, v) - 0.36f * Mathf.Sin(v * Mathf.PI); return new Vector3(-0.32f + 0.128f * i, yy, z); }
                        m.Sheet(G(k, j), G(k + 1, j), G(k + 1, j + 1), G(k, j + 1), k % 2 == 0 ? c : WhiteP);
                    }
                foreach (float x in new[] { -0.36f, 0.36f })
                {
                    m.Bar(new Vector3(x, 0.02f, -0.62f), new Vector3(x, 0.4f, 0.78f), 0.028f, C3(0.66, 0.46, 0.28), 5);
                    m.Bar(new Vector3(x, 0.02f, 0.55f), new Vector3(x, 1.02f, -0.78f), 0.028f, C3(0.66, 0.46, 0.28), 5);
                }
                _beds.Add((p, y, f));
                if (n % 4 == 1)
                {
                    m.At(U(p + new Vec2(-f.Y, f.X) * 1.0f, y), Way(f));
                    Umbrella(m, 0f, 2.3f, 1.4f, new[] { Teal, Coral, Butter }[n % 3]);
                }
                if (n % 3 == 0)
                {   // (a cool box, a bottle in the sand)
                    m.At(U(p - new Vec2(-f.Y, f.X) * 0.75f, y), Way(f));
                    m.Box(new Vector3(0, 0.2f, 0), new Vector3(0.5f, 0.38f, 0.34f), Sky_);
                    m.Box(new Vector3(0, 0.42f, 0), new Vector3(0.52f, 0.07f, 0.36f), WhiteP);
                    m.Bar(new Vector3(0.45f, 0, 0.1f), new Vector3(0.5f, 0.3f, 0.12f), 0.05f, 0.03f, C3(0.2, 0.5, 0.26), 6);
                }
                n++;
            }
            var sun = SunTo;
            for (int k = 0; k < 8; k++)
                Bed(LineAt(Ghosts.S1 + 7 + 7.0 * k, -11.6), Vec2.Normalize(sun + V(0.3 * (Hs(k, 1, 292) - 0.5), 0)));
            for (int k = 0; k < 26; k++)
                Bed(V(11.6 + 9 * Hs(k, 2, 292), -20 + 62 * Hs(k, 3, 292)), Vec2.Normalize(sun + V(0.5 * (Hs(k, 4, 292) - 0.5), 0.3 * (Hs(k, 5, 292) - 0.5))));
        }

        /// <summary>Between the funhouse and the ghost train: the showmen's caravans, stalls shut for the winter, a dodgem or two on blocks.</summary>
        void Stalls(PaintMesh m)
        {
            int n = 0;
            foreach (var (x, z, a) in new[] { (84.0, 19.0, 0.2), (92.5, 15.5, -0.3), (101.5, 14.0, 0.1), (110.0, 12.0, -0.2), (88.0, 31.5, 2.9), (98.0, 32.5, 3.3), (108.0, 31.0, 3.0), (112.5, -30.0, 1.6), (113.0, -52.0, 1.5) })
            {
                var p = V(x, z);
                if (RoadDist(p) < 14 || InFun(p, 2.5))
                    continue;
                double y = Low(p);
                Color c = new[] { Butter, Mint, Coral, Sky_, Rose, Cream, Teal }[n % 7];
                m.At(U(p, y), Quaternion.Euler(0, (float)a * 57.3f, 0));
                if (n % 3 == 1)
                {   // a stall with its shutter down
                    m.Box(new Vector3(0, 1.4f, 0), new Vector3(5f, 2.8f, 3f), c);
                    for (int k = 0; k < 9; k++)
                        m.Box(new Vector3(0, 1.0f + 0.18f * k, 1.53f), new Vector3(4.4f, 0.13f, 0.06f), C3(0.6, 0.6, 0.62));
                    for (int k = 0; k < 10; k++)
                        m.Sheet(new Vector3(-2.6f + 0.52f * k, 3.4f, -1.4f), new Vector3(-2.08f + 0.52f * k, 3.4f, -1.4f), new Vector3(-2.08f + 0.52f * k, 2.7f, 2.4f), new Vector3(-2.6f + 0.52f * k, 2.7f, 2.4f), k % 2 == 0 ? c * 0.8f : WhiteP);
                }
                else
                {   // a caravan
                    m.Bar(new Vector3(-2.3f, 1.7f, 0), new Vector3(2.3f, 1.7f, 0), 1.35f, 1.35f, c, 16, true);
                    m.Disc(new Vector3(-2.3f, 1.7f, 0), Vector3.left, 1.35f, c * 0.9f, 16);
                    m.Bar(new Vector3(-2.32f, 1.55f, 0), new Vector3(2.32f, 1.55f, 0), 1.37f, 1.37f, WhiteP * 0.96f, 16);
                    m.Box(new Vector3(0, 1.75f, 1.3f), new Vector3(1.2f, 0.8f, 0.14f), C3(1.0, 0.82, 0.48));
                    m.Box(new Vector3(1.4f, 1.4f, 1.28f), new Vector3(0.75f, 1.7f, 0.14f), C3(0.5, 0.26, 0.2));
                    foreach (float w in new[] { -1.2f, 1.2f })
                        foreach (float s in new[] { -1f, 1f })
                            m.Bar(new Vector3(w, 0.35f, s * 0.95f), new Vector3(w, 0.35f, s * 1.15f), 0.36f, 0.36f, C3(0.12, 0.1, 0.12), 12, true);
                }
                n++;
            }
            foreach (var (x, z, a, c) in new[] { (96.0, 23.5, 0.7, Coral), (99.0, 25.0, 2.1, Teal), (94.0, 26.0, 4.0, Butter) })
            {
                var p = V(x, z);
                m.At(U(p, Low(p) + 0.25), Quaternion.Euler(0, (float)a * 57.3f, 6));
                m.Ball(new Vector3(0, 0.35f, 0), new Vector3(0.85f, 0.42f, 1.25f), c, 14, 7);
                m.Box(new Vector3(0, 0.62f, -0.25f), new Vector3(0.9f, 0.4f, 0.7f), C3(0.14, 0.1, 0.12));
                m.Bar(new Vector3(0, 0.6f, -1.05f), new Vector3(0, 3.0f, -1.2f), 0.03f, C3(0.7, 0.7, 0.72));
            }
            // strings of bulbs from post to post over them
            Vector3? was = null;
            foreach (var (x, z) in new[] { (78.0, 21.0), (90.0, 23.5), (102.0, 22.5), (113.0, 20.0), (115.0, 34.0) })
            {
                var top = LampPost(V(x, z), V(1, 0), Low(V(x, z)), 5.4f, Navy);
                if (was is Vector3 w)
                    Festoon(w, top, 1.4f, 0.8f, null, 0.12f);
                was = top;
            }
        }

        void Palms(PaintMesh m)
        {
            int n = 0;
            foreach (var (x, z) in new[] { (12.5, 22.0), (15.0, -8.0), (22.0, 34.0), (54.0, 34.5), (54.5, 13.0), (24.0, 14.0), (40.0, 12.0), (72.0, 34.0), (11.8, -64.0), (118.5, -60.0), (117.0, -22.0), (78.0, 62.0), (54.0, 62.5), (110.0, 62.0), (-17.5, -33.5), (-17.5, -6.5), (119.0, 24.0), (70.0, 14.0) })
            {
                var p = V(x, z);
                if (RoadDist(p) < 11.4 || Out(p) > -2.0 || ShortcutDist(p) < 7 || InFun(p, 1.5))
                    continue;
                double y = Low(p);
                float h = 6.5f + 3f * Hs(n, 1, 295);
                var lean = new Vector3(Hs(n, 2, 295) - 0.5f, 0, Hs(n, 3, 295) - 0.5f) * 2.2f;
                m.At(U(p, y - 0.2), Quaternion.identity);
                Vector3 T_(float f) => new Vector3(lean.x * f * f, h * f, lean.z * f * f);
                for (int k = 0; k < 9; k++)
                    m.Bar(T_(k / 9f), T_((k + 1) / 9f) + Vector3.up * 0.04f, Mathf.Lerp(0.3f, 0.17f, k / 9f), Mathf.Lerp(0.24f, 0.15f, k / 9f), k % 2 == 0 ? C3(0.52, 0.38, 0.27) : C3(0.6, 0.45, 0.32), 8);
                var top = T_(1f);
                for (int k = 0; k < 11; k++)
                {
                    float a = k * 0.571f + n, up = k % 2 == 0 ? 0.55f : 0.15f, len = 2.7f + 0.6f * Hs(k, n, 296);
                    var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var side = new Vector3(-o.z, 0, o.x);
                    Vector3 F(float f) => top + o * (len * f) + Vector3.up * (up * 2.2f * f - 2.5f * f * f);
                    for (int j = 0; j < 5; j++)
                    {
                        float f0 = j / 5f, f1 = (j + 1) / 5f, w0 = 0.42f * Mathf.Sin(Mathf.PI * (0.12f + 0.85f * f0)), w1 = 0.42f * Mathf.Sin(Mathf.PI * (0.12f + 0.85f * f1));
                        var col = Color.Lerp(C3(0.2, 0.38, 0.2), C3(0.5, 0.52, 0.2), f0 + 0.2f * (Hs(k, j, 297) - 0.5f));
                        foreach (float s in new[] { -1f, 1f })
                            m.Sheet(F(f0), F(f1), F(f1) + side * (s * w1) - Vector3.up * 0.16f, F(f0) + side * (s * w0) - Vector3.up * 0.16f, col);
                    }
                }
                for (int k = 0; k < 3; k++)
                    m.Ball(top + new Vector3(Mathf.Cos(k * 2.1f) * 0.25f, -0.25f, Mathf.Sin(k * 2.1f) * 0.25f), Vector3.one * 0.19f, C3(0.42, 0.26, 0.16), 7, 5);
                for (int k = 0; k < 14; k++)   // (bulbs wound up the trunk)
                {
                    float f = 0.08f + 0.062f * k;
                    Bulb(U(p, y - 0.2) + T_(f) + new Vector3(Mathf.Cos(k * 1.1f), 0, Mathf.Sin(k * 1.1f)) * 0.3f, 0.08f, k % 2 == 0 ? Amber : GreenB, 3, 0.25f);
                }
                n++;
            }
        }
    }
}
