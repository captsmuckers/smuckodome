using System;
using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using F = SmuckoDome.App.Yard.YardKit.Finish;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// What bored, drunk regulars put wheels and engines on: the garage's mower, shopping cart and office chair, the bathtub and the hot tub,
    /// welded together in code (<see cref="YardKit"/>) for <see cref="VehicleLook.Made"/>. Drawing only: the bodies, wheels and
    /// seats the game drives are VehiclePresets'. In the vehicle's own space (Unity: +Z is forwards, the origin the body's), the wheels
    /// ("wheel_fl"...) where the body's are, "seat" where a rider's middle goes: 0.4 m over what they sit on.
    /// </summary>
    public static class YardVehicles
    {
        public static void Register()
        {
            VehicleLook.Made["yard/mower"] = Mower;
            VehicleLook.Made["yard/cart"] = Cart;
            VehicleLook.Made["yard/chair"] = Chair;
            VehicleLook.Made["yard/bathtub"] = Tub;
            VehicleLook.Made["yard/hottub"] = HotTub;
            VehicleLook.Extra["yard/kart"] = KartLamps;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 R(float r, float y) => new Vector2(r, y);
        static readonly float[] Sides = { -1f, 1f };
        const float SitH = 0.4f;

        /// <summary>back: this much further back than the game's own seats, so that a rider's feet stay on board.</summary>
        static void Seat(Transform t, float cushion, float back = 0f)
        {
            var s = new GameObject("seat").transform;
            s.SetParent(t, false);
            s.localPosition = V(0, cushion + SitH, 0);
            var b = new GameObject("seat_back").transform;
            b.SetParent(t, false);
            b.localPosition = V(0, 0, -back);
        }

        static void Wheel(Transform t, string key, string at, Vector3 pos, Action<YardKit> weld)
        {
            var pivot = new GameObject("wheel_" + at).transform;
            pivot.SetParent(t, false);
            pivot.localPosition = pos;
            YardKit.Make(key, pivot, "tyre", weld);
        }

        /// <summary>A steering wheel: a ring with three spokes, its face up along q's up axis.</summary>
        static void Steering(YardKit k, Vector3 at, Quaternion q, float r)
        {
            var ring = new Vector3[18];
            for (int i = 0; i < ring.Length; i++)
                ring[i] = at + q * V(Mathf.Cos(i * Mathf.PI / 9f) * r, 0, Mathf.Sin(i * Mathf.PI / 9f) * r);
            k.Tube(F.Vinyl, 0.016f, 7, true, ring);
            for (int i = 0; i < 3; i++)
                k.Rod(F.Steel, at + q * V(0, -0.02f, 0), at + q * (Quaternion.Euler(0, 90f + i * 120f, 0) * V(0, 0, r)), 0.01f, 6);
            k.Turn(F.Vinyl, at + q * V(0, -0.03f, 0), q, 12, false, R(0.03f, 0), R(0.045f, 0.015f), R(0.045f, 0.03f), R(0f, 0.045f));
        }

        static void Bottle(YardKit k, Vector3 at, F glass, float tilt = 0f)
            => k.Turn(glass, at, Quaternion.Euler(tilt, 0, tilt * 0.5f), 9, false, R(0.03f, 0), R(0.032f, 0.01f), R(0.032f, 0.13f), R(0.013f, 0.18f), R(0.012f, 0.23f), R(0.015f, 0.235f), R(0.015f, 0.25f), R(0, 0.25f));

        static Material? _water, _bath, _bulb;
        static Material Wet(ref Material? m, Color c, Color glow)
        {
            if (m != null)
                return m;
            m = Mats.Glowing(c, glow, "yard water");
            m.SetFloat("_Smoothness", 0.95f);
            return m;
        }

        /// <summary>A level sheet of water inside a ring.</summary>
        static void Water(Transform t, string key, float y, float hx, float hz, float sharp, Material mat)
        {
            if (!_sheets.TryGetValue(key, out var m) || m == null)
            {
                const int N = 28;
                var v = new List<Vector3> { V(0, 0, 0) };
                v.AddRange(YardKit.Ring(Vector3.zero, hx, hz, N, sharp));
                var tr = new List<int>();
                for (int i = 0; i < N; i++)
                    tr.AddRange(new[] { 0, 1 + (i + 1) % N, 1 + i });
                m = new Mesh { name = key };
                m.SetVertices(v);
                m.SetTriangles(tr, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                _sheets[key] = m;
            }
            YardKit.Show(m, mat, t, "water", V(0, y, 0), false);
        }
        static readonly Dictionary<string, Mesh> _sheets = new Dictionary<string, Mesh>();

        public static Material Bulb => _bulb != null ? _bulb : (_bulb = Mats.Glowing(new Color(1f, 0.8f, 0.5f), new Color(1f, 0.55f, 0.2f) * 3.2f, "yard bulb"));

        /// <summary>A tail lamp's red glass.</summary>
        static Material Red => _red != null ? _red : (_red = Mats.Glowing(new Color(0.5f, 0.01f, 0.01f), new Color(1.5f, 0.01f, 0.02f), "yard tail lamp"));
        static Material? _red;

        /// <summary>What the garage's karts have besides the model: a pair of lamps on the front bar, tail lamps, so that one sees them at dusk.</summary>
        static void KartLamps(Transform t)
        {
            YardKit.Make("kart lamps", t, "lamps", k =>
            {
                foreach (float s in Sides)
                {
                    k.Turn(F.Chrome, V(s * 0.2f, -0.13f, 0.86f), Quaternion.Euler(90, 0, 0), 12, false, R(0.02f, -0.06f), R(0.05f, -0.01f), R(0.055f, 0.03f), R(0.044f, 0.03f), R(0.04f, 0.015f));
                    k.Turn(F.Vinyl, V(s * 0.2f, -0.08f, -1.0f), Quaternion.Euler(-90, 0, 0), 10, false, R(0.03f, -0.04f), R(0.042f, 0f), R(0.042f, 0.02f), R(0.03f, 0.02f));
                }
                k.Rod(F.Steel, V(-0.26f, -0.08f, -0.97f), V(0.26f, -0.08f, -0.97f), 0.014f, 6);
            });
            Glow(t, "kart lamps", new[] { V(-0.2f, -0.13f, 0.875f), V(0.2f, -0.13f, 0.875f) }, 0.04f, 1f);
            Glow(t, "kart tail", new[] { V(-0.2f, -0.08f, -1.015f), V(0.2f, -0.08f, -1.015f) }, 0.032f, 1f, Red);
        }

        // ------------------------------------------------------------------ the mower: a lawn tractor that has mown nothing for years

        static void Mower(Transform t)
        {
            YardKit.Make("mower", t, "body", k =>
            {
                k.Box(F.Rust, V(0, -0.2f, 0.05f), V(0.44f, 0.1f, 1.5f));
                foreach (float s in Sides)
                {
                    // mudguards over the back wheels, footboards
                    var rings = new List<Vector3[]>();
                    foreach (var (x, r) in new[] { (0.26f, 0.35f), (0.30f, 0.37f), (0.56f, 0.37f), (0.60f, 0.345f) })
                    {
                        var arc = new Vector3[9];
                        for (int i = 0; i < 9; i++)
                        {
                            float w = Mathf.Lerp(-10f, 175f, i / 8f) * Mathf.Deg2Rad;
                            arc[i] = V(s * x, -0.25f + Mathf.Sin(w) * r, -0.55f + Mathf.Cos(w) * r);
                        }
                        rings.Add(arc);
                    }
                    k.Loft(F.Green, rings, false, true, true);
                    k.Box(F.Steel, V(s * 0.37f, -0.17f, 0.03f), V(0.3f, 0.025f, 0.5f), Quaternion.Euler(0, 0, 0));
                    for (int i = 0; i < 5; i++)
                        k.Box(F.Rubber, V(s * 0.37f, -0.153f, -0.14f + i * 0.085f), V(0.26f, 0.016f, 0.03f), null, 0.004f);
                    k.Rod(F.Steel, V(s * 0.12f, -0.22f, 0.6f), V(s * 0.40f, -0.33f, 0.6f), 0.022f);
                    // lamps
                    k.Turn(F.Chrome, V(s * 0.15f, 0.14f, 0.99f), Quaternion.Euler(90, 0, 0), 12, false, R(0.03f, -0.03f), R(0.062f, 0.02f), R(0.066f, 0.045f), R(0.052f, 0.045f), R(0.05f, 0.03f));
                }
                k.Box(F.Green, V(0, 0.04f, -0.5f), V(0.56f, 0.26f, 0.62f), null, 0.04f, new Vector2(0.92f, 0.9f));
                // the hood, its belt line in yellow, the grille
                var hood = new List<Vector3[]>();
                foreach (var (z, w, top) in new[] { (0.47f, 0.25f, 0.33f), (0.52f, 0.27f, 0.36f), (0.74f, 0.265f, 0.34f), (0.92f, 0.245f, 0.29f), (0.99f, 0.215f, 0.235f) })
                {
                    var arch = new Vector3[13];
                    for (int i = 0; i < 13; i++)
                    {
                        float a = Mathf.PI * i / 12f, c = Mathf.Cos(a), sn = Mathf.Max(0f, Mathf.Sin(a));   // (sin of a rounded pi is below 0, and its power no number)
                        arch[i] = V(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.45f) * w, Mathf.Lerp(-0.13f, top, Mathf.Pow(sn, 0.45f)), z);
                    }
                    hood.Add(arch);
                }
                k.Loft(F.Green, hood, false, true, true);
                foreach (float s in Sides)
                {
                    k.Box(F.Yellow, V(s * 0.268f, 0.10f, 0.72f), V(0.016f, 0.05f, 0.42f), Quaternion.Euler(0, s * 2.2f, 0), 0.004f);
                    for (int i = 0; i < 5; i++)
                        k.Box(F.Vinyl, V(s * 0.268f, 0.0f, 0.58f + i * 0.055f), V(0.014f, 0.08f, 0.025f), null, 0.003f);
                }
                k.Box(F.Vinyl, V(0, 0.03f, 0.975f), V(0.41f, 0.34f, 0.03f), null, 0.01f, new Vector2(0.9f, 1f));
                for (int i = 0; i < 6; i++)
                    k.Box(F.Steel, V(0, -0.105f + i * 0.036f, 0.995f), V(0.34f, 0.012f, 0.02f), null, 0.003f);
                k.Tube(F.Rust, 0.02f, 8, false, YardKit.Bend(4, V(-0.27f, -0.18f, 0.78f), V(-0.27f, -0.12f, 1.05f), V(0, -0.11f, 1.09f), V(0.27f, -0.12f, 1.05f), V(0.27f, -0.18f, 0.78f)));
                // a truck's exhaust, through the hood
                k.Tube(F.Rust, 0.032f, 10, false, YardKit.Bend(4, V(0.17f, 0.18f, 0.76f), V(0.2f, 0.36f, 0.76f), V(0.24f, 0.62f, 0.74f), V(0.24f, 0.86f, 0.72f), V(0.23f, 0.93f, 0.64f)));
                k.Turn(F.Steel, V(0.225f, 0.46f, 0.75f), Quaternion.identity, 12, false, R(0.034f, 0), R(0.055f, 0.02f), R(0.055f, 0.24f), R(0.034f, 0.26f));
                // dash, column, wheel
                k.Box(F.Vinyl, V(0, 0.33f, 0.46f), V(0.42f, 0.14f, 0.1f), Quaternion.Euler(-28, 0, 0), 0.02f);
                k.Rod(F.Steel, V(0, 0.33f, 0.46f), V(0, 0.60f, 0.10f), 0.02f);
                k.Box(F.Vinyl, V(0, 0.08f, 0.462f), V(0.48f, 0.42f, 0.02f), null, 0.006f);   // the wall behind the engine
                k.Box(F.Steel, V(0, -0.145f, 0.14f), V(0.46f, 0.025f, 0.66f));
                Steering(k, V(0, 0.61f, 0.095f), Quaternion.Euler(-30, 0, 0), 0.165f);
                k.Rod(F.Steel, V(0.16f, 0.37f, 0.43f), V(0.18f, 0.5f, 0.40f), 0.008f, 6);
                k.Turn(F.Red, V(0.18f, 0.5f, 0.40f), Quaternion.identity, 8, false, R(0.008f, -0.02f), R(0.022f, 0f), R(0.012f, 0.022f), R(0, 0.024f));
                // the seat, taped
                k.Box(F.Vinyl, V(0, 0.24f, -0.36f), V(0.46f, 0.11f, 0.44f), Quaternion.Euler(-4, 0, 0), 0.035f);
                k.Box(F.Vinyl, V(0, 0.47f, -0.60f), V(0.44f, 0.42f, 0.09f), Quaternion.Euler(-12, 0, 0), 0.035f, new Vector2(0.8f, 1f));
                k.Box(F.Tape, V(0.08f, 0.24f, -0.36f), V(0.055f, 0.114f, 0.444f), Quaternion.Euler(-4, 9, 0), 0.036f);
                k.Box(F.Tape, V(-0.06f, 0.52f, -0.611f), V(0.3f, 0.05f, 0.094f), Quaternion.Euler(-12, 0, 14), 0.03f);
                // the deck and its chute
                k.Loft(F.Yellow, new[] { YardKit.Ring(V(0, -0.44f, 0.08f), 0.50f, 0.36f, 22, 3f), YardKit.Ring(V(0, -0.33f, 0.08f), 0.49f, 0.35f, 22, 3f), YardKit.Ring(V(0, -0.29f, 0.08f), 0.43f, 0.29f, 22, 3f), YardKit.Ring(V(0, -0.28f, 0.08f), 0.02f, 0.02f, 22, 2f) }, true);
                k.Box(F.Rust, V(0.55f, -0.37f, 0.06f), V(0.2f, 0.03f, 0.3f), Quaternion.Euler(0, 0, -20), 0.008f);
                // a crate of beer strapped on behind
                Crate(k, V(0, 0.18f, -0.93f), 0.42f, 0.2f, 0.26f);
                for (int i = 0; i < 6; i++)
                    Bottle(k, V(-0.13f + (i % 3) * 0.13f, 0.1f, -0.99f + (i / 3) * 0.12f), i == 4 ? F.Brass : F.Green, i == 2 ? 8f : 0f);
            });
            foreach (float s in Sides)
            {
                Wheel(t, "mower back wheel", s < 0 ? "rl" : "rr", V(s * 0.45f, -0.25f, -0.55f), k => k.Wheel(0.275f, 0.23f, F.Yellow, 18, true));
                Wheel(t, "mower front wheel", s < 0 ? "fl" : "fr", V(s * 0.43f, -0.35f, 0.6f), k => k.Wheel(0.18f, 0.15f, F.Yellow, 14));
            }
            Glow(t, "mower lamps", new[] { V(-0.15f, 0.14f, 1.025f), V(0.15f, 0.14f, 1.025f) }, 0.048f, 1f);
            Glow(t, "mower tail", new[] { V(-0.43f, 0.0f, -0.88f), V(0.43f, 0.0f, -0.88f) }, 0.035f, 1f, Red);
            Seat(t, 0.30f, 0.07f);
        }

        /// <summary>A crate of slats, open on top, c the middle of its box.</summary>
        internal static void Crate(YardKit k, Vector3 c, float w, float h, float d, F wood = F.Wood)
        {
            k.Box(wood, c - V(0, h * 0.5f - 0.01f, 0), V(w, 0.02f, d), null, 0.004f);
            for (int i = 0; i < 2; i++)
            {
                float y = -h * 0.5f + h * (0.28f + i * 0.5f), sh = h * 0.4f;
                foreach (float s in Sides)
                {
                    k.Box(wood, c + V(0, y, s * d * 0.5f), V(w, sh, 0.016f), null, 0.004f);
                    k.Box(wood, c + V(s * w * 0.5f, y, 0), V(0.016f, sh, d), null, 0.004f);
                }
            }
            foreach (float s in Sides)
                foreach (float u in Sides)
                    k.Box(F.DarkWood, c + V(s * (w * 0.5f - 0.022f), 0, u * (d * 0.5f - 0.022f)), V(0.03f, h, 0.03f), null, 0.004f);
        }

        // ------------------------------------------------------------------ the shopping cart, with a mower's engine under it

        static void Cart(Transform t)
        {
            YardKit.Make("cart", t, "body", k =>
            {
                const float top = 0.56f, bot = -0.06f;
                // (the basket gets wider upwards and forwards of the handle)
                Vector3 C(float u, float h)   // u 0..4 round the basket's sides, h 0..1 up
                {
                    float hx = Mathf.Lerp(0.33f, 0.42f, h), z0 = Mathf.Lerp(-0.50f, -0.62f, h), z1 = Mathf.Lerp(0.52f, 0.64f, h), y = Mathf.Lerp(bot, top, h), f = u - Mathf.Floor(u);
                    return Mathf.FloorToInt(u) switch
                    {
                        0 => V(Mathf.Lerp(-hx, hx, f), y, z1),
                        1 => V(hx, y, Mathf.Lerp(z1, z0, f)),
                        2 => V(Mathf.Lerp(hx, -hx, f), y, z0),
                        _ => V(-hx, y, Mathf.Lerp(z0, z1, f)),
                    };
                }
                for (int i = 0; i <= 7; i++)
                {
                    float h = i / 7f;
                    k.Tube(F.Chrome, i == 7 ? 0.014f : i == 0 ? 0.01f : 0.0055f, i % 7 == 0 ? 6 : 4, true, C(0, h), C(1, h), C(2, h), C(3, h));
                }
                for (int side = 0; side < 4; side++)
                {
                    int n = side % 2 == 0 ? 9 : 14;
                    for (int i = 0; i < n; i++)
                        k.Tube(F.Chrome, 0.0055f, 4, false, C(side + (i + 0.5f) / n, 0), C(side + (i + 0.5f) / n, 1));
                }
                for (int i = 1; i < 12; i++)
                    k.Tube(F.Chrome, 0.0055f, 4, false, V(-0.33f, bot, Mathf.Lerp(-0.5f, 0.52f, i / 12f)), V(0.33f, bot, Mathf.Lerp(-0.5f, 0.52f, i / 12f)));
                for (int i = 1; i < 5; i++)
                    k.Tube(F.Chrome, 0.008f, 4, false, V(Mathf.Lerp(-0.33f, 0.33f, i / 5f), bot - 0.008f, -0.5f), V(Mathf.Lerp(-0.33f, 0.33f, i / 5f), bot - 0.008f, 0.52f));
                foreach (float s in Sides)
                {
                    // the frame: from the handle down and forwards; the lower rail
                    k.Tube(F.Steel, 0.017f, 8, false, YardKit.Bend(4, V(s * 0.41f, 0.70f, -0.76f), V(s * 0.40f, 0.60f, -0.68f), V(s * 0.385f, 0.05f, -0.56f), V(s * 0.38f, -0.28f, -0.50f), V(s * 0.375f, -0.31f, -0.35f), V(s * 0.34f, -0.30f, 0.55f)));
                    k.Rod(F.Steel, V(s * 0.34f, -0.30f, 0.50f), V(s * 0.33f, bot, 0.42f), 0.014f);
                    k.Rod(F.Red, V(s * 0.415f, 0.70f, -0.76f), V(s * 0.36f, 0.70f, -0.76f), 0.027f, 10);
                    foreach (float z in new[] { -0.55f, 0.55f })   // forks
                        k.Rod(F.Steel, V(s * 0.38f, -0.29f, z - 0.02f), V(s * 0.38f, -0.36f, z), 0.022f);
                }
                k.Rod(F.Red, V(-0.42f, 0.70f, -0.76f), V(0.42f, 0.70f, -0.76f), 0.02f, 10);
                k.Box(F.Tape, V(0.12f, 0.70f, -0.76f), V(0.16f, 0.05f, 0.05f), Quaternion.Euler(20, 0, 0), 0.015f);
                // the engine on a plank under the basket, and its pipe
                k.Box(F.Wood, V(0, -0.285f, -0.18f), V(0.72f, 0.03f, 0.42f));
                k.Box(F.Rust, V(0, -0.22f, -0.2f), V(0.26f, 0.1f, 0.26f), null, 0.02f);
                for (int i = 0; i < 4; i++)
                    k.Box(F.Steel, V(0.0f, -0.165f + i * 0.02f, -0.2f), V(0.2f, 0.009f, 0.2f), null, 0.002f);
                k.Turn(F.Red, V(-0.19f, -0.2f, -0.2f), Quaternion.Euler(0, 0, 90), 14, false, R(0.085f, 0), R(0.095f, 0.015f), R(0.09f, 0.06f), R(0.03f, 0.075f), R(0, 0.075f));
                k.Tube(F.Rust, 0.022f, 8, false, YardKit.Bend(4, V(0.12f, -0.2f, -0.2f), V(0.24f, -0.21f, -0.24f), V(0.27f, -0.22f, -0.5f), V(0.27f, -0.16f, -0.82f)));
                k.Turn(F.Steel, V(0.27f, -0.22f, -0.42f), Quaternion.Euler(-90, 0, 0), 10, false, R(0.024f, 0), R(0.045f, 0.02f), R(0.045f, 0.18f), R(0.024f, 0.2f));
                // what one sits on: a sack of something, a cushion against the back
                k.Loft(F.Sack, new[] { YardKit.Ring(V(0, -0.045f, -0.22f), 0.26f, 0.22f, 16, 3f), YardKit.Ring(V(0, 0.0f, -0.22f), 0.31f, 0.27f, 16, 3f), YardKit.Ring(V(0, 0.05f, -0.22f), 0.26f, 0.22f, 16, 3f), YardKit.Ring(V(0, 0.065f, -0.22f), 0.03f, 0.03f, 16, 2f) }, true);
                k.Box(F.Red, V(0, 0.24f, -0.51f), V(0.5f, 0.34f, 0.1f), Quaternion.Euler(-10, 0, 0), 0.045f);
                // a warning light nobody asked for
                k.Rod(F.Steel, V(-0.40f, 0.5f, -0.66f), V(-0.40f, 1.12f, -0.70f), 0.009f, 6);
                k.Turn(F.Vinyl, V(-0.40f, 1.12f, -0.70f), Quaternion.identity, 10, false, R(0.045f, 0), R(0.045f, 0.02f), R(0, 0.02f));
            });
            Glow(t, "cart lamp", new[] { V(-0.40f, 1.17f, -0.70f) }, 0.036f, 1.5f);
            Glow(t, "cart tail", new[] { V(-0.2f, 0.60f, -0.68f), V(0.2f, 0.60f, -0.68f) }, 0.026f, 1f, Red);
            foreach (float s in Sides)
                foreach (float z in new[] { -0.55f, 0.55f })
                    Wheel(t, "cart wheel", (z > 0 ? "f" : "r") + (s < 0 ? "l" : "r"), V(s * 0.38f, -0.42f, z), k => k.Wheel(0.118f, 0.07f, F.Steel, 12));
            Seat(t, 0.06f);
        }

        /// <summary>Lit bulbs in one mesh (h: how much taller than round).</summary>
        internal static void Glow(Transform t, string key, IList<Vector3> at, float r, float h = 1.25f, Material? mat = null)
        {
            if (!_sheets.TryGetValue(key, out var m) || m == null)
            {
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var tr = new List<int>();
                const int S = 8, L = 5;
                foreach (var c in at)
                {
                    int b = v.Count;
                    for (int i = 0; i <= L; i++)
                        for (int j = 0; j <= S; j++)
                        {
                            float a = Mathf.PI * i / L, w = Mathf.PI * 2f * j / S;
                            var d = V(Mathf.Sin(a) * Mathf.Cos(w), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(w));
                            v.Add(c + Vector3.Scale(d, V(r, r * h, r)));
                            n.Add(d);
                            if (i > 0 && j > 0)
                            {
                                int q = b + i * (S + 1) + j;
                                tr.AddRange(new[] { q, q - 1, q - S - 2, q, q - S - 2, q - S - 1 });
                            }
                        }
                }
                m = new Mesh { name = key };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetTriangles(tr, 0);
                m.RecalculateBounds();
                _sheets[key] = m;
            }
            YardKit.Show(m, mat != null ? mat : Bulb, t, "bulbs", default, false);
        }

        // ------------------------------------------------------------------ the office chair, with a fire extinguisher for an engine

        static void Chair(Transform t)
        {
            var feet = new List<Vector3>();
            for (int i = 0; i < 5; i++)
                feet.Add(Quaternion.Euler(0, 36f + i * 72f, 0) * V(0, -0.375f, 0.32f));
            YardKit.Make("chair", t, "body", k =>
            {
                foreach (var f in feet)
                {
                    k.Rod(F.Chrome, V(0, -0.25f, 0), V(f.x, -0.30f, f.z), 0.032f, 8, 0.02f);
                    k.Rod(F.Steel, V(f.x, -0.30f, f.z), V(f.x, -0.345f, f.z), 0.012f, 6);
                }
                k.Turn(F.Vinyl, V(0, -0.30f, 0), Quaternion.identity, 14, false, R(0.03f, 0), R(0.055f, 0.01f), R(0.055f, 0.09f), R(0.035f, 0.12f), R(0.035f, 0.26f), R(0.022f, 0.26f), R(0.022f, 0.4f));
                k.Box(F.Steel, V(0, 0.10f, -0.02f), V(0.2f, 0.05f, 0.28f));
                k.Rod(F.Steel, V(0.1f, 0.1f, 0.05f), V(0.34f, 0.08f, 0.08f), 0.008f, 6);
                k.Loft(F.Vinyl, new[] { YardKit.Ring(V(0, 0.115f, 0.0f), 0.23f, 0.22f, 20, 3.2f), YardKit.Ring(V(0, 0.145f, 0.0f), 0.28f, 0.27f, 20, 3.2f), YardKit.Ring(V(0, 0.19f, 0.0f), 0.285f, 0.275f, 20, 3.2f), YardKit.Ring(V(0, 0.225f, 0.0f), 0.24f, 0.23f, 20, 3.2f), YardKit.Ring(V(0, 0.232f, 0.0f), 0.03f, 0.03f, 20, 2f) }, true);
                // the back on its spine
                k.Tube(F.Steel, 0.024f, 8, false, YardKit.Bend(4, V(0, 0.10f, -0.12f), V(0, 0.10f, -0.32f), V(0, 0.22f, -0.39f), V(0, 0.55f, -0.40f)));
                k.Box(F.Vinyl, V(0, 0.60f, -0.33f), V(0.48f, 0.56f, 0.09f), Quaternion.Euler(-7, 0, 0), 0.04f, new Vector2(0.82f, 1f));
                k.Box(F.Vinyl, V(0, 0.42f, -0.29f), V(0.42f, 0.15f, 0.07f), Quaternion.Euler(-4, 0, 0), 0.034f);
                foreach (float s in Sides)
                {
                    k.Tube(F.Vinyl, 0.019f, 8, false, YardKit.Bend(4, V(s * 0.18f, 0.11f, 0f), V(s * 0.31f, 0.12f, 0f), V(s * 0.325f, 0.25f, -0.02f), V(s * 0.32f, 0.40f, -0.04f)));
                    k.Box(F.Vinyl, V(s * 0.32f, 0.42f, 0.0f), V(0.075f, 0.04f, 0.28f), null, 0.018f);
                }
                k.Box(F.Tape, V(-0.32f, 0.42f, 0.04f), V(0.082f, 0.048f, 0.1f), null, 0.02f);
                k.Box(F.Tape, V(0.13f, 0.66f, -0.337f), V(0.06f, 0.3f, 0.093f), Quaternion.Euler(-7, 0, 20), 0.03f);
                // the engine: it only has to be let off
                var q = Quaternion.Euler(-10, 0, 0);
                k.Turn(F.Red, V(0, 0.28f, -0.51f), q, 16, false, R(0.06f, 0), R(0.082f, 0.015f), R(0.085f, 0.36f), R(0.07f, 0.41f), R(0.03f, 0.44f), R(0.03f, 0.47f), R(0, 0.47f));
                k.Turn(F.Cream, V(0, 0.28f, -0.51f), q, 16, false, R(0.0865f, 0.14f), R(0.0868f, 0.27f));
                k.Turn(F.Chrome, V(0, 0.28f, -0.51f) + q * V(0, 0.46f, 0), q, 10, false, R(0.024f, 0), R(0.024f, 0.05f), R(0, 0.05f));
                k.Box(F.Vinyl, V(0, 0.80f, -0.64f), V(0.03f, 0.018f, 0.15f), Quaternion.Euler(-14, 0, 0), 0.006f);
                k.Tube(F.Vinyl, 0.013f, 7, false, YardKit.Bend(5, V(0, 0.76f, -0.60f), V(0.10f, 0.74f, -0.63f), V(0.13f, 0.5f, -0.62f), V(0.06f, 0.28f, -0.66f), V(0.02f, 0.2f, -0.76f)));
                k.Turn(F.Vinyl, V(0.02f, 0.2f, -0.75f), Quaternion.Euler(-100, 0, 0), 10, false, R(0.014f, 0), R(0.038f, 0.12f), R(0.03f, 0.115f));
                foreach (float y in new[] { 0.10f, 0.33f })   // taped to the spine
                {
                    k.Turn(F.Tape, V(0, 0.28f, -0.51f), q, 16, false, R(0.087f, y - 0.03f), R(0.09f, y - 0.025f), R(0.09f, y + 0.025f), R(0.087f, y + 0.03f));
                    k.Box(F.Steel, V(0, 0.28f + y, -0.42f - y * 0.17f), V(0.05f, 0.04f, 0.08f), q, 0.008f);
                }
                k.Turn(F.Chrome, V(-0.36f, 0.43f, 0.10f), Quaternion.Euler(90, 0, 0), 12, false, R(0.012f, -0.09f), R(0.034f, -0.05f), R(0.036f, 0.0f), R(0.028f, 0.0f));   // a bicycle's lamp
            });
            Glow(t, "chair lamp", new[] { V(-0.36f, 0.43f, 0.095f) }, 0.029f, 1f);
            Glow(t, "chair reflectors", new[] { V(-0.17f, 0.78f, -0.42f), V(0.17f, 0.78f, -0.42f) }, 0.03f, 1f, Red);
            string[] names = { "fr", "rr", "rl", "rl", "fl" };
            for (int i = 0; i < 5; i++)
                Wheel(t, "chair caster", names[i], V(feet[i].x, -0.38f, feet[i].z), k => k.Wheel(0.05f, 0.05f, F.Vinyl, 10));
            Seat(t, 0.22f);
        }

        // ------------------------------------------------------------------ the bathtub: castors, and an outboard motor

        static void Tub(Transform t)
        {
            YardKit.Make("tub", t, "body", k =>
            {
                Vector3[] O(float y, float hx, float hz) => YardKit.Ring(V(0, y, 0), hx, hz, 28, 2.7f);
                k.Loft(F.Blue, new[] { O(-0.16f, 0.27f, 0.60f), O(-0.09f, 0.33f, 0.68f), O(0.10f, 0.385f, 0.76f), O(0.30f, 0.41f, 0.80f), O(0.40f, 0.42f, 0.815f) }, true);
                k.Loft(F.Rust, new[] { O(-0.165f, 0.275f, 0.605f), O(-0.19f, 0.2f, 0.5f), O(-0.2f, 0.02f, 0.05f) }, true);
                k.Tube(F.Cream, 0.032f, 8, true, O(0.41f, 0.435f, 0.83f));
                k.Loft(F.Cream, new[] { O(0.42f, 0.41f, 0.805f), O(0.2f, 0.37f, 0.74f), O(0.0f, 0.32f, 0.66f), O(-0.08f, 0.24f, 0.55f), O(-0.1f, 0.02f, 0.05f) }, true, false);
                foreach (float s in Sides)
                    foreach (float z in new[] { -0.7f, 0.7f })
                    {
                        k.Tube(F.Brass, 0.03f, 8, false, YardKit.Bend(4, V(s * 0.31f, -0.02f, z * 0.82f), V(s * 0.385f, -0.06f, z * 0.9f), V(s * 0.38f, -0.17f, z * 0.97f), V(s * 0.35f, -0.24f, z)));
                        k.Box(F.Steel, V(s * 0.35f, -0.25f, z), V(0.12f, 0.02f, 0.12f));
                        foreach (float e in Sides)
                            k.Box(F.Steel, V(s * 0.35f + e * 0.048f, -0.30f, z), V(0.012f, 0.12f, 0.05f), null, 0.003f);
                    }
                // the taps, over the front edge
                k.Rod(F.Brass, V(-0.13f, 0.52f, 0.80f), V(0.13f, 0.52f, 0.80f), 0.022f, 10);
                foreach (float s in Sides)
                {
                    k.Rod(F.Brass, V(s * 0.1f, 0.42f, 0.83f), V(s * 0.1f, 0.52f, 0.80f), 0.016f);
                    k.Rod(F.Brass, V(s * 0.13f, 0.52f, 0.80f), V(s * 0.19f, 0.52f, 0.80f), 0.012f);
                    foreach (var a in new[] { V(0, 0.045f, 0), V(0, 0, 0.045f) })
                        k.Rod(F.Brass, V(s * 0.19f, 0.52f, 0.80f) - a, V(s * 0.19f, 0.52f, 0.80f) + a, 0.01f, 6);
                }
                k.Tube(F.Brass, 0.017f, 8, false, YardKit.Bend(5, V(0, 0.52f, 0.80f), V(0, 0.68f, 0.79f), V(0, 0.74f, 0.71f), V(0, 0.66f, 0.65f)));
                // the outboard: clamp, cowl, leg, screw, tiller
                k.Box(F.Steel, V(0, 0.36f, -0.87f), V(0.2f, 0.2f, 0.06f));
                k.Box(F.Steel, V(0, 0.43f, -0.93f), V(0.09f, 0.14f, 0.14f));
                k.Loft(F.Red, new[] { YardKit.Ring(V(0, 0.52f, -1.02f), 0.10f, 0.15f, 18, 3.4f), YardKit.Ring(V(0, 0.56f, -1.02f), 0.13f, 0.18f, 18, 3.4f), YardKit.Ring(V(0, 0.74f, -1.02f), 0.125f, 0.175f, 18, 3.4f), YardKit.Ring(V(0, 0.79f, -1.01f), 0.095f, 0.14f, 18, 3.4f), YardKit.Ring(V(0, 0.80f, -1.01f), 0.02f, 0.02f, 18, 2f) }, true);
                k.Tube(F.Cream, 0.012f, 6, true, YardKit.Ring(V(0, 0.62f, -1.02f), 0.13f, 0.18f, 18, 3.4f));
                k.Turn(F.Vinyl, V(0, 0.795f, -1.02f), Quaternion.identity, 14, false, R(0.07f, 0), R(0.075f, 0.025f), R(0.03f, 0.035f), R(0, 0.035f));
                k.Box(F.Steel, V(0, 0.17f, -1.02f), V(0.05f, 0.70f, 0.12f), Quaternion.Euler(0, 0, 0), 0.02f, new Vector2(1f, 1.4f));
                k.Turn(F.Steel, V(0, -0.17f, -0.90f), Quaternion.Euler(-90, 0, 0), 12, false, R(0, 0), R(0.03f, 0.05f), R(0.04f, 0.13f), R(0.03f, 0.24f), R(0, 0.24f));
                for (int i = 0; i < 3; i++)
                {
                    var q = Quaternion.Euler(0, 0, i * 120f + 20f);
                    k.Box(F.Brass, V(0, -0.17f, -1.16f) + q * V(0, 0.065f, 0), V(0.075f, 0.1f, 0.012f), q * Quaternion.Euler(0, 32, 0), 0.005f, new Vector2(0.7f, 1f));
                }
                k.Tube(F.Vinyl, 0.017f, 8, false, YardKit.Bend(4, V(0.08f, 0.55f, -0.92f), V(0.2f, 0.58f, -0.78f), V(0.26f, 0.60f, -0.6f)));
                // a ship's lamp on the bow
                k.Tube(F.Brass, 0.012f, 6, false, V(0, 0.30f, 0.80f), V(0, 0.31f, 0.90f), V(0, 0.27f, 0.93f));
                k.Turn(F.Brass, V(0, 0.27f, 0.93f), Quaternion.Euler(180, 0, 0), 12, false, R(0.055f, 0.13f), R(0.06f, 0.115f), R(0.045f, 0.11f));
                k.Turn(F.Brass, V(0, 0.27f, 0.93f), Quaternion.identity, 12, false, R(0.06f, -0.035f), R(0.03f, 0f), R(0, 0.005f));
                // a bottle on the edge
                Bottle(k, V(-0.43f, 0.44f, 0.35f), F.Green);
            });
            Water(t, "bath water", 0.27f, 0.385f, 0.77f, 2.7f, Wet(ref _bath, new Color(0.62f, 0.72f, 0.72f, 0.82f), new Color(0.02f, 0.03f, 0.03f)));
            Glow(t, "tub lamp", new[] { V(0, 0.198f, 0.93f) }, 0.042f, 1f);
            Glow(t, "tub tail", new[] { V(-0.09f, 0.66f, -1.19f), V(0.09f, 0.66f, -1.19f) }, 0.026f, 1f, Red);
            foreach (float s in Sides)
                foreach (float z in new[] { -0.7f, 0.7f })
                    Wheel(t, "tub castor", (z > 0 ? "f" : "r") + (s < 0 ? "l" : "r"), V(s * 0.35f, -0.35f, z), k => k.Wheel(0.118f, 0.075f, F.Brass, 14));
            Seat(t, -0.02f);
        }

        // ------------------------------------------------------------------ the hot tub: staves on truck wheels, a stove behind

        static void HotTub(Transform t)
        {
            const float H = 1.07f, Sharp = 4.4f;
            YardKit.Make("hottub", t, "body", k =>
            {
                Vector3[] O(float y, float h, int n = 44) => YardKit.Ring(V(0, y, 0), h, h, n, Sharp);
                // staves: evenly along the ring
                var ring = O(0f, H, 360);
                float round = 0f;
                for (int i = 0; i < 360; i++)
                    round += (ring[(i + 1) % 360] - ring[i]).magnitude;
                const int N = 46;
                float gone = 0f;
                int put = 0;
                for (int i = 0; i < 360 && put < N; i++)
                {
                    var d = ring[(i + 1) % 360] - ring[i];
                    while (put < N && gone + d.magnitude >= (put + 0.5f) * round / N)
                    {
                        var p = ring[i] + d.normalized * ((put + 0.5f) * round / N - gone);
                        float up = 0.012f * Mathf.Sin(put * 2.4f);
                        k.Box(put % 5 == 3 ? F.DarkWood : F.Wood, p + V(0, 0.27f + up, 0), V(0.06f, 1.0f, round / N - 0.004f), Quaternion.LookRotation(d, Vector3.up), 0.012f);
                        put++;
                    }
                    gone += d.magnitude;
                }
                foreach (float y in new[] { -0.08f, 0.30f, 0.62f })
                    foreach (float e in new[] { -0.012f, 0.012f })
                        k.Tube(F.Zinc, 0.014f, 6, true, O(y + e, H + 0.032f));
                // the rim to lean on, the inside, the bench
                k.Loft(F.DarkWood, new[] { O(0.765f, H + 0.07f), O(0.795f, H + 0.07f) }, true);
                k.Loft(F.Wood, new[] { O(0.796f, H + 0.07f), O(0.80f, H - 0.03f), O(0.797f, H - 0.13f) }, true, true);
                k.Loft(F.DarkWood, new[] { O(0.797f, H - 0.13f), O(0.74f, H - 0.13f) }, true, false);
                k.Loft(F.DarkWood, new[] { O(0.78f, H - 0.04f), O(0.1f, H - 0.04f), O(-0.18f, H - 0.05f), O(-0.2f, 0.05f) }, true, false);
                // chassis: two beams, two axles, a drawbar
                foreach (float s in Sides)
                {
                    k.Box(F.Rust, V(s * 0.55f, -0.28f, 0), V(0.1f, 0.12f, 2.1f));
                    k.Rod(F.Steel, V(-1.0f, -0.3f, s * 0.85f), V(1.0f, -0.3f, s * 0.85f), 0.04f);
                    k.Tube(F.Rust, 0.03f, 8, false, V(s * 0.55f, -0.28f, 1.0f), V(s * 0.12f, -0.30f, 1.33f), V(0, -0.30f, 1.40f));
                    k.Turn(F.Chrome, V(s * 0.62f, 0.12f, 1.13f), Quaternion.Euler(90, 0, 0), 14, false, R(0.03f, -0.05f), R(0.085f, 0.01f), R(0.09f, 0.05f), R(0.074f, 0.05f), R(0.07f, 0.03f));
                }
                k.Turn(F.Chrome, V(0, -0.30f, 1.41f), Quaternion.identity, 12, false, R(0.02f, -0.04f), R(0.042f, -0.015f), R(0.042f, 0.02f), R(0.02f, 0.045f), R(0, 0.045f));
                // the stove that heats it, and its pipe
                k.Turn(F.Rust, V(0.45f, -0.22f, -1.30f), Quaternion.identity, 18, false, R(0.17f, 0), R(0.185f, 0.01f), R(0.18f, 0.2f), R(0.19f, 0.21f), R(0.18f, 0.22f), R(0.18f, 0.5f), R(0.12f, 0.54f), R(0.055f, 0.55f));
                k.Rod(F.Zinc, V(0.45f, 0.3f, -1.30f), V(0.45f, 1.5f, -1.30f), 0.055f, 12);
                k.Turn(F.Zinc, V(0.45f, 1.55f, -1.30f), Quaternion.identity, 12, false, R(0.13f, 0), R(0.02f, 0.08f), R(0, 0.08f));
                foreach (float s in Sides)
                    k.Rod(F.Steel, V(0.45f + s * 0.09f, 1.49f, -1.30f), V(0.45f + s * 0.09f, 1.57f, -1.30f), 0.008f, 5);
                foreach (float y in new[] { -0.05f, 0.42f })
                    k.Rod(F.Steel, V(0.45f, y, -1.13f), V(0.45f, y, -1.08f), 0.05f, 8);
                k.Box(F.Steel, V(0.45f, -0.26f, -1.22f), V(0.4f, 0.05f, 0.5f));
                // steering, on a pipe through the rim
                k.Tube(F.Steel, 0.022f, 8, false, YardKit.Bend(4, V(-0.5f, 0.3f, 0.99f), V(-0.5f, 0.80f, 0.97f), V(-0.5f, 0.97f, 0.86f), V(-0.5f, 1.01f, 0.70f)));
                Steering(k, V(-0.5f, 1.015f, 0.69f), Quaternion.Euler(-62, 0, 0), 0.17f);
                Bottle(k, V(1.03f, 0.8f, 0.25f), F.Green);
                Bottle(k, V(1.03f, 0.8f, 0.36f), F.Brass);
                Bottle(k, V(-1.0f, 0.8f, -0.55f), F.Green);
                // the wire of the bulbs
                k.Tube(F.Rubber, 0.006f, 4, true, O(0.72f, H + 0.055f));
            });
            var b = YardKit.Ring(V(0, 0.685f, 0), H + 0.075f, H + 0.075f, 16, Sharp);
            Glow(t, "hottub bulbs", b, 0.028f);
            Glow(t, "hottub lamps", new[] { V(-0.62f, 0.12f, 1.155f), V(0.62f, 0.12f, 1.155f) }, 0.055f, 1f);
            Glow(t, "hottub tail", new[] { V(-0.75f, 0.15f, -1.12f), V(0.95f, 0.15f, -1.09f) }, 0.045f, 1f, Red);
            Water(t, "hottub water", 0.60f, H - 0.05f, H - 0.05f, Sharp, Wet(ref _water, new Color(0.16f, 0.46f, 0.50f, 0.80f), new Color(0.03f, 0.16f, 0.17f)));
            foreach (float s in Sides)
                foreach (float z in Sides)
                    Wheel(t, "hottub wheel", (z > 0 ? "f" : "r") + (s < 0 ? "l" : "r"), V(s * 1.04f, -0.3f, z * 0.85f), k => k.Wheel(0.295f, 0.19f, F.Cream, 18));
            Seat(t, 0.40f, 0.30f);
        }
    }
}
