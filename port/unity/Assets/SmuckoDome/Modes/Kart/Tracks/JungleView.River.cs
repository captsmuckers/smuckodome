using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The river: clear water over stones, white where it's broken; the cliff it comes off, whose lip leans over the road; the
    /// great fall, seen from outside and from behind. In the flood it all goes brown, rises and doubles.</summary>
    public sealed partial class JungleView
    {
        Material _water = null!, _foam = null!, _fallBack = null!, _fallFront = null!, _farFall = null!, _mist = null!;
        Transform? _river;
        readonly List<Renderer> _falls = new List<Renderer>();
        readonly List<Renderer> _mists = new List<Renderer>();
        static readonly int MapSt = Shader.PropertyToID("_BaseMap_ST"), BaseId = Shader.PropertyToID("_BaseColor");
        static readonly Color ClearC = new Color(0.34f, 0.72f, 0.62f, 0.5f), BrownC = new Color(0.5f, 0.36f, 0.17f, 0.9f);
        const float FallZ = -144f, FallTop = 26f;

        /// <summary>The river's line at f 0..1 of its length (smooth through its points), carried on south out of sight.</summary>
        static readonly Vec2[] RiverLine = { V(80, -141), V(82, -126), V(80, -84), V(78, -50), V(84, 0), V(78, 90), V(70, 170), V(96, 290), V(70, 480) };

        void RiverLooks()
        {
            _water = Mats.Lit(ClearC, "jungle_water");
            _water.SetTexture("_BaseMap", WaterPic());
            _water.SetFloat("_Smoothness", 0.88f);
            _foam = Mats.Unlit(new Color(0.94f, 1f, 0.95f, 0.75f), "jungle_foam", true);
            _foam.SetTexture("_BaseMap", FoamPic());
            _mist = SoftPuff.Mat(new Color(0.93f, 1f, 0.95f, 0.34f), "jungle_mist");
            var wet = new RockMesh();
            var white = new RockMesh();
            float run = 0f;
            for (int i = 0; i < RiverLine.Length - 1; i++)
            {
                Vec2 d0 = Vec2.Normalize(RiverLine[i + 1] - RiverLine[Math.Max(0, i - 1)]), d1 = Vec2.Normalize(RiverLine[Math.Min(RiverLine.Length - 1, i + 2)] - RiverLine[i]);
                float len = Vec2.Distance(RiverLine[i], RiverLine[i + 1]), half = i > 4 ? 26f : 21f;
                int n = Math.Max(1, (int)(len / 4f));
                for (int k = 0; k < n; k++)
                {
                    float a = (float)k / n, b = (k + 1f) / n;
                    Vec2 p = Vec2.Lerp(RiverLine[i], RiverLine[i + 1], a), q = Vec2.Lerp(RiverLine[i], RiverLine[i + 1], b);
                    Vec2 rp = Vec2.Normalize(Vec2.Lerp(d0, d1, a)), rq = Vec2.Normalize(Vec2.Lerp(d0, d1, b));
                    rp = new Vec2(-rp.Y, rp.X); rq = new Vec2(-rq.Y, rq.X);
                    foreach (var (m, y) in new[] { (wet, 0f), (white, 0.02f) })
                    {
                        int v = m.Vertex(U(p - rp * half, y), Vector3.up, new Vector2(-half, run + len * a) / 9f, 1f);
                        m.Vertex(U(p + rp * half, y), Vector3.up, new Vector2(half, run + len * a) / 9f, 1f);
                        m.Vertex(U(q + rq * half, y), Vector3.up, new Vector2(half, run + len * b) / 9f, 1f);
                        m.Vertex(U(q - rq * half, y), Vector3.up, new Vector2(-half, run + len * b) / 9f, 1f);
                        Face(m, v, U(p - rp * half), U(p + rp * half), U(q + rq * half));
                    }
                }
                run += len;
            }
            _river = Node("river");
            _river.localPosition = Vector3.up * (float)JungleTrack.WaterY;
            wet.Commit(_river, "water", _water, false);
            white.Commit(_river, "foam", _foam, false);
            // stones standing out of it, the drowned city's too
            var b2 = new Blocks();
            for (int k = 0; k < 190; k++)
            {
                var c = Vec2.Lerp(V(82, -132), V(80, 84), Hs(k, 1, 7101)) + V((Hs(k, 2, 7101) - 0.5) * 42.0, 0);
                float r = 0.5f + 1.3f * Hs(k, 3, 7101) * Hs(k, 4, 7101);
                if (RoadDist(c) < W * 0.5 + 3.2 + r || ShortcutDist(c) < 5.8 + r || RiverDist(c) > 22.0)
                    continue;
                if (k % 9 == 0)
                    b2.At(c).Box(L(c, r * 0.3), new Vector3(1.4f, 1.1f, 2.4f) * (0.6f + r * 0.6f), S.Ruin, Quaternion.Euler(20f * Hs(k, 5, 7101), k * 50f, 24f * Hs(k, 6, 7101)), 0.45f);
                else
                    b2.At(c).Crag(L(c), r, r * 0.8f, r * 0.9f + 0.35f, k * 33f, k, k % 3 == 0 ? S.Mossy : S.Rock, 7, 0.55f, 0.1f, 0.7f);
            }
            // pebbles on the bed (seen through the water, over the ford's sides)
            for (int k = 0; k < 420; k++)
            {
                var c = V(80 + (Hs(k, 7, 7101) - 0.5) * 36.0, -84 + (Hs(k, 8, 7101) - 0.5) * 60.0);
                if (RoadDist(c) < W * 0.5 + 0.4 || RiverDist(c) > 19.0)
                    continue;
                float r = 0.12f + 0.22f * Hs(k, 9, 7101);
                b2.At(c).Blob(L(c, r * 0.2), new Vector3(r, r * 0.6f, r * 0.8f), k % 3 == 0 ? S.Tan : k % 3 == 1 ? S.Rock : S.Snow, k, 0.1f, 0.2f, 0.8f, null, 6, 3);
            }
            b2.Commit(Root, "river stones", true);
            Cliff();
            Fall();
        }

        Transform Node(string name, Transform? parent = null)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent != null ? parent : Root, false);
            return g;
        }

        /// <summary>Two triangles over the four vertices from v on, turned up.</summary>
        static void Face(RockMesh m, int v, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).y > 0f) { m.Index(v, v + 1, v + 2); m.Index(v, v + 2, v + 3); }
            else { m.Index(v, v + 2, v + 1); m.Index(v, v + 3, v + 2); }
        }

        static Texture2D WaterPic()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {   // (light bent on the bed: a net of bright lines)
                        float d1 = 9f, d2 = 9f;
                        float fx = x * 6f / N, fy = y * 6f / N;
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                            {
                                int cx = (int)fx + i, cy = (int)fy + j, gx = (cx + 6) % 6, gy = (cy + 6) % 6;
                                float dx = cx + Hs(gx, gy, 7111) - fx, dy = cy + Hs(gx, gy, 7112) - fy, d = dx * dx + dy * dy;
                                if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                            }
                        float e = Mathf.Sqrt(d2) - Mathf.Sqrt(d1), k = Mathf.Clamp01(1f - e * 7f);
                        px[y * N + x] = Color.Lerp(new Color(0.72f, 0.86f, 0.84f, 0.8f), new Color(1.0f, 1f, 1f, 1f), k);
                    }
                });
            });
            return Picture_("jungle_water", N, N, sheet);
        }

        /// <summary>Flecks and threads of white going with the stream (v = along it).</summary>
        static Texture2D FoamPic()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float a = 0f;
                        for (int q = 0; q < 2; q++)
                        {
                            int cw = q == 0 ? 32 : 16, ch = q == 0 ? 128 : 64, cx = x / cw, cy = y / ch;
                            for (int j = -1; j <= 1; j++)
                                for (int i = -1; i <= 1; i++)
                                {
                                    int gx = (cx + i + N / cw) % (N / cw), gy = (cy + j + N / ch) % (N / ch);
                                    if (Hs(gx, gy, 7121 + q) > 0.42f)
                                        continue;
                                    float ox = (cx + i + 0.2f + 0.6f * Hs(gx, gy, 7123 + q)) * cw, oy = (cy + j + 0.2f + 0.6f * Hs(gx, gy, 7125 + q)) * ch;
                                    float u = (x - ox - 2.5f * Mathf.Sin((y - oy) * 0.12f)) / (cw * 0.14f), v = (y - oy) / (ch * 0.42f);
                                    a = Mathf.Max(a, Mathf.Clamp01((1f - u * u - v * v) * 2.2f));
                                }
                        }
                        px[y * N + x] = new Color(1f, 1f, 1f, a);
                    }
                });
            });
            return Picture_("jungle_foam", N, N, sheet);
        }

        /// <summary>Falling water: long threads, clear between them (v = up; it repeats both ways).</summary>
        static Texture2D FallPic(string name, float thick, int seed)
        {
            const int Wd = 256, Hd = 512;
            var sheet = new Pics.Sheet<Color>(Wd * Hd, px =>
            {
                Pics.Rows(Wd, x =>
                {
                    for (int y = 0; y < Hd; y++)
                    {
                        float a = 0f, v = (float)y / Hd;
                        for (int q = 0; q < 3; q++)
                        {
                            int cw = 8 << q, cx = x / cw;
                            for (int i = -1; i <= 1; i++)
                            {
                                int gx = (cx + i + Wd / cw) % (Wd / cw);
                                float ph = Hs(gx, q, seed), len = 0.35f + 0.5f * Hs(gx, q, seed + 1), at = Mathf.Repeat(v - ph, 1f), ox = (cx + i + 0.5f + 0.3f * Mathf.Sin((v + ph) * Mathf.PI * 2f)) * cw;
                                float u = Mathf.Abs(x - ox) / (cw * 0.5f * thick), f = Mathf.Clamp01(1f - u) * Mathf.Clamp01(Mathf.Min(at, len - at) * 9f);
                                a = Mathf.Max(a, f * (0.65f + 0.35f * Hs(gx, q, seed + 2)));
                            }
                        }
                        float g = 0.72f + 0.28f * a;
                        px[y * Wd + x] = new Color(g * 0.94f, g, g * 0.97f, Mathf.Clamp01(0.3f + 0.95f * a));
                    }
                });
            });
            return Picture_(name, Wd, Hd, sheet);
        }

        // ------------------------------------------------------------------ the cliff

        /// <summary>The rock the river comes off: a face on the road's right, a roof leaning out over it, two legs the lip stands on, and
        /// the jungle on top going back to a higher fall.</summary>
        void Cliff()
        {
            const int Nx = 26;
            const float X0 = 44f, X1 = 114f;
            // (z, y) from the foot, up the face, out along the roof, up the lip and back over the top
            var line = new (float Z, float Y)[] { (-162.4f, -1.2f), (-162.8f, 4f), (-163.2f, 9f), (-162.4f, 13f), (-160f, 16.2f), (-156f, 17.4f), (-151.5f, 17.0f), (-147.8f, 16.2f), (-145.6f, 16.6f), (-144.9f, 19.5f), (-145.3f, 23f), (-146.8f, 25.7f), (-152f, 26.8f), (-162f, 27.6f), (-176f, 29f), (-192f, 32f), (-206f, 37f), (-214f, 30f), (-218f, -2f) };
            Vector3 P(int i, int q)
            {
                float x = Mathf.Lerp(X0, X1, (float)i / Nx), rough = Hs(i, q, 7131), r2 = Hs(i, q, 7132);
                float lip = Soft(48, 57, x) * (1f - Soft(99, 107, x));
                var (z, y) = line[q];
                bool channel = x > 60f && x < 95f;
                if (q >= 3 && q <= 11)
                {   // the lip draws in at both ends
                    z = Mathf.Lerp(-163.4f + 0.3f * (q - 3), z, lip);
                    y = Mathf.Lerp(13f + 1.6f * (q - 3), y, lip);
                }
                z -= q <= 3 || q >= 8 ? 1.3f * rough : 0f;
                y += q >= 4 && q <= 8 ? 1.9f * rough : q >= 11 && !channel ? 1.6f * rough + 1.2f : 0f;
                if (q >= 11 && channel)
                    y -= 0.6f;
                return U(V(x + (r2 - 0.5f) * 1.6f, z), y);
            }
            var m = new WildMesh();
            for (int i = 0; i < Nx; i++)
                for (int q = 0; q < line.Length - 1; q++)
                {
                    Vector3 a = P(i, q), b = P(i + 1, q), c = P(i + 1, q + 1), d = P(i, q + 1);
                    var mid = (a + c) * 0.5f;
                    var o = q < 3 ? Vector3.back : q < 8 ? Vector3.down : q < 11 ? Vector3.back : q < 16 ? Vector3.up : Vector3.forward;
                    float t = q < 8 ? 0.16f + 0.3f * Hs(i, q, 7133) : 0.35f + 0.35f * Hs(i, q, 7133);
                    var s = q >= 11 && q < 16 ? (Hs(i, q, 7134) < 0.7f ? S.Jungle : S.Mossy) : q < 8 ? (Hs(i, q, 7134) < 0.3f ? S.Mossy : S.Rock) : Hs(i, q, 7134) < 0.45f ? S.Mossy : S.Tan;
                    m.Quad(a, b, c, d, o, s, t, t + 0.22f, Hs(i, q, 1), Hs(i, q, 1) + 1.4f);
                }
            // its east shoulder, and crags round both ends
            foreach (var (x, z, r, h) in new[] { (116f, -170f, 6f, 25f), (121f, -177f, 7f, 30f), (125f, -187f, 8f, 27f), (118f, -198f, 9f, 33f), (110f, -167.5f, 4.4f, 21f), (45f, -172f, 6f, 27f), (42f, -184f, 7f, 31f), (47f, -200f, 8f, 34f), (46.5f, -167.5f, 3.4f, 17f), (128f, -200f, 8f, 20f), (133f, -190f, 6f, 13f) })
            {
                m.Crag(U(V(x, z), -1), r, r * 0.9f, h, x * 7f, (int)x, Hs((int)x, 1, 7135) < 0.4f ? S.Rock : S.Tan, 9, 0.62f, 0.1f, 0.75f);
                m.Blob(U(V(x, z), h - 1.2), new Vector3(r * 0.95f, 2.2f, r * 0.9f), S.Jungle, (int)x, 0.3f, 0.2f, 1f, null, 10, 5);
            }
            // the two legs
            foreach (var (p, r) in Legs_)
                for (int k = 0; k < 3; k++)
                    m.Crag(U(p + V(Math.Cos(k * 2.1) * r * 0.45, Math.Sin(k * 2.1) * r * 0.45 - (k == 0 ? 1.0 : 0.0)), -1), (float)r * 0.72f, (float)r * 0.72f, k == 0 ? 22f : 14f + 4f * k, k * 40f, 60 + k, k == 1 ? S.Mossy : S.Tan, 8, k == 0 ? 1.15f : 0.7f, 0.1f, 0.7f);
            foreach (var (p, r) in Legs_)   // (the bridge of rock from each leg up into the lip)
                m.Limb(U(p, 17), U(V(p.X + (p.X < 80 ? 3 : -4), -150), 22), (float)r * 1.25f, 4.2f, S.Tan, 9, 3, 0.3f, false, 0.3f, 0.6f);
            // teeth of rock and roots under the lip
            for (int k = 0; k < 40; k++)
            {
                float x = 57f + 43f * Hs(k, 1, 7136), z = -146.5f - 13f * Hs(k, 2, 7136), y = 17.4f;
                if (k % 3 == 0)
                    m.Limb(U(V(x, z), y + 1), U(V(x + 0.6f * (Hs(k, 3, 7136) - 0.5f), z), y - 1.0 - 1.6 * Hs(k, 4, 7136)), 0.6f, 0.05f, S.Rock, 6, k, 0.2f, false, 0.3f, 0.7f);
                else
                    Vine(m, U(V(x, z), y + 0.6), 1.8f + 2.0f * Hs(k, 4, 7136), k);
            }
            // ferns and boulders along the foot of the face, wet and green
            for (int k = 0; k < 60; k++)
            {
                var p = V(49 + 58.0 * Hs(k, 5, 7136), -161.6 + 0.9 * Hs(k, 6, 7136));
                if (k % 3 == 0)
                    m.Crag(U(p), 0.8f, 0.7f, 0.6f + 1.1f * Hs(k, 7, 7136), k * 40f, k, k % 2 == 0 ? S.Mossy : S.Rock, 6, 0.6f, 0.1f, 0.6f);
                else
                    Fern(m, U(p), 0.7f + 0.8f * Hs(k, 7, 7136), k);
            }
            for (int k = 0; k < 46; k++)
            {   // ledges of green up the face
                float x = 48f + 60f * Hs(k, 8, 7136), y = 2f + 9f * Hs(k, 9, 7136);
                Fern(m, U(V(x, -162.4), y), 0.7f + 0.9f * Hs(k, 10, 7136), k + 90);
            }
            // the outside of the lip: vines and bushes hanging down it, clear of the water
            for (int k = 0; k < 56; k++)
            {
                float x = k % 2 == 0 ? 49f + 11f * Hs(k, 11, 7136) : 94.5f + 11f * Hs(k, 11, 7136);
                if (k % 4 == 3)
                    Fern(m, U(V(x, -144.6), 20 + 6 * Hs(k, 12, 7136)), 1.4f + Hs(k, 13, 7136), k + 200);
                else
                    Vine(m, U(V(x, -144.2 - 1.2 * Hs(k, 14, 7136)), 25.5), 5f + 9f * Hs(k, 12, 7136), k + 60);
            }
            m.Commit(Root, "cliff");
            // the hill behind, and the river coming down it
            var back = new WildMesh();
            for (int k = 0; k < 34; k++)
            {
                float a = k / 33f, x = Mathf.Lerp(18f, 146f, a), z = -226f - 16f * Mathf.Sin(a * Mathf.PI) - 9f * Hs(k, 1, 7137), h = 34f + 38f * Mathf.Sin(a * Mathf.PI) + 9f * Hs(k, 2, 7137);
                back.Crag(U(V(x, z), -2), 7f, 7f, h, k * 31f, k, k % 3 == 0 ? S.Rock : S.Tan, 9, 0.6f, 0.15f, 0.8f);
                back.Blob(U(V(x, z), h - 1), new Vector3(8f, 4f, 7f), k % 4 == 0 ? S.Deep : S.Jungle, k, 0.3f, 0.1f, 1f, null, 10, 5);
            }
            back.Commit(Root, "hill behind", true);
            var up = new RockMesh();
            Sheet_(up, 78f, 15f, -205f, 37.6f, -232f, 40f, 10f);
            for (int i = 0; i < 6; i++)
                Sheet_(up, 77f, 33f, -145.4f - 10f * i, 26.3f + 0.35f * i + (i == 5 ? 2f : 0f), -155.4f - 10f * i, 26.65f + 0.35f * (i + 1) + (i >= 4 ? 4f : 0f), 9f);
            up.Commit(Root, "river above", _water, false);
        }

        /// <summary>A level strip of water across x (mid, wide) from z0 to z1.</summary>
        static void Sheet_(RockMesh m, float x, float wide, float z0, float y0, float z1, float y1, float tile)
        {
            int v = m.Vertex(U(V(x - wide * 0.5f, z0), y0), Vector3.up, new Vector2(-wide * 0.5f, z0) / tile, 1f);
            m.Vertex(U(V(x + wide * 0.5f, z0), y0), Vector3.up, new Vector2(wide * 0.5f, z0) / tile, 1f);
            m.Vertex(U(V(x + wide * 0.5f, z1), y1), Vector3.up, new Vector2(wide * 0.5f, z1) / tile, 1f);
            m.Vertex(U(V(x - wide * 0.5f, z1), y1), Vector3.up, new Vector2(-wide * 0.5f, z1) / tile, 1f);
            Face(m, v, U(V(x - wide * 0.5f, z0), y0), U(V(x + wide * 0.5f, z0), y0), U(V(x + wide * 0.5f, z1), y1));
        }

        // ------------------------------------------------------------------ the fall

        void Fall()
        {
            Material M(string name, Color c, float thick, int seed)
            {
                var m = Mats.Unlit(c, name, true);
                m.SetTexture("_BaseMap", FallPic(name, thick, seed));
                return m;
            }
            _fallBack = M("jungle_fall_back", FallC, 1.9f, 7141);
            _fallFront = M("jungle_fall_front", ThreadC, 1.1f, 7151);
            _farFall = M("jungle_fall_far", new Color(0.95f, 1.02f, 0.98f, 0.95f), 1.3f, 7161);
            float x0 = JungleTrack.FallsA.X, x1 = JungleTrack.FallsB.X;
            void Curtain(string name, float z, float bulge, Material mat, float tileU, float tileV, float a0, float a1)
            {
                const int Nu = 34, Nv = 14;
                var m = new RockMesh();
                int first = -1;
                for (int j = 0; j <= Nv; j++)
                    for (int i = 0; i <= Nu; i++)
                    {
                        float u = (float)i / Nu, v = (float)j / Nv, x = Mathf.Lerp(a0, a1, u), y = Mathf.Lerp(-0.6f, FallTop + 0.4f, v);
                        // it shoots out a little over the lip, and hangs in folds
                        float zz = z + bulge * Mathf.Sqrt(1f - v) + 0.45f * Mathf.Sin(x * 0.9f) * (1f - v) + 0.25f * Mathf.Sin(x * 2.3f + 1f) - (v > 0.97f ? 1.6f : 0f);
                        int k = m.Vertex(U(V(x, zz), y), Vector3.back, new Vector2(x / tileU, y / tileV), 1f);
                        if (first < 0) first = k;
                    }
                for (int j = 0; j < Nv; j++)
                    for (int i = 0; i < Nu; i++)
                    {
                        int a = first + j * (Nu + 1) + i;
                        m.Index(a, a + Nu + 1, a + 1);
                        m.Index(a + 1, a + Nu + 1, a + Nu + 2);
                    }
                _falls.Add(m.Commit(Root, name, mat, false)!.GetComponent<Renderer>());
            }
            Curtain("fall", FallZ, 0.9f, _fallBack, 11f, 15f, x0, x1);
            Curtain("fall threads", FallZ + 0.5f, 1.3f, _fallFront, 8f, 12f, x0 + 0.4f, x1 - 0.4f);
            // the one far behind it, down the hill
            var far = new RockMesh();
            int q0 = far.Vertex(U(V(70, -231), 33), Vector3.back, new Vector2(0, 0), 1f);
            far.Vertex(U(V(86, -231), 33), Vector3.back, new Vector2(1.6f, 0), 1f);
            far.Vertex(U(V(85, -234), 72), Vector3.back, new Vector2(1.6f, 2.4f), 1f);
            far.Vertex(U(V(71, -234), 72), Vector3.back, new Vector2(0, 2.4f), 1f);
            far.Index(q0, q0 + 1, q0 + 2);
            far.Index(q0, q0 + 2, q0 + 3);
            far.Commit(Root, "far fall", _farFall, false);
            // spray at its foot, outside and in, and drifting under the lip
            for (int k = 0; k < 64; k++)
                _mists.Add(RockMesh.Put(Root, "mist", SoftPuff.Quad, _mist, false)!.GetComponent<Renderer>());
            // daylight through the water: green on the rock
            foreach (float x in new[] { 64f, 77f, 90f })
                Light(V3(x, 5.5, -149.5), Col(0.5, 1.0, 0.72), 22.0, 46.0);
        }

        float _flood;

        /// <summary>The river and the fall run; the flood (0..1) browns, raises and doubles them.</summary>
        void RiverFrame(double t, float now)
        {
            _flood = T.Erupt == null ? 0f : (float)ManorMotion.Out(T.Erupt, t, 1.6, 4.0);
            if (_river == null)
                return;
            _river.localPosition = Vector3.up * (float)(JungleTrack.WaterY + 0.24 * _flood + 0.02 * Math.Sin(now * 1.1));
            var brown = new Color(BrownC.r, BrownC.g, BrownC.b);
            _water.SetColor(BaseId, Color.Lerp(ClearC, BrownC, _flood));
            _run += Time.deltaTime * Mathf.Lerp(0.16f, 0.6f, _flood);
            _drop += Time.deltaTime * (Calm.On ? Mathf.Lerp(0.35f, 0.5f, _flood) : Mathf.Lerp(0.95f, 1.6f, _flood))   /* (light and dark bands going by: under one in two seconds) */;
            _water.SetVector(MapSt, new Vector4(1f, 1f, 0.02f * Mathf.Sin(now * 0.7f), -_run * 0.6f));
            _foam.SetVector(MapSt, new Vector4(1f, 1f, 0f, -_run));
            _foam.SetColor(BaseId, (Calm.On ? Color.Lerp(new Color(0.6f, 0.86f, 0.77f, 0.35f), new Color(0.7f, 0.57f, 0.36f, 0.7f), _flood) : Color.Lerp(new Color(0.94f, 1f, 0.95f, 0.5f), new Color(1f, 0.92f, 0.74f, 0.98f), _flood))   /* (close to the water's own tone) */);
            _fallBack.SetVector(MapSt, new Vector4(1f, 1f, 0f, _drop * 0.8f));
            _fallFront.SetVector(MapSt, new Vector4(1f, 1f, 0.01f * Mathf.Sin(now * 2f), _drop));
            _farFall.SetVector(MapSt, new Vector4(1f, 1f, 0f, _drop * 0.35f));
            _fallBack.SetColor(BaseId, Color.Lerp(FallC, new Color(0.74f, 0.66f, 0.42f, 0.96f), _flood));
            _fallFront.SetColor(BaseId, Color.Lerp(ThreadC, new Color(1.02f, 0.95f, 0.78f, 0.98f), _flood));
            for (int k = 0; k < _mists.Count; k++)
            {
                var r = _mists[k];
                float f = Mathf.Repeat(Hs(k, 1, 7171) + now * (0.14f + 0.1f * Hs(k, 2, 7171)), 1f), x = Mathf.Lerp(61f, 93f, Hs(k, 3, 7171)) + 2.5f * Mathf.Sin(now * 0.4f + k);
                bool inside = k % 4 == 0;
                float z = inside ? FallZ - 0.6f - 2.0f * f : FallZ + 1.6f + (2f + 6f * f) * (0.4f + Hs(k, 4, 7171));
                r.transform.localPosition = U(V(x, z), 0.2 + (inside ? 1.6 : 6.0) * f * (0.5 + Hs(k, 5, 7171)));
                r.transform.localScale = Vector3.one * ((inside ? 0.7f : 1.8f) + (inside ? 0.9f : 2.8f) * f) * (1f + 0.6f * _flood);
                SoftPuff.Face(r.transform, k * 47f + now * (k % 2 == 0 ? 9f : -7f));
                SoftPuff.Fade(r, _mpb!, Mathf.Min(1f, Mathf.Min(f * 5f, 1.6f * (1f - f))) * (inside ? 0.6f : 1f));
            }
        }

        float _run, _drop;
        static readonly Color FallC = new Color(0.56f, 0.9f, 0.8f, 0.86f), ThreadC = new Color(1.08f, 1.17f, 1.13f, 0.92f);
    }
}
