using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using R = SmuckoDome.Core.Modes.CookoutLine.CookRules;

namespace SmuckoDome.Modes.CookoutLine
{
    /// <summary>Why it's called DIRTY: old fat on the floor, the tiles and the steel, a hood somebody has driven something into, a mop nobody uses. All of
    /// it brown and flat, never the colour or the shape of food: what lies on it still shows.</summary>
    public static partial class DinerLooks
    {
        /// <summary>The place at four in the morning: low and warm inside, blue outside.</summary>
        public static readonly SetLight Late = new SetLight
        {
            Sky = new Rgba(0.045f, 0.05f, 0.085f), Fog = new Rgba(0.045f, 0.05f, 0.085f), FogFrom = 30, FogTo = 170, Shade = new Rgba(0.52f, 0.44f, 0.46f),
            Sun = 1.2, SunColor = new Rgba(1f, 0.86f, 0.70f), SunRot = new Vector3(-66f, 25f, 0f), Exposure = 0.35f,
        };

        static Texture2D? _blots;
        static readonly Dictionary<string, Material> _dirt = new Dictionary<string, Material>();

        /// <summary>Four ragged spots, two by two, gone toward their rims.</summary>
        static Texture2D Blots()
        {
            if (_blots != null)
                return _blots;
            const int N = 512, H2 = N / 2;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int q = x / H2 + 2 * (y / H2);
                    float u = (x % H2 + 0.5f) / H2 * 2f - 1f, v = (y % H2 + 0.5f) / H2 * 2f - 1f, n = 0f, amp = 0.5f, f = 2.2f;
                    for (int o = 0; o < 4; o++, amp *= 0.5f, f *= 2.1f)
                        n += amp * Mathf.PerlinNoise(u * f + q * 13.7f + 30f, v * f + q * 7.9f + 30f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.98f - Mathf.Sqrt(u * u + v * v) - (0.95f - n * 1.45f)) * 7f)) * Mathf.Clamp01((0.98f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) * 8f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * (0.65f + 0.35f * n) * 255f));
                }
            _blots = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "diner dirt", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            _blots.SetPixels32(px);
            _blots.Apply(true, true);
            return _blots;
        }

        static Material Dirt(string name, Color c, float smooth)
        {
            if (!_dirt.TryGetValue(name, out var m) || m == null)
            {
                _dirt[name] = m = Mats.Lit(c, "diner " + name);
                m.SetTexture("_BaseMap", Blots());
                m.SetFloat("_Smoothness", smooth);
            }
            return m;
        }

        /// <summary>A spot on a face: its middle, and half its size along two ways.</summary>
        static void Spill(SetMesh m, Vector3 at, Vector3 right, Vector3 up, Vector3 outward, int i)
        {
            var uv = new Vector2(i % 2 * 0.5f, i / 2 % 2 * 0.5f);
            m.Quad(at - right - up, at + right - up, at + right + up, at - right + up, outward, Color.white, uv, uv + new Vector2(0.5f, 0.5f));
        }

        static void OnFloor(SetMesh m, float x, float y, float z, float wide, float len, float turn, int i)
        {
            var q = Quaternion.Euler(0, turn, 0);
            Spill(m, V(x, y, z), q * V(wide * 0.5f, 0, 0), q * V(0, 0, len * 0.5f), Vector3.up, i);
        }

        /// <summary>Everything flat and greasy, two meshes for the whole place.</summary>
        public static void Grime(Transform under)
        {
            SetMesh grease = new SetMesh(), dry = new SetMesh();
            // the open floor: ways worn from the tables to the grill and to the rail, spots between them
            for (int i = 0; i < 46; i++)
            {
                float x = (H(i, 21) - 0.5f) * 29f, z = (H(i, 22) - 0.5f) * 19f, w = 0.7f + 2.1f * H(i, 23) * H(i, 24);
                if (Mathf.Abs(x) < 3.2f && Mathf.Abs(z) < 2.2f)
                    x += x < 0f ? -3.2f : 3.2f;
                bool chequer = Mathf.Abs(Mathf.Abs(x) - 10.6f) < 3.75f && Mathf.Abs(z - 1.5f) < 6.5f;
                OnFloor(i % 3 == 0 ? grease : dry, x, (chequer ? 0.036f : 0.008f) + i * 0.00005f, z, w, w * (0.7f + 0.8f * H(i, 25)), H(i, 26) * 360f, i);
            }
            foreach (float s in Two)
                for (int i = 0; i < 7; i++)
                {
                    OnFloor(dry, s * (3.6f + i * 0.5f), 0.0105f + i * 0.0001f, -0.2f + 0.5f * (H(i, 31) - 0.5f), 1.8f, 1.5f, i * 70f, i);
                    OnFloor(dry, s * (7.4f + H(i, 34) * 6f), 0.0385f + i * 0.0001f, -1.7f + 0.5f * H(i, 35), 1.3f, 1.0f, i * 50f, i + 1);   // (before the table)
                    if (i < 4)
                        OnFloor(grease, s * (float)R.BeltX + (H(i, 36) - 0.5f) * 1.4f, 0.039f + i * 0.0001f, 2.4f - i * 0.35f, 1.2f, 0.9f, i * 80f, i);   // (under the belt's end)
                    if (i < 4)
                        OnFloor(grease, s * (13.4f + 0.3f * H(i, 37)), 0.0395f + i * 0.0001f, -4.4f - i * 0.4f, 0.9f, 1.1f, i * 65f, i + 2);
                }
            for (int i = 0; i < 16; i++)   // (the mat round the grill)
            {
                float a = i * Mathf.PI / 8f;
                OnFloor(grease, Mathf.Clamp(Mathf.Cos(a) * 2.9f, -2.3f, 2.3f), 0.0475f + i * 0.0001f, Mathf.Clamp(Mathf.Sin(a) * 1.9f, -1.35f, 1.35f), 1.2f, 1.0f, i * 47f, i);
            }
            foreach (float f in Two)   // (the grill's fronts: burnt under the grate, fat below)
            {
                for (int i = 0; i < 7; i++)
                {
                    float x = -1.38f + i * 0.46f;
                    Spill(dry, V(x, 0.8, f * 0.8245f), V(0.36, 0, 0), V(0, 0.16, 0), V(0, 0, f), i);
                    if (i % 2 == 0)
                        Spill(grease, V(x + 0.15f, 0.42, f * 0.8255f), V(0.2, 0, 0), V(0, 0.34, 0), V(0, 0, f), i + 1);
                }
                for (int i = 0; i < 3; i++)
                    Spill(dry, V(f * 1.606f, 0.55, -0.5 + i * 0.5), V(0, 0, 0.36), V(0, 0.36, 0), V(f, 0, 0), i + 1);
            }
            for (int t = 0; t < 2; t++)
            {
                float s = (float)R.Side(t), bx = s * (float)R.BeltX, tx = s * (float)R.TableX;
                for (int i = 0; i < 4; i++)
                {
                    Spill(dry, V(tx - 1.1f + i * 0.72f, 0.4, -1.1025), V(0.4, 0, 0), V(0, 0.3, 0), Vector3.back, i + t);
                    Spill(dry, V(tx - 1.1f + i * 0.72f, 0.4, 0.1025), V(0.4, 0, 0), V(0, 0.3, 0), Vector3.forward, i + t + 1);
                    OnFloor(dry, tx - 1.0f + i * 0.66f, 0.9035f + i * 0.0002f, -0.5f + (H(i, 40 + t) - 0.5f) * 0.5f, 0.55f, 0.5f, i * 60f, i);
                }
                for (int i = 0; i < 3; i++)
                {
                    Spill(dry, V(bx - 0.7f + i * 0.7f, 0.4 + 0.5 * (i % 2), 8.982), V(0.5, 0, 0), V(0, 0.55, 0), Vector3.back, i + t);
                    Spill(grease, V(bx - 0.35f + i * 0.35f, 0.62, 8.979), V(0.2, 0, 0), V(0, 0.34, 0), Vector3.back, i);
                    Spill(dry, V(s * (13.888f), 0.45, -4.4 - i * 0.6), V(0, 0, 0.42), V(0, 0.34, 0), V(-s, 0, 0), i + t);
                }
            }
            grease.Done(under, "grease", Dirt("grease", new Color(0.11f, 0.06f, 0.02f, 0.6f), 0.82f), false);
            dry.Done(under, "dirt", Dirt("dirt", new Color(0.17f, 0.105f, 0.05f, 0.42f), 0.2f), false);
        }

        /// <summary>The hood over the grill's back edge, as high as nobody has to look under it to see the meat; and what stands about outside the walls.</summary>
        public static void Neglect(Transform under)
        {
            var m = new SetMesh();
            var lit = new SetMesh();
            var tin = new Color(0.25f, 0.24f, 0.235f);
            // the hood: a wide tin mouth narrowing to the flue, one corner pushed in
            Vector3 C(int i, float y, float hx, float hz)
            {
                var p = V((i == 0 || i == 3 ? -1f : 1f) * hx, y, (i < 2 ? -1f : 1f) * hz);
                if (i == 0 && y < 2.5f)
                    p += V(0.12, 0.07, 0.1);
                return V(1.3, 0, 1.05) + p;
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                var o = i == 0 ? Vector3.back : i == 1 ? Vector3.right : i == 2 ? Vector3.forward : Vector3.left;
                m.Quad(C(i, 2.3f, 0.52f, 0.36f), C(j, 2.3f, 0.52f, 0.36f), C(j, 2.4f, 0.52f, 0.36f), C(i, 2.4f, 0.52f, 0.36f), o, tin * 1.25f);
                var mid = (C(i, 2.4f, 0.52f, 0.36f) + C(j, 2.4f, 0.52f, 0.36f) + C(i, 2.66f, 0.17f, 0.17f) + C(j, 2.66f, 0.17f, 0.17f)) * 0.25f - o * (i == 0 ? 0.1f : 0.02f);   // (dented where the big pan hit it)
                m.Quad(C(i, 2.4f, 0.52f, 0.36f), C(j, 2.4f, 0.52f, 0.36f), mid, mid, o + Vector3.up * 0.5f, tin);
                m.Quad(C(j, 2.4f, 0.52f, 0.36f), C(j, 2.66f, 0.17f, 0.17f), mid, mid, o + Vector3.up * 0.5f, tin * 0.85f);
                m.Quad(C(j, 2.66f, 0.17f, 0.17f), C(i, 2.66f, 0.17f, 0.17f), mid, mid, o + Vector3.up * 0.5f, tin * 1.1f);
                m.Quad(C(i, 2.66f, 0.17f, 0.17f), C(i, 2.4f, 0.52f, 0.36f), mid, mid, o + Vector3.up * 0.5f, tin * 0.9f);
            }
            m.Quad(C(0, 2.32f, 0.5f, 0.34f), C(1, 2.32f, 0.5f, 0.34f), C(2, 2.32f, 0.5f, 0.34f), C(3, 2.32f, 0.5f, 0.34f), Vector3.down, Black);
            lit.Box(V(1.3, 2.3, 1.05), V(0.6, 0.03, 0.08), Lamp, 0f);
            m.Box(V(1.3, 2.7, 1.05), V(0.44, 0.05, 0.44), tin * 1.2f, 0.015f, Quaternion.Euler(5f, 0, -7f));
                        // crates of bottles and of potatoes, stacked where they were delivered
            foreach (var (x, z, n, yaw) in new[] { (-13.4f, 12.6f, 3, 8f), (-12.3f, 12.8f, 2, -12f), (13.4f, 12.6f, 2, 5f), (12.3f, 12.9f, 2, -6f), (-16.6f, 11.0f, 2, 70f) })
                for (int k = 0; k < n; k++)
                {
                    m.M = Matrix4x4.TRS(V(x + 0.06f * H(k, 50), k * 0.42f, z), Quaternion.Euler(0, yaw + 10f * (H(k, (int)x + 60) - 0.5f), 0), Vector3.one);
                    var wood = new Color(0.36f, 0.23f, 0.12f) * (0.8f + 0.4f * H(k, (int)x + 61));
                    m.Box(V(0, 0.03, 0), V(0.8, 0.04, 0.54), wood * 0.6f, 0f);
                    foreach (float e in Two)
                    {
                        for (int q = 0; q < 3; q++)
                            m.Box(V(0, 0.08 + q * 0.135, e * 0.27), V(0.84, 0.105, 0.022), wood * (0.85f + 0.1f * q), 0.006f);
                        m.Box(V(e * 0.41, 0.21, 0), V(0.022, 0.38, 0.54), wood * 0.8f, 0.006f);
                    }
                    if (k == n - 1)
                        for (int b = 0; b < 10; b++)
                        {
                            var g = b % 3 == 0 ? new Color(0.34f, 0.17f, 0.05f) : new Color(0.1f, 0.24f, 0.11f);
                            m.Turn(V(-0.32 + b % 5 * 0.16, 0.06, b < 5 ? -0.12 : 0.12), new[] { (0.05f, 0f, g), (0.05f, 0.26f, g), (0.02f, 0.36f, g), (0.02f, 0.47f, g), (0f, 0.47f, g) }, 8);
                        }
                }
            // the mop, in its bucket on wheels, against the wall
            m.M = Matrix4x4.TRS(V(-6.5, 0, 11.3), Quaternion.Euler(0, 25f, 0), Vector3.one);
            var pail = new Color(0.62f, 0.45f, 0.07f);
            m.Box(V(0, 0.3, 0), V(0.62, 0.42, 0.42), pail, 0.05f);
            m.Box(V(0, 0.512, 0), V(0.54, 0.01, 0.34), new Color(0.13f, 0.12f, 0.09f), 0f);
            m.Box(V(0.2, 0.6, 0), V(0.22, 0.2, 0.4), Steel, 0.02f);
            foreach (float a in Two)
                foreach (float b in Two)
                    m.Box(V(a * 0.24, 0.05, b * 0.16), V(0.1, 0.1, 0.05), Black, 0.02f);
            m.Bar(V(-0.1, 0.4, 0), V(-0.35, 1.95, 0.25), 0.035f, new Color(0.5f, 0.36f, 0.2f), 0.008f);
            for (int i = 0; i < 9; i++)
                m.Bar(V(-0.1 + 0.02 * i - 0.08, 0.62, 0.02), V(-0.24 + 0.035 * i, 0.44, -0.1 + 0.2 * H(i, 70)), 0.035f, new Color(0.38f, 0.35f, 0.29f));
            m.M = Matrix4x4.identity;
            Finish(under, m, lit, "neglect");
            // warm light where the work is: over the grill, over each table, over each hatch
            void Warm(Vector3 at, float range, float power)
            {
                var g = new GameObject("warm light");
                g.transform.SetParent(under, false);
                g.transform.localPosition = at;
                var l = g.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.83f, 0.62f);
                l.range = range;
                l.intensity = power;
                l.shadows = LightShadows.None;
            }
            Warm(V(0, 3.2, -0.2), 6.5f, 5.5f);
            foreach (float s in Two)
            {
                Warm(V(s * (float)R.TableX, 3.4, -0.8), 6f, 2.8f);
                Warm(V(s * 12.7f, 2.9, -5), 5f, 2.2f);
            }
        }
    }
}
