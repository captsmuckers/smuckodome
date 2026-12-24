using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Game.World.Signs
{
    /// <summary>
    /// The sign kit (2026-12-21, the owner: "I don't like these big text designs"): signs that look made, for any street. Neon
    /// tubes bent into pictures (<see cref="NeonTubes"/>) on rails with a transformer box; blade signs lit from inside; painted
    /// billboards with lamps; video walls; marquees with chasing bulbs; whole shop fronts (a lit window, a door, an awning, a
    /// small neon name). The pictures are ours (Resources/Signs, drawn by tools/signs/make_signs.py). Visual only: nothing here
    /// collides, and nothing is built where nothing draws. Everything glows by itself; the caller adds the few real lights.
    /// <para>Every piece stands at `at` facing `face` (Unity space, level): local +Z out of the wall, +X to the wall's own
    /// right (the viewer's left), y up from `at`. Moving parts go to the root's one <see cref="SignMotion"/>.</para>
    /// </summary>
    public sealed class SignKit
    {
        public static readonly string[] Billboards = { "bb_noodle", "bb_owl", "bb_peach", "bb_gator", "bb_rocket", "bb_skull", "bb_tequila", "bb_dentist" };
        public static readonly string[] Blades = { "bl_ramen", "bl_hotel", "bl_pins", "bl_eye", "bl_jazz", "bl_arcade", "bl_pawn" };
        public static readonly string[] Videos = { "vw_cat", "vw_cocktail", "vw_kart", "vw_lips" };

        /// <summary>A shop: its window picture, its neon name (a small one) and colour, the awning's two colours, the picture
        /// in neon and the blade sign that go with it.</summary>
        public readonly struct Shop
        {
            public readonly string Window, Name, Neon, Blade;
            public readonly char Colour;
            public readonly Color A, B, Light;
            public Shop(string window, string name, char colour, Color a, Color b, string neon, string blade, int light) { Light = H(light); Window = window; Name = name; Colour = colour; A = a; B = b; Neon = neon; Blade = blade; }
        }

        static Color H(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);

        public static readonly Shop[] Shops =
        {
            new Shop("sh_ramen", "SLURP", 'r', H(0xc8202f), H(0xf4e6cc), "bowl", "bl_ramen", 0xffb060),
            new Shop("sh_arcade", "PIXELS", 'c', H(0x2a1f7a), H(0x1fa6c8), "bolt", "bl_arcade", 0x7a50ff),
            new Shop("sh_bottles", "LAST CALL", 'y', H(0x1f5a3a), H(0xe8c98a), "cocktail", "bl_jazz", 0xffb45a),
            new Shop("sh_laundry", "SOAPY'S", 'c', H(0x2a86b8), H(0xf0f6f8), "bubbles", "bl_hotel", 0xb8e4f4),
            new Shop("sh_mannequin", "OOH LA LA", 'p', H(0x7a1048), H(0xf0a0c0), "lips", "bl_eye", 0xff6aa8),
            new Shop("sh_records", "WAX", 'v', H(0x4a1f8a), H(0xe0a030), "note", "bl_jazz", 0xa050d0),
            new Shop("sh_barber", "CLIP JOINT", 'r', H(0xb82030), H(0xf0f0f4), "skull", "bl_pins", 0xc8e0f4),
            new Shop("sh_pawn", "UNCLE'S", 'y', H(0xc8861a), H(0x33244a), "dice", "bl_pawn", 0xffd080),
        };

        readonly Transform _root;
        readonly SignMotion _motion;
        readonly System.Random _rnd;

        public SignKit(Transform root, int seed)
        {
            _root = root;
            _motion = SignMotion.On(root);
            _rnd = new System.Random(seed);
        }

        // ------------------------------------------------------------------ shared stuff

        static readonly Dictionary<string, Material> _art = new Dictionary<string, Material>();
        static readonly Dictionary<Color, Material> _bulb = new Dictionary<Color, Material>();
        static readonly Dictionary<Color, Material> _spills = new Dictionary<Color, Material>();
        static Texture2D? _spillTex;
        static readonly Color Iron = new Color(0.07f, 0.07f, 0.085f), Steel = new Color(0.2f, 0.21f, 0.25f);

        /// <summary>A picture lit from behind (unshaded; k its brightness).</summary>
        static Material Art(string name, float k)
        {
            string key = name + k;
            if (_art.TryGetValue(key, out var m) && m != null)
                return m;
            m = Mats.Unlit(new Color(k, k, k, 1f), name);
            m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Signs/" + name));
            return _art[key] = m;
        }

        static Material Bulb(Color c)
        {
            if (_bulb.TryGetValue(c, out var m) && m != null)
                return m;
            return _bulb[c] = Mats.Unlit(new Color(c.r, c.g, c.b, 1f), "sign_bulb");
        }

        /// <summary>A soft pool of light on the pavement in colour c (additive; not a lamp).</summary>
        static Material Spill(Color c)
        {
            if (_spills.TryGetValue(c, out var had) && had != null)
                return had;
            if (_spillTex == null)
            {
                const int N = 64;
                _spillTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "sign_spill", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        // (bright at the wall, v = 0, gone at the edges)
                        float u = Mathf.Abs((x + 0.5f) / N * 2f - 1f), v = (y + 0.5f) / N;
                        byte b = (byte)(255f * Mathf.Pow(Mathf.Clamp01(1f - v), 1.8f) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.45f, 1f, u)));
                        px[y * N + x] = new Color32(b, b, b, b);
                    }
                _spillTex.SetPixels32(px);
                _spillTex.Apply(true, true);
            }
            var m = Mats.Unlit(new Color(c.r, c.g, c.b, 0.99f), "sign_spill", false, true);
            m.SetTexture("_BaseMap", _spillTex);
            return _spills[c] = m;
        }

        Transform Stand(string name, Vector3 at, Vector3 face)
        {
            var g = new GameObject(name);
            g.transform.SetParent(_root, false);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.LookRotation(face, Vector3.up);
            return g.transform;
        }

        static MeshRenderer Put(Transform p, Mesh mesh, Material mat, string name, Vector3 at, Quaternion rot, float scale)
        {
            var g = new GameObject(name);
            g.transform.SetParent(p, false);
            g.transform.localPosition = at;
            g.transform.localRotation = rot;
            g.transform.localScale = Vector3.one * scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        /// <summary>Boxes and sheets of one sign put together into one vertex-coloured mesh (one draw), and picture quads.</summary>
        sealed class Shell
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<int> _t = new List<int>();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
            {
                int i = _v.Count;
                var n = Vector3.Cross(b - a, d - a).normalized;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                for (int k = 0; k < 4; k++) { _n.Add(n); _c.Add(col); }
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            public void Box(Vector3 c, Vector3 size, Color col, Quaternion? rot = null)
            {
                var q = rot ?? Quaternion.identity;
                Vector3 x = q * new Vector3(size.x * 0.5f, 0, 0), y = q * new Vector3(0, size.y * 0.5f, 0), z = q * new Vector3(0, 0, size.z * 0.5f);
                void F(Vector3 o, Vector3 u, Vector3 w) => Quad(c + o - u - w, c + o - u + w, c + o + u + w, c + o + u - w, col);
                F(x, y, z); F(-x, z, y); F(y, z, x); F(-y, x, z); F(z, x, y); F(-z, y, x);
            }

            /// <summary>A bar from a to b.</summary>
            public void Bar(Vector3 a, Vector3 b, float w, Color col) =>
                Box((a + b) * 0.5f, new Vector3(w, w, (b - a).magnitude), col, Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > 0.95f ? Vector3.right : Vector3.up));

            public MeshRenderer Done(Transform p, string name = "frame", Material? mat = null)
            {
                var m = new Mesh { name = name };
                m.SetVertices(_v);
                m.SetNormals(SmuckoDome.Game.World.MeshCheck.Heal(_v, _n, _t));
                m.SetColors(_c);
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return Put(p, m, mat ?? Mats.VertexLit(), name, Vector3.zero, Quaternion.identity, 1f);
            }
        }

        static readonly Dictionary<Vector4, Mesh> _quads = new Dictionary<Vector4, Mesh>();

        /// <summary>A 1 x 1 picture seen from +Z the right way round; (u, v, w, h) the part of the picture.</summary>
        static Mesh Picture(Rect uv)
        {
            var key = new Vector4(uv.x, uv.y, uv.width, uv.height);
            if (_quads.TryGetValue(key, out var m) && m != null)
                return m;
            m = new Mesh { name = "sign_picture" };
            m.SetVertices(new[] { new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) });
            m.SetUVs(0, new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax) });
            m.SetNormals(new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            m.RecalculateBounds();
            return _quads[key] = m;
        }

        static readonly Rect Whole = new Rect(0, 0, 1, 1);

        static void Show(Transform p, Material mat, Vector3 at, Vector2 size, Quaternion? rot = null, Rect? uv = null)
        {
            var r = Put(p, Picture(uv ?? Whole), mat, "picture", at, rot ?? Quaternion.identity, 1f);
            r.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        void Tubes(Transform p, List<NeonTubes.Part> parts, Vector3 at, float h, float phase)
        {
            foreach (var part in parts)
            {
                var on = NeonTubes.Lit(part.Colour);
                bool dead = part.Act == 'd';
                var r = Put(p, part.Mesh, dead ? NeonTubes.Off : on, "tube_" + part.Colour + part.Act, at, Quaternion.identity, h);
                if (part.Act == '1' || part.Act == '2' || part.Act == 'f')
                    _motion.Add(r, on, NeonTubes.Off, part.Act, phase);
            }
        }

        float Rnd(float a, float b) => a + (b - a) * (float)_rnd.NextDouble();

        // ------------------------------------------------------------------ the pieces

        /// <summary>A painted board's picture (daylight: lit like the world, not from inside), centred at `at`.</summary>
        public static void Board(Transform root, string art, Vector3 at, Vector3 face, float w, float h)
        {
            string key = "lit:" + art;
            if (!_art.TryGetValue(key, out var m) || m == null)
            {
                m = Mats.Lit(Color.white, art);
                m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Signs/" + art));
                m.SetFloat("_Smoothness", 0.15f);
                _art[key] = m;
            }
            var r = Put(root, Picture(Whole), m, "board_" + art, at, Quaternion.LookRotation(face, Vector3.up), 1f);
            r.transform.localScale = new Vector3(w, h, 1f);
            r.receiveShadows = true;
        }

        /// <summary>A pole sign by the road: a neon picture h metres high on a plate (square, or round) `up` metres up a steel pole,
        /// a tube round the plate's rim.</summary>
        public Transform Pole(string shape, Vector3 at, Vector3 face, float h, float up, bool round = false)
        {
            var g = Stand("pole_" + shape, at, face);
            var s = new Shell();
            float w = h * 1.2f;
            s.Box(new Vector3(0, up * 0.5f, -0.1f), new Vector3(0.26f, up, 0.26f), Steel);
            s.Box(new Vector3(0, 0.12f, -0.1f), new Vector3(0.8f, 0.24f, 0.8f), Iron);
            var plate = new Color(0.09f, 0.06f, 0.14f);
            var e = new Shell();
            if (round)
            {
                const int N = 28;
                float r = h * 0.74f;
                var o = new Vector3(0, up + h * 0.55f, 0);
                Vector3 P(int k, float z) => o + new Vector3(Mathf.Cos(k * 2f * Mathf.PI / N) * r, Mathf.Sin(k * 2f * Mathf.PI / N) * r, z);
                for (int k = 0; k < N; k++)
                {
                    s.Quad(P(k, 0.03f), P(k + 1, 0.03f), P(k + 1, -0.23f), P(k, -0.23f), plate);
                    s.Quad(o + new Vector3(0, 0, 0.03f), P(k + 1, 0.03f), P(k, 0.03f), P(k, 0.03f), plate);
                    s.Quad(o + new Vector3(0, 0, -0.23f), P(k, -0.23f), P(k + 1, -0.23f), P(k + 1, -0.23f), plate);
                    e.Bar(P(k, 0.06f), P(k + 1, 0.06f), 0.08f, Color.white);
                }
            }
            else
                s.Box(new Vector3(0, up + h * 0.55f, -0.1f), new Vector3(w, h * 1.18f, 0.26f), plate);
            s.Done(g);
            Vector3 a = new Vector3(-w * 0.5f, up - h * 0.04f, 0.06f), b = new Vector3(w * 0.5f, a.y, 0.06f), c = new Vector3(w * 0.5f, up + h * 1.14f, 0.06f), d = new Vector3(-w * 0.5f, c.y, 0.06f);
            if (!round)
            {
                e.Bar(a, b, 0.08f, Color.white); e.Bar(b, c, 0.08f, Color.white); e.Bar(c, d, 0.08f, Color.white); e.Bar(d, a, 0.08f, Color.white);
            }
            e.Done(g, "rim", NeonTubes.Lit(NeonTubes.Shape(shape).Count > 0 && NeonTubes.Shape(shape)[0].Colour == 'c' ? 'p' : 'c'));
            Tubes(g, NeonTubes.Shape(shape), new Vector3(0, up + h * 0.05f, 0.14f), h, Rnd(0f, 2f));
            return g;
        }

        /// <summary>A neon picture h metres high, its foot at `at`, held off the wall on two rails, with its transformer box.</summary>
        public Transform Neon(string shape, Vector3 at, Vector3 face, float h)
        {
            var g = Stand("neon_" + shape, at, face);
            var s = new Shell();
            foreach (float y in new[] { 0.24f, 0.7f })
            {
                s.Box(new Vector3(0, y * h, 0.12f), new Vector3(h * 0.86f, 0.05f, 0.05f), Iron);
                foreach (float x in new[] { -0.36f, 0.36f })
                    s.Box(new Vector3(x * h, y * h, 0.05f), new Vector3(0.07f, 0.07f, 0.16f), Iron);
            }
            s.Box(new Vector3(h * 0.36f, h * 0.1f, 0.1f), new Vector3(0.42f, 0.26f, 0.2f), Steel);
            s.Bar(new Vector3(h * 0.36f, h * 0.1f, 0.12f), new Vector3(h * 0.3f, h * 0.24f, 0.12f), 0.03f, Iron);
            s.Done(g);
            Tubes(g, NeonTubes.Shape(shape), new Vector3(0, 0, 0.26f), h, Rnd(0f, 2f));
            return g;
        }

        /// <summary>A small name in tubes, h metres high, centred on `at`; sometimes a letter stutters or is out.</summary>
        public Transform Name(string word, char colour, Vector3 at, Vector3 face, float h, bool faults = true, int stutters = -1)
        {
            int bad = faults && _rnd.NextDouble() < 0.45 ? _rnd.Next(word.Length) : -1, dead = faults && bad < 0 && _rnd.NextDouble() < 0.25 ? _rnd.Next(word.Length) : -1;
            if (stutters >= 0)
                (bad, dead) = (stutters, -1);   // (this letter, and none that is out)
            var g = Stand("name_" + word, at, face);
            var (parts, _) = NeonTubes.Word(word, colour, bad, dead);
            Tubes(g, parts, new Vector3(0, 0, 0.08f), h, 0f);
            return g;
        }

        /// <summary>A blade sign: a lit box h metres high sticking out of the wall (its foot at `at`), a picture on both sides, tube
        /// light round its rim, two brackets.</summary>
        public Transform Blade(string art, Vector3 at, Vector3 face, float h, char rim)
        {
            float w = h / 3f, t = 0.32f, z = 0.35f + w * 0.5f;
            var g = Stand("blade_" + art, at, face);
            var s = new Shell();
            s.Box(new Vector3(0, h * 0.5f, z), new Vector3(t, h + 0.16f, w + 0.16f), Iron);
            foreach (float y in new[] { 0.14f, 0.86f })
            {
                s.Box(new Vector3(0, h * y, 0.17f), new Vector3(0.1f, 0.1f, 0.4f), Steel);
                s.Box(new Vector3(0, h * y, 0.02f), new Vector3(0.36f, 0.36f, 0.05f), Steel);
            }
            s.Done(g);
            var m = Art(art, 1.15f);
            foreach (float side in new[] { -1f, 1f })
                Show(g, m, new Vector3(side * (t * 0.5f + 0.012f), h * 0.5f, z), new Vector2(w, h), Quaternion.LookRotation(new Vector3(side, 0, 0), Vector3.up));
            // the rim: a tube round the edge, seen from the front as a bright line
            var e = new Shell();
            float o = 0.13f;
            Vector3 a = new Vector3(0, -o, z - w * 0.5f - o), b = new Vector3(0, -o, z + w * 0.5f + o), c = new Vector3(0, h + o, z + w * 0.5f + o), d = new Vector3(0, h + o, z - w * 0.5f - o);
            e.Bar(a, b, 0.07f, Color.white); e.Bar(b, c, 0.07f, Color.white); e.Bar(c, d, 0.07f, Color.white);
            e.Done(g, "rim", NeonTubes.Lit(rim));
            return g;
        }

        /// <summary>A painted billboard w metres wide (2 : 1), its foot at `at`: a framed board on a truss `legs` metres high, a
        /// catwalk and lamps on arms.</summary>
        public Transform Billboard(string art, Vector3 at, Vector3 face, float w, float legs)
        {
            float h = w * 0.5f;
            var g = Stand("billboard_" + art, at, face);
            var s = new Shell();
            var mid = new Vector3(0, legs + h * 0.5f, 0);
            s.Box(mid - new Vector3(0, 0, 0.12f), new Vector3(w + 0.3f, h + 0.3f, 0.2f), Iron);
            foreach (float y in new[] { -1f, 1f })
                s.Box(mid + new Vector3(0, y * (h * 0.5f + 0.1f), 0.02f), new Vector3(w + 0.34f, 0.2f, 0.16f), Steel);
            foreach (float x in new[] { -1f, 1f })
                s.Box(mid + new Vector3(x * (w * 0.5f + 0.1f), 0, 0.02f), new Vector3(0.2f, h + 0.3f, 0.16f), Steel);
            Truss(s, w * 0.8f, legs, -0.3f, legs + h * 0.8f);
            s.Box(new Vector3(0, legs - 0.16f, 0.42f), new Vector3(w, 0.05f, 0.7f), Steel);
            int n = Mathf.Max(2, Mathf.RoundToInt(w / 2.6f));
            var l = new Shell();
            for (int k = 0; k < n; k++)
            {
                float x = ((k + 0.5f) / n - 0.5f) * w;
                s.Bar(new Vector3(x, legs - 0.12f, 0.1f), new Vector3(x, legs - 0.3f, 1.1f), 0.05f, Iron);
                s.Box(new Vector3(x, legs - 0.26f, 1.12f), new Vector3(0.44f, 0.14f, 0.24f), Iron, Quaternion.Euler(-40f, 0, 0));
                l.Box(new Vector3(x, legs - 0.19f, 1.07f), new Vector3(0.36f, 0.03f, 0.16f), Color.white, Quaternion.Euler(-40f, 0, 0));
            }
            s.Done(g);
            l.Done(g, "lamps", Bulb(new Color(2.2f, 1.9f, 1.4f)));
            Show(g, Art(art, 0.95f), mid + new Vector3(0, 0, 0.03f), new Vector2(w, h));
            return g;
        }

        static void Truss(Shell s, float w, float legs, float z, float top)
        {
            foreach (float x in new[] { -0.5f, 0.5f })
            {
                s.Bar(new Vector3(x * w, 0, z), new Vector3(x * w, top, z), 0.14f, Iron);
                s.Bar(new Vector3(x * w, 0, z - 1.1f), new Vector3(x * w, top * 0.96f, z), 0.1f, Iron);
            }
            int n = Mathf.Max(1, Mathf.RoundToInt(w / Mathf.Max(1f, legs)));
            for (int k = 0; k < n && legs > 0.6f; k++)
            {
                float a = (k / (float)n - 0.5f) * w, b = ((k + 1f) / n - 0.5f) * w;
                s.Bar(new Vector3(a, 0, z), new Vector3(b, legs, z), 0.07f, Iron);
                s.Bar(new Vector3(b, 0, z), new Vector3(a, legs, z), 0.07f, Iron);
            }
        }

        /// <summary>A neon picture on a rooftop scaffold (its foot at `at`).</summary>
        public Transform Rooftop(string shape, Vector3 at, Vector3 face, float h)
        {
            var g = Stand("rooftop_" + shape, at, face);
            var s = new Shell();
            Truss(s, h * 0.9f, 1.2f, -0.05f, 1.2f + h * 0.9f);
            foreach (float y in new[] { 0.15f, 0.5f, 0.85f })
                s.Bar(new Vector3(-h * 0.48f, 1.2f + y * h, 0), new Vector3(h * 0.48f, 1.2f + y * h, 0), 0.08f, Iron);
            s.Done(g);
            Tubes(g, NeonTubes.Shape(shape), new Vector3(0, 1.2f, 0.16f), h, Rnd(0f, 2f));
            return g;
        }

        /// <summary>A video wall w x h metres, its foot at `at` (square clips: h = w; else the picture is cut to fit).</summary>
        public Transform Video(string clip, Vector3 at, Vector3 face, float w, float h)
        {
            var g = Stand("video_" + clip, at, face);
            var s = new Shell();
            s.Box(new Vector3(0, h * 0.5f, 0.1f), new Vector3(w + 0.36f, h + 0.36f, 0.3f), Iron);
            for (float x = -w * 0.5f; x <= w * 0.5f + 0.01f; x += w / 4f)   // (the panels' joints)
                s.Box(new Vector3(x, h * 0.5f, 0.262f), new Vector3(0.025f, h, 0.02f), Iron);
            for (float y = 0f; y <= h + 0.01f; y += w / 4f)
                s.Box(new Vector3(0, y, 0.262f), new Vector3(w, 0.025f, 0.02f), Iron);
            s.Done(g);
            var m = new Material(Art(clip, 1.35f));
            m.SetTextureScale("_BaseMap", new Vector2(0.25f, 0.25f));
            _motion.AddScreen(m, 4, 10f, Rnd(0f, 1.6f));
            // (a hair inside the frame, so the next one never bleeds in)
            float cut = Mathf.Min(1f, h / w), cutW = Mathf.Min(1f, w / h);
            Show(g, m, new Vector3(0, h * 0.5f, 0.258f), new Vector2(w, h), null, new Rect(0.5f - cutW * 0.49f, 0.5f - cut * 0.49f, cutW * 0.98f, cut * 0.98f));
            return g;
        }

        /// <summary>A marquee: a wedge canopy w metres wide over a door (its underside at `at`), three rows of bulbs that chase.</summary>
        public Transform Marquee(Vector3 at, Vector3 face, float w, Color body, string neon)
        {
            var g = Stand("marquee", at, face);
            var s = new Shell();
            const float D = 1.7f, T = 0.95f;
            s.Box(new Vector3(0, T * 0.5f, D * 0.5f), new Vector3(w, T, D), body);
            s.Box(new Vector3(0, T + 0.05f, D * 0.5f), new Vector3(w + 0.16f, 0.1f, D + 0.16f), Steel);
            s.Box(new Vector3(0, -0.05f, D * 0.5f), new Vector3(w + 0.16f, 0.1f, D + 0.16f), Steel);
            s.Done(g);
            var chase = new[] { new Shell(), new Shell(), new Shell() };
            int k = 0;
            void Row(Vector3 a, Vector3 b)
            {
                int n = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / 0.24f));
                for (int i = 0; i <= n; i++)
                    chase[k++ % 3].Box(Vector3.Lerp(a, b, i / (float)n), Vector3.one * 0.1f, Color.white);
            }
            foreach (float y in new[] { 0.1f, T - 0.1f })
            {
                Row(new Vector3(-w * 0.5f - 0.03f, y, 0.1f), new Vector3(-w * 0.5f - 0.03f, y, D));
                Row(new Vector3(-w * 0.5f, y, D + 0.03f), new Vector3(w * 0.5f, y, D + 0.03f));
                Row(new Vector3(w * 0.5f + 0.03f, y, D), new Vector3(w * 0.5f + 0.03f, y, 0.1f));
            }
            var on = Bulb(new Color(2.6f, 1.9f, 0.9f));
            var off = Bulb(new Color(0.32f, 0.2f, 0.09f));
            for (int i = 0; i < 3; i++)
                _motion.Add(chase[i].Done(g, "bulbs"), on, off, (char)('3' + i), 0f);
            // the lit underside, and three small pictures in tubes on the front
            Show(g, Bulb(new Color(1.3f, 1.05f, 0.7f)), new Vector3(0, -0.11f, D * 0.5f), new Vector2(w - 0.3f, D - 0.3f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            foreach (float x in new[] { -0.3f, 0f, 0.3f })
                Tubes(g, NeonTubes.Shape(neon), new Vector3(x * w, 0.18f, D + 0.06f), T - 0.36f, x);
            return g;
        }

        /// <summary>A shop front w metres wide against a building (its foot at `at`, <see cref="FrontD"/> deep, <see cref="FrontH"/>
        /// high): a lit window with something going on inside, a door, a striped awning, its small neon name, its light on
        /// the pavement.</summary>
        public Transform ShopFront(Shop shop, Vector3 at, Vector3 face, float w, bool awning = true, int stutters = -1)
        {
            var g = Stand("shop_" + shop.Window, at, face);
            var s = new Shell();
            var body = Color.Lerp(shop.A, new Color(0.1f, 0.09f, 0.12f), 0.72f);
            s.Box(new Vector3(0, FrontH * 0.5f, FrontD * 0.5f), new Vector3(w, FrontH, FrontD), body);
            s.Box(new Vector3(0, FrontH + 0.06f, FrontD * 0.5f + 0.05f), new Vector3(w + 0.24f, 0.16f, FrontD + 0.2f), Steel);
            bool left = _rnd.NextDouble() < 0.5;
            float sg = left ? 1f : -1f, doorW = 1.25f, winW = w - doorW - 1.5f, winH = 2.35f, wx = -sg * (doorW + 0.5f) * 0.5f, dx = sg * (w * 0.5f - 0.45f - doorW * 0.5f), wy = 0.62f + winH * 0.5f, z = FrontD;
            // the window: the picture, a deep frame round it, mullions, a sill
            float frame = 0.16f, asp = winW / winH, full = 1024f / 384f;
            var uv = asp < full ? new Rect(Rnd(0f, 1f - asp / full), 0, asp / full, 1) : new Rect(0, 0, 1, full / asp);
            Show(g, Art(shop.Window, 1.2f), new Vector3(wx, wy, z + 0.02f), new Vector2(winW, winH), null, uv);
            foreach (float y in new[] { -1f, 1f })
                s.Box(new Vector3(wx, wy + y * (winH + frame) * 0.5f, z + 0.1f), new Vector3(winW + frame * 2f, frame, 0.24f), Iron);
            int n = Mathf.Max(2, Mathf.RoundToInt(winW / 2.6f));
            for (int k = 0; k <= n; k++)
                s.Box(new Vector3(wx + (k / (float)n - 0.5f) * (winW + frame), wy, z + 0.08f), new Vector3(k == 0 || k == n ? frame : 0.07f, winH, 0.2f), Iron);
            s.Box(new Vector3(wx, 0.5f, z + 0.14f), new Vector3(winW + 0.5f, 0.09f, 0.34f), Steel);
            // the door: glass in an iron frame, a handle, a step
            Show(g, Art(shop.Window, 0.85f), new Vector3(dx, 1.3f, z + 0.02f), new Vector2(doorW - 0.24f, 2.1f), null, new Rect(0.42f, 0.1f, 0.13f, 0.8f));
            foreach (float x in new[] { -1f, 1f })
                s.Box(new Vector3(dx + x * doorW * 0.5f, 1.25f, z + 0.07f), new Vector3(0.14f, 2.5f, 0.18f), Iron);
            s.Box(new Vector3(dx, 2.48f, z + 0.07f), new Vector3(doorW + 0.14f, 0.14f, 0.18f), Iron);
            s.Box(new Vector3(dx - sg * 0.36f, 1.2f, z + 0.12f), new Vector3(0.06f, 0.5f, 0.08f), Steel);
            s.Box(new Vector3(dx, 0.05f, z + 0.3f), new Vector3(doorW + 0.3f, 0.1f, 0.6f), Steel);
            if (awning)
            {
                // stripes from the wall down and out, a scalloped edge
                float y0 = 3.75f, y1 = 3.1f, z1 = z + 1.25f;
                int m = Mathf.Max(6, Mathf.RoundToInt(winW / 0.55f)) | 1;
                for (int k = 0; k < m; k++)
                {
                    float a = wx + (k / (float)m - 0.5f) * (winW + 0.5f), b = wx + ((k + 1f) / m - 0.5f) * (winW + 0.5f), c = (a + b) * 0.5f;
                    var col = k % 2 == 0 ? shop.A : shop.B;
                    s.Quad(new Vector3(b, y0, z), new Vector3(a, y0, z), new Vector3(a, y1, z1), new Vector3(b, y1, z1), col);
                    var low = col * 0.8f;
                    low.a = 1f;
                    s.Quad(new Vector3(b, y1, z1), new Vector3(a, y1, z1), new Vector3(Mathf.Lerp(a, c, 0.35f), y1 - 0.26f, z1), new Vector3(Mathf.Lerp(b, c, 0.35f), y1 - 0.26f, z1), low);
                }
            }
            s.Done(g);
            Show(g, Spill(shop.Light * 0.5f), new Vector3(wx, 0.045f, z + 1.78f), new Vector2(winW + 2.5f, 3.6f), Quaternion.LookRotation(Vector3.up, Vector3.forward));
            if (!awning)
                return g;   // (a marquee hangs there)
            // its name over the awning (small: the picture is the sign)
            float nh = Mathf.Min(0.52f, (w - 2f) / NeonTubes.Word(shop.Name, shop.Colour).Width);
            var nm = Name(shop.Name, shop.Colour, Vector3.zero, Vector3.forward, nh, true, stutters);
            nm.SetParent(g, false);
            nm.localPosition = new Vector3(0, 4.22f, z);
            nm.localRotation = Quaternion.identity;
            return g;
        }

        public const float FrontH = 4.7f, FrontD = 0.9f;
    }
}
