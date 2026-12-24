using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Gridlock's timed hazards as drawn (Core's KartHazards on the race clock, <see cref="CityMotion"/>): each marks its reach on the
    /// road through its warning, is exactly on it while active, and the rush hour turns the whole city up.
    /// </summary>
    public sealed partial class GridlockView
    {
        static readonly int EmitId = Shader.PropertyToID("_EmissionColor");
        static readonly Color WarnC = new Color(2.6f, 0.75f, 0.1f);

        sealed class Act
        {
            public KartHazard H = null!;
            public Transform Body = null!;
            public Renderer? Mark, Pool;
            public readonly List<Transform> Bits = new List<Transform>();
            /// <summary>Foam where its water lands; the pieces of its jet are streaks (or puffs, or balls).</summary>
            public readonly List<Renderer> Foam = new List<Renderer>();
            public bool Streaks, Soft;
            public float Hop;
            public LineRenderer? Rope;
            /// <summary>The road's height there; where it comes from off the road (a wall, a hydrant).</summary>
            public double Y;
            public Vec2 From;
        }

        readonly List<Act> _acts = new List<Act>();
        Material _warnM = null!, _steamM = null!, _waterM = null!, _greenM = null!, _sparkM = null!, _cementM = null!, _hole = null!, _foamM = null!, _slimeM = null!, _slimeFoamM = null!;
        Mesh _puff = null!, _disc = null!, _ring = null!;
        MaterialPropertyBlock? _mpb;
        double _t0;

        static Quaternion Along(Vec2 d) => Quaternion.LookRotation(U(d) - U(Vec2.Zero), Vector3.up);

        Transform Node(string name, Transform? parent = null)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent != null ? parent : Root, false);
            return g;
        }

        static void Shown(Component? c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on)
                c.gameObject.SetActive(on);
        }

        void HazardLooks()
        {
            _mpb = new MaterialPropertyBlock();
            _warnM = Mats.Glowing(new Color(0.2f, 0.07f, 0.02f), WarnC, "city_warn");
            _steamM = SoftPuff.Mat(new Color(0.96f, 0.9f, 0.86f, 0.85f), "city_steam");
            _waterM = SoftPuff.Mat(new Color(0.5f, 0.78f, 0.96f, 0.9f), "city_water", true);
            _foamM = SoftPuff.Mat(new Color(0.86f, 0.95f, 1f, 0.8f), "city_foam");
            _slimeM = SoftPuff.Mat(new Color(0.45f, 0.95f, 0.25f, 0.95f), "city_slime", true);
            _slimeFoamM = SoftPuff.Mat(new Color(0.7f, 1f, 0.45f, 0.8f), "city_slime_foam");
            _greenM = Mats.Glowing(new Color(0.25f, 0.6f, 0.15f), new Color(0.2f, 0.75f, 0.12f), "city_green_water");
            _sparkM = SoftPuff.Mat((Calm.On ? new Color(1.7f, 1.2f, 0.5f, 0.99f) : new Color(5f, 3.6f, 1.5f, 0.99f)), "city_spark", true);
            _cementM = Paint("city_cement", new Color(0.56f, 0.55f, 0.52f), 0.75f);
            _puff = RockMesh.Ball(8401, 0.06f, true, 18, 11);
            _disc = RockMesh.Ring(0f);
            _ring = RockMesh.Ring(0.88f);
            foreach (var h in T.Hazards)
            {
                var o = new Act { H = h, Body = Node("hazard " + h.Id), Y = GroundH(h.Pos(h.Phase + h.Warn + 0.01)) };
                var road = OnRoad(h.A);
                o.From = Vec2.Distance(h.A, road) > 0.1f ? Vec2.Normalize(h.A - road) : V(1, 0);
                Outline(o);
                switch (h.Id)
                {
                    case "cab": Cab(o.Body, 4.2f, -0.5f, 21); break;
                    case "garbage_truck": Truck(o.Body); break;
                    case "steam": Manhole(o, 18, _steamM); break;
                    case "water_main": Manhole(o, 44, _waterM); break;
                    case "hydrant": Spout(o, _waterM, 5.4, 0.75); break;
                    case "pipe": Spout(o, _slimeM, 7.45, 2.6); break;
                    case "sparks": Puffs(o, 26, _sparkM); break;
                    case "express": Express(o); break;
                    case "wrecking_ball": Ball(o); break;
                    case "wet_cement":
                        o.Pool = RockMesh.Put(o.Body, "cement", _disc, _cementM, false)!.GetComponent<Renderer>();
                        Puffs(o, 10, _cementM);
                        break;
                    case "gator": Gator(o); break;
                    case "cab_rank":
                        for (int k = 0; k < 2; k++)
                        {
                            var n = Node("taxi", o.Body);
                            n.localPosition = Vector3.forward * (k == 0 ? 2.0f : -2.0f);
                            Cab(n, 3.95f, 0f, 22 + k);
                        }
                        break;
                    case "hot_dog_cart": Cart(o); break;
                    case "commuters": break;   // (.People's)
                }
                _acts.Add(o);
            }
        }

        Vec2 OnRoad(Vec2 p)
        {
            double best = 1e9;
            var o = p;
            for (int i = 0; i < Wp.Count; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
                var r = Seg(p, a, b);
                if (r.D < best)
                {
                    best = r.D;
                    o = Vec2.Lerp(a, b, (float)r.T);
                }
            }
            return o;
        }

        /// <summary>Its reach on the road: a ring, a frame, or the strip it will sweep.</summary>
        void Outline(Act o)
        {
            var h = o.H;
            var m = new RockMesh();
            if (h.R > 0.0 && !h.Sway)
            {
                o.Mark = RockMesh.Put(Root, "warning", _ring, _warnM, false)!.GetComponent<Renderer>();
                o.Mark.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R);
                return;
            }
            Vec2 a, b;
            float half;
            var d = h.A == h.B ? h.Dir : Vec2.Normalize(h.B - h.A);
            if (h.R > 0.0)
                (a, b, half) = (h.B - d * (float)(h.R + 3.0), h.B + d * (float)h.R, (float)h.R);
            else
                (a, b, half) = (h.A - d * (float)h.HalfL, h.B + d * (float)h.HalfL, (float)h.HalfW);
            var n = new Vec2(-d.Y, d.X);
            float len = Vec2.Distance(a, b);
            int parts = Math.Max(1, (int)(len / 1.5f));
            double Y(Vec2 p) => GroundH(OnRoad(p)) + 0.09;
            for (int k = 0; k < parts; k++)
            {
                Vec2 p = a + d * (len * k / parts), q = a + d * (len * (k + 1) / parts);
                if (RoadDist((p + q) * 0.5f) > W * 0.5 + 0.8 && h.Shortcut < 0)
                    continue;
                foreach (float s in new[] { -1f, 1f })
                    m.Quad(U(p + n * s * half, Y(p)), U(q + n * s * half, Y(q)), U(q + n * s * (half - 0.2f), Y(q)), U(p + n * s * (half - 0.2f), Y(p)), Vector3.up);
                if (k % 2 == 0)   // (chevrons: which way it comes)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var tip = (p + q) * 0.5f + d * 0.55f;
                        var tail = (p + q) * 0.5f - d * 0.25f + n * s * half * 0.55f;
                        m.Quad(U(tip, Y(tip)), U(tail, Y(tip)), U(tail - d * 0.3f, Y(tip)), U(tip - d * 0.3f, Y(tip)), Vector3.up);
                    }
            }
            o.Mark = m.Commit(Root, "warning", _warnM, false)?.GetComponent<Renderer>();
        }

        // ------------------------------------------------------------------ the bodies

        /// <summary>A big old yellow cab, nose along +z, `len` long, its middle `z` along: checks down its sides, a lit sign on the roof, a
        /// cabbie leaning out. (The kit's taxi is a small round orange car.)</summary>
        void Cab(Transform body, float len, float z, int seed, C paint = C.Yellow, bool taxi = true)
        {
            var m = new ToyMesh { At = Matrix4x4.TRS(Vector3.forward * z, Quaternion.identity, Vector3.one * (len / 4.4f)) };
            m.Box(new Vector3(0, 0.66f, 0), new Vector3(1.86f, 0.5f, 4.3f), paint).Box(new Vector3(0, 0.93f, 1.35f), new Vector3(1.7f, 0.16f, 1.5f), paint, Quaternion.Euler(3f, 0, 0)).Box(new Vector3(0, 0.95f, -1.6f), new Vector3(1.7f, 0.18f, 1.0f), paint);
            m.Box(new Vector3(0, 1.24f, -0.3f), new Vector3(1.5f, 0.56f, 1.75f), C.Glass).Box(new Vector3(0, 1.56f, -0.3f), new Vector3(1.6f, 0.12f, 1.7f), paint);
            foreach (float x in new[] { -0.76f, 0.76f })
            {
                foreach (float w in new[] { -1.17f, -0.3f, 0.57f })
                    m.Box(new Vector3(x, 1.24f, w), new Vector3(0.1f, 0.6f, 0.12f), paint);
                for (int k = 0; taxi && k < 14; k++)
                    m.Box(new Vector3(x * 1.23f, k % 2 == 0 ? 0.77f : 0.65f, -1.82f + 0.28f * k), new Vector3(0.04f, 0.12f, 0.28f), C.Black);
                foreach (float w in new[] { -1.4f, 1.35f })
                    m.Rod(new Vector3(x * 1.05f - 0.13f, 0.37f, w), new Vector3(x * 1.05f + 0.13f, 0.37f, w), 0.38f, C.Black, 14).Rod(new Vector3(x * 1.05f - 0.15f, 0.37f, w), new Vector3(x * 1.05f + 0.15f, 0.37f, w), 0.2f, C.Silver, 10);
                m.Ball(new Vector3(x * 0.88f, 0.76f, 2.12f), 0.17f, C.Lamp).Box(new Vector3(x * 0.9f, 0.78f, -2.15f), new Vector3(0.28f, 0.2f, 0.08f), C.TailLamp);
            }
            foreach (float w in new[] { -2.2f, 2.2f })
                m.Box(new Vector3(0, 0.42f, w), new Vector3(1.9f, 0.2f, 0.16f), C.Silver);
            m.Box(new Vector3(0, 0.72f, 2.16f), new Vector3(0.95f, 0.26f, 0.05f), C.Dark);
            if (taxi)
                m.Box(new Vector3(0, 1.75f, -0.3f), new Vector3(0.85f, 0.26f, 0.3f), C.Sign);
            m.Put(body, "cab");
            if (seed < 0)
                return;   // (nobody leaning out)
            var man = Person(body, seed, C.Brown, up: true);
            if (man != null)
                man.localPosition = new Vector3(0.72f, 0.12f, z + 0.15f);
        }

        void Truck(Transform body)
        {   // (it backs out: its open mouth comes first, at +z)
            var m = new ToyMesh { At = Matrix4x4.Translate(Vector3.back * 1.4f) };
            m.Box(new Vector3(0, 2.0f, 0.3f), new Vector3(2.6f, 2.6f, 5f), C.Green).Box(new Vector3(0, 1.75f, 2.95f), new Vector3(2.5f, 1.9f, 0.7f), C.Dark);
            m.Box(new Vector3(0, 0.75f, 3.1f), new Vector3(2.7f, 0.35f, 0.6f), C.Yellow).Box(new Vector3(0, 1.75f, -3.2f), new Vector3(2.4f, 2.1f, 1.8f), C.White).Box(new Vector3(0, 2.2f, -3.3f), new Vector3(2.46f, 0.8f, 1.4f), C.Glass);
            for (int k = 0; k < 5; k++)
                m.Box(new Vector3(0, 2f, -1.8f + k * 1.05f), new Vector3(2.75f, 2.7f, 0.14f), C.Dark);
            foreach (float x in new[] { -1.15f, 1.15f })
            {
                foreach (float w in new[] { -3f, 0.4f, 1.6f })
                    m.Rod(new Vector3(x - 0.2f, 0.55f, w), new Vector3(x + 0.2f, 0.55f, w), 0.55f, C.Black, 12);
                m.Box(new Vector3(x, 3.05f, 3.2f), new Vector3(0.3f, 0.25f, 0.2f), C.Sign);
            }
            for (int k = 0; k < 4; k++)
                m.Ball(new Vector3(-0.8f + 0.55f * k, 1.15f + 0.2f * (k % 2), 3.2f), 0.4f, C.Black);
            m.Put(body, "garbage truck");
            foreach (float x in new[] { -1.55f, 1.55f })
            {
                var p = Person(body, 40 + (int)x, C.Orange, up: true);
                if (p != null)
                    p.localPosition = new Vector3(x, 0.6f, 1.1f);
            }
        }

        void Puffs(Act o, int n, Material m)
        {
            o.Soft = m == _steamM;
            o.Streaks = m == _waterM || m == _slimeM || m == _sparkM;
            for (int k = 0; k < n; k++)
                o.Bits.Add(RockMesh.Put(o.Body, "puff", o.Soft || o.Streaks ? SoftPuff.Quad : _puff, m, false)!.transform);
            if (o.Streaks && m != _sparkM)
                for (int k = 0; k < 9; k++)
                    o.Foam.Add(RockMesh.Put(o.Body, "foam", SoftPuff.Quad, m == _slimeM ? _slimeFoamM : _foamM, false)!.GetComponent<Renderer>());
        }

        void Manhole(Act o, int n, Material m)
        {
            var hole = RockMesh.Put(Root, "manhole", _disc, _hole, false)!.transform;
            hole.localPosition = U(o.H.A, o.Y + 0.072);
            hole.localScale = new Vector3(0.62f, 1f, 0.62f);
            var lid = new ToyMesh().Lathe(Vector3.zero, C.Dark, new[] { (0f, 0f), (0.66f, 0f), (0.66f, 0.07f), (0f, 0.08f) }, 18).Lathe(Vector3.zero, C.Grey, new[] { (0.36f, 0.085f), (0.5f, 0.085f) }, 18).Put(o.Body, "lid")!;
            Puffs(o, n, m);
            o.Bits.Insert(0, lid);
        }

        /// <summary>Water out of the side (a hydrant at the kerb, a pipe in the sewer's wall) onto its spot.</summary>
        void Spout(Act o, Material m, double lat, double y)
        {
            var road = OnRoad(o.H.A);
            var at = road + o.From * (float)lat;
            o.From = at;
            var t = new ToyMesh();
            if (lat < 6.0)
                t.Lathe(Vector3.zero, C.Red, new[] { (0f, 0f), (0.3f, 0f), (0.3f, 0.12f), (0.2f, 0.14f), (0.2f, 0.75f), (0.27f, 0.78f), (0.2f, 0.98f), (0f, 1.08f) }, 12).Rod(new Vector3(-0.38f, 0.68f, 0), new Vector3(0.38f, 0.68f, 0), 0.12f, C.Yellow)
                    .Rod(new Vector3(0, 0.68f, 0), new Vector3(0, 0.68f, 0.36f), 0.15f, C.Yellow);
            else
                t.Lathe(new Vector3(0, (float)y, -0.5f), C.Rust, new[] { (0.62f, 0f), (0.62f, 0.9f), (0.78f, 0.9f), (0.78f, 1.15f), (0.55f, 1.15f), (0.5f, 0.2f), (0f, 0.2f) }, 16, Quaternion.Euler(90, 0, 0));
            var src = t.Put(Root, "spout")!;
            src.localPosition = U(at, o.Y);
            src.localRotation = Along(road - at);
            o.Pool = RockMesh.Put(o.Body, "pool", _disc, m == _slimeM ? _greenM : _puddle, false)!.GetComponent<Renderer>();
            Puffs(o, 34, m);
            o.Bits.Insert(0, src);
        }

        void Ball(Act o)
        {
            new ToyMesh().Lathe(new Vector3(0, 1.6f, 0), C.Dark, Round(1.6f), 28).Lathe(new Vector3(0, 3.0f, 0), C.Yellow, new[] { (0f, 0f), (0.4f, 0f), (0.3f, 0.5f), (0f, 0.55f) }).Put(o.Body, "wrecking ball");
            o.Rope = Rope(o.Body, 0.14f);
        }

        static (float, float)[] Round(float r)
        {
            var p = new (float, float)[13];
            for (int k = 0; k < 13; k++)
                p[k] = (Mathf.Max(0f, Mathf.Sin(Mathf.PI * k / 12f)) * r, -Mathf.Cos(Mathf.PI * k / 12f) * r);
            return p;
        }

        LineRenderer Rope(Transform parent, float w)
        {
            var g = Node("rope", parent);
            var l = g.gameObject.AddComponent<LineRenderer>();
            l.sharedMaterial = _iron;
            l.useWorldSpace = true;
            l.startWidth = l.endWidth = w;
            l.positionCount = 2;
            return l;
        }

        /// <summary>The express: three cars, a flat face with two big lamps, and its mouths in the tunnel's walls.</summary>
        void Express(Act o)
        {
            for (int k = 0; k < 3; k++)
            {
                var m = new ToyMesh();
                m.Box(new Vector3(0, 1.0f, 0), new Vector3(2.9f, 1.3f, 5.8f), C.Silver).Box(new Vector3(0, 2.15f, 0), new Vector3(2.8f, 1.1f, 5.7f), C.Glass).Box(new Vector3(0, 3.0f, 0), new Vector3(2.9f, 0.7f, 5.8f), C.Silver);
                m.Box(new Vector3(0, 1.5f, 0), new Vector3(2.96f, 0.22f, 5.84f), C.Red).Box(new Vector3(0, 0.3f, 0), new Vector3(2.2f, 0.5f, 5f), C.Black);
                for (int q = 0; q < 6; q++)
                    m.Box(new Vector3(0, 2.15f, -2.7f + q * 1.08f), new Vector3(2.92f, 1.1f, 0.3f), C.Silver);
                if (k == 0)
                    m.Box(new Vector3(0, 1.2f, 2.95f), new Vector3(2.7f, 1.7f, 0.15f), C.Red).Box(new Vector3(0, 2.5f, 2.95f), new Vector3(2.3f, 0.8f, 0.14f), C.Black)
                        .Ball(new Vector3(-0.85f, 1.2f, 3.0f), 0.34f, C.Lamp).Ball(new Vector3(0.85f, 1.2f, 3.0f), 0.34f, C.Lamp).Ball(new Vector3(0, 3.1f, 2.95f), 0.22f, C.Eye);
                o.Bits.Add(m.Put(o.Body, "express car")!);
            }
            // where its track goes through the tunnel's walls, either end: a dark arch on the wall's face
            var h = o.H;
            foreach (var w in CutWalls(_cuts[0]))
            {
                if (w.Bottom > -8.0)
                    continue;
                var d = Vec2.Normalize(w.B - w.A);
                float len = Vec2.Distance(w.A, w.B);
                for (double s = -46.0; s < 90.0; s += 0.1)
                {
                    var (p, _) = CityMotion.ExpressTrack(h, s, ExpressSide);
                    float along = Vec2.Dot(p - w.A, d), off = Vec2.Dot(p - w.A, w.Out);
                    if (along < 0f || along >= len || Math.Abs(off) > 0.05f)
                        continue;
                    var m = new RockMesh();
                    var c = p - w.Out * 0.07f;
                    for (int q = 0; q < 16; q++)
                    {
                        double a0 = Math.PI * q / 16, a1 = Math.PI * (q + 1) / 16;
                        Vector3 P(double a) => U(c + d * (float)(Math.Cos(a) * 2.7), o.Y + 2.2 + 2.5 * Math.Sin(a));
                        m.Tri(U(c, o.Y + 2.2), P(a0), P(a1), U(-w.Out) - U(Vec2.Zero));
                    }
                    m.Quad(U(c - d * 2.7f, o.Y), U(c + d * 2.7f, o.Y), U(c + d * 2.7f, o.Y + 2.2), U(c - d * 2.7f, o.Y + 2.2), U(-w.Out) - U(Vec2.Zero));
                    m.Commit(Root, "side tunnel", _hole, false);
                    break;
                }
            }
        }

        /// <summary>Which side of its line the express comes from: the wall's.</summary>
        double ExpressSide => -1.0;

        void Gator(Act o)
        {
            // nose along +z, its middle 2.6 m behind the nose's end
            var m = new ToyMesh();
            m.Lathe(new Vector3(0, 0.62f, -2.4f), C.Gator, new[] { (0f, 0f), (0.42f, 0.3f), (0.78f, 1.4f), (0.72f, 2.4f), (0.5f, 3.0f) }, 12, Quaternion.Euler(90, 0, 0), 0.75f);
            m.Lathe(new Vector3(0, 0.4f, -2.2f), C.GatorPale, new[] { (0f, 0f), (0.55f, 0.6f), (0.62f, 1.8f), (0.4f, 2.7f) }, 10, Quaternion.Euler(90, 0, 0), 0.6f);
            for (int k = 0; k < 7; k++)
                foreach (float x in new[] { -0.25f, 0.25f })
                    m.Lathe(new Vector3(x, 1.05f, -1.9f + 0.4f * k), C.Green, new[] { (0.16f, 0f), (0f, 0.32f) }, 5);
            foreach (float x in new[] { -0.8f, 0.8f })
                m.Rod(new Vector3(x * 0.7f, 0.5f, 0f), new Vector3(x * 1.2f, 0.05f, 0.4f), 0.17f, C.Gator).Box(new Vector3(x * 1.2f, 0.06f, 0.55f), new Vector3(0.4f, 0.12f, 0.45f), C.Gator);
            m.Put(o.Body, "gator");
            foreach (float s in new[] { 1f, -1f })
            {   // the jaws: hinged at z 0.5
                var j = Node("jaw", o.Body);
                j.localPosition = new Vector3(0, 0.68f, 0.5f);
                var q = new ToyMesh();
                q.Lathe(Vector3.zero, C.Gator, new[] { (0.52f, 0f), (0.46f, 0.7f), (0.34f, 1.5f), (0.3f, 1.8f), (0f, 1.95f) }, 12, Quaternion.Euler(90, 0, 0), 0.45f).Box(new Vector3(0, -0.02f * s, 0.85f), new Vector3(0.66f, 0.06f, 1.6f), C.Wine);
                for (int k = 0; k < 6; k++)
                    foreach (float x in new[] { -0.3f, 0.3f })
                        q.Lathe(new Vector3(x * (1f - 0.05f * k), 0, 0.35f + 0.26f * k), C.White, new[] { (0.08f, 0f), (0f, 0.24f) }, 5, Quaternion.Euler(s > 0 ? 180 : 0, 0, 0));
                if (s > 0)
                    foreach (float x in new[] { -0.26f, 0.26f })
                        q.Ball(new Vector3(x, 0.3f, 0.1f), 0.19f, C.Eye).Ball(new Vector3(x * 1.05f, 0.32f, 0.25f), 0.08f, C.Black);
                o.Bits.Add(q.Put(j, "jaw look")!.parent);
            }
        }

        void Cart(Act o)
        {
            var m = new ToyMesh();
            m.Box(new Vector3(0, 0.85f, 0), new Vector3(1.0f, 0.8f, 1.8f), C.Silver).Box(new Vector3(0, 0.75f, 0), new Vector3(1.04f, 0.3f, 1.84f), C.Red);
            foreach (float x in new[] { -0.52f, 0.52f })
                foreach (float z in new[] { -0.6f, 0.6f })
                    m.Rod(new Vector3(x - 0.05f, 0.34f, z), new Vector3(x + 0.05f, 0.34f, z), 0.34f, C.Black, 12);
            m.Rod(new Vector3(0, 1.2f, 0), new Vector3(0, 2.5f, 0), 0.04f, C.Grey);
            for (int k = 0; k < 8; k++)
            {   // the umbrella, in slices of two colours
                float a = k * Mathf.PI / 4f, b = a + Mathf.PI / 8f;
                m.Box(new Vector3(Mathf.Sin(b) * 0.6f, 2.42f, Mathf.Cos(b) * 0.6f), new Vector3(0.62f, 0.05f, 1.1f), k % 2 == 0 ? C.Red : C.Cream, Quaternion.Euler(20f, b * Mathf.Rad2Deg, 0));
            }
            // the hot dog on top: a bun, a sausage, a squiggle of mustard
            var side = Quaternion.Euler(90, 0, 0);
            foreach (float x in new[] { -0.17f, 0.17f })
                m.Lathe(new Vector3(x, 1.42f, -0.7f), C.Tan, new[] { (0f, 0f), (0.19f, 0.12f), (0.21f, 0.7f), (0.19f, 1.28f), (0f, 1.4f) }, 10, side);
            m.Lathe(new Vector3(0, 1.58f, -0.85f), C.Rust, new[] { (0f, 0f), (0.15f, 0.1f), (0.16f, 0.85f), (0.15f, 1.6f), (0f, 1.7f) }, 10, side);
            for (int k = 0; k < 9; k++)
                m.Ball(new Vector3(k % 2 == 0 ? 0.07f : -0.07f, 1.74f, -0.65f + 0.16f * k), 0.07f, C.Yellow);
            m.Put(o.Body, "hot dog cart");
            var man = Person(o.Body, 71, C.White, up: true);
            if (man != null)
                o.Bits.Add(man);
        }

        // ------------------------------------------------------------------ every frame

        public override void Frame(double t, double dt)
        {
            if (!Draws || _mpb == null)
                return;
            float now = Time.time;
            foreach (var o in _acts)
                ActFrame(o, t, now);
            CityFrame(t, now);
            PeopleFrame(t, now);
            LifeFrame(now);
            LobbyFrame(now);
            Sounds(_t0, t);
            _t0 = t;
        }

        void ActFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u) = h.At(t);
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var p = h.Pos(t);
            if (o.Mark != null)
            {
                float mark = Calm.Mark(h, t);
                Shown(o.Mark, mark > 0.01f);
                if (mark > 0.01f)
                {
                    if ((warn || on) && h.R > 0.0 && !h.Sway)
                        o.Mark.transform.localPosition = U(p, o.Y + 0.09);
                    _mpb!.Clear();
                    _mpb.SetColor(EmitId, WarnC * mark);
                    o.Mark.SetPropertyBlock(_mpb);
                }
            }
            var b = o.Body;
            float jolt = warn ? Mathf.Sin(now * (Calm.On ? 3f : 46f)) * (float)u : 0f;
            switch (h.Id)
            {
                case "cab":
                case "garbage_truck":
                    b.localPosition = U(p, 0.05 + Math.Abs(jolt) * 0.05);
                    b.localRotation = Along(h.B - h.A) * Quaternion.Euler(0, 0, jolt * 1.5f);
                    break;
                case "wrecking_ball":
                {
                    var mid = (h.A + h.B) * 0.5f;
                    b.localPosition = U(p, o.Y + 0.1 + 0.06 * Vec2.DistanceSquared(p, h.B));
                    b.localRotation = Quaternion.Euler(jolt * 3f, 0, 0);
                    o.Rope!.SetPosition(0, b.TransformPoint(Vector3.up * 3.5f));
                    o.Rope.SetPosition(1, Root.TransformPoint(U(mid, JibY)));
                    break;
                }
                case "steam":
                case "water_main":
                {
                    b.localPosition = U(p, o.Y);
                    double f = ManorMotion.Out(h, t, 0.15, 0.5);
                    float high = h.Id == "steam" ? 7f : 9f;
                    o.Bits[0].localPosition = new Vector3(0, 0.08f + (on ? high * 0.8f + 0.3f * Mathf.Sin(now * (Calm.On ? 3f : 21f)) : Mathf.Abs(jolt) * 0.18f + (float)f * high * 0.8f), 0);
                    o.Bits[0].localRotation = Quaternion.Euler(on ? now * 300f : jolt * 9f, 0, on ? now * 170f : jolt * 6f);
                    Jet(o, 1, now, warn ? 0.22 * u : f, (k, tm) =>
                    {
                        float a = Mathf.Repeat(RockMesh.Hash(k, 1, 8410) + tm * (h.Id == "steam" ? 0.9f : 1.3f), 1f), w = k * 2.4f;
                        float r = (h.Id == "steam" ? 0.35f + 1.3f * a : 0.25f + 1.5f * a * a) * (float)Math.Max(0.2, f);
                        float y = h.Id == "steam" ? a * high : high * 4f * a * (1f - a) * (0.75f + 0.25f * RockMesh.Hash(k, 2, 8410));
                        return (new Vector3(Mathf.Cos(w) * r, 0.2f + y * (float)Math.Max(0.25, f), Mathf.Sin(w) * r), h.Id == "steam" ? 0.6f + 1.15f * a : 0.24f);
                    });
                    break;
                }
                case "hydrant":
                case "pipe":
                {
                    b.localPosition = U(p, o.Y);
                    double f = ManorMotion.Out(h, t, 0.35, 0.8);
                    var src = U(o.From) - U(p);
                    src.y = h.Id == "pipe" ? 2.6f : 0.68f;
                    Shown(o.Pool, f > 0.02);
                    o.Pool!.transform.localPosition = Vector3.up * 0.08f;
                    o.Pool.transform.localScale = new Vector3((float)(h.R * f), 1f, (float)(h.R * f));
                    if (h.Id == "hydrant")
                        o.Bits[0].localRotation = Along(p - o.From) * Quaternion.Euler(0, 0, jolt * 7f);
                    Jet(o, 1, now, warn ? Math.Max(0.12 * u, f) : f, (k, tm) =>
                    {
                        float a = Mathf.Repeat(RockMesh.Hash(k, 1, 8411) + tm * (Calm.On ? 0.5f : 1.7f), 1f);
                        var q = Vector3.Lerp(src, new Vector3((RockMesh.Hash(k, 2, 8411) - 0.5f) * 1.9f * a, 0.15f, (RockMesh.Hash(k, 3, 8411) - 0.5f) * 1.9f * a), a * (float)Math.Max(0.25, f));
                        q.y += 4f * a * (1f - a) * (h.Id == "pipe" ? 0.35f : 1.1f);
                        return (q, 0.2f + 0.1f * a);
                    });
                    break;
                }
                case "sparks":
                {
                    b.localPosition = U(p, o.Y + 0.08);
                    Jet(o, 0, now, on ? 1.0 : (Calm.On ? warn : warn && Mathf.Repeat(now * 3f, 1f) < 0.35f)? 0.4 * u : 0.0, (k, tm) =>
                    {
                        float a = Mathf.Repeat(RockMesh.Hash(k, 1, 8412) + tm * (Calm.On ? 0.8f : 2.1f), 1f), w = k * 2.4f + Mathf.Floor(RockMesh.Hash(k, 1, 8412) + tm * (Calm.On ? 0.8f : 2.1f)) * 1.7f;
                        return (new Vector3(Mathf.Cos(w) * a * 1.6f, 3.4f * a * (1f - a) * (0.4f + RockMesh.Hash(k, 2, 8412)), Mathf.Sin(w) * a * 1.6f), 0.07f * (1.2f - a));
                    });
                    break;
                }
                case "wet_cement":
                {
                    b.localPosition = U(p, o.Y);
                    double f = ManorMotion.Out(h, t, h.Warn * 0.5, 1.2);
                    Shown(o.Pool, f > 0.02);
                    o.Pool!.transform.localPosition = Vector3.up * 0.085f;
                    o.Pool.transform.localScale = new Vector3((float)(h.R * f), 1f, (float)(h.R * f));
                    Jet(o, 0, now, warn ? 0.5 + 0.5 * u : 0.0, (k, tm) =>
                    {   // a bucketful from above
                        float a = Mathf.Repeat(k / 10f + (float)u * 2.4f, 1f);
                        return (new Vector3((RockMesh.Hash(k, 1, 8413) - 0.5f) * 0.8f, 9f * (1f - a * a), (RockMesh.Hash(k, 2, 8413) - 0.5f) * 0.8f), 0.3f);
                    });
                    break;
                }
                case "express":
                {
                    bool there = CityMotion.Express(h, t, out double along);
                    Shown(b, there);
                    if (!there)
                        break;
                    for (int k = 0; k < 3; k++)
                    {
                        var (at, d) = CityMotion.ExpressTrack(h, along + 6.0 - 6.0 * k, ExpressSide);
                        o.Bits[k].localPosition = U(at, o.Y + 0.05 + 0.02 * Mathf.Sin(now * (Calm.On ? 3f : 30f) + k));
                        o.Bits[k].localRotation = Along(d);
                    }
                    break;
                }
                case "gator":
                {
                    double f = ManorMotion.Out(h, t, 0.35, 0.7);
                    var d = o.From * -1f;
                    var home = OnRoad(h.A) + o.From * 9.4f;
                    b.localPosition = U(Vec2.Lerp(home, p + d * 0.0f, (float)f) + d * (warn ? 0.7f * (float)u : 0f) * (float)(1.0 - f), o.Y + 0.1 + (1.0 - f) * 0.7 + 0.9 * f * (1.0 - f));
                    b.localRotation = Along(d);
                    float open = on ? 4f + 34f * Mathf.Abs(Mathf.Cos((float)(u * h.On) * 5.5f)) : warn ? 26f * (float)u : 5f + 3f * Mathf.Sin(now * 1.3f);
                    o.Bits[0].localRotation = Quaternion.Euler(-open, 0, 0);
                    o.Bits[1].localRotation = Quaternion.Euler(open * 0.35f, 0, 0);
                    break;
                }
                case "cab_rank":
                {
                    var (at, turn, away) = RankPose(h, o.From, t);
                    float hop = Hop(o, at, Vec2.Normalize(h.B - h.A), 4f) * (float)away;   // (never while it's on the road)
                    b.localPosition = U(at, 0.05 + Math.Abs(jolt) * 0.04 + 2.3 * hop);
                    b.localRotation = turn;
                    break;
                }
                case "hot_dog_cart":
                {
                    double aside = CityMotion.Aside(h, t);
                    var road = OnRoad(p);
                    var o2 = Vec2.Distance(p, road) > 0.1f ? Vec2.Normalize(p - road) : o.From;
                    var at = p + o2 * (float)(aside * CartOut);
                    b.localPosition = U(at, 0.05 + 2.3 * Hop(o, at, new Vec2(-o2.Y, o2.X), 1f) * (float)aside);
                    b.localRotation = Along(new Vec2(-o2.Y, o2.X)) * Quaternion.Euler(0, on ? now * 260f : (float)(1.0 - aside) * 200f, on ? 7f * Mathf.Sin(now * (Calm.On ? 8.5f : 17f)) : 0f);
                    if (o.Bits.Count > 0)
                    {   // the seller, after it (at arm's length, not on the road's middle)
                        o.Bits[0].localRotation = Quaternion.Inverse(b.localRotation) * Along(-o2);
                        o.Bits[0].localPosition = Quaternion.Inverse(b.localRotation) * ((U(o2) - U(Vec2.Zero)) * (float)(1.3 + (1.0 - aside) * 1.9) + Vector3.up * (aside < 0.99 ? Mathf.Abs(Mathf.Sin(now * (Calm.On ? 5.5f : 11f))) * 0.3f : 0f));
                    }
                    break;
                }
            }
        }

        /// <summary>The pieces from `first` on: hidden below `much`, else where `at` puts them (a piece and a time: its place, its size). Puffs
        /// thin out as they grow; streaks lie along their way. Water throws up foam where it lands.</summary>
        void Jet(Act o, int first, float now, double much, Func<int, float, (Vector3 P, float R)> at)
        {
            int n = o.Bits.Count - first;
            for (int k = 0; k < n; k++)
            {
                var b = o.Bits[first + k];
                bool on = k < n * Math.Sqrt(Math.Max(0.0, much)) - 0.01;
                Shown(b, on);
                if (!on)
                    continue;
                var (p, r) = at(k, now);
                b.localPosition = p;
                if (o.Streaks)
                {
                    var way = at(k, now + 0.02f).P - p;
                    if (way.sqrMagnitude > 0.6f)
                        way = p - at(k, now - 0.02f).P;   // (it starts over in between)
                    way = o.Body.TransformVector(way);
                    SoftPuff.Lay(b, way, r, Mathf.Clamp(way.magnitude * 3.2f, r * 1.6f, 0.95f));
                    continue;
                }
                b.localScale = Vector3.one * r;
                if (!o.Soft)
                    continue;
                SoftPuff.Face(b, k * 47f + now * (k % 2 == 0 ? 16f : -13f));
                SoftPuff.Fade(b.GetComponent<Renderer>(), _mpb!, Mathf.Min(1f, (1.85f - r) * 1.3f));
            }
            float lands = o.H.Id == "water_main" ? 1.5f : 0.7f;
            for (int k = 0; k < o.Foam.Count; k++)
            {
                var f = o.Foam[k];
                Shown(f, much > 0.3);
                if (much <= 0.3)
                    continue;
                float a = Mathf.Repeat(RockMesh.Hash(k, 1, 8414) + now * (Calm.On ? 0.5f : 1.6f), 1f), w = k * 2.4f + Mathf.Floor(RockMesh.Hash(k, 1, 8414) + now * (Calm.On ? 0.5f : 1.6f)) * 1.3f;
                f.transform.localPosition = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w)) * (lands * (0.45f + 0.55f * a)) + Vector3.up * (0.22f + 0.5f * a * (1f - a) * 2f);
                f.transform.localScale = Vector3.one * (0.22f + 0.34f * a);
                SoftPuff.Face(f.transform, k * 61f);
                SoftPuff.Fade(f, _mpb!, 1.6f * (1f - a));
            }
        }

        // ------------------------------------------------------------------ the city's own

        AmbientMode _ambientMode;
        bool _hasAmbient;
        Light? _sun;
        float _sunI, _inside, _lobbyLit;
        Color _fog;

        /// <summary>The light where the camera is (dusk, lamplight indoors, tunnels), and the rush hour: windows and lamps flare, the traffic roars.</summary>
        void CityFrame(double t, float now)
        {
            float w = (float)CityMotion.Rush(T.Erupt, t);
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = AmbientMode.Flat;
            }
            var cam = Camera.main;
            float inside = 0f;
            bool lobby = false;
            if (cam != null)
            {
                var at = Root.InverseTransformPoint(cam.transform.position);
                var q = V(at.x, at.z * Mathf.Sign(U(V(0, 1)).z));
                lobby = at.y > -0.5f && at.y < T.Rooms[0].High && T.Rooms[0].Floor.HasPoint(q);
                inside = at.y < -0.5f && T.DipAt(q).Dip is KartDip dip && dip.RoofedAt(T.DipAt(q).S) || at.y < T.Rooms[0].High && T.Rooms[0].Floor.HasPoint(q) ? 1f : 0f;
            }
            _inside = Mathf.MoveTowards(_inside, inside, Time.deltaTime * (Calm.On ? 1.2f : 2.5f));
            _lobbyLit = Mathf.MoveTowards(_lobbyLit, lobby ? 1f : 0f, Time.deltaTime * 2.5f);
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
                _sun.intensity = _sunI * Mathf.Lerp(1f, 0.05f, _inside);
                RenderSettings.fogColor = Color.Lerp(_fog, new Color(0.1f, 0.1f, 0.1f), _inside);
            }
            RenderSettings.ambientLight = Color.Lerp(new Color(1.25f, 1.06f, 1.02f), Color.Lerp(new Color(0.55f, 0.52f, 0.5f), new Color(0.82f, 0.74f, 0.66f), _lobbyLit), _inside);
            float beat = Calm.On ? 0.5f : 0.5f + 0.5f * Mathf.Sin(now * 9f);
            foreach (var m in _wall)
                m.SetColor(EmitId, Color.white * (1.4f + 0.9f * w));
            _shop.SetColor(EmitId, Color.white * (1.4f + 0.7f * w));
            _red.SetColor(EmitId, new Color(3f, 0.3f, 0.15f) * ((Calm.On ? 1f - 0.5f * w : 1f - w * (1f - beat))));
            _green.SetColor(EmitId, new Color(0.2f, 3f, 0.7f) * ((Calm.On ? 0.5f * w : w * (1f - beat))));
            for (int i = 0; i < _lights.Count; i++)
                _lights[i].L.intensity = _lights[i].I * ((Calm.On ? 1f + 0.15f * w : 1f + 0.25f * w * Mathf.Sin(now * 9f + i)));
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

        /// <summary>The express going by, the ball and the burst main close to.</summary>
        public override double ShakeAt(Vec3 p)
        {
            double s = 0.0;
            var q = new Vec2(p.X, p.Z);
            foreach (var h in T.Hazards)
            {
                if (h.At(_t0).S != KartHazardState.Active)
                    continue;
                double d = Vec2.Distance(q, h.Pos(_t0));
                if (h.Id == "express" && p.Y < 0.0)
                    s += 0.07 * Math.Max(0.0, 1.0 - d / 32.0);
                else if (h.Id == "wrecking_ball" || h.Id == "water_main")
                    s += 0.03 * Math.Max(0.0, 1.0 - d / 14.0);
            }
            return Math.Min(s, 0.12);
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
                foreach (var (ev, at, far, loud) in Rush)
                    if (At(e, at))
                    {   // from all round, over whoever's looking (no horns: the owner)
                        var c = Camera.main;
                        float a = RockMesh.Hash((int)(at * 10.0), 2, 8420) * 6.28f;
                        var from = c != null ? Root.InverseTransformPoint(c.transform.position) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * far : Vector3.zero;
                        AudioSystem.At(ev, new Vec3(from.x, 3f, from.z * Mathf.Sign(U(V(0, 1)).z)), loud, 0.94 + 0.12 * RockMesh.Hash((int)(at * 10.0), 4, 8420));
                    }
            foreach (var h in T.Hazards)
                foreach (var (id, warn, hit) in Cues)
                {
                    if (id != h.Id)
                        continue;
                    var p = W3(h.Pos(t), 1.0 + GroundH(OnRoad(h.Pos(t))));
                    if (warn != "" && At(h, 0.0)) AudioSystem.At(warn, p, warn == "kart_beepback" ? 0.4 : 0.8, 1.0);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, 1.0, 1.0);
                }
        }

        /// <summary>The rush hour: the avenue's roar swelling, a siren blocks away, everybody complaining. What, when, how far off, how loud.</summary>
        static readonly (string Event, double At, float Far, double Loud)[] Rush =
        {
            ("city_traffic", 0.05, 9f, 0.8), ("city_voices", 0.9, 8f, 0.6), ("city_siren", 1.6, 20f, 0.5), ("city_traffic", 2.9, 11f, 0.9), ("city_voices", 4.2, 10f, 0.65),
            ("city_traffic", 5.8, 9f, 0.9), ("city_siren", 6.6, 24f, 0.45), ("city_voices", 7.3, 9f, 0.6), ("city_traffic", 8.6, 12f, 0.7),
        };

        /// <summary>Hazard, its warning's sound, its hit's ("" = none).</summary>
        static readonly (string Id, string Warn, string Hit)[] Cues =
        {
            ("cab", "city_rev", "kart_skid"), ("garbage_truck", "kart_beepback", "clunk"), ("steam", "clunk", "steam"), ("hydrant", "clink", "hose_spray"),
            ("sparks", "ltw_zap", "ltw_zap"), ("express", "city_rails", "st_robot_step"), ("wrecking_ball", "creak", "whoosh"), ("wet_cement", "clunk", "splat"),
            ("pipe", "glug", "ltw_splash"), ("gator", "fil_en_hiss", "st_claw"), ("water_main", "lw_wall_crack", "splash"), ("cab_rank", "city_rev", "kart_skid"),
            ("hot_dog_cart", "jingle", "veh_crash_cart"),
        };
    }
}
