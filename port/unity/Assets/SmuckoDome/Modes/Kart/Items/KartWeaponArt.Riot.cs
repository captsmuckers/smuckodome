using UnityEngine;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>
    /// Wave 3's own bodies (2026-12-22; the packs' patrol car, battle tank and army truck looked like another game's): all of it made here of the same chunky pieces as
    /// the weapons, the karts' proportions (short, fat, big wheels) and Lilith's roadster's finish. Metres, +Z ahead, the ground at y = 0; wheels
    /// and limbs are pieces of their own so they can turn.
    /// </summary>
    public static partial class KartWeaponArt
    {
        static readonly Color Chrome = new Color(0.78f, 0.81f, 0.86f), CopWhite = new Color(0.95f, 0.94f, 0.9f), CopBlack = new Color(0.07f, 0.07f, 0.09f), CopNavy = new Color(0.1f, 0.15f, 0.34f),
            Gold = new Color(1f, 0.76f, 0.16f), Rubber = new Color(0.08f, 0.08f, 0.09f), Flesh = new Color(0.93f, 0.62f, 0.48f), Hide = new Color(0.42f, 0.27f, 0.17f),
            Olive = new Color(0.44f, 0.5f, 0.22f), OliveDark = new Color(0.29f, 0.34f, 0.16f), Canvas = new Color(0.68f, 0.6f, 0.38f), Rot = new Color(0.47f, 0.72f, 0.33f), RotDark = new Color(0.33f, 0.55f, 0.24f);

        /// <summary>A five-pointed star lying in rot's X and Y, a little raised in its middle.</summary>
        static void Star(KartKit k, Vector3 at, Quaternion rot, float r, Color c)
        {
            Vector3 On(int i, float rr) => at + rot * V(Mathf.Sin(i * Mathf.PI / 5f) * rr, Mathf.Cos(i * Mathf.PI / 5f) * rr, 0f);
            var mid = at + rot * V(0f, 0f, r * 0.16f);
            for (int i = 0; i < 10; i += 2)
            {
                k.Plate(c, mid, On(i + 9, r * 0.45f), On(i, r));
                k.Plate(c * 0.78f, mid, On(i, r), On(i + 1, r * 0.45f));
            }
        }

        /// <summary>A fat tyre on a dished rim, its axle along x, the hub facing out both sides.</summary>
        static void FatWheel(KartKit k, float r, float w, Color rim, Color hub, bool star)
        {
            k.Turn(V(-w * 0.5f, 0, 0), Vector3.right, Rubber, 22, P(r * 0.62f, 0.02f), P(r * 0.9f, 0f), P(r, w * 0.18f), P(r, w * 0.82f), P(r * 0.9f, w), P(r * 0.62f, w - 0.02f));
            for (int i = 0; i < 11; i++)   // (lugs: you see it roll)
                k.Box(Quaternion.Euler(i * 360f / 11f, 0, 0) * V(0, r, 0), V(w * 0.72f, 0.05f, r * 0.2f), Rubber * 1.6f, Quaternion.Euler(i * 360f / 11f, 0, 0), 0.01f);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Rod(V(s * (w * 0.5f - 0.06f), 0, 0), V(s * w * 0.5f, 0, 0), r * 0.62f, rim, r * 0.62f, 18);
                k.Rod(V(s * w * 0.5f, 0, 0), V(s * (w * 0.5f + 0.05f), 0, 0), r * 0.3f, hub, r * 0.24f, 12);
                if (star)
                    Star(k, V(s * (w * 0.5f + 0.012f), 0, 0), Quaternion.Euler(0, 90f * s, 0), r * 0.55f, hub);
                else
                    for (int i = 0; i < 6; i++)
                        k.Rod(Quaternion.Euler(i * 60f, 0, 0) * V(s * w * 0.5f, r * 0.44f, 0), Quaternion.Euler(i * 60f, 0, 0) * V(s * (w * 0.5f + 0.03f), r * 0.44f, 0), 0.03f, hub, -1f, 6);
            }
        }

        // ------------------------------------------------------------------ SNITCH: the pursuit wagon

        /// <summary>Where the wagon's wheels go (front pair, rear pair), their radii and widths.</summary>
        public static readonly (Vector3 At, float R, float W)[] CopWheels =
        {
            (new Vector3(-0.86f, 0.44f, 1.0f), 0.44f, 0.36f), (new Vector3(0.86f, 0.44f, 1.0f), 0.44f, 0.36f),
            (new Vector3(-0.9f, 0.54f, -1.02f), 0.54f, 0.46f), (new Vector3(0.9f, 0.54f, -1.02f), 0.54f, 0.46f),
        };
        public static void CopFront(KartKit k) => FatWheel(k, CopWheels[0].R, CopWheels[0].W, CopWhite, Gold, true);
        public static void CopRear(KartKit k) => FatWheel(k, CopWheels[2].R, CopWheels[2].W, CopWhite, Gold, true);

        /// <summary>Its black paint (a mesh of its own: it's lacquered, as Lilith's is).</summary>
        public static void CopPaint(KartKit k)
        {
            k.Box(V(0, 0.62f, 0.02f), V(1.32f, 0.5f, 3.0f), CopBlack, null, 0.14f);
            // the nose, high and blunt; the bonnet with a scoop on it
            k.Box(V(0, 0.8f, 1.06f), V(1.16f, 0.46f, 0.98f), CopBlack, Quaternion.Euler(4f, 0, 0), 0.13f);
            k.Box(V(0, 1.07f, 1.0f), V(0.46f, 0.14f, 0.6f), CopBlack, Quaternion.Euler(4f, 0, 0), 0.05f);
            k.Box(V(0, 0.82f, -1.2f), V(1.22f, 0.4f, 0.72f), CopBlack, Quaternion.Euler(-5f, 0, 0), 0.12f);
            // fat wings over the wheels
            foreach (float s in new[] { -1f, 1f })
                foreach (int i in new[] { 0, 2 })
                {
                    var (at, r, w) = CopWheels[i];
                    for (int q = -3; q <= 3; q++)
                    {
                        float a = q * 24f;
                        k.Box(V(s * Mathf.Abs(at.x), at.y, at.z) + Quaternion.Euler(a, 0, 0) * V(0, r + 0.1f, 0), V(w + 0.12f, 0.1f, (r + 0.1f) * 0.47f), CopBlack, Quaternion.Euler(a, 0, 0), 0.03f);
                    }
                }
        }

        /// <summary>The rest of it: white doors with a gold star, a roof on posts, a mean face with a mouthful of chrome, and the officer.</summary>
        public static void CopTrim(KartKit k)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                k.Box(V(0.665f * s, 0.68f, -0.02f), V(0.09f, 0.46f, 0.98f), CopWhite, null, 0.03f);
                Star(k, V(0.722f * s, 0.7f, -0.02f), Quaternion.Euler(0, 90f * s, 0), 0.21f, Gold);
                k.Rod(V(0.64f * s, 0.92f, -0.42f), V(0.64f * s, 0.92f, 0.4f), 0.035f, Chrome, -1f, 7);
                // posts, mirrors, a spotlight, pipes along the sill
                k.Rod(V(0.54f * s, 0.86f, 0.5f), V(0.47f * s, 1.56f, 0.26f), 0.045f, CopBlack, -1f, 7).Rod(V(0.54f * s, 0.86f, -0.66f), V(0.47f * s, 1.56f, -0.5f), 0.06f, CopBlack, -1f, 7);
                k.Rod(V(0.6f * s, 1.0f, 0.46f), V(0.84f * s, 1.1f, 0.44f), 0.022f, Chrome, -1f, 5).Box(V(0.88f * s, 1.12f, 0.43f), V(0.16f, 0.13f, 0.05f), CopBlack, null, 0.02f);
                k.Rod(V(0.7f * s, 0.34f, 0.5f), V(0.7f * s, 0.36f, -0.5f), 0.07f, Chrome, -1f, 9).Rod(V(0.7f * s, 0.36f, -0.5f), V(0.98f * s, 0.42f, -0.62f), 0.07f, Chrome, 0.1f, 9);
                // eyes: round lamps under heavy lids
                k.Rod(V(0.42f * s, 0.94f, 1.4f), V(0.42f * s, 0.95f, 1.6f), 0.17f, Chrome, 0.21f, 16).Rod(V(0.42f * s, 0.95f, 1.6f), V(0.42f * s, 0.95f, 1.63f), 0.18f, new Color(1f, 0.93f, 0.66f), 0.17f, 16);
                k.Box(V(0.42f * s, 1.09f, 1.56f), V(0.5f, 0.12f, 0.24f), CopBlack, Quaternion.Euler(8f, 0, 20f * s), 0.04f);
                k.Box(V(0.5f * s, 0.72f, -1.58f), V(0.2f, 0.12f, 0.05f), Red);
            }
            // the mouth
            k.Box(V(0, 0.63f, 1.53f), V(0.98f, 0.3f, 0.12f), Rubber, null, 0.04f);
            for (int i = 0; i < 7; i++)
                k.Box(V(-0.39f + 0.13f * i, 0.63f + (i % 2 == 0 ? 0.012f : -0.012f), 1.6f), V(0.095f, 0.25f, 0.05f), Chrome, Quaternion.Euler(0, 0, (i - 3) * -1.5f), 0.02f);
            // a ram on the front, bent up at its ends
            k.Rod(V(-0.5f, 0.4f, 1.72f), V(0.5f, 0.4f, 1.72f), 0.075f, Steel, -1f, 9);
            foreach (float s in new[] { -1f, 1f })
                k.Rod(V(0.5f * s, 0.4f, 1.72f), V(0.74f * s, 0.62f, 1.62f), 0.075f, Steel, 0.06f, 9).Rod(V(0.28f * s, 0.4f, 1.7f), V(0.28f * s, 0.46f, 1.45f), 0.05f, Steel, -1f, 6)
                    .Rod(V(0.28f * s, 0.4f, 1.72f), V(0.28f * s, 0.78f, 1.74f), 0.055f, Steel, -1f, 8);
            k.Rod(V(-0.28f, 0.78f, 1.74f), V(0.28f, 0.78f, 1.74f), 0.055f, Steel, -1f, 8);
            // the roof, its lamp bar (the blinking is light laid over the two domes), the aerial
            k.Box(V(0, 1.6f, -0.12f), V(1.12f, 0.12f, 1.0f), CopWhite, null, 0.05f);
            k.Box(V(0, 1.7f, -0.1f), V(0.94f, 0.08f, 0.26f), Steel, null, 0.03f);
            foreach (float s in new[] { -1f, 1f })
                k.Turn(V(0.27f * s, 1.73f, -0.1f), Vector3.up, s < 0f ? Red : Blue, 14, P(0.17f, 0f), P(0.17f, 0.08f), P(0.12f, 0.18f), P(0f, 0.22f));
            k.Rod(V(0.5f, 0.98f, -1.4f), V(0.6f, 2.15f, -1.72f), 0.018f, Steel, 0.008f, 5);
            // the spare on its tail
            k.Turn(V(0, 0.86f, -1.54f), Vector3.back, Rubber, 18, P(0.14f, 0f), P(0.32f, 0f), P(0.36f, 0.06f), P(0.32f, 0.16f), P(0.14f, 0.16f));
            Star(k, V(0, 0.86f, -1.715f), Quaternion.Euler(0, 180f, 0), 0.2f, Gold);
            k.Rod(V(0, 0.86f, -1.52f), V(0, 0.86f, -1.7f), 0.2f, CopWhite, -1f, 16);
            Officer(k, V(0f, 0.86f, -0.34f));
        }

        /// <summary>Him: too wide for the car. A peaked cap, dark glasses, a moustache.</summary>
        static void Officer(KartKit k, Vector3 at)
        {
            k.Box(at + V(0, 0.1f, 0f), V(0.72f, 0.42f, 0.4f), CopNavy, null, 0.12f);
            k.Rod(at + V(0, 0.28f, 0f), at + V(0, 0.4f, 0.02f), 0.13f, Flesh, 0.12f, 10);
            k.Add(KartKit.Ball, Matrix4x4.TRS(at + V(0, 0.47f, 0.03f), Quaternion.identity, V(0.36f, 0.34f, 0.35f)), Flesh);
            Star(k, at + V(-0.17f, 0.18f, 0.205f), Quaternion.identity, 0.075f, Gold);
            k.Box(at + V(0, 0.5f, 0.17f), V(0.31f, 0.08f, 0.08f), Black, null, 0.02f);
            k.Add(KartKit.Ball, Matrix4x4.TRS(at + V(0, 0.44f, 0.21f), Quaternion.identity, V(0.09f, 0.09f, 0.1f)), Flesh * 0.92f);
            k.Box(at + V(0, 0.375f, 0.19f), V(0.21f, 0.055f, 0.07f), Hide, null, 0.02f);
            // (the cap clears the roof)
            k.Turn(at + V(0, 0.54f, 0.01f), Vector3.up, CopNavy, 16, P(0.19f, 0f), P(0.19f, 0.06f), P(0.26f, 0.12f), P(0.2f, 0.15f), P(0f, 0.16f));
            k.Box(at + V(0, 0.55f, 0.21f), V(0.3f, 0.025f, 0.14f), Black, Quaternion.Euler(14f, 0, 0), 0.01f);
            Star(k, at + V(0, 0.625f, 0.215f), Quaternion.Euler(-14f, 0, 0), 0.055f, Gold);
            foreach (float s in new[] { -1f, 1f })
                k.Rod(at + V(0.34f * s, 0.2f, 0.02f), at + V(0.36f * s, 0.0f, 0.3f), 0.09f, CopNavy, 0.075f, 8).Rod(at + V(0.36f * s, 0.0f, 0.3f), at + V(0.15f * s, 0.12f, 0.58f), 0.07f, CopNavy, 0.06f, 8)
                    .Add(KartKit.Ball, Matrix4x4.TRS(at + V(0.14f * s, 0.13f, 0.6f), Quaternion.identity, Vector3.one * 0.14f), CopWhite);
            k.Link(at + V(0, 0.14f, 0.62f), Quaternion.Euler(-24f, 0, 0), 0.4f, 0.4f, 0.025f, Rubber, 16, 6);
        }

        /// <summary>The whole wagon in one, standing (in a kart's hand, the icon).</summary>
        static void Police(KartKit k)
        {
            CopPaint(k);
            CopTrim(k);
            for (int i = 0; i < 4; i++)
                k.Sub(i < 2 ? CopFront : CopRear, CopWheels[i].At);
        }

        // ------------------------------------------------------------------ BIGGER PROBLEM: the tank

        /// <summary>What wears its driver's color (white here: the color is laid over it).</summary>
        public static void TankPaint(KartKit k) => TankPaint(k, Color.white);

        static void TankPaint(KartKit k, Color a)
        {
            Color b = a * 0.8f;
            b.a = 1f;
            k.Box(V(0, 0.74f, 0.0f), V(1.2f, 0.42f, 2.5f), a, null, 0.15f);
            k.Box(V(0, 0.7f, 1.14f), V(1.16f, 0.34f, 0.5f), a, Quaternion.Euler(-32f, 0, 0), 0.08f);
            foreach (float s in new[] { -1f, 1f })   // mudguards over the tracks, turned down at their ends
            {
                k.Box(V(0.78f * s, 0.98f, -0.02f), V(0.56f, 0.09f, 2.3f), b, null, 0.03f);
                k.Box(V(0.78f * s, 0.9f, 1.22f), V(0.56f, 0.09f, 0.4f), b, Quaternion.Euler(32f, 0, 0), 0.03f);
                k.Box(V(0.78f * s, 0.9f, -1.26f), V(0.56f, 0.09f, 0.4f), b, Quaternion.Euler(-32f, 0, 0), 0.03f);
            }
            // a turret like a helmet
            k.Turn(V(0, 0.93f, -0.16f), Vector3.up, a, 20, P(0.74f, 0f), P(0.78f, 0.14f), P(0.7f, 0.36f), P(0.48f, 0.54f), P(0.2f, 0.6f), P(0f, 0.6f));
            k.Box(V(0, 1.17f, 0.52f), V(0.52f, 0.36f, 0.34f), b, null, 0.1f);
        }

        /// <summary>Tracks, gun, hatch: the iron of it.</summary>
        public static void TankIron(KartKit k)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                // the track: a fat band round its wheels, one plate after another
                Vector3 On(float u)
                {
                    const float L = 0.92f, R = 0.4f;
                    float len = 4f * L + 2f * Mathf.PI * R, d = Mathf.Repeat(u, 1f) * len;
                    if (d < 2f * L) return V(0.78f * s, 0.44f + R, L - d);
                    d -= 2f * L;
                    if (d < Mathf.PI * R) return V(0.78f * s, 0.44f + R * Mathf.Cos(d / R), -L - R * Mathf.Sin(d / R));
                    d -= Mathf.PI * R;
                    if (d < 2f * L) return V(0.78f * s, 0.44f - R, -L + d);
                    d -= 2f * L;
                    return V(0.78f * s, 0.44f - R * Mathf.Cos(d / R), L + R * Mathf.Sin(d / R));
                }
                const int N = 34;
                for (int i = 0; i < N; i++)
                {
                    Vector3 p = On(i / (float)N), q = On((i + 1f) / N);
                    k.Box((p + q) * 0.5f, V(0.5f, 0.09f, (q - p).magnitude * 0.9f), i % 2 == 0 ? Dark : Dark * 0.75f, Quaternion.LookRotation(q - p, Vector3.Cross(q - p, Vector3.right)), 0.02f);
                }
                k.Box(V(0.78f * s, 0.44f, 0f), V(0.36f, 0.56f, 2.1f), Dark * 0.6f, null, 0.05f);
                for (int i = 0; i < 4; i++)
                {
                    float z = -0.9f + 0.6f * i, r = i == 0 || i == 3 ? 0.31f : 0.26f;
                    k.Rod(V(0.8f * s, 0.44f - (0.31f - r), z), V(1.0f * s, 0.44f - (0.31f - r), z), r, Steel, r * 0.9f, 16).Rod(V(1.0f * s, 0.44f - (0.31f - r), z), V(1.04f * s, 0.44f - (0.31f - r), z), r * 0.4f, Gold, -1f, 10);
                }
                // lamps, exhausts
                k.Rod(V(0.4f * s, 0.92f, 1.22f), V(0.4f * s, 0.93f, 1.38f), 0.1f, Steel, 0.12f, 12).Rod(V(0.4f * s, 0.93f, 1.38f), V(0.4f * s, 0.93f, 1.4f), 0.1f, new Color(1f, 0.93f, 0.66f), -1f, 12);
                k.Rod(V(0.32f * s, 0.86f, -1.2f), V(0.36f * s, 1.26f, -1.42f), 0.075f, Steel, 0.095f, 9);
            }
            // a gun far too fat for it
            k.Turn(V(0, 1.18f, 0.6f), V(0, 0.05f, 1f).normalized, Dark, 16, P(0.2f, 0f), P(0.2f, 0.12f), P(0.15f, 0.18f), P(0.15f, 0.86f), P(0.24f, 0.92f), P(0.26f, 1.16f), P(0.17f, 1.18f), P(0.15f, 0.9f));
            // the hatch, a pennant
            k.Turn(V(-0.2f, 1.45f, -0.3f), Vector3.up, Steel, 14, P(0.24f, 0f), P(0.24f, 0.08f), P(0.16f, 0.12f), P(0f, 0.13f));
            k.Rod(V(0.42f, 1.3f, -0.5f), V(0.46f, 2.2f, -0.62f), 0.02f, Steel, 0.012f, 5);
            k.Plate(Gold, V(0.46f, 2.18f, -0.62f), V(0.455f, 1.94f, -0.59f), V(0.4f, 2.02f, -1.05f));
            foreach (float s in new[] { -1f, 1f })
                Star(k, V(0.745f * s, 1.15f, -0.16f), Quaternion.Euler(0, 90f * s, 0) * Quaternion.Euler(-14f, 0, 0), 0.22f, Gold);
        }

        static void Tank(KartKit k)
        {
            TankPaint(k, Olive * 1.15f);
            TankIron(k);
        }

        // ------------------------------------------------------------------ the arms truck

        public static readonly (Vector3 At, float R, float W)[] TruckWheels =
        {
            (new Vector3(-0.92f, 0.52f, 1.35f), 0.52f, 0.4f), (new Vector3(0.92f, 0.52f, 1.35f), 0.52f, 0.4f),
            (new Vector3(-0.92f, 0.52f, -0.75f), 0.52f, 0.4f), (new Vector3(0.92f, 0.52f, -0.75f), 0.52f, 0.4f),
            (new Vector3(-0.92f, 0.52f, -1.75f), 0.52f, 0.4f), (new Vector3(0.92f, 0.52f, -1.75f), 0.52f, 0.4f),
        };
        public static void TruckWheel(KartKit k) => FatWheel(k, 0.52f, 0.4f, OliveDark, Gold, false);

        /// <summary>A short-nosed army lorry, its back open: crates, a torn canvas on hoops, and a man in a hat who'd rather not be seen.</summary>
        public static void TruckBody(KartKit k)
        {
            k.Box(V(0, 0.72f, -0.25f), V(1.1f, 0.22f, 4.1f), Dark, null, 0.05f);
            // the cab: blunt nose, round roof, a visor over two panes
            k.Box(V(0, 1.12f, 1.62f), V(1.4f, 0.66f, 0.86f), Olive, null, 0.18f);
            k.Box(V(0, 1.3f, 0.96f), V(1.72f, 1.05f, 0.86f), Olive, null, 0.16f);
            k.Box(V(0, 1.92f, 0.94f), V(1.66f, 0.3f, 0.92f), OliveDark, null, 0.12f);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Box(V(0.38f * s, 1.62f, 1.4f), V(0.66f, 0.38f, 0.05f), new Color(0.16f, 0.24f, 0.33f), Quaternion.Euler(-8f, 0, 0), 0.02f);
                k.Box(V(0.87f * s, 1.6f, 0.98f), V(0.04f, 0.36f, 0.5f), new Color(0.16f, 0.24f, 0.33f), null, 0.01f);
                k.Box(V(0.92f * s, 1.12f, 1.35f), V(0.44f, 0.12f, 1.16f), OliveDark, null, 0.05f);
                k.Rod(V(0.46f * s, 1.12f, 2.0f), V(0.46f * s, 1.12f, 2.14f), 0.15f, Steel, 0.18f, 14).Rod(V(0.46f * s, 1.12f, 2.14f), V(0.46f * s, 1.12f, 2.16f), 0.15f, new Color(1f, 0.9f, 0.55f), -1f, 14);
                k.Rod(V(0.86f * s, 1.5f, 0.42f), V(0.86f * s, 2.45f, 0.4f), 0.09f, Steel, 0.11f, 10);
                k.Rod(V(0.84f * s, 1.75f, 1.42f), V(1.1f * s, 1.8f, 1.44f), 0.02f, Steel, -1f, 5).Box(V(1.12f * s, 1.72f, 1.44f), V(0.12f, 0.3f, 0.04f), OliveDark, null, 0.02f);
            }
            k.Box(V(0, 2.02f, 1.42f), V(1.5f, 0.06f, 0.3f), OliveDark, Quaternion.Euler(16f, 0, 0), 0.02f);
            for (int i = 0; i < 6; i++)   // grille, then a bumper in hazard paint
                k.Box(V(-0.25f + 0.1f * i, 1.08f, 2.07f), V(0.05f, 0.4f, 0.05f), Dark, null, 0.01f);
            for (int i = 0; i < 9; i++)
                k.Box(V(-0.8f + 0.2f * i, 0.66f, 2.16f), V(0.2f, 0.24f, 0.2f), i % 2 == 0 ? new Color(0.98f, 0.66f, 0.06f) : Black, null, 0.03f);
            // the back: boards, crates, hoops with what's left of the canvas
            k.Box(V(0, 0.92f, -1.05f), V(1.86f, 0.14f, 2.7f), Wood * 0.7f, null, 0.03f);
            foreach (float s in new[] { -1f, 1f })
                for (int j = 0; j < 2; j++)
                    k.Box(V(0.9f * s, 1.12f + 0.24f * j, -1.05f), V(0.07f, 0.18f, 2.62f), j == 0 ? Olive : OliveDark, null, 0.02f);
            for (int i = 0; i < 3; i++)
            {
                float z = 0.1f - 0.95f * i;
                for (int q = 0; q < 8; q++)
                {
                    Vector3 On(int n) => V(0.9f * Mathf.Cos(n * Mathf.PI / 8f), 1.45f + 0.85f * Mathf.Sin(n * Mathf.PI / 8f), z);
                    k.Rod(On(q), On(q + 1), 0.035f, Steel, -1f, 5);
                    if (i == 2 || (i == 1 && q % 3 == 0))
                        continue;   // (torn away)
                    k.Plate(q % 2 == 0 ? Canvas : Canvas * 0.86f, On(q), On(q + 1), On(q + 1) + V(0, i == 1 ? -0.1f : 0.02f, i == 1 ? -0.5f : -0.95f), On(q) + V(0, i == 1 ? -0.06f : 0.02f, i == 1 ? -0.62f : -0.95f));
                }
            }
            foreach (var (p, sz, yaw) in new[] { (V(-0.42f, 1.24f, -0.2f), 0.5f, 4f), (V(0.4f, 1.22f, -0.35f), 0.46f, -7f), (V(-0.05f, 1.66f, -0.25f), 0.4f, 14f), (V(-0.45f, 1.2f, -1.0f), 0.42f, -5f) })
            {
                var rot = Quaternion.Euler(0, yaw, 0);
                k.Box(p, Vector3.one * sz, Wood, rot, 0.02f);
                foreach (float s in new[] { -1f, 1f })
                    k.Box(p + rot * V(0, 0, s * sz * 0.5f), V(sz * 1.02f, sz * 0.18f, 0.03f), Wood * 0.75f, rot * Quaternion.Euler(0, 0, 38f), 0.01f);
            }
            // him, sitting among it: a long coat, a hat over his eyes, a cigar
            var c = V(0.42f, 1.0f, -1.25f);
            k.Turn(c, Vector3.up, Hide, 12, P(0.3f, 0f), P(0.27f, 0.3f), P(0.16f, 0.58f), P(0f, 0.6f));
            k.Add(KartKit.Ball, Matrix4x4.TRS(c + V(0, 0.68f, -0.02f), Quaternion.identity, V(0.26f, 0.28f, 0.26f)), Flesh);
            k.Turn(c + V(0, 0.76f, -0.02f), Vector3.up, Dark, 16, P(0f, 0f), P(0.27f, 0f), P(0.27f, 0.03f), P(0.15f, 0.04f), P(0.13f, 0.18f), P(0f, 0.2f));
            k.Rod(c + V(0.04f, 0.62f, -0.13f), c + V(0.08f, 0.61f, -0.3f), 0.022f, Hide * 0.7f, -1f, 6).Rod(c + V(0.08f, 0.61f, -0.3f), c + V(0.083f, 0.61f, -0.32f), 0.024f, new Color(1f, 0.45f, 0.1f), -1f, 6);
        }

        static void Truck(KartKit k)
        {
            TruckBody(k);
            foreach (var w in TruckWheels)
                k.Sub(TruckWheel, w.At);
        }

        // ------------------------------------------------------------------ DEAD WEIGHT: the dead

        /// <summary>A zombie's joints (its own space, feet on the ground, 1.75 m tall with its stoop): torso, head, arms, legs.</summary>
        public static readonly Vector3[] ZedAt = { new Vector3(0, 0.74f, 0), new Vector3(0, 1.3f, 0.12f), new Vector3(-0.28f, 1.2f, 0.06f), new Vector3(0.28f, 1.2f, 0.06f), new Vector3(-0.13f, 0.76f, 0), new Vector3(0.13f, 0.76f, 0) };

        static readonly Color[] Shirts = { new Color(0.62f, 0.24f, 0.22f), new Color(0.3f, 0.34f, 0.5f), new Color(0.78f, 0.72f, 0.58f) };

        public static void ZedTorso(KartKit k, int kind)
        {
            var shirt = Shirts[kind % 3];
            k.Box(V(0, 0.08f, 0), V(0.4f, 0.24f, 0.27f), new Color(0.22f, 0.24f, 0.33f), null, 0.07f);
            k.Box(V(0, 0.34f, 0.04f), V(0.5f, 0.46f, 0.31f), shirt, Quaternion.Euler(10f, 0, 0), 0.1f);
            // torn open: ribs, and a bite out of his side
            k.Box(V(0.09f, 0.34f, 0.185f), V(0.19f, 0.28f, 0.05f), RotDark, Quaternion.Euler(10f, 0, 6f), 0.03f);
            for (int i = 0; i < 3; i++)
                k.Box(V(0.09f, 0.26f + 0.075f * i, 0.215f + 0.01f * i), V(0.17f, 0.028f, 0.03f), Bone, Quaternion.Euler(0, 0, 8f), 0.01f);
            if (kind % 3 == 2)   // (this one was somebody: a tie)
                k.Box(V(-0.06f, 0.36f, 0.215f), V(0.07f, 0.34f, 0.025f), Red * 0.8f, Quaternion.Euler(10f, 0, -9f), 0.01f);
            for (int i = 0; i < 5; i++)
                k.Plate(shirt * 0.8f, V(-0.22f + 0.09f * i, 0.16f, 0.15f), V(-0.13f + 0.09f * i, 0.16f, 0.15f), V(-0.18f + 0.09f * i, 0.04f - 0.02f * (i % 2), 0.17f));
        }

        public static void ZedHead(KartKit k, int kind)
        {
            k.Rod(V(0, -0.06f, -0.03f), V(0, 0.06f, 0.02f), 0.09f, RotDark, -1f, 8);
            k.Add(KartKit.Ball, Matrix4x4.TRS(V(0, 0.22f, 0.05f), Quaternion.identity, V(0.42f, 0.44f, 0.42f)), Rot);
            // the jaw hangs; one eye's bigger than the other
            k.Box(V(0.01f, 0.03f, 0.15f), V(0.26f, 0.1f, 0.2f), Rot, Quaternion.Euler(16f, 0, 4f), 0.04f);
            k.Box(V(0.01f, 0.1f, 0.21f), V(0.2f, 0.07f, 0.1f), Black, null, 0.02f);
            for (int i = 0; i < 4; i++)
                k.Box(V(-0.075f + 0.055f * i, i % 2 == 0 ? 0.125f : 0.075f, 0.265f), V(0.035f, 0.045f, 0.02f), Bone, Quaternion.Euler(0, 0, i * 7f - 10f), 0.01f);
            foreach (float s in new[] { -1f, 1f })
            {
                float r = s < 0f ? 0.13f : 0.1f;
                k.Add(KartKit.Ball, Matrix4x4.TRS(V(0.095f * s, 0.26f, 0.225f), Quaternion.identity, Vector3.one * r), new Color(1f, 0.96f, 0.6f));
                k.Add(KartKit.Ball, Matrix4x4.TRS(V(0.09f * s, 0.255f, 0.225f + r * 0.42f), Quaternion.identity, Vector3.one * r * 0.36f), Black);
                k.Add(KartKit.Ball, Matrix4x4.TRS(V(0.21f * s, 0.2f, 0.04f), Quaternion.identity, V(0.05f, 0.1f, 0.08f)), RotDark);
            }
            if (kind % 3 == 0)   // a few hairs, a split skull, a paper hat... each his own
                for (int i = 0; i < 6; i++)
                    k.Rod(V(-0.12f + 0.05f * i, 0.4f, 0.02f), V(-0.17f + 0.07f * i, 0.5f + 0.03f * (i % 2), -0.03f), 0.018f, Hide, 0.004f, 4);
            else if (kind % 3 == 1)
                k.Add(KartKit.Ball, Matrix4x4.TRS(V(0.07f, 0.36f, 0.02f), Quaternion.identity, V(0.22f, 0.18f, 0.24f)), new Color(0.95f, 0.5f, 0.6f)).Add(KartKit.Ball, Matrix4x4.TRS(V(0.1f, 0.4f, -0.05f), Quaternion.identity, V(0.13f, 0.11f, 0.14f)), new Color(0.86f, 0.38f, 0.5f));
            else
                k.Turn(V(-0.03f, 0.37f, 0.02f), V(-0.2f, 1f, 0f).normalized, Dark, 14, P(0.24f, 0f), P(0.24f, 0.03f), P(0.15f, 0.04f), P(0.14f, 0.19f), P(0f, 0.2f));
        }

        /// <summary>An arm hanging from its shoulder down -y, 0.62 long: a rag of sleeve, a big hand.</summary>
        public static void ZedArm(KartKit k, int kind)
        {
            k.Rod(V(0, 0.03f, 0), V(0, -0.2f, 0), 0.09f, Shirts[kind % 3] * 0.9f, 0.1f, 9);
            k.Rod(V(0, -0.18f, 0), V(0, -0.5f, 0.01f), 0.062f, Rot, 0.055f, 8);
            k.Box(V(0, -0.56f, 0.01f), V(0.13f, 0.14f, 0.07f), Rot, null, 0.03f);
            for (int i = 0; i < 4; i++)
                k.Rod(V(-0.05f + 0.033f * i, -0.61f, 0.01f), V(-0.066f + 0.044f * i, -0.73f, 0.05f), 0.022f, RotDark, 0.013f, 5);
        }

        /// <summary>A leg from its hip down -y, 0.76 long: torn trousers, a bare foot.</summary>
        public static void ZedLeg(KartKit k)
        {
            k.Rod(V(0, 0.02f, 0), V(0, -0.44f, 0), 0.115f, new Color(0.22f, 0.24f, 0.33f), 0.12f, 9);
            k.Rod(V(0, -0.42f, 0), V(0, -0.7f, 0), 0.065f, Rot, 0.055f, 8);
            k.Box(V(0, -0.72f, 0.06f), V(0.15f, 0.08f, 0.28f), Rot, null, 0.03f);
        }
    }
}
