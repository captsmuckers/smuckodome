using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The old wooden rollercoaster: the road is its low circuit, on trestles you can see the evening through, two tracks set into the boards; over and round it goes
    /// the high one, shut since the inspector came, a train still stuck at the top of it.</summary>
    public sealed partial class BeachView
    {
        void Coaster()
        {
            // the tracks in the boards: the car's on the left, the dead one on the right
            foreach (double mid in new[] { -3.2, 3.2 })
                foreach (double r in new[] { -0.72, 0.72 })
                    Ribbon("rail", _steel, SClimb - 3, SFoot + 2, mid + r - 0.055, mid + r + 0.055, 0.085, 1f, 4f, null, 1.5);
            Trestles();
            Mouths();
            HighTrack();
            Gateway();
        }

        /// <summary>The legs under the road: a frame of posts every 3.6 m, tied across and along, cross-braced; a deep beam along each edge of the deck.</summary>
        void Trestles()
        {
            const double Step = 3.6;
            double[] lats = { -9.2, -4.4, 0.0, 4.4, 9.2 };
            Vector3[]? was = null;
            double wasY = 0;
            for (double s = SClimb + 1; s < SFoot; s += Step)
            {
                double y = Ln.ProfAt(s) - 0.12;
                foreach (double e in new[] { -9.3, 9.3 })
                {   // (the deck's edge)
                    double s1 = Math.Min(SFoot, s + Step);
                    if (ShortcutDist(LineAt((s + s1) * 0.5, e)) > 3.0)
                        _fab.Beam(_timber, U(LineAt(s, e), Ln.ProfAt(s) - 0.24), U(LineAt(s1, e), Ln.ProfAt(s1) - 0.24), 0.16f, 0.5f);
                }
                if (y < 0.7)
                {
                    was = null;
                    continue;
                }
                var top = new Vector3[lats.Length];
                var foot = new Vector3[lats.Length];
                for (int k = 0; k < lats.Length; k++)
                {
                    double out_ = lats[k] * (1.0 + 0.012 * y * (Math.Abs(lats[k]) > 9 ? 1 : 0));
                    top[k] = U(LineAt(s, lats[k]), y);
                    foot[k] = U(LineAt(s, out_), -0.1);
                    _fab.Beam(_timber, foot[k], top[k], 0.26f);
                    _fab.Box(_slabs, foot[k] + Vector3.up * 0.1f, new Vector3(0.7f, 0.4f, 0.7f));
                }
                _fab.Beam(_timber, top[0] - Vector3.up * 0.1f, top[^1] - Vector3.up * 0.1f, 0.24f, 0.4f);
                int levels = Math.Max(1, (int)Math.Round(y / 2.6));
                for (int j = 0; j < levels; j++)
                {
                    float t0 = (float)j / levels, t1 = (float)(j + 1) / levels;
                    Vector3 At(int k, float t) => Vector3.Lerp(foot[k], top[k], t);
                    if (j > 0)
                        _fab.Beam(_timber, At(0, t0), At(4, t0), 0.1f, 0.22f);
                    // across: every other frame, crossed in the outer bays
                    foreach (var (a, b) in new[] { (0, 1), (3, 4) })
                    {
                        _fab.Beam(_timber, At(a, t0), At(b, t1), 0.09f, 0.16f);
                        _fab.Beam(_timber, At(b, t0), At(a, t1), 0.09f, 0.16f);
                    }
                    if ((int)(s / Step) % 2 == 0)
                        _fab.Beam(_timber, At(1, j % 2 == 0 ? t0 : t1), At(3, j % 2 == 0 ? t1 : t0), 0.09f, 0.16f);
                    // along: the outside faces
                    if (was != null)
                        foreach (int k in new[] { 0, 4 })
                        {
                            float h0 = (float)wasY * t0, h1 = (float)wasY * t1;
                            Vector3 Was(float t) => Vector3.Lerp(new Vector3(was![k].x, -0.1f, was[k].z), was[k], t);
                            _fab.Beam(_timber, Was(t1), At(k, t1), 0.1f, 0.2f);
                            _fab.Beam(_timber, (int)(s / Step) % 2 == 0 ? Was(t0) : Was(t1), (int)(s / Step) % 2 == 0 ? At(k, t1) : At(k, t0), 0.08f, 0.15f);
                        }
                }
                was = top;
                wasY = y;
            }
            _fab.Commit(Root, "trestles");
        }

        /// <summary>Where the boards begin and end: the bank under them closed off with planks; a lamp each side.</summary>
        void Mouths()
        {
            foreach (double s in new[] { SClimb + 1.0, SFoot - 1.0 })
                foreach (double lat in new[] { -10.2, 10.2 })
                    if (ShortcutDist(LineAt(s, lat)) > 5)
                        LampPost(LineAt(s, lat), LineWay(s, lat), Math.Max(0.0, Low(LineAt(s, lat))), 5.2f, Coral);
        }

        // ------------------------------------------------------------------ the high track

        /// <summary>The high circuit (x, z, height): over the road twice, well clear of it.</summary>
        static readonly (double X, double Z, double Y)[] High =
        {
            (20, -14, 2.4), (20, -34, 9), (20, -54, 19), (20, -70, 27), (18, -84, 28.5), (12, -100, 22), (4, -113, 9), (16, -122, 11), (32, -122, 22), (48, -116, 23), (59, -104, 12), (60, -88, 8),
            (54, -78, 15), (44, -70, 21.5), (33, -60, 19), (28, -46, 9), (28, -28, 5), (27, -14, 2.4),
        };

        static Vector3 HighAt(float t)
        {
            int n = High.Length, i = Mathf.FloorToInt(t);
            float f = t - i;
            Vector3 G(int k) { var h = High[((k % n) + n) % n]; return P(h.X, h.Y, h.Z); }
            Vector3 a = G(i - 1), b = G(i), c = G(i + 1), d = G(i + 2);
            return 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * (f * f) + (3f * b - a - 3f * c + d) * (f * f * f));
        }

        void HighTrack()
        {
            var pts = new List<Vector3>();
            for (float t = 0f; t < High.Length; t += 0.02f)
                if (pts.Count == 0 || Vector3.Distance(pts[^1], HighAt(t)) > 2.0f)
                    pts.Add(HighAt(t));
            int n = pts.Count;
            Vector3 up = Vector3.up;
            Vector3 Side(int k)
            {
                var d = pts[(k + 1) % n] - pts[(k + n - 1) % n];
                return Vector3.Cross(up, new Vector3(d.x, 0, d.z)).normalized;
            }
            (Vector3 A, Vector3 B, float Y)? was = null;
            for (int k = 0; k < n; k++)
            {
                Vector3 p = pts[k], q = pts[(k + 1) % n], s0 = Side(k), s1 = Side((k + 1) % n);
                foreach (float x in new[] { -0.7f, 0.7f })
                    _fab.Beam(_steel, p + s0 * x + up * 0.2f, q + s1 * x + up * 0.2f, 0.12f, 0.12f);
                foreach (float x in new[] { -0.8f, 0.8f })
                    _fab.Beam(_timber, p + s0 * x, q + s1 * x, 0.24f, 0.34f);
                _fab.Beam(_timber, p - s0 * 1.5f + up * 0.05f, p + s0 * 1.5f + up * 0.05f, 0.18f, 0.12f);
                // a walkway with a handrail one side, bulbs along it
                _fab.Beam(_oldWood, p + s0 * 1.35f + up * 0.1f, q + s1 * 1.35f + up * 0.1f, 0.6f, 0.06f);
                _fab.Beam(_timber, p + s0 * 1.65f, p + s0 * 1.65f + up * 1.15f, 0.09f);
                _fab.Beam(_timber, p + s0 * 1.65f + up * 1.1f, q + s1 * 1.65f + up * 1.1f, 0.07f, 0.12f);
                Bulb(p + s0 * 1.68f + up * 1.35f, 0.17f, Warm, k % 3, 0.3f);
                if (k % 2 == 1)
                    continue;
                // its legs, where they don't stand in the road
                var c = V(p.x, -p.z);
                float g = (float)Low(c);
                if (RoadDist(c) < 12.6 || InFun(c, 2) || c.X < -8)
                {
                    was = null;
                    for (int j = 0; j < 1; j++)   // (a truss over it instead)
                        foreach (float x in new[] { -0.8f, 0.8f })
                        {
                            Vector3 a = pts[(k + n - 1) % n] + Side((k + n - 1) % n) * x, b = p + s0 * x, e = q + s1 * x;
                            _fab.Beam(_timber, a, b - up * 1.6f, 0.12f);
                            _fab.Beam(_timber, b - up * 1.6f, e, 0.12f);
                            _fab.Beam(_timber, b, b - up * 1.6f, 0.12f);
                        }
                    continue;
                }
                float tall = p.y - g, wide = 1.1f + tall * 0.085f;
                Vector3 fa = new Vector3(p.x, g - 0.2f, p.z) - s0 * wide, fb = new Vector3(p.x, g - 0.2f, p.z) + s0 * wide, ta = p - s0 * 1.0f, tb = p + s0 * 1.0f;
                _fab.Beam(_timber, fa, ta, 0.24f);
                _fab.Beam(_timber, fb, tb, 0.24f);
                int levels = Math.Max(1, Mathf.RoundToInt(tall / 3.1f));
                for (int j = 0; j < levels; j++)
                {
                    float t0 = (float)j / levels, t1 = (j + 1f) / levels;
                    Vector3 a0 = Vector3.Lerp(fa, ta, t0), a1 = Vector3.Lerp(fa, ta, t1), b0 = Vector3.Lerp(fb, tb, t0), b1 = Vector3.Lerp(fb, tb, t1);
                    _fab.Beam(_timber, a1, b1, 0.1f, 0.2f);
                    _fab.Beam(_timber, a0, b1, 0.08f, 0.14f);
                    _fab.Beam(_timber, b0, a1, 0.08f, 0.14f);
                    if (was is var (wa, wb, wt) && was != null)
                        foreach (var (w, a, b) in new[] { (wa, fa, ta), (wb, fb, tb) })
                        {
                            Vector3 low = new Vector3(w.x, 0, w.z);
                            // (ties along at the same height, as far up as the lower one goes)
                            float hh = g + tall * t1;
                            if (hh < wt + 0.5f)
                            {
                                float f = Mathf.Clamp01((hh - g) / Mathf.Max(0.1f, wt - g));
                                _fab.Beam(_timber, Vector3.Lerp(new Vector3(w.x, g, w.z), w, f), Vector3.Lerp(a, b, t1), 0.08f, 0.16f);
                            }
                        }
                }
                was = (ta, tb, p.y);
            }
            // the train, where it stopped
            for (int k = 0; k < 3; k++)
            {
                int at = 0;
                for (int i = 0; i < n; i++)
                    if (Vector3.Distance(pts[i], P(19, 28, -79)) < Vector3.Distance(pts[at], P(19, 28, -79)))
                        at = i;
                Vector3 c = pts[(at + 2 * k) % n], d = (pts[(at + 2 * k + 1) % n] - pts[(at + 2 * k + n - 1) % n]).normalized;
                var car = Node("dead car");
                car.localPosition = c + up * 0.3f;
                car.localRotation = Quaternion.LookRotation(d, up) * Quaternion.Euler(0, 0, k == 2 ? 9 : 0);
                CarMesh(k == 1 ? Teal : Coral).Commit(car, "car");
            }
            _fab.Commit(Root, "high track");
        }

        /// <summary>A coaster car, 4 m long and 2.2 wide, its wheels' foot at 0, going along +z.</summary>
        static PaintMesh CarMesh(Color c)
        {
            var m = new PaintMesh();
            m.At(Matrix4x4.identity);
            Color dark = C3(0.16, 0.12, 0.13), gold = C3(0.95, 0.68, 0.22), seat = C3(0.36, 0.1, 0.12);
            // the tub: a loft that swells out at the shoulder and rakes up to a rounded nose
            const int N = 14;
            float[] zs = { -2f, -1.86f, -1.2f, 0f, 1.1f, 1.7f, 1.95f, 2f }, hw = { 0.86f, 1.02f, 1.08f, 1.1f, 1.06f, 0.92f, 0.6f, 0.2f }, hi = { 1.1f, 1.16f, 1.02f, 0.94f, 1.0f, 1.12f, 0.98f, 0.7f };
            Vector3 At(int i, int j)
            {   // (an open U: from one top edge round the bottom to the other)
                float a = Mathf.PI * i / (N - 1), x = -Mathf.Cos(a), y = Mathf.Sin(a);
                float px = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.6f) * hw[j], py = Mathf.Lerp(hi[j], 0.28f, Mathf.Pow(y, 0.7f));
                return new Vector3(px, py, zs[j]);
            }
            m.Skin(N, zs.Length, At, (i, j) => i == 1 || i == N - 3 ? gold : i < 3 || i > N - 5 ? WhiteP : c, j => new Vector3(0, 1.0f, zs[j]), false);
            m.Skin(N, zs.Length, (i, j) => { var p = At(i, j); return new Vector3(p.x * 0.93f, p.y + 0.05f, p.z * 0.95f); }, (i, j) => dark, j => new Vector3(0, -40f, zs[j]), false);
            m.Box(new Vector3(0, 0.42f, 0), new Vector3(1.7f, 0.1f, 3.5f), dark);
            foreach (float z in new[] { -1.1f, 0.35f })
            {
                m.Box(new Vector3(0, 0.66f, z), new Vector3(1.7f, 0.26f, 0.7f), seat);
                m.Box(new Vector3(0, 1.02f, z - 0.38f), new Vector3(1.7f, 0.72f, 0.16f), seat);
                m.Bar(new Vector3(-0.95f, 1.02f, z + 0.52f), new Vector3(0.95f, 1.02f, z + 0.52f), 0.05f, C3(0.8, 0.8, 0.82), 7);
            }
            foreach (float x in new[] { -0.72f, 0.72f })
                foreach (float z in new[] { -1.3f, 1.2f })
                    m.Bar(new Vector3(x - 0.07f, 0.2f, z), new Vector3(x + 0.07f, 0.2f, z), 0.2f, 0.2f, dark, 12, true);
            // a brass sun on its nose round the lamp
            m.Bar(new Vector3(0, 0.82f, 1.86f), new Vector3(0, 0.82f, 2.06f), 0.27f, 0.24f, gold, 14, true);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                m.Bar(new Vector3(Mathf.Cos(a) * 0.26f, 0.82f + Mathf.Sin(a) * 0.26f, 1.94f), new Vector3(Mathf.Cos(a) * 0.44f, 0.82f + Mathf.Sin(a) * 0.4f, 1.86f), 0.045f, 0.01f, gold, 5);
            }
            return m;
        }

        // ------------------------------------------------------------------ the way in

        /// <summary>Over the foot of the climb: two towers, a swooping arch of bulbs, a car going over it in lights; and the man who says how tall you have to be.</summary>
        void Gateway()
        {
            double s = SClimb + 2.5;
            Vec2 c = LineAt(s, 0), d = LineWay(s, 0), r = new Vec2(-d.Y, d.X);
            var red = Painted(Coral);
            Vector3 A(double lat, double y) => U(c + r * (float)lat, y);
            foreach (double side in new[] { -1.0, 1.0 })
            {
                foreach (double x in new[] { 10.3, 12.3 })
                    foreach (float z in new[] { -0.9f, 0.9f })
                        _fab.Beam(_timber, A(side * x, 0) + Way(d) * z, A(side * x, 12.5) + Way(d) * z, 0.24f);
                for (int j = 0; j < 5; j++)
                    foreach (float z in new[] { -0.9f, 0.9f })
                    {
                        _fab.Beam(_timber, A(side * 10.3, j * 2.5) + Way(d) * z, A(side * 12.3, j * 2.5 + 2.5) + Way(d) * z, 0.1f);
                        _fab.Beam(_timber, A(side * 12.3, j * 2.5) + Way(d) * z, A(side * 10.3, j * 2.5 + 2.5) + Way(d) * z, 0.1f);
                        _fab.Beam(_timber, A(side * 10.3, j * 2.5 + 2.5) + Way(d) * z, A(side * 12.3, j * 2.5 + 2.5) + Way(d) * z, 0.14f);
                    }
                _fab.Lathe(red, A(side * 11.3, 12.5), new[] { (2.1f, 0f), (1.9f, 0.4f), (0.9f, 1.7f), (0.25f, 3.0f), (0.1f, 4.4f), (0f, 5f) }, 8);
                for (int k = 0; k < 8; k++)
                    Bulb(A(side * 11.3, 12.6) + new Vector3(Mathf.Cos(k * 0.785f), 0, Mathf.Sin(k * 0.785f)) * 2.1f, 0.16f, Warm, k % 3);
            }
            // the arch: a hill and a dip, like the ride
            Vector3 Arc(float u) => A(-10.3 + 20.6 * u, 9.6 + 2.6 * Mathf.Sin(u * Mathf.PI) + 1.1 * Mathf.Sin(u * Mathf.PI * 3f));
            const int N = 26;
            for (int k = 0; k < N; k++)
            {
                Vector3 a = Arc((float)k / N), b = Arc((k + 1f) / N);
                _fab.Beam(red, a, b, 0.5f, 1.3f);
                _fab.Beam(_goldLine, a + Vector3.up * 0.72f, b + Vector3.up * 0.72f, 0.6f, 0.14f);
                _fab.Beam(_goldLine, a - Vector3.up * 0.72f, b - Vector3.up * 0.72f, 0.6f, 0.14f);
                foreach (float z in new[] { -0.33f, 0.33f })
                {
                    Bulb(a + Vector3.up * 0.72f + Way(d) * z, 0.13f, Warm, k % 3);
                    Bulb(a - Vector3.up * 0.72f + Way(d) * z, 0.13f, RedB, (k + 1) % 3);
                }
            }
            // stars along it
            for (int k = 1; k < 6; k++)
            {
                var p = Arc(k / 6f) - Way(d) * 0.3f;
                for (int q = 0; q < 10; q++)
                {
                    float a = q * Mathf.PI / 5f, rr = q % 2 == 0 ? 0.46f : 0.2f;
                    Bulb(p + Way(r) * (Mathf.Sin(a) * rr) + Vector3.up * (Mathf.Cos(a) * rr), 0.07f, WhiteP, 3, 0.1f);
                }
            }
            _fab.Commit(Root, "gateway");
            // you must be this tall: a sailor cut out of plywood, his hand held out flat, a stripe up the post beside him, a pint at the top of it
            var m = new PaintMesh();
            m.At(A(9.95, 0) - Way(d) * 5f, Way(-d));
            m.Box(new Vector3(0, 1.5f, -0.04f), new Vector3(0.95f, 1.35f, 0.06f), Navy, true);
            m.Box(new Vector3(0, 0.45f, -0.04f), new Vector3(0.8f, 0.9f, 0.05f), WhiteP, true);
            m.Ball(new Vector3(0, 2.55f, 0), new Vector3(0.38f, 0.42f, 0.09f), C3(0.95, 0.66, 0.52), 14, 8);
            m.Box(new Vector3(0, 2.95f, 0), new Vector3(0.7f, 0.2f, 0.1f), WhiteP, true);
            m.Box(new Vector3(0.1f, 2.5f, 0.09f), new Vector3(0.24f, 0.1f, 0.05f), C3(0.86, 0.3, 0.24), true);
            m.Box(new Vector3(-0.75f, 1.85f, 0), new Vector3(0.9f, 0.2f, 0.06f), Navy, true);
            m.Box(new Vector3(-1.25f, 1.85f, 0), new Vector3(0.3f, 0.12f, 0.3f), C3(0.95, 0.66, 0.52), true);
            m.Box(new Vector3(-1.5f, 1.3f, 0), new Vector3(0.12f, 2.6f, 0.12f), WhiteP, true);
            for (int k = 0; k < 8; k++)
                m.Box(new Vector3(-1.5f, 0.3f + 0.3f * k, 0.065f), new Vector3(0.13f, 0.05f, 0.02f), Coral, true);
            m.Bar(new Vector3(-1.5f, 2.6f, 0), new Vector3(-1.5f, 2.95f, 0), 0.13f, 0.17f, C3(0.95, 0.62, 0.14), 10);
            m.Ball(new Vector3(-1.5f, 2.98f, 0), new Vector3(0.19f, 0.08f, 0.19f), WhiteP);
            m.Commit(Root, "this tall");
        }
    }
}
