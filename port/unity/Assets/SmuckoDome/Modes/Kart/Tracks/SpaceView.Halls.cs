using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Star Station's three great rooms from inside: the hangar with its open side, the ring with its windows and its street of shops,
    /// the reactor's hall.</summary>
    public sealed partial class SpaceView
    {
        // ------------------------------------------------------------------ the hangar

        Material? _field;

        void Hangar()
        {
            var r = T.Rooms[0].Floor;
            float x0 = r.Position.X, z0 = r.Position.Y, x1 = r.End.X, z1 = r.End.Y, h = (float)T.Rooms[0].High;
            var amb = new Color(0.32f, 0.33f, 0.4f);
            Color ochre = new Color(0.82f, 0.62f, 0.3f), steel = new Color(0.45f, 0.52f, 0.6f);
            // the floor: painted landing circles, a walkway's hatching
            var f = new StationMesh(_lampPlan) { Ambient = amb };
            f.Sheet(30, 30, 15, 15, (u, v) => U(V(x0 + (x1 - x0) * u, z0 + (z1 - z0) * v), 0.0), _ => Vector3.up, (u, v) =>
            {
                var p = V(x0 + (x1 - x0) * u, z0 + (z1 - z0) * v);
                return new Color(0.5f, 0.51f, 0.56f) * (0.9f + 0.2f * Hs((int)p.X, (int)p.Y, 9501));
            }, (u, v) => Math.Abs(x0 + (x1 - x0) * u) < 7.0f);
            f.Commit(Root, "hangar floor", _deck);
            var paint = new RockMesh();
            foreach (var (p, _, size) in Parked)
                Ring(paint, p, size * 0.56f, 0.35f, 0.04, 40, k => k % 4 != 3);
            paint.Commit(Root, "pads", Mats.Lit(new Color(0.95f, 0.62f, 0.12f), "star_pad"), false);
            // the walls: a colonnade of girders, two galleries, big numbers of nothing in particular
            var m = new StationMesh(_lampPlan) { Ambient = amb };
            void Face(Vec2 a, Vec2 b, Vector3 into, float lo, float hi, Func<float, float, bool>? skip = null)
            {
                float len = Vec2.Distance(a, b);
                m.Sheet((int)(len / 2.5f), (int)((hi - lo) / 2.6f), len / 4f, (hi - lo) / 4f, (u, v) => U(Vec2.Lerp(a, b, u), lo + (hi - lo) * v), _ => into, (u, v) => (lo + (hi - lo) * v < 4f ? steel : ochre) * (0.9f + 0.15f * Hs((int)(u * 9), (int)(v * 5), 9502)), skip);
            }
            Vector3 east = U(V(1, 0)), south = U(V(0, 1));
            Face(V(x1, z0), V(x1, z1), -east, 0, h);
            const float FieldA = -20f, FieldB = 32f, FieldH = 18f;   // (the open side: z from, to; how high)
            Face(V(x0, z0), V(x0, z1), east, 0, h, (u, v) => z0 + (z1 - z0) * u > FieldA && z0 + (z1 - z0) * u < FieldB && h * v < FieldH && h * v > 0.9f);
            foreach (var (z, into) in new[] { (z0, south), (z1, -south) })
                Face(V(x0, z), V(x1, z), into, 0, h, (u, v) => Math.Abs(x0 + (x1 - x0) * u) < WallOff && h * v < 10.2f);
            // the roof, and its trusses
            m.Sheet(24, 24, 15, 15, (u, v) => U(V(x0 + (x1 - x0) * u, z0 + (z1 - z0) * v), h), _ => Vector3.down, (_, _) => steel * 0.7f);
            for (int k = 0; k <= 6; k++)
            {
                float z = z0 + 1 + (z1 - z0 - 2) * k / 6f;
                m.Box(U(V((x0 + x1) * 0.5, z), h - 1.5), new Vector3(x1 - x0, 0.6f, 0.6f), Quaternion.identity, steel, 3f, true);
                for (int q = 0; q < 14; q++)
                {
                    float xa = x0 + (x1 - x0) * q / 14f, xb = x0 + (x1 - x0) * (q + 1) / 14f;
                    m.Pipe(new[] { U(V(xa, z), q % 2 == 0 ? h - 1.4 : h - 0.1), U(V(xb, z), q % 2 == 0 ? h - 0.1 : h - 1.4) }, 0.16f, steel, 5);
                }
                foreach (float x in new[] { x0 + 0.5f, x1 - 0.5f })
                    if (x > 0 || z < FieldA || z > FieldB)
                        m.Box(U(V(x, z), h * 0.5), new Vector3(1.1f, h, 1.1f), Quaternion.identity, ochre * 0.8f, 3f);
                foreach (float x in new[] { -15f, 15f })
                {
                    m.Box(U(V(x, z), h - 2.2), new Vector3(2.4f, 0.5f, 1.2f), Quaternion.identity, steel * 0.7f, 2f, true);
                    Glows("hangar", Warm).Quad(U(V(x - 1.1, z - 0.5), h - 2.48), U(V(x + 1.1, z - 0.5), h - 2.48), U(V(x + 1.1, z + 0.5), h - 2.48), U(V(x - 1.1, z + 0.5), h - 2.48), Vector3.down);
                }
            }
            // a gallery along the east wall, with the watch room hung on it
            m.Box(U(V(x1 - 1.6, 6), 7), new Vector3(3.2f, 0.3f, 58), Quaternion.identity, steel, 3f, true);
            for (float z = z0 + 2; z < z1; z += 2.5f)
                m.Pipe(new[] { U(V(x1 - 3.1, z), 7.1), U(V(x1 - 3.1, z), 8.2) }, 0.05f, ochre, 4);
            m.Pipe(new[] { U(V(x1 - 3.1, z0 + 1), 8.2), U(V(x1 - 3.1, z1 - 1), 8.2) }, 0.07f, ochre, 5);
            m.Box(U(V(x1 - 4.5, 15), 12), new Vector3(9f, 5f, 12f), Quaternion.identity, new Color(0.75f, 0.76f, 0.78f), 4f, true);
            var look = Glows("hangar", new Color(0.5f, 1.1f, 1.25f));
            look.Quad(U(V(x1 - 9.03, 9.6), 11.2), U(V(x1 - 9.03, 20.4), 11.2), U(V(x1 - 9.03, 20.4), 13.8), U(V(x1 - 9.03, 9.6), 13.8), -east);
            m.Commit(Root, "hangar", _wall);
            // over both ways through, stripes
            var s = new StationMesh(_lampPlan) { Ambient = new Color(0.6f, 0.6f, 0.6f) };
            foreach (var (z, d) in new[] { (z0 + 0.35f, 1f), (z1 - 0.35f, -1f) })
            {
                s.Box(U(V(0, z), 10.9), new Vector3(WallOff * 2 + 2.4f, 1.4f, 0.7f), Quaternion.identity, Color.white, 2f, true);
                foreach (float x in new[] { -1f, 1f })
                    s.Box(U(V(x * (WallOff + 0.6), z), 5.1), new Vector3(1.2f, 10.2f, 0.7f), Quaternion.identity, Color.white, 2f);
                foreach (float x in new[] { -6f, -2f, 2f, 6f })
                    Tube("hangar", Amber, U(V(x - 1, z + d * 0.45), 10.1), U(V(x + 1, z + d * 0.45), 10.1), 0.09f);
            }
            // the frame of the open side, and the field in it
            foreach (var (a, b) in new[] { (U(V(x0 + 0.3, FieldA), 0.5), U(V(x0 + 0.3, FieldA), FieldH)), (U(V(x0 + 0.3, FieldA), FieldH), U(V(x0 + 0.3, FieldB), FieldH)), (U(V(x0 + 0.3, FieldB), FieldH), U(V(x0 + 0.3, FieldB), 0.5)), (U(V(x0 + 0.3, FieldA), 0.5), U(V(x0 + 0.3, FieldB), 0.5)) })
            {
                s.Box((a + b) * 0.5f, new Vector3(1.4f, Mathf.Abs(a.y - b.y) + 1.2f, Mathf.Abs(a.z - b.z) + 1.2f), Quaternion.identity, Color.white, 2f, true);
                Tube("hangar", Cyan, a + east * 0.75f, b + east * 0.75f, 0.12f);
            }
            s.Commit(Root, "hangar stripes", _stripe);
            _field = Mats.Unlit(new Color(0.12f, 0.5f, 0.85f, 0.14f), "star_field", true, true);
            _field.SetTexture("_BaseMap", Ripples());
            var fm = new RockMesh();
            fm.Quad(U(V(x0 + 0.1, FieldA), 0.9), U(V(x0 + 0.1, FieldB), 0.9), U(V(x0 + 0.1, FieldB), FieldH), U(V(x0 + 0.1, FieldA), FieldH), east, 9f);
            fm.Commit(Root, "field", _field, false);
            // the ships that are standing here
            for (int k = 0; k < Parked.Length; k++)
            {
                var (p, yaw, size) = Parked[k];
                var g = Node("ship");
                g.localPosition = U(p, 0.05);
                g.localRotation = Quaternion.Euler(0, 180f - yaw, 0);
                Ship(g, k, size / 12f);
            }
            // fuel lines, barrels, a lift with someone's legs sticking out from under
            var toy = new ToyMesh();
            foreach (var (p, q) in new[] { (V(27, -8), V(20.5, -11)), (V(27, 12), V(21, 8)), (V(27, 28), V(20.5, 26)) })
            {
                Vector3 a = U(p, 1.4), b = U(q, 1.1);
                for (int k = 0; k < 12; k++)
                {
                    float t0 = k / 12f, t1 = (k + 1) / 12f;
                    toy.Rod(Vector3.Lerp(a, b, t0) + Vector3.down * 1.25f * Mathf.Sin(t0 * Mathf.PI), Vector3.Lerp(a, b, t1) + Vector3.down * 1.25f * Mathf.Sin(t1 * Mathf.PI), 0.13f, C.Orange, 7);
                }
                toy.Box(U(p, 0.8), new Vector3(1.4f, 1.6f, 1.8f), C.Red).Box(U(p, 1.3) - east * 0.72f, new Vector3(0.05f, 0.5f, 1f), C.Sign);
            }
            for (int k = 0; k < 14; k++)
            {
                var p = V(k % 2 == 0 ? 11.5 + Hs(k, 1, 9503) * 2 : -11.5 - Hs(k, 1, 9503) * 3, -20 + k * 4);
                if (Array.Exists(Parked, q => Vec2.Distance(q.P, p) < q.Size * 0.62f))
                    continue;
                if (k % 3 == 0)
                    toy.Lathe(U(p), C.Red, new[] { (0f, 0f), (0.4f, 0f), (0.4f, 0.5f), (0.43f, 0.53f), (0.4f, 0.56f), (0.4f, 1.1f), (0f, 1.12f) }, 12);
                else
                    Crate(toy, U(p), 0.9f + 0.5f * Hs(k, 2, 9503), k % 3 == 1 ? C.Beige : C.Teal, 40 * Hs(k, 3, 9503));
            }
            toy.Put(Root, "hangar things", true);
        }

        static Texture2D Ripples()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float a = Mathf.Sin(x * Mathf.PI * 4f / N + 2f * Mathf.Sin(y * Mathf.PI * 2f / N)), b = Mathf.Sin(y * Mathf.PI * 10f / N + 1.5f * Mathf.Sin(x * Mathf.PI * 2f / N));
                        float g = 0.35f + 0.65f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(a * 0.5f + b * 0.5f)), 4f);
                        px[y * N + x] = new Color(g, g, g, g);
                    }
                });
            });
            return Pics.Of("star_ripples", sheet, () => new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat });
        }

        /// <summary>A flat ring painted on the ground.</summary>
        void Ring(RockMesh m, Vec2 c, float r, float wide, double lift, int n, Func<int, bool> on)
        {
            Vector3 P(int k, float q) => L(c + V(Math.Cos(k * Math.PI * 2 / n), Math.Sin(k * Math.PI * 2 / n)) * q, lift);
            for (int k = 0; k < n; k++)
                if (on(k))
                    m.Quad(P(k, r), P(k + 1, r), P(k + 1, r + wide), P(k, r + wide), Vector3.up);
        }

        /// <summary>A battered little freighter, nose along +z, 12 m long, on its legs (or not).</summary>
        static void Ship(Transform body, int kind, float scale, bool legs = true)
        {
            var hull = new[] { C.Orange, C.Teal, C.Cream, C.Wine, C.Blue }[kind % 5];
            var trim = new[] { C.Cream, C.Yellow, C.Red, C.Gold, C.White }[kind % 5];
            var lie = Quaternion.Euler(90, 0, 0);
            float y = legs ? 1.9f : 0f;
            var m = new ToyMesh { At = Matrix4x4.Scale(Vector3.one * scale) };
            m.Lathe(new Vector3(0, y, -5f), hull, new[] { (0f, 0f), (1.0f, 0.1f), (1.35f, 1.4f), (1.5f, 4.5f), (1.25f, 7.5f), (0.75f, 9.6f), (0.2f, 10.8f), (0f, 10.9f) }, 14, lie, 0.85f)
                .Lathe(new Vector3(0, y, -1.6f), trim, new[] { (1.46f, 0f), (1.56f, 0.05f), (1.56f, 0.75f), (1.46f, 0.8f) }, 14, lie, 0.85f)
                .Lathe(new Vector3(0, y + 0.75f, 2.2f), C.Glass, new[] { (0f, 0f), (0.62f, 0.4f), (0.75f, 1.2f), (0.45f, 2.3f), (0f, 2.7f) }, 12, lie, 0.8f);
            foreach (float x in new[] { -1f, 1f })
            {
                m.Box(new Vector3(x * 2.5f, y - 0.15f, -2.2f), new Vector3(3.2f, 0.22f, 2.6f), hull, Quaternion.Euler(0, x * 16f, x * -6f)).Box(new Vector3(x * 3.95f, y - 0.35f, -2.75f), new Vector3(0.3f, 0.3f, 2.9f), trim)
                    .Lathe(new Vector3(x * 1.7f, y + 0.1f, -5.9f), C.Dark, new[] { (0.35f, 0f), (0.68f, 0.05f), (0.72f, 1.2f), (0.6f, 3.2f), (0f, 3.4f) }, 12, lie).Lathe(new Vector3(x * 1.7f, y + 0.1f, -5.86f), C.Cold, new[] { (0f, 0f), (0.36f, 0.02f), (0f, 0.03f) }, 12, lie)
                    .Box(new Vector3(x * 0.95f, y + 1.35f, -4.3f), new Vector3(0.14f, 1.7f, 1.5f), trim, Quaternion.Euler(-18, 0, x * -16f)).Ball(new Vector3(x * 4f, y - 0.3f, -1.3f), 0.13f, x < 0 ? C.TailLamp : C.Lamp);
                if (legs)
                    m.Rod(new Vector3(x * 1.1f, y - 0.8f, -2.4f), new Vector3(x * 1.6f, 0.1f, -2.7f), 0.12f, C.Silver).Box(new Vector3(x * 1.6f, 0.06f, -2.7f), new Vector3(0.6f, 0.12f, 0.8f), C.Dark);
            }
            if (legs)
                m.Rod(new Vector3(0, y - 0.8f, 3f), new Vector3(0, 0.1f, 3.4f), 0.12f, C.Silver).Box(new Vector3(0, 0.06f, 3.4f), new Vector3(0.5f, 0.12f, 0.7f), C.Dark);
            // (patches: nothing here has been painted once)
            for (int k = 0; k < 4; k++)
            {
                float a = Hs(k, kind, 9511) * 3f + 0.2f, z = -3f + 6.5f * Hs(k, kind, 9512);
                m.Box(new Vector3(Mathf.Cos(a) * 1.4f, y + Mathf.Sin(a) * 1.18f, z), new Vector3(0.08f, 0.8f, 1.0f), k % 2 == 0 ? C.Grey : C.Rust, Quaternion.Euler(0, 0, a * 57.3f));
            }
            m.At = Matrix4x4.identity;
            m.Put(body, "ship", true);
        }

        // ------------------------------------------------------------------ the ring

        const float BayDeg = 7.5f;

        void RingHall()
        {
            var amb = new Color(0.32f, 0.33f, 0.42f);
            Color cream = new Color(0.9f, 0.84f, 0.72f), teal = new Color(0.25f, 0.55f, 0.6f), coral = new Color(0.88f, 0.42f, 0.3f), steel = new Color(0.5f, 0.52f, 0.58f);
            var way = _ways[0];
            var spoke = _ways[1];
            double aw = RingAngle(By(way.L1, -WallOff)), as0 = RingAngle(By(spoke.R0, WallOff));
            // the floor, both sides of the road
            for (double a0 = _ringA0; a0 < _ringA1; a0 += 30.0)
            {
                double a1 = Math.Min(a0 + 30.0, _ringA1), s0 = a0;
                var f = new StationMesh(_lampPlan) { Ambient = amb };
                f.Sheet((int)Math.Ceiling((a1 - a0) / 2.5), 9, (float)((a1 - a0) * Math.PI / 180.0 * 50 / 4), 5.5f, (u, v) => U(OnRing(s0 + (a1 - s0) * u, RingIn + (RingOut - RingIn) * v), 0.0), _ => Vector3.up,
                    (u, v) => v < 0.12f ? new Color(0.62f, 0.4f, 0.34f) : new Color(0.55f, 0.56f, 0.6f));
                f.Commit(Root, "ring floor", _deck);
            }
            int bay = 0;
            var holes = new RockMesh();
            for (double a = Math.Ceiling(_ringA0 / BayDeg) * BayDeg - BayDeg; a < _ringA1; a += BayDeg, bay++)
            {
                double a0 = Math.Max(a, _ringA0), a1 = Math.Min(a + BayDeg, _ringA1);
                if (a1 - a0 < 0.3)
                    continue;
                var m = new StationMesh(_lampPlan) { Ambient = amb };
                Vector3 P(float u, double r, double y) => U(OnRing(a0 + (a1 - a0) * u, r), y);
                Vector3 In(Vector3 p) => U(RingC, p.y) - p;
                float wo = (float)((a1 - a0) * Math.PI / 180.0 * RingOut), wi = (float)((a1 - a0) * Math.PI / 180.0 * RingIn);
                // ---- outside: a sill, the great window, a coved top that leans in over it
                if (a1 > aw + 0.2)
                {
                    double b0 = Math.Max(a0, aw);
                    Vector3 Q(float u, double r, double y) => U(OnRing(b0 + (a1 - b0) * u, r), y);
                    m.Sheet(3, 1, wo / 4f, 0.3f, (u, v) => Q(u, RingOut, v * 1.1), In, (_, _) => teal);
                    m.Sheet(3, 1, wo / 4f, 0.2f, (u, v) => Q(u, RingOut - 0.7 * (1 - v), 1.1), _ => Vector3.up, (_, _) => cream);
                    m.Sheet(3, 1, wo / 4f, 0.27f, (u, v) => Q(u, RingOut - 0.7, v * 1.1), In, (_, _) => teal);
                    m.Sheet(3, 2, wo / 4f, 1.1f, (u, v) => Q(u, RingOut - 4.2 * v, 11.0 + 3.0 * Math.Sin(v * Math.PI * 0.5)), p => In(p) + Vector3.down * 20, (_, _) => cream);
                    Tube("ring" + bay / 4, Cyan, Q(0, RingOut - 0.15, 1.2), Q(1, RingOut - 0.15, 1.2), 0.05f);
                    var g = new RockMesh();
                    g.Quad(Q(0, RingOut, 1.1), Q(1, RingOut, 1.1), Q(1, RingOut, 11), Q(0, RingOut, 11), In(Q(0.5f, RingOut, 6)));
                    if (bay % 5 == 2)   // (somebody has been at this one with tape)
                        foreach (var (y0, y1) in new[] { (3.0, 7.5), (7.0, 3.6) })
                            m.Quad(Q(0.2f, RingOut - 0.06, y0), Q(0.8f, RingOut - 0.06, y1), Q(0.8f, RingOut - 0.06, y1 + 0.35), Q(0.2f, RingOut - 0.06, y0 + 0.35), In(Q(0.5f, RingOut, 6)), new Color(0.7f, 0.7f, 0.66f), Vector2.zero, new Vector2(1, 0), new Vector2(1, 0.1f), new Vector2(0, 0.1f));
                    g.Commit(Root, "great window", _glass, false);
                }
                // the great ribs, every bay
                {
                    float deg = (float)(a0 > _ringA0 ? a0 : _ringA0);
                    bool open = a0 < aw;
                    var pts = new List<Vector3>();
                    if (!open)
                        for (int k = 0; k <= 5; k++)
                            pts.Add(U(OnRing(deg, RingOut - 0.35 - (k > 2 ? 4.0 * (k - 2) / 3.0 : 0.0)), k <= 2 ? k * 5.5 : 11.0 + 2.8 * Math.Sin((k - 2) / 3.0 * Math.PI * 0.5)));
                    pts.Add(U(OnRing(deg, RingIn + 0.2), RingHigh - 0.3));
                    if (pts.Count == 1)
                        pts.Insert(0, U(OnRing(deg, RingOut), RingHigh - 0.3));
                    m.Pipe(pts, 0.42f, coral, 6);
                    for (int k = 1; k < pts.Count - 1 && !open; k++)
                    {
                        var into = (U(RingC, 7) - pts[k]).normalized * 0.45f + (k > 2 ? Vector3.down * 0.3f : Vector3.zero);
                        if (k < 5)
                            Tube("ring" + bay / 4, bay % 2 == 0 ? Warm : new Color(2.1f, 1.2f, 0.7f), pts[k] + into, pts[k + 1] + into, 0.05f);
                    }
                }
                // ---- overhead: panels, and every other bay a skylight the stars go by in
                bool sky = bay % 2 == 1;
                m.Sheet(3, 6, wo / 4f, 4.4f, (u, v) => P(u, RingOut - 4.2 - (RingOut - 4.2 - RingIn) * v, RingHigh), _ => Vector3.down, (_, _) => steel, (_, v) => sky && v > 0.17f && v < 0.66f);
                if (sky)
                {
                    foreach (float v in new[] { 0.167f, 0.667f })
                        Tube("ring" + bay / 4, Violet, P(0.06f, RingOut - 4.2 - (RingOut - 4.2 - RingIn) * v, RingHigh - 0.1), P(0.94f, RingOut - 4.2 - (RingOut - 4.2 - RingIn) * v, RingHigh - 0.1), 0.07f);
                }
                else
                    Tube("ring" + bay / 4, Warm, P(0.1f, 47, RingHigh - 0.2), P(0.9f, 47, RingHigh - 0.2), 0.16f);
                // ---- inside: a street of shops, a gallery over it, doors and windows above that
                if (a0 < as0 - 0.2)
                {
                    double c1 = Math.Min(a1, as0);
                    Vector3 Q(float u, double r, double y) => U(OnRing(a0 + (c1 - a0) * u, r), y);
                    Vector3 Out(Vector3 p) => p - U(RingC, p.y);
                    var tint = (bay % 4) switch { 0 => cream, 1 => teal, 2 => coral * 0.9f, _ => new Color(0.75f, 0.7f, 0.5f) };
                    m.Sheet(3, 5, wi / 4f, 3.5f, (u, v) => Q(u, RingIn, v * RingHigh), Out, (_, v) => v < 0.36f ? tint * 0.75f : cream * 0.92f);
                    m.Sheet(2, 1, wi / 4f, 0.45f, (u, v) => Q(u, RingIn + 1.7 * v, 5.6), _ => Vector3.up, (_, _) => steel);
                    m.Sheet(2, 1, wi / 4f, 0.45f, (u, v) => Q(u, RingIn + 1.7 * v, 5.3), _ => Vector3.down, (_, _) => steel * 0.8f);
                    m.Sheet(2, 1, wi / 4f, 0.1f, (u, v) => Q(u, RingIn + 1.7, 5.3 + 0.3 * v), Out, (_, _) => coral);
                    m.Pipe(new[] { Q(0, RingIn + 1.62, 6.6), Q(0.5f, RingIn + 1.62, 6.6), Q(1, RingIn + 1.62, 6.6) }, 0.055f, coral, 5);
                    for (int k = 0; k < 4; k++)
                        m.Pipe(new[] { Q(k / 4f, RingIn + 1.62, 5.6), Q(k / 4f, RingIn + 1.62, 6.6) }, 0.035f, coral, 4);
                    // (homes over the shops: lit windows, washing)
                    for (int k = 0; k < 2; k++)
                        if (Hs(bay, k, 9521) < 0.72f)
                        {
                            float u = 0.18f + 0.45f * k;
                            var lit = Glows("ring" + bay / 4, new[] { new Color(1.5f, 1.0f, 0.5f), new Color(0.6f, 1.2f, 1.3f), new Color(1.4f, 0.55f, 0.9f) }[(bay + k * 2) % 3]);
                            lit.Quad(Q(u, RingIn + 0.05, 7.4), Q(u + 0.22f, RingIn + 0.05, 7.4), Q(u + 0.22f, RingIn + 0.05, 9.4), Q(u, RingIn + 0.05, 9.4), Out(Q(0.5f, RingIn, 8)));
                            foreach (float y in new[] { 7.4f, 8.4f, 9.4f })
                                m.Pipe(new[] { Q(u - 0.02f, RingIn + 0.1, y), Q(u + 0.24f, RingIn + 0.1, y) }, 0.06f, steel, 4);
                        }
                }
                m.Commit(Root, "ring bay", _wall);
            }
            // the two bulkheads across the hall
            var x = new StationMesh(_lampPlan) { Ambient = amb };
            void Across(Vec2 p, Vec2 q, Vec2 seenFrom)
            {
                var into = U(seenFrom) - U((p + q) * 0.5f);
                float len = Vec2.Distance(p, q);
                x.Sheet((int)(len / 2.4f), 6, len / 4f, 3.5f, (u, v) => U(Vec2.Lerp(p, q, u), v * RingHigh), _ => into, (_, v) => v < 0.2f ? teal : cream);
            }
            Across(OnRing(_ringA0, RingIn), OnRing(_ringA0, RingOut), OnRing(_ringA0 + 15, 50));
            Across(By(spoke.L0, -WallOff), OnRing(_ringA1, RingOut), OnRing(_ringA1 - 15, 50));
            x.Commit(Root, "ring ends", _wall);
            Street();
            Rail();
        }

        /// <summary>The ring's shops, signs, stalls, plants: the inner wall's foot, under the gallery.</summary>
        void Street()
        {
            var kit = new SignKit(Root, 9531);
            var toy = new ToyMesh();
            var leaf = new WildMesh();
            Vector3 Face(double a) => (U(OnRing(a, 50)) - U(OnRing(a, 40))).normalized;
            Matrix4x4 On(double a, double r, double y = 0) => Matrix4x4.TRS(U(OnRing(a, r), y), Quaternion.LookRotation(Face(a), Vector3.up), Vector3.one);
            int shop = 0;
            var neon = new[] { "cocktail", "fish", "eye", "tooth", "pizza", "bowl", "tiki", "cat", "bubbles", "lips", "dice", "moon" };
            for (int k = 0; k < 22; k++)
            {
                double a = -30 + k * 11.25;
                if (a > RingAngle(By(_ways[1].R0, WallOff)) - 8)
                    break;
                if (k % 11 == 3)
                    continue;   // (the bar's place)
                if (k % 11 == 4)
                    continue;
                switch (k % 4)
                {
                    case 0: case 2:
                        kit.ShopFront(SignKit.Shops[shop % SignKit.Shops.Length], U(OnRing(a, RingIn + 0.02)), Face(a), 6.4f, shop % 2 == 0);
                        shop++;
                        break;
                    case 1:
                        kit.Neon(neon[k % neon.Length], U(OnRing(a, RingIn + 0.05), 1.9), Face(a), 2.6f);
                        toy.At = On(a - 3.0, RingIn + 0.7);
                        Crate(toy, Vector3.zero, 0.9f, C.Orange, 12);
                        toy.At = On(a + 3.0, RingIn + 0.65);
                        toy.Box(new Vector3(0, 1.1f, 0), new Vector3(1.3f, 2.2f, 0.9f), C.Purple).Box(new Vector3(-0.15f, 1.35f, 0.46f), new Vector3(0.8f, 1.2f, 0.03f), C.Cold).Box(new Vector3(0, 0.4f, 0.46f), new Vector3(0.8f, 0.25f, 0.04f), C.Black);
                        break;
                    default:
                    {   // a bed of something that has done too well, and a door
                        toy.At = On(a - 2.4, RingIn + 0.7);
                        toy.Box(new Vector3(0, 0.35f, 0), new Vector3(3.2f, 0.7f, 1f), C.Teal);
                        for (int q = 0; q < 5; q++)
                            leaf.Blob(toy.At.MultiplyPoint3x4(new Vector3(-1.2f + q * 0.6f, 0.95f + 0.3f * Hs(k, q, 9532), 0.1f)), Vector3.one * (0.45f + 0.25f * Hs(q, k, 9533)), q % 2 == 0 ? WildMesh.S.Olive : WildMesh.S.Pine, k * 9 + q);
                        toy.At = On(a + 2.6, RingIn + 0.1);
                        toy.Box(new Vector3(0, 1.4f, 0), new Vector3(2.0f, 2.8f, 0.2f), C.Grey).Box(new Vector3(0, 1.4f, 0.1f), new Vector3(0.08f, 2.7f, 0.06f), C.Black).Box(new Vector3(0, 3.0f, 0.12f), new Vector3(1.2f, 0.18f, 0.08f), C.Lamp);
                        break;
                    }
                }
                if (k % 3 == 1)
                    kit.Blade(SignKit.Blades[(k / 3) % SignKit.Blades.Length], U(OnRing(a + 4.4, RingIn + 0.05), 6.9), Face(a + 4.4), 4.6f, "pcy"[k % 3]);
            }
            Bar(kit, toy, 3.75, On, Face);
            Bar(kit, toy, 127.5, On, Face);
            // screens at the two ends
            kit.Video("vw_cocktail", U(OnRing(_ringA0 + 0.5, 50), 4.2), (U(OnRing(_ringA0 + 20, 50)) - U(OnRing(_ringA0, 50))).normalized, 9f, 6f);
            kit.Video("vw_cat", U(OnRing(_ringA1 - 0.9, 56), 3.5), (U(OnRing(_ringA1 - 20, 54)) - U(OnRing(_ringA1, 56))).normalized, 5.5f, 5.5f);
            toy.At = Matrix4x4.identity;
            toy.Put(Root, "street things", false);
            leaf.Commit(Root, "street plants", false);
        }

        /// <summary>Where the bars' windows are: people lean there (Life).</summary>
        readonly List<(double A, float X)> _barStools = new List<(double, float)>();

        /// <summary>The ring's bar: a deep lit room behind one long window, bottles to its ceiling, stools along the glass.</summary>
        void Bar(SignKit kit, ToyMesh toy, double a, Func<double, double, double, Matrix4x4> on, Func<double, Vector3> face)
        {
            var f = on(a, RingIn + 0.06, 0);
            toy.At = f;
            const float Wide = 12.5f, Hi = 4.6f;
            toy.Box(new Vector3(0, 0.45f, 0.2f), new Vector3(Wide, 0.9f, 0.7f), C.Wine).Box(new Vector3(0, 0.98f, 0.3f), new Vector3(Wide + 0.2f, 0.14f, 1.0f), C.Gold).Box(new Vector3(0, Hi + 0.2f, 0.25f), new Vector3(Wide + 0.4f, 0.5f, 0.8f), C.Wine);
            foreach (float x in new[] { -Wide * 0.5f, -Wide * 0.17f, Wide * 0.17f, Wide * 0.5f })
                toy.Box(new Vector3(x, 2.7f, 0.25f), new Vector3(0.3f, Hi - 0.8f, 0.6f), C.Gold);
            var back = Glows("bar", new Color(1.0f, 0.42f, 0.14f));
            Vector3 P(float x, float y, float z) => f.MultiplyPoint3x4(new Vector3(x, y, z));
            back.Quad(P(-Wide * 0.5f, 1, 0.03f), P(Wide * 0.5f, 1, 0.03f), P(Wide * 0.5f, Hi, 0.03f), P(-Wide * 0.5f, Hi, 0.03f), face(a));
            var cs = new[] { C.Green, C.Red, C.Glass, C.Gold, C.Purple, C.Teal, C.Cream };
            for (int row = 0; row < 3; row++)
            {
                toy.Box(new Vector3(0, 2.05f + row * 0.8f, 0.12f), new Vector3(Wide - 0.6f, 0.07f, 0.24f), C.Brown);
                for (int k = 0; k < 34; k++)
                    if (Hs(k, row, 9541) < 0.85f)
                    {
                        float hh = 0.3f + 0.2f * Hs(k, row, 9542);
                        toy.Lathe(new Vector3(-Wide * 0.5f + 0.5f + k * 0.345f, 2.08f + row * 0.8f, 0.14f), cs[(k * 5 + row * 3) % cs.Length], new[] { (0f, 0f), (0.09f, 0f), (0.09f, hh * 0.65f), (0.035f, hh * 0.8f), (0.035f, hh), (0f, hh) }, 6);
                    }
            }
            for (int k = 0; k < 7; k++)
            {
                float x = -5.1f + k * 1.7f;
                _barStools.Add((a, x));
                toy.Rod(new Vector3(x, 0, 1.35f), new Vector3(x, 0.7f, 1.35f), 0.05f, C.Silver).Lathe(new Vector3(x, 0.7f, 1.35f), C.Red, new[] { (0f, 0f), (0.26f, 0f), (0.26f, 0.12f), (0f, 0.14f) }, 10);
            }
            kit.Neon("cocktail", P(-3.6f, Hi + 0.75f, 0.3f), face(a), 2.8f);
            kit.Neon("bubbles", P(3.6f, Hi + 0.75f, 0.3f), face(a), 2.4f);
        }

        /// <summary>The tram's way: a rail under the ceiling at the road's outer side, up into a hatch at both ends.</summary>
        void Rail()
        {
            var h = T.Hazards.Find(q => q.Id == "tram")!;
            var m = new StationMesh(_lampPlan) { Ambient = new Color(0.45f, 0.45f, 0.5f) };
            for (double a = -8; a < 226; a += 3)
            {
                Vec2 p = OnRing(a, 52.7), q = OnRing(a + 3.02, 52.7);
                m.Box(U((p + q) * 0.5f, RingHigh - 0.75), new Vector3(0.4f, 0.55f, Vec2.Distance(p, q) + 0.1f), Along(q - p), new Color(0.35f, 0.36f, 0.4f), 2f, true);
                if (Mathf.RoundToInt((float)a) % 9 == 1)
                    m.Box(U(p, RingHigh - 0.3), new Vector3(0.9f, 0.6f, 0.3f), Along(q - p), new Color(0.85f, 0.45f, 0.2f), 2f, true);
            }
            m.Commit(Root, "rail", _wall);
            // stripes painted under its way on the deck: where it swings
            var s = new RockMesh();
            for (double a = 12; a < 208; a += 1.2)
                foreach (double r in new[] { 51.25, 54.1 })
                    s.Quad(L(OnRing(a, r), 0.072), L(OnRing(a + (Calm.On ? 1.22 : 0.75), r), 0.072), L(OnRing(a + (Calm.On ? 1.22 : 0.75), r + 0.16), 0.072), L(OnRing(a, r + 0.16), 0.072), Vector3.up);
            s.Commit(Root, "tram lines", Mats.Lit((Calm.On ? new Color(0.6f, 0.45f, 0.12f) : new Color(0.95f, 0.7f, 0.12f)), "star_tramline"), false);
            _ = h;
        }

        // ------------------------------------------------------------------ the reactor

        readonly List<Transform> _hoops = new List<Transform>();
        Material? _plasma;
        Renderer? _plasmaBody;

        void CoreHall()
        {
            var amb = new Color(0.26f, 0.3f, 0.4f);
            Color slate = new Color(0.42f, 0.46f, 0.62f), brass = new Color(0.85f, 0.6f, 0.28f), steel = new Color(0.5f, 0.55f, 0.6f);
            Vec2 Dir(double a) => V(Math.Cos(a), Math.Sin(a));
            var f = new StationMesh(_lampPlan) { Ambient = amb };
            f.Sheet(56, 10, 40, 5, (u, v) => L(CoreC + Dir(u * Math.PI * 2) * Mathf.Lerp(8f, HallR + 0.3f, v), 0.0), _ => Vector3.up, (_, v) => v < 0.15f ? brass * 0.8f : new Color(0.48f, 0.5f, 0.58f));
            f.Commit(Root, "hall floor", _deck);
            var m = new StationMesh(_lampPlan) { Ambient = amb };
            double base0 = Lie(CoreC + V(0, 20));
            const int N = 72;
            // the wall, open where the road comes in and goes out (over its corridors' tops it's wall again)
            for (int k = 0; k < N; k++)
            {
                double a0 = k * Math.PI * 2 / N, a1 = (k + 1) * Math.PI * 2 / N, am = (a0 + a1) * 0.5;
                bool door = RoadDist(CoreC + Dir(am) * HallR) < WallOff + 0.1;
                double lo = door ? 10.2 : 0.0;
                int band = k % 6;
                m.Sheet(1, 13, HallR * 6.283f / N / 4f, (float)(HallHigh - lo) / 4f, (u, v) => U(CoreC + Dir(a0 + (a1 - a0) * u) * HallR, base0 + lo + (HallHigh - lo) * v), p => U(CoreC, p.y) - p,
                    (_, v) => band == 0 ? brass * 0.85f : (lo + (HallHigh - lo) * v) % 9.0 < 1.6 ? steel * 0.8f : slate);
                if (band == 0 && !door)
                    Tube("hall", Violet, U(CoreC + Dir(a0) * (HallR - 0.15f), base0 + 1), U(CoreC + Dir(a0) * (HallR - 0.15f), base0 + HallHigh - 2), 0.07f);
            }
            // three galleries, railed; the lowest well over the corridors' mouths
            foreach (double y in new[] { 12.5, 21.5, 30.5 })
            {
                m.Sheet(60, 1, 43, 0.75f, (u, v) => U(CoreC + Dir(u * Math.PI * 2) * (HallR - 3f * v), base0 + y), _ => Vector3.up, (_, _) => steel);
                m.Sheet(60, 1, 43, 0.75f, (u, v) => U(CoreC + Dir(u * Math.PI * 2) * (HallR - 3f * v), base0 + y - 0.35), _ => Vector3.down, (_, _) => steel * 0.7f);
                m.Sheet(60, 1, 43, 0.1f, (u, v) => U(CoreC + Dir(u * Math.PI * 2) * (HallR - 3f), base0 + y - 0.35 + 0.4 * v), p => U(CoreC, p.y) - p, (_, _) => brass);
                var rail = new List<Vector3>();
                for (int k = 0; k <= 60; k++)
                {
                    rail.Add(U(CoreC + Dir(k * Math.PI / 30) * (HallR - 2.9f), base0 + y + 1.05));
                    if (k % 2 == 0)
                        m.Pipe(new[] { U(CoreC + Dir(k * Math.PI / 30) * (HallR - 2.9f), base0 + y), rail[^1] }, 0.05f, brass, 4);
                }
                m.Pipe(rail, 0.07f, brass, 5);
            }
            m.Sheet(48, 5, 40, 6, (u, v) => U(CoreC + Dir(u * Math.PI * 2) * Mathf.Lerp(5f, HallR, v), base0 + HallHigh), _ => Vector3.down, (_, _) => slate * 0.7f);
            // the core: a stepped foot, eight curved claws, three hoops turning, and the thing itself
            foreach (var (r0, y0, r1, y1, tint) in new[] { (8.25f, 0f, 8.25f, 1.6f, brass), (8.25f, 1.6f, 7.6f, 1.6f, steel), (7.6f, 1.6f, 7.0f, 3.6f, slate), (7.0f, 3.6f, 4.6f, 3.9f, steel), (4.6f, 3.9f, 4.0f, 5.2f, brass) })
                m.Sheet(40, 1, 14, 0.5f, (u, v) => U(CoreC + Dir(u * Math.PI * 2) * Mathf.Lerp(r0, r1, v), base0 + Mathf.Lerp(y0, y1, v)), p => p - U(CoreC, p.y) + Vector3.up * 2, (_, _) => tint);
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 4 + 0.2;
                var claw = new List<Vector3>();
                for (int q = 0; q <= 12; q++)
                {
                    float t = q / 12f;
                    claw.Add(U(CoreC + Dir(a) * (4.4f + 4.4f * Mathf.Sin(t * Mathf.PI)), base0 + 3.6 + t * 32.5));
                }
                m.Pipe(claw, 0.34f, k % 2 == 0 ? steel : brass, 7);
                for (int q = 2; q < 11; q += 2)
                    Tube("hall", new Color(0.4f, 2.0f, 1.7f), claw[q] + (U(CoreC, claw[q].y) - claw[q]).normalized * 0.38f, claw[q + 1] + (U(CoreC, claw[q + 1].y) - claw[q + 1]).normalized * 0.38f, 0.08f);
            }
            // cables as thick as a man from the galleries to the top
            for (int k = 0; k < 6; k++)
            {
                double a = k * Math.PI / 3 + 0.6;
                var cable = new List<Vector3>();
                for (int q = 0; q <= 10; q++)
                {
                    float t = q / 10f;
                    cable.Add(U(CoreC + Dir(a + t * 0.3) * Mathf.Lerp(HallR - 0.5f, 3.5f, t), base0 + 33.5 - 5.0 * Math.Sin(t * Math.PI) + 3 * t));
                }
                m.Pipe(cable, 0.32f, new Color(0.24f, 0.24f, 0.28f), 6);
            }
            m.Commit(Root, "reactor hall", _wall);
            _plasma = Mats.Unlit(new Color(0.75f, 2.6f, 2.3f), "star_plasma");
            _plasma.SetTexture("_BaseMap", Ripples());
            var p1 = new RockMesh();
            Sheath(p1, 2.3f, 1f, base0);
            _plasmaBody = p1.Commit(Root, "plasma", _plasma, false)?.GetComponent<Renderer>();
            var haze = Mats.Unlit(new Color(0.22f, 0.95f, 0.9f, 0.3f), "star_haze", true, true);
            haze.SetTexture("_BaseMap", Ripples());
            var p2 = new RockMesh();
            Sheath(p2, 3.1f, 0.6f, base0);
            p2.Commit(Root, "haze", haze, false);
            _haze = haze;
            foreach (var (r, y, tint) in new[] { (6.6f, 12.0, C.Gold), (7.6f, 20.0, C.Silver), (6.6f, 28.0, C.Gold) })
            {
                var g = Node("hoop");
                g.localPosition = U(CoreC, base0 + y);
                var t = new ToyMesh();
                const int K = 28;
                for (int k = 0; k < K; k++)
                {
                    float a = k * Mathf.PI * 2f / K, b = (k + 1) * Mathf.PI * 2f / K;
                    t.Rod(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r, new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * r, 0.3f, k % 7 == 0 ? C.Cold : tint, 6);
                }
                t.Put(g, "hoop", false);
                _hoops.Add(g);
            }
        }

        Material? _haze;

        /// <summary>The plasma: a waisted column from the core's foot to its head.</summary>
        void Sheath(RockMesh m, float r, float swell, double y0)
        {
            const int Nu = 20, Nv = 18;
            for (int j = 0; j < Nv; j++)
                for (int i = 0; i < Nu; i++)
                {
                    Vector3 P(int a, int b)
                    {
                        float t = (float)b / Nv, q = r * (0.75f + swell * 0.5f * Mathf.Sin(t * Mathf.PI) + 0.12f * Mathf.Sin(t * 19f));
                        return U(CoreC + V(Math.Cos(a * Math.PI * 2 / Nu), Math.Sin(a * Math.PI * 2 / Nu)) * q, y0 + 4.8 + t * 32);
                    }
                    var mid = (P(i, j) + P(i + 1, j + 1)) * 0.5f;
                    m.Quad(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1), mid - U(CoreC, mid.y), 7f);
                }
        }
    }
}
