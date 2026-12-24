using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The casino floor's workshop (2026-12-23): one set of materials and one set of parts, so that every machine and table looks as
    /// if the same people built it. Dark walnut, aged brass, lacquer, leather, felt, black glass, warm bulbs.
    /// <list type="bullet">
    /// <item><b>Materials</b>: <see cref="Walnut"/>, <see cref="Brass"/>, <see cref="Leather"/>... (Resources/Casino/Kit, CC0, in git: they
    /// need no pack). Textures are laid in metres, wood grain along a part's longest side.</item>
    /// <item><b>Parts</b>: <see cref="KitBuilder"/>. Everything has rounded edges that catch the light.</item>
    /// <item><b>Reflections</b>: <see cref="Reflections"/>. Brass and lacquer are only as good as what they mirror.</item>
    /// </list>
    /// Looks only: nothing here has a collider, and nothing is made where nothing draws (<see cref="Bld.Draws"/>).
    /// </summary>
    public static class CasinoKit
    {
        // ------------------------------------------------------------------ colours

        public static readonly Rgba BrassCol = new Rgba(0.86f, 0.60f, 0.27f), OldBrassCol = new Rgba(0.52f, 0.34f, 0.15f), SteelCol = new Rgba(0.72f, 0.74f, 0.78f),
            Oxblood = new Rgba(0.50f, 0.055f, 0.07f), BottleGreen = new Rgba(0.04f, 0.30f, 0.17f), Midnight = new Rgba(0.055f, 0.11f, 0.40f), Ink = new Rgba(0.055f, 0.05f, 0.06f),
            Amber = new Rgba(1.0f, 0.62f, 0.22f), Ivory = new Rgba(0.90f, 0.85f, 0.72f), FeltGreen = new Rgba(0.035f, 0.27f, 0.145f), FeltRed = new Rgba(0.36f, 0.035f, 0.055f),
            FeltBlue = new Rgba(0.05f, 0.18f, 0.48f);

        // ------------------------------------------------------------------ materials

        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();

        /// <summary>A kit surface (Resources/Casino/Kit/&lt;name&gt;) in a tint, its texture every `tile` metres. Shared: never change it in place.</summary>
        public static Material Surface(string name, Rgba tint, float tile = 1f, float smooth = 1f)
        {
            string key = name + tint.R.ToString("F3") + "," + tint.G.ToString("F3") + "," + tint.B.ToString("F3") + "/" + tile.ToString("F2") + "/" + smooth.ToString("F2");
            if (_mats.TryGetValue(key, out var m) && m != null)
                return m;
            var src = Resources.Load<Material>("Casino/Kit/" + name);
            m = src != null ? new Material(src) { name = "kit " + name } : Mats.Lit(tint.ToUnity(), "kit " + name);
            m.SetColor("_BaseColor", tint.ToUnity());
            m.SetTextureScale("_BaseMap", Vector2.one / tile);   // (URP lays the normal and metal maps by it too)
            m.SetFloat("_Smoothness", Mathf.Clamp01(m.GetFloat("_Smoothness") * smooth));
            return _mats[key] = m;
        }

        public static Material Walnut => Surface("walnut", new Rgba(2.3f, 2.1f, 1.95f), 0.7f);
        public static Material Mahogany => Surface("mahogany", new Rgba(1.45f, 1.1f, 0.95f), 0.7f);
        /// <summary>Polished brass: edges, rails, trims.</summary>
        public static Material Brass => Surface("brass", BrassCol, 0.5f, 0.88f);
        /// <summary>Brass that nobody polishes: feet, kick plates, screws.</summary>
        public static Material OldBrass => Surface("brass", OldBrassCol, 0.4f, 0.8f);
        public static Material Steel => Surface("steel", SteelCol, 0.4f);
        public static Material Leather(Rgba c) => Surface("leather", c, 0.45f);
        /// <summary>Quilted leather, a diamond about 6 cm wide.</summary>
        public static Material Tufted(Rgba c) => Surface("tufted", c, 0.25f);
        public static Material Felt(Rgba c) => Surface("felt", c, 0.35f);
        public static Material Carpet(Rgba c) => Surface("carpet", c, 0.8f);

        static Material Plain(string key, Func<Material> make) => _mats.TryGetValue(key, out var m) && m != null ? m : _mats[key] = make();

        /// <summary>Piano lacquer: a deep colour under a hard shine.</summary>
        public static Material Lacquer(Rgba c) => Plain("lacquer" + c, () =>
        {
            var m = Mats.Lit(c.ToUnity(), "kit lacquer");
            m.SetFloat("_Smoothness", 0.86f);
            return m;
        });

        /// <summary>A dark screen's glass.</summary>
        public static Material BlackGlass => Plain("blackglass", () =>
        {
            var m = Mats.Lit(new Color(0.012f, 0.014f, 0.018f), "kit black glass");
            m.SetFloat("_Smoothness", 0.95f);
            return m;
        });

        /// <summary>Clear glass in front of something: nearly nothing but its reflections.</summary>
        public static Material Glass => Plain("glass", () =>
        {
            var m = Mats.Lit(new Color(0.75f, 0.85f, 0.9f, 0.07f), "kit glass");
            m.SetFloat("_Smoothness", 0.96f);
            return m;
        });

        /// <summary>Something lit from inside: a lamp's opal, a lit panel. power 1 = bright, below the bloom; 2 and more glows.</summary>
        public static Material Lit(Rgba c, float power = 1.6f) => Plain("lit" + c + power, () => Mats.Glowing(c.ToUnity(), c.ToUnity() * power, "kit lit"));

        /// <summary>The little light under a machine's head: it reaches the game and the desk, not the room.</summary>
        public static void GameLight(Transform parent, Vec3 at, float power = 1.1f, float range = 1.7f) => CasinoRoom.PointLight(parent, at, new Rgba(1f, 0.80f, 0.55f), power, range);

        // ------------------------------------------------------------------ bulbs that run

        static readonly Dictionary<string, Material[]> _bulbs = new Dictionary<string, Material[]>();

        /// <summary>Three materials for a string of bulbs in one colour; <see cref="KitChase"/> runs the light through them, everywhere in step.</summary>
        public static Material[] BulbMats(Rgba c)
        {
            string k = c.ToString();
            if (_bulbs.TryGetValue(k, out var m) && m[0] != null)
                return m;
            m = new Material[3];
            for (int i = 0; i < 3; i++)
                m[i] = Mats.Glowing(c.ToUnity() * 0.55f, c.ToUnity() * 2f, "kit bulb");
            return _bulbs[k] = m;
        }

        // ------------------------------------------------------------------ chips

        /// <summary>The house's chips, biggest first: value, clay colour, edge spots.</summary>
        public static readonly (long V, Rgba Clay, Rgba Spot)[] Chips =
        {
            (500, new Rgba(0.30f, 0.07f, 0.42f), new Rgba(0.95f, 0.78f, 0.35f)), (100, new Rgba(0.045f, 0.045f, 0.055f), new Rgba(0.92f, 0.88f, 0.78f)),
            (25, new Rgba(0.03f, 0.30f, 0.14f), new Rgba(0.92f, 0.88f, 0.78f)), (5, new Rgba(0.58f, 0.03f, 0.05f), new Rgba(0.92f, 0.88f, 0.78f)),
            (1, new Rgba(0.88f, 0.84f, 0.74f), new Rgba(0.10f, 0.22f, 0.50f)),
        };
        static readonly Dictionary<string, Material> _chip = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> _stacks = new Dictionary<string, Mesh>();

        /// <summary>A chip's clay, painted in code: spots round the edge, a ring, an inlay with the house's diamond.</summary>
        /// <param name="owner">Somebody's own chips: the clay is in their colour, the inlay in the value's.</param>
        public static Material ChipMat(long value, Rgba? owner = null)
        {
            string key = value + (owner is Rgba w ? "/" + w.R + "," + w.G + "," + w.B : "");
            if (_chip.TryGetValue(key, out var m) && m != null)
                return m;
            var (_, clay, spot) = Array.Find(Chips, x => x.V == value);
            var core = clay;
            if (owner is Rgba own)
                (clay, spot) = (new Rgba(own.R * 0.8f, own.G * 0.8f, own.B * 0.8f), CasinoKit.Ivory);
            const int N = 128;
            var t = new Texture2D(N * 2, N, TextureFormat.RGBA32, true) { anisoLevel = 8 };
            var px = new Color[N * 2 * N];
            Color cl = clay.ToUnity(), sp = spot.ToUnity(), inlay = Color.Lerp(sp, Color.white, 0.25f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N * 2; x++)
                {
                    Color c;
                    if (x < N)   // the face
                    {
                        float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f, r = Mathf.Sqrt(u * u + v * v), a = Mathf.Repeat(Mathf.Atan2(v, u) / (Mathf.PI * 2f) * 8f, 1f);
                        c = cl;
                        if (r > 0.72f && a > 0.32f && a < 0.68f) c = sp;
                        if (r > 0.60f && r < 0.65f) c = inlay * 0.9f;
                        if (r < 0.52f) c = Color.Lerp(cl, inlay, 0.82f);
                        if (Mathf.Abs(u) * 1.25f + Mathf.Abs(v) < 0.36f) c = core.ToUnity();
                        if (owner == null && Mathf.Abs(u) * 1.25f + Mathf.Abs(v) < 0.22f) c = inlay;
                    }
                    else   // the edge, unrolled once round
                    {
                        float a = Mathf.Repeat((x - N + 0.5f) / N * 8f, 1f);
                        c = a > 0.32f && a < 0.68f ? sp : cl;
                        if (y < 14 || y > N - 14) c *= 0.55f;   // (the shadow between two chips)
                    }
                    c.a = 1f;
                    px[y * N * 2 + x] = c;
                }
            t.SetPixels(px);
            t.Apply(true);
            m = Mats.Lit(Color.white, "kit chip " + value);
            m.mainTexture = t;
            m.SetFloat("_Smoothness", 0.48f);
            return _chip[key] = m;
        }

        /// <summary>A stack of n chips (r, each h high) as one mesh, not quite square on each other.</summary>
        static Mesh StackMesh(int n, float r, float h)
        {
            string key = n + "/" + r + "/" + h;
            if (_stacks.TryGetValue(key, out var m) && m != null)
                return m;
            const int S = 24;
            var v = new List<Vector3>();
            var nn = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int k = 0; k < n; k++)
            {
                float y0 = k * h, y1 = y0 + h, turn = k * 2.4f;
                var o = new Vector3(Mathf.Sin(k * 2.4f), 0, Mathf.Cos(k * 3.1f)) * (r * 0.035f);
                int b = v.Count;
                for (int s = 0; s <= S; s++)
                {
                    float a = s * Mathf.PI * 2f / S;
                    var d = new Vector3(Mathf.Cos(a + turn), 0, Mathf.Sin(a + turn));
                    foreach (int e in new[] { 0, 1 })
                    {
                        v.Add(o + d * r + Vector3.up * (e == 0 ? y0 : y1));
                        nn.Add(d);
                        uv.Add(new Vector2(0.5f + 0.5f * s / S, e));
                    }
                }
                for (int s = 0; s < S; s++)
                    t.AddRange(new[] { b + s * 2, b + s * 2 + 1, b + s * 2 + 3, b + s * 2, b + s * 2 + 3, b + s * 2 + 2 });
                int c = v.Count;   // (its face: also inside a stack, where the next one leaves a sliver)
                v.Add(o + Vector3.up * y1);
                nn.Add(Vector3.up);
                uv.Add(new Vector2(0.25f, 0.5f));
                for (int s = 0; s <= S; s++)
                {
                    float a = s * Mathf.PI * 2f / S;
                    v.Add(o + new Vector3(Mathf.Cos(a + turn), 0, Mathf.Sin(a + turn)) * r + Vector3.up * y1);
                    nn.Add(Vector3.up);
                    uv.Add(new Vector2(0.25f + 0.245f * Mathf.Cos(a), 0.5f + 0.49f * Mathf.Sin(a)));
                }
                for (int s = 0; s < S; s++)
                    t.AddRange(new[] { c, c + s + 2, c + s + 1 });
            }
            m = new Mesh { name = "chips" };
            m.SetVertices(v);
            m.SetNormals(nn);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return _stacks[key] = m;
        }

        /// <summary>An amount as chips under parent (its floor at the parent's), replacing what was there: one object a colour, up to `high` in a
        /// stack, three stacks a row. r: a chip's radius.</summary>
        public static void Pile(Transform parent, long amount, float r = 0.027f, int high = 14, Rgba? owner = null)
        {
            for (int k = parent.childCount - 1; k >= 0; k--)
                UnityEngine.Object.Destroy(parent.GetChild(k).gameObject);
            if (amount <= 0 || !Bld.Draws)
                return;
            float h = r * 0.19f;
            int col = 0;
            foreach (var (v, _, _) in Chips)
            {
                int n = (int)Math.Min(amount / v, high);
                if (n <= 0)
                    continue;
                amount -= n * v;
                var g = new GameObject("chips " + v);
                g.transform.SetParent(parent, false);
                g.transform.localPosition = new Vector3((col % 3 - 1) * r * 2.12f, 0, -(col / 3) * r * 2.12f);
                g.transform.localRotation = Quaternion.Euler(0, v % 97 * 11f, 0);
                g.AddComponent<MeshFilter>().sharedMesh = StackMesh(n, r, h);
                g.AddComponent<MeshRenderer>().sharedMaterial = ChipMat(v, owner);
                col++;
            }
        }

        // ------------------------------------------------------------------ cards

        /// <summary>A playing card lying face up: c as the game numbers them (0..51; suit = c / 13), `h` tall, its middle at the holder, its top
        /// towards the holder's Unity +z. The pack's printed card, or without it the game's own face.</summary>
        public static GameObject? Card(Transform parent, int c, float h = 0.31f)
        {
            if (!Bld.Draws)
                return null;
            var p = Print(parent, c, h);
            if (p != null)
                return p;
            var g = new GameObject("card " + c);
            g.transform.SetParent(parent, false);
            var q = Mats.Prim(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(g.transform, false);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(h * 0.71f, h, 1f);
            q.GetComponent<Renderer>().sharedMaterial = SmuckoDome.App.Lobby.Card.FaceMaterial(c);
            return g;
        }

        /// <summary>The pack's printed card alone (null without the pack). Its back is on its underside.</summary>
        public static GameObject? Print(Transform parent, int c, float h)
        {
            if (Models.Load("casino/card_" + c) == null)
                return null;
            var g = new GameObject("card " + c);
            g.transform.SetParent(parent, false);
            var m = Models.Place(g.transform, "casino/card_" + c, Vector3.zero, Quaternion.identity, new Vector3(0, h, 0), false)!;
            m.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);   // (its face is its +z)
            m.transform.localPosition = new Vector3(0, 0.001f, -h * 0.5f);
            return g;
        }

        // ------------------------------------------------------------------ what shiny things mirror

        static Cubemap? _cube;

        /// <summary>The casino's reflections: a dark warm room with round lamps overhead and a little neon at the walls, drawn once in code.
        /// Without it brass and lacquer mirror the yard's blue sky, which is why the floor looked violet. Boxes: the floor and the two side
        /// rooms (not THE LOUNGE, which has its own). Called once by whoever builds the room.</summary>
        public static void Reflections(Transform root, Vec3 centre, Vec3 size, float intensity = 1f)
        {
            if (!Bld.Draws)
                return;
            var g = new GameObject("reflections");
            g.transform.SetParent(root, false);
            g.transform.localPosition = centre.ToUnity();
            var p = g.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Custom;
            p.customBakedTexture = _cube != null ? _cube : _cube = Room();
            p.size = size.ToUnitySize();
            p.intensity = intensity;
            p.importance = 5;
            p.boxProjection = false;
        }

        static Cubemap Room()
        {
            const int N = 128;
            var cube = new Cubemap(N, TextureFormat.RGBAHalf, true) { name = "casino reflections" };
            var rng = new System.Random(5);
            var lamps = new List<(Vector3 D, float R, Color C)>();
            for (int i = 0; i < 9; i++)   // lamps overhead, in a loose grid
            {
                float x = (i % 3 - 1) * 1.05f + (float)rng.NextDouble() * 0.25f, z = (i / 3 - 1) * 1.05f + (float)rng.NextDouble() * 0.25f;
                lamps.Add((new Vector3(x, 1.0f, z).normalized, 0.13f, new Color(1f, 0.74f, 0.46f) * 2.6f));
            }
            var neon = new[] { new Color(1f, 0.2f, 0.42f), new Color(0.2f, 0.65f, 1f), new Color(1f, 0.55f, 0.15f), new Color(0.9f, 0.25f, 0.8f) };
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f + 0.3f;
                lamps.Add((new Vector3(Mathf.Cos(a), 0.28f + 0.1f * (i % 3), Mathf.Sin(a)).normalized, 0.10f, neon[i % 4] * 1.6f));
            }
            for (int f = 0; f < 6; f++)
            {
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N * 2f - 1f, v = 1f - (y + 0.5f) / N * 2f;
                        var d = (f switch
                        {
                            0 => new Vector3(1, v, -u), 1 => new Vector3(-1, v, u), 2 => new Vector3(u, 1, -v),
                            3 => new Vector3(u, -1, v), 4 => new Vector3(u, v, 1), _ => new Vector3(-u, v, -1),
                        }).normalized;
                        // the room: a red carpet below, panelled walls with a lighter band of paper, a dark ceiling
                        var c = d.y < 0
                            ? Color.Lerp(new Color(0.10f, 0.045f, 0.035f), new Color(0.13f, 0.03f, 0.035f), -d.y)
                            : Color.Lerp(new Color(0.20f, 0.12f, 0.07f), new Color(0.045f, 0.03f, 0.03f), Mathf.SmoothStep(0f, 1f, d.y * 1.6f));
                        c += new Color(0.42f, 0.24f, 0.10f) * Mathf.Exp(-Mathf.Pow((d.y - 0.10f) / 0.10f, 2f));   // (the walls' warm band at eye height)
                        foreach (var (ld, r, lc) in lamps)
                        {
                            float a = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, ld), -1f, 1f));
                            c += lc * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(r * 0.6f, r, a)) + lc * 0.10f * Mathf.Exp(-a * a / (r * r * 7f));
                        }
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(true);
            return cube;
        }
    }

    /// <summary>
    /// Puts a machine together from kit parts: every call adds to one mesh per material, <see cref="Done"/> makes the objects (so a whole
    /// cabinet is a handful of draws). Positions and turns are Godot's (as Build.Box: metres, degrees, y up), local to the builder.
    /// Parts that move get a builder of their own.
    /// </summary>
    public sealed class KitBuilder
    {
        sealed class Bucket
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
        }

        /// <summary>The finished thing's root (null where nothing draws: every call is then a no-op).</summary>
        public readonly GameObject? Go;
        readonly Dictionary<Material, Bucket> _b = new Dictionary<Material, Bucket>();
        readonly List<Material> _order = new List<Material>();
        Matrix4x4 _at = Matrix4x4.identity;
        bool On => Go != null;

        public KitBuilder(Transform parent, Vec3 pos = default, Vec3 rotDeg = default, string name = "kit")
        {
            if (!Bld.Draws)
                return;
            Go = new GameObject(name);
            Go.transform.SetParent(parent, false);
            Go.transform.localPosition = pos.ToUnity();
            Go.transform.localRotation = Bld.EulerDeg(rotDeg);
        }

        /// <summary>What follows is placed from here (default: the builder's own origin again).</summary>
        public KitBuilder At(Vec3 pos = default, Vec3 rotDeg = default)
        {
            _at = Matrix4x4.TRS(pos.ToUnity(), Bld.EulerDeg(rotDeg), Vector3.one);
            return this;
        }

        /// <summary>What follows lies on a face: x along right, y along the normal, z towards the reader (down the text). For desks.</summary>
        public KitBuilder On_(Vec3 centre, Vec3 normal, Vec3 toReader)
        {
            var f = Quaternion.LookRotation(-toReader.ToUnity(), normal.ToUnity());   // (Unity z = away from the reader = Godot -z)
            _at = Matrix4x4.TRS(centre.ToUnity(), f, Vector3.one);
            return this;
        }

        Bucket Of(Material m)
        {
            if (!_b.TryGetValue(m, out var b))
            {
                _b[m] = b = new Bucket();
                _order.Add(m);
            }
            return b;
        }

        static int Put(Bucket b, Matrix4x4 x, Vector3 p, Vector3 n, Vector2 uv)
        {
            b.V.Add(x.MultiplyPoint3x4(p));
            b.N.Add(x.MultiplyVector(n).normalized);
            b.U.Add(uv);
            return b.V.Count - 1;
        }

        /// <summary>A triangle, wound so that it faces the way its corners' normals do.</summary>
        static void Tri(Bucket b, int i, int j, int k)
        {
            var c = Vector3.Cross(b.V[j] - b.V[i], b.V[k] - b.V[i]);
            if (Vector3.Dot(c, b.N[i] + b.N[j] + b.N[k]) < 0f)
                (j, k) = (k, j);
            b.T.Add(i); b.T.Add(j); b.T.Add(k);
        }

        // ------------------------------------------------------------------ parts

        /// <summary>A box with rounded edges (`round` metres; at most half the thinnest side). Wood grain runs along each face's longer side.</summary>
        public KitBuilder Box(Material mat, Vec3 size, Vec3 pos, float round = 0.012f, Vec3 rotDeg = default)
        {
            if (!On)
                return this;
            var b = Of(mat);
            var x = _at * Matrix4x4.TRS(pos.ToUnity(), Bld.EulerDeg(rotDeg), Vector3.one);
            var h = new Vector3(Mathf.Abs(size.X), Mathf.Abs(size.Y), Mathf.Abs(size.Z)) * 0.5f;
            float r = Mathf.Min(round, Mathf.Min(h.x, Mathf.Min(h.y, h.z)));
            var hi = h - Vector3.one * r;
            int seg = r < 0.006f ? 1 : r < 0.03f ? 2 : 4;
            var off = new Vector2((b.V.Count % 97) * 0.0713f, (b.V.Count % 53) * 0.131f);   // (two boards never have the same grain)
            for (int ax = 0; ax < 3; ax++)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                    if (h[a2] > h[a1])
                        (a1, a2) = (a2, a1);   // (u along the longer side)
                    List<float> Line(int a)
                    {
                        var l = new List<float>();
                        for (int k = seg; k >= 0; k--) l.Add(-hi[a] - r * Mathf.Tan(Mathf.PI * 0.25f * k / seg));
                        for (int k = 0; k <= seg; k++) l.Add(hi[a] + r * Mathf.Tan(Mathf.PI * 0.25f * k / seg));
                        return l;
                    }
                    var us = Line(a1);
                    var vs = Line(a2);
                    int start = b.V.Count, w = us.Count;
                    foreach (var v in vs)
                        foreach (var u in us)
                        {
                            var p = Vector3.zero;
                            p[ax] = sg * h[ax]; p[a1] = u; p[a2] = v;
                            var c = new Vector3(Mathf.Clamp(p.x, -hi.x, hi.x), Mathf.Clamp(p.y, -hi.y, hi.y), Mathf.Clamp(p.z, -hi.z, hi.z));
                            var n = p - c;
                            if (r < 1e-5f || n.sqrMagnitude < 1e-12f) { n = Vector3.zero; n[ax] = sg; }
                            n.Normalize();
                            Put(b, x, c + n * r, n, new Vector2(u, v) + off);
                        }
                    for (int j = 0; j + 1 < vs.Count; j++)
                        for (int i = 0; i + 1 < w; i++)
                        {
                            int o = start + j * w + i;
                            Tri(b, o, o + 1, o + w + 1);
                            Tri(b, o, o + w + 1, o + w);
                        }
                }
            return this;
        }

        /// <summary>Something turned on a lathe round y: (radius, height) from the bottom up, the outside to the right of
        /// the way it goes: a flat top runs inwards, (r, y) to (0, y). Corners sharper than 40 degrees stay sharp.</summary>
        public KitBuilder Turn(Material mat, IList<Vector2> prof, Vec3 pos, Vec3 rotDeg = default, int sides = 32)
        {
            if (!On)
                return this;
            var b = Of(mat);
            var x = _at * Matrix4x4.TRS(pos.ToUnity(), Bld.EulerDeg(rotDeg), Vector3.one);
            Vector2 Nrm(int i) { var d = (prof[i + 1] - prof[i]).normalized; return new Vector2(d.y, -d.x); }
            float run = 0f, wide = 0f, all = 0f;
            for (int i = 0; i < prof.Count; i++)
            {
                wide = Mathf.Max(wide, prof[i].x);
                all += i > 0 ? (prof[i] - prof[i - 1]).magnitude : 0f;
            }
            bool tall = all > wide * 2f;   // (a leg's grain runs up it, a drum's round it)
            for (int i = 0; i + 1 < prof.Count; i++)
            {
                float len = (prof[i + 1] - prof[i]).magnitude;
                if (len < 1e-6f)
                    continue;
                var n = Nrm(i);
                var n0 = i > 0 && (prof[i] - prof[i - 1]).sqrMagnitude > 1e-12f && Vector2.Dot(Nrm(i - 1), n) > 0.77f ? (Nrm(i - 1) + n).normalized : n;
                var n1 = i + 2 < prof.Count && (prof[i + 2] - prof[i + 1]).sqrMagnitude > 1e-12f && Vector2.Dot(Nrm(i + 1), n) > 0.77f ? (Nrm(i + 1) + n).normalized : n;
                int start = b.V.Count;
                float rr = Mathf.Max(prof[i].x, prof[i + 1].x);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                    Put(b, x, new Vector3(prof[i].x * c, prof[i].y, prof[i].x * sn), new Vector3(n0.x * c, n0.y, n0.x * sn), tall ? new Vector2(run, a * rr) : new Vector2(a * rr, run));
                    Put(b, x, new Vector3(prof[i + 1].x * c, prof[i + 1].y, prof[i + 1].x * sn), new Vector3(n1.x * c, n1.y, n1.x * sn), tall ? new Vector2(run + len, a * rr) : new Vector2(a * rr, run + len));
                }
                for (int s = 0; s < sides; s++)
                {
                    int o = start + s * 2;
                    Tri(b, o, o + 1, o + 3);
                    Tri(b, o, o + 3, o + 2);
                }
                run += len;
            }
            return this;
        }

        /// <summary>As Turn, round an oval: profile points are (metres out from the oval a by c, height), so a rim is equally wide all round.</summary>
        public KitBuilder Oval(Material mat, IList<Vector2> prof, float a, float c, Vec3 pos, int sides = 72)
        {
            if (!On)
                return this;
            var b = Of(mat);
            var x = _at * Matrix4x4.TRS(pos.ToUnity(), Quaternion.identity, Vector3.one);
            float run = 0f;
            for (int i = 0; i + 1 < prof.Count; i++)
            {
                var d = prof[i + 1] - prof[i];
                float len = d.magnitude;
                if (len < 1e-6f)
                    continue;
                d /= len;
                Vector2 Nr(int k) { var e = (prof[k + 1] - prof[k]).normalized; return new Vector2(e.y, -e.x); }
                var n = Nr(i);
                var n0 = i > 0 && Vector2.Dot(Nr(i - 1), n) > 0.77f ? (Nr(i - 1) + n).normalized : n;
                var n1 = i + 2 < prof.Count && Vector2.Dot(Nr(i + 1), n) > 0.77f ? (Nr(i + 1) + n).normalized : n;
                int start = b.V.Count;
                float round = 0f;
                var last = new Vector2(a, 0);
                for (int s = 0; s <= sides; s++)
                {
                    float t = s * Mathf.PI * 2f / sides, cs = Mathf.Cos(t), sn = Mathf.Sin(t);
                    var at = new Vector2(a * cs, c * sn);
                    var o = new Vector2(cs / a, sn / c).normalized;   // (straight out of the oval there)
                    round += (at - last).magnitude;
                    last = at;
                    var p0 = at + o * prof[i].x;
                    var p1 = at + o * prof[i + 1].x;
                    Put(b, x, new Vector3(p0.x, prof[i].y, p0.y), new Vector3(o.x * n0.x, n0.y, o.y * n0.x), new Vector2(round, run));
                    Put(b, x, new Vector3(p1.x, prof[i + 1].y, p1.y), new Vector3(o.x * n1.x, n1.y, o.y * n1.x), new Vector2(round, run + len));
                }
                for (int s = 0; s < sides; s++)
                {
                    int q = start + s * 2;
                    Tri(b, q, q + 1, q + 3);
                    Tri(b, q, q + 3, q + 2);
                }
                run += len;
            }
            return this;
        }

        /// <summary>A flat oval face (a by c), looking up; its texture laid in metres.</summary>
        public KitBuilder OvalTop(Material mat, float a, float c, Vec3 pos, int sides = 72)
        {
            if (!On)
                return this;
            var b = Of(mat);
            var x = _at * Matrix4x4.TRS(pos.ToUnity(), Quaternion.identity, Vector3.one);
            int m = Put(b, x, Vector3.zero, Vector3.up, Vector2.zero);
            for (int s = 0; s <= sides; s++)
            {
                float t = s * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Cos(t) * a, 0, Mathf.Sin(t) * c);
                Put(b, x, p, Vector3.up, new Vector2(p.x, p.z));
            }
            for (int s = 1; s <= sides; s++)
                Tri(b, m, m + s, m + s + 1);
            return this;
        }

        public static List<Vec3> OvalPath(float a, float c, float y, int n = 72)
        {
            var o = new List<Vec3>();
            for (int i = 0; i < n; i++)
                o.Add(new Vec3(Mathf.Cos(i * Mathf.PI * 2f / n) * a, y, Mathf.Sin(i * Mathf.PI * 2f / n) * c));
            return o;
        }

        /// <summary>Two brass arms that carry a desk out of a table's side: from the apron at `from` (its face, `outw` away from the table) down, out
        /// and up under the desk at `under` (its middle, from below), `apart` metres between them along `right`; a rosette where each leaves the
        /// wood, a block under the desk.</summary>
        public KitBuilder Arms(Vec3 from, Vec3 under, Vec3 outw, Vec3 right, float apart)
        {
            foreach (float s in new[] { -0.5f, 0.5f })
            {
                Vec3 a = from + right * (s * apart), d = under + right * (s * apart);
                float drop = 0.10f, gap = Vec3.Dot(d - a, outw);
                Vec3 b = a + outw * (gap * 0.62f) - new Vec3(0, drop, 0), c = new Vec3(d.X, a.Y - drop * 0.55f, d.Z) + outw * 0.03f;
                var p = new List<Vec3>();
                for (int i = 0; i <= 18; i++)
                {
                    float t = i / 18f, u = 1f - t;
                    p.Add(a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t));
                }
                Bar(CasinoKit.Brass, p, 0.034f, 0.034f, false, 14);
                foreach (var (at, n) in new[] { (a, outw), (d, new Vec3(0, -1, 0)) })
                {
                    var keep = _at;
                    _at = keep * Matrix4x4.TRS(at.ToUnity(), Quaternion.FromToRotation(Vector3.up, n.ToUnity()), Vector3.one);
                    Turn(CasinoKit.Brass, new[] { new Vector2(0.046f, -0.006f), new Vector2(0.046f, 0.006f), new Vector2(0.036f, 0.014f), new Vector2(0.024f, 0.018f), new Vector2(0.016f, 0.030f) }, default, default, 24);
                    _at = keep;
                }
            }
            return this;
        }

        /// <summary>A slim turned leg on a brass foot, from the floor at pos up to h (under a desk that stands by itself).</summary>
        public KitBuilder Leg(Vec3 pos, float h, float r = 0.05f)
        {
            Turn(CasinoKit.OldBrass, new[] { new Vector2(0, 0), new Vector2(r * 3.0f, 0), new Vector2(r * 3.0f, 0.014f), new Vector2(r * 2.4f, 0.028f), new Vector2(r * 1.2f, 0.045f), new Vector2(r * 1.05f, 0.075f) }, pos, default, 28);
            return Turn(CasinoKit.Walnut, new[] { new Vector2(r * 1.0f, 0.06f), new Vector2(r * 1.15f, 0.11f), new Vector2(r * 0.72f, 0.17f), new Vector2(r * 0.80f, h * 0.45f), new Vector2(r * 0.95f, h * 0.62f),
                new Vector2(r * 1.35f, h * 0.70f), new Vector2(r * 1.30f, h * 0.76f), new Vector2(r * 0.85f, h * 0.80f), new Vector2(r * 1.0f, h * 0.90f), new Vector2(r * 1.9f, h) }, pos, default, 24);
        }

        /// <summary>A round bar or disc (r, height h, its middle at pos), its rims rounded.</summary>
        public KitBuilder Rod(Material mat, float r, float h, Vec3 pos, Vec3 rotDeg = default, float round = 0.004f, int sides = 28)
        {
            float e = Mathf.Min(round, Mathf.Min(r, h * 0.5f) * 0.9f), y = h * 0.5f;
            return Turn(mat, new[] { new Vector2(0, -y), new Vector2(r - e, -y), new Vector2(r - e * 0.3f, -y + e * 0.3f), new Vector2(r, -y + e), new Vector2(r, y - e),
                new Vector2(r - e * 0.3f, y - e * 0.3f), new Vector2(r - e, y), new Vector2(0, y) }, pos, rotDeg, sides);
        }

        public KitBuilder Ball(Material mat, float r, Vec3 pos, float squash = 1f, int sides = 24)
        {
            var p = new Vector2[sides / 2 + 1];
            for (int i = 0; i < p.Length; i++)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * i / (p.Length - 1);
                p[i] = new Vector2(Mathf.Max(0f, Mathf.Cos(a)) * r, Mathf.Sin(a) * r * squash);
            }
            return Turn(mat, p, pos, default, sides);
        }

        /// <summary>A bar bent along points (round, or flattened: `wide` across, `high` along the up side). closed: back to the start.</summary>
        public KitBuilder Bar(Material mat, IList<Vec3> pts, float wide, float high = 0f, bool closed = false, int sides = 12)
        {
            if (!On || pts.Count < 2)
                return this;
            if (high <= 0f)
                high = wide;
            var b = Of(mat);
            int np = pts.Count, rings = closed ? np + 1 : np;
            var q = new Vector3[np];
            for (int i = 0; i < np; i++)
                q[i] = pts[i].ToUnity();
            Vector3 up = Vector3.up;
            int start = b.V.Count;
            float run = 0f;
            for (int k = 0; k < rings; k++)
            {
                int i = k % np;
                var prev = i > 0 ? q[i - 1] : closed ? q[np - 1] : q[i] - (q[i + 1] - q[i]);
                var next = i + 1 < np ? q[i + 1] : closed ? q[0] : q[i] + (q[i] - q[i - 1]);
                var d0 = (q[i] - prev).normalized;
                var d1 = (next - q[i]).normalized;
                var t = (d0 + d1).sqrMagnitude > 1e-6f ? (d0 + d1).normalized : d1;
                float miter = 1f / Mathf.Max(0.35f, Mathf.Sqrt(Mathf.Max(0.01f, (1f + Vector3.Dot(d0, d1)) * 0.5f)));
                var u = Vector3.up;
                if (Mathf.Abs(Vector3.Dot(u, t)) > 0.95f)
                    u = Mathf.Abs(Vector3.Dot(up, t)) < 0.95f ? up : Vector3.forward;
                var side = Vector3.Cross(u, t).normalized;
                if (k > 0 && Vector3.Dot(side, _lastSide) < 0f)
                    side = -side;
                _lastSide = side;
                u = Vector3.Cross(t, side);
                up = u;
                if (k > 0)
                    run += (q[i] - prev).magnitude;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                    var n = (side * (c * high) + u * (sn * wide)).normalized;
                    Put(b, _at, q[i] + side * (c * wide * 0.5f * miter) + u * (sn * high * 0.5f), n, new Vector2(run, s * Mathf.PI * 0.5f * (wide + high) / sides));
                }
            }
            for (int k = 0; k + 1 < rings; k++)
                for (int s = 0; s < sides; s++)
                {
                    int o = start + k * (sides + 1) + s;
                    Tri(b, o, o + 1, o + sides + 2);
                    Tri(b, o, o + sides + 2, o + sides + 1);
                }
            if (!closed)
                foreach (int k in new[] { 0, rings - 1 })
                {
                    var n = k == 0 ? (q[0] - q[1]).normalized : (q[np - 1] - q[np - 2]).normalized;
                    int m = Put(b, _at, q[k == 0 ? 0 : np - 1], n, default), o = b.V.Count;
                    for (int s = 0; s <= sides; s++)
                    {
                        b.V.Add(b.V[start + k * (sides + 1) + s]);
                        b.N.Add(b.N[m]);
                        b.U.Add(default);
                    }
                    for (int s = 0; s < sides; s++)
                        Tri(b, m, o + s, o + s + 1);
                }
            return this;
        }

        Vector3 _lastSide;

        /// <summary>A flat board cut to an outline (x, y; any shape without holes), `thick` along z, its middle at pos.</summary>
        public KitBuilder Board(Material mat, IList<Vector2> outline, float thick, Vec3 pos, Vec3 rotDeg = default)
        {
            if (!On)
                return this;
            var b = Of(mat);
            var x = _at * Matrix4x4.TRS(pos.ToUnity(), Bld.EulerDeg(rotDeg), Vector3.one);
            var tris = Ears(outline);
            foreach (float s in new[] { -1f, 1f })
            {
                int o = b.V.Count;
                foreach (var p in outline)
                    Put(b, x, new Vector3(p.x, p.y, s * thick * 0.5f), new Vector3(0, 0, s), new Vector2(p.y, p.x));   // (the grain stands up)
                for (int i = 0; i < tris.Count; i += 3)
                    Tri(b, o + tris[i], o + tris[i + 1], o + tris[i + 2]);
            }
            float area = 0f, run = 0f;
            for (int i = 0; i < outline.Count; i++)
            {
                var p = outline[i];
                var q = outline[(i + 1) % outline.Count];
                area += p.x * q.y - q.x * p.y;
            }
            Vector2 Out(int i)
            {
                int m = outline.Count;
                var d = (outline[(i % m + 1) % m] - outline[i % m]).normalized;
                return area > 0 ? new Vector2(d.y, -d.x) : new Vector2(-d.y, d.x);
            }
            int c = outline.Count;
            for (int i = 0; i < c; i++)
            {
                var p = outline[i];
                var q = outline[(i + 1) % c];
                var n = Out(i);
                var n0 = Vector2.Dot(Out(i + c - 1), n) > 0.77f ? (Out(i + c - 1) + n).normalized : n;
                var n1 = Vector2.Dot(Out(i + 1), n) > 0.77f ? (Out(i + 1) + n).normalized : n;
                float len = (q - p).magnitude, z = thick * 0.5f;
                int a = Put(b, x, new Vector3(p.x, p.y, -z), n0, new Vector2(run, -z)), e = Put(b, x, new Vector3(p.x, p.y, z), n0, new Vector2(run, z));
                int f = Put(b, x, new Vector3(q.x, q.y, -z), n1, new Vector2(run + len, -z)), g = Put(b, x, new Vector3(q.x, q.y, z), n1, new Vector2(run + len, z));
                Tri(b, a, e, g);
                Tri(b, a, g, f);
                run += len;
            }
            return this;
        }

        /// <summary>The outline cut into triangles (ear by ear).</summary>
        static List<int> Ears(IList<Vector2> p)
        {
            var o = new List<int>();
            var l = new List<int>();
            float area = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                l.Add(i);
                var q = p[(i + 1) % p.Count];
                area += p[i].x * q.y - q.x * p[i].y;
            }
            if (area < 0)
                l.Reverse();
            float X(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            int guard = 0;
            while (l.Count > 3 && guard++ < 4000)
            {
                bool cut = false;
                for (int i = 0; i < l.Count && !cut; i++)
                {
                    int ia = l[(i + l.Count - 1) % l.Count], ib = l[i], ic = l[(i + 1) % l.Count];
                    if (X(p[ia], p[ib], p[ic]) <= 1e-9f)
                        continue;
                    bool inside = false;
                    foreach (int k in l)
                        if (k != ia && k != ib && k != ic && X(p[ia], p[ib], p[k]) >= 0 && X(p[ib], p[ic], p[k]) >= 0 && X(p[ic], p[ia], p[k]) >= 0)
                        {
                            inside = true;
                            break;
                        }
                    if (inside)
                        continue;
                    o.Add(ia); o.Add(ib); o.Add(ic);
                    l.RemoveAt(i);
                    cut = true;
                }
                if (!cut)
                    l.RemoveAt(0);   // (a sliver)
            }
            if (l.Count == 3)
                o.AddRange(l);
            return o;
        }

        /// <summary>An outline with its corners rounded (radius r, less where the sides are short).</summary>
        public static List<Vector2> Rounded(IList<Vector2> p, float r, int seg = 5)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[(i + p.Count - 1) % p.Count] - p[i];
                var c = p[(i + 1) % p.Count] - p[i];
                float e = Mathf.Min(r, Mathf.Min(a.magnitude, c.magnitude) * 0.45f);
                var s = p[i] + a.normalized * e;
                var t = p[i] + c.normalized * e;
                for (int k = 0; k <= seg; k++)
                {
                    float u = k / (float)seg;
                    o.Add((1 - u) * (1 - u) * s + 2 * u * (1 - u) * p[i] + u * u * t);
                }
            }
            return o;
        }

        // ------------------------------------------------------------------ put together

        /// <summary>A raised panel on a face: a brass line, then a field standing a little proud. x wide, y high, facing +z of the frame.</summary>
        public KitBuilder Panel(Material field, float w, float h, Vec3 pos, Vec3 rotDeg = default, bool brass = true)
        {
            var keep = _at;
            _at *= Matrix4x4.TRS(pos.ToUnity(), Bld.EulerDeg(rotDeg), Vector3.one);
            if (brass)
                Box(CasinoKit.Brass, new Vec3(w, h, 0.012f), new Vec3(0, 0, 0.002f), 0.005f);
            Box(field, new Vec3(w - 0.022f, h - 0.022f, 0.024f), new Vec3(0, 0, 0.004f), 0.009f);
            _at = keep;
            return this;
        }

        /// <summary>A slanted desk for buttons: its top is exactly the face the buttons lie on (`centre`, `normal`), `wide` along the
        /// player's left-right, `deep` towards them. A padded walnut board, a dark leather field inside a brass line, a brass nose. Give it
        /// the same normal and direction as the buttons and it cannot be turned wrong.</summary>
        public KitBuilder Desk(Vec3 centre, Vec3 normal, Vec3 toReader, float wide, float deep, Material? field = null, float thick = 0.045f)
        {
            var keep = _at;
            On_(centre, normal, toReader);
            _at = keep * _at;
            Box(CasinoKit.Walnut, new Vec3(wide, thick, deep), new Vec3(0, -thick * 0.5f - 0.002f, 0), 0.016f);
            Box(CasinoKit.Brass, new Vec3(wide - 0.034f, 0.006f, deep - 0.034f), new Vec3(0, -0.0035f, 0), 0.002f);
            Box(field ?? CasinoKit.Leather(CasinoKit.Ink), new Vec3(wide - 0.052f, 0.006f, deep - 0.052f), new Vec3(0, -0.0025f, 0), 0.002f);
            Bar(CasinoKit.Brass, new[] { new Vec3(-wide * 0.5f + 0.012f, -thick * 0.55f, deep * 0.5f + 0.001f), new Vec3(wide * 0.5f - 0.012f, -thick * 0.55f, deep * 0.5f + 0.001f) }, 0.014f, 0.02f);
            _at = keep;
            return this;
        }

        /// <summary>The body under a desk: x deep, y high, z wide, standing on pos (its floor middle), its front to +x. Walnut with raised
        /// panels in `field`, a brass foot, corner posts.</summary>
        public KitBuilder Pedestal(Vec3 size, Vec3 pos, Material field)
        {
            float d = size.X, h = size.Y, w = size.Z;
            Box(CasinoKit.OldBrass, new Vec3(d + 0.012f, 0.07f, w + 0.012f), pos + new Vec3(0, 0.035f, 0), 0.008f);
            Box(CasinoKit.Walnut, new Vec3(d, h - 0.06f, w), pos + new Vec3(0, 0.06f + (h - 0.06f) * 0.5f, 0), 0.014f);
            int n = Mathf.Max(1, Mathf.RoundToInt(w / 0.62f));
            float pw = (w - 0.08f) / n;
            for (int i = 0; i < n; i++)
                Panel(field, pw - 0.05f, h - 0.22f, pos + new Vec3(d * 0.5f, 0.07f + (h - 0.07f) * 0.5f, -w * 0.5f + 0.04f + pw * (i + 0.5f)), new Vec3(0, 90, 0));
            return this;
        }

        /// <summary>The kit's cabinet, facing +x: two side boards cut to one outline with a brass edge, walnut and lacquer between, a dark recess
        /// for the game, a lit head for the sign. xb..xf deep, `w` wide (z), `h` high, standing on the frame's origin. `deskY`: how high the
        /// front stands under the player's desk. Returns where the recess's back is (x) and its bottom and top (y).</summary>
        public (float X, float Y0, float Y1) Cabinet(float xb, float xf, float w, float h, Material body, float deskY = 0.8f, float headH = 0.46f)
        {
            float xr = xb + (xf - xb) * 0.45f, y0 = deskY + 0.10f, y1 = h - headH;
            var side = Rounded(new[]
            {
                new Vector2(xb, 0.0f), new Vector2(xf, 0.0f), new Vector2(xf, deskY - 0.02f), new Vector2(xf - 0.12f, y0 + 0.05f), new Vector2(xr + 0.16f, y0 + 0.35f),
                new Vector2(xr + 0.14f, y1 - 0.16f), new Vector2(xf - 0.02f, y1 + 0.02f), new Vector2(xf + 0.03f, h - 0.05f), new Vector2(xf - 0.03f, h), new Vector2(xb, h),
            }, 0.09f);
            const float th = 0.05f;
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * (w * 0.5f - th * 0.5f);
                Board(body, side, th, new Vec3(0, 0, z));
                var edge = new List<Vec3>();
                foreach (var p in side)
                    if (p.x > xb + 0.1f || p.y > h - 0.02f && p.x > xb + 0.05f)   // (the front and the top: the back stands at the wall)
                        edge.Add(new Vec3(p.x, Mathf.Max(p.y, 0.012f), z));
                Bar(CasinoKit.Brass, edge, 0.030f, 0.030f, false, 10);
                // a brass line let into the outside, following the outline
                var mid = new Vector2((xb + xf) * 0.5f - 0.02f, h * 0.5f);
                var line = new List<Vec3>();
                foreach (var p in side)
                {
                    var q = mid + Vector2.Scale(p - mid, new Vector2(0.78f, 0.90f));
                    line.Add(new Vec3(q.x, q.y, s * w * 0.5f));
                }
                Bar(CasinoKit.Brass, line, 0.020f, 0.014f, true, 6);
            }
            float iw = w - th * 2f + 0.004f;
            // the lower body with its panel, the kick plate
            Box(CasinoKit.Walnut, new Vec3(xf - xb - 0.04f, deskY - 0.02f, iw), new Vec3((xb + xf) * 0.5f - 0.02f, (deskY - 0.02f) * 0.5f, 0), 0.01f);
            Box(CasinoKit.OldBrass, new Vec3(0.012f, 0.14f, iw - 0.02f), new Vec3(xf - 0.018f, 0.09f, 0), 0.004f);
            Panel(body, iw - 0.12f, deskY - 0.32f, new Vec3(xf - 0.018f, 0.2f + (deskY - 0.3f) * 0.5f, 0), new Vec3(0, 90, 0));
            // the back of the recess, its floor and roof
            Box(CasinoKit.Lacquer(CasinoKit.Ink), new Vec3(0.05f, y1 - deskY + 0.1f, iw), new Vec3(xr - 0.025f, (y1 + deskY) * 0.5f, 0), 0.004f);
            Box(CasinoKit.Walnut, new Vec3(xf - xr - 0.06f, 0.05f, iw), new Vec3((xf + xr) * 0.5f - 0.03f, deskY + 0.01f, 0), 0.01f);
            // the head: walnut round a lit opal behind the sign, brass lines over and under
            Box(CasinoKit.Walnut, new Vec3(xf - xb - 0.03f, headH - 0.02f, iw), new Vec3((xb + xf) * 0.5f - 0.015f, h - headH * 0.5f - 0.01f, 0), 0.012f);
            foreach (float y in new[] { y1 + 0.045f, h - 0.06f })
                Bar(CasinoKit.Brass, new[] { new Vec3(xf - 0.022f, y, -iw * 0.5f + 0.01f), new Vec3(xf - 0.022f, y, iw * 0.5f - 0.01f) }, 0.022f, 0.022f, false, 10);
            Box(CasinoKit.Lit(CasinoKit.Amber, 2.2f), new Vec3(0.012f, 0.014f, iw - 0.08f), new Vec3(xf - 0.07f, y1 - 0.004f, 0), 0.003f);   // (a strip light under the head, over the game)
            if (On)
                CasinoKit.GameLight(Go!.transform, new Vec3(xf - 0.10f, y1 - 0.06f, 0));
            return (xr, y0, y1);
        }

        /// <summary>A padded arm rail along points: leather over a brass line. `wide` 0.12 for a table, 0.05 for a machine.</summary>
        public KitBuilder Rail(IList<Vec3> pts, float wide, Material leather, bool closed = false, float high = 0f)
        {
            if (high <= 0f)
                high = wide * 0.62f;
            Bar(leather, pts, wide, high, closed, 16);
            var low = new List<Vec3>();
            foreach (var p in pts)
                low.Add(p - new Vec3(0, high * 0.52f, 0));
            return Bar(CasinoKit.Brass, low, wide * 0.94f, 0.014f, closed, 10);
        }

        /// <summary>A string of round bulbs in brass cups at points, looking along `normal`. The light runs through them.</summary>
        public KitBuilder Bulbs(IList<Vec3> pts, Vec3 normal, float r, Rgba c)
        {
            if (!On)
                return this;
            var m = CasinoKit.BulbMats(c);
            var q = Quaternion.FromToRotation(Vector3.up, normal.ToUnity());
            var keep = _at;
            for (int i = 0; i < pts.Count; i++)
            {
                _at = keep * Matrix4x4.TRS(pts[i].ToUnity(), q, Vector3.one);
                Turn(CasinoKit.Brass, new[] { new Vector2(r * 1.55f, 0f), new Vector2(r * 1.5f, r * 0.35f), new Vector2(r * 1.2f, r * 0.55f), new Vector2(r * 0.95f, r * 0.45f) }, default, default, 14);
                Ball(m[i % 3], r, new Vec3(0, r * 0.75f, 0), 1f, 12);
            }
            _at = keep;
            if (Go!.GetComponent<KitChase>() == null)
                Go.AddComponent<KitChase>();
            KitChase.Use(c);
            return this;
        }

        /// <summary>A pane in a brass frame facing +x, w (z) by h (y), its middle at pos. Black glass for a screen; clear for a window.</summary>
        public KitBuilder Window(float w, float h, Vec3 pos, Material glass, float frame = 0.022f)
        {
            Box(glass, new Vec3(0.008f, h, w), pos, 0.002f);
            float y = h * 0.5f + frame * 0.3f, z = w * 0.5f + frame * 0.3f;
            var o = Rounded(new[] { new Vector2(-z, -y), new Vector2(z, -y), new Vector2(z, y), new Vector2(-z, y) }, 0.03f, 4);
            var p = new List<Vec3>();
            foreach (var q in o)
                p.Add(pos + new Vec3(0.004f, q.y, q.x));
            return Bar(CasinoKit.Brass, p, frame, frame, true, 10);
        }

        /// <summary>A hanging lamp: an enamel shade (outside colour), pale inside, an opal bulb; its rim at pos, the cord up to cordTop.</summary>
        public KitBuilder Lamp(Vec3 pos, float r, Rgba shade, float cordTop)
        {
            float k = r / 0.3f;
            var outer = new[] { new Vector2(0.300f, 0f), new Vector2(0.292f, 0.030f), new Vector2(0.255f, 0.085f), new Vector2(0.185f, 0.135f), new Vector2(0.105f, 0.165f), new Vector2(0.060f, 0.185f), new Vector2(0.052f, 0.225f) };
            var inner = new Vector2[outer.Length];
            for (int i = 0; i < outer.Length; i++)
            {
                outer[i] *= k;
                inner[outer.Length - 1 - i] = new Vector2(Mathf.Max(0f, outer[i].x - 0.006f), outer[i].y - (i == 0 ? 0f : 0.005f));
            }
            inner[0].x = 0f;
            Turn(CasinoKit.Lacquer(shade), outer, pos, default, 40);
            Turn(CasinoKit.Lit(new Rgba(1f, 0.86f, 0.62f), 0.6f), inner, pos, default, 40);
            Bar(CasinoKit.Brass, Circle(pos, r, 48), 0.014f, 0.014f, true, 8);
            Turn(CasinoKit.Brass, new[] { new Vector2(0.056f, 0.215f) * k, new Vector2(0.060f, 0.235f) * k, new Vector2(0.040f, 0.262f) * k, new Vector2(0.018f, 0.280f) * k, new Vector2(0.014f, 0.33f) * k, new Vector2(0, 0.335f) * k }, pos, default, 24);
            Ball(CasinoKit.Lit(new Rgba(1f, 0.82f, 0.55f), 2.6f), 0.075f * k, pos + new Vec3(0, 0.055f * k, 0));
            float y0 = pos.Y + 0.33f * k;
            if (cordTop > y0)
                Rod(CasinoKit.Lacquer(CasinoKit.Ink), 0.007f, cordTop - y0, new Vec3(pos.X, (cordTop + y0) * 0.5f, pos.Z), default, 0.001f, 8);
            return this;
        }

        public static List<Vec3> Circle(Vec3 c, float r, int n = 48)
        {
            var o = new List<Vec3>();
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                o.Add(c + new Vec3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            }
            return o;
        }

        /// <summary>The objects: one per material. A see-through or glowing one throws no shadow.</summary>
        public GameObject? Done()
        {
            if (Go == null)
                return null;
            foreach (var m in _order)
            {
                var b = _b[m];
                var mesh = new Mesh { name = "kit", indexFormat = b.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(b.V);
                mesh.SetNormals(SmuckoDome.Game.World.MeshCheck.Heal(b.V, b.N, b.T));
                mesh.SetUVs(0, b.U);
                mesh.SetTriangles(b.T, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                var g = new GameObject(m.name);
                g.transform.SetParent(Go.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                bool plain = m.renderQueue < (int)RenderQueue.Transparent && !m.IsKeywordEnabled("_EMISSION");
                r.shadowCastingMode = plain ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            _b.Clear();
            _order.Clear();
            return Go;
        }
    }

    /// <summary>Runs the light through every string of kit bulbs, soft steps, 1.2 s a round; with Reduce flashing it keeps every string of kit bulbs (<see cref="CasinoKit.BulbMats"/>) lit alike and still: no light runs through them (the owner's safety rule).</summary>
    public sealed class KitChase : MonoBehaviour
    {
        static readonly List<Rgba> _cols = new List<Rgba>();
        static int _frame = -1;

        public static void Use(Rgba c)
        {
            if (!_cols.Contains(c))
                _cols.Add(c);
        }

        void Update()
        {
            if (_frame == Time.frameCount)
                return;   // (one of them does it for all)
            _frame = Time.frameCount;
            foreach (var c in _cols)
            {
                var m = CasinoKit.BulbMats(c);
                for (int i = 0; i < 3; i++)
                {
                    float u = Mathf.Repeat(Time.time / 1.2f - i / 3f, 1f), k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 3f));
                    m[i].SetColor("_EmissionColor", c.ToUnity() * (SmuckoDome.Game.Feel.Flashing.Reduced ? 2f : Mathf.Lerp(0.7f, 4.5f, k)));
                }
            }
        }
    }
}
