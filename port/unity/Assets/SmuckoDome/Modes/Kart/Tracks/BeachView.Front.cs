using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The front: a mile of grand hotels nobody has painted since, the square with the bandstand, the lamps and their strings of bulbs, the pictures in
    /// lights across the road (what's left of the Illuminations), the town going up the hill behind. And the rails, all round the course.</summary>
    public sealed partial class BeachView
    {
        const double FrontX = -14.4;
        /// <summary>The square's ends (z): no hotel on the front there.</summary>
        const double Square0 = -36, Square1 = -4;

        void Front()
        {
            // the paving out to the hotels, and the square
            var pave = new RockMesh();
            for (double z = -100; z < 64; z += 8)
                pave.Quad(P(-9.4, 0.02, z), P(-14.8, 0.02, z), P(-14.8, 0.02, z + 8), P(-9.4, 0.02, z + 8), Vector3.up, 4f);
            for (double z = Square0; z < Square1; z += 8)
                for (double x = -40; x < -14.8; x += 8.4)
                    pave.Quad(P(x, 0.02, z), P(x + 8.4, 0.02, z), P(x + 8.4, 0.02, z + 8), P(x, 0.02, z + 8), Vector3.up, 4f);
            pave.Quad(P(-60, 0.0, -110), P(-14.8, 0.0, -110), P(-14.8, 0.0, 66), P(-60, 0.0, 66), Vector3.up, 8f);
            pave.Commit(Root, "front paving", _slabs, false);
            Later(() => Hotel(64, 48.5, 4, Mint, 0, 11));
            Later(() => Hotel(48, 31, 6, Cream, 1, 12));
            Later(() => Hotel(30.5, 17.5, 4, Rose, 2, 13));
            Later(() => Hotel(17, -3.5, 7, WhiteP, 3, 14));
            Later(() => Hotel(-36.5, -52, 5, Butter, 2, 15));
            Later(() => Hotel(-52.5, -69, 6, Sky_, 1, 16));
            Later(() => Hotel(-69.5, -83, 4, Lilac, 0, 17));
            Later(() => Hotel(-83.5, -101, 5, Cream, 3, 18));
            Later(Grand);
            Later(BandstandLook);
            Later(Lamps);
            Later(Illuminations);
            Later(Rails_);
            Later(Town);
            Later(() => _fab.Commit(Root, "front"));
        }

        // ------------------------------------------------------------------ hotels

        /// <summary>A hotel on the front from z0 (south) to z1, its face to the sea: storeys of windows, some of them lit. style 0 plain with a gable, 1 with bays up it
        /// and a mansard, 2 with balconies, 3 white and curved like a liner.</summary>
        void Hotel(double z0, double z1, int floors, Color c, int style, int seed)
        {
            double wide = z0 - z1, mid = (z0 + z1) * 0.5, x = FrontX;
            const float Ground = 4.3f, Storey = 3.25f, Deep = 13f;
            float top = Ground + floors * Storey;
            var wall = Stucco(c);
            var trim = Painted(style == 3 ? Teal : WhiteP);
            var paint = new PaintMesh();
            var win = new RockMesh();
            _fab.Box(wall, P(x - Deep * 0.5, top * 0.5, mid), new Vector3(Deep, top, (float)wide), null, 8f);
            void Pane(double px, double py, double pz, Vector3 face, float w, float h, int k, Vector3 right)
            {
                Vector3 o = P(px, py, pz) + face * 0.06f, r = right * w * 0.5f, u = Vector3.up * h * 0.5f;
                float a = (k + 0.01f) / WinKinds, b = (k + 0.99f) / WinKinds;
                int i = win.Vertex(o - r - u, face, new Vector2(a, 0), 1f);
                win.Vertex(o + r - u, face, new Vector2(b, 0), 1f); win.Vertex(o + r + u, face, new Vector2(b, 1), 1f); win.Vertex(o - r + u, face, new Vector2(a, 1), 1f);
                if (Vector3.Dot(Vector3.Cross(r, u), face) > 0f) { win.Index(i, i + 1, i + 2); win.Index(i, i + 2, i + 3); }
                else { win.Index(i, i + 2, i + 1); win.Index(i, i + 3, i + 2); }
            }
            // (which window: half of them lit, fewer as you go up)
            int Pick(int i, int j)
            {
                float h = Hs(i, j, seed), lit = 0.56f - 0.05f * j;
                return h < lit ? new[] { 0, 3, 5, 0, 6 }[(int)(Hs(i, j, seed + 1) * 4.99f)] : new[] { 1, 4, 2, 7, 1 }[(int)(Hs(i, j, seed + 2) * 4.99f)];
            }
            Vector3 east = Vector3.right, south = Way(V(0, 1)), north = -south;
            int bays = Math.Max(3, (int)Math.Round(wide / 3.3));
            float bw = (float)wide / bays;
            for (int i = 0; i < bays; i++)
            {
                double z = z0 - (i + 0.5) * bw;
                bool bay = style == 1 && i % 3 == 1 || style == 0 && i == bays / 2, balc = style == 2 && i % 2 == 0 || style == 3;
                if (bay)
                {
                    _fab.Box(wall, P(x + 0.55, Ground + (top - Ground) * 0.5 - 0.2, z), new Vector3(1.1f, top - Ground - 0.4f, bw * 0.84f), null, 8f);
                    _fab.Box(trim, P(x + 0.6, Ground - 0.1, z), new Vector3(1.4f, 0.4f, bw * 0.94f));
                    _fab.Lathe(_copper, P(x + 0.4, top - 0.5, z), new[] { (bw * 0.55f, 0f), (bw * 0.5f, 0.5f), (bw * 0.3f, 1.4f), (0.1f, 2.3f), (0f, 3.0f) }, 8);
                }
                for (int j = 0; j < floors; j++)
                {
                    double y = Ground + (j + 0.52) * Storey, px = bay ? x + 1.1 : x;
                    Pane(px, y, z, east, bay ? 1.5f : 1.5f, 2.1f, Pick(i, j), south);
                    if (bay)
                        foreach (var (dz, f) in new[] { (bw * 0.42, north), (-bw * 0.42, south) })
                            Pane(x + 0.6, y, z - dz, f, 0.7f, 2.1f, Pick(i + 40, j), Vector3.right);
                    _fab.Box(trim, P(px + 0.1, y - 1.16, z), new Vector3(0.3f, 0.14f, 1.9f));
                    _fab.Box(trim, P(px + 0.08, y + 1.16, z), new Vector3(0.24f, 0.2f, 1.8f));
                    if (balc && (style == 3 || j > 0))
                    {
                        _fab.Box(trim, P(x + 0.65, y - 1.35, z), new Vector3(1.4f, 0.18f, style == 3 ? bw + 0.02f : bw * 0.9f));
                        float half = style == 3 ? bw * 0.5f : bw * 0.44f;
                        foreach (float ry in style == 3 ? new[] { 0.35f, 0.7f, 1.0f } : new[] { 0.12f, 1.0f })
                            _fab.Beam(style == 3 ? _steel : _wire, P(x + 1.3, y - 1.3 + ry, z - half), P(x + 1.3, y - 1.3 + ry, z + half), 0.06f);
                        if (style == 2)
                            for (int b = 0; b <= 8; b++)
                                _fab.Beam(_wire, P(x + 1.3, y - 1.2, z - half + b * half / 4), P(x + 1.3, y - 0.3, z - half + b * half / 4), 0.035f);
                        if (Hs(i, j, seed + 5) < 0.3f)   // (an awning somebody left down)
                            Awning(paint, P(x + 0.05, y + 1.25, z), 1.9f, 1.1f, 0.6f, j % 2 == 0 ? Coral : Teal);
                        else if (Hs(i, j, seed + 6) < 0.3f)   // (their washing)
                            for (int q = 0; q < 3; q++)
                                paint.At(P(x + 1.36, y - 0.35, z - 0.7 + 0.65 * q), east).Sheet(new Vector3(-0.25f, 0, 0), new Vector3(0.25f, 0, 0), new Vector3(0.22f, -0.6f, 0.03f), new Vector3(-0.24f, -0.65f, 0.05f), new[] { WhiteP, Coral, Sky_, Butter }[(i + j + q) % 4]);
                    }
                }
            }
            // storey bands, the cornice, what's on top
            for (int j = 0; j <= floors; j++)
                _fab.Box(trim, P(x + 0.06, Ground + j * Storey - 0.12, mid), new Vector3(0.36f, 0.22f, (float)wide + 0.1f));
            _fab.Box(trim, P(x - 0.1, top + 0.25, mid), new Vector3(1.4f, 0.5f, (float)wide + 0.3f));
            switch (style)
            {
                case 0:
                {   // a stepped gable with a round window
                    for (int k = 0; k < 4; k++)
                        _fab.Box(wall, P(x - 0.3, top + 0.9 + k * 0.9, mid), new Vector3(0.6f, 0.95f, (float)wide * (0.7f - 0.17f * k)), null, 8f);
                    paint.At(P(x + 0.02, top + 1.9, mid), east).Disc(new Vector3(0, 0, 0.05f), Vector3.forward, 0.75f, C3(0.98, 0.76, 0.4), 16);
                    break;
                }
                case 1:
                    for (int k = 0; k < 3; k++)   // a mansard
                        _fab.Box(_slate, P(x - Deep * 0.5 - 0.3 * k, top + 0.9 + k * 0.95, mid), new Vector3(Deep - 1.2f - 0.9f * k, 0.97f, (float)wide - 0.6f - 0.7f * k));
                    for (int i = 0; i < bays; i += 2)
                    {
                        double z = z0 - (i + 0.5) * bw;
                        _fab.Box(trim, P(x - 0.8, top + 1.6, z), new Vector3(1.4f, 1.9f, 1.5f));
                        Pane(x - 0.1, top + 1.6, z, east, 1.1f, 1.4f, Pick(i, 9), south);
                    }
                    break;
                case 2:
                    foreach (double z in new[] { z0 - 2.2, z1 + 2.2 })
                    {   // a turret at each end
                        _fab.Lathe(wall, P(x - 1.6, top, z), new[] { (2.3f, 0f), (2.3f, 2.6f) }, 12, null, 8f);
                        _fab.Lathe(trim, P(x - 1.6, top + 2.5, z), new[] { (2.6f, 0f), (2.6f, 0.3f), (2.3f, 0.4f) }, 12);
                        _fab.Lathe(_copper, P(x - 1.6, top + 2.8, z), new[] { (2.45f, 0f), (2.2f, 1.0f), (1.2f, 2.3f), (0.35f, 3.4f), (0.1f, 4.6f), (0f, 5.4f) }, 12);
                    }
                    _fab.Box(wall, P(x - 0.3, top + 0.9, mid), new Vector3(0.5f, 1.0f, (float)wide - 8f), null, 8f);
                    break;
                default:
                    // a liner's bridge, and a fin with bulbs up it
                    _fab.Box(wall, P(x - 5, top + 1.8, mid), new Vector3(7.5f, 3.2f, (float)wide * 0.55f), null, 8f);
                    _fab.Box(trim, P(x - 5, top + 3.6, mid), new Vector3(8.6f, 0.35f, (float)wide * 0.62f));
                    for (int k = 0; k < 6; k++)
                        Pane(x - 1.24, top + 2.0, mid + (k - 2.5) * 1.8, east, 1.5f, 1.8f, k % 3 == 1 ? 1 : 3, south);
                    break;
            }
            // the ground floor: doors, a lit front, an awning right along it
            for (int i = 0; i < bays; i++)
            {
                double z = z0 - (i + 0.5) * bw;
                bool door = i == bays / 2;
                Pane(x, door ? 1.75 : 1.95, z, east, door ? 1.9f : bw * 0.76f, door ? 3.1f : 2.5f, door ? 0 : Hs(i, 7, seed) < 0.66f ? new[] { 0, 3, 5 }[i % 3] : 2, south);
                _fab.Box(trim, P(x + 0.15, 2.0, z - bw * 0.5), new Vector3(0.5f, 3.9f, 0.45f));
                if (door)
                    for (int k = 0; k < 3; k++)
                        _fab.Box(_slabs, P(x + 0.5 + 0.3 * k, 0.32 - 0.12 * k, z), new Vector3(0.9f, 0.26f, 3.0f - 0.2f * k));
                else
                    Awning(paint, P(x + 0.1, 3.7, z), bw * 0.94f, 1.9f, 0.9f, new[] { Coral, Teal, Butter, Navy }[seed % 4]);
            }
            _fab.Box(trim, P(x + 0.15, 2.0, z1), new Vector3(0.5f, 3.9f, 0.45f));
            // a fin sign down one end: a slab of colour, a star on its head, bulbs running up its edge
            double fz = seed % 2 == 0 ? z0 - 1.0 : z1 + 1.0;
            float fh = Mathf.Min(11f, floors * Storey * 0.72f), fy = Ground + 1.4f;
            var fc = Painted(new[] { Coral, Navy, Teal, Rose * 0.8f }[seed % 4]);
            _fab.Box(fc, P(x + 1.5, fy + fh * 0.5, fz), new Vector3(1.9f, fh, 0.42f));
            _fab.Box(_goldLine, P(x + 1.5, fy + fh + 0.1, fz), new Vector3(2.2f, 0.22f, 0.6f));
            for (float y = 0.3f; y < fh; y += 0.5f)
                Bulb(P(x + 2.52, fy + y, fz), 0.12f, Warm, (int)(y * 2) % 3, 0.24f);
            foreach (double s in new[] { -0.26, 0.26 })
            {
                for (int k = 0; k < 10; k++)
                {
                    float a = k * Mathf.PI / 5f, r = k % 2 == 0 ? 0.95f : 0.42f;
                    Bulb(P(x + 1.5, fy + fh + 1.3, fz + s * 0.3) + new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0), 0.13f, k % 2 == 0 ? RedB : Warm, 3, 0.1f);
                }
                Drawing(new[] { "moonbed", "martini", "anchor", "key" }[seed % 4], P(x + 1.5, fy + fh * 0.55, fz + s), Way(V(0, s > 0 ? 1 : -1)), 1.7f, 0.17f, 0.055f, 0.1f);
            }
            paint.Commit(Root, "awnings");
            win.Commit(Root, "windows", _windows, false);
        }

        /// <summary>A striped canvas awning on a wall at `at` (Unity), w wide, out from the wall, dropping by drop.</summary>
        void Awning(PaintMesh m, Vector3 at, float w, float o, float drop, Color c, Vector3? face = null)
        {
            m.At(at, face ?? Vector3.right);
            int n = Mathf.Max(4, Mathf.RoundToInt(w / 0.42f));
            for (int k = 0; k < n; k++)
            {
                float a = -w * 0.5f + w * k / n, b = a + w / n;
                var q = k % 2 == 0 ? c : WhiteP;
                m.Sheet(new Vector3(a, 0, 0), new Vector3(b, 0, 0), new Vector3(b, -drop, o), new Vector3(a, -drop, o), q);
                m.Sheet(new Vector3(a, -drop, o), new Vector3(b, -drop, o), new Vector3(b, -drop - 0.28f, o + 0.02f), new Vector3(a, -drop - 0.28f, o + 0.02f), q);
            }
        }

        /// <summary>The Grand, set back behind the square: seven storeys, two domes and a flag, and a third of it boarded up.</summary>
        void Grand()
        {
            double x = -36, z0 = 4, z1 = -44, mid = -20;
            var wall = Stucco(new Color(0.97f, 0.8f, 0.68f));
            var trim = Painted(WhiteP);
            var win = new RockMesh();
            const float Storey = 3.7f;
            float top = 5.5f + 6 * Storey;
            _fab.Box(wall, P(x - 9, top * 0.5, mid), new Vector3(18, top, 48), null, 8f);
            foreach (var (zc, w, h) in new[] { (mid, 15f, top + 3.5f), (z0 - 5, 10f, top + 2f), (z1 + 5, 10f, top + 2f) })
            {
                _fab.Box(wall, P(x + 0.7, h * 0.5, zc), new Vector3(2.4f, h, w), null, 8f);
                _fab.Box(trim, P(x + 0.9, h + 0.3, zc), new Vector3(3.4f, 0.6f, w + 1f));
            }
            Vector3 face = Vector3.right, right = Way(V(0, 1));
            for (int j = 0; j < 7; j++)
                for (int i = 0; i < 14; i++)
                {
                    double z = z0 - 1.7 - i * 3.43, y = j == 0 ? 2.6 : 5.5 + (j - 0.45) * Storey;
                    bool wing = Math.Abs(z - mid) < 7.5 || z > z0 - 10 || z < z1 + 10;
                    float h = Hs(i, j, 9741);
                    int k = h < 0.5f - 0.04f * j ? new[] { 0, 3, 5, 6 }[(int)(Hs(i, j, 9742) * 3.99f)] : new[] { 1, 2, 4, 7 }[(int)(Hs(i, j, 9743) * 3.99f)];
                    float ww = 0.85f, hh = j == 0 ? 1.7f : 1.25f;
                    Vector3 o = P(x + (wing ? 1.96 : 0.06), y, z);
                    int q = win.Vertex(o - right * ww - Vector3.up * hh, face, new Vector2((k + 0.01f) / WinKinds, 0), 1f);
                    win.Vertex(o + right * ww - Vector3.up * hh, face, new Vector2((k + 0.99f) / WinKinds, 0), 1f);
                    win.Vertex(o + right * ww + Vector3.up * hh, face, new Vector2((k + 0.99f) / WinKinds, 1), 1f);
                    win.Vertex(o - right * ww + Vector3.up * hh, face, new Vector2((k + 0.01f) / WinKinds, 1), 1f);
                    win.Index(q, q + 1, q + 2);
                    win.Index(q, q + 2, q + 3);
                    _fab.Box(trim, o + new Vector3(0.1f, -hh - 0.1f, 0), new Vector3(0.4f, 0.16f, 2.1f));
                }
            for (int j = 1; j < 8; j++)
                _fab.Box(trim, P(x + 0.1, 5.5 + (j - 1) * Storey - 0.2, mid), new Vector3(0.5f, 0.28f, 48.2f));
            foreach (var (z, r, y) in new[] { (mid, 5.2f, top + 3.8f), (z0 - 5, 3.8f, top + 2.3f), (z1 + 5, 3.8f, top + 2.3f) })
            {
                _fab.Lathe(trim, P(x - 2.5, y, z), new[] { (r, 0f), (r, 1.6f), (r * 1.08f, 1.8f) }, 16);
                _fab.Lathe(_copper, P(x - 2.5, y + 1.8, z), new[] { (r, 0f), (r * 0.96f, r * 0.45f), (r * 0.72f, r * 0.9f), (r * 0.3f, r * 1.2f), (0.3f, r * 1.35f), (0.22f, r * 1.7f), (0f, r * 2.1f) }, 16);
                for (int k = 0; k < 12; k++)
                    Bulb(P(x - 2.5, y + 1.9, z) + new Vector3(Mathf.Cos(k * 0.5236f), 0, Mathf.Sin(k * 0.5236f)) * (r * 1.06f), 0.2f, Warm, 3, 0.3f);
            }
            win.Commit(Root, "grand windows", _windows, false);
            // its sign: a crown in bulbs, a third of them gone
            Drawing("crown", P(x + 2.1, top + 1.2, mid), face, 5.5f, 0.42f, 0.13f, 0.34f);
        }

        // ------------------------------------------------------------------ the bandstand

        void BandstandLook()
        {
            var c = BeachTrack.Bandstand;
            Vector3 O(double a, double r, double y) => U(c + V(Math.Cos(a) * r, Math.Sin(a) * r), y);
            _fab.Lathe(_slabs, U(c, 0), new[] { (5.7f, 0f), (5.7f, 0.35f), (5.2f, 0.35f), (5.2f, 1.1f), (0f, 1.12f) }, 8);
            _fab.Lathe(_oldWood, U(c, 1.12), new[] { (5.0f, 0f), (0f, 0.03f) }, 8);
            var iron = Painted(Teal);
            for (int k = 0; k < 8; k++)
            {
                double a = (k + 0.5) * Math.PI / 4;
                _fab.Tube(iron, O(a, 4.75, 1.1), O(a, 4.75, 5.4), 0.1f, 8);
                _fab.Lathe(_brass, O(a, 4.75, 4.9), new[] { (0.1f, 0f), (0.24f, 0.2f), (0.24f, 0.32f), (0.1f, 0.4f) }, 8);
                double b = a + Math.PI / 4;
                _fab.Beam(iron, O(a, 4.75, 5.3), O(b, 4.75, 5.3), 0.18f, 0.4f);
                if (k != 7)   // (the way up the steps is to the road)
                {
                    foreach (double y in new[] { 1.35, 2.05 })
                        _fab.Beam(iron, O(a, 4.75, y), O(b, 4.75, y), 0.06f);
                    for (int q = 1; q < 8; q++)
                    {
                        Vector3 p0 = Vector3.Lerp(O(a, 4.75, 1.35), O(b, 4.75, 1.35), q / 8f);
                        _fab.Beam(iron, p0, p0 + Vector3.up * 0.7f, 0.035f);
                    }
                }
                for (int q = 0; q < 7; q++)
                    Bulb(Vector3.Lerp(O(a, 5.3, 5.55), O(b, 5.3, 5.55), q / 7f), 0.12f, q % 2 == 0 ? Warm : RedB, (k * 7 + q) % 3, 0.12f);
            }
            _fab.Lathe(Painted(WhiteP), U(c, 5.4), new[] { (4.6f, 0f), (5.35f, 0.1f), (5.35f, 0.3f), (4.9f, 0.4f) }, 8);
            _fab.Lathe(_copper, U(c, 5.75), new[] { (5.1f, 0f), (4.3f, 0.5f), (3.3f, 1.3f), (2.6f, 2.3f), (1.7f, 3.1f), (0.7f, 3.5f), (0.35f, 4.1f), (0.5f, 4.5f), (0f, 5.4f) }, 8);
            _fab.Lathe(Painted(Rose), U(c, 5.35), new[] { (4.6f, 0f), (0f, 1.6f) }, 8, null, 4f, true);
            Lit(U(c, 4.4), new Color(1f, 0.74f, 0.4f), 13, 34);
            // rows of folding chairs in front, for the three who came
            var m = new PaintMesh();
            for (int k = 0; k < 14; k++)
            {
                var p = c + V(6.6 + 0.0 * k, 0) + V(0.95 * (k / 7), -5.4 + 1.8 * (k % 7) + 0.3 * Hs(k, 1, 9745));
                if (p.X > -10.4f)
                    continue;
                m.At(U(p, 0), Way(V(-1, 0.2 * (Hs(k, 2, 9745) - 0.5))));
                Chair(m, k % 3 == 0 ? Coral : Teal);
            }
            m.Commit(Root, "chairs");
        }

        static void Chair(PaintMesh m, Color c)
        {
            m.Box(new Vector3(0, 0.46f, 0), new Vector3(0.46f, 0.05f, 0.44f), c, true);
            m.Box(new Vector3(0, 0.82f, -0.24f), new Vector3(0.46f, 0.3f, 0.05f), c, true);
            foreach (float x in new[] { -0.21f, 0.21f })
            {
                m.Bar(new Vector3(x, 0, -0.26f), new Vector3(x, 0.95f, -0.22f), 0.02f, C3(0.3, 0.26, 0.24), 5);
                m.Bar(new Vector3(x, 0, 0.24f), new Vector3(x, 0.46f, 0.18f), 0.02f, C3(0.3, 0.26, 0.24), 5);
            }
        }

        // ------------------------------------------------------------------ lamps and lights

        readonly List<Vector3> _lampTops = new List<Vector3>();

        /// <summary>An iron lamp post with two globes, 6 m tall; its head.</summary>
        Vector3 LampPost(Vec2 p, Vec2 along, double y = 0.0, float tall = 5.6f, Color? paint = null)
        {
            var foot = U(p, y);
            var iron = Painted(paint ?? Teal);
            _fab.Lathe(iron, foot, new[] { (0.42f, 0f), (0.42f, 0.25f), (0.26f, 0.45f), (0.2f, 1.1f), (0.11f, 1.3f), (0.09f, tall) }, 8);
            _fab.Lathe(_brass, foot + Vector3.up * (tall * 0.55f), new[] { (0.1f, 0f), (0.17f, 0.1f), (0.1f, 0.2f) }, 8);
            var a = Way(along);
            _fab.Beam(iron, foot + a * 0.85f + Vector3.up * (tall - 0.35f), foot - a * 0.85f + Vector3.up * (tall - 0.35f), 0.08f, 0.12f);
            foreach (float s in new[] { -1f, 1f })
                Bulb(foot + a * (0.85f * s) + Vector3.up * (tall + 0.02f), 0.27f, Warm, 3, 0.18f);
            _fab.Lathe(_brass, foot + Vector3.up * tall, new[] { (0.09f, 0f), (0.14f, 0.12f), (0.05f, 0.3f), (0f, 0.6f) }, 8);
            return foot + Vector3.up * (tall + 0.1f);
        }

        void Lamps()
        {
            foreach (double lat in new[] { -10.4, 10.4 })
            {
                Vector3? was = null;
                for (double s = SHome + 5; s < T.LapLen + SClimb - 1; s += 15.5)
                {
                    var p = LineAt(s, lat);
                    if (Math.Abs(p.Y) < 3.0f && lat > 0) p.Y = 3.4f;   // (not in the gate)
                    var top = LampPost(p, V(0, 1));
                    if (was is Vector3 w)
                        Festoon(w, top, 1.3f, 0.8f, null, 0.11f);
                    was = top;
                }
            }
            // benches, bins, a telescope that takes sixpences
            var m = new PaintMesh();
            for (int k = 0; k < 9; k++)
            {
                double z = 52 - 14 * k;
                if (Math.Abs(z) < 4)
                    continue;
                m.At(P(-11.3, 0, z), Vector3.right);
                foreach (float y in new[] { 0.45f, 0.8f, 1.0f })
                    m.Box(new Vector3(0, y, y > 0.5f ? -0.26f : 0f), new Vector3(1.9f, y > 0.5f ? 0.13f : 0.06f, y > 0.5f ? 0.05f : 0.5f), C3(0.6, 0.3, 0.2), true);
                foreach (float x in new[] { -0.8f, 0.8f })
                    m.Box(new Vector3(x, 0.4f, -0.05f), new Vector3(0.07f, 0.8f, 0.5f), Navy);
            }
            for (int k = 0; k < 4; k++)
            {
                m.At(P(10.6, 0, 40 - 24 * k), Way(V(0.9, 0.5)));
                m.Bar(Vector3.zero, new Vector3(0, 1.2f, 0), 0.11f, 0.08f, Navy, 8);
                m.Bar(new Vector3(0, 1.32f, -0.4f), new Vector3(0, 1.45f, 0.45f), 0.12f, 0.17f, C3(0.72, 0.5, 0.24), 10, true);
            }
            m.Commit(Root, "benches");
        }

        // ------------------------------------------------------------------ pictures in lights

        /// <summary>Drawings for bulbs: SVG paths in a 100 x 100 box, y down, each with a colour (r red, w warm, b blue, g green, p pink, a amber); a digit after it: it takes turns.</summary>
        static readonly Dictionary<string, string[]> Drawings = new Dictionary<string, string[]>
        {
            ["sunshades"] = new[] { "a M50,16 C70,16 84,31 84,50 C84,69 70,84 50,84 C30,84 16,69 16,50 C16,31 30,16 50,16", "w0 M50,12 L50,0 M77,23 L86,14 M88,50 L100,50 M77,77 L86,86 M50,88 L50,100 M23,77 L14,86 M12,50 L0,50 M23,23 L14,14",
                "b M22,42 L48,42 L46,56 C42,62 28,62 25,56 Z M78,42 L52,42 L54,56 C58,62 72,62 75,56 Z", "r M34,70 C42,77 58,77 66,70" },
            ["martini"] = new[] { "b M10,14 L90,14 L50,56 Z", "b M50,56 L50,92", "b M26,95 C40,90 60,90 74,95", "g M58,36 C52,34 52,24 60,23 C68,24 68,35 58,36", "a M64,29 L92,2", "p0 M24,24 L30,20 M40,26 L46,20" },
            ["lobster"] = new[] { "r M50,30 C60,30 64,40 63,52 C62,64 58,72 50,74 C42,72 38,64 37,52 C36,40 40,30 50,30", "r M42,76 L58,76 M43,83 L57,83 M38,94 L50,88 L62,94 M50,88 L50,97", "r M38,42 L22,36 L16,22 M62,42 L78,36 L84,22", "r1 M16,22 C4,18 4,4 16,2 C14,10 18,12 22,8 C26,14 24,22 16,22",
                "r2 M84,22 C96,18 96,4 84,2 C86,10 82,12 78,8 C74,14 76,22 84,22", "a M36,54 L22,58 M37,62 L24,70 M64,54 L78,58 M63,62 L76,70", "w M45,30 L38,12 M55,30 L62,12" },
            ["gull"] = new[] { "w M2,40 C16,20 34,24 46,44 C56,22 76,16 98,28 C82,30 70,42 62,56 C54,68 40,68 30,58 C36,54 40,50 46,44", "a M62,56 L74,60 L64,62", "w M30,58 L16,66 L32,66", "a0 M76,58 L94,66 M78,62 L92,72" },
            ["anchor"] = new[] { "b M50,14 C58,14 58,2 50,2 C42,2 42,14 50,14", "b M50,14 L50,92", "b M30,26 L70,26", "b M14,62 C16,82 32,92 50,92 C68,92 84,82 86,62", "b M6,70 L14,60 L24,70 M76,70 L86,60 L94,70", "w0 M62,20 C74,34 38,44 50,56 C62,66 40,74 44,84" },
            ["lips"] = new[] { "r M4,46 C20,28 36,16 50,28 C64,16 80,28 96,46 C80,74 66,84 50,84 C34,84 20,74 4,46", "r1 M4,46 C28,50 40,44 50,48 C60,44 72,50 96,46", "w M22,49 C38,60 62,60 78,49", "a2 M70,54 L98,70 M71,59 L95,75" },
            ["fishtop"] = new[] { "b M6,56 C22,34 54,32 74,54 L94,36 C88,50 88,62 94,76 L74,58 C54,82 22,78 6,56", "w M24,52 C20,51 21,45 25,45 C30,46 29,53 24,52", "a M22,36 L48,31 M27,35 L24,14 L42,11 L45,32", "g0 M42,46 C48,54 48,62 42,68 M54,45 C61,54 61,62 54,70" },
            ["moonbed"] = new[] { "a M62,6 C36,8 24,34 40,54 C52,68 72,66 82,54 C62,56 50,36 62,6", "b M10,76 L10,96 M10,86 L90,86 M90,80 L90,96", "w M14,82 C18,74 30,74 34,82", "w0 M80,14 L84,22 M88,14 L80,22" },
            ["key"] = new[] { "a M50,4 C68,4 72,30 50,34 C28,30 32,4 50,4", "a M50,34 L50,92 M50,78 L68,78 M50,90 L64,90" },
            ["crown"] = new[] { "a M10,84 L4,30 L28,56 L50,14 L72,56 L96,30 L90,84 Z", "r M12,94 L88,94", "r0 M4,26 L4,22 M50,8 L50,4 M96,26 L96,22" },
            ["legs"] = new[] { "p M44,2 C42,22 40,34 34,50 C30,64 28,76 26,88 L38,88 C42,74 48,62 52,48 C56,34 60,20 62,2", "r M26,88 C18,90 12,94 6,98 L30,98 L36,92 L38,98 L40,88 Z",
                "p1 M62,2 C66,16 74,28 82,38 L92,24", "p2 M62,2 C70,8 82,10 94,8 L98,-6", "r1 M92,24 L100,18 L98,32 Z", "r2 M98,-6 L104,-12 L92,-14 Z", "w M43,14 L62,14 M42,20 L60,20" },
            ["dice"] = new[] { "w M6,34 L46,24 L58,62 L18,74 Z", "r M22,38 L23,39 M40,34 L41,35 M31,49 L32,50 M27,64 L28,65 M46,58 L47,59", "a M58,30 L92,20 L104,54 L70,66 Z", "r M71,34 L72,35 M91,50 L92,51 M81,42 L82,43", "w0 M52,12 L56,2 M66,12 L72,4 M10,84 L4,92 M30,86 L28,96" },
            ["cone"] = new[] { "a M34,48 L50,98 L66,48 M40,64 L62,58 M44,78 L58,72", "p M30,48 C22,30 36,20 44,24 C44,8 66,8 64,24 C76,22 80,40 70,48 Z", "r M54,6 L55,7" },
            ["car"] = new[] { "r M4,60 C4,44 12,40 22,42 L30,56 L48,56 L50,38 L60,38 L64,56 L82,56 C94,58 98,66 96,76 L6,76 Z", "w M20,86 C12,86 12,74 20,74 C28,74 28,86 20,86 M78,86 C70,86 70,74 78,74 C86,74 86,86 78,86", "a M0,94 L100,94", "a M100,58 L112,54 M100,66 L114,66 M100,74 L112,78" },
            ["fist"] = new[] { "r M28,30 C36,14 58,8 76,14 C96,20 102,40 96,56 C90,70 74,74 58,72 L30,72 Z", "r M40,32 C52,22 68,28 66,40 C64,50 50,48 40,46", "w M22,26 L22,78 L8,78 L8,26 Z", "a0 M106,26 L116,20 M110,42 L122,42 M106,58 L116,64" },
            ["fin"] = new[] { "b M14,72 C30,50 44,22 66,4 C62,30 70,54 86,72", "w M0,82 C10,74 20,74 28,82 C36,90 46,90 54,82 C62,74 72,74 80,82 C88,90 96,88 102,82", "r M40,92 L46,99 L52,92 L58,99 L64,92" },
            ["wheel"] = new[] { "r M50,6 C76,6 94,24 94,50 C94,76 76,94 50,94 C24,94 6,76 6,50 C6,24 24,6 50,6", "w M50,8 L50,92 M8,50 L92,50 M20,20 L80,80 M80,20 L20,80", "a M100,96 L116,96 M102,86 L114,82" },
            ["ghostie"] = new[] { "g M22,92 L22,42 C22,8 78,8 78,42 L78,92 L68,80 L58,92 L50,80 L42,92 L32,80 Z", "g M38,40 C34,40 34,50 38,50 C42,50 42,40 38,40 M62,40 C58,40 58,50 62,50 C66,50 66,40 62,40", "p M42,64 C46,58 54,58 58,64 C56,74 44,74 42,64" },
            ["pint"] = new[] { "a M22,22 L30,94 L70,94 L78,22", "w M18,22 C16,10 30,6 36,12 C42,2 58,2 62,12 C72,6 84,12 82,22 Z", "a M79,36 C98,32 98,68 74,68", "w0 M40,40 L42,44 M54,54 L56,58 M46,70 L48,74 M60,36 L62,40" },
        };

        /// <summary>A drawing in bulbs, h high, centred at `at` facing `face` (read the right way round from there; from behind it's the picture turned over).</summary>
        void Drawing(string name, Vector3 at, Vector3 face, float h, float gap, float r, float dead = 0.14f)
        {
            var right = Vector3.Cross(face, Vector3.up).normalized;   // (the viewer's own right)
            foreach (var line in Drawings[name])
            {
                int sp = line.IndexOf(' ');
                Color c = line[0] switch { 'r' => RedB, 'b' => BlueB, 'g' => GreenB, 'p' => PinkB, 'a' => Amber, _ => Warm };
                int kind = sp > 1 ? line[1] - '0' : 3;
                foreach (var pl in NeonTubes.Flatten(line.Substring(sp + 1)))
                {
                    float left = 0f;
                    for (int i = 0; i + 1 < pl.Count; i++)
                    {
                        Vector2 a = pl[i] * (h / 100f), b = pl[i + 1] * (h / 100f);
                        float len = Vector2.Distance(a, b);
                        for (float s = left; s < len; s += gap)
                        {
                            var q = Vector2.Lerp(a, b, s / Mathf.Max(1e-4f, len));
                            Bulb(at + right * (q.x - h * 0.5f) + Vector3.up * (h * 0.5f - q.y), r, c, kind, dead);
                        }
                        left = Mathf.Repeat(left - len, gap);
                    }
                }
            }
        }

        /// <summary>The Illuminations: a mast each side of the road, wires between them, a picture in lights over it.</summary>
        void Illumination(double s, string name, float h = 6.4f, float low = 7.4f, double lat = 10.6, double y = 0.0)
        {
            Vec2 a = LineAt(s, -lat), b = LineAt(s, lat), d = LineWay(s, 0);
            var iron = Painted(Navy);
            float top = low + h + 0.9f;
            foreach (var p in new[] { a, b })
            {
                _fab.Tube(iron, U(p, y - 0.2), U(p, y + top + 0.4), 0.17f, 8);
                _fab.Lathe(iron, U(p, y), new[] { (0.6f, 0f), (0.6f, 0.3f), (0.3f, 0.9f), (0.17f, 1.1f) }, 8);
                _fab.Lathe(_brass, U(p, y + top + 0.4), new[] { (0.17f, 0f), (0.34f, 0.3f), (0.1f, 0.6f), (0f, 1.2f) }, 8);
            }
            foreach (float yy in new[] { low - 0.35f, top - 0.2f })
                _fab.Beam(_wire, U(a, y + yy), U(b, y + yy), 0.05f);
            Festoon(U(a, y + top), U(b, y + top), -0.9f, 0.75f, k => k % 2 == 0 ? Warm : RedB, 0.13f, 0);
            Drawing(name, U((a + b) * 0.5f, y + low + h * 0.5), Way(-d), h, 0.3f, 0.12f);
            // (what holds the bulbs up: a frame of thin rods, and stays to the masts)
            Vec2 r = Vec2.Normalize(b - a);
            foreach (float x in new[] { -0.52f, 0.52f })
                _fab.Beam(_wire, U((a + b) * 0.5f + r * (x * h), y + low - 0.35), U((a + b) * 0.5f + r * (x * h), y + top - 0.2), 0.05f);
        }

        void Illuminations()
        {
            Illumination(Sm(29, 0.42), "martini");
            Illumination(Sm(0, 0.62), "sunshades");
            Illumination(Sm(0, 0.98) + 14, "lobster");
        }

        // ------------------------------------------------------------------ the rails

        void Rails_()
        {
            var iron = Painted(Teal);
            var pale = Painted(WhiteP);
            var red = Painted(Coral);
            var cloth = new PaintMesh();
            int n = 0;
            foreach (var r in _rails)
            {
                n++;
                Vector3 a = U(r.A, r.Y0), b = U(r.B, r.Y1), up = Vector3.up, d = (b - a).normalized, o = Vector3.Cross(up, d).normalized;
                switch (r.K)
                {
                    case Kind.Prom:
                        _fab.Lathe(iron, a, new[] { (0.2f, 0f), (0.2f, 0.2f), (0.09f, 0.35f), (0.09f, 1.05f), (0.16f, 1.12f), (0f, 1.35f) }, 8);
                        _fab.Beam(iron, a + up * 1.08f, b + up * 1.08f, 0.1f, 0.09f);
                        _fab.Beam(iron, a + up * 0.22f, b + up * 0.22f, 0.07f);
                        for (int k = 0; k < 3; k++)
                        {   // (crossed bars, a boss where they meet)
                            Vector3 p = Vector3.Lerp(a, b, k / 3f), q = Vector3.Lerp(a, b, (k + 1) / 3f);
                            _fab.Beam(iron, p + up * 0.24f, q + up * 1.05f, 0.04f);
                            _fab.Beam(iron, q + up * 0.24f, p + up * 1.05f, 0.04f);
                        }
                        break;
                    case Kind.Coaster:
                        bool post = (b - a).sqrMagnitude > 1.5f || n % 4 == 0;   // (the short pieces by the staff's ramp share theirs)
                        if (post)
                            _fab.Beam(_timber, a - up * 0.2f, a + up * 1.5f, 0.2f);
                        _fab.Beam(_timber, a + up * 1.45f, b + up * 1.45f, 0.26f, 0.12f);
                        _fab.Beam(_timber, a + up * 0.95f, b + up * 0.95f, 0.07f, 0.2f);
                        _fab.Beam(_timber, a + up * 0.45f, b + up * 0.45f, 0.07f, 0.2f);
                        if (!post)
                            break;
                        _fab.Beam(_timber, a + up * 1.2f, a + o * (0.9f * r.Side) - up * 0.25f, 0.1f);
                        Bulb(a + up * 1.68f, 0.14f, n % 2 == 0 ? Warm : RedB, n % 3);
                        Bulb((a + b) * 0.5f + up * 1.62f, 0.11f, Warm, (n + 1) % 3);
                        break;
                    case Kind.Fair:
                        _fab.Beam(pale, a, a + up * 1.25f, 0.2f);
                        for (int k = 0; k < 4; k++)
                            _fab.Beam(k % 2 == 0 ? red : pale, Vector3.Lerp(a, b, k / 4f) + up * 0.75f, Vector3.Lerp(a, b, (k + 1) / 4f) + up * 0.75f, 0.09f, 0.62f);
                        _fab.Beam(_goldLine, a + up * 1.1f, b + up * 1.1f, 0.14f, 0.07f);
                        Bulb(a + up * 1.42f, 0.15f, Party[n % Party.Length], 3);
                        break;
                    case Kind.Pier:
                    {
                        if (r.Broken)
                        {   // (it's been through here before: planks nailed over the gap, the iron bent out over the sea)
                            _fab.Beam(_oldWood, a + up * 0.5f, b + up * 0.85f, 0.06f, 0.24f);
                            _fab.Beam(_yellowLine, a + up * 1.0f, b + up * 0.6f, 0.06f, 0.2f);
                            _fab.Beam(pale, a, a + up * 0.9f + o * (0.7f * r.Side), 0.1f);
                            _fab.Beam(pale, a + up * 0.9f + o * (0.7f * r.Side), a + d * 1.1f + o * (1.7f * r.Side) - up * 0.5f, 0.07f);
                            break;
                        }
                        _fab.Lathe(pale, a, new[] { (0.2f, 0f), (0.2f, 0.18f), (0.1f, 0.3f), (0.08f, 1.15f), (0.17f, 1.22f), (0.17f, 1.3f), (0f, 1.46f) }, 8);
                        foreach (float y in new[] { 0.35f, 0.72f })
                            _fab.Beam(iron, a + up * y, b + up * y, 0.055f);
                        _fab.Beam(_oldWood, a + up * 1.2f, b + up * 1.2f, 0.16f, 0.08f);
                        if (n % 9 == 4)
                            Lifebelt(cloth, (a + b) * 0.5f + up * 0.72f - o * (0.12f * r.Side), o * -r.Side);
                        break;
                    }
                    case Kind.Sand:
                    {   // posts and rope, a length of striped windbreak where somebody left one
                        _fab.Beam(_oldWood, a - up * 0.3f, a + up * 1.2f, 0.22f);
                        for (int k = 0; k < 4; k++)
                        {
                            Vector3 H(float u) => Vector3.Lerp(a, b, u) + up * (1.05f - 0.9f * u * (1f - u));
                            _fab.Beam(Painted(Butter), H(k / 4f), H((k + 1) / 4f), 0.08f);
                        }
                        Color c0 = new[] { Coral, Teal, Butter, Navy, Rose }[(n / 3) % 5];
                        for (int k = 0; k < 6; k++)
                        {
                            Vector3 p = Vector3.Lerp(a, b, k / 6f), q = Vector3.Lerp(a, b, (k + 1) / 6f);
                            cloth.At(Matrix4x4.identity);
                            cloth.Sheet(p + up * 0.02f, q + up * 0.02f, q + up * 0.86f, p + up * 0.86f, k % 2 == 0 ? c0 : WhiteP);
                        }
                        Bulb(a + up * 1.38f, 0.14f, n % 2 == 0 ? Warm : Amber, 3);
                        break;
                    }
                }
            }
            // the ramp to the staff door
            foreach (var (a0, b0) in _ramp)
            {
                Vector3 a = L(a0), b = L(b0);
                _fab.Beam(_timber, a, a + Vector3.up * 1.25f, 0.14f);
                _fab.Beam(_timber, a + Vector3.up * 1.2f, b + Vector3.up * 1.2f, 0.18f, 0.1f);
                _fab.Beam(_timber, a + Vector3.up * 0.6f, b + Vector3.up * 0.6f, 0.06f, 0.18f);
            }
            _fab.Commit(Root, "rails");
            cloth.Commit(Root, "windbreaks");
        }

        static void Lifebelt(PaintMesh m, Vector3 at, Vector3 face)
        {
            m.At(at, face);
            const int N = 16;
            for (int k = 0; k < N; k++)
            {
                float a = k * Mathf.PI * 2f / N, b = (k + 1) * Mathf.PI * 2f / N;
                m.Bar(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.34f, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * 0.34f, 0.1f, k / 2 % 2 == 0 ? Coral : WhiteP, 6);
            }
        }

        // ------------------------------------------------------------------ the town behind

        void Town()
        {
            var blocks = new Dictionary<(int, int), PaintMesh>();
            PaintMesh In(Vec2 p)
            {
                var k = ((int)Math.Floor(p.X / 120.0), (int)Math.Floor(p.Y / 120.0));
                if (!blocks.TryGetValue(k, out var m))
                    blocks[k] = m = new PaintMesh();
                return m;
            }
            Color[] walls = { C3(0.95, 0.78, 0.66), C3(0.86, 0.62, 0.56), C3(0.93, 0.85, 0.74), C3(0.7, 0.66, 0.7), C3(0.8, 0.72, 0.56) }, roofs = { C3(0.55, 0.26, 0.22), C3(0.42, 0.3, 0.36), C3(0.62, 0.34, 0.26) };
            // terraces along the hill's contours
            for (int row = 0; row < 17; row++)
                for (int k = 0; k < 74; k++)
                {
                    float h = Hs(k, row, 9751);
                    var p = row < 11 ? V(-58 - 24 * row + 9 * Math.Sin(k * 0.21 + row), -470 + 12.6 * k + 5 * (row % 2)) : V(-330 + 6.0 * k, -148 - 27 * (row - 11) + 9 * Math.Sin(k * 0.17));
                    if (h < 0.22f || row < 11 && p.Y < -140 && p.X > -330 && row < 2 || Out(p) > -16.0 || row >= 11 && p.X > 96)
                        continue;
                    double y = Far(p);
                    float w = 9f + 4f * Hs(k, row, 9752), dp = 9f, tall = 6.5f + (Hs(k, row, 9753) < 0.25f ? 6f : 0f) + 1.5f * h;
                    var m = In(p);
                    m.At(U(p, y - 1.5), row < 11 ? Quaternion.Euler(0, 90f + 8f * Mathf.Sin(k * 0.3f), 0) : Quaternion.Euler(0, 180f + 6f * Mathf.Sin(k * 0.3f), 0));
                    var c = walls[(int)(Hs(k, row, 9754) * 4.99f)];
                    var rc = roofs[(int)(Hs(k, row, 9755) * 2.99f)];
                    m.Box(new Vector3(0, tall * 0.5f, 0), new Vector3(w, tall, dp), c);
                    float rh = 3f;
                    Vector3 A(float x, float z) => new Vector3(x * w * 0.54f, tall, z * dp * 0.56f);
                    Vector3 r0 = new Vector3(-w * 0.54f, tall + rh, 0), r1 = new Vector3(w * 0.54f, tall + rh, 0);
                    m.Quad(A(-1, 1), A(1, 1), r1, r0, new Vector3(0, 0.8f, 0.6f).normalized, rc);
                    m.Quad(A(-1, -1), A(1, -1), r1, r0, new Vector3(0, 0.8f, -0.6f).normalized, rc);
                    m.Quad(A(-1, -1), A(-1, 1), r0, r0, Vector3.left, c);
                    m.Quad(A(1, -1), A(1, 1), r1, r1, Vector3.right, c);
                    for (int q = 0; q < 3; q++)
                        m.Quad(new Vector3((q - 1) * w * 0.3f - 0.7f, 3f, dp * 0.5f + 0.05f), new Vector3((q - 1) * w * 0.3f + 0.7f, 3f, dp * 0.5f + 0.05f), new Vector3((q - 1) * w * 0.3f + 0.7f, 5.2f, dp * 0.5f + 0.05f), new Vector3((q - 1) * w * 0.3f - 0.7f, 5.2f, dp * 0.5f + 0.05f), Vector3.forward,
                            Hs(k * 3 + q, row, 9756) < 0.4f ? C3(1.0, 0.86, 0.5) : C3(0.3, 0.26, 0.36));
                }
            // a church, a gasworks, two blocks of flats that shouldn't have been allowed
            var t = In(V(-190, -60));
            t.At(U(V(-190, -60), Far(V(-190, -60)) - 1), Quaternion.Euler(0, 90, 0));
            t.Box(new Vector3(0, 7, 0), new Vector3(12, 14, 26), C3(0.66, 0.54, 0.52));
            t.Box(new Vector3(0, 14, 15), new Vector3(8, 28, 8), C3(0.7, 0.57, 0.54));
            t.Bar(new Vector3(0, 28, 15), new Vector3(0, 48, 15), 5.2f, 0.1f, C3(0.4, 0.34, 0.42), 8);
            foreach (var (x, z, h) in new[] { (-120.0, 130.0, 44f), (-150.0, 168.0, 52f) })
            {
                var m = In(V(x, z));
                m.At(U(V(x, z), Far(V(x, z)) - 1), Quaternion.Euler(0, 78, 0));
                m.Box(new Vector3(0, h * 0.5f, 0), new Vector3(24, h, 13), C3(0.78, 0.66, 0.64));
                for (int j = 1; j < h / 3.4f - 1; j++)
                    for (int i = 0; i < 6; i++)
                        m.Quad(new Vector3(-10 + 4 * i - 1.2f, j * 3.4f, 6.6f), new Vector3(-10 + 4 * i + 1.2f, j * 3.4f, 6.6f), new Vector3(-10 + 4 * i + 1.2f, j * 3.4f + 1.9f, 6.6f), new Vector3(-10 + 4 * i - 1.2f, j * 3.4f + 1.9f, 6.6f), Vector3.forward,
                            Hs(i, j, (int)h) < 0.36f ? C3(1.0, 0.84, 0.5) : C3(0.34, 0.3, 0.42));
            }
            // dark trees between them
            for (int k = 0; k < 420; k++)
            {
                var p = V(-66 - 420 * Math.Pow(Hs(k, 1, 9757), 1.3), -520 + 1000 * Hs(k, 2, 9757));
                if (k % 3 == 0)
                    p = V(-300 + 400 * Hs(k, 1, 9757), -140 - 300 * Hs(k, 2, 9757));
                if (Out(p) > -20.0)
                    continue;
                float r = 3f + 3f * Hs(k, 3, 9757);
                In(p).At(U(p, Far(p)), Quaternion.identity).Ball(new Vector3(0, r * 0.9f, 0), new Vector3(r, r * 1.15f, r), Color.Lerp(C3(0.2, 0.24, 0.2), C3(0.42, 0.34, 0.2), Hs(k, 4, 9757)), 6, 4);
            }
            foreach (var m in blocks.Values)
                m.Commit(Root, "town", false);
        }
    }
}
