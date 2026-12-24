using System.Collections.Generic;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using UnityEngine.Rendering;
using R = SmuckoDome.Core.Modes.PatioPanic.PatioRules;

namespace SmuckoDome.Modes.PatioPanic
{
    /// <summary>
    /// HOT TILES (Patio Panic till 2026-12-23): a night club's lit floor over a pit. Every tile is a glass plate lit from under on a chrome ram, a
    /// big warm white shape on it in a black edge: the six shapes differ from every side the camera can stand on (the rules' diamond is drawn as a
    /// triangle: turned by an eighth a square is a diamond), so nobody needs the colours. What's called stands on the screens over the DJ, on his desk and on the
    /// light panels all round the pit. A tile that's about to go loses its light, evenly, over the time the rules give it, down to a dull ember of its shape (it's still there), and goes out as it falls; the called ones get a warm rim.
    /// The club lives round it: guests, beams, the level meters and a little fog keep time with a beat (Settings > Reduce flashing: slow and steady).
    /// Drawing only, on every screen: the tiles and the call come as entities ("tile", "call", "secs" in what they're spawned with), the rest is worked out from where they are.
    /// </summary>
    public sealed class HotTilesLooks
    {
        // ------------------------------------------------------------------ words

        /// <summary>The calls of the rules' as they're shown here; "" = the screens say it already (a colour's name).</summary>
        public static string Say(string text)
        {
            foreach (var c in R.ColNames)
                if (text == c + "!")
                    return "";
            int i = text.LastIndexOf(": SPLASH", System.StringComparison.Ordinal);
            return i < 0 ? text : text.Substring(0, i) + ": DROPPED" + text.Substring(i + 8);
        }

        // ------------------------------------------------------------------ light: one mesh with its own colours, one of 65 strengths

        /// <summary>The glass's colours, linear (what the eye sees as even, not what a lamp gives).</summary>
        static readonly Color[] Glass =
        {
            new Color(0.92f, 0.022f, 0.012f), new Color(0.02f, 0.14f, 1.15f), new Color(0.02f, 0.5f, 0.05f),
            new Color(0.3f, 0.035f, 0.85f), new Color(1.05f, 0.2f, 0.48f), new Color(0.6f, 0.56f, 0.46f),
        };
        static readonly Color Lit = new Color(0.76f, 0.69f, 0.54f), Ink = new Color(0.004f, 0.004f, 0.006f);

        const int Steps = 64;
        static readonly Material?[] _level = new Material?[Steps + 1];

