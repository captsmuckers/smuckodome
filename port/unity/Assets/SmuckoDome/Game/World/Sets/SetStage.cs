using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.Rendering;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>A game's level while its set is put over it: the boxes it drew (<see cref="Boxes"/>, found by name or colour) and the tools to
    /// change how they look. Nothing here touches a collider or moves one of the game's objects. Positions are Unity metres in the game's
    /// own space; <see cref="G"/> takes a Godot one.</summary>
    public sealed partial class SetStage
    {
        public readonly string Id;
        public readonly Transform Mode, Root;
        /// <summary>The set's own random numbers: the same picture every time, on every screen.</summary>
        public readonly System.Random Rng;
        /// <summary>Everything small and coloured, one mesh, one draw call; the lamps' glass; soft light in the air.</summary>
        public SetMesh Solid = new SetMesh(), Glow = new SetMesh(), Air = new SetMesh();

        public sealed class Box
        {
            public GameObject Go = null!;
            public MeshRenderer R = null!;
            public string Name = "";
            public Color Color;
            public Vector3 Size;
            /// <summary>The box's middle and turn in the game's space.</summary>
            public Vector3 At;
            public Quaternion Rot;
            public bool Is(Color c) => Mathf.Abs(c.r - Color.r) + Mathf.Abs(c.g - Color.g) + Mathf.Abs(c.b - Color.b) < 0.02f;
            public Vector3 Foot => At - Rot * new Vector3(0, Size.y * 0.5f, 0);
        }
        public readonly List<Box> Boxes = new List<Box>();

        public static Vector3 G(float x, float y, float z) => new Vector3(x, y, -z);

        /// <param name="later">Only what no set has dressed yet (a game that builds more when it knows its players).</param>
        public SetStage(string id, Transform mode, bool later = false)
        {
            Id = id;
            Mode = mode;
            uint seed = 2166136261;
            foreach (char ch in id)
                seed = (seed ^ ch) * 16777619;
            Rng = new System.Random((int)(seed & 0x7fffffff));
            foreach (var r in mode.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.sharedMaterial == null || !r.enabled || !r.sharedMaterial.HasProperty("_BaseColor") || later && r.sharedMaterial.name != "shared" || !later && r.GetComponentInParent<SetDone>(true) != null)
                    continue;
                var size = Dress.SizeOf(r.gameObject);
                if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Cylinder", StringComparison.Ordinal))
                    size.y *= 2f;   // (Unity's cylinder is 2 m high at scale 1)
                Boxes.Add(new Box
                {
                    Go = r.gameObject, R = r, Name = r.name, Color = r.sharedMaterial.GetColor("_BaseColor"), Size = size,
                    At = mode.InverseTransformPoint(r.transform.position), Rot = Quaternion.Inverse(mode.rotation) * r.transform.rotation,
                });
            }
            Root = new GameObject("set").transform;
            Root.SetParent(mode, false);
        }

        public float Rand(float a, float b) => a + (b - a) * (float)Rng.NextDouble();

        public IEnumerable<Box> Of(Color c)
        {
            foreach (var b in Boxes)
                if (b.Is(c))
                    yield return b;
        }
        public IEnumerable<Box> Of(Rgba c) => Of(c.ToUnity());
        public IEnumerable<Box> Named(string name)
        {
            foreach (var b in Boxes)
                if (b.Name == name)
                    yield return b;
        }

        /// <summary>The box isn't drawn any more (its collider stays).</summary>
        public static void Hide(Box b) => b.R.enabled = false;

        /// <summary>A pack surface on the box, laid in metres; without the pack, the colour alone.</summary>
        public static void Skin(Box b, string surface, float tile, Color tint)
        {
            if (!Dress.Skin(b.Go, surface, tile, tint))
                Paint(b, tint);
        }
        public static void Paint(Box b, Color c) => b.R.sharedMaterial = Mats.Shared(c);

        /// <summary>Corrugated sheet in place of the box (its long side along x or z, upright or on a slope).</summary>
        public void Sheets(Box b, IReadOnlyList<Color> cols)
        {
            Hide(b);
            bool alongX = b.Size.x >= b.Size.z;
            Solid.M = Matrix4x4.TRS(b.Foot, b.Rot * Quaternion.Euler(0, alongX ? 0f : 90f, 0), Vector3.one);
            Solid.Corrugated(Vector3.zero, alongX ? b.Size.x : b.Size.z, b.Size.y, alongX ? b.Size.z : b.Size.x, cols, Rng);
        }

        /// <summary>A wide floor of a pack surface, its top at y, seen only.</summary>
        public void Floor(string surface, float tile, Color tint, float y, float half)
        {
            var g = World.Build.Box(Root, new Vec3(half * 2f, 0.1f, half * 2f), new Vec3(0, y - 0.05f, 0), new Rgba(tint.r, tint.g, tint.b), default, false);
            if (Dress.Skin(g, surface, tile, tint))
                return;
        }

        // ---------------------------------------------------------------- stains, puddles, painted lines: flat things on the ground

        sealed class Flat { public Material Mat = null!; public SetMesh Mesh = new SetMesh(); }
        readonly Dictionary<string, Flat> _flats = new Dictionary<string, Flat>();
        static Texture2D? _blot, _worn;

        static float Noise(float x, float y, int seed)
        {
            float v = 0f, a = 0.5f;
            for (int o = 0; o < 4; o++, a *= 0.5f, x *= 2.03f, y *= 2.03f)
                v += a * Mathf.PerlinNoise(x + seed * 17.3f + 40f, y + seed * 9.1f + 40f);
            return v;
        }

        /// <summary>Four ragged blots, two by two: white, their alpha gone at the rim.</summary>
        static Texture2D Blot()
        {
            if (_blot != null)
                return _blot;
            const int n = 512, c = n / 2;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int cell = x / c + y / c * 2;
                    float u = (x % c + 0.5f) / c * 2f - 1f, v = (y % c + 0.5f) / c * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v) + (Noise(u * (1.3f + cell * 0.35f), v * (1.3f + cell * 0.35f), 1 + cell * 3) - 0.47f) * 1.1f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.68f - d) / 0.2f)) * Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) * 10f)));
                }
            return _blot = Tex(px, n, TextureWrapMode.Clamp, "set blot");
        }

        /// <summary>Old road paint: white with bits rubbed off (alpha).</summary>
        static Texture2D Worn()
        {
            if (_worn != null)
                return _worn;
            const int n = 256;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // (tiles: two noises faded over each other across the seam)
                    float u = (float)x / n, v = (float)y / n;
                    float N(float a, float b) => Noise(a * 9f, b * 9f, 2);
                    float k = Mathf.Lerp(Mathf.Lerp(N(u, v), N(u - 1f, v), u), Mathf.Lerp(N(u, v - 1f), N(u - 1f, v - 1f), u), v);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(0.95f - Mathf.Clamp01((k - 0.52f) * 9f) * 0.75f)));
                }
            return _worn = Tex(px, n, TextureWrapMode.Repeat, "set worn paint");
        }

        static Texture2D Tex(Color32[] px, int n, TextureWrapMode wrap, string name)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = name, wrapMode = wrap, anisoLevel = 8 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        SetMesh On(string key, Color c, float smooth, bool worn)
        {
            if (!_flats.TryGetValue(key, out var f))
            {
                var m = Mats.Lit(new Color(c.r, c.g, c.b, Mathf.Min(c.a, 0.99f)), "set " + key);
                m.SetTexture("_BaseMap", worn ? Worn() : Blot());
                m.SetFloat("_Smoothness", smooth);
                m.renderQueue += _flats.Count;
                _flats[key] = f = new Flat { Mat = m };
            }
            return f.Mesh;
        }

        /// <summary>A flat thing of a plain colour and shine, its shape left to the caller (a pool of oil).</summary>
        public SetMesh Disc(string key, Color c, float smooth)
        {
            if (!_flats.TryGetValue(key, out var f))
            {
                var m = Mats.Lit(c, "set " + key);
                m.SetFloat("_Smoothness", smooth);
                _flats[key] = f = new Flat { Mat = m };
            }
            return f.Mesh;
        }

        /// <summary>A blot on the ground at `at` (its height is where it lies), turned with rot (the slope): oil, mud, a dark patch.</summary>
        public void Stain(string key, Color c, Vector3 at, float wide, float smooth = 0.15f, Quaternion? rot = null)
        {
            var m = On(key, c, smooth, false);
            var o = new Vector2(Rng.Next(2) * 0.5f + 0.005f, Rng.Next(2) * 0.5f + 0.005f);
            m.M = Matrix4x4.TRS(at, (rot ?? Quaternion.identity) * Quaternion.Euler(0, Rand(0, 360), 0), new Vector3(wide * Rand(0.7f, 1.2f), 1, wide));
            m.Quad(new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f), Vector3.up, Color.white, o, o + Vector2.one * 0.49f);
        }

        /// <summary>Standing water: nearly black, a mirror for the lamps.</summary>
        public void Puddle(Vector3 at, float wide, Quaternion? rot = null) => Stain("puddle", new Color(0.03f, 0.035f, 0.045f, 0.72f), at, wide, 0.97f, rot);

        /// <summary>A worn painted line from a to b.</summary>
        public void Line(string key, Color c, Vector3 a, Vector3 b, float wide, Quaternion? rot = null)
        {
            var m = On(key, c, 0.25f, true);
            var up = (rot ?? Quaternion.identity) * Vector3.up;
            float len = Vector3.Distance(a, b);
            m.M = Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation((b - a).normalized, up), Vector3.one);
            var o = new Vector2(Rand(0, 1), Rand(0, 1));
            m.Quad(new Vector3(-wide * 0.5f, 0, -len * 0.5f), new Vector3(wide * 0.5f, 0, -len * 0.5f), new Vector3(wide * 0.5f, 0, len * 0.5f), new Vector3(-wide * 0.5f, 0, len * 0.5f), Vector3.up, Color.white, o, o + new Vector2(wide / 1.5f, len / 1.5f));
        }

        // ---------------------------------------------------------------- lamps

        /// <summary>A lamp's glass: a box that shines (the Glow mesh).</summary>
        public void Lamp(Vector3 at, Vector3 size, Color c, Quaternion? rot = null)
        {
            Glow.M = Matrix4x4.identity;
            Glow.Box(at, size, c, 0f, rot);
        }

        /// <summary>A real light, no shadows.</summary>
        public Light Point(Vector3 at, Color c, float range, float power)
        {
            var l = new GameObject("lamp").AddComponent<Light>();
            l.transform.SetParent(Root, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = power;
            l.shadows = LightShadows.None;
            return l;
        }
        public Light Spot(Vector3 at, Vector3 to, Color c, float range, float power, float angle)
        {
            var l = Point(at, c, range, power);
            l.type = LightType.Spot;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.45f;
            l.transform.localRotation = Quaternion.LookRotation(to - at);
            return l;
        }

        /// <summary>A mast with six floodlights on it that look at `to`, a haze of light before them; lit: it throws real light too.</summary>
        public void Flood(Vector3 foot, float high, Vector3 to, Color c, float power = 0f, float range = 45f)
        {
            var steel = new Color(0.15f, 0.15f, 0.16f);
            Solid.M = Matrix4x4.identity;
            const float w = 0.34f;
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad, b = a + 90f * Mathf.Deg2Rad;
                Vector3 P(float an, float y) => foot + new Vector3(Mathf.Cos(an) * w, y, Mathf.Sin(an) * w);
                Solid.Bar(P(a, 0), P(a, high), 0.09f, steel);
                for (float y = 0; y < high - 1.2f; y += 1.4f)
                    Solid.Bar(P(a, y), P(b, y + 1.4f), 0.045f, steel);
            }
            var top = foot + Vector3.up * high;
            var rot = Quaternion.LookRotation(to - top);
            Solid.Box(top, new Vector3(3.3f, 0.12f, 0.12f), steel, 0.02f, rot);
            Solid.Box(top + rot * new Vector3(0, 1.0f, 0), new Vector3(3.3f, 0.12f, 0.12f), steel, 0.02f, rot);
            for (int i = 0; i < 6; i++)
            {
                var p = top + rot * new Vector3((i % 3 - 1) * 1.08f, i / 3 * 1.0f, 0.2f);
                Solid.Box(p, new Vector3(0.92f, 0.8f, 0.3f), steel, 0.05f, rot);
                Lamp(p + rot * new Vector3(0, 0, 0.16f), new Vector3(0.78f, 0.66f, 0.02f), c * 3.2f, rot);
            }
            Cone(top + rot * new Vector3(0, 0.5f, 0.4f), rot * Vector3.forward, 1.3f, 5.5f, 14f, c, 0.05f);
            if (power > 0f)
                Spot(top + rot * new Vector3(0, 0.5f, 0.5f), to, c, range, power, 78f);
        }

        /// <summary>Light in dusty air: a cone, brightest at the lamp.</summary>
        public void Cone(Vector3 at, Vector3 dir, float r0, float r1, float len, Color c, float a)
        {
            Air.M = Matrix4x4.TRS(at, Quaternion.LookRotation(dir), Vector3.one);
            const int n = 20;
            for (int k = 0; k < n; k++)
            {
                float a0 = Mathf.PI * 2f * k / n, a1 = Mathf.PI * 2f * (k + 1) / n;
                Vector3 P(float an, float r, float z) => new Vector3(Mathf.Cos(an) * r, Mathf.Sin(an) * r, z);
                Air.Fade(P(a0, r0, 0), P(a1, r0, 0), P(a1, r1, len), P(a0, r1, len), new Color(c.r, c.g, c.b, a), new Color(c.r, c.g, c.b, 0f));
            }
        }

        // ---------------------------------------------------------------- what's behind it all

        static Texture2D? _town;

        /// <summary>A town at night all round, from `near` to `far` metres off: dark houses with a few lit windows, one mesh.</summary>
        public void Town(float near, float far, int houses, float y, float low, float high, Color wall, float lit = 0.8f, Vector3 middle = default)
        {
            if (_town == null)
            {
                const int n = 128;   // (16 x 16 windows of 8 x 8)
                var px = new Color32[n * n];
                var rng = new System.Random(77);
                for (int wy = 0; wy < 16; wy++)
                    for (int wx = 0; wx < 16; wx++)
                    {
                        bool on = rng.NextDouble() < 0.17;
                        double k = 0.45 + 0.55 * rng.NextDouble(), warm = rng.NextDouble();
                        for (int y0 = 0; y0 < 8; y0++)
                            for (int x0 = 0; x0 < 8; x0++)
                            {
                                bool pane = x0 >= 2 && x0 <= 5 && y0 >= 2 && y0 <= 6;
                                px[(wy * 8 + y0) * n + wx * 8 + x0] = !pane ? new Color32(70, 72, 84, 255) : on
                                    ? new Color32((byte)(255 * k), (byte)((warm < 0.75 ? 178 : 215) * k), (byte)((warm < 0.75 ? 92 : 235) * k), 255) : new Color32(34, 37, 48, 255);
                            }
                    }
                _town = Tex(px, n, TextureWrapMode.Repeat, "set town");
            }
            var m = new SetMesh();
            for (int i = 0; i < houses; i++)
            {
                float a = (i + Rand(-0.35f, 0.35f)) / houses * 360f, d = Mathf.Lerp(near, far, i % 3 / 2f) + Rand(-4, 4);
                float w = Rand(9, 17), h = Rand(low, high) * Mathf.Lerp(0.75f, 1.35f, i % 3 / 2f), dp = 10f;
                m.M = Matrix4x4.TRS(middle + new Vector3(0, y, 0), Quaternion.Euler(0, a, 0), Vector3.one) * Matrix4x4.TRS(new Vector3(0, 0, d), Quaternion.Euler(0, Rand(-12, 12), 0), Vector3.one);
                float f = Mathf.Lerp(1f, 0.6f, i % 3 / 2f);
                var c = new Color(wall.r * f, wall.g * f, wall.b * f, 1f);
                var off = new Vector2(Rng.Next(16) / 16f, Rng.Next(16) / 16f);
                Vector2 Uv(float ww) => off + new Vector2(Mathf.Round(ww / 1.6f) / 16f, Mathf.Round(h / 2.2f) / 16f);
                m.Quad(new Vector3(-w / 2, 0, -dp / 2), new Vector3(w / 2, 0, -dp / 2), new Vector3(w / 2, h, -dp / 2), new Vector3(-w / 2, h, -dp / 2), Vector3.back, c, off, Uv(w));
                foreach (float s in new[] { -1f, 1f })
                    m.Quad(new Vector3(s * w / 2, 0, -dp / 2), new Vector3(s * w / 2, 0, dp / 2), new Vector3(s * w / 2, h, dp / 2), new Vector3(s * w / 2, h, -dp / 2), new Vector3(s, 0, 0), c * 0.8f, off, Uv(dp));
                if (Rng.Next(3) == 0)   // (a water tank or a mast on the roof)
                {
                    var blank = new Vector2(0.004f, 0.004f);
                    m.Quad(new Vector3(-1.2f, h, -2), new Vector3(1.2f, h, -2), new Vector3(1.2f, h + 2.6f, -2), new Vector3(-1.2f, h + 2.6f, -2), Vector3.back, c, blank, blank);
                }
            }
            var mat = Mats.Unlit(new Color(lit, lit, lit), "set town");
            mat.SetTexture("_BaseMap", _town);
            m.Done(Root, "town", TownMat(mat), false);
        }

        /// <summary>(URP's Unlit reads no vertex colours: the particle one does, opaque.)</summary>
        static Material TownMat(Material plain)
        {
            var m = Mats.VertexUnlit(plain.color, "set town");
            m.SetTexture("_BaseMap", plain.GetTexture("_BaseMap"));
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.renderQueue = (int)RenderQueue.Geometry + 50;
            UnityEngine.Object.Destroy(plain);
            return m;
        }

        /// <summary>A model of ours standing in the set, no collider.</summary>
        public GameObject? Model(string name, Vector3 at, float yaw, Vector3 fit, bool stretch = false)
        {
            var g = Models.Place(Root, name, at, Quaternion.Euler(0, yaw, 0), fit, stretch);
            if (g != null)
                foreach (var c in g.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
            return g;
        }

        /// <summary>Everything gathered becomes a handful of meshes.</summary>
        internal void Done()
        {
            Solid.Done(Root, "set solid");
            Glow.Done(Root, "set lamps", LampMat(), false, true);
            Air.Done(Root, "set air", Mats.VertexUnlit(Color.white, "set air"), false);
            foreach (var kv in _flats)
            {
                var g = kv.Value.Mesh.Done(Root, "set " + kv.Key, kv.Value.Mat, false);
                if (g != null)
                    g.GetComponent<MeshRenderer>().receiveShadows = true;
            }
            foreach (var c in Root.GetComponentsInChildren<Collider>(true))   // (never one of ours)
                UnityEngine.Object.DestroyImmediate(c);
        }

        static Material LampMat()
        {
            var m = Mats.VertexUnlit(Color.white, "set lamps");
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.renderQueue = (int)RenderQueue.Geometry + 60;
            return m;
        }
    }
}
