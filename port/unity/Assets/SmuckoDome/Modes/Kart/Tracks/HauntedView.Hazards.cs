using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Ghoul Manor's hazards and its witching hour on the screen: every piece is where <see cref="ManorMotion"/> (Core's hazard
    /// shapes) says at the race clock, each drawn frame. Each shows where it will hit while it warns (a glowing outline of its reach,
    /// green), fills that while it hits, and goes.
    /// </summary>
    public sealed partial class HauntedView
    {
        static readonly int EmitId = Shader.PropertyToID("_EmissionColor"), BaseId = Shader.PropertyToID("_BaseColor");
        Material _flame = null!, _eye = null!, _bone = null!, _brass = null!, _ghost = null!, _wraith = null!, _warnM = null!, _soil = null!;
        readonly List<(Renderer R, float Ph)> _flames = new List<(Renderer, float)>();
        readonly List<Renderer> _skullEyes = new List<Renderer>();
        MaterialPropertyBlock? _mpb;
        double _t0;

        /// <summary>One hazard's looks: its body (moved as a whole), its parts, its outline on the floor.</summary>
        sealed class Haunt
        {
            public KartHazard H = null!;
            public Transform Body = null!;
            public Renderer? Mark;
            public readonly List<Transform> Bits = new List<Transform>();
            public readonly List<Renderer> Skins = new List<Renderer>();
            public LineRenderer? Chain;
            public double Y;
        }

        readonly List<Haunt> _haunts = new List<Haunt>();

        void HazardMaterials()
        {
            _mpb = new MaterialPropertyBlock();
            _flame = Mats.Glowing(new Color(0.8f, 0.4f, 0.1f), new Color(2.4f, 1.2f, 0.35f), "manor_flame");
            _eye = Mats.Glowing(new Color(0.1f, 0.1f, 0.08f), new Color(0.3f, 0.26f, 0.12f), "manor_eye");
            _bone = Mats.Lit(new Color(0.86f, 0.8f, 0.68f), "manor_bone");
            _brass = Mats.Lit(new Color(0.55f, 0.36f, 0.18f), "manor_brass");
            _brass.SetFloat("_Metallic", 0.6f);
            _brass.SetFloat("_Smoothness", 0.55f);
            _ghost = Mats.Unlit(new Color(0.62f, 0.95f, 1f, 0.7f), "manor_ghost");
            _wraith = Mats.Unlit(new Color(0.35f, 1f, 0.45f, 0.75f), "manor_wraith");
            _warnM = Mats.Glowing(new Color(0.05f, 0.12f, 0.05f), new Color(0.35f, 1.7f, 0.4f), "manor_warn");
            _soil = Rock(new Color(0.3f, 0.22f, 0.17f), "manor_soil");
        }

        Transform Node(string name, Transform? parent = null)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent != null ? parent : Root, false);
            return g;
        }

        void HazardLooks()
        {
            foreach (var h in T.Hazards)
            {
                var o = new Haunt { H = h, Body = Node("haunt " + h.Id) };
                o.Y = -Depth(h.Pos(0.0));
                Outline(o);
                switch (h.Id)
                {
                    case "door": DoorLook(o); break;
                    case "ghost": Spook(o, _ghost, 2.6f); break;
                    case "wraith": Spook(o, _wraith, 3.2f); break;
                    case "chandelier":
                        LustreBody(o.Body, (float)h.R);
                        o.Chain = Rope(o.Body, 0.14f);
                        break;
                    case "vine": Snapper(o); break;
                    case "hand": HandLook(o); break;
                    case "coffin": Coffin(o); break;
                    case "arms": Arms(o); break;
                    case "cart": Cart(o); break;
                    case "skulls": Skulls(o); break;
                    case "censer": Censer(o); break;
                    case "books": Books(o); break;
                }
                _haunts.Add(o);
            }
        }

        double Depth(Vec2 p)
        {
            var (d, s) = T.DipAt(p);
            return d != null ? d.DepthAt(s) : 0.0;
        }

        /// <summary>Its reach on the floor: a ring, or a frame round the box (a door: the quarter it sweeps is its own leaf's to show).</summary>
        void Outline(Haunt o)
        {
            var h = o.H;
            if (h.Id == "door" || h.Id == "ghost" || h.Id == "coffin" || h.Id == "cart" || h.Id == "censer")
            {   // (they cross: the whole strip they sweep, or nothing for a door)
                if (h.Id == "door")
                    return;
                var d = Vec2.Normalize(h.B - h.A);
                var n = new Vec2(-d.Y, d.X) * (float)h.R;
                float len = Math.Min(Vec2.Distance(h.A, h.B), (float)(W + 1.0));
                var mid = (h.A + h.B) * 0.5f;
                Vec2 a = mid - d * len * 0.5f, b = mid + d * len * 0.5f;
                var strip = new RockMesh();
                foreach (float s in new[] { -1f, 1f })
                    strip.Quad(U(a + n * s), U(b + n * s), U(b + n * s * 0.86f), U(a + n * s * 0.86f), Vector3.up);
                o.Mark = strip.Commit(Root, "warning", _warnM, false)!.GetComponent<Renderer>();
                o.Mark.transform.localPosition = Vector3.up * (float)(o.Y + 0.085);
                return;
            }
            var m = new RockMesh();
            if (h.R > 0.0)
                o.Mark = RockMesh.Put(Root, "warning", _ringMesh ??= RockMesh.Ring(0.88f), _warnM, false)!.GetComponent<Renderer>();
            else
            {
                float l = (float)h.HalfL, w = (float)h.HalfW;
                var c = new[] { new Vector3(-w, 0, -l), new Vector3(w, 0, -l), new Vector3(w, 0, l), new Vector3(-w, 0, l) };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = c[i], q = c[(i + 1) % 4];
                    m.Quad(p, q, q * (1f - 0.24f / w), p * (1f - 0.24f / w), Vector3.up);
                }
                o.Mark = m.Commit(Root, "warning", _warnM, false)!.GetComponent<Renderer>();
                o.Mark.transform.localRotation = Along(h.Dir);
            }
        }

        Mesh? _ringMesh;

        /// <summary>Turns +z along the ground direction d.</summary>
        static Quaternion Along(Vec2 d) => Quaternion.LookRotation(U(d) - U(Vec2.Zero), Vector3.up);

        LineRenderer Rope(Transform parent, float w)
        {
            var l = Node("chain", parent).gameObject.AddComponent<LineRenderer>();
            l.sharedMaterial = _iron;
            l.widthMultiplier = w;
            l.positionCount = 2;
            l.useWorldSpace = true;
            l.shadowCastingMode = ShadowCastingMode.Off;
            return l;
        }

        // ------------------------------------------------------------------ what each looks like (its middle at the origin, +z its way)

        Transform Lump(Transform parent, Vector3 p, Vector3 s, Material m, List<Renderer>? skins = null)
        {
            var g = RockMesh.Put(parent, "part", _skullBall ??= RockMesh.Ball(1, 0.03f, true, 12, 8), m, false)!;
            g.transform.localPosition = p;
            g.transform.localScale = s;
            skins?.Add(g.GetComponent<Renderer>());
            return g.transform;
        }

        /// <summary>A box in a hazard's own space.</summary>
        void Plank(Transform parent, Vector3 p, Vector3 s, Material m)
        {
            var b = new RockMesh();
            Vector3 C(int i, int j, int k) => p + Vector3.Scale(s * 0.5f, new Vector3(i, j, k));
            b.Quad(C(1, -1, -1), C(1, 1, -1), C(1, 1, 1), C(1, -1, 1), Vector3.right, 4f);
            b.Quad(C(-1, -1, -1), C(-1, 1, -1), C(-1, 1, 1), C(-1, -1, 1), Vector3.left, 4f);
            b.Quad(C(-1, 1, -1), C(1, 1, -1), C(1, 1, 1), C(-1, 1, 1), Vector3.up, 4f);
            b.Quad(C(-1, -1, -1), C(1, -1, -1), C(1, -1, 1), C(-1, -1, 1), Vector3.down, 4f);
            b.Quad(C(-1, -1, 1), C(1, -1, 1), C(1, 1, 1), C(-1, 1, 1), Vector3.forward, 4f);
            b.Quad(C(-1, -1, -1), C(1, -1, -1), C(1, 1, -1), C(-1, 1, -1), Vector3.back, 4f);
            b.Commit(parent, "plank", m);
        }

        void DoorLook(Haunt o)
        {
            float l = (float)o.H.HalfL * 2f;
            const float H = 9.4f;
            Plank(o.Body, new Vector3(0, H * 0.5f, 0), new Vector3(0.55f, H, l), _wood);
            foreach (float y in new[] { 0.9f, 4.7f, 8.6f })
                Plank(o.Body, new Vector3(0, y, 0), new Vector3(0.75f, 0.5f, l), _iron);
            foreach (float y in new[] { 2.8f, 6.7f })
                Plank(o.Body, new Vector3(0, y, 0), new Vector3(0.68f, 2.6f, l * 0.6f), _panel);
            foreach (float s in new[] { -0.5f, 0.5f })
                Lump(o.Body, new Vector3(s, 4.0f, l * 0.36f), Vector3.one * 0.32f, _gold);
        }

        void Spook(Haunt o, Material m, float size)
        {
            // a sheet with a round head, a ragged hem, two long arms and a howling face
            float k = size;
            o.Skins.Add(SheetGhost(o.Body, k, m));
            var arm = new RockMesh();
            foreach (float s in new[] { -1f, 1f })
                arm.Spike(new Vector3(s * 0.42f * k, 0.95f * k, 0.1f * k), 0.2f * k, 0.35f * k, 6, 6);
            var a = arm.Commit(o.Body, "arms", m, false)!;
            o.Skins.Add(a.GetComponent<Renderer>());
            foreach (float s in new[] { -1f, 1f })
                Lump(o.Body, new Vector3(s * 0.17f * k, 1.28f * k, 0.36f * k), new Vector3(0.09f, 0.14f, 0.06f) * k, _dark);
            Lump(o.Body, new Vector3(0, 0.98f * k, 0.42f * k), new Vector3(0.12f, 0.19f, 0.06f) * k, _dark);
        }

        static Renderer SheetGhost(Transform parent, float k, Material m)
        {
            var b = new RockMesh();
            var prof = new[] { (0.62f, 0.12f), (0.5f, 0.45f), (0.44f, 0.85f), (0.44f, 1.2f), (0.34f, 1.46f), (0.02f, 1.58f) };
            const int N = 14;
            Vector3 At(int i, int j)
            {
                float a = (i % N) * Mathf.PI * 2f / N, y = prof[j].Item2;
                if (j == 0 && i % 2 == 0)
                    y += 0.16f;
                return new Vector3(Mathf.Cos(a) * prof[j].Item1, y, Mathf.Sin(a) * prof[j].Item1) * k;
            }
            for (int j = 0; j < prof.Length - 1; j++)
                for (int i = 0; i < N; i++)
                    b.Quad(At(i, j), At(i + 1, j), At(i + 1, j + 1), At(i, j + 1), At(i, j) + At(i + 1, j) - Vector3.up * 2f * At(i, j).y);
            return b.Commit(parent, "sheet", m, false)!.GetComponent<Renderer>();
        }

        void Snapper(Haunt o)
        {
            float r = (float)o.H.R;
            // a jaw of two red leaves with teeth on a thick stem; Bits: the upper and lower jaw
            var stem = new RockMesh();
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                stem.Spike(new Vector3(Mathf.Cos(a) * 0.9f, 0, Mathf.Sin(a) * 0.9f), 0.45f, 2.4f, 20 + k, 5);
            }
            stem.Spike(Vector3.zero, 0.7f, 3f, 30, 7);
            stem.Commit(o.Body, "stem", _leaf);
            foreach (float s in new[] { 1f, -1f })
            {
                var jaw = Node("jaw", o.Body);
                jaw.localPosition = new Vector3(0, 2.6f, -r * 0.5f);
                Lump(jaw, new Vector3(0, s * 0.25f, r * 0.75f), new Vector3(r * 0.75f, 0.55f, r * 0.85f), _flesh);
                Lump(jaw, new Vector3(0, s * 0.42f, r * 0.72f), new Vector3(r * 0.78f, 0.5f, r * 0.86f), _leaf);
                var teeth = new RockMesh();
                for (int k = 0; k < 9; k++)
                {
                    float a = (k / 8f - 0.5f) * 2.6f;
                    teeth.Spike(new Vector3(Mathf.Sin(a) * r * 0.68f, 0, r * 0.75f + Mathf.Cos(a) * r * 0.74f), 0.16f, -s * 0.75f, 50 + k, 4);
                }
                teeth.Commit(jaw, "teeth", _bone, false);
                o.Bits.Add(jaw);
            }
        }

        void HandLook(Haunt o)
        {
            Mound(o.Body.position, o, (float)o.H.R);
            var hand = Node("hand", o.Body);
            o.Bits.Add(hand);
            if (Build.Model(hand, "kart/haunted/zombie_hand", V3(0, 0, 0), V3(0, 3.2, 0)) != null)
                return;
            var skin = Mats.Lit(new Color(0.42f, 0.55f, 0.36f), "manor_zombie");
            Lump(hand, new Vector3(0, 0.8f, 0), new Vector3(0.45f, 1.1f, 0.4f), skin);
            Lump(hand, new Vector3(0, 1.9f, 0), new Vector3(0.75f, 0.65f, 0.35f), skin);
            for (int k = 0; k < 4; k++)
                Lump(hand, new Vector3(-0.55f + k * 0.36f, 2.65f + (k == 1 || k == 2 ? 0.2f : 0f), 0.18f), new Vector3(0.17f, 0.62f, 0.18f), skin);
            Lump(hand, new Vector3(0.85f, 1.9f, 0.15f), new Vector3(0.45f, 0.18f, 0.18f), skin);
        }

        void Mound(Vector3 _, Haunt o, float r)
        {
            var m = new RockMesh();
            for (int k = 0; k < 9; k++)
            {
                float a = k * Mathf.PI * 2f / 9f;
                m.Spike(new Vector3(Mathf.Cos(a) * r * 0.42f, -0.1f, Mathf.Sin(a) * r * 0.42f), 0.5f, 0.55f, 70 + k, 5);
            }
            m.Commit(o.Body, "soil", _soil, false);
        }

        void Coffin(Haunt o)
        {
            float r = (float)o.H.R;
            if (Model("coffin", Vec3.Zero, V3(0, 0, r * 2.6)) is GameObject g)
            {
                g.transform.SetParent(o.Body, false);
                return;
            }
            Plank(o.Body, new Vector3(0, 0.75f, 0), new Vector3(r * 1.3f, 1.3f, r * 2.4f), _wood);
            Plank(o.Body, new Vector3(0, 1.5f, 0), new Vector3(r * 1.45f, 0.25f, r * 2.55f), _panel);
            Plank(o.Body, new Vector3(0, 1.68f, r * 0.25f), new Vector3(0.25f, 0.12f, r * 1.5f), _gold);
            Plank(o.Body, new Vector3(0, 1.68f, r * 0.55f), new Vector3(r * 0.8f, 0.12f, 0.25f), _gold);
        }

        void Arms(Haunt o)
        {
            // five bony arms out of the wall, reaching over their strip (local x: across the road, to its middle)
            float side = Side(o.H);
            for (int k = 0; k < 5; k++)
            {
                var arm = Node("arm", o.Body);
                arm.localPosition = new Vector3(0, 0, (k - 2) * (float)o.H.HalfL * 0.42f);
                float y = 1.0f + 0.9f * (k % 2), len = 5.6f;
                var a = Lump(arm, new Vector3(side * -(len * 0.5f), y, 0), new Vector3(len * 0.5f, 0.17f, 0.17f), _bone);
                a.name = "bone";
                Lump(arm, new Vector3(0, y, 0), new Vector3(0.4f, 0.14f, 0.36f), _bone);
                for (int f = -1; f <= 1; f++)
                    Lump(arm, new Vector3(side * 0.55f, y - 0.06f, f * 0.26f), new Vector3(0.36f, 0.08f, 0.08f), _bone);
                o.Bits.Add(arm);
            }
        }

        /// <summary>Which way (local x of a box laid along Dir) the road's middle is from a hazard at its side: 1 or -1.</summary>
        float Side(KartHazard h)
        {
            var (d, s) = T.DipAt(h.A);
            var right = new Vec2(-h.Dir.Y, h.Dir.X);
            return d != null && Vec2.Dot(T.AtLap(s) - h.A, right) > 0f ? LocalRight : -LocalRight;
        }

        /// <summary>Local x of <see cref="Along"/> against the ground's own right (-y, x): the same way.</summary>
        static float LocalRight => (Along(V(0, -1)) * Vector3.right).x > 0f == (U(V(1, 0)).x > 0f) ? 1f : -1f;

        void Cart(Haunt o)
        {
            float r = (float)o.H.R;
            Plank(o.Body, new Vector3(0, 1.0f, 0), new Vector3(r * 1.3f, 0.3f, r * 2f), _wood);
            foreach (float s in new[] { -1f, 1f })
            {
                Plank(o.Body, new Vector3(s * r * 0.65f, 1.6f, 0), new Vector3(0.15f, 1.1f, r * 2f), _wood);
                foreach (float z in new[] { -0.6f, 0.6f })
                {
                    var w = Lump(o.Body, new Vector3(s * r * 0.78f, 0.7f, z * r), new Vector3(0.14f, 0.7f, 0.7f), _iron);
                    o.Bits.Add(w);
                }
            }
            for (int k = 0; k < 7; k++)
                Skull(new Vector3((k % 3 - 1) * 0.62f, 1.75f + (k > 5 ? 0.8f : 0.25f * (k % 2)), (k / 3 - 1) * 0.95f), new Vector3(0.3f * (k % 3 - 1), 0, k % 2 == 0 ? 1 : -1), 0.52f, o.Body);
        }

        void Skulls(Haunt o)
        {
            for (int k = 0; k < 11; k++)
                o.Bits.Add(Skull(Vector3.zero, new Vector3(RockMesh.Hash(k, 1, 5) - 0.5f, 0, -1f), 0.55f + 0.2f * RockMesh.Hash(k, 2, 5), o.Body));
        }

        void Censer(Haunt o)
        {
            float r = (float)o.H.R;
            Lump(o.Body, new Vector3(0, r, 0), new Vector3(r, r * 0.9f, r), _brass);
            Lump(o.Body, new Vector3(0, r * 1.7f, 0), new Vector3(r * 0.6f, r * 0.5f, r * 0.6f), _gold);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                o.Skins.Add(Lump(o.Body, new Vector3(Mathf.Cos(a) * r * 0.9f, r, Mathf.Sin(a) * r * 0.9f), Vector3.one * r * 0.24f, _flame).GetComponent<Renderer>());
            }
            o.Chain = Rope(o.Body, 0.12f);
        }

        void Books(Haunt o)
        {
            var covers = new[] { _carpet, _leaf, _brass, _panel };
            int n = Math.Max(6, (int)(o.H.HalfL * 1.6));
            for (int k = 0; k < n; k++)
            {
                var b = Node("book", o.Body);
                foreach (float s in new[] { -1f, 1f })
                {
                    var half = Node("half", b);
                    half.localRotation = Quaternion.Euler(0, 0, s * 25f);
                    Plank(half, new Vector3(s * 0.45f, 0, 0), new Vector3(0.9f, 0.08f, 1.2f), covers[k % 4]);
                    Plank(half, new Vector3(s * 0.42f, 0.09f, 0), new Vector3(0.78f, 0.1f, 1.08f), _bone);
                }
                o.Bits.Add(b);
            }
        }

        // ------------------------------------------------------------------ every frame

        static void Shown(Component c, bool on)
        {
            if (c.gameObject.activeSelf != on)
                c.gameObject.SetActive(on);
        }

        public override void Frame(double t, double dt)
        {
            if (!Draws || _mpb == null)
                return;
            float now = Time.time;
            foreach (var o in _haunts)
                HauntFrame(o, t, now);
            HouseFrame(t, now);
            Sounds(_t0, t);
            _t0 = t;
        }

        void HauntFrame(Haunt o, double t, float now)
        {
            var h = o.H;
            var (st, u) = h.At(t);
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var p = h.Pos(t);
            if (o.Mark != null)
            {
                float g = Calm.Mark(h, t);
                Shown(o.Mark, g > 0.01f);
                if (g > 0.01f)
                {
                    if ((warn || on) && h.R > 0.0 && h.A == h.B)
                    {
                        o.Mark.transform.localPosition = U(p, o.Y + 0.085);
                        o.Mark.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R);
                    }
                    else if ((warn || on) && h.R <= 0.0)
                        o.Mark.transform.localPosition = U(p, o.Y + 0.085);
                    _mpb!.Clear();
                    _mpb.SetColor(EmitId, new Color(0.35f, 1.7f, 0.4f) * g);
                    o.Mark.SetPropertyBlock(_mpb);
                }
            }
            var b = o.Body;
            switch (h.Id)
            {
                case "door":
                    // (a shudder before it goes)
                    b.localPosition = U(p);
                    b.localRotation = Along(h.DirAt(t)) * Quaternion.Euler(0, warn ? Mathf.Sin((float)u * (Calm.On ? 5f : 60f)) * 1.2f * (float)u : 0f, 0);
                    break;
                case "ghost":
                case "wraith":
                {
                    Vec2 at = p;
                    double f = ManorMotion.Out(h, t, 1.0, 0.7);
                    bool there = f > 0.01;
                    if (h.A != h.B)
                        there = ManorMotion.Crossing(h, t, 1.0, 0.7, out at, out f);
                    Shown(b, there);
                    if (!there)
                        break;
                    var d = h.A != h.B ? h.B - h.A : Toward(at);
                    float rise = h.A != h.B ? 0f : (float)(1.0 - f) * -3.5f;
                    b.localPosition = U(at, o.Y + 0.25 + 0.25 * Mathf.Sin(now * 3f)) + Vector3.up * rise;
                    b.localRotation = Along(d) * Quaternion.Euler(8f, Mathf.Sin(now * 2f) * 12f, Mathf.Sin(now * 1.7f) * 6f);
                    var c = h.Id == "ghost" ? new Color(0.62f, 0.95f, 1f, 0.72f) : new Color(0.35f, 1f, 0.45f, 0.8f);
                    c.a *= on ? 1f : (float)f * 0.6f;
                    foreach (var r in o.Skins)
                        Tint(r, c);
                    break;
                }
                case "chandelier":
                {
                    float y = (float)ManorMotion.ChandelierY(h, t, 15.0);
                    b.localPosition = U(p, y);
                    b.localRotation = Quaternion.Euler(0, 0, warn ? Mathf.Sin((float)u * 40f) * 3f : 0f);
                    Taut(o, b.position + Vector3.up * 3.4f, Root.TransformPoint(U(p, High(RoomAt(p)))));
                    break;
                }
                case "vine":
                {
                    double f = ManorMotion.Out(h, t, 0.5, 0.8);
                    float rear = (float)ManorMotion.Warned(h, t);
                    b.localPosition = U(p, -4.4 * (1.0 - Math.Max(f, 0.45 * ManorMotion.Smooth(0.0, 0.5, rear))));
                    b.localRotation = Along(Toward(p));
                    float open = on ? 12f + 34f * Mathf.Abs(Mathf.Cos((float)(u * h.On) * 6f)) : 50f;
                    o.Bits[0].localRotation = Quaternion.Euler(-open, 0, 0);
                    o.Bits[1].localRotation = Quaternion.Euler(open * 0.5f, 0, 0);
                    break;
                }
                case "hand":
                {
                    double f = ManorMotion.Out(h, t, 0.35, 0.6);
                    b.localPosition = U(p, 0.0);
                    o.Bits[0].localPosition = Vector3.up * (float)(-3.4 * (1.0 - f) + (warn ? 0.5 * u : 0.0));
                    o.Bits[0].localRotation = Along(Toward(p)) * Quaternion.Euler(Mathf.Sin(now * 9f) * 9f, 0, Mathf.Sin(now * 7f) * 9f);
                    break;
                }
                case "coffin":
                case "cart":
                {
                    ManorMotion.Crossing(h, t, 0.0, 0.0, out var at, out _);
                    bool moved = KaboomMotion.Since(h, t) >= 0.0 && KaboomMotion.Since(h, t) < 900.0;
                    if (!on)
                        at = moved && KaboomMotion.Since(h, t) < 1.2 ? h.B : h.A;
                    float jolt = warn ? Mathf.Sin((float)u * 50f) * 0.12f * (float)u : 0f;
                    b.localPosition = U(at, o.Y + Math.Abs(jolt));
                    b.localRotation = Along(h.B - h.A) * Quaternion.Euler(0, jolt * 20f, 0);
                    foreach (var w in o.Bits)
                        w.localRotation = Quaternion.Euler((float)(on ? u : 0.0) * Vec2.Distance(h.A, h.B) / 0.7f * Mathf.Rad2Deg, 0, 0);
                    break;
                }
                case "arms":
                {
                    double f = ManorMotion.Out(h, t, 0.3, 0.5);
                    b.localPosition = U(p, o.Y);
                    b.localRotation = Along(h.Dir);
                    float side = Side(h);
                    for (int k = 0; k < o.Bits.Count; k++)
                    {
                        float reach = (float)f * (1.4f + 0.25f * Mathf.Sin(now * 8f + k * 2f)) - (float)(1.0 - f) * (3.6f - (warn ? 1.0f * (float)u : 0f));
                        var q = o.Bits[k].localPosition;
                        o.Bits[k].localPosition = new Vector3(side * reach, 0.15f * Mathf.Sin(now * 6f + k), q.z);
                    }
                    break;
                }
                case "skulls":
                {
                    // out of the wall side, tumbling over their patch, then sunk away
                    double c = KaboomMotion.Into(h, t);
                    bool there = c >= h.Warn - 0.45 && c < h.Warn + h.On + 0.6;
                    Shown(b, there);
                    if (!there)
                        break;
                    b.localPosition = U(p, o.Y);
                    b.localRotation = Along(h.Dir);
                    float side = Side(h), f = Mathf.Clamp01((float)((c - (h.Warn - 0.45)) / 0.45)), gone = Mathf.Clamp01((float)((c - h.Warn - h.On) / 0.6));
                    for (int k = 0; k < o.Bits.Count; k++)
                    {
                        float x = (RockMesh.Hash(k, 3, 5) * 2f - 1f) * (float)(h.HalfW - 0.5), z = (RockMesh.Hash(k, 4, 5) * 2f - 1f) * (float)(h.HalfL - 0.5);
                        float from = -side * 5.5f;
                        o.Bits[k].localPosition = new Vector3(Mathf.Lerp(from, x, f), 0.55f + 2.4f * (1f - f) + Mathf.Abs(Mathf.Sin(f * 7f + k)) * 0.5f * (1f - f) - 1.6f * gone, z);
                        o.Bits[k].localRotation = Quaternion.Euler((1f - f) * 400f + k * 30f, k * 70f, 0);
                        o.Bits[k].localScale = Vector3.one * SoftPuff.Near(o.Bits[k].position, 0.7f);   // (they fly at whoever comes by: never into the lens)
                    }
                    break;
                }
                case "censer":
                {
                    b.localPosition = U(p, o.Y + 0.15 + 0.035 * Math.Pow(Vec2.Distance(p, (h.A + h.B) * 0.5f), 2.0));
                    Taut(o, b.position + Vector3.up * (float)h.R * 2f, Root.TransformPoint(U((h.A + h.B) * 0.5f, o.Y + 7.0)));
                    break;
                }
                case "books":
                {
                    double f = ManorMotion.Out(h, t, h.Warn * 0.8, 1.2);
                    Shown(b, f > 0.01);
                    if (f <= 0.01)
                        break;
                    b.localPosition = U(p);
                    b.localRotation = Along(h.Dir);
                    for (int k = 0; k < o.Bits.Count; k++)
                    {
                        float a = now * (1.6f + RockMesh.Hash(k, 5, 9)) + k * 2.4f;
                        float along = Mathf.Repeat(RockMesh.Hash(k, 6, 9) + now * 0.12f, 1f) * 2f - 1f;
                        o.Bits[k].localPosition = new Vector3(Mathf.Sin(a) * (float)h.HalfW * 0.85f, Mathf.Lerp(16f, 1.3f + 1.2f * RockMesh.Hash(k, 7, 9) + 0.4f * Mathf.Sin(a * 1.7f), (float)f), along * (float)h.HalfL);
                        o.Bits[k].localRotation = Quaternion.Euler(Mathf.Sin(a) * 20f, a * 57f, 0);
                        o.Bits[k].localScale = Vector3.one * SoftPuff.Near(o.Bits[k].position, 0.8f);
                        for (int s = 0; s < 2; s++)
                            o.Bits[k].GetChild(s).localRotation = Quaternion.Euler(0, 0, (s == 0 ? -1f : 1f) * (10f + 38f * Mathf.Sin(now * (Calm.On ? 7.5f : 15f) + k)));
                    }
                    break;
                }
            }
        }

        /// <summary>From p back down the road: where the karts come from.</summary>
        Vec2 Toward(Vec2 p)
        {
            double best = 1e9;
            var o = V(0, 1);
            for (int i = 0; i < Wp.Count; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
                double d = Seg(p, a, b).D;
                if (d < best)
                {
                    best = d;
                    o = a - b;
                }
            }
            return Vec2.Normalize(o);
        }

        void Taut(Haunt o, Vector3 a, Vector3 b)
        {
            o.Chain!.SetPosition(0, a);
            o.Chain.SetPosition(1, b);
        }

        void Tint(Renderer r, Color c)
        {
            _mpb!.Clear();
            _mpb.SetColor(BaseId, c);
            r.SetPropertyBlock(_mpb);
        }

        AmbientMode _ambientMode;
        bool _hasAmbient;
        Light? _sun;
        float _sunI, _inside;
        Color _fog;

        /// <summary>The house's own: the lamps flicker and turn green, one after another, as the witching hour comes; skulls' eyes
        /// light; the clock's hands race to twelve.</summary>
        void HouseFrame(double t, float now)
        {
            float w = (float)ManorMotion.Witching(T.Erupt, t);
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = AmbientMode.Flat;
            }
            // indoors and underground there's no moonlight (the lamps' own light, warmer), outdoors a violet night
            var cam = Camera.main;
            float inside = 0f;
            if (cam != null)
            {
                var at = Root.InverseTransformPoint(cam.transform.position);
                var q = V(at.x, at.z * Mathf.Sign(U(V(0, 1)).z));
                inside = Indoors(q) || at.y < -0.5f ? 1f : 0f;
            }
            _inside = Mathf.MoveTowards(_inside, inside, Time.deltaTime * (Calm.On ? 1.2f : 2.5f));
            if (_sun == null)
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (_sun == null || l.intensity > _sunI))
                    {
                        _sun = l;
                        _sunI = l.intensity;
                        _fog = RenderSettings.fogColor;
                    }
            if (_sun != null)
            {
                _sun.intensity = _sunI * Mathf.Lerp(1.5f, 0.05f, _inside);
                RenderSettings.fogColor = Color.Lerp(_fog, new Color(0.13f, 0.07f, 0.06f), _inside);
            }
            var calm = Color.Lerp(new Color(0.5f, 0.5f, 0.72f), new Color(0.9f, 0.72f, 0.7f), _inside);
            RenderSettings.ambientLight = Color.Lerp(calm, new Color(0.3f, 0.62f, 0.38f), w);
            var green = new Color(0.35f, 1f, 0.45f);
            for (int i = 0; i < _lamps.Count; i++)
            {
                var (l, c, e, ph) = _lamps[i];
                float mine = Mathf.Clamp01(w * 2f - (float)i / _lamps.Count);
                l.color = Color.Lerp(c, green, mine);
                l.intensity = (Calm.On ? e * (0.93f + 0.05f * Mathf.Sin(now * 1.1f + ph)) * (1f - 0.2f * Mathf.Sin(mine * Mathf.PI)) : e * (0.93f + 0.07f * Mathf.Sin(now * 9f + ph) * Mathf.Sin(now * 5.3f + ph * 2f)) * (1f - 0.8f * Mathf.Sin(mine * Mathf.PI)));
            }
            foreach (var (r, ph) in _flames)
            {
                float mine = Mathf.Clamp01(w * 2f - ph % 1f);
                _mpb!.Clear();
                _mpb.SetColor(EmitId, Color.Lerp(new Color(2.4f, 1.2f, 0.35f), new Color(0.4f, 2.4f, 0.6f), mine) * (0.85f + (Calm.On ? 0.05f : 0.15f) * Mathf.Sin(now * (Calm.On ? 1.1f : 13f) + ph * 40f)));
                r.SetPropertyBlock(_mpb);
            }
            foreach (var r in _skullEyes)
            {
                _mpb!.Clear();
                _mpb.SetColor(EmitId, Color.Lerp(new Color(0.3f, 0.26f, 0.12f), new Color(0.5f, 3.4f, 0.8f), w));
                r.SetPropertyBlock(_mpb);
            }
            _carpet.SetColor("_EmissionColor", new Color(0.2f, 0.008f, 0.016f) * w);   // (red cloth in green light would be black)
            Watch(cam);
            var f = Facing(V(0, 1)) * Quaternion.Inverse(Facing(V(0, 1)));
            float hours = (float)(t / HauntedTrack.WitchPeriod) + (float)(T.Erupt != null ? 1.0 - (T.Erupt.Phase + T.Erupt.Warn) / HauntedTrack.WitchPeriod : 0.0);
            var axis = U(V(0, 1)) - U(Vec2.Zero);
            if (_minuteHand != null)
                _minuteHand.localRotation = f * Quaternion.AngleAxis(-360f * hours, axis);
            if (_hourHand != null)
                _hourHand.localRotation = f * Quaternion.AngleAxis(-30f * hours * (1f - w) , axis);
            if (_pendulum != null)
                _pendulum.localRotation = Quaternion.AngleAxis(9f * Mathf.Sin((float)t * Mathf.PI), axis);
            if (_globe != null)
                _globe.localRotation = Quaternion.Euler(0, Mathf.Repeat(Beat(_globe, now, 6f + 200f * w), 360f), 18f);
        }

        public override void Gone()
        {
            if (_hasAmbient)
                RenderSettings.ambientMode = _ambientMode;
            _hasAmbient = false;
            if (_sun != null)
            {
                _sun.intensity = _sunI;
                RenderSettings.fogColor = _fog;
            }
            _sun = null;
        }

        /// <summary>A jolt where the chandelier comes down, a rumble by the cart, a shiver as the clock strikes.</summary>
        public override double ShakeAt(Vec3 p)
        {
            double s = 0.0;
            var q = new Vec2(p.X, p.Z);
            foreach (var h in T.Hazards)
            {
                var (st, u) = h.At(_t0);
                if (st != KartHazardState.Active)
                    continue;
                double d = Vec2.Distance(q, h.Pos(_t0));
                if (h.Id == "chandelier")
                    s += 0.13 * Math.Max(0.0, 1.0 - u * h.On / 0.4) * Math.Max(0.0, 1.0 - d / 30.0);
                else if (h.Id == "cart" || h.Id == "coffin")
                    s += 0.03 * Math.Max(0.0, 1.0 - d / 14.0);
            }
            if (T.Erupt is KartHazard e && KaboomMotion.Since(e, _t0) is double k && k > -e.On && k < 0.6 - e.On)
                s += 0.05;
            return Math.Min(s, 0.15);
        }

        /// <summary>What starts between two frames' clocks plays once, on this peer only (the clock is everyone's).</summary>
        void Sounds(double t0, double t)
        {
            if (AudioSystem.I == null || AudioSystem.Silent || t <= t0 || t - t0 > 0.5)
                return;
            bool At(KartHazard h, double c)
            {
                double b = KaboomMotion.Into(h, t);
                return b >= c && b - (t - t0) < c;
            }
            if (T.Erupt is KartHazard e)
                for (int k = 0; k < 4; k++)
                    if (At(e, e.Warn * k / 3.0))
                        AudioSystem.Ui("bell", 0.9);
            foreach (var h in T.Hazards)
            {
                var p = W3(h.Pos(t), 1.0 - Depth(h.Pos(t)));
                foreach (var (id, warn, hit) in Cues)
                {
                    if (id != h.Id)
                        continue;
                    if (warn != "" && At(h, 0.0)) AudioSystem.At(warn, p, 0.8, 1.0);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, 1.0, 1.0);
                }
            }
        }

        /// <summary>Hazard, its warning's sound, its hit's ("" = none).</summary>
        static readonly (string Id, string Warn, string Hit)[] Cues =
        {
            ("door", "creak", "st_slam"), ("ghost", "fil_en_boo", "whoosh"), ("wraith", "", "fil_en_screech"), ("chandelier", "clink", "lw_wall_break"),
            ("vine", "creak", "st_claw"), ("hand", "dl_groan", "lw_wall_crack"), ("coffin", "creak", "st_collapse"), ("arms", "lw_wall_crack", "whoosh"),
            ("cart", "creak", "st_collapse"), ("skulls", "clunk", "lw_wall_break"), ("censer", "clink", "whoosh"),
        };
    }
}
