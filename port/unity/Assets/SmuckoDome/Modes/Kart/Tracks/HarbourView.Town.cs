using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The town: crooked timber houses up the tavern street and over the hill behind it, the tavern, the warehouses, the quay with its
    /// crane, boats and stacked cargo, washing and lanterns strung over the road, inn signs carved to a shape (no words anywhere).</summary>
    public sealed partial class HarbourView
    {
        /// <summary>One block's meshes (a block: a few buildings near each other).</summary>
        sealed class Chunk
        {
            public readonly WildMesh M = new WildMesh();
            public readonly RockMesh Pane = new RockMesh(), Lamp = new RockMesh();
        }

        readonly Dictionary<int, Chunk> _chunks = new Dictionary<int, Chunk>();

        Chunk ChunkAt(Vec2 p)
        {
            int k = (int)Math.Floor(p.X / 26.0) * 1000 + (int)Math.Floor(p.Y / 26.0);
            return _chunks.TryGetValue(k, out var c) ? c : _chunks[k] = new Chunk();
        }

        // ------------------------------------------------------------------ parts

        /// <summary>A barrel standing on `at` (rot: about its foot).</summary>
        static void Barrel(WildMesh m, Vector3 at, Quaternion rot, float r, float h, int seed, S wood = S.Plank)
        {
            var keep = m.At;
            m.At = keep * Matrix4x4.TRS(at, rot, Vector3.one);
            float t = 0.12f * Hs(seed, 1, 9941);
            m.Limb(Vector3.zero, Vector3.up * h * 0.28f, r * 0.82f, r * 0.98f, wood, 12, seed, 0f, false, 0.25f + t, 0.45f + t).Limb(Vector3.up * h * 0.28f, Vector3.up * h * 0.72f, r * 0.98f, r * 0.98f, wood, 12, seed, 0f, false, 0.45f + t, 0.55f + t)
                .Limb(Vector3.up * h * 0.72f, Vector3.up * h, r * 0.98f, r * 0.82f, wood, 12, seed, 0f, true, 0.55f + t, 0.65f + t);
            foreach (float f in new[] { 0.07f, 0.3f, 0.7f, 0.93f })
            {
                float w = f < 0.2f || f > 0.8f ? 0.87f : 1f;
                m.Limb(Vector3.up * h * (f - 0.03f), Vector3.up * h * (f + 0.03f), r * w * 1.03f, r * w * 1.03f, S.Tar, 12, 0, 0, false, 0.8f, 0.9f);
            }
            m.At = keep;
        }

        static void Crate(WildMesh m, Vector3 at, float yaw, float size, int seed)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            float t = 0.4f + 0.25f * Hs(seed, 2, 9942);
            m.Box(at + Vector3.up * size * 0.5f, Vector3.one * size * 0.94f, S.Plank, q, t);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    m.Box(at + q * new Vector3(x * size * 0.46f, size * 0.5f, z * size * 0.46f), new Vector3(size * 0.12f, size, size * 0.12f), S.Plank, q, t + 0.2f);
            foreach (float y in new[] { 0.06f, 0.94f })
                foreach (float x in new[] { -1f, 1f })
                    m.Box(at + q * new Vector3(x * size * 0.47f, size * y, 0), new Vector3(size * 0.1f, size * 0.12f, size), S.Plank, q, t + 0.2f).Box(at + q * new Vector3(0, size * y, x * size * 0.47f), new Vector3(size, size * 0.12f, size * 0.1f), S.Plank, q, t + 0.2f);
        }

        static void Sack(WildMesh m, Vector3 at, float r, int seed) => m.Blob(at + Vector3.up * r * 0.6f, new Vector3(r, r * 0.75f, r * 0.8f), S.Rope, seed, 0.14f, 0.2f, 0.95f, null, 8, 5).Limb(at + Vector3.up * r * 1.2f, at + Vector3.up * r * 1.65f, r * 0.2f, r * 0.34f, S.Rope, 6);

        /// <summary>A coil of rope lying flat.</summary>
        static void Coil(WildMesh m, Vector3 at, float r)
        {
            for (int q = 0; q < 3; q++)
                for (int k = 0; k < 10; k++)
                {
                    float a = k * 0.6283f, b = a + 0.6283f, rr = r * (1f - 0.12f * q);
                    m.Limb(at + new Vector3(Mathf.Cos(a) * rr, 0.08f + 0.13f * q, Mathf.Sin(a) * rr), at + new Vector3(Mathf.Cos(b) * rr, 0.08f + 0.13f * q, Mathf.Sin(b) * rr), 0.08f, 0.08f, S.Rope, 5, 0, 0, false, 0.4f, 0.8f);
                }
        }

        /// <summary>A rowing boat, its keel at `at`, along +z.</summary>
        static void RowBoat(WildMesh m, Vector3 at, Quaternion rot, float len, S paint, bool oars = true)
        {
            var keep = m.At;
            m.At = keep * Matrix4x4.TRS(at, rot, Vector3.one);
            const int N = 9;
            float hw = len * 0.19f, h = len * 0.17f;
            float Wd(float f) => hw * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(f * 2f - 0.86f) / 1.14f, 2.6f)), 0.7f);
            float Up(float f) => h * (1f + 0.35f * Mathf.Pow(Mathf.Abs(f * 2f - 1f), 2.5f));
            for (int i = 0; i < N; i++)
            {
                float f0 = (float)i / N, f1 = (i + 1f) / N, z0 = (f0 - 0.5f) * len, z1 = (f1 - 0.5f) * len;
                foreach (float x in new[] { -1f, 1f })
                {
                    Vector3 a = new Vector3(0, 0.03f, z0), b = new Vector3(0, 0.03f, z1), c = new Vector3(x * Wd(f1) * 0.82f, Up(f1) * 0.45f, z1), d = new Vector3(x * Wd(f0) * 0.82f, Up(f0) * 0.45f, z0), e = new Vector3(x * Wd(f1), Up(f1), z1), g = new Vector3(x * Wd(f0), Up(f0), z0);
                    m.Quad(a, b, c, d, new Vector3(x, -1, 0), paint, 0.2f, 0.4f).Quad(d, c, e, g, new Vector3(x, 0, 0), paint, 0.45f, 0.65f);
                    m.Quad(a + Vector3.up * 0.06f, b + Vector3.up * 0.06f, c + new Vector3(-x * 0.05f, 0.05f, 0), d + new Vector3(-x * 0.05f, 0.05f, 0), new Vector3(-x, 1, 0), S.Plank, 0.35f, 0.5f).Quad(d - new Vector3(x * 0.05f, 0, 0), c - new Vector3(x * 0.05f, 0, 0), e - new Vector3(x * 0.05f, 0, 0), g - new Vector3(x * 0.05f, 0, 0), new Vector3(-x, 0.4f, 0), S.Plank, 0.4f, 0.6f);
                    m.Limb(g, e, 0.05f, 0.05f, S.Trim, 5, 0, 0, false, 0.5f, 0.6f);
                }
            }
            foreach (float z in new[] { -0.22f, 0.05f, 0.28f })
                m.Box(new Vector3(0, h * 0.68f, z * len), new Vector3(Wd(z + 0.5f) * 1.85f, 0.06f, 0.3f), S.Plank, null, 0.6f);
            if (oars)
                foreach (float x in new[] { -1f, 1f })
                    m.Limb(new Vector3(x * hw * 0.3f, h * 1.1f, -len * 0.2f), new Vector3(x * hw * 0.7f, h * 1.15f, len * 0.36f), 0.035f, 0.035f, S.Trim, 5).Box(new Vector3(x * hw * 0.74f, h * 1.15f, len * 0.42f), new Vector3(0.2f, 0.04f, len * 0.13f), S.Trim, Quaternion.Euler(0, x * 7f, 0), 0.6f);
            m.At = keep;
        }

        /// <summary>A sloping roof of tiles in ragged courses between its eaves (a, b) and its ridge (d, c).</summary>
        static void Tiles(WildMesh m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, S s, int seed, int rows = 7)
        {
            var n = Vector3.Cross(b - a, d - a).normalized;
            if (n.y < 0f)
                n = -n;
            int cols = Math.Max(3, (int)(Vector3.Distance(a, b) / 0.75f));
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    float u0 = (i + (j % 2) * 0.5f - 0.25f) / cols, u1 = u0 + 0.97f / cols, v0 = (float)j / rows, v1 = Mathf.Min(1f, (j + 1.3f) / rows), rag = 0.04f * Hs(i, j, seed);
                    u0 = Mathf.Clamp01(u0); u1 = Mathf.Clamp01(u1);
                    if (u1 - u0 < 0.01f)
                        continue;
                    Vector3 P(float u, float v, float o) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), v) + n * o;
                    float t = 0.32f + 0.42f * Hs(i, j, seed + 1);
                    var ss = Hs(i, j, seed + 2) < 0.05f ? S.Olive : s;
                    m.Quad(P(u0, v0 - rag, 0.13f), P(u1, v0 - rag, 0.13f), P(u1, v1, 0.02f), P(u0, v1, 0.02f), n, ss, t, t + 0.12f);
                    m.Quad(P(u0, v0 - rag, 0.13f), P(u1, v0 - rag, 0.13f), P(u1, v0 - rag, -0.02f), P(u0, v0 - rag, -0.02f), Vector3.Lerp(a, b, 0.5f) - Vector3.Lerp(d, c, 0.5f), ss, 0.1f, 0.2f);
                }
        }

        enum Sign { Mug, Fish, Anchor, Boot, Bottle, Skull, Wheel, Crab }

        /// <summary>An inn's sign: an iron arm out of the wall, a shape carved and painted hanging from it (both faces).</summary>
        static void HangingSign(WildMesh m, Vector3 wall, Vector3 o, Sign kind)
        {
            var r = Vector3.Cross(Vector3.up, o).normalized;
            m.Limb(wall, wall + o * 1.7f, 0.06f, 0.05f, S.Tar, 5).Limb(wall - Vector3.up * 0.7f, wall + o * 0.9f, 0.04f, 0.04f, S.Tar, 5);
            var c = wall + o * 1.05f - Vector3.up * 1.0f;
            foreach (float x in new[] { -0.4f, 0.4f })
                m.Limb(c + o * x + Vector3.up * 0.55f, c + o * x + Vector3.up * 1.0f, 0.02f, 0.02f, S.Tar, 4);
            var q = Quaternion.LookRotation(r, Vector3.up);   // (its local x: out of the wall, so it's read along the street)
            void B(float x, float y, float w, float h, S s, float turn = 0f, float deep = 0.14f) => m.Box(c + q * new Vector3(x, y, 0), new Vector3(w, h, deep), s, q * Quaternion.Euler(0, 0, turn), 0.62f);
            void D(float x, float y, float rad, S s, float deep = 0.15f) => m.Limb(c + q * new Vector3(x, y, -deep * 0.5f), c + q * new Vector3(x, y, deep * 0.5f), rad, rad, s, 14, 0, 0, false, 0.5f, 0.6f).Limb(c + q * new Vector3(x, y, -deep * 0.52f), c + q * new Vector3(x, y, -deep * 0.5f), 0.001f, rad, s, 14, 0, 0, false, 0.7f, 0.7f).Limb(c + q * new Vector3(x, y, deep * 0.5f), c + q * new Vector3(x, y, deep * 0.52f), rad, 0.001f, s, 14, 0, 0, false, 0.7f, 0.7f);
            D(0, 0, 0.72f, S.Tar, 0.1f);
            D(0, 0, 0.64f, kind == Sign.Skull ? S.Paint : kind == Sign.Mug || kind == Sign.Bottle ? S.Canvas2 : kind == Sign.Crab ? S.Canvas3 : S.Slate, 0.12f);
            switch (kind)
            {
                case Sign.Mug: B(-0.06f, -0.08f, 0.42f, 0.5f, S.Ochre); B(0.24f, -0.06f, 0.18f, 0.28f, S.Ochre); B(0.23f, -0.06f, 0.09f, 0.16f, S.Canvas2, 0f, 0.16f); foreach (float x in new[] { -0.2f, -0.06f, 0.08f }) D(x, 0.2f, 0.12f, S.Trim, 0.17f); break;
                case Sign.Fish: B(-0.04f, 0, 0.5f, 0.24f, S.Trim); D(-0.26f, 0, 0.13f, S.Trim, 0.16f); B(0.28f, 0.08f, 0.22f, 0.1f, S.Trim, 40f); B(0.28f, -0.08f, 0.22f, 0.1f, S.Trim, -40f); D(-0.28f, 0.03f, 0.035f, S.Dark, 0.18f); break;
                case Sign.Anchor: B(0, 0, 0.09f, 0.72f, S.Ochre); B(0, 0.2f, 0.4f, 0.08f, S.Ochre); D(0, 0.4f, 0.1f, S.Ochre); B(-0.18f, -0.26f, 0.36f, 0.09f, S.Ochre, -35f); B(0.18f, -0.26f, 0.36f, 0.09f, S.Ochre, 35f); break;
                case Sign.Boot: B(-0.1f, 0.12f, 0.24f, 0.56f, S.Bark); B(0.06f, -0.2f, 0.5f, 0.2f, S.Bark); B(0.06f, -0.32f, 0.52f, 0.06f, S.Ochre); break;
                case Sign.Bottle: B(0, -0.12f, 0.28f, 0.5f, S.Fir); B(0, 0.24f, 0.11f, 0.3f, S.Fir); B(0, 0.4f, 0.13f, 0.08f, S.Ochre); B(0, -0.12f, 0.29f, 0.2f, S.Trim, 0f, 0.16f); break;
                case Sign.Skull: D(0, 0.08f, 0.32f, S.Trim, 0.16f); B(0, -0.26f, 0.32f, 0.2f, S.Trim, 0f, 0.16f); D(-0.13f, 0.08f, 0.09f, S.Dark, 0.18f); D(0.13f, 0.08f, 0.09f, S.Dark, 0.18f); B(0, -0.26f, 0.03f, 0.18f, S.Dark, 0f, 0.18f); break;
                case Sign.Wheel: D(0, 0, 0.36f, S.Plank, 0.15f); D(0, 0, 0.27f, S.Slate, 0.16f); for (int k = 0; k < 4; k++) B(0, 0, 1.0f, 0.06f, S.Plank, 45f * k, 0.17f); D(0, 0, 0.1f, S.Ochre, 0.19f); break;
                default: D(0, -0.05f, 0.3f, S.Paint, 0.16f); foreach (float x in new[] { -1f, 1f }) { B(x * 0.34f, 0.12f, 0.1f, 0.3f, S.Paint, x * -30f); D(x * 0.42f, 0.3f, 0.12f, S.Paint, 0.16f); D(x * 0.1f, 0.26f, 0.05f, S.Trim, 0.17f); } break;
            }
        }

        // ------------------------------------------------------------------ a house

        static readonly S[] Walls = { S.Plaster, S.Rose, S.Plaster, S.Canvas3, S.Plaster, S.Rose };

        /// <summary>A crooked house on lot l (its front at +z): stone below, plaster and timber above, each floor out over the one under it.</summary>
        void House(Lot l, bool plain = false)
        {
            var ch = ChunkAt(l.C);
            var m = ch.M;
            int sd = l.Seed;
            float H1(int k) => Hs(sd, k, 9951);
            float w = (float)l.Wide * 0.5f, dp = (float)l.Deep * 0.5f, lean = (H1(1) - 0.5f) * 0.09f, tip = plain ? 0f : 0.02f + 0.035f * H1(2);
            // (sheared, not turned: its floors stay level)
            var shear = Matrix4x4.identity;
            shear.m01 = lean;
            shear.m21 = tip;
            var at = Frame(l.C, l.Y, l.Face) * shear;
            m.At = at;
            int floors = l.High > 8.6 ? 3 : 2;
            float eave = (float)l.High - 2.2f, fh = eave / floors;
            var wall = Walls[(int)(H1(3) * 5.99f)];
            var beam = H1(4) < 0.7f ? S.Tar : S.Bark;
            bool stone = H1(5) < 0.6f;
            void Beam_(Vector3 a, Vector3 b, float r) => m.Limb(a, b, r, r, beam, 4, 0, 0, false, 0.55f, 0.75f);
            for (int f = 0; f < floors; f++)
            {
                float y0 = f == 0 ? -3f : f * fh, y1 = (f + 1) * fh, o = Mathf.Min(f, 2) * 0.32f, ww = w - 0.05f, z1 = dp - 0.65f + o;
                var s = f == 0 && stone ? S.Rock : wall;
                float t = f == 0 && stone ? 0.55f : 0.62f + 0.1f * H1(6 + f);
                m.Box(new Vector3(0, (y0 + y1) * 0.5f, (z1 - dp) * 0.5f), new Vector3(ww * 2f, y1 - y0, z1 + dp), s, null, t);
                if (plain && f > 0)
                    continue;
                // timbers over the plaster
                foreach (float y in new[] { Mathf.Max(0.1f, f * fh + 0.12f), y1 - 0.1f })
                {
                    m.Box(new Vector3(0, y, z1 + 0.03f), new Vector3(ww * 2f + 0.16f, 0.24f, 0.2f), beam, null, 0.6f);
                    foreach (float x in new[] { -1f, 1f })
                        m.Box(new Vector3(x * ww, y, (z1 - dp) * 0.5f), new Vector3(0.18f, 0.22f, z1 + dp), beam, null, 0.5f);
                }
                if (f > 0)
                    for (int k = 0; k < 6; k++)   // (joist ends under the overhang)
                        m.Box(new Vector3(Mathf.Lerp(-ww + 0.3f, ww - 0.3f, k / 5f), f * fh - 0.08f, z1 + 0.06f), new Vector3(0.18f, 0.2f, 0.3f), beam, null, 0.7f);
                int bays = Math.Max(2, (int)(ww * 2f / 2.6f));
                for (int k = 0; k <= bays; k++)
                {
                    float x = Mathf.Lerp(-ww + 0.1f, ww - 0.1f, (float)k / bays);
                    if (f > 0 || !stone)
                        Beam_(new Vector3(x, f * fh, z1 + 0.04f), new Vector3(x, y1, z1 + 0.04f), 0.13f);
                }
                for (int k = 0; k < bays; k++)
                {
                    float x0 = Mathf.Lerp(-ww + 0.1f, ww - 0.1f, (float)k / bays), x1 = Mathf.Lerp(-ww + 0.1f, ww - 0.1f, (k + 1f) / bays), x = (x0 + x1) * 0.5f;
                    bool door = f == 0 && k == (int)(H1(9) * (bays - 0.01f));
                    if (door)
                    {
                        m.Box(new Vector3(x, 1.12f, z1 + 0.04f), new Vector3(1.15f, 2.3f, 0.12f), H1(10) < 0.5f ? S.Paint : S.Canvas2, null, 0.4f);
                        m.Box(new Vector3(x, 2.36f, z1 + 0.1f), new Vector3(1.6f, 0.22f, 0.3f), beam, null, 0.7f);
                        foreach (float q in new[] { -1f, 1f })
                            m.Box(new Vector3(x + q * 0.68f, 1.15f, z1 + 0.08f), new Vector3(0.2f, 2.4f, 0.24f), beam, null, 0.6f);
                        m.Box(new Vector3(x, 0.08f, z1 + 0.45f), new Vector3(1.6f, 0.24f, 0.8f), S.Rock, null, 0.6f);
                        m.Blob(new Vector3(x + 0.4f, 1.1f, z1 + 0.13f), Vector3.one * 0.06f, S.Ochre, 1, 0, 0.8f, 1f, null, 6, 4);
                        continue;
                    }
                    if (Hs(sd * 10 + f, k, 9952) < 0.78f)
                    {
                        float wy = f * fh + fh * 0.55f, hh = fh * 0.46f, wd = Mathf.Min(1.25f, (x1 - x0) * 0.5f);
                        if (Hs(sd * 10 + f, k, 9953) < 0.72f)
                            Pane(m, ch.Pane, at, new Vector3(x, wy, z1 + 0.1f), wd, hh, beam);
                        else
                            m.Box(new Vector3(x, wy, z1 + 0.05f), new Vector3(wd, hh, 0.1f), S.Slate, null, 0.4f).Box(new Vector3(x, wy, z1 + 0.09f), new Vector3(0.06f, hh, 0.1f), beam).Box(new Vector3(x, wy, z1 + 0.09f), new Vector3(wd, 0.06f, 0.1f), beam);
                        var sc = H1(11) < 0.35f ? S.Paint : H1(11) < 0.7f ? S.Canvas2 : S.Olive;
                        foreach (float q in new[] { -1f, 1f })   // (shutters, thrown open)
                            m.Box(new Vector3(x + q * (wd * 0.5f + 0.26f), wy, z1 + 0.16f), new Vector3(0.42f, hh, 0.07f), sc, Quaternion.Euler(0, q * -22f, 0), 0.55f);
                        if (f > 0 && Hs(sd * 10 + f, k, 9954) < 0.3f)
                        {   // (a box of flowers)
                            m.Box(new Vector3(x, wy - hh * 0.5f - 0.18f, z1 + 0.3f), new Vector3(wd + 0.2f, 0.24f, 0.34f), S.Plank);
                            for (int q = 0; q < 4; q++)
                                m.Blob(new Vector3(x + (q - 1.5f) * wd * 0.3f, wy - hh * 0.5f + 0.04f, z1 + 0.32f), Vector3.one * 0.17f, q % 2 == 0 ? S.Red : S.Fir, q, 0.3f, 0.3f, 1f, null, 6, 4);
                        }
                    }
                    else if (f > 0)
                        Beam_(new Vector3(k % 2 == 0 ? x0 : x1, f * fh + 0.2f, z1 + 0.05f), new Vector3(k % 2 == 0 ? x1 : x0, y1 - 0.2f, z1 + 0.05f), 0.11f);
                }
                if (f > 0)
                {   // (the back: some of it looks over the bay)
                    m.At = at * Matrix4x4.Rotate(Quaternion.Euler(0, 180, 0));
                    for (int k = 0; k <= 3; k++)
                        Beam_(new Vector3(Mathf.Lerp(-ww + 0.1f, ww - 0.1f, k / 3f), f * fh, dp + 0.03f), new Vector3(Mathf.Lerp(-ww + 0.1f, ww - 0.1f, k / 3f), y1, dp + 0.03f), 0.12f);
                    foreach (float y in new[] { f * fh + 0.1f, y1 - 0.1f })
                        Beam_(new Vector3(-ww, y, dp + 0.03f), new Vector3(ww, y, dp + 0.03f), 0.13f);
                    Pane(m, ch.Pane, m.At, new Vector3(0, f * fh + fh * 0.55f, dp + 0.06f), 1.0f, fh * 0.45f, beam);
                    m.At = at;
                }
                foreach (float x in new[] { -1f, 1f })   // (the sides: posts, a brace, a window now and then)
                    for (int k = 0; k <= 3 && (f > 0 || !stone); k++)
                    {
                        float z = Mathf.Lerp(-dp + 0.1f, z1 - 0.1f, k / 3f);
                        Beam_(new Vector3(x * (ww + 0.02f), f * fh, z), new Vector3(x * (ww + 0.02f), y1, z), 0.12f);
                        if (k == 0 || k == 2)
                            Beam_(new Vector3(x * (ww + 0.02f), f * fh + 0.2f, z), new Vector3(x * (ww + 0.02f), y1 - 0.2f, Mathf.Lerp(-dp + 0.1f, z1 - 0.1f, (k + 1f) / 3f)), 0.1f);
                    }
            }
            // the roof: its gable to the street, or its long side
            float o1 = Mathf.Min(floors - 1, 2) * 0.32f, zf = dp - 0.65f + o1 + 0.55f, zb = -dp - 0.35f;
            var tile = H1(12) < 0.55f ? S.Russet : S.Slate;
            bool gable = H1(13) < 0.62f;
            float rise = gable ? w * (0.95f + 0.3f * H1(14)) : dp * 0.95f, top = eave + rise, over = 0.5f, sag = 0.25f;
            if (gable)
            {
                foreach (float x in new[] { -1f, 1f })
                {
                    Vector3 e0 = new Vector3(x * (w + over), eave - over * rise / w, zb), e1 = new Vector3(x * (w + over), eave - over * rise / w, zf), r1 = new Vector3(0, top, zf), r0 = new Vector3(0, top - sag, zb);
                    Tiles(m, e0, e1, r1, r0, tile, sd, plain ? 5 : 7);
                    m.Quad(e0, e1, r1, r0, Vector3.down, S.Bark, 0.2f, 0.3f);
                    Beam_(e1 + new Vector3(0, 0.02f, 0.03f), r1 + new Vector3(0, 0.05f, 0.03f), 0.16f);
                }
                foreach (float z in new[] { zf - 0.5f, zb + 0.35f })
                {
                    m.Tri(new Vector3(-w, eave, z), new Vector3(w, eave, z), new Vector3(0, top - 0.1f, z), new Vector3(0, 0, z), wall, 0.6f, 0.8f);
                    Beam_(new Vector3(-w, eave, z + 0.04f), new Vector3(w, eave, z + 0.04f), 0.15f);
                    Beam_(new Vector3(0, eave, z + 0.04f), new Vector3(0, top - 0.2f, z + 0.04f), 0.13f);
                    Beam_(new Vector3(-w * 0.55f, eave + rise * 0.42f, z + 0.04f), new Vector3(w * 0.55f, eave + rise * 0.42f, z + 0.04f), 0.12f);
                }
                if (rise > 2.4f)
                    Pane(m, ch.Pane, at, new Vector3(0, eave + rise * 0.24f, zf - 0.42f), 0.9f, 1.0f, beam);
            }
            else
            {
                float mid = (zf + zb) * 0.5f;
                foreach (float z in new[] { zf, zb })
                    Tiles(m, new Vector3(-w - over, eave - 0.35f, z), new Vector3(w + over, eave - 0.35f, z), new Vector3(w + over, top, mid), new Vector3(-w - over, top, mid), tile, sd, plain ? 5 : 7);
                foreach (float x in new[] { -1f, 1f })
                {
                    m.Tri(new Vector3(x * w, eave, zb + 0.3f), new Vector3(x * w, eave, zf - 0.5f), new Vector3(x * w, top - 0.1f, mid), new Vector3(x, 0, 0), wall, 0.55f, 0.75f);
                    foreach (float z in new[] { zf, zb })
                        Beam_(new Vector3(x * (w + over), eave - 0.33f, z), new Vector3(x * (w + over), top + 0.05f, mid), 0.14f);
                }
                if (!plain)
                {   // a dormer
                    float z = Mathf.Lerp(zf, mid, 0.32f), y = Mathf.Lerp(eave - 0.35f, top, 0.32f);
                    m.Box(new Vector3(0, y + 0.55f, z - 0.7f), new Vector3(1.5f, 1.5f, 1.9f), wall, null, 0.65f);
                    Pane(m, ch.Pane, at, new Vector3(0, y + 0.55f, z + 0.3f), 0.9f, 1.0f, beam);
                    foreach (float x in new[] { -1f, 1f })
                        Tiles(m, new Vector3(x * 1.1f, y + 1.1f, z + 0.6f), new Vector3(x * 1.1f, y + 1.1f, z - 1.9f), new Vector3(0, y + 2.1f, z - 1.9f), new Vector3(0, y + 2.1f, z + 0.6f), tile, sd + 3, 3);
                }
            }
            // a chimney, a little smoke-black
            float cx = (H1(15) < 0.5f ? -1f : 1f) * w * 0.5f, cz = -dp * 0.35f;
            m.Box(new Vector3(cx, eave + rise * 0.7f, cz), new Vector3(0.8f, rise * 1.3f + 1f, 0.8f), S.Rock, null, 0.5f).Box(new Vector3(cx, eave + rise * 1.35f + 0.5f, cz), new Vector3(1f, 0.25f, 1f), S.Rock, null, 0.35f);
            foreach (float q in new[] { -0.2f, 0.2f })
                m.Limb(new Vector3(cx + q, eave + rise * 1.35f + 0.6f, cz), new Vector3(cx + q, eave + rise * 1.35f + 1.15f, cz), 0.14f, 0.11f, S.Russet, 7);
            m.At = Matrix4x4.identity;
        }

        /// <summary><see cref="Pane"/> on a building's own (sheared) ground, looking out of its front.</summary>
        static void Pane(WildMesh frame, RockMesh glow, Matrix4x4 at, Vector3 p, float w, float h, S trim)
        {
            Vector3 P(float x, float y) => at.MultiplyPoint3x4(p + new Vector3(x, y, 0));
            glow.Quad(P(-w * 0.5f, -h * 0.5f), P(w * 0.5f, -h * 0.5f), P(w * 0.5f, h * 0.5f), P(-w * 0.5f, h * 0.5f), at.MultiplyVector(Vector3.forward), 2f);
            foreach (float s in new[] { -1f, 1f })
                frame.Box(p + new Vector3(s * w * 0.52f, 0, 0.04f), new Vector3(0.12f, h + 0.2f, 0.12f), trim).Box(p + new Vector3(0, s * h * 0.52f, 0.06f), new Vector3(w + 0.3f, 0.13f, 0.18f), trim);
            frame.Box(p + new Vector3(0, 0, 0.03f), new Vector3(0.06f, h, 0.05f), trim).Box(p + new Vector3(0, h * 0.12f, 0.03f), new Vector3(w, 0.06f, 0.05f), trim);
        }

        /// <summary>A warehouse: tarred boards on a stone foot, its long gable to the quay, great doors, a hoist over them.</summary>
        void Warehouse(Lot l)
        {
            var ch = ChunkAt(l.C);
            var m = ch.M;
            int sd = l.Seed;
            float H1(int k) => Hs(sd, k, 9961);
            float w = (float)l.Wide * 0.5f, dp = (float)l.Deep * 0.5f, eave = (float)l.High - 2f, rise = w * 0.8f, top = eave + rise;
            var at = Frame(l.C, l.Y, l.Face);
            m.At = at;
            var board = new[] { S.Bark, S.Plank, S.Paint, S.Canvas2, S.Bark }[(int)(H1(1) * 4.99f)];
            m.Box(new Vector3(0, -0.9f, 0), new Vector3(w * 2f + 0.3f, 4.4f, dp * 2f + 0.3f), S.Rock, null, 0.55f);
            m.Box(new Vector3(0, eave * 0.5f, 0), new Vector3(w * 2f - 0.2f, eave, dp * 2f - 0.2f), board, null, 0.35f);
            foreach (float z in new[] { 1f, -1f })
            {
                int n = (int)(w * 2f / 0.42f);
                for (int k = 0; k < n; k++)
                {
                    float x0 = -w + 2f * w * k / n, x1 = x0 + 2f * w / n - 0.04f, xm = (x0 + x1) * 0.5f, t = 0.38f + 0.3f * Hs(k, sd, 9962), hy = eave + rise * (1f - Mathf.Abs(xm) / w);
                    m.Quad(new Vector3(x0, 1.2f, z * dp), new Vector3(x1, 1.2f, z * dp), new Vector3(x1, hy, z * dp), new Vector3(x0, hy, z * dp), new Vector3(0, 0, z), board, t, t + 0.2f);
                }
            }
            foreach (float x in new[] { -1f, 1f })
            {
                int n = (int)(dp * 2f / 0.42f);
                for (int k = 0; k < n; k++)
                {
                    float z0 = -dp + 2f * dp * k / n, z1 = z0 + 2f * dp / n - 0.04f, t = 0.33f + 0.3f * Hs(k, sd + 7, 9962);
                    m.Quad(new Vector3(x * w, 1.2f, z0), new Vector3(x * w, 1.2f, z1), new Vector3(x * w, eave, z1), new Vector3(x * w, eave, z0), new Vector3(x, 0, 0), board, t, t + 0.2f);
                }
                Vector3 e0 = new Vector3(x * (w + 0.7f), eave - 0.55f, -dp - 0.5f), e1 = new Vector3(x * (w + 0.7f), eave - 0.55f, dp + 0.9f);
                Tiles(m, e0, e1, new Vector3(0, top, dp + 0.9f), new Vector3(0, top - 0.3f, -dp - 0.5f), H1(2) < 0.5f ? S.Slate : S.Russet, sd, 9);
                m.Quad(e0, e1, new Vector3(0, top, dp + 0.9f), new Vector3(0, top - 0.3f, -dp - 0.5f), Vector3.down, S.Bark, 0.2f, 0.3f);
                m.Limb(e1 + new Vector3(0, 0, 0.04f), new Vector3(0, top + 0.05f, dp + 0.94f), 0.2f, 0.2f, S.Trim, 4, 0, 0, false, 0.4f, 0.6f);
            }
            float zf = dp + 0.05f;
            // great doors (one ajar, lit inside), and a loading door over them with its hoist
            m.Box(new Vector3(0, 2.0f, zf), new Vector3(4.4f, 4.2f, 0.12f), S.Dark, null, 0.2f);
            ch.Pane.Quad(at.MultiplyPoint3x4(new Vector3(-0.5f, 0.1f, zf + 0.07f)), at.MultiplyPoint3x4(new Vector3(0.9f, 0.1f, zf + 0.07f)), at.MultiplyPoint3x4(new Vector3(0.9f, 3.9f, zf + 0.07f)), at.MultiplyPoint3x4(new Vector3(-0.5f, 3.9f, zf + 0.07f)), at.MultiplyVector(Vector3.forward));
            foreach (float x in new[] { -1f, 1f })
            {
                var q = Quaternion.Euler(0, x > 0 ? -28f : 4f, 0);
                var c = new Vector3(x * 2.15f, 2.0f, zf + 0.12f) + q * new Vector3(-x * 1.02f, 0, 0);
                m.Box(c, new Vector3(2.05f, 4.0f, 0.12f), S.Plank, q, 0.5f).Limb(c + q * new Vector3(-0.95f, -1.8f, 0.1f), c + q * new Vector3(0.95f, 1.8f, 0.1f), 0.1f, 0.1f, S.Bark, 4);
                foreach (float y in new[] { -1.8f, 1.8f })
                    m.Box(c + q * new Vector3(0, y, 0.09f), new Vector3(2.0f, 0.2f, 0.1f), S.Bark, q, 0.6f);
                Pane(m, ch.Pane, at, new Vector3(x * (w - 1.3f), 2.6f, zf), 1.1f, 1.3f, S.Trim);
                Pane(m, ch.Pane, at, new Vector3(x * (w - 1.9f), eave - 0.5f, zf), 1.0f, 1.2f, S.Trim);
            }
            m.Box(new Vector3(0, 4.35f, zf + 0.1f), new Vector3(5.2f, 0.35f, 0.35f), S.Trim, null, 0.5f);
            m.Box(new Vector3(0, eave - 0.2f, zf + 0.02f), new Vector3(1.9f, 2.4f, 0.12f), S.Dark, null, 0.2f).Box(new Vector3(0, eave - 1.5f, zf + 0.25f), new Vector3(2.4f, 0.16f, 0.6f), S.Bark);
            m.Box(new Vector3(0, top - 0.9f, zf + 1.0f), new Vector3(0.3f, 0.34f, 2.4f), S.Bark, null, 0.6f);
            float hook = 1.0f + 3.2f * H1(3);
            m.Limb(new Vector3(0, top - 1.0f, zf + 1.9f), new Vector3(0, eave - hook, zf + 1.9f), 0.045f, 0.045f, S.Rope, 5);
            if (H1(4) < 0.5f)
                Crate(m, new Vector3(0, eave - hook - 1.15f, zf + 1.9f), 20f, 1.1f, sd);
            else
                Barrel(m, new Vector3(0.6f, eave - hook - 0.5f, zf + 1.9f), Quaternion.Euler(0, 0, 90), 0.48f, 1.2f, sd);
            m.At = Matrix4x4.identity;
        }

        // ------------------------------------------------------------------ the tavern

        void TavernLooks(Lot l)
        {
            var ch = new Chunk();
            _chunks[-777] = ch;
            var m = ch.M;
            var at = Frame(l.C, l.Y, l.Face);
            m.At = at;
            float w = 13.5f, dp = 6.5f, zf = dp - 0.2f;
            const float F1 = 3.9f, F2 = 7.4f;
            // stone below, plaster and black timber above, the whole front lit
            m.Box(new Vector3(0, 0.45f, -0.2f), new Vector3(w * 2f - 0.6f, 6.9f, dp * 2f - 0.6f), S.Rock, null, 0.6f);
            m.Box(new Vector3(0, (F1 + F2) * 0.5f, 0), new Vector3(w * 2f, F2 - F1, dp * 2f), S.Plaster, null, 0.7f);
            foreach (float y in new[] { F1, F2 })
                m.Box(new Vector3(0, y, 0), new Vector3(w * 2f + 0.3f, 0.36f, dp * 2f + 0.3f), S.Tar, null, 0.6f);
            for (int k = 0; k <= 12; k++)
            {
                float x = Mathf.Lerp(-w + 0.15f, w - 0.15f, k / 12f);
                m.Box(new Vector3(x, (F1 + F2) * 0.5f, dp + 0.03f), new Vector3(0.28f, F2 - F1, 0.2f), S.Tar, null, 0.55f);
                if (k < 12 && k % 2 == 0)
                    Pane(m, ch.Pane, at, new Vector3(x + w / 12f, 5.7f, dp + 0.08f), 1.35f, 1.8f, S.Tar);
                else if (k < 12)
                    foreach (float q in new[] { -1f, 1f })
                        m.Limb(new Vector3(x + w / 12f - q * 0.95f, F1 + 0.2f, dp + 0.05f), new Vector3(x + w / 12f + q * 0.95f, F2 - 0.2f, dp + 0.05f), 0.11f, 0.11f, S.Tar, 4);
                if (k < 12)
                    foreach (float s in new[] { -1f, 1f })
                        if (k % 4 == 1)
                            m.Box(new Vector3(s * (w + 0.03f), (F1 + F2) * 0.5f, Mathf.Lerp(-dp, dp, k / 12f)), new Vector3(0.2f, F2 - F1, 0.26f), S.Tar, null, 0.55f);
            }
            // the door the brawl comes out of (over the road from its spot), a pair of big bow windows, benches, casks
            var brawl = T.Hazards.Find(h => h.Id == "brawl")!;
            float door = Mathf.Clamp(Vector3.Dot(U(brawl.A) - U(l.C), Way(l.Right)), -11f, 11f);
            _tavernDoor = l.C + l.Right * door + l.Face * (dp + 0.4f);
            m.Box(new Vector3(door, 1.5f, zf - 0.02f), new Vector3(3.2f, 3.2f, 0.16f), S.Dark, null, 0.3f);
            ch.Pane.Quad(at.MultiplyPoint3x4(new Vector3(door - 1.4f, 0.0f, zf + 0.08f)), at.MultiplyPoint3x4(new Vector3(door + 1.4f, 0.0f, zf + 0.08f)), at.MultiplyPoint3x4(new Vector3(door + 1.4f, 3f, zf + 0.08f)), at.MultiplyPoint3x4(new Vector3(door - 1.4f, 3f, zf + 0.08f)), at.MultiplyVector(Vector3.forward));
            foreach (float x in new[] { -1f, 1f })
            {
                m.Box(new Vector3(door + x * 1.65f, 1.6f, zf + 0.2f), new Vector3(0.4f, 3.5f, 0.5f), S.Tar, null, 0.6f);
                m.Box(new Vector3(door + x * 2.25f, 1.45f, zf + 0.72f), new Vector3(1.4f, 2.9f, 0.12f), S.Paint, Quaternion.Euler(0, x * -62f, 0), 0.5f);
            }
            m.Box(new Vector3(door, 3.35f, zf + 0.25f), new Vector3(4.2f, 0.45f, 0.7f), S.Tar, null, 0.6f);
            for (int k = 0; k < 5; k++)
            {
                float x = Mathf.Lerp(-w + 2.2f, w - 2.2f, k / 4f);
                if (Mathf.Abs(x - door) < 3.4f)
                    continue;
                m.Box(new Vector3(x, 1.0f, zf + 0.25f), new Vector3(3.0f, 0.4f, 0.9f), S.Tar).Box(new Vector3(x, 3.1f, zf + 0.25f), new Vector3(3.0f, 0.4f, 0.9f), S.Tar);
                foreach (float q in new[] { -1f, 0f, 1f })
                    Pane(m, ch.Pane, at, new Vector3(x + q * 0.92f, 2.05f, zf + 0.55f), 0.8f, 1.6f, S.Tar);
                Barrel(m, new Vector3(x + 1.9f, -0.1f, zf + 0.9f), Quaternion.identity, 0.42f, 1.0f, k);
                m.Box(new Vector3(x, 0.45f, zf + 1.15f), new Vector3(2.4f, 0.1f, 0.4f), S.Plank).Box(new Vector3(x - 1f, 0.2f, zf + 1.15f), new Vector3(0.12f, 0.5f, 0.36f), S.Plank).Box(new Vector3(x + 1f, 0.2f, zf + 1.15f), new Vector3(0.12f, 0.5f, 0.36f), S.Plank);
            }
            // a great roof with three gables, crooked chimneys, a ship's figurehead mug over the door
            foreach (float z in new[] { -1f, 1f })
                Tiles(m, new Vector3(-w - 0.7f, F2 - 0.4f, z * (dp + 0.8f)), new Vector3(w + 0.7f, F2 - 0.4f, z * (dp + 0.8f)), new Vector3(w + 0.7f, 13f, 0), new Vector3(-w - 0.7f, 13f, 0), S.Russet, 51, 11);
            foreach (float x in new[] { -1f, 1f })
                m.Tri(new Vector3(x * w, F2, -dp), new Vector3(x * w, F2, dp), new Vector3(x * w, 12.8f, 0), new Vector3(x, 0, 0), S.Plaster, 0.5f, 0.75f);
            foreach (float x in new[] { -8.2f, 0f, 8.2f })
            {
                m.Tri(new Vector3(x - 2.6f, F2, dp + 0.55f), new Vector3(x + 2.6f, F2, dp + 0.55f), new Vector3(x, F2 + 4f, dp + 0.55f), Vector3.forward, S.Rose, 0.6f, 0.85f);
                foreach (float s in new[] { -1f, 1f })
                {
                    Tiles(m, new Vector3(x + s * 3.0f, F2 - 0.5f, dp + 1.0f), new Vector3(x + s * 3.0f, F2 - 0.5f, 1f), new Vector3(x, F2 + 4.2f, 1f), new Vector3(x, F2 + 4.2f, dp + 1.0f), S.Russet, 60 + (int)x, 6);
                    m.Limb(new Vector3(x + s * 3.0f, F2 - 0.5f, dp + 1.03f), new Vector3(x, F2 + 4.25f, dp + 1.03f), 0.17f, 0.17f, S.Tar, 4, 0, 0, false, 0.5f, 0.6f);
                }
                Pane(m, ch.Pane, at, new Vector3(x, F2 + 1.35f, dp + 0.62f), 1.4f, 1.6f, S.Tar);
            }
            foreach (float x in new[] { -5f, 4.5f, 11f })
            {
                m.Box(new Vector3(x, 12.5f, -1.5f), new Vector3(1.3f, 5f, 1.3f), S.Rock, Quaternion.Euler(0, 0, x * 0.5f), 0.5f);
                m.Limb(new Vector3(x, 15f, -1.5f), new Vector3(x, 15.9f, -1.5f), 0.25f, 0.2f, S.Russet, 8);
            }
            // its back, over the bay: timbers and lit windows, a long balcony on brackets, a sail-loft crane
            m.At = at * Matrix4x4.Rotate(Quaternion.Euler(0, 180, 0));
            var back = m.At;
            for (int k = 0; k <= 12; k++)
            {
                float x = Mathf.Lerp(-w + 0.15f, w - 0.15f, k / 12f);
                m.Box(new Vector3(x, (F1 + F2) * 0.5f, dp + 0.03f), new Vector3(0.28f, F2 - F1, 0.2f), S.Tar, null, 0.55f);
                if (k < 12 && k % 2 == 1)
                    Pane(m, ch.Pane, back, new Vector3(x + w / 12f, 5.7f, dp + 0.08f), 1.35f, 1.8f, S.Tar);
                if (k < 12 && k % 3 == 0)
                    Pane(m, ch.Pane, back, new Vector3(x + w / 12f, 1.9f, dp - 0.42f), 1.1f, 1.5f, S.Tar);
                m.Limb(new Vector3(x, F1 - 1.6f, dp - 0.4f), new Vector3(x, F1 - 0.1f, dp + 1.7f), 0.12f, 0.12f, S.Tar, 4);
            }
            m.Box(new Vector3(0, F1 + 0.1f, dp + 0.95f), new Vector3(w * 2f, 0.18f, 1.9f), S.Plank, null, 0.5f);
            Rail(m, new Vector3(-w, F1 + 0.2f, dp + 1.8f), new Vector3(w, F1 + 0.2f, dp + 1.8f), 1.0f, S.Paint, 0.9f);
            for (int k = 0; k < 7; k++)
                foreach (int q in new[] { 0, 1, 2 })
                    m.Box(new Vector3(-w + 2.2f + k * 3.7f + (q % 2) * 1.8f, 0.2f + 1.05f * q, dp - 0.36f), new Vector3(1.6f, 0.9f, 0.14f), S.Rock, null, 0.5f + 0.25f * Hs(k, q, 9973));
            m.At = at;
            HangingSign(m, new Vector3(door - 2.6f, 6.3f, dp + 0.1f), Vector3.forward, Sign.Mug);
            foreach (float x in new[] { -11.5f, -4.5f, 4.5f, 11.5f })
                m.Limb(new Vector3(x, 3.65f, zf + 0.2f), new Vector3(x, 3.65f, zf + 0.9f), 0.05f, 0.05f, S.Tar, 5);
            var lampM = ch.Lamp;
            m.At = Matrix4x4.identity;
            foreach (float x in new[] { -11.5f, -4.5f, 4.5f, 11.5f })
                Lantern(m, lampM, at.MultiplyPoint3x4(new Vector3(x, 3.25f, zf + 0.9f)), 0.24f);
            // the piles it stands on, over the bay
            for (int k = 0; k < 12; k++)
            {
                var p = l.C + l.Right * Mathf.Lerp(-13f, 13f, k / 11f) - l.Face * 6.9f;
                m.Limb(U(p, -4), U(p, l.Y - 0.3), 0.3f, 0.26f, S.Bark, 7, k, 0.1f, false, 0.2f, 0.6f);
                if (k < 11)
                {
                    var q = l.C + l.Right * Mathf.Lerp(-13f, 13f, (k + 1) / 11f) - l.Face * 6.9f;
                    m.Limb(U(p, k % 2 == 0 ? 0 : l.Y - 0.6), U(q, k % 2 == 0 ? l.Y - 0.6 : 0), 0.13f, 0.13f, S.Bark, 5);
                }
            }
            Light(W3(_tavernDoor + l.Face * 1.6f, l.Y + 2.8), Col(1.0, 0.6, 0.26), 15.0, 60.0);
        }

        Vec2 _tavernDoor;

        // ------------------------------------------------------------------ putting the town together

        void Town()
        {
            int sign = 0;
            foreach (var l in _lots)
                Later(() => One(l));
            Later(UpTheHill);
            void One(Lot l)
            {
                if (l.Kind == "tavern")
                    TavernLooks(l);
                else if (l.Kind == "warehouse")
                    Warehouse(l);
                else
                {
                    House(l);
                    if (l == _bucketHouse)
                    {   // (its window stands open: dark inside, wide enough to lean out of)
                        var bm = ChunkAt(l.C).M;
                        bm.At = Frame(l.C, l.Y, l.Face);
                        float z = (float)l.Deep * 0.5f - 0.24f;
                        bm.Box(new Vector3(0, 3.75f, z), new Vector3(1.7f, 1.5f, 0.12f), S.Dark, null, 0.35f).Box(new Vector3(0, 2.95f, z + 0.15f), new Vector3(2.1f, 0.14f, 0.45f), S.Tar, null, 0.7f).Box(new Vector3(0, 4.55f, z + 0.1f), new Vector3(2.0f, 0.18f, 0.3f), S.Tar, null, 0.7f);
                        foreach (float x in new[] { -1f, 1f })
                            bm.Box(new Vector3(x * 0.92f, 3.75f, z + 0.1f), new Vector3(0.16f, 1.6f, 0.3f), S.Tar, null, 0.65f).Box(new Vector3(x * 1.32f, 3.75f, z + 0.3f), new Vector3(0.8f, 1.5f, 0.08f), S.Paint, Quaternion.Euler(0, x * -34f, 0), 0.6f);
                        bm.At = Matrix4x4.identity;
                        return;
                    }
                    float side = Hs(l.Seed, 21, 9971) < 0.5f ? -1f : 1f;
                    var ch = ChunkAt(l.C);
                    var o = Way(l.Face);
                    var wall = U(l.C + l.Face * (float)(l.Deep * 0.5 - 0.45) + l.Right * (float)(side * (l.Wide * 0.5 - 0.9)), l.Y);
                    if (l.Seed % 2 == 0)
                    {
                        HangingSign(ch.M, wall + Vector3.up * 5.4f, o, (Sign)(1 + sign++ % 7));
                        _signs.Add(wall + Vector3.up * 5.45f + o * 1.1f);
                    }
                    else
                    {
                        ch.M.Limb(wall + Vector3.up * 3.5f, wall + Vector3.up * 3.6f + o * 0.75f, 0.05f, 0.05f, S.Tar, 5);
                        Lantern(ch.M, ch.Lamp, wall + Vector3.up * 3.15f + o * 0.75f, 0.23f);
                    }
                }
            }
        }

        void UpTheHill()
        {
            // up the hill behind: roofs over roofs (nothing solid: nobody gets there)
            for (int k = 0; k < 900; k++)
            {
                var p = V(-72 + 122 * Hs(k, 1, 9972), -158 + 150 * Hs(k, 2, 9972));
                double d = RoadDist(p);
                if (d < 21.0 || d > 62.0 || p.X < 14 && p.Y > -98 || T.IsWater(p) || Lie(p) < 0.4 || HarbourTrack.FortYard.Grow(12f).HasPoint(p) || p.X > 14 && p.X < 30 && p.Y > -60)
                    continue;
                var toward = Vec2.Normalize((p.X > 12 && p.Y > -90 ? V(-1, 0.1) : V(-0.35, 1)) + V(Hs(k, 3, 9972) - 0.5, Hs(k, 4, 9972) - 0.5) * 0.5f);
                var l = new Lot { Kind = "back", C = p, Face = toward, Wide = 6.5 + 3.5 * Hs(k, 5, 9972), Deep = 6.5, High = 7.0 + 3.0 * Hs(k, 6, 9972), Seed = 300 + k };
                if (!Fits(l, 20.0))
                    continue;
                Build_(l, false);
                House(l, true);
            }
            StreetLife();
            Quay();
            foreach (var c in _chunks.Values)
            {
                c.M.Commit(Root, "town");
                c.Pane.Commit(Root, "town windows", PaneM, false);
                c.Lamp.Commit(Root, "town lamps", LampM, false);
            }
        }

        /// <summary>No grandstand here: the warehouses stand where it would.</summary>
        protected override void Stands() { }

        /// <summary>Where the parrots sit.</summary>
        readonly List<Vector3> _signs = new List<Vector3>();
        readonly List<(Transform Cloth, int Seed)> _washing = new List<(Transform, int)>();

        /// <summary>Lines over the street: washing, strings of lanterns, bunting; a horse trough; lights.</summary>
        void StreetLife()
        {
            var m = new WildMesh();
            var lamp = new RockMesh();
            int n = 0;
            for (double s = Sm(4, 0.15); s < Sm(8, 0.4); s += 8.5, n++)
            {
                Vector3 a = U(Q(s, -8.6, 3.0), GroundH(T.AtLap(s)) + 7.4 + 0.8 * Hs(n, 1, 9981)), b = U(Q(s + 1.5, 8.6, 3.0), GroundH(T.AtLap(s)) + 7.4 + 0.8 * Hs(n, 2, 9981));
                Vector3 P(float f) => Vector3.Lerp(a, b, f) + Vector3.down * (1.1f * 4f * f * (1f - f));
                Rope(m, a, b, 0.03f, 1.1f, S.Rope, 10);
                if (n % 3 == 1)
                    for (int k = 1; k < 9; k++)
                    {
                        Lantern(m, lamp, P(k / 9f) + Vector3.down * 0.36f, 0.19f);
                        m.Limb(P(k / 9f), P(k / 9f) + Vector3.down * 0.2f, 0.02f, 0.02f, S.Tar, 4);
                    }
                else
                    for (int k = 0; k < 9; k++)
                    {   // (shirts, breeches, sheets, stockings)
                        float f = 0.1f + 0.09f * k + 0.02f * Hs(k, n, 9982);
                        var c = Node("washing");
                        c.localPosition = P(f);
                        c.localRotation = Quaternion.LookRotation(Vector3.Cross(b - a, Vector3.up).normalized);
                        var w = new WildMesh();
                        var col = new[] { S.Trim, S.Sail, S.Paint, S.Canvas2, S.Trim, S.Ochre }[(k * 5 + n) % 6];
                        float t = 0.6f;
                        switch ((k + n) % 4)
                        {
                            case 0: w.Quad(new Vector3(-0.35f, -1f, 0), new Vector3(0.35f, -1f, 0.05f), new Vector3(0.33f, 0, 0), new Vector3(-0.33f, 0, 0), Vector3.forward, col, t - 0.2f, t).Quad(new Vector3(0.3f, -0.55f, 0.03f), new Vector3(0.62f, -0.5f, 0), new Vector3(0.6f, -0.05f, 0), new Vector3(0.3f, 0, 0), Vector3.forward, col, t - 0.15f, t).Quad(new Vector3(-0.62f, -0.5f, 0), new Vector3(-0.3f, -0.55f, 0.03f), new Vector3(-0.3f, 0, 0), new Vector3(-0.6f, -0.05f, 0), Vector3.forward, col, t - 0.15f, t); break;
                            case 1: foreach (float x in new[] { -1f, 1f }) w.Quad(new Vector3(x * 0.32f, -1.05f, 0), new Vector3(x * 0.06f, -1.05f, 0), new Vector3(0, 0, 0), new Vector3(x * 0.3f, 0, 0), Vector3.forward, col, t - 0.2f, t); break;
                            case 2: w.Quad(new Vector3(-0.6f, -1.3f, 0), new Vector3(0.6f, -1.3f, 0.06f), new Vector3(0.6f, 0, 0), new Vector3(-0.6f, 0, 0), Vector3.forward, S.Trim, 0.45f, 0.7f); break;
                            default: foreach (float x in new[] { -0.2f, 0.12f }) w.Quad(new Vector3(x - 0.08f, -0.8f, 0), new Vector3(x + 0.1f, -0.8f, 0), new Vector3(x + 0.08f, 0, 0), new Vector3(x - 0.08f, 0, 0), Vector3.forward, col, t - 0.2f, t).Quad(new Vector3(x - 0.08f, -0.95f, 0), new Vector3(x + 0.28f, -0.95f, 0), new Vector3(x + 0.26f, -0.78f, 0), new Vector3(x - 0.08f, -0.78f, 0), Vector3.forward, col, t - 0.2f, t); break;
                        }
                        w.Commit(c, "washing", false);
                        _washing.Add((c, k + n * 9));
                    }
                if (n % 3 == 1)
                    Light(W3(Q(s, 0.0), GroundH(T.AtLap(s)) + 6.2), Col(1.0, 0.65, 0.32), 17.0, 45.0);
            }
            // the horse trough, by the tavern (somebody's in it: .Crew)
            _trough = Q(Sm(5, 0.98), -9.0, 3.0);
            if (Taken(_trough, 0.6))
                _trough = Q(Sm(4, 0.12), -9.6, 3.0);
            _troughD = Going(Sm(5, 0.98), 3.0);
            m.At = Frame(_trough, Lie(_trough), _troughD);
            m.Box(new Vector3(0, 0.3f, 0), new Vector3(1.1f, 0.6f, 2.6f), S.Bark, null, 0.5f).Box(new Vector3(0, 0.56f, 0), new Vector3(0.86f, 0.14f, 2.34f), S.Canvas2, null, 0.5f);
            m.At = Matrix4x4.identity;
            m.Commit(Root, "street lines");
            lamp.Commit(Root, "street lamps", LampM, false);
        }

        Vec2 _trough, _troughD;

        // ------------------------------------------------------------------ the quay

        /// <summary>The quay's edge, south to north, then along the foot of the street.</summary>
        static readonly Vec2[] QuayEdge = { V(-9.8, 57), V(-9.8, -20), V(-6.9, -33), V(-6.9, -63.6), V(-34, -63.6) };

        readonly List<(Transform Boat, int Seed)> _boats = new List<(Transform, int)>();

        void Quay()
        {
            var m = new WildMesh();
            var lamp = new RockMesh();
            for (int i = 0; i < QuayEdge.Length - 1; i++)
            {
                Vec2 a = QuayEdge[i], b = QuayEdge[i + 1], d = Vec2.Normalize(b - a), sea = new Vec2(d.Y, -d.X);   // (the water's on the left going north)
                if (i == 3)
                    sea = V(0, 1);
                float len = Vec2.Distance(a, b);
                for (float s = 0f; s < len; s += 1.7f)
                {
                    var p = a + d * Mathf.Min(s + 0.85f, len);
                    double top = Math.Max(0.2, Lie(p - sea * 1.6f));
                    if (ShortcutDist(p) < 4.5)
                        continue;
                    // the coping, then courses of big weedy blocks down to the bed
                    m.At = Matrix4x4.TRS(U(p, top), Along(d), Vector3.one);
                    float into = i == 3 ? -1f : 1f;
                    m.Box(new Vector3(into * 0.55f, -0.12f, 0), new Vector3(2.0f, 0.42f, 1.66f), S.Rock, null, 0.62f + 0.2f * Hs((int)s, i, 9991));
                    for (int q = 0; q < 6; q++)
                    {
                        float y = -0.62f - 0.62f * q, off = q % 2 == 0 ? 0f : 0.85f;
                        m.Box(new Vector3(into * 0.55f + 0.08f * Hs((int)s, q, 9992), y, off), new Vector3(1.8f, 0.58f, 1.62f), y + top < SeaY + 0.35 ? S.Olive : S.Rock, null, (y + top < SeaY + 0.35 ? 0.15f : 0.42f) + 0.2f * Hs((int)s, q, 9993));
                    }
                    int k = (int)(s / 1.7f);
                    if (k % 5 == 2)
                    {   // a bollard and its rope
                        m.Limb(new Vector3(into * 0.3f, 0, 0), new Vector3(into * 0.3f, 0.75f, 0), 0.24f, 0.2f, S.Tar, 9).Limb(new Vector3(into * 0.3f, 0.7f, 0), new Vector3(into * 0.3f, 0.92f, 0), 0.32f, 0.26f, S.Tar, 9, 0, 0, true, 0.5f, 0.8f);
                        Coil(m, new Vector3(into * 1.2f, 0.1f, 0.6f), 0.42f);
                    }
                    if (k % 9 == 4)
                    {   // a lamp post
                        m.Limb(new Vector3(into * 0.4f, 0, 0), new Vector3(into * 0.4f, 3.7f, 0), 0.11f, 0.08f, S.Tar, 7).Limb(new Vector3(into * 0.4f, 3.6f, 0), new Vector3(into * 1.1f, 3.9f, 0), 0.06f, 0.05f, S.Tar, 5);
                        var keep = m.At;
                        m.At = Matrix4x4.identity;
                        Lantern(m, lamp, keep.MultiplyPoint3x4(new Vector3(into * 1.1f, 3.5f, 0)), 0.26f);
                        m.At = keep;
                    }
                    if (k % 11 == 7)   // a ladder down
                        foreach (float x in new[] { -0.3f, 0.3f })
                            m.Limb(new Vector3(-into * 0.5f, 0.1f, x), new Vector3(-into * 0.5f, -3f, x), 0.06f, 0.06f, S.Bark, 5);
                }
            }
            m.At = Matrix4x4.identity;
            // boats moored along it, rocking
            for (int k = 0; k < 9; k++)
            {
                double z = 49 - 13.0 * k;
                if (Math.Abs(z - 60) < 6)
                    continue;
                float edge = z < -20 ? Mathf.Lerp(-9.8f, -6.9f, Mathf.Clamp01((float)(-20 - z) / 13f)) : -9.8f;
                var g = Node("boat");
                var bm = new WildMesh();
                float turn = 180f * (k % 2) + 12f * (Hs(k, 1, 9994) - 0.5f);
                if (k % 3 == 1)
                    Smack(bm, 9.5f, k);
                else
                    RowBoat(bm, Vector3.zero, Quaternion.identity, 4.8f, k % 2 == 0 ? S.Canvas2 : S.Paint);
                bm.Commit(g, "boat");
                g.localPosition = U(V(edge - (k % 3 == 1 ? 3.4 : 2.0), z), SeaY - 0.35);
                g.localRotation = Quaternion.Euler(0, turn, 0);
                _boats.Add((g, k));
            }
            // out in the bay: a few more, at anchor
            foreach (var (p, k) in new[] { (V(-34, -30), 20), (V(-52, -8), 21), (V(-30, 14), 22), (V(-76, -34), 23), (V(-88, 26), 24), (V(-46, 40), 25) })
            {
                var g = Node("boat");
                var bm = new WildMesh();
                Smack(bm, 11f + 3f * Hs(k, 2, 9994), k);
                bm.Commit(g, "boat");
                g.localPosition = U(p, SeaY - 0.35);
                g.localRotation = Quaternion.Euler(0, 360f * Hs(k, 3, 9994), 0);
                _boats.Add((g, k));
            }
            // stalls and stacks
            foreach (var (p, face, kind) in _stalls)
            {
                m.At = Frame(p, Lie(p), face);
                int sd = (int)(p.X * 7 + p.Y * 13);
                if (kind < 3)
                    Stall(m, kind, sd);
                else if (kind == 3)
                {
                    Crate(m, new Vector3(-0.65f, 0, 0), 8, 1.15f, sd);
                    Crate(m, new Vector3(0.62f, 0, 0.1f), -14, 1.05f, sd + 1);
                    Crate(m, new Vector3(-0.1f, 1.12f, 0), 30, 0.95f, sd + 2);
                    Sack(m, new Vector3(0.9f, 0, 0.95f), 0.4f, sd);
                    Sack(m, new Vector3(0.2f, 0, 1.0f), 0.36f, sd + 1);
                }
                else
                {
                    for (int q = 0; q < 3; q++)
                        Barrel(m, new Vector3(-0.95f + 0.95f * q, 0, -0.3f), Quaternion.identity, 0.46f, 1.15f, sd + q);
                    for (int q = 0; q < 2; q++)
                        Barrel(m, new Vector3(-0.47f + 0.95f * q, 1.16f, -0.3f), Quaternion.identity, 0.46f, 1.15f, sd + q + 5);
                    Barrel(m, new Vector3(-0.6f, 0.46f, 0.75f), Quaternion.Euler(0, 0, -90), 0.46f, 1.15f, sd + 9);
                }
            }
            m.At = Matrix4x4.identity;
            Crane(m, lamp);
            m.Commit(Root, "quay");
            lamp.Commit(Root, "quay lamps", LampM, false);
        }

        /// <summary>A fishing smack: a fat little hull, one mast, a brown gaff sail half up.</summary>
        static void Smack(WildMesh m, float len, int seed)
        {
            RowBoat(m, Vector3.zero, Quaternion.identity, len, seed % 3 == 0 ? S.Paint : seed % 3 == 1 ? S.Canvas2 : S.Tar, false);
            float h = len * 0.17f;
            m.Box(new Vector3(0, h * 0.75f, len * 0.08f), new Vector3(len * 0.3f, 0.1f, len * 0.6f), S.Plank, null, 0.55f).Box(new Vector3(0, h * 1.25f, -len * 0.2f), new Vector3(len * 0.2f, h * 0.9f, len * 0.2f), S.Trim, null, 0.5f).Box(new Vector3(0, h * 1.75f, -len * 0.2f), new Vector3(len * 0.24f, 0.12f, len * 0.24f), S.Paint, null, 0.6f);
            m.Limb(new Vector3(0, h * 0.6f, len * 0.12f), new Vector3(0, len * 0.95f, len * 0.12f), 0.12f, 0.06f, S.Bark, 7);
            Vector3 a = new Vector3(0, h * 1.6f, len * 0.1f), b = new Vector3(0, h * 1.9f, -len * 0.42f), c = new Vector3(0, len * 0.82f, -len * 0.26f), d = new Vector3(0, len * 0.62f, len * 0.1f);
            for (int j = 0; j < 5; j++)
                for (int i = 0; i < 4; i++)
                {
                    Vector3 P(float u, float v) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), v) + Vector3.right * (len * 0.09f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * 2.6f + 0.3f));
                    m.Quad(P(i / 4f, j / 5f), P((i + 1) / 4f, j / 5f), P((i + 1) / 4f, (j + 1) / 5f), P(i / 4f, (j + 1) / 5f), Vector3.right, seed % 2 == 0 ? S.Russet : S.Sail, 0.4f + 0.06f * j, 0.46f + 0.06f * j);
                }
            m.Limb(d + Vector3.forward * 0.2f, c - Vector3.forward * 0.3f, 0.06f, 0.05f, S.Bark, 5).Limb(a, b - Vector3.forward * 0.3f, 0.07f, 0.06f, S.Bark, 5);
            Rope(m, new Vector3(0, len * 0.94f, len * 0.12f), new Vector3(0, h * 1.3f, len * 0.49f), 0.03f);
        }

        /// <summary>A market stall: poles, a striped awning, a sloping counter with what it sells.</summary>
        static void Stall(WildMesh m, int kind, int seed)
        {
            foreach (float x in new[] { -1.7f, 1.7f })
                m.Limb(new Vector3(x, -0.2f, -1f), new Vector3(x, 3.0f, -1f), 0.08f, 0.07f, S.Plank, 6).Limb(new Vector3(x, -0.2f, 1f), new Vector3(x, 2.45f, 1f), 0.08f, 0.07f, S.Plank, 6);
            var stripe = kind == 0 ? S.Paint : kind == 1 ? S.Canvas2 : S.Ochre;
            for (int k = 0; k < 8; k++)
            {
                float x0 = -2f + k * 0.5f, x1 = x0 + 0.5f;
                var s = k % 2 == 0 ? stripe : S.Trim;
                m.Quad(new Vector3(x0, 3.05f, -1.15f), new Vector3(x1, 3.05f, -1.15f), new Vector3(x1, 2.4f, 1.4f), new Vector3(x0, 2.4f, 1.4f), Vector3.up, s, 0.55f, 0.65f);
                m.Tri(new Vector3(x0, 2.4f, 1.4f), new Vector3(x1, 2.4f, 1.4f), new Vector3((x0 + x1) * 0.5f, 2.02f, 1.43f), Vector3.forward, s, 0.5f, 0.4f);
            }
            m.Box(new Vector3(0, 0.45f, 0.2f), new Vector3(3.4f, 0.9f, 1.3f), S.Plank, null, 0.45f);
            m.Quad(new Vector3(-1.75f, 0.9f, 1.0f), new Vector3(1.75f, 0.9f, 1.0f), new Vector3(1.75f, 1.25f, -0.4f), new Vector3(-1.75f, 1.25f, -0.4f), Vector3.up, S.Trim, 0.5f, 0.6f);
            for (int k = 0; k < 21; k++)
            {
                var p = new Vector3(-1.5f + 0.5f * (k % 7), 1.0f + 0.12f * (k / 7), 0.8f - 0.45f * (k / 7));
                if (kind == 0)   // (cod, laid out in rows)
                    Fish(m, p, Quaternion.Euler(0, 20f * (Hs(k, seed, 9995) - 0.5f), 0), 0.42f, k % 3 == 0 ? S.Slate : S.Trim);
                else if (kind == 1)
                    m.Blob(p, Vector3.one * 0.18f, k % 7 < 3 ? S.Gold : k % 7 < 5 ? S.Red : S.Olive, k, 0.06f, 0.3f, 1f, null, 7, 5);
                else if (k % 2 == 0)
                    Barrel(m, p + Vector3.down * 0.08f, Quaternion.identity, 0.15f, 0.36f, k);
            }
        }

        static void Fish(WildMesh m, Vector3 at, Quaternion q, float len, S s)
        {
            m.Limb(at + q * new Vector3(0, 0, -len * 0.3f), at + q * new Vector3(0, 0, len * 0.1f), len * 0.05f, len * 0.17f, s, 6, 0, 0, false, 0.4f, 0.6f).Limb(at + q * new Vector3(0, 0, len * 0.1f), at + q * new Vector3(0, 0, len * 0.5f), len * 0.17f, len * 0.03f, s, 6, 0, 0, false, 0.6f, 0.8f);
            m.Tri(at + q * new Vector3(-len * 0.16f, 0, -len * 0.5f), at + q * new Vector3(len * 0.16f, 0, -len * 0.5f), at + q * new Vector3(0, 0, -len * 0.24f), Vector3.up, s, 0.3f, 0.5f);
        }

        /// <summary>The quay's crane: a timber tower on a stone foot, a treadwheel in its side, a jib right out over the road.</summary>
        void Crane(WildMesh m, RockMesh lamp)
        {
            var net = T.Hazards.Find(h => h.Id == "cargo_net")!;
            var mid = (net.A + net.B) * 0.5f;
            var to = Vec2.Normalize(mid - _craneP);
            float reach = Vec2.Distance(mid, _craneP);
            m.At = Frame(_craneP, Lie(_craneP), to);
            m.Box(new Vector3(0, 0.6f, 0), new Vector3(5.2f, 2.4f, 5.2f), S.Rock, null, 0.55f);
            foreach (float x in new[] { -1.9f, 1.9f })
                foreach (float z in new[] { -1.9f, 1.9f })
                    m.Limb(new Vector3(x, 1.7f, z), new Vector3(x * 0.55f, 11.5f, z * 0.55f), 0.26f, 0.22f, S.Bark, 6, 1, 0.05f, false, 0.4f, 0.7f);
            for (int k = 0; k < 4; k++)
                for (int q = 0; q < 4; q++)
                {
                    float y0 = 1.8f + 2.4f * k, y1 = y0 + 2.4f, w0 = 1.9f * (1f - 0.45f * (y0 - 1.7f) / 9.8f), w1 = 1.9f * (1f - 0.45f * (y1 - 1.7f) / 9.8f);
                    var r = Quaternion.Euler(0, q * 90f, 0);
                    m.Limb(r * new Vector3(-w0, y0, w0), r * new Vector3(w1, y1, w1), 0.12f, 0.12f, S.Bark, 4).Limb(r * new Vector3(-w1, y1, w1), r * new Vector3(w1, y1, w1), 0.14f, 0.14f, S.Bark, 4);
                }
            for (int k = 0; k < 16; k++)
            {   // (the treadwheel)
                float a = k * Mathf.PI / 8f, b = a + Mathf.PI / 8f;
                foreach (float x in new[] { 2.2f, 3.3f })
                    m.Limb(new Vector3(x, 4.4f + 2.5f * Mathf.Sin(a), 2.5f * Mathf.Cos(a)), new Vector3(x, 4.4f + 2.5f * Mathf.Sin(b), 2.5f * Mathf.Cos(b)), 0.13f, 0.13f, S.Plank, 5);
                m.Quad(new Vector3(2.2f, 4.4f + 2.45f * Mathf.Sin(a), 2.45f * Mathf.Cos(a)), new Vector3(3.3f, 4.4f + 2.45f * Mathf.Sin(a), 2.45f * Mathf.Cos(a)), new Vector3(3.3f, 4.4f + 2.45f * Mathf.Sin(b), 2.45f * Mathf.Cos(b)), new Vector3(2.2f, 4.4f + 2.45f * Mathf.Sin(b), 2.45f * Mathf.Cos(b)), Vector3.up, S.Plank, 0.3f, 0.5f);
                if (k % 4 == 0)
                    m.Limb(new Vector3(3.3f, 4.4f, 0), new Vector3(3.3f, 4.4f + 2.5f * Mathf.Sin(a), 2.5f * Mathf.Cos(a)), 0.09f, 0.09f, S.Plank, 4);
            }
            m.Limb(new Vector3(1f, 4.4f, 0), new Vector3(3.5f, 4.4f, 0), 0.2f, 0.2f, S.Tar, 7);
            // the hut on top and the jib
            m.Box(new Vector3(0, 12.6f, 0), new Vector3(2.8f, 2.4f, 3.2f), S.Paint, null, 0.5f);
            foreach (float x in new[] { -1f, 1f })
                Tiles(m, new Vector3(x * 1.9f, 13.5f, -2.1f), new Vector3(x * 1.9f, 13.5f, 2.1f), new Vector3(0, 15.2f, 2.1f), new Vector3(0, 15.2f, -2.1f), S.Slate, 81, 4);
            _jib = m.At.MultiplyPoint3x4(new Vector3(0, 16.2f, reach));
            foreach (float x in new[] { -0.7f, 0.7f })
                m.Limb(new Vector3(x, 11.8f, 1f), new Vector3(x * 0.25f, 16.4f, reach + 0.4f), 0.24f, 0.17f, S.Bark, 6, 2, 0.05f, true, 0.5f, 0.75f);
            for (int k = 1; k < 7; k++)
            {
                float f = k / 7f, x = Mathf.Lerp(0.7f, 0.18f, f), y = Mathf.Lerp(11.8f, 16.4f, f), z = Mathf.Lerp(1f, reach + 0.4f, f);
                m.Limb(new Vector3(-x, y, z), new Vector3(x, y, z), 0.09f, 0.09f, S.Plank, 4);
            }
            m.Limb(new Vector3(0, 14.8f, 0), new Vector3(0, 18.5f, -0.3f), 0.16f, 0.13f, S.Bark, 6);
            Rope(m, new Vector3(0, 18.4f, -0.3f), new Vector3(0, 16.5f, reach), 0.06f);
            Rope(m, new Vector3(0, 18.4f, -0.3f), new Vector3(0, 2f, -4.5f), 0.06f);
            m.Limb(new Vector3(-0.25f, 16.2f, reach), new Vector3(0.25f, 16.2f, reach), 0.42f, 0.42f, S.Tar, 12, 0, 0, true);
            m.At = Matrix4x4.identity;
        }

        /// <summary>Where the crane's rope comes off its jib.</summary>
        Vector3 _jib;

        void TownFrame(float now)
        {
            foreach (var (c, k) in _washing)
                c.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(c.localRotation * Vector3.forward, Vector3.up)) * Quaternion.Euler(16f + 14f * Mathf.Sin(now * 2.3f + k * 0.9f) + 6f * Mathf.Sin(now * 5.1f + k), 0, 0);
            foreach (var (b, k) in _boats)
            {
                var p = b.localPosition;
                p.y = (float)SeaY - 0.35f + 0.13f * Mathf.Sin(now * 0.9f + k * 1.7f);
                b.localPosition = p;
                b.localRotation = Quaternion.Euler(3f * Mathf.Sin(now * 0.8f + k), b.localEulerAngles.y, 4f * Mathf.Sin(now * 1.05f + k * 2f));
            }
        }
    }
}
