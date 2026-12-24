using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Round Mount Kaboom's valley (visual only, made in code): three ranges of ridges one behind the other, each paler in
    /// the haze, lava running down some of them; the ragged shores of the lava pools in the open (Core's pools are
    /// rectangles; nothing but looks is changed); the start's grandstands in basalt and iron with a crowd in them; a
    /// picture-only warning sign.
    /// </summary>
    public sealed partial class VolcanoView
    {
        // ------------------------------------------------------------------ the ranges

        const int RidgeN = 132;

        /// <summary>A point of range k: a round the valley (0..RidgeN), row 0 (its foot) .. 4 (its crest).</summary>
        Vector3 RidgeAt(int k, float a, int row)
        {
            var e = K.Extent().Grow((float)K.Margin);
            var c = e.GetCenter();
            float grow = k == 0 ? 0.93f : k == 1 ? 1.3f : 1.8f, high = k == 0 ? 15f : k == 1 ? 36f : 66f, deep = k == 0 ? 16f : k == 1 ? 34f : 60f;
            float t = a / RidgeN * Mathf.PI * 2f, ct = Mathf.Cos(t), st = Mathf.Sin(t);
            // (a rounded rectangle, the ground's own shape, so its straight edge never shows)
            float q = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(ct), 4f) + Mathf.Pow(Mathf.Abs(st), 4f), 0.25f);
            var dir = new Vec2(ct * q * e.Size.X * 0.5f, st * q * e.Size.Y * 0.5f);
            var o = Vec2.Normalize(dir);
            int i = Mathf.RoundToInt(a) % RidgeN;
            // the skyline: broad massifs, sharp peaks on them, saddles between
            float broad = 0.62f + 0.24f * Mathf.Sin(t * (3 + k) + k * 2.1f) + 0.2f * Mathf.Sin(t * (7 + 2 * k) + k);
            float saw = Mathf.Abs(Mathf.Repeat(a / (5f + k) + 0.37f * k, 1f) - 0.5f) * 2f;
            float h = high * Mathf.Max(0.3f, broad) * (0.62f + 0.6f * (1f - saw) + 0.22f * (RockMesh.Hash(i, 1, 2001 + k) - 0.5f));
            float f = row / 4f;
            float y = row == 0 ? -7f : h * Mathf.Pow(f, 1.25f) * (row == 4 ? 1f : 0.86f + 0.28f * RockMesh.Hash(i, row, 2011 + k));
            float back = deep * (0.75f * f + 0.18f * (RockMesh.Hash(i, row + 7, 2021 + k) - 0.5f)) + (row < 4 ? saw * deep * 0.2f * f : 0f);
            return U(c + dir * grow + o * back, y);
        }

        void Valley()
        {
            if (!Draws)
                return;
            // each range takes on the sky as it gets further (its own glow stands in for the haze between them)
            var cols = new[] { new Color(0.72f, 0.5f, 0.52f), new Color(0.55f, 0.36f, 0.4f), new Color(0.4f, 0.26f, 0.28f) };
            var haze = new[] { new Color(0.012f, 0.004f, 0.007f), new Color(0.055f, 0.016f, 0.017f), new Color(0.15f, 0.042f, 0.022f) };
            var melt = Flowing("kaboom_far_lava", 1.5f, 0.35f, 1.5f, 0.3f, 3f);
            for (int k = 0; k < 3; k++)
            {
                var mat = Rocky(cols[k], "kaboom_ridge_" + k);
                Mats.Glow(mat, haze[k]);
                for (int i0 = 0; i0 < RidgeN; i0 += 12)
                {
                    var m = new RockMesh();
                    for (int i = i0; i < i0 + 12; i++)
                        for (int j = 0; j < 4; j++)
                        {
                            var p = RidgeAt(k, i, j);
                            m.Quad(p, RidgeAt(k, i + 1, j), RidgeAt(k, i + 1, j + 1), RidgeAt(k, i, j + 1), U(K.Extent().GetCenter(), 30f) - p, k == 0 ? 14f : k == 1 ? 26f : 48f);
                        }
                    m.Commit(Root, "ridge", mat, false);
                }
                if (k == 2)
                    continue;
                // lava down some of the peaks, over the rock's own faces
                var lava = new RockMesh();
                for (int n = 0; n < (k == 0 ? 11 : 13); n++)
                {
                    float a0 = (n + 0.2f + 0.6f * RockMesh.Hash(n, k, 2031)) * RidgeN / (k == 0 ? 11f : 13f), wide = (k == 0 ? 0.8f : 1.7f) * (0.7f + 0.5f * RockMesh.Hash(n, k, 2041));
                    int kk = k;
                    int peak = Mathf.RoundToInt(a0);
                    var side = (RidgeAt(kk, peak + 1, 2) - RidgeAt(kk, peak - 1, 2)).normalized;
                    var outward = Vector3.Cross(side, Vector3.up).normalized;
                    var toMid = U(K.Extent().GetCenter(), 0f) - RidgeAt(kk, peak, 2);
                    if (Vector3.Dot(outward, toMid) < 0f)
                        outward = -outward;
                    lava.Sheet(5, 25, wide * 2f, k == 0 ? 24f : 60f, (u, v) =>
                    {
                        float f = (1f - v) * 4f;
                        int j = Mathf.Min(3, (int)f);
                        var p = Vector3.Lerp(RidgeAt(kk, peak, j), RidgeAt(kk, peak, j + 1), f - j);
                        return p + side * ((u - 0.5f) * 2f * wide * (0.35f + 1.1f * v) + wide * (0.7f * Mathf.Sin(v * 5f + peak) + 0.25f * Mathf.Sin(v * 17f + peak))) + outward * (kk == 0 ? 1.6f : 3.6f) + Vector3.up * (kk == 0 ? 0.6f : 1.4f);
                    }, (u, v) => 1.6f - 2.3f * Mathf.Abs(u - 0.5f) - Mathf.Max(0f, 0.08f - v) * 8f);
                }
                lava.Commit(Root, "ridge lava", melt, false);
            }
        }

        // ------------------------------------------------------------------ the pools in the open

        /// <summary>Each open pool's shore: a bank of cooled crust sloping in from the hole's straight edges to a ragged,
        /// rounded shoreline just over the lava, slabs heaped along it, plates of crust adrift inside. Not solid (as the hole
        /// is: a kart that gets there goes in).</summary>
        void Shores()
        {
            if (!Draws)
                return;
            var crust = Rocky(new Color(0.5f, 0.34f, 0.33f), "kaboom_crust_bank");
            Mats.Glow(crust, new Color(0.03f, 0.008f, 0.004f));
            int id = 0;
            foreach (var r in Water)
            {
                id++;
                if (Vec2.Distance(r.GetCenter(), Mid) < 24f || Math.Min(r.Size.X, r.Size.Y) < 8f)
                    continue;   // (the lake has its own bank; the channel stays the ramp's straight cut)
                var c = r.GetCenter();
                float hx = r.Size.X * 0.5f, hz = r.Size.Y * 0.5f;
                const int N = 64;
                Vec2 Edge(int i) { float t = i * Mathf.PI * 2f / N, x = Mathf.Cos(t), z = Mathf.Sin(t), m = Mathf.Max(Mathf.Abs(x) / hx, Mathf.Abs(z) / hz); return new Vec2(x / m, z / m); }
                float Wave(int i, int s) => 0.5f + 0.28f * Mathf.Sin(i * Mathf.PI * 2f / N * 3f + s + id) + 0.22f * Mathf.Sin(i * Mathf.PI * 2f / N * 7f + 2f * s + id);
                Vec2 In(int i, float more)
                {
                    float t = i * Mathf.PI * 2f / N, x = Mathf.Cos(t), z = Mathf.Sin(t);
                    // (a rounded shape inside the hole, bays and spits on it)
                    float q = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(x) / hx, 3.6f) + Mathf.Pow(Mathf.Abs(z) / hz, 3.6f), 1f / 3.6f);
                    return new Vec2(x, z) * (q * (0.98f - 0.15f * Wave(i, 1) - 0.05f * RockMesh.Hash(i % N, id, 2101)) - more);
                }
                var bank = new RockMesh();
                var hot = new RockMesh();
                for (int i = 0; i < N; i++)
                {
                    int n = (i + 1) % N;
                    Vector3 Out(int k) { var p = Edge(k); return U(c + p * (1f + (0.3f + 1.5f * Wave(k, 4) + 0.8f * RockMesh.Hash(k % N, id, 2106)) / p.Length()), 0.03f); }
                    Vector3 Rim(int k) => U(c + Edge(k) * 0.995f, 0.1f + 0.25f * RockMesh.Hash(k, id, 2111));
                    Vector3 Low(int k) => U(c + In(k, 0f), -0.95f - 0.15f * RockMesh.Hash(k, id, 2121));
                    Vector3 Foot(int k) => U(c + In(k, 0.25f), -1.6f);
                    bank.Quad(Out(i), Out(n), Rim(n), Rim(i), Vector3.up, 5f);
                    bank.Quad(Rim(i), Rim(n), Low(n), Low(i), Vector3.up, 5f);
                    bank.Quad(Low(i), Low(n), Foot(n), Foot(i), U(c, 3f) - Low(i), 5f);
                    // slabs on the shore
                    if (RockMesh.Hash(i, id, 2132) > 0.5f)
                        bank.Butte(U(c + Edge(i) * (1f + 0.06f * RockMesh.Hash(i, id, 2142)), -0.2f), 0.9f + 1.3f * RockMesh.Hash(i, id, 2152), 0.7f + 0.5f * RockMesh.Hash(i, id, 2153), 0.6f + 0.8f * RockMesh.Hash(i, id, 2162), i * 77f, 2370 + i + id * 70, 7, 0.7f);
                    if (RockMesh.Hash(i, id, 2131) > 0.45f)
                        bank.Butte(U(c + In(i, -0.7f - 0.6f * RockMesh.Hash(i, id, 2141)), -0.9f), 0.7f + 0.8f * RockMesh.Hash(i, id, 2151), 0.6f, 0.75f + 0.8f * RockMesh.Hash(i, id, 2161), i * 50f, 2170 + i + id * 70, 6, 0.75f);
                }
                // the hot line where the lava works at the bank
                hot.Sheet(N + 1, 4, 80f, 1.4f, (u, v) => U(c + In(Mathf.RoundToInt(u * N) % N, -0.15f + 1.3f * v), -1.12f), (u, v) => 1.35f - 1.1f * v);
                hot.Commit(Root, "pool shoreline", _lava, false);
                // plates of crust adrift
                for (int i = 0; i < (int)(hx * hz * 0.05f); i++)
                {
                    float a = i * 2.4f + id, d = 0.25f + 0.5f * RockMesh.Hash(i, id, 2181);
                    var p = c + new Vec2(Mathf.Cos(a) * hx * d, Mathf.Sin(a) * hz * d);
                    bank.Butte(U(p, -1.24f), 0.6f + 1.1f * RockMesh.Hash(i, id, 2191), 0.5f + 0.7f * RockMesh.Hash(i, id, 2201), 0.2f, a * 57f, 2210 + i, 7, 0.9f);
                }
                bank.Commit(Root, "pool bank", crust, false);
            }
        }

        // ------------------------------------------------------------------ the start

        /// <summary>The grandstands: basalt steps in an iron frame, braziers at their ends, a crowd (the same spots as the kit's).</summary>
        protected override void Stands()
        {
            if (!Draws)
                return;
            var iron = Mats.Lit(new Color(0.13f, 0.11f, 0.12f), "kaboom_iron");
            iron.SetFloat("_Metallic", 0.4f);
            var shirts = new[] { new Color(0.5f, 0.12f, 0.1f), new Color(0.6f, 0.36f, 0.1f), new Color(0.2f, 0.2f, 0.42f), new Color(0.18f, 0.32f, 0.3f) };
            foreach (int side in new[] { -1, 1 })
            {
                var c = V(side * (W * 0.5 + 9.0 + 6.0), 24.0);
                if (!SpotOk(c, 5.0))
                    continue;
                // back: how far from the road's side of the stand; along: up the track
                Vec2 At(double back, double along) => c + V(side * (back - 3.6), along);
                var steps = new RockMesh();
                var frame = new RockMesh();
                void Block(RockMesh m, double b0, double b1, double a0, double a1, double y0, double y1, float tile)
                {
                    Vector3 P(double b, double a, double y) => U(At(b, a), y);
                    var mid = P((b0 + b1) * 0.5, (a0 + a1) * 0.5, (y0 + y1) * 0.5);
                    void F(Vector3 a, Vector3 b, Vector3 d, Vector3 e) => m.Quad(a, b, d, e, (a + d) * 0.5f - mid, tile);
                    F(P(b0, a0, y1), P(b1, a0, y1), P(b1, a1, y1), P(b0, a1, y1));
                    F(P(b0, a0, y0), P(b0, a1, y0), P(b0, a1, y1), P(b0, a0, y1));
                    F(P(b1, a0, y0), P(b1, a1, y0), P(b1, a1, y1), P(b1, a0, y1));
                    F(P(b0, a0, y0), P(b1, a0, y0), P(b1, a0, y1), P(b0, a0, y1));
                    F(P(b0, a1, y0), P(b1, a1, y0), P(b1, a1, y1), P(b0, a1, y1));
                }
                const int Rows = 5;
                for (int k = 0; k < Rows; k++)
                    Block(steps, k * 1.35, Rows * 1.35 + 0.8, -10.0 + 0.25 * k, 10.0 - 0.25 * k, k == 0 ? 0.0 : 0.6 * k, 0.6 * (k + 1), 4f);
                steps.Commit(Root, "stand", Rocky(new Color(0.6f, 0.47f, 0.46f), "kaboom_stand"));
                // iron: posts, a roof of plates, a rail
                foreach (double a in new[] { -10.2, -3.4, 3.4, 10.2 })
                {
                    Block(frame, 7.2, 7.5, a - 0.15, a + 0.15, 0.0, 7.4, 3f);
                    Block(frame, 1.2, 1.45, a - 0.1, a + 0.1, 0.6, 6.3, 3f);
                }
                Block(frame, -0.1, 0.05, -10.0, 10.0, 1.35, 1.5, 3f);
                for (int k = 0; k < 7; k++)
                {
                    double a0 = -10.8 + k * 3.1;
                    frame.Quad(U(At(0.2, a0), 6.1f), U(At(0.2, a0 + 2.9), 6.1f), U(At(8.0, a0 + 2.9), 7.6f), U(At(8.0, a0), 7.6f), Vector3.up, 3f);
                    frame.Quad(U(At(0.2, a0), 6.0f), U(At(0.2, a0 + 2.9), 6.0f), U(At(8.0, a0 + 2.9), 7.5f), U(At(8.0, a0), 7.5f), Vector3.down, 3f);
                    // teeth along its front edge
                    frame.Spike(U(At(0.25, a0 + 0.75), 6.1f), 0.28f, -0.9f, 2400 + k, 5);
                    frame.Spike(U(At(0.25, a0 + 2.2), 6.1f), 0.28f, -0.9f, 2420 + k, 5);
                }
                frame.Commit(Root, "stand iron", iron);
                // the crowd: a body and a head each, by the colour of their shirts
                var crowd = new RockMesh[shirts.Length];
                for (int k = 0; k < crowd.Length; k++)
                    crowd[k] = new RockMesh();
                var heads = new RockMesh();
                int n = 0;
                for (int k = 0; k < Rows; k++)
                    for (double a = -9.0 + 0.3 * k; a < 9.0; a += 0.95)
                    {
                        n++;
                        if (RockMesh.Hash(n, side + 2, 2501) < 0.22f)
                            continue;
                        var p = At(k * 1.35 + 0.75, a + 0.3 * RockMesh.Hash(n, 5, 2501));
                        float y = 0.6f * (k + 1), h = 0.72f + 0.25f * RockMesh.Hash(n, 6, 2501);
                        var m = crowd[(int)(RockMesh.Hash(n, 7, 2501) * 3.99f)];
                        m.Butte(U(p, y), 0.24f, 0.29f, h * 0.72f, 0f, 2510 + n, 7, 0.95f);
                        if (n % 3 == 0)   // (arms up)
                            foreach (float s in new[] { -1f, 1f })
                                m.Spike(U(p + V(0, 0.3 * s), y + h * 0.6f), 0.09f, 0.8f, n, 4);
                        heads.Blob(U(p, y + h * 0.72f + 0.24f), 0.21f);
                    }
                for (int k = 0; k < crowd.Length; k++)
                    if (crowd[k].Commit(Root, "crowd", Mats.Lit(shirts[k], "kaboom_crowd"), false) is GameObject g)
                        _crowd.Add((g.transform, k * 1.7f + side));
                heads.Commit(Root, "crowd heads", Mats.Lit(new Color(0.62f, 0.43f, 0.34f), "kaboom_heads"), false);
                foreach (double a in new[] { -7.0, 7.0 })
                    Lights.Omni(Root, W3(At(3.2, a), 5.2), Col(1.0, 0.7, 0.45), 16.0, 17.0);
                foreach (double a in new[] { -11.6, 11.6 })
                    if (Model("kart/volcano/brazier_a", W3(At(0.8, a)), V3(0, 1.7, 0), 0.0) != null)
                        Fx("embers", W3(At(0.8, a), 1.7), 0.35f);
            }
        }

        readonly List<(Transform T, float Ph)> _crowd = new List<(Transform, float)>();

        /// <summary>The crowd bobs, and jumps when the mountain blows.</summary>
        void CrowdFrame(float now, float blast)
        {
            foreach (var (t, ph) in _crowd)
                t.localPosition = Vector3.up * (0.05f + 0.16f * blast) * Mathf.Abs(Mathf.Sin(Beat(t, now, 3.2f + 2.5f * blast) + ph));
        }

        /// <summary>A warning by the straight, a picture and no words: a yellow triangle on an iron post, an erupting mountain
        /// on it, both sides.</summary>
        void WarningSign(Vec2 p, Vec2 face)
        {
            if (!SpotOk(p, 1.2))
                return;
            Claim(p, 1.2);
            var post = Cyl(0.1, 2.05, W3(p, 1.025), Col(0.13, 0.11, 0.12));
            if (!Draws || post == null)
                return;
            var rt = new Vec2(face.Y, -face.X);
            var rim = new RockMesh();
            var plate = new RockMesh();
            var ink = new RockMesh();
            var fire = new RockMesh();
            foreach (int back in new[] { 1, -1 })
            {
                var f = U(face * back) - U(Vec2.Zero);
                // (x across the sign, y up from its foot, out = how far off its middle)
                Vector3 P(double x, double y, double o) => U(p + rt * (float)x + face * (float)(back * o), 2.0 + y);
                void Tri(RockMesh m, double o, params double[] c) => m.Tri(P(c[0], c[1], o), P(c[2], c[3], o), P(c[4], c[5], o), f, 3f);
                Tri(rim, 0.05, -1.35, 0.0, 1.35, 0.0, 0.0, 2.3);
                Tri(plate, 0.06, -1.12, 0.13, 1.12, 0.13, 0.0, 2.05);
                Tri(ink, 0.07, -0.68, 0.3, 0.68, 0.3, 0.17, 1.0);
                Tri(ink, 0.07, -0.68, 0.3, 0.17, 1.0, -0.17, 1.0);
                // what comes out of it: three jets, and two bombs flying
                foreach (var (x0, x1, h) in new[] { (-0.1, -0.3, 1.38), (0.0, 0.02, 1.62), (0.1, 0.32, 1.36) })
                    Tri(fire, 0.07, x0 - 0.06, 1.04, x0 + 0.06, 1.04, x1, h);
                foreach (var (x, y) in new[] { (-0.5, 1.0), (0.52, 0.94) })
                {
                    Tri(fire, 0.07, x - 0.08, y, x, y - 0.09, x + 0.08, y);
                    Tri(fire, 0.07, x - 0.08, y, x + 0.08, y, x, y + 0.09);
                }
            }
            rim.Commit(Root, "warning rim", Mats.Lit(new Color(0.06f, 0.05f, 0.05f), "kaboom_sign_rim"));
            plate.Commit(Root, "warning plate", Mats.Glowing(new Color(0.95f, 0.72f, 0.12f), new Color(0.42f, 0.3f, 0.03f), "kaboom_sign"), false);
            ink.Commit(Root, "warning mountain", Mats.Lit(new Color(0.05f, 0.04f, 0.04f), "kaboom_sign_ink"), false);
            fire.Commit(Root, "warning fire", Mats.Glowing(new Color(0.7f, 0.05f, 0.02f), new Color(0.3f, 0.01f, 0.0f), "kaboom_sign_fire"), false);
        }
    }
}
