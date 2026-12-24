using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>What lies and flies about, drawn from the mode's list (KartRaceMode.SeenThings) by kind: the rocket and its trail, the
    /// bottle, puddles of oil, fire, mines, fake hooks, loose weapons. A later kind is one more row in <see cref="Looks"/>.</summary>
    public sealed partial class KartThingsView
    {
        /// <summary>One thing's pieces.</summary>
        public sealed class Look
        {
            public Transform T = null!;
            public readonly List<Renderer> Parts = new List<Renderer>();
            public Transform? Turn;
            public float Next, Seed;
            /// <summary>(the hunters': KartHuntersView.cs) where it's drawn, the beeps, whose roof it's on, its spinning blades and their
            /// noise, a piece that isn't under it.</summary>
            public Vector3 At, Spot;
            public float Beep, Jump;
            public int Holder;
            public Transform? Rotor;
            public AudioSource? Loop;
            public GameObject? Extra;
            public readonly List<Transform> Wheels = new List<Transform>();
            /// <summary>(KartRiotView.cs) how hard it turns, or how far out its ball is, now; eased.</summary>
            public float Seen;
        }

        readonly KartItemsView _v;
        readonly Dictionary<int, Look> _looks = new Dictionary<int, Look>();
        readonly List<int> _old = new List<int>();

        public KartThingsView(KartItemsView v) { _v = v; }
        public int Count => _looks.Count;
        /// <summary>(tests) a thing as it's drawn.</summary>
        public Transform? DrawnAt(int id) => _looks.TryGetValue(id, out var l) ? l.T : null;

        /// <summary>By kind: make it, then move it every frame (thing, look, seconds).</summary>
        static readonly Dictionary<string, (Action<KartThingsView, KartThing, Look> Make, Action<KartThingsView, KartThing, Look, float> Frame)> Looks
            = new Dictionary<string, (Action<KartThingsView, KartThing, Look>, Action<KartThingsView, KartThing, Look, float>)>
        {
            ["rocket"] = ((v, t, l) => v.MakeRocket(t, l), (v, t, l, dt) => v.FrameRocket(t, l, dt)),
            ["bottle"] = ((v, t, l) => { l.Turn = KartWeaponArt.Make(l.T, "molotov", 0.95f).transform; v.Flame(l, new Color(2.8f, 0.9f, 0.1f)); }, (v, t, l, dt) => v.FrameBottle(t, l, dt)),
            ["oil"] = ((v, t, l) => v.MakeOil(t, l), (v, t, l, dt) => { }),
            ["fire"] = ((v, t, l) => v.MakeFire(t, l), (v, t, l, dt) => v.FrameFire(t, l, dt)),
            ["mine"] = ((v, t, l) => v.MakeMine(t, l), (v, t, l, dt) => v.FrameMine(t, l, dt)),
            ["decoy"] = ((v, t, l) => v.MakeDecoy(t, l), (v, t, l, dt) => v.FrameDecoy(t, l, dt)),
            ["missile"] = ((v, t, l) => v.MakeMissile(t, l), (v, t, l, dt) => v.FrameMissile(t, l, dt)),
            ["gunship"] = ((v, t, l) => v.MakeShip(t, l), (v, t, l, dt) => v.FrameShip(t, l, dt)),
            ["strike"] = ((v, t, l) => v.MakeStrike(t, l), (v, t, l, dt) => v.FrameStrike(t, l, dt)),
            ["safedrop"] = ((v, t, l) => v.MakeStrike(t, l), (v, t, l, dt) => v.FrameStrike(t, l, dt)),
            ["safe"] = ((v, t, l) => v.MakeSafe(t, l), (v, t, l, dt) => v.FrameSafe(t, l, dt)),
            ["sticky"] = ((v, t, l) => v.MakeSticky(t, l), (v, t, l, dt) => v.FrameSticky(t, l, dt)),
            ["police"] = ((v, t, l) => v.MakePolice(t, l), (v, t, l, dt) => v.FramePolice(t, l, dt)),
            ["ball"] = ((v, t, l) => v.MakeBall(t, l), (v, t, l, dt) => v.FrameBall(t, l, dt)),
            ["lilith"] = ((v, t, l) => v.MakeLilith(t, l), (v, t, l, dt) => v.FrameLilith(t, l, dt)),   // (KartLilithView.cs)
            ["smoke"] = ((v, t, l) => v.MakeSmoke(t, l), (v, t, l, dt) => v.FrameSmoke(t, l, dt)),
            ["loose"] = ((v, t, l) => v.MakeLoose(t, l), (v, t, l, dt) => v.FrameLoose(t, l, dt)),
        };

        public void Frame(float dt)
        {
            WarmLilith();
            foreach (var t in _v.M.SeenThings.Values)
            {
                if (!Looks.TryGetValue(t.Kind, out var by))
                    continue;
                if (!_looks.TryGetValue(t.Id, out var l))
                {
                    _looks[t.Id] = l = new Look { T = new GameObject(t.Kind).transform, Seed = t.Id * 1.7f % 6f };
                    l.T.SetParent(_v.Root, false);
                    l.T.position = t.Pos.ToUnity();
                    by.Make(this, t, l);
                }
                l.T.position = t.Pos.ToUnity();
                if (!OnKarts(t.Kind))
                    by.Frame(this, t, l, dt);
            }
            _old.Clear();
            foreach (int id in _looks.Keys)
                if (!_v.M.SeenThings.ContainsKey(id))
                    _old.Add(id);
            foreach (int id in _old)
                Drop(id);
        }

        static bool OnKarts(string kind) => kind == "sticky" || kind == "ball";

        /// <summary>What hangs on a kart, once the kart has been drawn (KartLook: leaning, hopping, turning over): on it exactly, in every picture.</summary>
        public void Late(float dt)
        {
            foreach (var t in _v.M.SeenThings.Values)
                if (OnKarts(t.Kind) && _looks.TryGetValue(t.Id, out var l))
                    Looks[t.Kind].Frame(this, t, l, dt);
        }

        void Drop(int id)
        {
            Object.Destroy(_looks[id].T.gameObject);
            if (_looks[id].Extra != null)
                Object.Destroy(_looks[id].Extra);
            _looks.Remove(id);
        }

        /// <summary>It's gone (Core's word for how); the bang itself is the shared "boom".</summary>
        public void Gone(KartThing t, string how)
        {
            var at = t.Pos.ToUnity();
            if (how == "blown")
                for (int i = 0; i < 3; i++)
                    _v.Smoke(at + Vector3.up * 0.3f, new Vector3(_v.R(-3f, 3f), 3f, _v.R(-3f, 3f)), 1.1f, new Color(0.85f, 0.7f, 0.95f, 0.6f));
            else if (how == "blast")
            {
                _v.Glow(KartKit.Ball, at + Vector3.up * 0.4f, Quaternion.identity, Vector3.one * 1.2f, Vector3.one * 3.6f, new Color(2.2f, 1.3f, 0.45f), new Color(0.2f, 0.02f, 0f), 0.13f);
                _v.Glow(KartKit.Ring, at + Vector3.up * 0.15f, Quaternion.identity, Vector3.one, Vector3.one * 4.2f, new Color(2.4f, 1.1f, 0.3f), Color.black, 0.32f);
                for (int i = 0; i < 6; i++)
                {
                    var d = Quaternion.Euler(0, i * 60f + _v.R(-20f, 20f), 0) * Vector3.forward;
                    _v.Smoke(at + d * 0.7f + Vector3.up * 0.5f, d * _v.R(2f, 5f) + Vector3.up * _v.R(1.5f, 4f), _v.R(1.3f, 2.3f), i % 2 == 0 ? new Color(0.2f, 0.18f, 0.18f, 0.75f) : new Color(1f, 0.5f, 0.12f, 0.8f), 0.8f);
                }
            }
            else if (how == "open")
                Payout(at);
            if (_looks.TryGetValue(t.Id, out var was))
                Leave(t, how, was);   // (KartRiotView.cs)
            if (_looks.ContainsKey(t.Id))
                Drop(t.Id);
        }

        // ------------------------------------------------------------------ shared pieces

        /// <summary>Flat on the road at p, whichever way it slopes there.</summary>
        Quaternion Lay(Vector3 p)
        {
            var t = _v.M.T!;
            double H(float dx, float dz)
            {
                var g = (p + new Vector3(dx, 0f, dz)).ToGd();
                return t.SurfaceH(new System.Numerics.Vector2(g.X, g.Z));
            }
            const float D = 1.2f;
            return Quaternion.FromToRotation(Vector3.up, new Vector3((float)(H(-D, 0f) - H(D, 0f)), 2f * D, (float)(H(0f, -D) - H(0f, D))));
        }

        Renderer Piece(Look l, Mesh mesh, Material mat, Vector3 at, Vector3 size)
        {
            var g = KartKit.Put(l.T, "part", mesh, mat, false);
            g.transform.localPosition = at;
            g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            l.Parts.Add(r);
            return r;
        }

        void Flame(Look l, Color c) => KartKit.Tint(Piece(l, KartKit.Flame, KartKit.Light, Vector3.up * 0.3f, new Vector3(1f, 0.9f, 1f)), c);

        // ------------------------------------------------------------------ the kinds

        void MakeRocket(KartThing t, Look l)
        {
            var g = KartWeaponArt.Shape(l.T, "rocket", KartWeaponArt.Rocket);
            g.transform.localScale = Vector3.one * 1.7f;
            l.Turn = g.transform;
            l.T.rotation = Quaternion.LookRotation(t.Vel.ToUnity());
            foreach (bool inner in new[] { false, true })
            {
                var f = Piece(l, KartKit.Flame, KartKit.Light, new Vector3(0, 0, -0.75f), inner ? new Vector3(0.8f, 1.1f, 0.8f) : new Vector3(1.5f, 2f, 1.5f));
                f.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                KartKit.Tint(f, inner ? new Color(3f, 2.6f, 1.2f) : new Color(2.6f, 0.8f, 0.1f));
            }
        }

        void FrameRocket(KartThing t, Look l, float dt)
        {
            l.Turn!.Rotate(0f, 0f, 700f * dt, Space.Self);
            l.Next -= dt;
            if (l.Next > 0f)
                return;
            l.Next = 0.022f;
            var back = l.T.position - l.T.forward * 1.3f;
            _v.Smoke(back, Vector3.up * 0.7f - l.T.forward * 2f, _v.R(0.9f, 1.4f), new Color(0.96f, 0.95f, 0.93f, 0.7f), 0.75f);
        }

        void FrameBottle(KartThing t, Look l, float dt)
        {
            l.Turn!.localRotation = Quaternion.Euler(_v.Clock * 800f, _v.Clock * 300f, 0f);
            _v.Smoke(l.T.position, Vector3.up, 0.5f, new Color(1f, 0.55f, 0.1f, 0.6f), 0.35f);
        }

        static Mesh? _blob;
        static Material? _oil;

        /// <summary>A splat: a disc with a wobbly edge and drops round it, radius about 1.</summary>
        static Mesh Blob
        {
            get
            {
                if (_blob != null)
                    return _blob;
                var v = new List<Vector3> { Vector3.zero };
                var t = new List<int>();
                const int n = 84;
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n, r = 0.88f + 0.08f * Mathf.Sin(a * 2f + 0.6f) + 0.055f * Mathf.Sin(a * 5f + 1.1f) + 0.02f * Mathf.Sin(a * 9f);
                    v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r);
                    t.AddRange(new[] { 0, 1 + (i + 1) % n, 1 + i });
                }
                for (int d = 0; d < 6; d++)
                {
                    float a = d * 1.05f + 0.3f;
                    var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (1.08f + d % 3 * 0.07f);
                    int b = v.Count;
                    v.Add(c);
                    for (int i = 0; i < 8; i++)
                        v.Add(c + new Vector3(Mathf.Cos(i * 0.785f), 0, Mathf.Sin(i * 0.785f)) * (0.05f + d % 3 * 0.025f));
                    for (int i = 0; i < 8; i++)
                        t.AddRange(new[] { b, b + 1 + (i + 1) % 8, b + 1 + i });
                }
                var m = new Mesh { name = "oil blob" };
                m.SetVertices(v);
                m.SetUVs(0, v.ConvertAll(p => new Vector2(p.x * 0.4f + 0.5f, p.z * 0.4f + 0.5f)));
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return _blob = m;
            }
        }

        void MakeOil(KartThing t, Look l)
        {
            l.T.rotation = Lay(l.T.position);
            if (_oil == null)
            {
                _oil = Mats.Lit(new Color(0.012f, 0.012f, 0.02f), "kart oil");
                _oil.SetFloat("_Smoothness", 0.97f);
                _oil.SetFloat("_Metallic", 0.35f);
            }
            float r = (float)t.R * 1.04f;
            var a = Piece(l, Blob, _oil, Vector3.up * 0.09f, new Vector3(r, 1f, r));
            a.transform.localRotation = Quaternion.Euler(0, l.Seed * 60f, 0);
            // the rainbow film on it, brightest at the rim: black on a black road still shows from far off
            var film = Piece(l, Blob, Sheen, Vector3.up * 0.11f, new Vector3(r, 1f, r));
            film.transform.localRotation = a.transform.localRotation;
            KartKit.Tint(film, Color.white * 1.15f);
            var rim = Piece(l, Blob, KartKit.Light, Vector3.up * 0.07f, new Vector3(r * 1.09f, 1f, r * 1.09f));
            rim.transform.localRotation = a.transform.localRotation;
            KartKit.Tint(rim, new Color(0.4f, 0.32f, 0.62f));
        }

        static Material? _sheen;
        /// <summary>Oil on water: bands of every color round the edge, streaks of white where it shines, black in the middle.</summary>
        static Material Sheen
        {
            get
            {
                if (_sheen != null)
                    return _sheen;
                const int N = 256;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "kart oil film", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N - 0.5f, v = (y + 0.5f) / N - 0.5f, d = Mathf.Sqrt(u * u + v * v) * 2.5f;
                        float w = Mathf.PerlinNoise(u * 7f + 9f, v * 7f + 3f) - 0.5f, w2 = Mathf.PerlinNoise(u * 15f + 40f, v * 15f + 21f) - 0.5f;
                        float q = d + w * 0.55f + w2 * 0.16f;
                        var c = Color.HSVToRGB(Mathf.Repeat(q * 2.1f + 0.62f, 1f), 0.62f, 1f) * (Mathf.SmoothStep(0.5f, 1.02f, q) * 0.42f);
                        float shine = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Repeat(u * 1.4f + v * 2.2f + w * 0.9f, 1f) - 0.5f) * 11f) * (0.45f + 0.5f * w2 + 0.3f * d);
                        c += new Color(0.75f, 0.85f, 1f) * Mathf.Max(0f, shine) * 0.7f;
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                tex.SetPixels(px);
                tex.Apply(true);
                _sheen = new Material(KartKit.Light) { name = "kart oil film" };
                _sheen.SetTexture("_BaseMap", tex);
                return _sheen;
            }
        }

        const int Tongues = 11;

        void MakeFire(KartThing t, Look l)
        {
            l.T.rotation = Lay(l.T.position);
            float r = (float)t.R;
            KartKit.Tint(Piece(l, KartKit.Disc, KartKit.Clear, Vector3.up * 0.07f, new Vector3(r, 1f, r)), new Color(0.05f, 0.02f, 0.01f, 0.75f));
            KartKit.Tint(Piece(l, Blob, KartKit.Light, Vector3.up * 0.1f, new Vector3(r, 1f, r)), new Color(0.75f, 0.14f, 0.01f));
            for (int i = 0; i < Tongues; i++)
            {
                float a = i * 2.4f, d = r * 0.85f * Mathf.Sqrt((i + 0.4f) / Tongues);
                var at = new Vector3(Mathf.Cos(a) * d, 0.05f, Mathf.Sin(a) * d);
                KartKit.Tint(Piece(l, KartKit.Flame, KartKit.Light, at, Vector3.one), new Color(0.95f, 0.2f, 0.015f));
                KartKit.Tint(Piece(l, KartKit.Flame, KartKit.Light, at, Vector3.one), new Color(0.8f, 0.5f, 0.06f));
            }
            if (!Calm.On)
                FxTable.PlayU("fire", l.T.position + Vector3.up * 0.2f, 1.4f, "kart");
        }

        void FrameFire(KartThing t, Look l, float dt)
        {
            float k = Mathf.Min(1f, (float)t.Age * (Calm.On ? 2f : 5f)) * Mathf.Clamp01((float)(t.Life - t.Age) * (Calm.On ? 2f : 2.5f));
            for (int i = 0; i < Tongues; i++)
            {
                float q = _v.Clock * (Calm.On ? 1.1f + 0.1f * (i % 4) : 7f + i % 4) + i * 1.9f + l.Seed, h = (Calm.On ? 1f + 0.12f * Mathf.Sin(q) : 0.95f + 0.45f * Mathf.Sin(q) + 0.25f * Mathf.Sin(q * 2.3f)) * (1.5f - i * 0.05f) * k;
                float w = (1.5f + 0.2f * Mathf.Sin(q * 1.3f)) * k;
                var a = l.Parts[2 + i * 2].transform;
                var b = l.Parts[3 + i * 2].transform;
                a.localScale = new Vector3(w, h, w);
                b.localScale = new Vector3(w * 0.55f, h * 0.6f, w * 0.55f);
                a.localRotation = b.localRotation = Quaternion.Euler(Mathf.Sin(q * 0.9f) * 9f, i * 50f, Mathf.Cos(q * 0.7f) * 9f);
            }
            l.Parts[1].transform.localScale = new Vector3((float)t.R * k, 1f, (float)t.R * k);
            l.Next -= dt;
            if (l.Next > 0f)
                return;
            l.Next = 0.16f;
            _v.Smoke(l.T.position + new Vector3(_v.R(-1f, 1f), 1.4f, _v.R(-1f, 1f)), Vector3.up * 2.4f, _v.R(0.9f, 1.6f), new Color(0.12f, 0.1f, 0.1f, 0.45f), 0.9f);
        }

        void MakeMine(KartThing t, Look l)
        {
            l.T.rotation = Lay(l.T.position);
            var g = KartWeaponArt.Make(l.T, t.Item == "sticky" ? "sticky" : "mines", 0.95f);
            g.transform.localPosition = Vector3.up * 0.14f;
            Piece(l, KartKit.Ball, KartKit.Solid, Vector3.up * 0.34f, Vector3.one * 0.26f);
            Piece(l, KartKit.Ring, KartKit.Light, Vector3.up * 0.1f, Vector3.one * (float)t.R);
        }

        void FrameMine(KartThing t, Look l, float dt)
        {
            float on = Calm.On ? Calm.Level(l, 1f) : Mathf.Repeat((float)t.Age, 0.5f) < 0.2f ? 1f : 0f;   // (it blinks; calm: it comes on and stays on)
            KartKit.Tint(l.Parts[0], (Calm.On ? new Color(2.2f, 0.1f, 0.07f) * on : on > 0.5f ? new Color(4f, 0.15f, 0.1f) : new Color(0.3f, 0.02f, 0.02f)));
            KartKit.Tint(l.Parts[1], (Calm.On ? new Color(0.9f, 0.04f, 0.03f) * on : on > 0.5f ? new Color(1.5f, 0.06f, 0.04f) : new Color(0.25f, 0.01f, 0.01f)));
        }

        void MakeDecoy(KartThing t, Look l)
        {
            // a hook standing in the road with nothing above it: the chain goes up and just ends
            l.Turn = new GameObject("swing").transform;
            l.Turn.SetParent(l.T, false);
            l.Turn.localPosition = Vector3.up * 3.6f;
            var chain = KartWeaponArt.Shape(l.Turn, "decoy chain", k => k.Chain(Vector3.zero, 1.55f, new Color(0.72f, 0.76f, 0.82f), 0.2f));
            chain.name = "chain";
            var w = KartWeaponArt.Hanging(l.Turn, t.Class, 1.5f);
            w.transform.localPosition = Vector3.down * 2.25f;
            Piece(l, KartKit.Ball, KartKit.Solid, Vector3.up * 3.6f, Vector3.one * 0.62f);
            Piece(l, KartKit.Disc, KartKit.Light, Vector3.up * 0.1f, Vector3.one * 1.05f).transform.localRotation = Lay(l.T.position);
        }

        void FrameDecoy(KartThing t, Look l, float dt)
        {
            float s = _v.Clock * 1.9f + l.Seed;
            l.Turn!.localRotation = Quaternion.Euler(Mathf.Sin(s * 0.7f) * 4f, Mathf.Sin(s * 0.5f) * 25f, Mathf.Sin(s) * 8f);
            float q = Mathf.Repeat((float)t.Age, 1.5f);   // its lamp stutters
            float k = Calm.On ? 0.5f : q < 0.07f || (q > 0.13f && q < 0.19f) || (q > 0.24f && q < 0.28f) ? 0.08f : 1f;   // (its lamp is half as bright as a real hook's, steadily: that and the chain that hangs from nothing give it away)
            var c = KartWeaponArt.Of(t.Class);
            KartKit.Tint(l.Parts[0], c * (1.25f * k));
            KartKit.Tint(l.Parts[1], c * (0.85f * k));
        }

        void MakeLoose(KartThing t, Look l)
        {
            var row = KartWeaponArt.Rows[t.Item];
            l.Turn = new GameObject("turn").transform;
            l.Turn.SetParent(l.T, false);
            var g = KartWeaponArt.Make(l.Turn, t.Item, Mathf.Clamp(row.Size, 1.3f, 1.9f));
            if (row.Gun)
                g.transform.localRotation = Quaternion.LookRotation(new Vector3(1f, 0.35f, 0f), Vector3.up);
            Piece(l, KartKit.Ring, KartKit.Light, Vector3.up * 0.1f, Vector3.one * (float)t.R);
            Piece(l, KartKit.Disc, KartKit.Light, Vector3.up * 0.09f, Vector3.one * (float)t.R);
            l.Parts[0].transform.localRotation = l.Parts[1].transform.localRotation = Lay(l.T.position);
            Piece(l, KartKit.Beam, KartKit.Light, Vector3.up * 0.1f, new Vector3(0.12f, 0.12f, 5f)).transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        }

        void FrameLoose(KartThing t, Look l, float dt)
        {
            float age = (float)t.Age, left = (float)(t.Life - t.Age);
            float hop = age < 0.5f ? Mathf.Sin(age * 2f * Mathf.PI) * 1.6f : 0f;   // it bounces off the wreck
            l.Turn!.localPosition = Vector3.up * (0.75f + hop + 0.12f * Mathf.Sin(_v.Clock * 4f + l.Seed));
            l.Turn.localRotation = Quaternion.Euler(age < 0.5f ? age * 1440f : 0f, _v.Clock * 150f, 0f);
            float show = Calm.On ? Mathf.Clamp01(left / 2f) : left > 2f || Mathf.Repeat(left, 0.3f) < 0.2f ? 1f : 0f;   // (about to go: over its last two seconds it shrinks and dims away)
            var c = KartWeaponArt.Of(t.Class);
            float k = Calm.On ? 0.8f * show * Calm.Level(l, 1f) : (0.8f + 0.2f * Mathf.Sin(_v.Clock * 10f)) * (show > 0.5f ? 1f : 0.2f);
            KartKit.Tint(l.Parts[0], c * (1.9f * k));
            KartKit.Tint(l.Parts[1], c * (0.6f * k));
            KartKit.Tint(l.Parts[2], c * (0.8f * k));
            l.Turn.gameObject.SetActive(Calm.On || show > 0.5f);
            l.Turn.localScale = Vector3.one * (Calm.On ? 0.3f + 0.7f * show : 1f);
        }
    }
}