        /// <summary>The light's material at p (0 out, 1 on), even to the eye.</summary>
        static Material Level(float p)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(p * Steps), 0, _level.Length - 1);
            if (_level[i] is { } m && m != null)
                return m;
            float k = i / (float)Steps * 0.97f + 0.03f;   // (a material's colour is taken as sRGB: even to the eye as it is)
            m = Mats.VertexUnlit(new Color(k, k, k), "hot tiles " + i);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.renderQueue = (int)RenderQueue.Geometry + 60;
            return _level[i] = m;
        }

        /// <summary>Flat lit things on a plane: at the point O, right U, up V, seen from N.</summary>
        sealed class Panel
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<int> _t = new List<int>();
            Vector3 _o, _u, _w, _n;
            public Panel On(Vector3 o, Vector3 u, Vector3 v, Vector3 n) { _o = o; _u = u.normalized; _w = v.normalized; _n = n.normalized; return this; }

            void Tri(Vector2 a, Vector2 b, Vector2 c, float up, Color ca, Color cb, Color cc)
            {
                Vector3 P(Vector2 p) => _o + _u * p.x + _w * p.y + _n * up;
                Vector3 x = P(a), y = P(b), z = P(c);
                bool flip = Vector3.Dot(Vector3.Cross(y - x, z - x), _n) < 0f;
                int i = _v.Count;
                _v.Add(x); _v.Add(flip ? z : y); _v.Add(flip ? y : z);
                _c.Add(ca); _c.Add(flip ? cc : cb); _c.Add(flip ? cb : cc);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            }

            public void Rect(Vector2 at, Vector2 half, float up, Color c)
            {
                Vector2 a = at - half, b = at + new Vector2(half.x, -half.y), d = at + half, e = at + new Vector2(-half.x, half.y);
                Tri(a, b, d, up, c, c, c);
                Tri(a, d, e, up, c, c, c);
            }

            /// <summary>Glass with lamps under its middle: brighter there.</summary>
            public void Field(Vector2 half, Color c, float edge = 0.42f, int n = 8)
            {
                Color K(Vector2 p)
                {
                    float d = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) * 0.6f + p.magnitude * 0.4f;
                    return c * Mathf.Lerp(1.05f, edge, Mathf.SmoothStep(0f, 1f, d));
                }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        Vector2 a = new Vector2(i, j) * (2f / n) - Vector2.one, b = a + Vector2.one * (2f / n), ab = new Vector2(b.x, a.y), ba = new Vector2(a.x, b.y);
                        Tri(a * half, ab * half, b * half, 0f, K(a), K(ab), K(b));
                        Tri(a * half, b * half, ba * half, 0f, K(a), K(b), K(ba));
                    }
            }

            void Round(float r0, float r1, float up, Color c, int n = 40)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.PI * 2f * i / n, b = Mathf.PI * 2f * (i + 1) / n;
                    var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var q = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                    Tri(p * r0, p * r1, q * r1, up, c, c, c);
                    if (r0 > 0f)
                        Tri(p * r0, q * r1, q * r0, up, c, c, c);
                }
            }

            void Shape(int ci, float k, float g, float up, Color c)
            {
                switch (ci)
                {
                    case 0: Round(0f, (0.6f + g) * k, up, c); break;
                    case 1: Rect(Vector2.zero, Vector2.one * (0.54f + g) * k, up, c); break;
                    case 2:
                        Rect(Vector2.zero, new Vector2(0.66f + g, 0.21f + g) * k, up, c);
                        Rect(Vector2.zero, new Vector2(0.21f + g, 0.66f + g) * k, up, c);
                        break;
                    case 3:
                    {
                        Vector2 P(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.76f + g * 1.9f) * k + new Vector2(0, -0.14f * k);
                        Tri(P(Mathf.PI * 0.5f), P(Mathf.PI * 7f / 6f), P(Mathf.PI * 11f / 6f), up, c, c, c);
                        break;
                    }
                    case 4: Round((0.37f - g) * k, (0.66f + g) * k, up, c); break;
                    default:
                        foreach (float s in new[] { -1f, 1f })
                            Rect(new Vector2(0, s * 0.35f * k), new Vector2(0.64f + g, 0.19f + g) * k, up, c);
                        break;
                }
            }

            /// <summary>A colour's shape, k big: white in a black edge (on white glass: black).</summary>
            public void Sign(int ci, float k, float lift = 0.003f)
            {
                Shape(ci, k, 0.075f, lift, Ink);
                if (ci != 5)
                    Shape(ci, k, 0f, lift * 2f, Lit);
            }

            public Mesh Done(string name)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(_v);
                m.SetColors(_c);
                var n = new Vector3[_v.Count];
                for (int i = 0; i < n.Length; i++)
                    n[i] = Vector3.up;
                m.SetNormals(n);
                m.SetUVs(0, new Vector2[_v.Count]);
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }

        // ------------------------------------------------------------------ the tiles

        static readonly Color Dark = new Color(0.075f, 0.07f, 0.085f), Steel = new Color(0.32f, 0.32f, 0.35f), Chrome = new Color(0.72f, 0.74f, 0.78f), Brass = new Color(0.75f, 0.52f, 0.2f),
            Hide = new Color(0.34f, 0.045f, 0.07f), Walnut = new Color(0.17f, 0.085f, 0.045f), Black = new Color(0.02f, 0.02f, 0.024f);

        static Mesh? _body;
        static readonly Mesh?[] _glass = new Mesh?[6];

        static Mesh? Take(SetMesh s, string name)
        {
            if (s.Done(null!, name) is not { } g)
                return null;
            Object.DontDestroyOnLoad(g);   // (its mesh goes with it: kept, switched off)
            g.SetActive(false);
            return g.GetComponent<MeshFilter>().sharedMesh;
        }

        const float Half = (float)R.T * 0.5f - 0.04f, Top = (float)R.BoardH * 0.5f;

        static Mesh? Body()
        {
            if (_body != null)
                return _body;
            var m = new SetMesh();
            m.Box(new Vector3(0, -0.006f, 0), new Vector3(Half * 2f, Top * 2f - 0.012f, Half * 2f), Dark, 0.02f);
            foreach (float s in new[] { -1f, 1f })   // the frame round the glass
            {
                m.Box(new Vector3(0, Top - 0.02f, s * (Half - 0.035f)), new Vector3(Half * 2f, 0.044f, 0.07f), Steel, 0.012f);
                m.Box(new Vector3(s * (Half - 0.035f), Top - 0.02f, 0), new Vector3(0.07f, 0.044f, Half * 2f - 0.14f), Steel, 0.012f);
            }
            // the ram it stands on: up out of the dark, and down into it
            m.Turn(new Vector3(0, -Top - 3.1f, 0), new[] { (0.1f, 0f, Chrome), (0.1f, 2.96f, Chrome), (0.22f, 3.0f, Dark), (0.3f, 3.1f, Dark) }, 14);
            return _body = Take(m, "hot tile");
        }

        static Mesh GlassOf(int ci)
        {
            if (_glass[ci] is { } g && g != null)
                return g;
            var p = new Panel();
            p.On(new Vector3(0, Top - 0.001f, 0), Vector3.right, Vector3.forward, Vector3.up).Field(Vector2.one * (Half - 0.07f), Glass[ci]);
            p.Sign(ci, 1f, 0.002f);
            for (int k = 0; k < 4; k++)   // a line of its colour round its sides
            {
                var q = Quaternion.Euler(0, k * 90f, 0);
                p.On(q * new Vector3(0, 0.045f, Half + 0.004f), q * Vector3.right, Vector3.up, q * Vector3.forward).Rect(Vector2.zero, new Vector2(Half - 0.06f, 0.022f), 0f, Glass[ci] * 0.9f);
            }
            return _glass[ci] = p.Done("hot glass " + ci);
        }

        static Mesh? _rimMesh;

        /// <summary>The warm line round a called tile.</summary>
        static Mesh RimMesh()
        {
            var p = new Panel();
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0, k * 90f, 0);
                p.On(q * new Vector3(0, Top + 0.006f, Half - 0.036f), q * Vector3.right, q * Vector3.forward, Vector3.up).Rect(Vector2.zero, new Vector2(Half - 0.004f, 0.03f), 0f, new Color(1.9f, 1.45f, 0.75f));
            }
            return p.Done("hot rim");
        }

        static MeshRenderer Put(Transform t, string name, Mesh mesh, Material mat, bool shadow)
        {
            var g = new GameObject(name);
            g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        /// <summary>A tile as it's drawn: its colour, how lit it is.</summary>
        public sealed class Tile
        {
            public KinematicBody E = null!;
            public MeshRenderer? Glass, Rim;
            public int Col;
            /// <summary>Under the floor since it was made: its light comes on as it comes up.</summary>
            public bool Low;
            /// <summary>It goes with this call.</summary>
            public bool Going;
            public float P = 1f;
        }

        public readonly Dictionary<int, Tile> Tiles = new Dictionary<int, Tile>();
        readonly List<int> _gone = new List<int>();
        /// <summary>The colour called (-1 none), for how long it warns, and how long it has.</summary>
        public int Call { get; private set; } = -1;
        public float Secs { get; private set; } = 1f;
        public float Age { get; private set; }

        /// <summary>What's left of a tile's light when it's about to drop: its shape can still be made out, so nobody takes it for gone.</summary>
        public const float Ember = 0.4f;

        /// <summary>How much of its light a tile that's going still has, `age` into a warning of `secs`: evenly down to <see cref="Ember"/>.</summary>
        public static float Going(float age, float secs) => Mathf.Lerp(1f, Ember, Mathf.Pow(Mathf.Clamp01(age / Mathf.Max(secs, 0.05f)), 0.8f));

        /// <summary>Every drawn frame.</summary>
        public void Frame(IGame g, Transform mode, float dt)
        {
            if (!Build.Draws)
                return;
            Age += dt;
            int call = -2;
            float secs = 0f;
            foreach (var kv in g.Entities)
            {
                if (!(kv.Value is KinematicBody k) || !k.Valid)
                    continue;
                if (k.Data.TryGetValue("call", out var cv))
                {
                    call = (int)Core.Gd.GdVar.Int(cv);
                    if (k.Data.TryGetValue("secs", out var sv))
                        secs = (float)Core.Gd.GdVar.Float(sv);
                    Unplain(k);
                }
                else if (k.Data.TryGetValue("tile", out var tv) && !Tiles.ContainsKey(kv.Key))
                {
                    var t = new Tile { E = k, Col = Mathf.Clamp((int)Core.Gd.GdVar.Int(tv), 0, 5), Low = k.Position.Y < -1f };
                    t.Going = !t.Low && Call >= 0 && t.Col != Call;
                    t.P = t.Low ? 0f : 1f;
                    if (Body() is { } body)
                    {
                        Unplain(k);
                        Put(k.transform, "look", body, Mats.VertexLit(), true);
                        t.Glass = Put(k.transform, "look light", GlassOf(t.Col), Level(t.P), false);
                        t.Rim = Put(k.transform, "look light rim", _rimMesh != null ? _rimMesh : _rimMesh = RimMesh(), Level(1f), false);
                        t.Rim.enabled = false;
                    }
                    Tiles[kv.Key] = t;
                }
            }
            if (call != -2 && call != Call)   // (between one call's flags and the next there may be none: the last one holds)
            {
                Call = call;
                Age = 0f;
                Secs = secs;
                foreach (var t in Tiles.Values)
                    t.Going = call >= 0 && !t.Low && t.Col != call;
            }
            _gone.Clear();
            foreach (var kv in Tiles)
            {
                var t = kv.Value;
                if (!t.E.Valid)
                {
                    _gone.Add(kv.Key);
                    continue;
                }
                float y = (float)t.E.DrawnPosition.Y, up = -(float)R.BoardH * 0.5f;
                if (t.Low)
                {
                    t.P = Mathf.Clamp01((y + 2.6f) / (up + 2.6f));
                    t.Low = y < up - 0.01f;
                }
                else if (t.Going)
                    t.P = Mathf.Min(t.P, Going(Age, Secs) * Mathf.Clamp01(1f - (up - 0.1f - y) / 1.1f));   // (and out as it falls into the dark)
                else
                    t.P = Mathf.MoveTowards(t.P, 1f, dt * 1.6f);   // (the called ones simply stay lit)
                if (t.Glass != null && Level(t.P) is var want && t.Glass.sharedMaterial != want)
                    t.Glass.sharedMaterial = want;
            }
            foreach (var t in Tiles.Values)
                if (t.Rim != null)
                {
                    t.Rim.enabled = _on > 0f && t.Col == _shown && !t.Going && !t.Low;
                    if (t.Rim.enabled)
                        t.Rim.sharedMaterial = Level(_on);
                }
            foreach (int id in _gone)
                Tiles.Remove(id);
            Room(mode, dt);
        }

        /// <summary>The plain boxes it was made of aren't drawn.</summary>
        static void Unplain(KinematicBody k)
        {
            if (k.transform.childCount > 0 && k.transform.GetChild(0).name == "unplain")
                return;
            foreach (var r in k.GetComponentsInChildren<MeshRenderer>())
                if (!r.name.StartsWith("look light", System.StringComparison.Ordinal) && r.name != "look")
                    r.enabled = false;
            var g = new GameObject("unplain").transform;
            g.SetParent(k.transform, false);
            g.SetAsFirstSibling();
        }

        // ------------------------------------------------------------------ the club

        Transform? _room, _ball;
        MeshRenderer? _show;
        MeshFilter? _showMesh;
        static Mesh? _always, _idleMesh;
        static readonly Mesh?[] _shows = new Mesh?[6];
        int _shown = -1;
        float _on;

        const float Rim = 9.6f;
        static readonly (Vector3 At, float Yaw)[] Screens = { (new Vector3(-6.6f, 4.0f, 16.4f), -14f), (new Vector3(6.6f, 4.0f, 16.4f), 14f) };
        static readonly Vector2 Screen = new Vector2(3.1f, 2.1f);
        static Quaternion Facing(float yaw) => Quaternion.Euler(14f, yaw, 0);   // (its back is +z, a little downward: toward the floor)

        /// <summary>Places of the light panels in the floor round the pit: middle, and which way is up on them (outward).</summary>
        static IEnumerable<(Vector3 At, Vector3 Up)> Panels()
        {
            for (int side = 0; side < 4; side++)
                for (int i = -3; i <= 3; i++)
                {
                    var q = Quaternion.Euler(0, side * 90f, 0);
                    if (side == 0 && i == 0)
                        continue;   // (the DJ's desk)
                    yield return (q * new Vector3(i * 3.1f, 0.036f, Rim + 1.72f), q * Vector3.forward);
                }
        }

        static void Around(Panel p, Color c)   // the line along the pit's edge
        {
            for (int side = 0; side < 4; side++)
            {
                var q = Quaternion.Euler(0, side * 90f, 0);
                p.On(q * new Vector3(0, 0.036f, Rim + 0.1f), q * Vector3.right, q * Vector3.forward, Vector3.up).Rect(Vector2.zero, new Vector2(Rim + 0.14f, 0.045f), 0f, c);
            }
        }

        static Mesh ShowOf(int ci)
        {
            if (_shows[ci] is { } m && m != null)
                return m;
            var p = new Panel();
            foreach (var (at, yaw) in Screens)
            {
                var q = Facing(yaw);
                p.On(at + q * new Vector3(0, 0, -0.185f), q * Vector3.right, q * Vector3.up, q * Vector3.back).Field(Screen, Glass[ci] * 0.9f, 0.3f, 10);
                p.Sign(ci, 2.45f, 0.012f);
            }
            p.On(new Vector3(0, 2.96f, 12.178f), Vector3.right, Vector3.up, Vector3.back).Field(new Vector2(0.68f, 0.44f), Glass[ci], 0.4f);
            p.Sign(ci, 0.5f, 0.004f);
            foreach (var (at, up) in Panels())
            {
                p.On(at, Vector3.Cross(Vector3.up, up), up, Vector3.up).Field(Vector2.one * 0.76f, Glass[ci] * 0.9f);
                p.Sign(ci, 0.86f, 0.003f);
            }
            Around(p, Glass[ci] * 1.5f);
            return _shows[ci] = p.Done("hot call " + ci);
        }

        static Mesh IdleMesh()
        {
            var p = new Panel();
            var dim = new Color(0.06f, 0.055f, 0.085f);
            foreach (var (at, yaw) in Screens)
            {
                var q = Facing(yaw);
                p.On(at + q * new Vector3(0, 0, -0.165f), q * Vector3.right, q * Vector3.up, q * Vector3.back).Field(Screen, dim, 0.35f, 10);
            }
            p.On(new Vector3(0, 2.96f, 12.186f), Vector3.right, Vector3.up, Vector3.back).Field(new Vector2(0.68f, 0.44f), dim, 0.4f);
            foreach (var (at, up) in Panels())
                p.On(at - Vector3.up * 0.003f, Vector3.Cross(Vector3.up, up), up, Vector3.up).Field(Vector2.one * 0.76f, dim * 0.55f, 0.35f, 2);
            Around(p, new Color(0.42f, 0.36f, 0.5f));
            return p.Done("hot idle");
        }

        /// <summary>What always shines: the bar's shelves, the lamps on the stands, the pit's edge fading into the dark.</summary>
        static Mesh Always()
        {
            var p = new Panel();
            var amber = new Color(1.5f, 0.72f, 0.2f);
            for (int k = 0; k < 3; k++)
                p.On(new Vector3(0, 1.32f + k * 0.52f, -17.86f), Vector3.right, Vector3.up, Vector3.forward).Rect(Vector2.zero, new Vector2(4.9f, 0.018f), 0f, amber);
            p.On(new Vector3(0, 1.2f, -16.4f), Vector3.right, Vector3.up, Vector3.forward).Rect(Vector2.zero, new Vector2(5.4f, 0.02f), 0f, amber * 0.8f);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    for (int i = 0; i < 4; i++)
                    {
                        var (at, q) = Can(x, z, i);
                        p.On(at + q * new Vector3(0, 0, 0.17f), q * Vector3.right, q * Vector3.up, q * Vector3.forward).Rect(Vector2.zero, Vector2.one * 0.075f, 0f, i % 2 == 0 ? new Color(1.6f, 0.9f, 0.45f) : new Color(0.75f, 0.35f, 1.6f));
                    }
            return p.Done("hot lamps");
        }

        /// <summary>The spotlights on the four stands (the old flagpoles).</summary>
        static (Vector3 At, Quaternion Q) Can(float x, float z, int i)
        {
            var foot = new Vector3(x * (Rim + 1.2f), 0, z * (Rim + 1.2f));
            var inward = new Vector3(-x, 0, -z).normalized;
            var side = Vector3.Cross(Vector3.up, inward);
            var at = foot + Vector3.up * 4.72f + side * (i - 1.5f) * 0.42f;
            return (at, Quaternion.LookRotation(new Vector3(0, -1f, 0) * 5f + inward * (7f + i) - side * (i - 1.5f)));
        }

        static void Speakers(SetMesh m, Vector3 foot, float yaw)
        {
            m.At(foot, yaw);
            float y = 0f;
            foreach (var (h, r, two) in new[] { (1.15f, 0.42f, false), (1.15f, 0.42f, false), (0.95f, 0.2f, true) })
            {
                m.Box(new Vector3(0, y + h * 0.5f, 0), new Vector3(1.3f, h - 0.02f, 1.0f), Black * 1.6f, 0.04f);
                m.Box(new Vector3(0, y + h * 0.5f, -0.5f), new Vector3(1.16f, h - 0.14f, 0.03f), Dark, 0.01f);
                var keep = m.M;
                foreach (float x in two ? new[] { -0.3f, 0.3f } : new[] { 0f })
                {
                    m.M = keep * Matrix4x4.TRS(new Vector3(x, y + h * 0.5f, -0.51f), Quaternion.Euler(-90f, 0, 0), Vector3.one);
                    m.Turn(Vector3.zero, new[] { (r, 0f, Steel), (r, 0.03f, Steel), (r * 0.88f, 0.035f, Black), (r * 0.36f, -0.03f, Dark * 1.5f), (r * 0.3f, 0.0f, Dark * 1.8f), (0f, 0.02f, Dark * 1.8f) }, 22);
                }
                m.M = keep;
                foreach (float x in new[] { -0.6f, 0.6f })
                    m.Box(new Vector3(x, y + h - 0.06f, -0.45f), new Vector3(0.09f, 0.09f, 0.12f), Steel, 0.01f);
                y += h;
            }
        }

        static void Chain(SetMesh m, Vector3 a, Vector3 b)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a, b) / 0.16f));
            for (int i = 0; i < n; i++)
                m.Bar(Vector3.Lerp(a, b, i / (float)n), Vector3.Lerp(a, b, (i + 1.1f) / n), i % 2 == 0 ? 0.05f : 0.028f, Steel);
        }

        static SetMesh Furniture()
        {
            var rng = new System.Random(5);
            var m = new SetMesh();
            // the screens: a steel box each, hung on chains from a truss
            m.At(Vector3.zero);
            foreach (float dy in new[] { 0f, 0.42f })
                foreach (float dz in new[] { -0.2f, 0.2f })
                    m.Bar(new Vector3(-11.5f, 7.3f + dy, 16.9f + dz), new Vector3(11.5f, 7.3f + dy, 16.9f + dz), 0.06f, Steel);
            for (int i = 0; i < 23; i++)
                foreach (float dz in new[] { -0.2f, 0.2f })
                    m.Bar(new Vector3(-11.5f + i, 7.3f + (i % 2) * 0.42f, 16.9f + dz), new Vector3(-10.5f + i, 7.3f + ((i + 1) % 2) * 0.42f, 16.9f + dz), 0.035f, Steel);
            foreach (var (at, yaw) in Screens)
            {
                var q = Facing(yaw);
                m.M = Matrix4x4.TRS(at, q, Vector3.one);
                m.Box(new Vector3(0, 0, 0.02f), new Vector3(Screen.x * 2f + 0.3f, Screen.y * 2f + 0.3f, 0.34f), Black * 1.5f, 0.05f);
                foreach (float s in new[] { -1f, 1f })
                {
                    m.Box(new Vector3(0, s * (Screen.y + 0.08f), -0.17f), new Vector3(Screen.x * 2f + 0.32f, 0.15f, 0.08f), Steel, 0.02f);
                    m.Box(new Vector3(s * (Screen.x + 0.08f), 0, -0.17f), new Vector3(0.15f, Screen.y * 2f + 0.02f, 0.08f), Steel, 0.02f);
                }
                m.At(Vector3.zero);
                foreach (float s in new[] { -1f, 1f })
                {
                    var hook = at + q * new Vector3(s * 2.4f, Screen.y + 0.15f, 0);
                    Chain(m, hook, new Vector3(hook.x, 7.3f, 16.9f));
                    Chain(m, new Vector3(hook.x, 7.72f, 16.9f), new Vector3(hook.x, 8.9f, 16.9f));
                }
            }
            // the DJ's desk, on the solid that's there: 1.5 wide, 2.46 high, a back to 3.45
            m.At(new Vector3(0, 0, Rim + 2.2f));
            m.Box(new Vector3(0, 1.2f, -0.055f), new Vector3(1.5f, 2.4f, 1.1f), Dark, 0.04f);
            for (int i = 0; i < 9; i++)
                m.Box(new Vector3(0, 0.3f + i * 0.2f, -0.615f), new Vector3(1.26f, 0.09f, 0.02f), i % 2 == 0 ? Steel : Steel * 0.7f, 0.008f);
            foreach (float s in new[] { -1f, 1f })
                m.Box(new Vector3(s * 0.69f, 1.2f, -0.62f), new Vector3(0.07f, 2.36f, 0.04f), Brass, 0.012f);
            m.Box(new Vector3(0, 2.42f, -0.03f), new Vector3(1.56f, 0.09f, 1.16f), Walnut, 0.02f);
            m.Box(new Vector3(0, 2.95f, 0.45f), new Vector3(1.5f, 1.0f, 0.11f), Black * 1.5f, 0.02f);
            foreach (float s in new[] { -1f, 1f })   // two turntables, a mixer between
            {
                m.Box(new Vector3(s * 0.48f, 2.5f, -0.1f), new Vector3(0.5f, 0.07f, 0.44f), Steel, 0.015f);
                m.Turn(new Vector3(s * 0.48f - 0.04f, 2.535f, -0.1f), new[] { (0.19f, 0f, Chrome), (0.19f, 0.018f, Chrome), (0.18f, 0.022f, Black), (0.06f, 0.024f, Black), (0.058f, 0.026f, Hide * 1.8f), (0.012f, 0.026f, Hide * 1.8f), (0.012f, 0.045f, Chrome), (0f, 0.045f, Chrome) }, 24);
                m.Bar(new Vector3(s * 0.48f + 0.19f, 2.57f, 0.06f), new Vector3(s * 0.48f + 0.06f, 2.57f, -0.16f), 0.016f, Chrome);
            }
            m.Box(new Vector3(0, 2.51f, -0.1f), new Vector3(0.34f, 0.09f, 0.42f), Black * 2f, 0.015f);
            for (int i = 0; i < 9; i++)
                m.Turn(new Vector3(-0.1f + i % 3 * 0.1f, 2.555f, -0.22f + i / 3 * 0.11f), new[] { (0.022f, 0f, Chrome), (0.018f, 0.03f, Chrome), (0f, 0.03f, Chrome) }, 8);
            // speakers: beside the screens, and behind the two corners by the bar
            foreach (float s in new[] { -1f, 1f })
            {
                Speakers(m, new Vector3(s * 11.6f, 0, 15.4f), s * 24f);
                Speakers(m, new Vector3(s * 13.1f, 0, 14.6f), s * 24f);
                Speakers(m, new Vector3(s * 14.6f, 0, -14.6f), 180f - s * 45f);
            }
            // four stands with spotlights (the poles are solid)
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                {
                    m.At(new Vector3(x * (Rim + 1.2f), 0, z * (Rim + 1.2f)));
                    m.Turn(Vector3.zero, new[] { (0.34f, 0f, Dark), (0.34f, 0.04f, Dark), (0.09f, 0.07f, Dark * 1.6f), (0.09f, 2.4f, Dark * 1.6f), (0.075f, 2.42f, Chrome), (0.075f, 5f, Chrome), (0f, 5.02f, Chrome) }, 14);
                    m.At(Vector3.zero);
                    m.Bar(Can(x, z, 0).At + Vector3.up * 0.2f, Can(x, z, 3).At + Vector3.up * 0.2f, 0.06f, Steel);
                    for (int i = 0; i < 4; i++)
                    {
                        var (at, q) = Can(x, z, i);
                        m.Bar(at + Vector3.up * 0.2f, at, 0.03f, Steel);
                        m.M = Matrix4x4.TRS(at, q * Quaternion.Euler(90f, 0, 0), Vector3.one);
                        m.Turn(Vector3.zero, new[] { (0f, -0.16f, Black), (0.07f, -0.15f, Black * 2f), (0.1f, -0.05f, Black * 2f), (0.1f, 0.16f, Black * 2f), (0.085f, 0.165f, Black) }, 12);
                    }
                }
            // the light panels' frames in the floor
            m.At(Vector3.zero);
            foreach (var (at, _) in Panels())
                m.Box(new Vector3(at.x, 0.012f, at.z), new Vector3(1.66f, 0.036f, 1.66f), Dark * 1.4f, 0.012f);
            // brass rails on the two long sides, a step back from the light panels
            m.At(Vector3.zero);
            foreach (float x in new[] { -RailAt, RailAt })
            {
                m.Bar(new Vector3(x, 1.06f, -9.6f), new Vector3(x, 1.06f, 9.6f), 0.07f, Brass, 0.02f);
                m.Bar(new Vector3(x, 0.55f, -9.6f), new Vector3(x, 0.55f, 9.6f), 0.035f, Brass, 0.01f);
                for (int i = 0; i <= 8; i++)
                    m.Turn(new Vector3(x, 0, -9.6f + i * 2.4f), new[] { (0.12f, 0f, Brass), (0.12f, 0.02f, Brass), (0.035f, 0.04f, Brass), (0.035f, 1.08f, Brass), (0.055f, 1.1f, Brass), (0f, 1.15f, Brass) }, 10);
            }
            Bar(m, rng);
            return m;
        }

        /// <summary>Where the dropped watch from: a bar behind their floor, bottles, stools, a brass rail.</summary>
        static void Bar(SetMesh m, System.Random rng)
        {
            float Rnd(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            var bottles = new[] { new Color(0.1f, 0.3f, 0.13f), new Color(0.5f, 0.22f, 0.04f), new Color(0.42f, 0.47f, 0.5f), new Color(0.4f, 0.05f, 0.045f), new Color(0.62f, 0.45f, 0.12f) };
            void Bottle(Vector3 at, float k)
            {
                var c = bottles[rng.Next(bottles.Length)];
                float r = Rnd(0.036f, 0.055f) * k, h = Rnd(0.27f, 0.38f) * k;
                m.Turn(at, new[] { (r, 0f, c), (r, h * 0.22f, c), (r * 1.03f, h * 0.23f, new Color(0.7f, 0.66f, 0.55f)), (r * 1.03f, h * 0.48f, c), (r, h * 0.62f, c), (r * 0.36f, h * 0.78f, c), (r * 0.36f, h, c * 0.5f), (0f, h, c * 0.5f) }, 9);
            }
            m.At(new Vector3(0, 0, -16.75f));
            m.Box(new Vector3(0, 0.6f, 0), new Vector3(11f, 1.2f, 0.6f), Walnut, 0.03f);
            for (int i = 0; i < 10; i++)
                m.Box(new Vector3(-4.95f + i * 1.1f, 0.66f, 0.31f), new Vector3(1.0f, 0.86f, 0.08f), Hide, 0.05f);
            m.Box(new Vector3(0, 1.26f, 0.04f), new Vector3(11.3f, 0.1f, 0.86f), Walnut * 1.5f, 0.03f);
            m.Bar(new Vector3(-5.5f, 0.34f, 0.5f), new Vector3(5.5f, 0.34f, 0.5f), 0.05f, Brass, 0.015f);
            m.Bar(new Vector3(-5.6f, 1.2f, 0.5f), new Vector3(5.6f, 1.2f, 0.5f), 0.045f, Brass, 0.012f);
            for (int i = 0; i < 6; i++)
                foreach (float y in new[] { 0.34f, 1.2f })
                    m.Bar(new Vector3(-5f + i * 2f, y, 0.3f), new Vector3(-5f + i * 2f, y, 0.5f), 0.035f, Brass);
            for (int i = 0; i < 15; i++)
            {
                float x = -5.1f + i * 0.72f + Rnd(-0.15f, 0.15f);
                if (i % 3 == 0)
                    Bottle(new Vector3(x, 1.31f, Rnd(-0.15f, 0.1f)), 1.1f);
                else
                    m.Turn(new Vector3(x, 1.31f, Rnd(-0.1f, 0.25f)), new[] { (0.036f, 0f, Chrome), (0.042f, 0.06f, new Color(0.6f, 0.35f, 0.08f)), (0.045f, 0.1f, Chrome), (0.04f, 0.1f, Chrome), (0f, 0.055f, new Color(0.5f, 0.27f, 0.05f)) }, 10);
            }
            // the shelves behind it
            m.At(new Vector3(0, 0, -18.05f));
            m.Box(new Vector3(0, 1.45f, -0.12f), new Vector3(10.6f, 2.9f, 0.14f), Walnut * 0.8f, 0.03f);
            for (int k = 0; k < 3; k++)
            {
                float y = 1.27f + k * 0.52f;
                m.Box(new Vector3(0, y, 0.06f), new Vector3(10.2f, 0.05f, 0.3f), Walnut * 1.6f, 0.012f);
                for (int i = 0; i < 40; i++)
                    if (rng.NextDouble() < 0.88)
                        Bottle(new Vector3(-4.9f + i * 0.25f, y + 0.025f, 0.05f), 1f);
            }
            // stools
            for (int i = 0; i < 7; i++)
            {
                m.At(new Vector3(-4.5f + i * 1.5f, 0.25f, -15.78f), Rnd(-20f, 20f));
                m.Turn(Vector3.zero, new[] { (0.24f, 0f, Chrome), (0.23f, 0.03f, Chrome), (0.05f, 0.06f, Chrome), (0.04f, 0.66f, Chrome), (0.17f, 0.68f, Chrome), (0.21f, 0.7f, Hide), (0.22f, 0.76f, Hide), (0.19f, 0.8f, Hide * 1.2f), (0f, 0.81f, Hide * 1.2f) }, 16);
            }
        }

        // ------------------------------------------------------------------ people watching, and light that wanders

        static readonly string[] Poses = { "leans", "drinks", "sits" };
        static readonly Mesh?[] _people = new Mesh?[3 * 3];

        /// <summary>Somebody in the half dark, facing +z: leaning on a rail, standing with a glass, or on a stool.</summary>
        static Mesh? Guest(int pose, int look)
        {
            ref var had = ref _people[pose * 3 + look];
            if (had != null)
                return had;
            var m = new SetMesh();
            var cloth = new[] { new Color(0.24f, 0.2f, 0.32f), new Color(0.42f, 0.13f, 0.14f), new Color(0.17f, 0.3f, 0.38f) }[look];
            var legs = new Color(0.12f, 0.12f, 0.16f);
            var skin = new[] { new Color(0.7f, 0.45f, 0.33f), new Color(0.36f, 0.21f, 0.14f), new Color(0.8f, 0.56f, 0.43f) }[look];
            var hair = new[] { new Color(0.1f, 0.06f, 0.05f), new Color(0.05f, 0.05f, 0.055f), new Color(0.5f, 0.27f, 0.09f) }[look];
            bool sits = pose == 2;
            float hip = sits ? 0.86f : 0.9f, lean = pose == 0 ? 0.2f : 0.05f;
            void Limb(Vector3 a, Vector3 b, float r0, float r1, Color c)
            {
                m.M = Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, b - a), Vector3.one);
                float l = Vector3.Distance(a, b);
                m.Turn(Vector3.zero, new[] { (0f, -r0 * 0.6f, c), (r0 * 0.8f, -r0 * 0.3f, c), (r0, 0f, c), (r1, l, c), (r1 * 0.7f, l + r1 * 0.5f, c), (0f, l + r1 * 0.7f, c) }, 9);
                m.M = Matrix4x4.identity;
            }
            foreach (float s in new[] { -1f, 1f })
            {
                var h = new Vector3(s * 0.1f, hip, 0);
                var knee = sits ? new Vector3(s * 0.13f, 0.84f, 0.42f) : new Vector3(s * 0.12f, 0.47f, 0.03f);
                var foot = sits ? new Vector3(s * 0.12f, 0.36f, 0.34f) : new Vector3(s * 0.13f, 0.07f, s * 0.04f);
                Limb(h, knee, 0.095f, 0.066f, legs);
                Limb(knee, foot, 0.062f, 0.045f, legs);
                m.Box(foot + new Vector3(0, -0.02f, 0.06f), new Vector3(0.1f, 0.09f, 0.26f), Black, 0.03f);
            }
            var chest = new Vector3(0, hip + 0.46f, lean);
            m.M = Matrix4x4.TRS(new Vector3(0, hip - 0.06f, 0), Quaternion.FromToRotation(Vector3.up, chest - new Vector3(0, hip - 0.06f, 0)), new Vector3(1.25f, 1f, 0.8f));
            m.Turn(Vector3.zero, new[] { (0f, 0f, cloth), (0.13f, 0.02f, cloth), (0.135f, 0.12f, cloth), (0.125f, 0.24f, cloth), (0.16f, 0.42f, cloth), (0.165f, 0.5f, cloth), (0.11f, 0.58f, cloth), (0.05f, 0.61f, skin), (0.05f, 0.68f, skin), (0f, 0.68f, skin) }, 14);
            m.M = Matrix4x4.identity;
            var head = chest + new Vector3(0, 0.29f, 0.04f + lean * 0.3f);
            void Ball(Vector3 at, float r, float tall, Color c)
            {
                var p = new List<(float, float, Color)>();
                for (int i = 0; i <= 8; i++)
                {
                    float a = -Mathf.PI * 0.5f + Mathf.PI * i / 8f;
                    p.Add((Mathf.Max(0f, Mathf.Cos(a) * r), Mathf.Sin(a) * r * tall, c));
                }
                m.Turn(at, p, 14);
            }
            Ball(head, 0.105f, 1.22f, skin);
            Ball(head + new Vector3(0, 0.035f, -0.028f), 0.118f, look == 1 ? 1.05f : 1.2f, hair);
            if (look == 2)
                Limb(head + new Vector3(0, -0.02f, -0.07f), head + new Vector3(0, -0.34f, -0.1f), 0.09f, 0.06f, hair);
            foreach (float s in new[] { -1f, 1f })
            {
                var sh = chest + new Vector3(s * 0.2f, 0.03f, 0);
                bool glass = pose != 0 && s > 0f;
                var elbow = pose == 0 ? new Vector3(s * 0.27f, 1.1f, 0.34f) : glass ? sh + new Vector3(0.05f, -0.26f, 0.08f) : sh + new Vector3(s * 0.07f, -0.29f, -0.02f);
                var hand = pose == 0 ? new Vector3(s * 0.06f, 1.12f, 0.5f) : glass ? elbow + new Vector3(-0.05f, 0.1f, 0.24f) : elbow + new Vector3(-s * 0.03f, -0.22f, sits ? 0.2f : 0.08f);
                Limb(sh, elbow, 0.056f, 0.044f, cloth);
                Limb(elbow, hand, 0.043f, 0.034f, look == 1 ? cloth : skin);
                if (glass)
                    m.Turn(hand + new Vector3(0, -0.02f, 0.05f), new[] { (0.028f, 0f, Chrome), (0.034f, 0.06f, new Color(0.6f, 0.32f, 0.07f)), (0.036f, 0.11f, Chrome), (0f, 0.09f, new Color(0.5f, 0.27f, 0.05f)) }, 9);
            }
            return had = Take(m, "guest " + Poses[pose] + look);
        }

        const float RailAt = 16.6f;
        readonly List<(Transform T, Quaternion Q, float At)> _guests = new List<(Transform, Quaternion, float)>();
        readonly List<Light> _wander = new List<Light>();
        readonly List<Transform> _bars = new List<Transform>(), _beams = new List<Transform>(), _fog = new List<Transform>();

        const float PerBeat = 60f / 118f;
        /// <summary>The club's beat, 1 on it, falling to 0 before the next (Reduce flashing: always the same).</summary>
        static float Kick(float now) => SmuckoDome.Game.Feel.Flashing.Reduced ? 0.5f : Mathf.Pow(1f - Mathf.Repeat(now / PerBeat, 1f), 1.6f);

        /// <summary>The level meters on the two screens, the beams over the stage and the long sides, fog low over the floor.</summary>
        void Show()
        {
            var bar = new Panel();
            bar.On(Vector3.zero, Vector3.right, Vector3.up, Vector3.back).Rect(new Vector2(0, 0.5f), new Vector2(0.15f, 0.5f), 0f, new Color(0.2f, 0.17f, 0.32f));
            _barMesh ??= bar.Done("hot meter");
            foreach (var (at, yaw) in Screens)
                for (int i = 0; i < 12; i++)
                {
                    var t = Put(_room!, "meter", _barMesh, Level(1f), false).transform;
                    var q = Facing(yaw);
                    t.localPosition = at + q * new Vector3((i - 5.5f) * 0.44f, -1.7f, -0.171f);
                    t.localRotation = q;
                    _bars.Add(t);
                }
            var air = Mats.VertexUnlit(Color.white, "club air");
            var cols = new[] { new Color(1f, 0.16f, 0.5f), new Color(0.12f, 0.7f, 1f), new Color(1f, 0.55f, 0.15f), new Color(0.5f, 0.22f, 1f) };
            for (int i = 0; i < 10; i++)   // four over the stage, three over either long side: they never cross the tiles
            {
                var m = new SetMesh();
                var c = cols[i % 4];
                const int n = 18;
                for (int k = 0; k < n; k++)
                {
                    float a = Mathf.PI * 2f * k / n, b = Mathf.PI * 2f * (k + 1) / n;
                    Vector3 P(float an, float r, float z) => new Vector3(Mathf.Cos(an) * r, Mathf.Sin(an) * r, z);
                    m.Fade(P(a, 0.1f, 0), P(b, 0.1f, 0), P(b, 1.25f, 9.5f), P(a, 1.25f, 9.5f), new Color(c.r, c.g, c.b, 0.2f), new Color(c.r, c.g, c.b, 0f));
                }
                if (m.Done(_room!, "beam", air, false) is not { } g)
                    continue;
                g.transform.localPosition = i < 4 ? new Vector3(-7.5f + i * 5f, 7.4f, 17.4f) : new Vector3(i < 7 ? -17.6f : 17.6f, 8f, -7f + (i - 4) % 3 * 7f);
                _beams.Add(g.transform);
            }
            for (int i = 0; i < 12; i++)
            {
                var m = new SetMesh();
                var mid = new Color(0.42f, 0.36f, 0.6f, 0.085f);
                for (int k = 0; k < 20; k++)
                {
                    float a = Mathf.PI * 2f * k / 20f, b = Mathf.PI * 2f * (k + 1) / 20f;
                    Vector3 P(float an, float r) => new Vector3(Mathf.Cos(an) * r, 0, Mathf.Sin(an) * r);
                    m.Fade(Vector3.zero, Vector3.zero + P(a, 0.01f), P(b, 2.6f), P(a, 2.6f), mid, new Color(mid.r, mid.g, mid.b, 0f));
                }
                if (m.Done(_room!, "club fog", air, false) is { } g)
                    _fog.Add(g.transform);
            }
        }
        static Mesh? _barMesh;

        void People()
        {
            void One(int pose, int look, Vector3 at, float yaw)
            {
                if (Guest(pose, look) is not { } mesh)
                    return;
                var t = Put(_room!, "guest", mesh, Mats.VertexLit(), true).transform;
                t.localPosition = at;
                t.localRotation = Quaternion.Euler(0, yaw, 0);
                _guests.Add((t, t.localRotation, _guests.Count * 2.4f));
            }
            // along the rails on both long sides, looking at the floor
            float[] left = { -7.1f, -6.2f, -1.4f, 3.6f, 4.5f, 8.2f }, right = { -8.0f, -3.1f, -2.2f, 1.7f, 6.4f, 7.3f };
            for (int i = 0; i < 6; i++)
            {
                One(i % 3 == 2 ? 1 : 0, i % 3, new Vector3(-RailAt - (i % 3 == 2 ? 0.75f : 0.48f), 0, left[i]), 90f + (i * 53 % 24) - 12f);
                One(i % 3 == 1 ? 1 : 0, (i + 1) % 3, new Vector3(RailAt + (i % 3 == 1 ? 0.75f : 0.48f), 0, right[i]), -90f + (i * 37 % 24) - 12f);
            }
            // at the bar: on three of its stools and beside it
            One(2, 0, new Vector3(-3f, 0.25f, -15.8f), 14f);
            One(2, 2, new Vector3(0f, 0.25f, -15.8f), -10f);
            One(2, 1, new Vector3(3f, 0.25f, -15.8f), -26f);
            One(1, 1, new Vector3(-6.9f, 0, -16.2f), 40f);
            One(1, 2, new Vector3(6.8f, 0, -16.4f), -34f);
            // four lamps whose light wanders over the floor round the pit
            foreach (var c in new[] { new Color(1f, 0.55f, 0.18f), new Color(0.2f, 0.7f, 0.75f), new Color(0.75f, 0.3f, 0.85f), new Color(1f, 0.55f, 0.18f) })
            {
                var l = new GameObject("wandering light").AddComponent<Light>();
                l.transform.SetParent(_room, false);
                l.type = LightType.Spot;
                l.color = c;
                l.range = 16f;
                l.intensity = 190f;
                l.spotAngle = 46f;
                l.innerSpotAngle = 14f;
                l.shadows = LightShadows.None;
                _wander.Add(l);
            }
        }

        void Slow()
        {
            float now = Time.time;
            bool calm = SmuckoDome.Game.Feel.Flashing.Reduced;
            float kick = Kick(now);
            for (int i = 0; i < _guests.Count; i++)   // (they shift their weight; most of them nod along)
            {
                var (t, q, at) = _guests[i];
                float nod = calm || i % 3 == 1 ? 0f : kick;
                t.localRotation = q * Quaternion.Euler(Mathf.Sin(now * 0.9f + at) * 0.8f + nod * 2.2f, Mathf.Sin(now * 0.37f + at * 1.7f) * 5f, Mathf.Sin(now * 0.7f + at * 0.6f) * 1.2f);
            }
            for (int i = 0; i < _bars.Count; i++)
            {
                int k = i % 12;
                float h = 0.7f + 0.5f * Mathf.Abs(Mathf.Sin(k * 1.7f + 0.6f)) + 0.35f * Mathf.Abs(Mathf.Cos(k * 0.9f));
                if (!calm)
                    h = h * (0.55f + 0.35f * Mathf.PerlinNoise(now * 1.9f, k * 0.83f)) + kick * (1.5f - k * 0.09f);
                _bars[i].localScale = new Vector3(1f, h, 1f);
            }
            float sweep = now * (calm ? 0.12f : 0.75f);
            for (int i = 0; i < _beams.Count; i++)
            {
                float side = Mathf.Sin(sweep + i * 0.9f), tip = Mathf.Sin(sweep * 0.63f + i * 1.7f);
                var to = i < 4 ? new Vector3(side * 0.75f, -1f, -0.12f + tip * 0.2f) : new Vector3(tip * 0.14f, -1f, side * 0.7f);
                _beams[i].localRotation = Quaternion.LookRotation(to);
            }
            for (int i = 0; i < _fog.Count; i++)   // (drifting round the pit, a hand above the floor)
            {
                float a = now * 0.035f + i * Mathf.PI / 6f;
                var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                p *= (13.4f + i % 3 * 1.3f) / Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
                _fog[i].localPosition = p + Vector3.up * (0.16f + i % 4 * 0.05f);
                _fog[i].localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(now * 0.2f + i));
            }
            for (int i = 0; i < _wander.Count; i++)
            {
                _wander[i].intensity = 190f * (0.7f + 0.6f * kick);
                float a = now * (calm ? 0.07f : 0.3f) + i * Mathf.PI * 0.5f;
                var to = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                to *= 14.6f / Mathf.Max(Mathf.Abs(to.x), Mathf.Abs(to.z));   // (round the square, never into the pit)
                var from = to * 1.12f + Vector3.up * 7.6f;
                _wander[i].transform.SetLocalPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.forward));
            }
        }

        void Room(Transform mode, float dt)
        {
            if (_room == null)
            {
                _room = new GameObject("hot tiles club").transform;
                _room.SetParent(mode, false);
                foreach (var r in mode.GetComponentsInChildren<MeshRenderer>())
                    if (r.name == "water")   // (the dark over the pit's floor: no light on it, no sheen)
                        r.sharedMaterial = Mats.Unlit(new Color(0.002f, 0.0015f, 0.004f, 0.93f), "pit dark");
                Furniture().Done(_room, "club");
                People();
                Show();
                Put(_room, "club lamps", _always != null ? _always : _always = Always(), Level(1f), false);
                Put(_room, "screens idle", _idleMesh != null ? _idleMesh : _idleMesh = IdleMesh(), Level(1f), false);
                _show = Put(_room, "screens", ShowOf(0), Level(0f), false);
                _showMesh = _show.GetComponent<MeshFilter>();
                _show.enabled = false;
                // the mirror ball over the DJ, turning slowly
                _ball = new GameObject("mirror ball").transform;
                _ball.SetParent(_room, false);
                _ball.localPosition = new Vector3(0, 5.9f, 14.2f);
                var b = new SetMesh();
                var rng = new System.Random(9);
                const int rows = 16, cols = 30;
                Vector3 P(int i, int j)
                {
                    float a = -Mathf.PI * 0.5f + Mathf.PI * i / rows, o = Mathf.PI * 2f * j / cols;
                    return new Vector3(Mathf.Cos(a) * Mathf.Cos(o), Mathf.Sin(a), Mathf.Cos(a) * Mathf.Sin(o)) * 0.75f;
                }
                for (int i = 0; i < rows; i++)
                    for (int j = 0; j < cols; j++)   // (little mirrors: each shows something else of the room)
                    {
                        float v = 0.12f + 0.75f * (float)(rng.NextDouble() * rng.NextDouble());
                        b.Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), (P(i, j) + P(i + 1, j + 1)).normalized, Color.Lerp(new Color(v, v, v * 1.05f), new Color(v, v * 0.6f, v * 1.1f), (float)rng.NextDouble()));
                    }
                b.Bar(new Vector3(0, 0.72f, 0), new Vector3(0, 3f, 0), 0.035f, Steel);
                b.Done(_ball, "mirror ball");
            }
            Slow();
            if (_ball != null)
                _ball.localRotation = Quaternion.Euler(0, Time.time * 7f % 360f, 0);
            if (_show == null || _showMesh == null)
                return;
            if (Call >= 0 && Call != _shown)
            {
                _shown = Call;
                _on = 0f;
                _showMesh.sharedMesh = ShowOf(Call);
            }
            _on = Mathf.MoveTowards(_on, Call >= 0 ? 1f : 0f, dt / (Call >= 0 ? 0.35f : 0.6f));
            _show.enabled = _on > 0f;
            _show.sharedMaterial = Level(0.4f + 0.6f * _on);   // (from what stood there before, not from black)
        }
    }
}
