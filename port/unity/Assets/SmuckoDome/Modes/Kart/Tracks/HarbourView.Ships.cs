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
    /// <summary>The two ships of the battle: the pirates' man-of-war, open along her waist from her stern cabin to her bow gate so that karts can
    /// drive her length, and the navy's first-rate out at sea, which rolls. Both made of the same parts: a planked hull with its ports, masts
    /// on legs (nothing stands in the lane), bellied sails, shrouds, a lit stern, a flag that flies.</summary>
    public sealed partial class HarbourView
    {
        sealed class Ship
        {
            public bool Enemy;
            public Transform Body = null!;
            public float Len, Full, Gate, Keel, Top, Deck;
            public readonly List<(Transform Gun, float Side, int K)> Guns = new List<(Transform, float, int)>();
            public readonly List<Transform> Sails = new List<Transform>();
        }

        readonly List<Ship> _ships = new List<Ship>();

        /// <summary>A cannon, its muzzle along +z, its trunnions at the origin's height over its wheels (about 3 m long).</summary>
        static ToyMesh CannonMesh(C carriage = C.Rust, float big = 1f)
        {
            var m = new ToyMesh { At = Matrix4x4.Scale(Vector3.one * big) };
            var along = Quaternion.Euler(90, 0, 0);
            m.Lathe(new Vector3(0, 0.95f, -1.15f), C.Dark, new[] { (0f, -0.34f), (0.1f, -0.32f), (0.12f, -0.2f), (0.06f, -0.14f), (0.3f, -0.02f), (0.34f, 0.05f), (0.34f, 0.3f), (0.38f, 0.32f), (0.38f, 0.44f), (0.32f, 0.47f), (0.29f, 1.2f), (0.33f, 1.23f), (0.33f, 1.33f), (0.27f, 1.36f), (0.23f, 2.35f), (0.31f, 2.5f), (0.31f, 2.66f), (0.17f, 2.68f), (0.16f, 2.3f), (0f, 2.3f) }, 14, along);
            foreach (float x in new[] { -1f, 1f })
            {
                m.Box(new Vector3(x * 0.42f, 0.55f, -0.75f), new Vector3(0.16f, 0.5f, 1.7f), carriage).Box(new Vector3(x * 0.42f, 0.86f, -0.45f), new Vector3(0.16f, 0.24f, 0.9f), carriage).Rod(new Vector3(0, 0.95f, -0.1f), new Vector3(x * 0.52f, 0.95f, -0.1f), 0.09f, C.Dark, 8);
                foreach (float z in new[] { -1.35f, -0.15f })
                    m.Rod(new Vector3(x * 0.42f, 0.27f, z), new Vector3(x * 0.64f, 0.27f, z), 0.27f, C.Brown, 12).Rod(new Vector3(x * 0.62f, 0.27f, z), new Vector3(x * 0.68f, 0.27f, z), 0.08f, C.Dark, 8);
            }
            m.Box(new Vector3(0, 0.42f, -0.75f), new Vector3(0.9f, 0.14f, 1.3f), carriage).Box(new Vector3(0, 0.68f, -1.3f), new Vector3(0.4f, 0.14f, 0.5f), C.Tan);
            return m;
        }

        Mesh? _cannonMesh;

        Transform Cannon(Transform parent, Vector3 at, Quaternion rot, float size = 1f)
        {
            _cannonMesh ??= CannonMesh().Done("cannon");
            var g = RockMesh.Put(parent, "cannon", _cannonMesh, ToyMesh.Mat, true)!.transform;
            g.localPosition = at;
            g.localRotation = rot;
            g.localScale = Vector3.one * size;
            return g;
        }

        /// <summary>A sail of canvas hung from a yard: hb and ht half wide at its foot and its head, bellied out along +z.</summary>
        static void Sail(WildMesh m, Vector3 foot, float high, float hb, float ht, float belly, S s, int seed, float torn = 0f)
        {
            const int Nx = 10, Ny = 7;
            Vector3 P(int i, int j)
            {
                float u = (float)i / Nx * 2f - 1f, v = (float)j / Ny, w = Mathf.Lerp(hb, ht, v), sag = (1f - v) * 0.1f * high * (u * u - 0.6f);
                return foot + new Vector3(u * w, v * high - sag * -1f * (v < 0.99f ? 1f : 0f), belly * (1f - u * u) * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 0.97f, v)));
            }
            for (int j = 0; j < Ny; j++)
                for (int i = 0; i < Nx; i++)
                {
                    if (torn > 0f && Hs(i / 2 + j * 7, i % 2, seed) < torn * (1.4f - (float)j / Ny))
                        continue;
                    Vector3 a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), d = P(i, j + 1);
                    float t = 0.36f + 0.3f * j / Ny + 0.2f * (i + 0.5f) / Nx, patch = Hs(i, j, seed + 3) < 0.05f ? -0.2f : 0f;
                    m.Quad(a, b, c, d, Vector3.forward, s, t + patch, t + 0.05f + patch, i * 0.31f, i * 0.31f + 0.3f);
                }
        }

        static void Rope(WildMesh m, Vector3 a, Vector3 b, float r = 0.045f, float sag = 0f, S s = S.Tar, int parts = 1)
        {
            for (int k = 0; k < parts; k++)
            {
                Vector3 P(float f) => Vector3.Lerp(a, b, f) + Vector3.down * (sag * 4f * f * (1f - f));
                m.Limb(P((float)k / parts), P((k + 1f) / parts), r, r, s, 4, 0, 0f, false, 0.5f, 0.6f);
            }
        }

        /// <summary>A mast at z: on two legs from the gangways where the lane goes under it, or one pole; yards, sails, a top, shrouds either side.</summary>
        void Mast(WildMesh wood, WildMesh cloth, Ship sh, float z, float tall, float wide, bool legs, S canvas, int seed, float torn)
        {
            float join = legs ? 11.5f : sh.Deck, r = tall * 0.0125f;
            float half = Beam(z / sh.Len, sh.Full, sh.Gate) * 0.95f;
            if (legs)
                foreach (float x in new[] { -1f, 1f })
                {
                    wood.Limb(new Vector3(x * 4.5f, SideTop - 0.2f, z), new Vector3(x * 0.25f, join + 0.4f, z), r * 1.15f, r * 0.95f, S.Bark, 9, seed, 0.05f, false, 0.45f, 0.75f);
                    foreach (float f in new[] { 0.12f, 0.5f, 0.88f })
                        wood.Limb(Vector3.Lerp(new Vector3(x * 4.5f, SideTop, z), new Vector3(x * 0.25f, join, z), f), Vector3.Lerp(new Vector3(x * 4.5f, SideTop, z), new Vector3(x * 0.25f, join, z), f + 0.05f), r * 1.35f, r * 1.35f, S.Tar, 9);
                }
            wood.Limb(new Vector3(0, join - (legs ? 0.6f : 0f), z), new Vector3(0, tall * 0.62f, z), r * 1.25f, r, S.Bark, 10, seed, 0.04f, false, 0.45f, 0.75f);
            wood.Limb(new Vector3(0, tall * 0.6f, z + 0.1f), new Vector3(0, tall, z + 0.1f), r * 0.75f, r * 0.35f, S.Bark, 8, seed, 0f, true, 0.5f, 0.85f);
            // the top: a platform a man can stand on
            float ty = tall * 0.61f;
            wood.Limb(new Vector3(0, ty - 0.7f, z), new Vector3(0, ty, z), 0.5f, 1.7f, S.Plank, 12, seed, 0f, true, 0.2f, 0.5f);
            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.PI / 5f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.6f, o2 = new Vector3(Mathf.Cos(a + 0.6283f), 0, Mathf.Sin(a + 0.6283f)) * 1.6f, c = new Vector3(0, ty, z);
                wood.Limb(c + o, c + o + Vector3.up * 0.8f, 0.05f, 0.05f, S.Plank, 4);
                wood.Limb(c + o + Vector3.up * 0.8f, c + o2 + Vector3.up * 0.8f, 0.06f, 0.06f, S.Plank, 4);
            }
            // three sails, each on its yard
            float y0 = legs ? join + 1.2f : sh.Deck + 5.5f;
            var steps = new[] { (y0, tall * 0.56f, 1f, 0.86f), (tall * 0.6f, tall * 0.79f, 0.84f, 0.62f), (tall * 0.81f, tall * 0.93f, 0.6f, 0.42f) };
            for (int k = 0; k < steps.Length; k++)
            {
                var (lo, hi, fb, ft) = steps[k];
                float zz = z + 0.7f;
                wood.Limb(new Vector3(-wide * ft * 1.1f, hi + 0.15f, zz), new Vector3(0, hi + 0.15f, zz), 0.1f, 0.2f, S.Bark, 7, 0, 0, true, 0.5f, 0.6f).Limb(new Vector3(wide * ft * 1.1f, hi + 0.15f, zz), new Vector3(0, hi + 0.15f, zz), 0.1f, 0.2f, S.Bark, 7, 0, 0, true, 0.5f, 0.6f);
                bool striped = !sh.Enemy && k == 0;
                Sail(cloth, new Vector3(0, lo, zz + 0.1f), hi - lo, wide * fb, wide * ft, wide * 0.24f, canvas, seed + k * 5, torn);
                if (striped)   // (the pirates' own colours: a dyed band across the course)
                    Sail(cloth, new Vector3(0, lo + (hi - lo) * 0.36f, zz + 0.22f), (hi - lo) * 0.22f, wide * 0.93f, wide * 0.9f, wide * 0.245f, S.Paint, seed + 40, 0f);
                foreach (float x in new[] { -1f, 1f })
                {
                    Rope(wood, new Vector3(x * wide * ft * 1.05f, hi + 0.1f, zz), new Vector3(0, hi + tall * 0.07f, z));
                    Rope(wood, new Vector3(x * wide * fb, lo, zz), new Vector3(x * half * 0.9f, sh.Top, z - 4f), 0.035f, 0.5f, S.Tar, 3);
                }
            }
            // shrouds and ratlines up to the top
            foreach (float x in new[] { -1f, 1f })
            {
                var top = new Vector3(x * 1.4f, ty, z);
                Vector3 Foot(int k) => new Vector3(x * half * 1.02f, sh.Top - 0.2f, z - 2.6f + 1.3f * k);
                for (int k = 0; k < 5; k++)
                    Rope(wood, Foot(k), top + Vector3.forward * (0.15f * (k - 2)), 0.05f);
                for (int q = 1; q < 13; q++)
                    Rope(wood, Vector3.Lerp(Foot(0), top, q / 14f), Vector3.Lerp(Foot(4), top, q / 14f), 0.03f, 0f, S.Rope);
            }
        }

        /// <summary>The planked side of a ship: strakes from the keel's shade to the rail, in bands of paint, her ports along it.</summary>
        void Planking(WildMesh m, Ship sh, float x, (float Y, S Strip, float Tone, float Out)[] bands, float sheer, float from = 0f)
        {
            const int N = 34;
            float Y(float f, float y) => y + sheer * Mathf.Pow(Mathf.Abs(2f * f - 0.9f), 2.2f) * Mathf.InverseLerp(sh.Keel, sh.Top, y);
            Vector3 P(float f, float y, float o)
            {
                float h = Mathf.InverseLerp(sh.Keel, sh.Top, y), w = Beam(f, sh.Full, sh.Gate) * (1f - 0.3f * (1f - h) * (1f - h) - 0.07f * Mathf.Max(0f, h - 0.45f)) + o;
                return new Vector3(x * w, Y(f, y), f * sh.Len + (f > 0.98f ? 1.4f * h : 0f));
            }
            for (int j = 0; j < bands.Length - 1; j++)
            {
                var (y0, s, tone, o) = bands[j];
                float y1 = bands[j + 1].Y;
                int rows = Math.Max(1, (int)Mathf.Round((y1 - y0) / 0.55f));
                for (int q = 0; q < rows; q++)
                    for (int i = 0; i < N; i++)
                    {
                        float f0 = Mathf.Lerp(from, 1f, (float)i / N), f1 = Mathf.Lerp(from, 1f, (i + 1f) / N), a = Mathf.Lerp(y0, y1, (float)q / rows), b = Mathf.Lerp(y0, y1, (q + 0.94f) / rows);
                        float t = tone + 0.2f * (Hs(i / 3 + q * 5, j, 9901) - 0.5f);
                        m.Quad(P(f0, a, o), P(f1, a, o), P(f1, b, o - 0.03f), P(f0, b, o - 0.03f), new Vector3(x, 0.15f, 0), s, t - 0.06f, t + 0.08f, i * 0.8f, i * 0.8f + 0.8f);
                    }
                // (a wale's top edge)
                if (o > 0.05f)
                    for (int i = 0; i < N; i++)
                    {
                        float f0 = Mathf.Lerp(from, 1f, (float)i / N), f1 = Mathf.Lerp(from, 1f, (i + 1f) / N);
                        m.Quad(P(f0, y1, o), P(f1, y1, o), P(f1, y1, -0.1f), P(f0, y1, -0.1f), Vector3.up, s, tone + 0.25f, tone + 0.25f);
                        m.Quad(P(f0, y0, o), P(f1, y0, o), P(f1, y0, -0.1f), P(f0, y0, -0.1f), Vector3.down, s, 0.1f, 0.1f);
                    }
            }
        }

        /// <summary>A gun port: a dark square, its red lid propped open over it.</summary>
        static void Port(WildMesh m, Vector3 at, float x, float w)
        {
            m.Box(at, new Vector3(0.14f, w, w), S.Dark, null, 0.3f);
            foreach (float s in new[] { -1f, 1f })
                m.Box(at + new Vector3(x * 0.03f, 0, s * (w * 0.5f + 0.06f)), new Vector3(0.18f, w + 0.24f, 0.12f), S.Ochre, null, 0.5f).Box(at + new Vector3(x * 0.03f, s * (w * 0.5f + 0.06f), 0), new Vector3(0.18f, 0.12f, w), S.Ochre, null, 0.5f);
            m.Box(at + new Vector3(x * w * 0.42f, w * 0.72f, 0), new Vector3(w, 0.1f, w), S.Paint, Quaternion.Euler(0, 0, x * 24f), 0.6f);
        }

        /// <summary>A lit window in a gilt frame, looking along `o`.</summary>
        static void Pane(WildMesh frame, RockMesh glow, Vector3 at, Vector3 o, float w, float h, S trim = S.Ochre, bool round = true)
        {
            var r = Vector3.Cross(Vector3.up, o).normalized;
            const int N = 5;
            float Top(float u) => round ? h * 0.5f - 0.3f * w * u * u : h * 0.5f;
            for (int k = 0; k < N; k++)
            {
                float u0 = -1f + 2f * k / N, u1 = u0 + 2f / N;
                glow.Quad(at + r * (u0 * w * 0.5f) + Vector3.down * h * 0.5f, at + r * (u1 * w * 0.5f) + Vector3.down * h * 0.5f, at + r * (u1 * w * 0.5f) + Vector3.up * Top(u1), at + r * (u0 * w * 0.5f) + Vector3.up * Top(u0), o, 2f);
                frame.Limb(at + r * (u0 * w * 0.53f) + Vector3.up * Top(u0) + o * 0.05f, at + r * (u1 * w * 0.53f) + Vector3.up * Top(u1) + o * 0.05f, 0.075f, 0.075f, trim, 4, 0, 0, false, 0.5f, 0.7f);
            }
            var q = Quaternion.LookRotation(o, Vector3.up);
            foreach (float s in new[] { -1f, 1f })
                frame.Box(at + r * (s * w * 0.53f) + o * 0.05f - Vector3.up * (h * 0.02f), new Vector3(0.13f, h * 0.96f, 0.13f), trim, q, 0.6f);
            frame.Box(at + Vector3.down * h * 0.52f + o * 0.1f, new Vector3(w * 1.2f, 0.14f, 0.3f), trim, q, 0.6f);
            frame.Box(at + o * 0.03f, new Vector3(0.06f, h * 0.95f, 0.06f), S.Tar, q, 0.5f).Box(at + o * 0.03f - Vector3.up * h * 0.05f, new Vector3(w, 0.06f, 0.06f), S.Tar, q, 0.5f);
        }

        Material? _paneM, _lampM;
        // LARGE: rows of lit panes beside the road
        Material PaneM => _paneM ??= Mats.Glowing(Calm.On ? new Color(0.6f, 0.4f, 0.18f) : new Color(0.9f, 0.6f, 0.25f), Calm.On ? new Color(0.6f, 0.34f, 0.12f) : new Color(1.9f, 1.05f, 0.36f), "cove_pane"   /* (rows of them stand right by the road) */);
        Material LampM => _lampM ??= Mats.Glowing(new Color(1f, 0.72f, 0.35f), (Calm.On ? new Color(1.3f, 0.75f, 0.28f) : new Color(3.4f, 1.9f, 0.7f)), "cove_lamp");

        /// <summary>A ship's lantern on `m`'s own ground: an iron cage round a flame.</summary>
        static void Lantern(WildMesh m, RockMesh glow, Vector3 at, float r = 0.2f)
        {
            glow.Blob(at, r * 0.72f);
            m.Box(at + Vector3.up * r * 1.35f, new Vector3(r * 1.9f, r * 0.35f, r * 1.9f), S.Tar, null, 0.5f).Box(at + Vector3.up * r * 1.7f, new Vector3(r, r * 0.4f, r), S.Tar, null, 0.5f).Box(at - Vector3.up * r * 1.3f, new Vector3(r * 1.7f, r * 0.3f, r * 1.7f), S.Tar, null, 0.5f);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    m.Limb(at + new Vector3(x * r * 0.75f, -r * 1.2f, z * r * 0.75f), at + new Vector3(x * r * 0.75f, r * 1.2f, z * r * 0.75f), r * 0.1f, r * 0.1f, S.Tar, 4);
        }

        /// <summary>Balusters and a rail along a to b.</summary>
        static void Rail(WildMesh m, Vector3 a, Vector3 b, float h, S s, float step = 0.7f, float r = 0.07f)
        {
            int n = Math.Max(1, (int)(Vector3.Distance(a, b) / step));
            for (int k = 0; k <= n; k++)
            {
                var p = Vector3.Lerp(a, b, (float)k / n);
                m.Limb(p, p + Vector3.up * h * 0.5f, r * 0.7f, r * 1.4f, s, 5, 0, 0, false, 0.3f, 0.6f).Limb(p + Vector3.up * h * 0.5f, p + Vector3.up * h, r * 1.4f, r * 0.7f, s, 5, 0, 0, false, 0.6f, 0.5f);
            }
            m.Limb(a + Vector3.up * h, b + Vector3.up * h, r * 1.7f, r * 1.7f, s, 5, 0, 0, true, 0.6f, 0.75f).Limb(a, b, r * 1.4f, r * 1.4f, s, 5, 0, 0, true, 0.4f, 0.5f);
        }

        void Warships()
        {
            var (a, d, len) = Hull(false);
            var pir = new Ship { Len = len, Full = 7.1f, Gate = 4.3f, Keel = -3.2f, Top = RailTop - 0.2f, Deck = SideTop, Body = Node("warship") };
            pir.Body.localPosition = U(a, 0.2);
            pir.Body.localRotation = Along(d);
            _ships.Add(pir);
            Pirates(pir);
            var (ea, ed, el) = Hull(true);
            var nav = new Ship { Enemy = true, Len = el, Full = 9.6f, Gate = 0.35f, Keel = -3.5f, Top = 7.6f, Deck = 6.4f, Body = Node("enemy ship") };
            nav.Body.localPosition = U(ea, -0.5);
            nav.Body.localRotation = Along(ed);
            _ships.Add(nav);
            Navy(nav);
        }

        void Pirates(Ship sh)
        {
            WildMesh hull = new WildMesh(), wood = new WildMesh(), cloth = new WildMesh(), rail = new WildMesh();
            var glow = new RockMesh();
            var lamp = new RockMesh();
            var bands = new[]
            {
                (sh.Keel, S.Tar, 0.35f, 0f), (-0.4f, S.Tar, 0.6f, 0.14f), (0.0f, S.Paint, 0.42f, 0f), (0.75f, S.Tar, 0.55f, 0.02f), (2.75f, S.Ochre, 0.5f, 0.12f), (3.05f, S.Paint, 0.5f, 0f), (sh.Top - 0.1f, S.Tar, 0.7f, 0.16f), (sh.Top + 0.15f, S.Tar, 0f, 0f),
            };
            foreach (float x in new[] { -1f, 1f })
            {
                Planking(hull, sh, x, bands, 0.9f);
                // the inside: gangway planks on top, posts and dark gun bays under it, a rope rail along the lane
                const int N = 36;
                for (int i = 0; i < N; i++)
                {
                    float z0 = 13f + (sh.Len - 13f) * i / N, z1 = 13f + (sh.Len - 13f) * (i + 0.93f) / N, h0 = Beam(z0 / sh.Len, sh.Full, sh.Gate) * 0.95f, h1 = Beam(z1 / sh.Len, sh.Full, sh.Gate) * 0.95f, t = 0.45f + 0.3f * Hs(i, (int)x + 2, 9911);
                    rail.Quad(new Vector3(x * SideIn, SideTop, z0), new Vector3(x * h0, SideTop, z0), new Vector3(x * h1, SideTop, z1), new Vector3(x * SideIn, SideTop, z1), Vector3.up, S.Plank, t, t + 0.12f, 0f, 3f);
                    rail.Quad(new Vector3(x * SideIn, SideTop - 0.3f, z0), new Vector3(x * SideIn, SideTop, z0), new Vector3(x * SideIn, SideTop, z1), new Vector3(x * SideIn, SideTop - 0.3f, z1), new Vector3(-x, 0, 0), S.Ochre, 0.4f, 0.5f);
                    // (her side from within, over the gangway and behind the guns)
                    rail.Quad(new Vector3(x * h0, 0f, z0), new Vector3(x * h1, 0f, z1), new Vector3(x * h1, SideTop - 0.05f, z1), new Vector3(x * h0, SideTop - 0.05f, z0), new Vector3(-x, 0, 0), S.Paint, 0.12f, 0.3f);
                    rail.Quad(new Vector3(x * h0, SideTop, z0), new Vector3(x * h1, SideTop, z1), new Vector3(x * h1, sh.Top + 0.1f, z1), new Vector3(x * h0, sh.Top + 0.1f, z0), new Vector3(-x, 0, 0), S.Paint, 0.35f, 0.6f);
                }
                for (float z = 14.5f; z < sh.Len - 1f; z += 3.25f)
                    rail.Box(new Vector3(x * (SideIn + 0.12f), SideTop * 0.5f, z), new Vector3(0.24f, SideTop, 0.24f), S.Plank, null, 0.55f).Box(new Vector3(x * (SideIn + 0.12f), SideTop - 0.5f, z), new Vector3(0.36f, 0.3f, 0.36f), S.Ochre, null, 0.55f);
                Rail(rail, new Vector3(x * SideIn, SideTop, 13.2f), new Vector3(x * SideIn, SideTop, sh.Len - 0.8f), 0.85f, S.Plank, 1.1f);
                // guns, each at its port
                for (int k = 0; k < CoveMotion.Guns; k++)
                {
                    float z = sh.Len * (0.24f + 0.56f * k / (CoveMotion.Guns - 1)), h = Beam(z / sh.Len, sh.Full, sh.Gate);
                    Port(hull, new Vector3(x * (h - 0.02f), 1.45f, z), x, 1.05f);
                    var g = Cannon(sh.Body, new Vector3(x * (h - 1.5f), 0.05f, z), Quaternion.Euler(0, x * 90f, 0));
                    sh.Guns.Add((g, x, k));
                }
                // barrels, shot, coils of rope in the bays between
                for (int k = 0; k < CoveMotion.Guns - 1; k++)
                {
                    float z = sh.Len * (0.24f + 0.56f * (k + 0.5f) / (CoveMotion.Guns - 1));
                    if ((k + (x > 0 ? 1 : 0)) % 2 == 0)
                        Barrel(rail, new Vector3(x * 4.6f, 0, z), Quaternion.identity, 0.48f, 1.15f, k);
                    else
                        for (int q = 0; q < 10; q++)
                            rail.Blob(new Vector3(x * 4.6f + ((q % 4) - 1.5f) * 0.3f * (q < 4 ? 1f : 0.7f), 0.18f + (q < 4 ? 0f : q < 8 ? 0.02f : 0.28f), z + (q / 4 - 0.5f) * 0.32f), Vector3.one * 0.17f, S.Dark, q, 0f, 0.4f, 1f, null, 7, 5);
                }
            }
            // the deck's own planks, on the land's own height
            var deck = new WildMesh();
            Vector3 On(float x, float z, float up) => new Vector3(x, (float)Lie(Hull(false).C + Hull(false).D * z + new Vec2(-Hull(false).D.Y, Hull(false).D.X) * x) - 0.2f + up, z);
            for (int k = 0; k < (int)(sh.Len / 3.6f); k++)
                for (int q = 0; q < 16; q++)
                {
                    float x0 = -SideIn - 0.1f + q * (2f * SideIn + 0.2f) / 16f, x1 = x0 + (2f * SideIn + 0.2f) / 16f - 0.035f, z0 = k * 3.6f + (q % 3) * 1.2f, t = 0.45f + 0.35f * Hs(k, q, 9912);
                    if (q % 4 == 0)   // (coarser boards under the guns, out to her sides)
                        foreach (float s in new[] { -1f, 1f })
                        {
                            float a0 = SideIn + 0.1f + q * 0.21f, a1 = a0 + 0.8f, hh = Beam(z0 / sh.Len, sh.Full, sh.Gate) * 0.96f;
                            if (a0 < hh)
                                deck.Quad(new Vector3(s * a0, 0.03f, z0), new Vector3(s * Mathf.Min(a1, hh), 0.03f, z0), new Vector3(s * Mathf.Min(a1, hh), 0.03f, z0 + 3.56f), new Vector3(s * a0, 0.03f, z0 + 3.56f), Vector3.up, S.Plank, t - 0.15f, t - 0.05f);
                        }
                    deck.Quad(On(x0, z0, 0.07f), On(x1, z0, 0.07f), On(x1, z0 + 3.56f, 0.07f), On(x0, z0 + 3.56f, 0.07f), Vector3.up, S.Plank, t, t + 0.1f);
                }
            for (int k = 0; k < 20; k++)
                deck.Quad(On(-SideIn - 0.2f, sh.Len * k / 20f, 0.045f), On(SideIn + 0.2f, sh.Len * k / 20f, 0.045f), On(SideIn + 0.2f, sh.Len * (k + 1) / 20f, 0.045f), On(-SideIn - 0.2f, sh.Len * (k + 1) / 20f, 0.045f), Vector3.up, S.Tar, 0.1f, 0.1f);
            SternCastle(hull, glow, lamp, sh, -1.4f, 13.2f, 7.0f, 13.0f, 6.9f, S.Tar, S.Paint);
            // the bow: the gate's two cheeks curve up and meet over the lane; the beak, the bowsprit, the gilt skeleton at her head
            float L = sh.Len;
            for (int k = 0; k < 9; k++)
            {
                float f0 = k / 9f, f1 = (k + 1f) / 9f;
                foreach (float x in new[] { -1f, 1f })
                {
                    Vector3 P(float f) => new Vector3(x * 4.35f * Mathf.Cos(f * Mathf.PI * 0.5f), sh.Top - 0.3f + 5.2f * Mathf.Sin(f * Mathf.PI * 0.5f), L + 1.2f + 2.6f * f * f);
                    hull.Limb(P(f0), P(f1), 0.62f, 0.62f, S.Tar, 8, 0, 0, false, 0.4f, 0.6f);
                    hull.Limb(P(f0) + new Vector3(0, 0.45f, 0.35f), P(f1) + new Vector3(0, 0.45f, 0.35f), 0.2f, 0.2f, S.Ochre, 6, 0, 0, false, 0.5f, 0.7f);
                    // (planks from the cheeks back to the gangways: a little forecastle roof, clear over the lane)
                    Vector3 b0 = P(f0) + Vector3.up * 0.4f, b1 = P(f1) + Vector3.up * 0.4f;
                    hull.Quad(b0, b1, new Vector3(b1.x * 1.2f, b1.y - 0.2f, L - 8f), new Vector3(b0.x * 1.2f, b0.y - 0.2f, L - 8f), Vector3.up, k % 2 == 0 ? S.Plank : S.Tar, 0.4f, 0.55f, 0f, 5f);
                }
            }
            wood.Limb(new Vector3(0, 8.9f, L - 9f), new Vector3(0, 16.5f, L + 17f), 0.55f, 0.24f, S.Bark, 10, 0, 0, true, 0.45f, 0.75f);
            Rope(wood, new Vector3(0, 16.3f, L + 16.5f), new Vector3(0, 27f, L * 0.8f), 0.06f);
            Rope(wood, new Vector3(0, 13.5f, L + 7f), new Vector3(0, 22f, L * 0.8f), 0.06f);
            for (int q = 0; q < 2; q++)
            {   // (jibs)
                Vector3 p0 = new Vector3(0, 15.6f - 3.4f * q, L + 14.5f - 7f * q), p1 = new Vector3(0, 26f - 5f * q, L * 0.8f + 1.2f), p2 = new Vector3(1.6f, 13.0f - 0.8f * q, L * 0.8f + 4.5f - q);
                for (int k = 0; k < 6; k++)
                {
                    float f0 = k / 6f, f1 = (k + 1f) / 6f;
                    Vector3 B(float f) => Vector3.right * (1.6f * Mathf.Sin(f * Mathf.PI));
                    cloth.Quad(Vector3.Lerp(p0, p1, f0), Vector3.Lerp(p2, p1, f0) + B(f0), Vector3.Lerp(p2, p1, f1) + B(f1), Vector3.Lerp(p0, p1, f1), new Vector3(1, 0.2f, 0), S.Sail, 0.55f + 0.03f * k, 0.58f + 0.03f * k);
                }
            }
            var head = new ToyMesh { At = Matrix4x4.TRS(new Vector3(0, 8.4f, L + 4.3f), Quaternion.Euler(28f, 0, 0), Vector3.one * 2.3f) };
            Skeleton(head, C.Gold, true);
            head.Lathe(new Vector3(0, 1.62f, 0), C.Red, new[] { (0.24f, 0f), (0.25f, 0.1f), (0.14f, 0.22f), (0f, 0.25f) }, 10).Put(sh.Body, "figurehead");
            // her masts, on legs over the lane
            Mast(wood, cloth, sh, L * 0.32f, 36f, 9.5f, true, S.Sail, 11, 0.05f);
            Mast(wood, cloth, sh, L * 0.56f, 42f, 11f, true, S.Sail, 12, 0.08f);
            Mast(wood, cloth, sh, L * 0.8f, 35f, 9f, true, S.Sail, 13, 0.05f);
            Rope(wood, new Vector3(0, 25.5f, L * 0.56f), new Vector3(0, 21.5f, L * 0.32f), 0.06f, 0.8f, S.Tar, 4);
            Rope(wood, new Vector3(0, 25.5f, L * 0.56f), new Vector3(0, 21f, L * 0.8f), 0.06f, 0.8f, S.Tar, 4);
            // lamps on the legs, over the lane
            foreach (float f in new[] { 0.32f, 0.56f, 0.8f })
                foreach (float x in new[] { -1f, 1f })
                    Lantern(wood, lamp, new Vector3(x * 3.6f, 5.9f, L * f - 0.5f), 0.26f);
            hull.Commit(sh.Body, "warship hull");
            rail.Commit(sh.Body, "warship waist");
            deck.Commit(sh.Body, "warship deck", false);
            wood.Commit(sh.Body, "warship rigging");
            cloth.Commit(sh.Body, "warship sails");
            glow.Commit(sh.Body, "warship windows", PaneM, false);
            lamp.Commit(sh.Body, "warship lamps", LampM, false);
            Flag(sh.Body, new Vector3(0, 41.8f, L * 0.56f), 6.5f, 4f, false);
            Flag(sh.Body, new Vector3(0, 35.8f, L * 0.32f), 4.5f, 1.6f, null);
            Flag(sh.Body, new Vector3(0, 34.8f, L * 0.8f), 4.5f, 1.6f, null);
            var (a, d, _) = Hull(false);
            Light(W3(a + d * 6.5f, 5.6), Col(1.0, 0.62, 0.3), 18.0, 55.0);
            Gangplanks();
        }

        void Navy(Ship sh)
        {
            WildMesh hull = new WildMesh(), wood = new WildMesh(), cloth = new WildMesh();
            RockMesh glow = new RockMesh(), lamp = new RockMesh();
            var bands = new[]
            {
                (sh.Keel, S.Tar, 0.4f, 0f), (0.6f, S.Tar, 0.6f, 0.16f), (1.1f, S.Tar, 0.55f, 0f), (2.6f, S.Trim, 0.55f, 0f), (4.9f, S.Tar, 0.6f, 0.14f), (5.4f, S.Trim, 0.55f, 0f), (6.9f, S.Canvas2, 0.35f, 0.03f), (sh.Top - 0.1f, S.Ochre, 0.55f, 0.16f), (sh.Top + 0.15f, S.Ochre, 0f, 0f),
            };
            foreach (float x in new[] { -1f, 1f })
            {
                Planking(hull, sh, x, bands, 1.6f);
                for (int k = 0; k < CoveMotion.Guns; k++)
                {
                    float z = sh.Len * (0.24f + 0.56f * k / (CoveMotion.Guns - 1)), h = Beam(z / sh.Len, sh.Full, sh.Gate);
                    Port(hull, new Vector3(x * (h * 0.985f), 3.8f, z), x, 1.2f);
                    sh.Guns.Add((Cannon(sh.Body, new Vector3(x * (h - 1.35f), 2.75f, z), Quaternion.Euler(0, x * 90f, 0), 1.1f), x, k));
                    if (k < CoveMotion.Guns - 1)
                        Port(hull, new Vector3(x * (Beam((z + 3.4f) / sh.Len, sh.Full, sh.Gate) * 0.96f), 6.1f, z + 3.9f), x, 0.85f);
                }
            }
            for (int i = 0; i < 40; i++)
            {
                float z0 = sh.Len * i / 40f, z1 = sh.Len * (i + 1) / 40f, h0 = Beam(i / 40f, sh.Full, sh.Gate) * 0.95f, h1 = Beam((i + 1) / 40f, sh.Full, sh.Gate) * 0.95f;
                hull.Quad(new Vector3(-h0, sh.Deck, z0), new Vector3(h0, sh.Deck, z0), new Vector3(h1, sh.Deck, z1), new Vector3(-h1, sh.Deck, z1), Vector3.up, S.Plank, 0.5f + 0.2f * Hs(i, 1, 9913), 0.6f, 0f, 9f);
            }
            SternCastle(hull, glow, lamp, sh, -1.8f, 15f, 9.2f, 16.5f, 0f, S.Trim, S.Canvas2);
            float L = sh.Len;
            wood.Limb(new Vector3(0, 7.4f, L - 9f), new Vector3(0, 16.5f, L + 19f), 0.7f, 0.28f, S.Bark, 10, 0, 0, true, 0.45f, 0.75f);
            hull.Limb(new Vector3(0, -2f, L - 0.5f), new Vector3(0, 5.5f, L + 2.4f), 0.5f, 0.45f, S.Tar, 7).Limb(new Vector3(0, 5.5f, L + 2.4f), new Vector3(0, 9.6f, L + 5.6f), 0.45f, 0.4f, S.Ochre, 7, 0, 0, true);
            hull.Blob(new Vector3(0, 10.3f, L + 6f), new Vector3(0.8f, 1.1f, 0.9f), S.Ochre, 3, 0.2f, 0.4f, 1f);
            Mast(wood, cloth, sh, L * 0.26f, 40f, 11f, false, S.Trim, 21, 0.03f);
            Mast(wood, cloth, sh, L * 0.52f, 50f, 13.5f, false, S.Trim, 22, 0.05f);
            Mast(wood, cloth, sh, L * 0.78f, 43f, 11.5f, false, S.Trim, 23, 0.03f);
            Rope(wood, new Vector3(0, 16f, L + 18f), new Vector3(0, 30f, L * 0.78f), 0.07f);
            Rope(wood, new Vector3(0, 13f, L + 9f), new Vector3(0, 24f, L * 0.78f), 0.07f);
            hull.Commit(sh.Body, "enemy hull");
            wood.Commit(sh.Body, "enemy rigging");
            cloth.Commit(sh.Body, "enemy sails");
            glow.Commit(sh.Body, "enemy windows", PaneM, false);
            lamp.Commit(sh.Body, "enemy lamps", LampM, false);
            Flag(sh.Body, new Vector3(0, 49.8f, L * 0.52f), 8f, 5f, true);
            Flag(sh.Body, new Vector3(0, 18.5f, -1.5f), 7f, 4.4f, true);
        }

        /// <summary>A stern castle from z0 to z1, half `w` wide at its foot, up to `top`; with a way through it `gate` m high (0: none). Two rows of
        /// lit windows in gilt, galleries at the sides, three lanterns on the rail.</summary>
        void SternCastle(WildMesh m, RockMesh glow, RockMesh lamp, Ship sh, float z0, float z1, float w, float top, float gate, S wall, S paint)
        {
            float lo = gate > 0f ? -0.6f : 5f;
            float X(float y) => w * (1f - 0.24f * Mathf.InverseLerp(lo, top, y));
            float Back(float y) => z0 - 1.3f * Mathf.InverseLerp(lo, top, y);
            // its sides, in strakes
            int rows = (int)((top - lo) / 0.75f);
            for (int q = 0; q < rows; q++)
            {
                float a = Mathf.Lerp(lo, top, (float)q / rows), b = Mathf.Lerp(lo, top, (q + 0.95f) / rows);
                bool band = q % 5 == 4;
                var s = band ? S.Ochre : q % 5 < 2 ? wall : paint;
                float t = 0.4f + 0.18f * Hs(q, 3, 9921);
                foreach (float x in new[] { -1f, 1f })
                    m.Quad(new Vector3(x * X(a), a, Back(a)), new Vector3(x * X(a), a, z1), new Vector3(x * X(b), b, z1), new Vector3(x * X(b), b, Back(b)), new Vector3(x, 0.1f, 0), s, t, t + 0.12f, 0f, 7f);
                foreach (float end in new[] { -1f, 1f })
                {
                    float za = end < 0 ? Back(a) : z1, zb = end < 0 ? Back(b) : z1;
                    if (gate > 0f && b < gate + 0.2f)
                        foreach (float x in new[] { -1f, 1f })
                            m.Quad(new Vector3(x * SideIn, a, za), new Vector3(x * X(a), a, za), new Vector3(x * X(b), b, zb), new Vector3(x * SideIn, b, zb), new Vector3(0, 0, end), s, t, t + 0.12f, 0f, 3f);
                    else
                        m.Quad(new Vector3(-X(a), a, za), new Vector3(X(a), a, za), new Vector3(X(b), b, zb), new Vector3(-X(b), b, zb), new Vector3(0, 0, end), s, t, t + 0.12f, 0f, 9f);
                }
            }
            m.Quad(new Vector3(-X(top), top, Back(top)), new Vector3(X(top), top, Back(top)), new Vector3(X(top), top, z1), new Vector3(-X(top), top, z1), Vector3.up, S.Plank, 0.5f, 0.6f, 0f, 9f);
            float first = gate > 0f ? gate + 1.6f : lo + 2.6f, gap = (top - first - 1.2f) * 0.5f;
            for (int row = 0; row < 2; row++)
            {
                float y = first + row * (gap + 0.4f), h = Mathf.Min(1.9f, gap * 0.8f);
                int n = row == 0 ? 6 : 5;
                float reach = X(y) - 0.9f;
                for (int k = 0; k < n; k++)
                {
                    float x = Mathf.Lerp(-reach, reach, k / (n - 1f)), z = Back(y);
                    Pane(m, glow, new Vector3(x, y, z - 0.08f), new Vector3(0, 0, -1), 1.25f, h);
                }
                foreach (float x in new[] { -1f, 1f })
                    for (int k = 0; k < 3; k++)
                        Pane(m, glow, new Vector3(x * (X(y) + 0.08f), y, z0 + 2f + 3.2f * k), new Vector3(x, 0, 0), 1.25f, h * 0.9f);
                Rail(m, new Vector3(-X(y) - 0.2f, y - h * 0.5f - 0.75f, Back(y) - 0.7f), new Vector3(X(y) + 0.2f, y - h * 0.5f - 0.75f, Back(y) - 0.7f), 0.6f, S.Ochre, 0.55f, 0.05f);
                m.Box(new Vector3(0, y - h * 0.5f - 0.85f, Back(y) - 0.4f), new Vector3(2f * X(y) + 0.5f, 0.2f, 0.9f), S.Ochre, null, 0.5f);
            }
            if (gate > 0f)
            {   // the way through: a red cabin with a gilt arch at each end
                foreach (float x in new[] { -1f, 1f })
                {
                    m.Quad(new Vector3(x * SideIn, -0.4f, z0), new Vector3(x * SideIn, -0.4f, z1), new Vector3(x * SideIn, gate, z1), new Vector3(x * SideIn, gate, z0), new Vector3(-x, 0, 0), S.Paint, 0.25f, 0.6f, 0f, 9f);
                    for (int k = 0; k < 4; k++)
                        m.Box(new Vector3(x * (SideIn - 0.06f), gate * 0.5f, z0 + 0.8f + k * (z1 - z0 - 1.6f) / 3f), new Vector3(0.16f, gate, 0.5f), S.Ochre, null, 0.45f);
                    m.Box(new Vector3(x * (SideIn - 0.05f), 1.1f, (z0 + z1) * 0.5f), new Vector3(0.12f, 0.18f, z1 - z0), S.Ochre, null, 0.5f);
                    for (int k = 0; k < 3; k++)
                        Pane(m, glow, new Vector3(x * (SideIn - 0.05f), 3.1f, z0 + 3.2f + 4.1f * k), new Vector3(-x, 0, 0), 1.3f, 1.8f);
                }
                m.Quad(new Vector3(-SideIn, gate, z0), new Vector3(SideIn, gate, z0), new Vector3(SideIn, gate, z1), new Vector3(-SideIn, gate, z1), Vector3.down, S.Plank, 0.3f, 0.5f, 0f, 6f);
                for (int k = 0; k < 6; k++)
                    m.Box(new Vector3(0, gate - 0.15f, z0 + 1.2f + k * 2.4f), new Vector3(SideIn * 2f, 0.3f, 0.3f), S.Tar, null, 0.5f);
                foreach (float z in new[] { z0 - 0.45f, z1 + 0.1f })
                    for (int k = 0; k < 10; k++)
                    {
                        float a0 = Mathf.PI * k / 10f, a1 = Mathf.PI * (k + 1) / 10f;
                        Vector3 P(float a) => new Vector3(-Mathf.Cos(a) * (SideIn + 0.1f), gate - 1.9f + 2.0f * Mathf.Sin(a), z);
                        m.Limb(P(a0), P(a1), 0.26f, 0.26f, S.Ochre, 6, 0, 0, false, 0.45f, 0.7f);
                    }
                Lantern(m, lamp, new Vector3(0, gate - 0.9f, (z0 + z1) * 0.5f), 0.4f);
            }
            float rt = X(top);
            Rail(m, new Vector3(-rt, top, Back(top)), new Vector3(rt, top, Back(top)), 1.05f, S.Ochre);
            foreach (float x in new[] { -1f, 1f })
                Rail(m, new Vector3(x * rt, top, Back(top)), new Vector3(x * rt, top, z1), 1.05f, S.Ochre, 0.9f);
            Rail(m, new Vector3(-rt, top, z1), new Vector3(rt, top, z1), 1.05f, S.Ochre);
            foreach (float x in new[] { -0.7f, 0f, 0.7f })
            {
                var p = new Vector3(x * rt, top + (x == 0f ? 3.0f : 2.2f), Back(top) - 0.5f);
                m.Limb(new Vector3(p.x, top, Back(top)), p - Vector3.up * 0.7f, 0.09f, 0.07f, S.Ochre, 6);
                Lantern(m, lamp, p, x == 0f ? 0.62f : 0.46f);
            }
        }

        /// <summary>The planks on and off the warship, on piles.</summary>
        void Gangplanks()
        {
            var sc = T.Shortcuts[0];
            var m = new WildMesh();
            var lamp = new RockMesh();
            foreach (var pts in new[] { new[] { Wp[HarbourTrack.DeckOn], sc.Pts[0], sc.Pts[1] }, new[] { sc.Pts[2], sc.Pts[3], Wp[HarbourTrack.DeckOff] } })
                for (int i = 0; i < 2; i++)
                {
                    Vec2 a = pts[i], b = pts[i + 1], d = Vec2.Normalize(b - a), r = new Vec2(-d.Y, d.X);
                    float len = Vec2.Distance(a, b);
                    for (float s = 0f; s < len; s += 0.5f)
                    {
                        var p = a + d * s;
                        if (RoadDist(p) < W * 0.5 - 0.6)
                            continue;
                        float t = 0.4f + 0.35f * Hs((int)(s * 4), i, 9931), w0 = 3.05f + 0.25f * Hs((int)(s * 4), i + 2, 9931);
                        for (int q = -2; q < 2; q++)
                            m.Quad(L(p + r * (q * w0 * 0.5f), 0.075), L(p + r * ((q + 1) * w0 * 0.5f), 0.075), L(p + d * 0.46f + r * ((q + 1) * w0 * 0.5f), 0.075), L(p + d * 0.46f + r * (q * w0 * 0.5f), 0.075), Vector3.up, S.Plank, t, t + 0.1f, q, q + 1f);
                    }
                    for (float s = 1.2f; s < len; s += 3.0f)
                        foreach (float side in new[] { -1f, 1f })
                        {
                            Vec2 p = a + d * s + r * (side * 3.25f), q = a + d * Mathf.Min(len, s + 3f) + r * (side * 3.25f);
                            if (RoadDist(p) < W * 0.5 + 1.2)
                                continue;
                            m.Limb(U(p, -3.5), U(p, 1.35), 0.17f, 0.15f, S.Bark, 7, (int)s, 0.1f, true, 0.25f, 0.7f);
                            if (RoadDist(q) > W * 0.5 + 1.2 && s + 3f < len + 1f)
                                Rope(m, U(p, 1.2), U(q, 1.2), 0.045f, 0.28f, S.Rope, 4);
                            // the skirt of piles that hides the bank under it
                            for (int k = 0; k < 6; k++)
                            {
                                var e = a + d * (s + 0.5f * k) + r * (side * (4.0f + 0.25f * Hs(k, (int)s, 9932)));
                                m.Limb(U(e, -3.6), U(e, 0.2 - 0.25 * Hs(k, (int)s, 9933)), 0.27f, 0.25f, S.Tar, 6, k, 0.1f, true, 0.2f, 0.7f);
                            }
                            for (int k = 0; k < 6; k++)
                                m.Quad(U(a + d * (s + 0.5f * k) + r * (side * 3.1f), 0.24), U(a + d * (s + 0.5f * (k + 1)) + r * (side * 3.1f), 0.24), U(a + d * (s + 0.5f * (k + 1)) + r * (side * 4.2f), 0.1), U(a + d * (s + 0.5f * k) + r * (side * 4.2f), 0.1), Vector3.up, S.Tar, 0.4f, 0.5f);
                            if (((int)(s / 3f)) % 2 == 0)
                                Lantern(m, lamp, U(p, 1.65), 0.2f);
                        }
                }
            m.Commit(Root, "gangplanks");
            lamp.Commit(Root, "gangplank lamps", LampM, false);
        }

        // ------------------------------------------------------------------ flags

        readonly List<(Mesh M, Vector3[] V, float W, float H, int Seed)> _flags = new List<(Mesh, Vector3[], float, float, int)>();
        Material? _black, _blue, _red;

        /// <summary>A flag from the top of its pole (at): the pirates' (false), the navy's (true), a red pennant (null). It streams off the wind.</summary>
        void Flag(Transform parent, Vector3 at, float w, float h, bool? navy)
        {
            Material Of(bool? k)
            {
                var m = Mats.Lit(k == null ? new Color(0.75f, 0.1f, 0.08f) : Color.white, "cove_flag_cloth");
                m.SetFloat("_Cull", 0f);
                m.SetFloat("_Smoothness", 0.05f);
                if (k is bool b)
                    m.SetTexture("_BaseMap", FlagArt(b));
                return m;
            }
            var mat = navy == null ? _red ??= Of(null) : navy.Value ? _blue ??= Of(true) : _black ??= Of(false);
            const int N = 12;
            var v = new Vector3[(N + 1) * 2];
            var uv = new Vector2[v.Length];
            var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                uv[i * 2] = new Vector2((float)i / N, 0);
                uv[i * 2 + 1] = new Vector2((float)i / N, 1);
                if (i < N)
                    t.AddRange(new[] { i * 2, i * 2 + 1, i * 2 + 3, i * 2, i * 2 + 3, i * 2 + 2 });
            }
            var mesh = new Mesh { name = "flag" };
            mesh.MarkDynamic();
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.SetTriangles(t, 0);
            var g = RockMesh.Put(parent, "flag", mesh, mat, false)!.transform;
            g.localPosition = at;
            g.rotation = Root.rotation * Quaternion.LookRotation(Vector3.Cross(Way(-SunTo), Vector3.up));   // (the wind comes with the storm's edge, out of the sun)
            _flags.Add((mesh, v, w, navy == null ? h : h, _flags.Count));
        }

        void FlagFrame(float now)
        {
            foreach (var (m, v, w, h, k) in _flags)
            {
                int n = v.Length / 2 - 1;
                for (int i = 0; i <= n; i++)
                {
                    float f = (float)i / n, a = now * 6.2f - f * 7f + k * 1.7f, z = Mathf.Sin(a) * 0.09f * w * f, y = -0.05f * w * f * f + Mathf.Sin(a * 0.6f + 1f) * 0.05f * h * f, hh = h > 2f ? h : h * (1f - 0.85f * f);
                    v[i * 2] = new Vector3(f * w * 0.97f, y - hh * 0.5f - h * 0.5f, z);
                    v[i * 2 + 1] = new Vector3(f * w * 0.97f, y + hh * 0.5f - h * 0.5f, z);
                }
                m.vertices = v;
                m.RecalculateNormals();
                m.RecalculateBounds();
            }
        }

        /// <summary>The two colours: a one-eyed skull over crossed bottles on black; a gold crown and anchor on blue.</summary>
        static Texture2D FlagArt(bool navy)
        {
            const int W_ = 192, H_ = 120;
            var sheet = new Pics.Sheet<Color>(W_ * H_, px =>
            {
                Pics.Rows(H_, y =>
                {
                    for (int x = 0; x < W_; x++)
                    {
                        var p = new Vector2((x + 0.5f - W_ * 0.5f) / (H_ * 0.5f), (y + 0.5f) / (H_ * 0.5f) - 1f);
                        float Disc(float cx, float cy, float r, float sy = 1f) => new Vector2(p.x - cx, (p.y - cy) * sy).magnitude - r;
                        float Box(float cx, float cy, float hx, float hy) => Mathf.Max(Mathf.Abs(p.x - cx) - hx, Mathf.Abs(p.y - cy) - hy);
                        float Line(float ax, float ay, float bx, float by, float r)
                        {
                            Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by) - a, q = p - a;
                            return (q - b * Mathf.Clamp01(Vector2.Dot(q, b) / b.sqrMagnitude)).magnitude - r;
                        }
                        Color c;
                        if (navy)
                        {
                            c = new Color(0.08f, 0.17f, 0.42f);
                            float cross = Mathf.Min(Mathf.Abs(p.x) - 0.2f, Mathf.Abs(p.y) - 0.2f);
                            if (cross < 0f)
                                c = new Color(0.93f, 0.88f, 0.78f);
                            if (Disc(0, 0, 0.62f) < 0f)
                                c = new Color(0.62f, 0.1f, 0.1f);
                            float g = Mathf.Min(Mathf.Min(Box(0, -0.05f, 0.05f, 0.36f), Box(0, 0.12f, 0.2f, 0.045f)), Mathf.Max(Mathf.Abs(Disc(0, -0.08f, 0.32f)) - 0.05f, p.y + 0.12f));
                            g = Mathf.Min(g, Mathf.Min(Box(0, 0.38f, 0.2f, 0.05f), Mathf.Min(Disc(-0.18f, 0.5f, 0.055f), Mathf.Min(Disc(0f, 0.53f, 0.065f), Disc(0.18f, 0.5f, 0.055f)))));
                            if (g < 0f)
                                c = new Color(0.98f, 0.76f, 0.24f);
                        }
                        else
                        {
                            c = new Color(0.05f, 0.045f, 0.05f);
                            float bottles = Mathf.Min(Line(-0.72f, -0.72f, 0.3f, 0.1f, 0.1f), Line(0.72f, -0.72f, -0.3f, 0.1f, 0.1f));
                            bottles = Mathf.Min(bottles, Mathf.Min(Line(0.3f, 0.1f, 0.62f, 0.36f, 0.05f), Line(-0.3f, 0.1f, -0.62f, 0.36f, 0.05f)));
                            if (bottles < 0f)
                                c = new Color(0.78f, 0.16f, 0.1f);
                            float skull = Mathf.Min(Disc(0, 0.16f, 0.46f), Box(0, -0.32f, 0.25f, 0.18f));
                            if (skull < 0f)
                                c = new Color(0.93f, 0.88f, 0.76f);
                            if (Disc(0.18f, 0.12f, 0.12f) < 0f || Disc(0, -0.1f, 0.06f) < 0f || Mathf.Abs(p.x) < 0.17f && Mathf.Abs(Mathf.Repeat(p.x, 0.12f) - 0.06f) < 0.014f && Box(0, -0.36f, 0.25f, 0.12f) < 0f)
                                c = new Color(0.05f, 0.045f, 0.05f);
                            if (Disc(-0.18f, 0.12f, 0.14f) < 0f || Line(-0.46f, 0.36f, 0.38f, 0.44f, 0.035f) < 0f && skull < 0.02f)
                                c = new Color(0.78f, 0.16f, 0.1f);
                        }
                        c.a = 1f;
                        px[y * W_ + x] = c;
                    }
                });
            });
            return Picture_("cove_flag_" + navy, W_, H_, sheet, true);
        }

        // ------------------------------------------------------------------ every frame

        void ShipFrame(double t, float now)
        {
            var e = T.Erupt!;
            foreach (var sh in _ships)
            {
                if (sh.Enemy)
                {
                    float roll = 2.0f * Mathf.Sin(now * 0.55f), pitch = 0.9f * Mathf.Sin(now * 0.41f + 1f);
                    sh.Body.localPosition = U(Hull(true).C, -0.5 + 0.35 * Math.Sin(now * 0.5));
                    sh.Body.localRotation = Along(Hull(true).D) * Quaternion.Euler(pitch, 0, roll);
                }
                foreach (var (g, side, k) in sh.Guns)
                {
                    // (both sides of the warship jump: the sea side's at the enemy, the bay side's at the fort)
                    double since = CoveMotion.Fired(e, sh.Enemy, k, t - (sh.Enemy || side > 0f ? 0.0 : 0.5));
                    float back = (float)CoveMotion.Recoil(since), h = Beam((0.24f + 0.56f * k / (CoveMotion.Guns - 1)), sh.Full, sh.Gate);
                    float reach = sh.Enemy ? 1.35f : 1.5f, run = sh.Enemy ? 1.6f : h - 1.5f - 3.05f + 1.15f;
                    var p = g.localPosition;
                    p.x = side * (h - reach - back * run);
                    g.localPosition = p;
                }
            }
        }
    }
}
