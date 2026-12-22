using System;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>The rails of the next three tracks: a ship's spar and tackle in Pirate Cove, the works' own overhead crane at BOOM &amp; SONS, a
    /// ski lift at Frostbite Pass.</summary>
    public sealed partial class KartRailTheme
    {
        static readonly Color OldWood = new Color(0.36f, 0.22f, 0.12f), Tar = new Color(0.12f, 0.09f, 0.08f), Hemp = new Color(0.72f, 0.58f, 0.36f), Sail = new Color(0.82f, 0.74f, 0.58f),
            Ice = new Color(0.72f, 0.9f, 1f), LiftGreen = new Color(0.12f, 0.36f, 0.3f), Snow = new Color(0.95f, 0.97f, 1f);

        // ------------------------------------------------------------------ Pirate Cove: a yard between two masts

        public static readonly KartRailTheme Spar = new KartRailTheme { Post = MastPost, Beam = Yard, Head = Tackle, Line = Tarred, Height = 4.8f };

        static void MastPost(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            var side = Vector3.Cross(Vector3.up, road);
            k.Rod(foot + Vector3.down * 0.4f, foot + Vector3.up * (h + 1.7f), 0.24f, OldWood, 0.13f, 9);
            foreach (float y in new[] { 0.5f, 1.9f, 3.4f, h - 0.35f })   // iron bands, rope lashings
                k.Rod(foot + Vector3.up * y, foot + Vector3.up * (y + 0.12f), 0.26f - y * 0.016f, y < 3f ? Tar : Hemp, -1f, 9);
            k.Turn(foot, Vector3.up, Tar, 10, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.22f), new Vector2(0.34f, 0.3f), new Vector2(0.2f, 0.3f));
            // shrouds with their ratlines, down to the back
            Vector3 top = foot + Vector3.up * (h + 0.5f);
            Vector3 L(int s, float u) => Vector3.Lerp(foot - road * 0.75f + side * (0.75f * s), top, u);
            foreach (int s in new[] { -1, 1 })
                k.Rod(L(s, 0f), top, 0.035f, Tar, -1f, 5);
            for (int i = 1; i < 8; i++)
                k.Rod(L(-1, i * 0.115f), L(1, i * 0.115f), 0.022f, Hemp, -1f, 4);
            // a lantern on a bracket, a cannonball rack at the foot
            var lamp = foot + road * 0.45f + Vector3.up * 3.0f;
            k.Rod(foot + Vector3.up * 3.3f, lamp + Vector3.up * 0.28f, 0.03f, Tar, -1f, 5);
            k.Rod(lamp - Vector3.up * 0.16f, lamp + Vector3.up * 0.16f, 0.1f, new Color(1f, 0.72f, 0.28f), 0.12f, 6).Rod(lamp + Vector3.up * 0.16f, lamp + Vector3.up * 0.3f, 0.15f, Tar, 0.02f, 6);
            for (int i = 0; i < 4; i++)
                k.Turn(foot - road * 0.55f + side * (-0.36f + 0.24f * i), Vector3.up, Black, 8, new Vector2(0f, 0f), new Vector2(0.1f, 0.04f), new Vector2(0.12f, 0.12f), new Vector2(0.1f, 0.2f), new Vector2(0f, 0.24f));
        }

        static void Yard(KartKit k, Vector3 a, Vector3 b)
        {
            Vector3 d = (b - a).normalized, mid = (a + b) * 0.5f + Vector3.up * 0.22f;
            float len = (b - a).magnitude;
            k.Rod(mid, a - d * 0.7f + Vector3.up * 0.22f, 0.17f, OldWood, 0.09f, 9).Rod(mid, b + d * 0.7f + Vector3.up * 0.22f, 0.17f, OldWood, 0.09f, 9);
            // the sail furled on top of it, tied every metre
            int n = Mathf.Max(6, Mathf.RoundToInt(len / 0.9f));
            for (int i = 0; i < n; i++)
            {
                Vector3 p = a + d * (len * (i + 0.04f) / n) + Vector3.up * 0.46f, q = a + d * (len * (i + 0.96f) / n) + Vector3.up * 0.46f, c = (p + q) * 0.5f + Vector3.up * 0.05f;
                k.Rod(p, c, 0.1f, Sail, 0.19f, 8).Rod(c, q, 0.19f, i % 2 == 0 ? Sail : Sail * 0.93f, 0.1f, 8);
                k.Rod(p - d * 0.03f + Vector3.up * -0.02f, p + d * 0.05f, 0.13f, Hemp, -1f, 7);
            }
        }

        static void Tackle(KartKit k, Vector3 at, Vector3 along)
        {
            k.Rod(at + Vector3.up * 0.1f - along * 0.07f, at + Vector3.up * 0.1f + along * 0.07f, 0.24f, Hemp, -1f, 10);
            var c = at + Vector3.down * 0.16f;
            k.Box(c, V(0.2f, 0.36f, 0.24f), OldWood, Quaternion.LookRotation(along), 0.08f);
            k.Rod(c - along * 0.17f, c + along * 0.17f, 0.06f, Brass, -1f, 8);
        }

        static void Tarred(KartKit k, float len)
        {
            foreach (float s in new[] { -0.05f, 0.05f })
                k.Rod(V(s, 0f, 0f), V(s * 0.4f, -len, 0f), 0.032f, Hemp, -1f, 5);
            for (float y = 0.3f; y < len; y += 0.42f)
                k.Rod(V(0f, -y, 0f), V(0f, -y - 0.09f, 0f), 0.075f, Tar, -1f, 6);
        }

        // ------------------------------------------------------------------ BOOM & SONS: the works' crane

        public static readonly KartRailTheme Works = new KartRailTheme { Post = Stanchion, Beam = CraneGirder, Head = Hoisting, Chain = new Color(0.3f, 0.27f, 0.25f), Height = 4.8f };

        static readonly Color Grime = new Color(0.62f, 0.42f, 0.08f), Oily = new Color(0.17f, 0.15f, 0.15f);

        static void Stanchion(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            var side = Vector3.Cross(Vector3.up, road);
            var rot = Quaternion.LookRotation(road);
            // an H of rolled steel, rivets up its flanges
            k.Box(foot + Vector3.up * (h * 0.5f + 0.2f), V(0.07f, h + 0.4f, 0.42f), Oily, rot, 0.01f);
            foreach (float d in new[] { -0.21f, 0.21f })
            {
                k.Box(foot + road * d + Vector3.up * (h * 0.5f + 0.2f), V(0.46f, h + 0.4f, 0.07f), Rust, rot, 0.01f);
                for (float y = 1.7f; y < h; y += 0.42f)
                    foreach (float s in new[] { -0.16f, 0.16f })
                        k.Box(foot + road * (d * 1.2f) + side * s + Vector3.up * y, V(0.06f, 0.06f, 0.05f), Rust * 1.35f, rot, 0.02f);
            }
            // hazard bands at bumper height
            for (int i = 0; i < 6; i++)
                k.Box(foot + Vector3.up * (0.12f + 0.23f * i), V(0.54f, 0.23f, 0.56f), i % 2 == 0 ? Hazard : Black, rot, 0.02f);
            // the knee brace, a warning lamp in its cage
            k.Rod(foot + Vector3.up * (h - 1.3f) + road * 0.2f, foot + Vector3.up * h + road * 1.4f, 0.09f, Rust, -1f, 6);
            var lamp = foot + Vector3.up * (h + 0.52f);
            k.Rod(lamp, lamp + Vector3.up * 0.26f, 0.13f, new Color(1f, 0.32f, 0.05f), 0.1f, 9).Rod(lamp + Vector3.up * 0.26f, lamp + Vector3.up * 0.3f, 0.15f, Black, -1f, 9);
        }

        static void CraneGirder(KartKit k, Vector3 a, Vector3 b)
        {
            var d = (b - a).normalized;
            var rot = Quaternion.LookRotation(d);
            float len = (b - a).magnitude;
            var c = (a + b) * 0.5f + Vector3.up * 0.3f;
            k.Box(c, V(0.1f, 0.5f, len), Grime, rot, 0.01f);
            foreach (float y in new[] { -0.27f, 0.27f })
                k.Box(c + Vector3.up * y, V(0.42f, 0.07f, len + 0.3f), Grime * 0.85f, rot, 0.01f);
            int n = Mathf.Max(4, Mathf.RoundToInt(len / 1.1f));
            for (int i = 0; i <= n; i++)
                k.Box(a + d * (len * i / n) + Vector3.up * 0.3f, V(0.36f, 0.5f, 0.05f), i % 3 == 0 ? Oily : Grime * 0.7f, rot, 0.01f);
            // the cable feeding the trolleys, hanging in loops
            for (int i = 0; i < n; i++)
            {
                Vector3 side = Vector3.Cross(Vector3.up, d) * 0.3f, p = a + d * (len * i / n) + side + Vector3.up * 0.1f, q = a + d * (len * (i + 1) / n) + side + Vector3.up * 0.1f, m = (p + q) * 0.5f + Vector3.down * 0.26f;
                k.Rod(p, m, 0.025f, Black, -1f, 4).Rod(m, q, 0.025f, Black, -1f, 4);
            }
        }

        static void Hoisting(KartKit k, Vector3 at, Vector3 along)
        {
            var rot = Quaternion.LookRotation(along);
            k.Box(at + Vector3.down * 0.06f, V(0.5f, 0.24f, 0.46f), Red * 0.75f, rot, 0.04f);
            k.Rod(at + Vector3.down * 0.06f - along * 0.42f, at + Vector3.down * 0.06f - along * 0.2f, 0.12f, Oily, -1f, 10);
            foreach (float s in new[] { -0.16f, 0.16f })
                foreach (float e in new[] { -0.15f, 0.15f })
                    k.Rod(at + along * e + rot * V(s, 0.08f, 0f), at + along * e + rot * V(s * 1.5f, 0.08f, 0f), 0.08f, Zinc, -1f, 10);
        }

        // ------------------------------------------------------------------ Frostbite Pass: a ski lift

        public static readonly KartRailTheme Lift = new KartRailTheme { Post = Pylon, Beam = LiftCable, Head = Sheave, Line = Hanger, Height = 4.8f };

        static void Pylon(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            var side = Vector3.Cross(Vector3.up, road);
            k.Rod(foot + Vector3.down * 0.4f, foot + Vector3.up * (h + 0.7f), 0.26f, LiftGreen, 0.17f, 12);
            // a crash mat round it, a snow drift against it
            k.Turn(foot, Vector3.up, new Color(0.95f, 0.4f, 0.05f), 12, new Vector2(0.42f, 0f), new Vector2(0.44f, 0.1f), new Vector2(0.44f, 1.35f), new Vector2(0.4f, 1.45f), new Vector2(0.24f, 1.45f));
            foreach (float y in new[] { 0.45f, 0.95f })
                k.Rod(foot + Vector3.up * y, foot + Vector3.up * (y + 0.07f), 0.455f, White, -1f, 12);
            k.Turn(foot - road * 0.3f, Vector3.up, Snow, 10, new Vector2(0.95f, 0f), new Vector2(0.75f, 0.2f), new Vector2(0.4f, 0.36f), new Vector2(0f, 0.42f));
            // rungs, the crossarm, a cap of snow, icicles
            for (float y = 1.8f; y < h; y += 0.42f)
                k.Rod(foot - road * 0.2f + side * -0.17f + Vector3.up * y, foot - road * 0.2f + side * 0.17f + Vector3.up * y, 0.02f, Zinc, -1f, 4);
            var arm = foot + Vector3.up * (h + 0.55f);
            k.Rod(arm - side * 0.75f, arm + side * 0.75f, 0.09f, LiftGreen, -1f, 8);
            k.Turn(foot + Vector3.up * (h + 0.68f), Vector3.up, Snow, 10, new Vector2(0.24f, 0f), new Vector2(0.27f, 0.09f), new Vector2(0.17f, 0.2f), new Vector2(0f, 0.25f));
            for (int i = 0; i < 6; i++)
                k.Rod(arm + side * (-0.62f + 0.25f * i) + Vector3.down * 0.05f, arm + side * (-0.62f + 0.25f * i) + Vector3.down * (0.34f + 0.16f * (i * 7 % 3)), 0.035f, Ice, 0.002f, 5);
        }

        static void LiftCable(KartKit k, Vector3 a, Vector3 b)
        {
            var d = (b - a).normalized;
            var side = Vector3.Cross(Vector3.up, d);
            float len = (b - a).magnitude;
            foreach (float s in new[] { -0.55f, 0.55f })
                k.Rod(a + side * s + Vector3.up * 0.55f, b + side * s + Vector3.up * 0.55f, 0.035f, Black, -1f, 6);
            k.Rod(a, b, 0.09f, LiftGreen, -1f, 9);
            k.Box((a + b) * 0.5f + Vector3.up * 0.12f, V(0.2f, 0.08f, len * 0.98f), Snow, Quaternion.LookRotation(d), 0.04f);
            int n = Mathf.Max(5, Mathf.RoundToInt(len / 1.6f));
            for (int i = 0; i <= n; i++)
            {
                var p = a + d * (len * i / n);
                foreach (float s in new[] { -0.55f, 0.55f })
                    k.Rod(p, p + side * s + Vector3.up * 0.55f, 0.03f, Zinc, -1f, 5);
            }
            for (int i = 0; i < n * 2; i++)
                k.Rod(a + d * (len * (i + 0.5f) / (n * 2)) + Vector3.down * 0.06f, a + d * (len * (i + 0.5f) / (n * 2)) + Vector3.down * (0.2f + 0.13f * (i * 5 % 4)), 0.03f, Ice, 0.002f, 5);
        }

        /// <summary>A pulley's two wheels, red, on the beam.</summary>
        static void Sheave(KartKit k, Vector3 at, Vector3 along)
        {
            var side = Vector3.Cross(Vector3.up, along);
            foreach (float e in new[] { -0.2f, 0.2f })
                k.Rod(at + along * e + Vector3.up * 0.02f - side * 0.07f, at + along * e + Vector3.up * 0.02f + side * 0.07f, 0.19f, Red, -1f, 12)
                    .Rod(at + along * e + Vector3.up * 0.02f - side * 0.1f, at + along * e + Vector3.up * 0.02f + side * 0.1f, 0.06f, Zinc, -1f, 8);
            k.Box(at + Vector3.down * 0.12f, V(0.1f, 0.14f, 0.5f), Zinc, Quaternion.LookRotation(along), 0.03f);
        }

        /// <summary>A chair's bent steel arm.</summary>
        static void Hanger(KartKit k, float len)
        {
            Vector3 a = V(0.16f, -len * 0.3f, 0f), b = V(0.16f, -len * 0.72f, 0f);
            k.Rod(Vector3.zero, a, 0.045f, Zinc, -1f, 7).Rod(a, b, 0.045f, Zinc, -1f, 7).Rod(b, V(0f, -len, 0f), 0.045f, Zinc, -1f, 7);
        }
    }
}
