using System;
using SmuckoDome.Core.Kart;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>
    /// The rails of the finished tracks: the Speedway's pit gantry with air hoses on reels; Gridlock's construction hoist in the
    /// street, a rail under the subway's ceiling and a pipe in the sewer; Ghoul Manor's iron cages, and meat hooks down in the
    /// catacombs; Stampede Valley's logging rig; carved stone, timber and
    /// rope in Jungle Ruins. (Mount Kaboom's basalt is in KartHooksView.cs.)
    /// </summary>
    public sealed partial class KartRailTheme
    {
        static readonly Color White = new Color(0.93f, 0.93f, 0.9f), Red = new Color(0.86f, 0.07f, 0.06f), Black = new Color(0.07f, 0.07f, 0.08f), Zinc = new Color(0.55f, 0.6f, 0.66f),
            Hazard = new Color(0.98f, 0.66f, 0.06f), Rust = new Color(0.42f, 0.22f, 0.12f), Brass = new Color(0.85f, 0.6f, 0.2f), Wrought = new Color(0.13f, 0.13f, 0.17f), Bone = new Color(0.8f, 0.76f, 0.64f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // ------------------------------------------------------------------ the Speedway: the pit gantry

        public static readonly KartRailTheme Pit = new KartRailTheme { Post = PitPost, Beam = PitBeam, Head = Reel, Line = Hose, Holder = Coupling };

        static void PitPost(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            var rot = Quaternion.LookRotation(road);
            var side = Vector3.Cross(Vector3.up, road);
            foreach (float s in new[] { -1f, 1f })
                foreach (float d in new[] { -0.22f, 0.22f })
                    k.Rod(foot + side * (0.22f * s) + road * d, foot + side * (0.22f * s) + road * d + Vector3.up * (h + 0.42f), 0.055f, White, -1f, 7);
            for (int i = 0; i < 7; i++)   // lattice
            {
                float y = 0.75f + i * (h - 0.7f) / 7f, y1 = y + (h - 0.7f) / 7f, q = i % 2 == 0 ? 1f : -1f;
                foreach (float d in new[] { -0.22f, 0.22f })
                    k.Rod(foot + side * (0.22f * q) + road * d + Vector3.up * y, foot - side * (0.22f * q) + road * d + Vector3.up * y1, 0.03f, White, -1f, 5);
                foreach (float s in new[] { -0.22f, 0.22f })
                    k.Rod(foot + side * s + road * (0.22f * q) + Vector3.up * y, foot + side * s - road * (0.22f * q) + Vector3.up * y1, 0.03f, White, -1f, 5);
            }
            // its foot wrapped in tires, red and white
            for (int i = 0; i < 3; i++)
                k.Turn(foot + Vector3.up * (0.24f * i), Vector3.up, i % 2 == 0 ? Red : White, 16, new Vector2(0.4f, 0f), new Vector2(0.55f, 0.04f), new Vector2(0.55f, 0.2f), new Vector2(0.4f, 0.24f));
            k.Box(foot + Vector3.up * 0.7f, V(0.7f, 0.05f, 0.7f), Black, rot);
        }

        static void PitBeam(KartKit k, Vector3 a, Vector3 b)
        {
            var d = (b - a).normalized;
            var side = Vector3.Cross(Vector3.up, d);
            float len = (b - a).magnitude;
            foreach (float s in new[] { -0.22f, 0.22f })
            {
                k.Rod(a + side * s, b + side * s, 0.055f, White, -1f, 7);
                k.Rod(a + side * s + Vector3.up * 0.44f, b + side * s + Vector3.up * 0.44f, 0.055f, White, -1f, 7);
            }
            int n = Mathf.Max(4, Mathf.RoundToInt(len / 0.75f));
            for (int i = 0; i < n; i++)
            {
                Vector3 p = a + d * (len * i / n), q = a + d * (len * (i + 1) / n);
                float up = i % 2 * 0.44f;
                foreach (float s in new[] { -0.22f, 0.22f })
                    k.Rod(p + side * s + Vector3.up * up, q + side * s + Vector3.up * (0.44f - up), 0.028f, White, -1f, 5);
            }
            // a chequered valance along the front, over the hooks
            int m = Mathf.Max(6, Mathf.RoundToInt(len / 0.3f));
            foreach (float s in new[] { -0.29f, 0.29f })
                for (int i = 0; i < m; i++)
                    for (int j = 0; j < 2; j++)
                        k.Box(a + d * (len * (i + 0.5f) / m) + side * s + Vector3.up * (0.11f + 0.22f * j), V(0.03f, 0.22f, len / m), (i + j) % 2 == 0 ? Black : White, Quaternion.LookRotation(d), 0f);
        }

        /// <summary>A hose reel, its drum across the road.</summary>
        static void Reel(KartKit k, Vector3 at, Vector3 along)
        {
            var c = at + Vector3.up * 0.1f;
            k.Turn(c - along * 0.2f, along, Red, 16, new Vector2(0.05f, 0f), new Vector2(0.4f, 0f), new Vector2(0.4f, 0.05f), new Vector2(0.05f, 0.05f));
            k.Turn(c + along * 0.15f, along, Red, 16, new Vector2(0.05f, 0f), new Vector2(0.4f, 0f), new Vector2(0.4f, 0.05f), new Vector2(0.05f, 0.05f));
            for (int i = 0; i < 5; i++)
                k.Turn(c + along * (-0.15f + 0.06f * i), along, Hazard, 14, new Vector2(0.28f, 0f), new Vector2(0.32f, 0.03f), new Vector2(0.28f, 0.06f));
            k.Rod(c - along * 0.27f, c + along * 0.27f, 0.07f, Zinc, -1f, 8);
        }

        /// <summary>A yellow air hose, coiled where it's slack.</summary>
        static void Hose(KartKit k, float len)
        {
            const int N = 46;
            Vector3 P(int i)
            {
                float u = i / (float)N, w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.12f) * 8f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.92f - u) * 8f));
                float a = u * Mathf.PI * 2f * 5.5f;
                return V(Mathf.Cos(a) * 0.15f * w, -len * u, Mathf.Sin(a) * 0.15f * w);
            }
            for (int i = 0; i < N; i++)
                k.Rod(P(i), P(i + 1), 0.045f, Hazard, -1f, 5);
        }

        static void Coupling(KartKit k)
        {
            k.Rod(V(0f, 0.98f, 0f), V(0f, 0.74f, 0f), 0.09f, Zinc, 0.07f, 8);
            k.Rod(V(0f, 0.86f, 0f), V(0f, 0.8f, 0f), 0.13f, Red, -1f, 8);
        }

        // ------------------------------------------------------------------ Gridlock: by where the row is

        /// <summary>In the street: a scaffold tower and a yellow crane beam.</summary>
        public static readonly KartRailTheme Hoist = new KartRailTheme
        {
            Post = Scaffold, Beam = CraneBeam, Head = Trolley, Chain = Zinc,
            At = (t, row) =>
            {
                foreach (var dip in t.Dips)
                    if (t.RowS(row) > dip.S0 && t.RowS(row) < dip.S1)
                        return dip.Id != "subway" ? SewerPipe! : t.Shells.Exists(sh => t.RowS(row) > sh.S0 && t.RowS(row) < sh.S1) ? TrainRail! : SubwayRail!;
                return Hoist!;
            },
        };

        static void Scaffold(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            var side = Vector3.Cross(Vector3.up, road);
            var rot = Quaternion.LookRotation(road);
            // (away from the road, so it doesn't narrow it)
            var c = foot - road * 0.35f;
            foreach (float s in new[] { -0.55f, 0.55f })
                foreach (float d in new[] { -0.35f, 0.35f })
                {
                    var p = c + side * s + road * d;
                    k.Rod(p, p + Vector3.up * (h + 0.9f), 0.06f, Hazard, -1f, 7);
                    k.Box(p + Vector3.up * 0.05f, V(0.26f, 0.1f, 0.26f), Black, rot);
                }
            for (float y = 1.4f; y < h; y += 1.7f)
            {
                foreach (float d in new[] { -0.35f, 0.35f })
                {
                    k.Rod(c - side * 0.55f + road * d + Vector3.up * y, c + side * 0.55f + road * d + Vector3.up * y, 0.045f, Zinc, -1f, 6);
                    k.Rod(c - side * 0.55f + road * d + Vector3.up * (y - 1.3f), c + side * 0.55f + road * d + Vector3.up * y, 0.035f, Zinc, -1f, 5);
                }
                k.Box(c + Vector3.up * (y + 0.05f), V(1.0f, 0.06f, 0.8f), new Color(0.62f, 0.4f, 0.2f), rot);
            }
            // red and white barrier boards at bumper height
            for (int i = 0; i < 6; i++)
                k.Box(c + road * 0.4f + side * (-0.5f + 0.2f * i) + Vector3.up * 0.75f, V(0.2f, 0.3f, 0.05f), i % 2 == 0 ? Red : White, rot, 0f);
        }

        /// <summary>An I-beam with a black-and-yellow face.</summary>
        static void CraneBeam(KartKit k, Vector3 a, Vector3 b)
        {
            var rot = Quaternion.LookRotation(b - a);
            float len = (b - a).magnitude;
            var c = (a + b) * 0.5f;
            k.Box(c, V(0.42f, 0.08f, len + 1.2f), Hazard, rot);
            k.Box(c + Vector3.up * 0.42f, V(0.42f, 0.08f, len + 1.2f), Hazard, rot);
            k.Box(c + Vector3.up * 0.21f, V(0.1f, 0.36f, len + 1.2f), Hazard, rot);
            int n = Mathf.Max(4, Mathf.RoundToInt(len / 0.7f));
            for (int i = 0; i < n; i += 2)
                foreach (float s in new[] { -0.06f, 0.06f })
                    k.Box(Vector3.Lerp(a, b, (i + 0.5f) / n) + rot * V(s, 0.21f, 0f), V(0.03f, 0.34f, 0.32f), Black, rot * Quaternion.Euler(24f, 0f, 0f), 0f);
        }

        static void Trolley(KartKit k, Vector3 at, Vector3 along)
        {
            var rot = Quaternion.LookRotation(along);
            k.Box(at + Vector3.up * 0.02f, V(0.56f, 0.18f, 0.5f), Black, rot);
            foreach (float s in new[] { -0.26f, 0.26f })
                foreach (float d in new[] { -0.16f, 0.16f })
                    k.Rod(at + rot * V(s - 0.03f, 0.2f, d), at + rot * V(s + 0.03f, 0.2f, d), 0.1f, Zinc, -1f, 9);
            k.Turn(at + rot * V(0f, -0.12f, -0.2f), rot * Vector3.forward, Red, 12, new Vector2(0.17f, 0f), new Vector2(0.17f, 0.4f));
        }

        /// <summary>In the subway: a pair of old running rails slung on rods, under the station's ceiling (6.5 m) or the torn-open
        /// train's (6).</summary>
        public static readonly KartRailTheme SubwayRail = Slung(6.5f), TrainRail = Slung(5.9f);

        static KartRailTheme Slung(float roof) => new KartRailTheme { Chain = Zinc, Height = 4.9f, Head = Trolley,
            Post = (k, foot, h, road) =>
            {
                foreach (float d in new[] { 0.3f, 2.4f })
                {
                    var p = foot + road * d + Vector3.up * h;
                    k.Rod(p, p + Vector3.up * (roof + 0.05f - h), 0.05f, Zinc, -1f, 6);
                    k.Box(p + Vector3.up * (roof - 0.05f - h), V(0.4f, 0.1f, 0.4f), Rust);
                    k.Box(p + Vector3.up * 0.1f, V(0.75f, 0.12f, 0.3f), Rust, Quaternion.LookRotation(road) * Quaternion.identity);
                }
            },
            Beam = (k, a, b) =>
            {
                var rot = Quaternion.LookRotation(b - a);
                float len = (b - a).magnitude;
                foreach (float s in new[] { -0.2f, 0.2f })
                {
                    k.Box((a + b) * 0.5f + rot * V(s, 0.02f, 0f), V(0.17f, 0.05f, len), Rust, rot);
                    k.Box((a + b) * 0.5f + rot * V(s, 0.1f, 0f), V(0.05f, 0.14f, len), Rust, rot);
                    k.Box((a + b) * 0.5f + rot * V(s, 0.2f, 0f), V(0.1f, 0.07f, len), Zinc, rot);
                }
            } };

        /// <summary>In the sewer: a fat green pipe with flanges and a valve, on two brackets out of the vault.</summary>
        public static readonly KartRailTheme SewerPipe = new KartRailTheme { Chain = new Color(0.45f, 0.33f, 0.2f), Height = 4.7f,
            Head = (k, at, along) => k.Turn(at + Vector3.up * 0.05f - along * 0.13f, along, Brass, 12, new Vector2(0.31f, 0f), new Vector2(0.31f, 0.26f)),
            Post = (k, foot, h, road) =>
            {
                Vector3 top = foot + Vector3.up * h, wall = foot - road * 1.6f + Vector3.up * (h - 0.1f);
                k.Rod(top, wall, 0.22f, new Color(0.2f, 0.42f, 0.26f), -1f, 12);
                k.Turn(top - road * 0.5f, road, Rust, 12, new Vector2(0.32f, 0f), new Vector2(0.32f, 0.12f));
                k.Rod(top + road * 0.7f, top + road * 0.7f + Vector3.up * 1.7f, 0.05f, Rust, -1f, 6);
            },
            Beam = (k, a, b) =>
            {
                k.Rod(a, b, 0.22f, new Color(0.2f, 0.42f, 0.26f), -1f, 14);
                var d = (b - a).normalized;
                int n = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / 3f));
                for (int i = 0; i <= n; i++)
                    k.Turn(Vector3.Lerp(a, b, i / (float)n) - d * 0.06f, d, Rust, 14, new Vector2(0.32f, 0f), new Vector2(0.32f, 0.12f));
                // a red valve wheel on top, and slime down the side
                var c = Vector3.Lerp(a, b, 0.5f) + d * 0.6f;
                k.Rod(c, c + Vector3.up * 0.45f, 0.05f, Brass, -1f, 6);
                k.Turn(c + Vector3.up * 0.42f, Vector3.up, Red, 14, new Vector2(0.2f, 0f), new Vector2(0.28f, 0f), new Vector2(0.28f, 0.06f), new Vector2(0.2f, 0.06f));
                for (int i = 0; i < 7; i++)
                    k.Box(Vector3.Lerp(a, b, (i + 0.3f) / 7f) + Vector3.down * (0.24f + 0.05f * (i % 3)), V(0.12f, 0.2f + 0.12f * (i % 3), 0.12f), new Color(0.24f, 0.5f, 0.12f));
            } };

        // ------------------------------------------------------------------ Ghoul Manor

        /// <summary>Two gibbet posts and a wrought bar; every weapon hangs in a cage with its front torn open.</summary>
        public static readonly KartRailTheme Cages = new KartRailTheme
        {
            Chain = new Color(0.3f, 0.3f, 0.36f), Post = Gibbet, Beam = WroughtBar, Head = Skull, Holder = Cage, Height = 4.9f,
            At = (t, row) =>
            {
                foreach (var dip in t.Dips)   // (down in the catacombs)
                    if (t.RowS(row) > dip.S0 && t.RowS(row) < dip.S1)
                        return Meat!;
                return Cages!;
            },
        };

        static void Gibbet(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            var rot = Quaternion.LookRotation(road);
            var wood = new Color(0.27f, 0.19f, 0.15f);
            k.Box(foot + Vector3.up * (h * 0.5f + 0.2f), V(0.36f, h + 0.6f, 0.36f), wood, rot);
            k.Box(foot + Vector3.up * 0.15f, V(0.9f, 0.3f, 0.9f), new Color(0.3f, 0.3f, 0.33f), rot);
            foreach (float y in new[] { 0.9f, 2.4f, h - 0.4f })
                k.Box(foot + Vector3.up * y, V(0.42f, 0.12f, 0.42f), Wrought, rot);
            k.Rod(foot + Vector3.up * (h - 1.2f), foot + Vector3.up * h + road * 1.2f, 0.11f, wood, -1f, 6);
            k.Turn(foot + Vector3.up * (h + 0.5f), Vector3.up, Wrought, 6, new Vector2(0.24f, 0f), new Vector2(0.12f, 0.16f), new Vector2(0f, 0.6f));   // a spike
        }

        static void WroughtBar(KartKit k, Vector3 a, Vector3 b)
        {
            k.Rod(a, b, 0.09f, Wrought, -1f, 8);
            k.Rod(a + Vector3.up * 0.34f, b + Vector3.up * 0.34f, 0.06f, Wrought, -1f, 8);
            int n = Mathf.Max(4, Mathf.RoundToInt((b - a).magnitude / 0.55f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                k.Rod(p, p + Vector3.up * (i % 2 == 0 ? 0.55f : 0.34f), 0.035f, Wrought, -1f, 5);
                if (i % 2 == 0)
                    k.Rod(p + Vector3.up * 0.55f, p + Vector3.up * 0.8f, 0.07f, Wrought, 0.004f, 5);
            }
        }

        static void Skull(KartKit k, Vector3 at, Vector3 along)
        {
            var front = -Vector3.Cross(Vector3.up, along);
            foreach (float s in new[] { -1f, 1f })   // both ways: it's seen from behind too
            {
                var f = front * s;
                k.Add(KartKit.Ball, Matrix4x4.TRS(at + f * 0.12f + Vector3.up * 0.12f, Quaternion.LookRotation(f), V(0.42f, 0.42f, 0.4f)), Bone);
                k.Box(at + f * 0.2f - Vector3.up * 0.1f, V(0.22f, 0.16f, 0.2f), Bone, Quaternion.LookRotation(f));
                foreach (float e in new[] { -1f, 1f })
                    k.Add(KartKit.Ball, Matrix4x4.TRS(at + f * 0.3f + along * (0.085f * e) + Vector3.up * 0.12f, Quaternion.identity, Vector3.one * 0.12f), Black);
            }
        }

        /// <summary>A bird cage of iron bars round the weapon, open at the front and back (where the karts go through).</summary>
        static void Cage(KartKit k)
        {
            const float R = 0.7f, Top = 0.95f, Low = -0.95f;
            foreach (float y in new[] { Low, 0.1f, Top - 0.15f })
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f, b = (i + 1) * Mathf.PI / 8f;
                    k.Rod(V(Mathf.Cos(a) * R, y, Mathf.Sin(a) * R), V(Mathf.Cos(b) * R, y, Mathf.Sin(b) * R), 0.035f, Wrought, -1f, 5);
                }
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                var o = V(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R;
                if (Mathf.Abs(o.x) < 0.55f && o.z < 0f)
                    k.Rod(o + Vector3.up * (Top - 0.15f), o * 1.25f + Vector3.up * 0.45f, 0.03f, Wrought, -1f, 5);   // (bent out of the way)
                else
                    k.Rod(o + Vector3.up * Low, o + Vector3.up * (Top - 0.15f), 0.03f, Wrought, -1f, 5);
                k.Rod(o + Vector3.up * (Top - 0.15f), Vector3.up * (Top + 0.3f), 0.03f, Wrought, -1f, 5);
            }
            k.Turn(V(0f, Top + 0.22f, 0f), Vector3.up, Wrought, 8, new Vector2(0.12f, 0f), new Vector2(0.12f, 0.12f));
        }

        /// <summary>Down in the catacombs: a butcher's rail with big steel meat hooks.</summary>
        public static readonly KartRailTheme Meat = new KartRailTheme
        {
            Chain = Zinc, Post = Gibbet, Holder = MeatHook,
            Beam = (k, a, b) =>
            {
                k.Rod(a, b, 0.11f, Zinc, -1f, 9);
                var d = (b - a).normalized;
                int n = Mathf.Max(3, Mathf.RoundToInt((b - a).magnitude / 1.3f));
                for (int i = 0; i <= n; i++)   // blood-red collars, and small bare hooks between
                {
                    var p = Vector3.Lerp(a, b, i / (float)n);
                    k.Rod(p - d * 0.06f, p + d * 0.06f, 0.16f, new Color(0.5f, 0.05f, 0.05f), -1f, 9);
                    k.Link(p + Vector3.down * 0.4f, Quaternion.LookRotation(d), 0.24f, 0.6f, 0.035f, Zinc);
                }
            },
        };

        static void MeatHook(KartKit k)
        {
            // an S of thick bar: down from the chain, round under the weapon, its point up in front
            Vector3 was = V(0f, 1.05f, 0.18f);
            for (int i = 0; i <= 14; i++)
            {
                float a = Mathf.Lerp(90f, 330f, i / 14f) * Mathf.Deg2Rad;
                var p = V(0f, 0.62f + Mathf.Sin(a) * 0.34f, 0.18f + -Mathf.Cos(a) * 0.34f);
                k.Rod(was, p, 0.06f, Zinc, i == 14 ? 0.01f : -1f, 7);
                was = p;
            }
        }

        // ------------------------------------------------------------------ Stampede Valley: a logging rig

        static readonly Color Log = new Color(0.62f, 0.38f, 0.2f), Bark = new Color(0.36f, 0.22f, 0.14f), Rope = new Color(0.86f, 0.72f, 0.42f);

        /// <summary>Two log A-frames, a peeled trunk across, a cable over it and a pulley block for every hook.</summary>
        public static readonly KartRailTheme Logging = new KartRailTheme { Post = LogFrame, Beam = LogBeam, Head = Pulley, Chain = new Color(0.62f, 0.6f, 0.58f), Height = 4.8f };

        static void LogFrame(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            var side = Vector3.Cross(Vector3.up, road);
            var top = foot + Vector3.up * (h + 0.15f);
            foreach (float s in new[] { -1f, 1f })
            {
                var a = foot + side * (0.85f * s) - road * 0.1f + Vector3.down * 0.3f;
                var d = (top - a).normalized;
                k.Rod(a, top + d * 0.75f, 0.2f, Bark, 0.16f, 9);
                k.Rod(top + d * 0.73f, top + d * 0.78f, 0.15f, Log, -1f, 9);   // (its sawn end)
            }
            k.Rod(foot + Vector3.up * 1.5f - side * 0.85f, foot + Vector3.up * 1.5f + side * 0.85f, 0.11f, Log, -1f, 8);
            for (int i = 0; i < 4; i++)   // lashed together
                k.Turn(top + Vector3.up * (-0.16f + 0.08f * i), Vector3.up, Rope, 12, new Vector2(0.26f, 0f), new Vector2(0.31f, 0.04f), new Vector2(0.26f, 0.08f));
            // a guy line back to a peg
            k.Rod(top, foot - road * 1.7f, 0.025f, Zinc, -1f, 4);
            k.Rod(foot - road * 1.7f + Vector3.down * 0.2f, foot - road * 1.75f + Vector3.up * 0.35f, 0.07f, Bark, 0.05f, 6);
            foreach (float y in new[] { 0.9f, 1.05f })   // a band of blaze paint, so nobody drives into it
                k.Box(foot + Vector3.up * y + road * 0.02f, V(1.15f - y * 0.2f, 0.07f, 0.46f), Hazard, Quaternion.LookRotation(road));
        }

        static void LogBeam(KartKit k, Vector3 a, Vector3 b)
        {
            var d = (b - a).normalized;
            Vector3 p = a - d * 0.5f, q = b + d * 0.5f;
            k.Rod(p, q, 0.2f, Log, 0.17f, 10);
            foreach (var (e, o) in new[] { (p, -d), (q, d) })
                k.Rod(e, e + o * 0.03f, 0.16f, Rope, -1f, 10);
            int n = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / 2.4f));
            for (int i = 0; i <= n; i++)
            {
                var c = Vector3.Lerp(a, b, i / (float)n);
                k.Rod(c - d * 0.06f, c + d * 0.06f, 0.225f, Black, -1f, 10);
                if (i < n)   // stubs where the branches were
                    k.Rod(c + d * 0.9f, c + d * 0.95f + Quaternion.AngleAxis(i * 130f, d) * Vector3.up * 0.36f, 0.06f, Bark, 0.04f, 6);
            }
            k.Rod(a + Vector3.up * 0.42f, b + Vector3.up * 0.42f, 0.035f, Zinc, -1f, 5);
        }

        static void Pulley(KartKit k, Vector3 at, Vector3 along)
        {
            var rot = Quaternion.LookRotation(along);
            foreach (float s in new[] { -0.09f, 0.09f })
                k.Box(at + rot * V(0f, -0.02f, s), V(0.3f, 0.42f, 0.05f), Bark, rot);
            k.Turn(at + rot * V(0f, -0.04f, -0.05f), along, Zinc, 14, new Vector2(0.2f, 0f), new Vector2(0.15f, 0.05f), new Vector2(0.2f, 0.1f));
            k.Rod(at + rot * V(0f, 0.05f, -0.14f), at + rot * V(0f, 0.05f, 0.14f), 0.05f, Red, -1f, 8);
        }

        // ------------------------------------------------------------------ Jungle Ruins

        static readonly Color Stone = new Color(0.56f, 0.55f, 0.44f), StoneDark = new Color(0.36f, 0.37f, 0.3f), Moss = new Color(0.27f, 0.46f, 0.14f), Leaf = new Color(0.2f, 0.62f, 0.16f), Gold = new Color(1f, 0.74f, 0.14f);

        /// <summary>Two carved pillars with a face, a timber across them that the vines have found, and everything on ropes.</summary>
        public static readonly KartRailTheme Ruins = new KartRailTheme { Post = Totem, Beam = VineBeam, Head = Knot, Line = RopeLine, Height = 4.7f };

        static void Totem(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            var rot = Quaternion.LookRotation(road);
            var side = Vector3.Cross(Vector3.up, road);
            k.Box(foot + Vector3.up * 0.1f, V(1.05f, 0.5f, 1.05f), StoneDark, rot, 0.06f);
            int n = 5;
            float b = (h - 0.3f) / n;
            for (int i = 0; i < n; i++)   // blocks, none quite straight
                k.Box(foot + Vector3.up * (0.33f + b * (i + 0.5f)), V(i == 2 ? 0.86f : 0.74f, b - 0.03f, i == 2 ? 0.86f : 0.74f), i % 2 == 0 ? Stone : Stone * 0.86f, rot * Quaternion.Euler(0f, (i * 37 % 9) - 4f, 0f), 0.05f);
            // the face: gold eyes, a square mouth with teeth, toward the road and toward whoever's coming
            foreach (var f in new[] { road, side, -side })
            {
                var r = Quaternion.LookRotation(f);
                var c = foot + Vector3.up * (0.33f + b * 2.5f) + f * 0.44f;
                foreach (float s in new[] { -1f, 1f })
                {
                    k.Box(c + r * V(0.19f * s, 0.16f, 0f), V(0.2f, 0.15f, 0.05f), StoneDark, r, 0.01f);
                    k.Box(c + r * V(0.19f * s, 0.16f, 0.02f), V(0.1f, 0.08f, 0.05f), Gold, r, 0.01f);
                }
                k.Box(c + r * V(0f, 0.02f, 0.03f), V(0.13f, 0.24f, 0.12f), Stone, r, 0.02f);
                k.Box(c + r * V(0f, -0.2f, 0f), V(0.52f, 0.17f, 0.05f), StoneDark, r, 0.01f);
                for (int t = 0; t < 4; t++)
                    k.Box(c + r * V(-0.18f + 0.12f * t, -0.16f, 0.02f), V(0.07f, 0.08f, 0.04f), Bone, r, 0.005f);
            }
            k.Box(foot + Vector3.up * (h + 0.32f), V(0.98f, 0.22f, 0.98f), Stone, rot, 0.05f);
            k.Box(foot + Vector3.up * (h + 0.44f), V(0.8f, 0.07f, 0.8f), Moss, rot * Quaternion.Euler(0f, 8f, 0f), 0.02f);
            Vine(k, foot + Vector3.up * 0.2f, foot + Vector3.up * (h + 0.3f), 0.52f, 2.4f, 26, 5);
        }

        /// <summary>A creeper wound round from a to b, r out, with leaves.</summary>
        static void Vine(KartKit k, Vector3 a, Vector3 b, float r, float turns, int n, int leaves)
        {
            var d = (b - a).normalized;
            var x = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var y = Vector3.Cross(d, x);
            Vector3 P(float u)
            {
                float q = u * turns * Mathf.PI * 2f;
                return Vector3.Lerp(a, b, u) + (x * Mathf.Cos(q) + y * Mathf.Sin(q)) * (r + 0.03f * Mathf.Sin(q * 3f));
            }
            for (int i = 0; i < n; i++)
                k.Rod(P(i / (float)n), P((i + 1) / (float)n), 0.045f, Moss, -1f, 5);
            for (int i = 0; i < leaves * 3; i++)
            {
                float u = (i + 0.5f) / (leaves * 3f);
                var at = P(u);
                var o = (at - Vector3.Lerp(a, b, u)).normalized;
                k.Box(at + o * 0.1f, V(0.2f, 0.02f, 0.28f), i % 3 == 0 ? Moss : Leaf, Quaternion.LookRotation(o + Vector3.down * 0.5f) * Quaternion.Euler(0f, 0f, i * 50f), 0.008f);
            }
        }

        static void VineBeam(KartKit k, Vector3 a, Vector3 b)
        {
            var d = (b - a).normalized;
            float len = (b - a).magnitude;
            k.Rod(a - d * 0.45f, b + d * 0.45f, 0.19f, new Color(0.42f, 0.3f, 0.19f), 0.165f, 9);
            Vine(k, a, b, 0.22f, len / 2.1f, Mathf.RoundToInt(len * 4.5f), Mathf.RoundToInt(len * 0.8f));
            foreach (var p in new[] { a + d * 0.35f, b - d * 0.35f })   // lashed to the pillars
                for (int i = 0; i < 4; i++)
                    k.Rod(p + d * (0.09f * i - 0.17f), p + d * (0.09f * i - 0.1f), 0.235f, Rope, -1f, 10);
            for (int i = 1; i < 7; i++)   // creepers hanging down, short: they never hide a hook
            {
                var p = Vector3.Lerp(a, b, i / 7f + 0.02f * (i % 3)) + Vector3.down * 0.15f;
                float l = 0.35f + 0.14f * (i * 5 % 4);
                k.Rod(p, p + Vector3.down * l + d * 0.05f, 0.025f, Moss, 0.012f, 4);
                k.Box(p + Vector3.down * l, V(0.14f, 0.2f, 0.02f), Leaf, Quaternion.Euler(0f, i * 40f, 14f), 0.006f);
            }
        }

        static void Knot(KartKit k, Vector3 at, Vector3 along)
        {
            for (int i = 0; i < 4; i++)
                k.Rod(at + Vector3.up * 0.1f + along * (0.085f * i - 0.17f), at + Vector3.up * 0.1f + along * (0.085f * i - 0.1f), 0.24f, Rope, -1f, 10);
            k.Add(KartKit.Ball, Matrix4x4.TRS(at + Vector3.down * 0.12f, Quaternion.identity, Vector3.one * 0.26f), Rope);
        }

        /// <summary>Two strands twisted, a knot half way.</summary>
        static void RopeLine(KartKit k, float len)
        {
            int n = Mathf.Max(6, Mathf.RoundToInt(len * 9f));
            for (int s = 0; s < 2; s++)
                for (int i = 0; i < n; i++)
                {
                    Vector3 P(int j)
                    {
                        float a = j * 0.9f + s * Mathf.PI;
                        return V(Mathf.Cos(a) * 0.04f, -len * j / n, Mathf.Sin(a) * 0.04f);
                    }
                    k.Rod(P(i), P(i + 1), 0.045f, s == 0 ? Rope : Rope * 0.8f, -1f, 5);
                }
            k.Add(KartKit.Ball, Matrix4x4.TRS(Vector3.down * (len * 0.55f), Quaternion.identity, V(0.22f, 0.18f, 0.22f)), Rope);
        }
    }
}
