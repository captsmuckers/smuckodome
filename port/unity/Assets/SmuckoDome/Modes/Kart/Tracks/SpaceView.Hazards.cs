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
    /// Star Station's timed hazards as drawn (Core's KartHazards on the race clock, <see cref="StarMotion"/>): each marks its reach on the deck
    /// through its warning and is exactly on it while active. And the breach: the alarm, the red light, everything loose flying down the
    /// station, the big meteors through the roof.
    /// </summary>
    public sealed partial class SpaceView
    {
        static readonly int EmitId = Shader.PropertyToID("_EmissionColor"), BaseId = Shader.PropertyToID("_BaseColor"), MapId = Shader.PropertyToID("_BaseMap");
        static readonly Color WarnC = new Color(2.7f, 0.7f, 0.08f);

        sealed class Act
        {
            public KartHazard H = null!;
            public Transform Body = null!;
            public Transform? Part, Part2;
            public Renderer? Mark, Pool, Flash, Sign;
            public readonly List<Renderer> Puffs = new List<Renderer>();
            public readonly List<Transform> Bits = new List<Transform>();
            public Critter? It;
            /// <summary>Its number among its own kind; how high the roof is over it.</summary>
            public int K;
            public double Roof, SignFor = -1.0;
            public Vec2 SignAt = new Vec2(float.MaxValue, 0);
        }

        readonly List<Act> _acts = new List<Act>();
        MaterialPropertyBlock? _mpb;
        double _t0;

        void HazardLooks()
        {
            _mpb = new MaterialPropertyBlock();
            var warn = Mats.Glowing(new Color(0.2f, 0.06f, 0.01f), WarnC, "star_warn");
            var steam = SoftPuff.Mat(new Color(0.88f, 0.97f, 1f, 0.75f), "star_steam");
            var spore = SoftPuff.Mat(new Color(0.75f, 1.25f, 0.35f, 0.6f), "star_spore");
            var fire = SoftPuff.Mat(new Color(1.7f, 0.62f, 0.16f, 0.7f), "star_fire");
            var plasma = SoftPuff.Mat(new Color(0.5f, 2.3f, 2.0f, 0.8f), "star_jet");
            var air = SoftPuff.Mat(new Color(0.8f, 0.95f, 1.1f, 0.5f), "star_air", true);
            var cool = Mats.Lit(new Color(0.1f, 0.75f, 0.95f), "star_coolant");
            cool.SetFloat("_Smoothness", 0.95f);
            var frost = Mats.Unlit(new Color(0.75f, 0.92f, 1f, 0.4f), "star_frost", true);
            Mesh disc = RockMesh.Ring(0f), ring = RockMesh.Ring(0.86f);
            var count = new Dictionary<string, int>();
            foreach (var h in T.Hazards)
            {
                count.TryGetValue(h.Id, out int k);
                count[h.Id] = k + 1;
                var o = new Act { H = h, Body = Node("hazard " + h.Id), K = k };
                if (h.R > 0.0)
                {
                    o.Mark = RockMesh.Put(Root, "warning", ring, warn, false)!.GetComponent<Renderer>();
                    o.Mark.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R);
                }
                else if (h.Id != "tram")
                    o.Mark = Frame(h, warn);
                switch (h.Id)
                {
                    case "lander":
                        Ship(o.Body, 2, 0.62f);
                        GridlockView.Person(Node("pilot", o.Body), 641, C.Teal, true, C.Orange);
                        o.Body.GetChild(o.Body.childCount - 1).localPosition = new Vector3(0, 1.05f, 1.9f);
                        o.Body.GetChild(o.Body.childCount - 1).localScale = Vector3.one * 0.62f;
                        Puff(o, 14, steam);
                        break;
                    case "tram": TramCar(o); break;
                    case "laser_grid": LaserPosts(o); break;
                    case "bulkhead": Door(o); break;
                    case "core_vent":
                    {
                        // a grating in the deck the size of what comes out of it, and a pipe to it from the core
                        var m = new ToyMesh();
                        m.Box(Vector3.up * 0.03f, new Vector3((float)h.HalfW * 2f, 0.06f, (float)h.HalfL * 2f), C.Black);
                        for (int q = 0; q < 9; q++)
                            m.Box(new Vector3(0, 0.07f, -(float)h.HalfL + 0.25f + q * ((float)h.HalfL * 2f - 0.5f) / 8f), new Vector3((float)h.HalfW * 2f, 0.05f, 0.12f), C.Gold);
                        m.Put(o.Body, "grating", false);
                        o.Body.localPosition = L(h.A, 0.03);
                        o.Body.localRotation = Along(h.Dir);
                        Puff(o, 26, plasma);
                        o.Flash = Glare(o.Body, new Color(0.3f, 1.6f, 1.4f, 0.5f), new Vector3((float)h.HalfW, 1f, (float)h.HalfL), disc);
                        break;
                    }
                    case "specimen":
                        o.It = Specimen(o.Body, null);
                        Puff(o, 8, steam);
                        break;
                    case "micrometeor": case "meteor":
                    {
                        float r = h.Id == "meteor" ? 1.5f : 0.62f;
                        o.Part = RockMesh.Put(o.Body, "rock", RockMesh.Ball(k * 7 + 3, 0.34f, false, 9, 7), Mats.Lit(new Color(0.24f, 0.17f, 0.15f), "star_rock"), true)!.transform;
                        o.Part.localScale = Vector3.one * r;
                        o.Part2 = RockMesh.Put(o.Body, "glow", RockMesh.Ball(k * 5 + 1, 0.4f, true, 9, 7), Mats.Unlit(new Color(2.8f, 0.9f, 0.2f), "star_hot"), false)!.transform;
                        o.Part2.localScale = Vector3.one * r * 0.86f;
                        o.Pool = RockMesh.Put(Root, "scorch", disc, Mats.Unlit(new Color(1.9f, 0.55f, 0.12f, 0.75f), "star_scorch", true), false)!.GetComponent<Renderer>();
                        Puff(o, h.Id == "meteor" ? 16 : 7, fire);
                        break;
                    }
                    case "dead_satellite": Satellite(o); break;
                    case "flytrap": Trap(o); break;
                    case "spores":
                        new ToyMesh().Lathe(new Vector3(0, 0, 0), C.Purple, new[] { (0f, 0f), (0.35f, 0.02f), (0.5f, 0.3f), (0.4f, 0.55f), (0.16f, 0.62f), (0.2f, 0.7f), (0f, 0.66f) }, 12).Put(o.Body, "puffball", true);
                        Puff(o, 26, spore);
                        break;
                    case "coolant":
                        o.Pool = RockMesh.Put(o.Body, "coolant", disc, cool, false)!.GetComponent<Renderer>();
                        Puff(o, 8, steam);
                        break;
                    case "rupture":
                        o.Pool = Slab_(h, frost);
                        Puff(o, 22, air);
                        Puff(o, 8, steam);
                        break;
                    case "vacuum":
                        Puff(o, 16, air);
                        break;
                }
                o.Roof = Ceiling(h.Pos(0.0));
                if (h.Id != "tram" && h.Id != "vacuum")
                    o.Sign = Sign(warn);
                _acts.Add(o);
            }
            Hatches();
            for (int k = 0; k < 90; k++)
            {   // (papers, cups, somebody's hat)
                var c = new[] { C.White, C.Cream, C.White, C.Orange, C.Teal }[k % 5];
                var g = Node("loose");
                (k % 6 == 5 ? new ToyMesh().Lathe(Vector3.zero, C.Red, new[] { (0f, 0f), (0.07f, 0f), (0.1f, 0.2f) }, 7) : new ToyMesh().Box(Vector3.zero, new Vector3(0.28f, 0.01f, 0.38f), c)).Put(g, "loose", false);
                Shown(g, false);
                _loose.Add(g);
            }
            for (int k = 0; k < 14; k++)
            {
                var r = RockMesh.Put(_sky!, "shooting", SoftPuff.Quad, fire, false)!.GetComponent<Renderer>();
                r.sharedMaterial = _streakM ??= SoftPuff.Mat(new Color(2.6f, 1.3f, 0.5f, 0.95f), "star_shooting", true);
                _shooting.Add(r);
            }
            BeaconLamps();
        }

        Material? _streakM;
        readonly List<Transform> _loose = new List<Transform>();
        readonly List<Renderer> _shooting = new List<Renderer>();
        readonly List<(Transform T, Renderer R)> _beacons = new List<(Transform, Renderer)>();
        readonly List<(Transform Leaf, float Side)> _hatches = new List<(Transform, float)>();

        /// <summary>How far over the deck the roof is there (the hull: the sky).</summary>
        double Ceiling(Vec2 p)
        {
            if (T.Rooms[0].Floor.HasPoint(p)) return T.Rooms[0].High - 1.0;
            if (InHall(p)) return 30.0;
            if (InRing(p) && RingAngle(p) > _ringA0 && RingAngle(p) < _ringA1) return RingHigh;
            if (InDomeWall(p)) return 24.0;
            foreach (var c in _ways)
                for (double u = Math.Min(c.L0, c.R0); u < Math.Max(c.L1, c.R1); u += 0.05)
                    if (Vec2.Distance(By(u, 0), p) < WallOff)
                        return c.High;
            return 45.0;
        }

        void Puff(Act o, int n, Material m)
        {
            for (int k = 0; k < n; k++)
            {
                var r = RockMesh.Put(Root, "puff", SoftPuff.Quad, m, false)!.GetComponent<Renderer>();
                Shown(r, false);
                o.Puffs.Add(r);
            }
        }

        static Renderer Glare(Transform at, Color c, Vector3 size, Mesh mesh)
        {
            var r = RockMesh.Put(at, "glare", mesh, Mats.Unlit(c, "star_glare", true, true), false)!.GetComponent<Renderer>();
            r.transform.localScale = size;
            r.transform.localPosition = Vector3.up * 0.12f;
            return r;
        }

        /// <summary>How long before a hazard's own warning its sign lights up (s): at 19 m/s the marks on the deck alone are seen late.</summary>
        public const double SignEarly = 1.1;
        Mesh? _sign;

        /// <summary>A danger sign made of light: a triangle and its stroke, two sides, 1.5 m tall. No collider.</summary>
        Renderer Sign(Material warn)
        {
            if (_sign == null)
            {
                var m = new RockMesh();
                var c = new[] { new Vector3(-0.95f, 0, 0), new Vector3(0.95f, 0, 0), new Vector3(0, 1.6f, 0) };
                var mid = new Vector3(0, 0.55f, 0);
                foreach (var face in new[] { Vector3.forward, Vector3.back })
                {
                    for (int k = 0; k < 3; k++)
                        m.Quad(c[k], c[(k + 1) % 3], Vector3.Lerp(c[(k + 1) % 3], mid, 0.24f), Vector3.Lerp(c[k], mid, 0.24f), face);
                    m.Quad(new Vector3(-0.1f, 1.02f, 0), new Vector3(0.1f, 1.02f, 0), new Vector3(0.055f, 0.52f, 0), new Vector3(-0.055f, 0.52f, 0), face);
                    m.Quad(new Vector3(-0.09f, 0.42f, 0), new Vector3(0.09f, 0.42f, 0), new Vector3(0.09f, 0.26f, 0), new Vector3(-0.09f, 0.26f, 0), face);
                }
                var g = m.Commit(Root, "sign", warn, false)!;
                _sign = g.GetComponent<MeshFilter>().sharedMesh;
                return g.GetComponent<Renderer>();
            }
            return RockMesh.Put(Root, "sign", _sign, warn, false)!.GetComponent<Renderer>();
        }

        /// <summary>Which way the road runs nearest to p.</summary>
        Vec2 RoadWay(Vec2 p)
        {
            double at = 0.0;
            float best = float.MaxValue;
            for (double s = 0.0; s < T.LapLen; s += 1.0)
            {
                float d = Vec2.DistanceSquared(T.AtLap(s), p);
                if (d < best)
                    (best, at) = (d, s);
            }
            return Vec2.Normalize(T.AtLap(Math.Min(at + 1.0, T.LapLen - 0.01)) - T.AtLap(Math.Max(at - 1.0, 0.0)));
        }

        /// <summary>The sign over where it's about to happen: up a second before its warning, amber; red and steady to the hit, and gone with it.</summary>
        void SignFrame(Act o, double t, KartHazardState st, double u)
        {
            var h = o.H;
            bool soon = st == KartHazardState.Idle && h.At(t + SignEarly).S == KartHazardState.Warn, warn = st == KartHazardState.Warn;
            float grow = Calm.Level(o, soon || warn ? 1f : 0f);   // (it comes up once, stands there, steady, and shrinks away)
            Shown(o.Sign, grow > 0.01f);
            if (!soon && !warn)
            {
                o.Sign!.transform.localScale = Vector3.one * grow;
                o.SignFor = -1.0;
                return;
            }
            var p = soon ? h.Pos(t + SignEarly) : h.Pos(t);
            if (o.SignFor < 0.0)
                o.SignFor = t;
            var x = o.Sign!.transform;
            if (o.SignAt != p)
            {
                o.SignAt = p;
                var way = RoadWay(p);
                x.localPosition = L(p - way * 1.5f, 2.9);
                x.localRotation = Along(way);
            }
            float beat = 0.5f + 0.5f * Mathf.Sin((float)(6.0 * u + 9.0 * u * u) * Mathf.PI);   // (faster and faster to the hit)
            x.localScale = Vector3.one * grow * (warn ? Calm.On ? 0.85f + 0.2f * Calm.Mark(h, t) : 1.0f + 0.12f * beat : 0.85f);
            _mpb!.Clear();
            _mpb.SetColor(EmitId, Calm.Glow(o.Sign, warn ? WarnC * (Calm.On ? 1f : 0.55f + 0.75f * beat) : new Color(2.2f, 1.25f, 0.1f) * 0.8f, true));
            o.Sign.SetPropertyBlock(_mpb);
        }

        /// <summary>The box a hazard hits, drawn on the deck: its edge and a hatching.</summary>
        Renderer? Frame(KartHazard h, Material warn)
        {
            Vec2 a = h.A - h.Dir * (float)h.HalfL, b = h.B + h.Dir * (float)h.HalfL, d = Vec2.Normalize(b - a), n = Right(d);
            float len = Vec2.Distance(a, b), half = (float)(Math.Abs(Vec2.Dot(d, h.Dir)) > 0.7f ? h.HalfW : h.HalfL);
            var m = new RockMesh();
            Vector3 Q(float s, float l) => L(a + d * s + n * l, 0.1);
            int parts = Math.Max(1, (int)(len / 1.5f));
            for (int k = 0; k < parts; k++)
            {
                float s0 = len * k / parts, s1 = len * (k + 1) / parts;
                if (h.Shortcut < 0 && RoadDist(a + d * ((s0 + s1) * 0.5f)) > W * 0.5 + 1.0)
                    continue;
                foreach (float e in new[] { -1f, 1f })
                    m.Quad(Q(s0, e * half), Q(s1, e * half), Q(s1, e * (half - 0.2f)), Q(s0, e * (half - 0.2f)), Vector3.up);
                m.Quad(Q(s0, -half * 0.8f), Q(s0 + 0.28f, -half * 0.8f), Q(Mathf.Min(s1 + 0.28f, len), half * 0.8f), Q(Mathf.Min(s1, len), half * 0.8f), Vector3.up);
            }
            foreach (float s in new[] { 0f, len - 0.2f })
                m.Quad(Q(s, -half), Q(s + 0.2f, -half), Q(s + 0.2f, half), Q(s, half), Vector3.up);
            return m.Commit(Root, "warning", warn, false)?.GetComponent<Renderer>();
        }

        Renderer Slab_(KartHazard h, Material mat)
        {
            var m = new RockMesh();
            var n = Right(h.Dir);
            for (int k = 0; k < 4; k++)
            {
                Vec2 a = h.A + h.Dir * (float)(h.HalfL * (k * 0.5 - 1)), b = h.A + h.Dir * (float)(h.HalfL * (k * 0.5 - 0.5));
                m.Quad(L(a - n * (float)h.HalfW, 0.085), L(b - n * (float)h.HalfW, 0.085), L(b + n * (float)h.HalfW, 0.085), L(a + n * (float)h.HalfW, 0.085), Vector3.up);
            }
            return m.Commit(Root, "frost", mat, false)!.GetComponent<Renderer>();
        }

        // ------------------------------------------------------------------ what they look like

        /// <summary>The tram: a stubby carriage slung from its rail, 7.2 m by 2.6, lit inside, nobody in it but its driver.</summary>
        void TramCar(Act o)
        {
            var m = new ToyMesh();
            m.Box(new Vector3(0, 0.55f, 0), new Vector3(2.6f, 0.8f, 7.2f), C.Red).Box(new Vector3(0, 2.75f, 0), new Vector3(2.6f, 0.35f, 7.2f), C.Cream).Box(new Vector3(0, 3.0f, 0), new Vector3(1.8f, 0.25f, 6f), C.Red).Box(new Vector3(0, 0.98f, 0), new Vector3(2.66f, 0.12f, 7.26f), C.Gold);
            foreach (float x in new[] { -1f, 1f })
                for (int k = 0; k < 6; k++)
                    m.Box(new Vector3(x * 1.22f, 1.8f, -3.45f + k * 1.38f), new Vector3(0.16f, 1.7f, 0.16f), C.Cream);
            m.Box(new Vector3(0, 1.75f, 0), new Vector3(2.2f, 1.5f, 6.6f), C.Glass);
            foreach (float z in new[] { -1f, 1f })
            {
                m.Lathe(new Vector3(-0.8f, 0.62f, z * 3.62f), C.Lamp, new[] { (0f, 0f), (0.26f, 0.02f), (0f, 0.1f) }, 12, Quaternion.Euler(z * 90, 0, 0)).Lathe(new Vector3(0.8f, 0.62f, z * 3.62f), C.Lamp, new[] { (0f, 0f), (0.26f, 0.02f), (0f, 0.1f) }, 12, Quaternion.Euler(z * 90, 0, 0));
                m.Box(new Vector3(0, 0.2f, z * 3.6f), new Vector3(2.5f, 0.25f, 0.25f), C.Dark);
                m.Rod(new Vector3(0, 3.0f, z * 2.2f), new Vector3(0, 13.1f, z * 2.2f), 0.16f, C.Dark, 7).Box(new Vector3(0, 13.1f, z * 2.2f), new Vector3(0.9f, 0.5f, 1.2f), C.Grey);
            }
            for (int k = 0; k < 4; k++)
                m.Box(new Vector3(0, 0.98f + 0.02f, -2.6f + k * 1.7f), new Vector3(2.68f, 0.08f, 0.5f), C.Black);
            // the driver: a skeleton in a cap, one hand on the bell
            var z0 = new Vector3(0, 1.0f, 2.95f);
            m.Box(z0 + new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.6f, 0.3f), C.Navy).Ball(z0 + new Vector3(0, 1.05f, 0.05f), 0.24f, C.White, 1.1f).Ball(z0 + new Vector3(-0.09f, 1.08f, 0.24f), 0.06f, C.Black).Ball(z0 + new Vector3(0.09f, 1.08f, 0.24f), 0.06f, C.Black).Box(z0 + new Vector3(0, 0.9f, 0.23f), new Vector3(0.2f, 0.05f, 0.05f), C.Dark)
                .Lathe(z0 + new Vector3(0, 1.22f, 0), C.Navy, new[] { (0.25f, 0f), (0.27f, 0.12f), (0f, 0.16f) }, 12).Box(z0 + new Vector3(0, 1.24f, 0.24f), new Vector3(0.4f, 0.04f, 0.2f), C.Black);
            m.Put(o.Body, "tram", true);
        }

        /// <summary>Two posts either side of the inner lane, lenses down their insides; its beams are one mesh.</summary>
        void LaserPosts(Act o)
        {
            var h = o.H;
            var m = new ToyMesh();
            var beams = new RockMesh();
            float w = (float)h.HalfW, l = (float)h.HalfL;
            foreach (float z in new[] { -1f, 0f, 1f })
                foreach (float x in new[] { -1f, 1f })
                {   // (lenses let into the deck)
                    m.Lathe(new Vector3(x * (w - 0.1f), 0.02f, z * (l - 0.1f)), C.Dark, new[] { (0f, 0f), (0.24f, 0f), (0.2f, 0.09f), (0f, 0.1f) }, 10).Ball(new Vector3(x * (w - 0.1f), 0.08f, z * (l - 0.1f)), 0.1f, C.TailLamp, 0.5f);
                }
            void Beam(Vector3 a, Vector3 b)
            {
                var d = (b - a).normalized;
                Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized * 0.045f, v = Vector3.Cross(u, d);
                beams.Quad(a + u, a + v, b + v, b + u, u + v);
                beams.Quad(a + v, a - u, b - u, b + v, v - u);
                beams.Quad(a - u, a - v, b - v, b - u, -u - v);
                beams.Quad(a - v, a + u, b + u, b - v, u - v);
            }
            for (int k = 0; k < 5; k++)
            {
                float t = -1f + k * 0.5f;
                foreach (float y in new[] { 0.35f, 1.0f, 1.7f, 2.5f })
                    Beam(new Vector3(-w, y, t * l), new Vector3(w, y, t * l));
                Beam(new Vector3(t * w, 0.05f, -l), new Vector3(t * w, 3.0f, -l));
                Beam(new Vector3(t * w, 0.05f, l), new Vector3(t * w, 3.0f, l));
            }
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    Beam(new Vector3(x * w, 0.05f, z * l), new Vector3(x * w, 3.0f, z * l));
            m.Put(o.Body, "lenses", false);
            o.Part = beams.Commit(o.Body, "beams", Mats.Unlit(new Color(2.1f, 0.02f, 0.3f), "star_laser"), false)!.transform;
            o.Flash = Glare(o.Body, new Color(1.5f, 0.05f, 0.25f, 0.5f), new Vector3(w, 1f, l), RockMesh.Ring(0f));
            o.Body.localPosition = L(h.A, 0.04);
            o.Body.localRotation = Along(h.Dir);
        }

        /// <summary>Half a bulkhead: a slab on chains that drops out of the roof.</summary>
        void Door(Act o)
        {
            var h = o.H;
            float w = (float)h.HalfW, l = (float)h.HalfL;
            o.Part = Node("slab", o.Body);
            var m = new StationMesh(null);
            m.Box(new Vector3(0, 2.7f, 0), new Vector3(w * 2f, 5.4f, l * 2f), Quaternion.identity, new Color(0.7f, 0.72f, 0.76f), 3f, true);
            m.Commit(o.Part, "slab", _wall, true);
            var s = new StationMesh(null);
            s.Box(new Vector3(0, 0.55f, 0), new Vector3(w * 2f + 0.06f, 1.1f, l * 2f + 0.06f), Quaternion.identity, Color.white, 2f, true);
            s.Commit(o.Part, "slab stripes", _stripe);
            var t = new ToyMesh();
            foreach (float x in new[] { -0.7f, 0.7f })
                t.Rod(new Vector3(x * w, 5.3f, 0), new Vector3(x * w, 13f, 0), 0.12f, C.Dark);
            foreach (float z in new[] { -1f, 1f })
                t.Ball(new Vector3(0, 3.6f, z * l), 0.35f, C.TailLamp, 1f);
            t.Put(o.Part, "chains", false);
            o.Body.localPosition = L(h.A);
            o.Body.localRotation = Along(h.Dir);
        }

        void Satellite(Act o)
        {
            var m = new ToyMesh();
            m.Lathe(new Vector3(0, 0.9f, -1.1f), C.Gold, new[] { (0f, 0f), (0.7f, 0.02f), (0.78f, 0.4f), (0.78f, 1.8f), (0.6f, 2.2f), (0f, 2.25f) }, 8, Quaternion.Euler(90, 0, 0)).Lathe(new Vector3(0, 0.9f, 1.05f), C.White, new[] { (0f, 0f), (0.35f, 0.1f), (0.75f, 0.55f), (0.72f, 0.58f), (0.3f, 0.2f), (0f, 0.12f) }, 14, Quaternion.Euler(80, 0, 0))
                .Box(new Vector3(0.95f, 0.95f, -0.3f), new Vector3(0.5f, 0.1f, 1.5f), C.Blue, Quaternion.Euler(0, 0, 24)).Box(new Vector3(-0.92f, 0.7f, -0.2f), new Vector3(0.45f, 0.1f, 1.3f), C.Blue, Quaternion.Euler(8, 12, -48)).Rod(new Vector3(0, 1.5f, -0.6f), new Vector3(0.4f, 2.7f, -1.1f), 0.05f, C.Silver, 5).Ball(new Vector3(0.4f, 2.7f, -1.1f), 0.12f, C.TailLamp)
                .Box(new Vector3(0.1f, 1.62f, 0.2f), new Vector3(0.5f, 0.2f, 0.7f), C.Grey, Quaternion.Euler(12, 30, 8));
            o.Part = m.Put(o.Body, "satellite", true);
            Puff(o, 10, SoftPuff.Mat((Calm.On ? new Color(1.6f, 1.0f, 0.4f, 0.9f) : new Color(2.6f, 1.6f, 0.6f, 0.9f)), "star_spark", true));
        }

        /// <summary>The plant: a stem as thick as a barrel out of its burst bed, a head like a car's boot, teeth, a tongue.</summary>
        void Trap(Act o)
        {
            var h = o.H;
            o.Part = Node("head", o.Body);
            Transform jaw = Node("jaw", o.Part), brow = Node("brow", o.Part);
            o.Bits.Add(jaw);
            o.Bits.Add(brow);
            const float Long = 3.9f, Wide = 1.4f;
            jaw.localPosition = brow.localPosition = new Vector3(0, 0, -1.2f);
            ToyMesh Half(float up)
            {   // (a domed shell with a fat lip, spots, and teeth all round its front)
                var m = new ToyMesh();
                const float Mid = 1.95f;
                m.At = Matrix4x4.TRS(new Vector3(0, 0.1f * up, Mid), Quaternion.identity, new Vector3(Wide, up * 0.95f, Long * 0.55f));
                m.Lathe(Vector3.zero, C.Pink, new[] { (0f, 0f), (0.94f, 0f), (1.06f, 0.07f), (1.06f, 0.17f), (0.98f, 0.24f) }, 18);
                m.Lathe(Vector3.zero, C.Gator, new[] { (0.99f, 0.2f), (0.95f, 0.45f), (0.8f, 0.7f), (0.5f, 0.92f), (0f, 1f) }, 18);
                m.At = Matrix4x4.Scale(new Vector3(1f, up, 1f));
                foreach (var (x, y, z, r) in new[] { (0.55f, 0.82f, 1.5f, 0.24f), (-0.5f, 0.88f, 2.3f, 0.28f), (0.35f, 0.86f, 2.95f, 0.2f), (-0.75f, 0.62f, 1.2f, 0.2f), (0.95f, 0.5f, 2.3f, 0.2f) })
                    m.Ball(new Vector3(x, y, z), r, C.Green);
                for (int k = 0; k < 13; k++)
                {
                    float a = (k - 6f) * 0.31f;
                    m.Lathe(new Vector3(Mathf.Sin(a) * Wide * 0.93f, 0.16f, Mid + Mathf.Cos(a) * Long * 0.51f), C.Cream, new[] { (0.13f, 0f), (0.08f, -0.3f), (0f, k % 2 == 0 ? -0.62f : -0.46f) }, 7);
                }
                m.At = Matrix4x4.identity;
                return m;
            }
            Half(1f).Put(brow, "brow", true);
            Half(-1f).Rod(new Vector3(0, 0.05f, 0.4f), new Vector3(0.1f, 0.3f, 3.2f), 0.24f, C.Wine).Put(jaw, "jaw", true);
            var bed = new ToyMesh();
            for (int k = 0; k < 9; k++)
                bed.Box(new Vector3(Mathf.Cos(k * 0.7f) * 1.7f, 0.4f, Mathf.Sin(k * 0.7f) * 1.7f), new Vector3(0.9f, 1.0f, 0.25f), k % 4 == 1 ? C.Rust : C.Brown, Quaternion.Euler(20 * Hs(k, 1, 9801), 90 - k * 40f, 26 * Hs(k, 2, 9801)));
            var root = Node("bed");
            root.localPosition = L(Root_(h));
            bed.Put(root, "bed", false);
            for (int k = 0; k < 9; k++)
            {
                var b = Node("stem");
                new ToyMesh().Ball(Vector3.zero, 0.62f - 0.03f * k, k % 2 == 0 ? C.Gator : C.Green).Lathe(new Vector3(0, 0, 0), C.GatorPale, new[] { (0f, 0.4f), (0.1f, 0.5f), (0f, 0.95f) }, 5).Put(b, "stem", true);
                o.Bits.Add(b);
            }
        }

        /// <summary>Where the plant grows.</summary>
        static Vec2 Root_(KartHazard h) => h.A - h.Dir * 5.4f;

        /// <summary>The chute's two hatches, shut by the breach.</summary>
        void Hatches()
        {
            var pts = T.Shortcuts[0].Pts;
            foreach (var (p, d) in new[] { (Vec2.Lerp(pts[0], pts[1], 0.72f), pts[1] - pts[0]), (Vec2.Lerp(pts[2], pts[3], 0.62f), pts[3] - pts[2]) })
                foreach (float side in new[] { -1f, 1f })
                {
                    var n = Node("hatch");
                    n.localPosition = L(p);
                    n.localRotation = Along(d);
                    var leaf = Node("leaf", n);
                    var s = new StationMesh(null);
                    s.Box(new Vector3(side * ChuteOff * 0.5f, 3.2f, 0), new Vector3(ChuteOff, 6.4f, 0.5f), Quaternion.identity, Color.white, 2f, true);
                    s.Commit(leaf, "leaf", _stripe);
                    _hatches.Add((leaf, side));
                }
        }

        void BeaconLamps()
        {
            var red = Mats.Unlit(new Color(3.2f, 0.18f, 0.1f), "star_beacon");
            void Put(Vector3 at)
            {
                var g = Node("beacon");
                g.localPosition = at;
                new ToyMesh().Lathe(new Vector3(0, 0.25f, 0), C.Dark, new[] { (0f, 0f), (0.34f, 0f), (0.34f, 0.12f), (0f, 0.13f) }, 10).Put(g, "cap", false);
                var m = new RockMesh();
                m.Blob(Vector3.zero, 0.3f);
                var r = m.Commit(g, "bulb", red, false)!.GetComponent<Renderer>();
                _beacons.Add((g, r));
            }
            foreach (var c in _ways)
                foreach (var (a, _) in Steps(Math.Max(c.L0, c.R0), Math.Min(c.L1, c.R1), 13))
                    Put(U(By(a, 2.6), RoadY(a) + c.High - 0.45));
            for (double a = -35; a < 220; a += 22.5)
                Put(U(OnRing(a, 45), RingHigh - 0.5));
            for (int k = 0; k < 6; k++)
                Put(U(CoreC + V(Math.Cos(k * 1.047), Math.Sin(k * 1.047)) * 24.3f, Lie(CoreC + V(0, 20)) + 11.6));
            foreach (var p in new[] { V(-12, -20), V(12, -20), V(-12, 30), V(12, 30) })
                Put(U(p, 11.8));
        }

        // ------------------------------------------------------------------ every frame

        public override void Frame(double t, double dt)
        {
            if (!Draws || _mpb == null)
                return;
            float now = Time.time;
            double breach = StarMotion.Breach(T.Erupt, t);
            StationFrame(t, now, (float)breach);
            foreach (var o in _acts)
                ActFrame(o, t, now);
            LifeFrame(t, now);
            BreachFrame(t, now, breach);
            LightFrame(t, now, (float)breach);
            Sounds(_t0, t);
            _t0 = t;
        }

        /// <summary>What never stops: the sky wheeling, the reactor's hoops, the dishes, the field.</summary>
        void StationFrame(double t, float now, float breach)
        {
            for (int k = 0; k < _hoops.Count; k++)
                _hoops[k].localRotation = Quaternion.Euler(18f * Mathf.Sin(now * 0.7f + k * 2f), now * (k % 2 == 0 ? 55f : -80f), 24f * Mathf.Cos(now * 0.5f + k));
            for (int k = 0; k < _dishes.Count; k++)
                _dishes[k].localRotation = Quaternion.Euler(0, now * (k % 2 == 0 ? 9f : -13f) + k * 90, 0);
            _plasma?.SetTextureOffset(MapId, new Vector2(now * 0.13f, -now * (Calm.On ? 0.15f : 0.9f)));
            _plasma?.SetColor(BaseId, Color.Lerp(new Color(0.75f, 2.6f, 2.3f), new Color(2.8f, 0.9f, 0.6f), breach) * (Calm.On ? 0.9f + 0.04f * Mathf.Sin(now * 0.9f) : 0.9f + 0.1f * Mathf.Sin(now * 23f) + 0.12f * Mathf.Sin(now * 7f)));
            _haze?.SetTextureOffset(MapId, new Vector2(-now * (Calm.On ? 0.05f : 0.21f), -now * (Calm.On ? 0.2f : 1.5f)));
            _field?.SetTextureOffset(MapId, new Vector2(now * 0.02f, now * 0.11f));
        }

        /// <summary>Puffs from a line a to b upward: `much` of them.</summary>
        void Blow(Act o, float now, double much, Vec2 a, Vec2 b, float wide, float high, float size, float rate = 1f, int from = 0, int n = -1)
        {
            n = n < 0 ? o.Puffs.Count - from : n;
            for (int k = 0; k < n; k++)
            {
                var r = o.Puffs[from + k];
                bool on = k < n * much - 0.01;
                Shown(r, on);
                if (!on)
                    continue;
                float u = Hs(k, 1, 9811) + now * rate, f = Mathf.Repeat(u, 1f);
                int turn = Mathf.FloorToInt(u);
                var p = Vec2.Lerp(a, b, Hs(k, turn, 9812)) + V(Hs(k, turn, 9813) - 0.5, Hs(k, turn, 9814) - 0.5) * wide;
                r.transform.localPosition = L(p, 0.3 + high * f);
                r.transform.localScale = Vector3.one * (size * (0.5f + f));
                SoftPuff.Face(r.transform, k * 47f + now * (k % 2 == 0 ? 20f : -17f));
                SoftPuff.Fade(r, _mpb!, Mathf.Min(1f, 2.4f * (1f - f)));
            }
        }

        /// <summary>Streaks of air tearing from a to b.</summary>
        void Rush(Act o, float now, double much, Func<int, int, (Vector3 A, Vector3 B)> way, int n)
        {
            for (int k = 0; k < n; k++)
            {
                var r = o.Puffs[k];
                bool on = k < n * much - 0.01;
                Shown(r, on);
                if (!on)
                    continue;
                float u = Hs(k, 3, 9815) + now * ((Calm.On ? 0.6f + 0.4f * Hs(k, 4, 9815) : 1.6f + Hs(k, 4, 9815))), f = Mathf.Repeat(u, 1f);
                var (a, b) = way(k, Mathf.FloorToInt(u));
                r.transform.localPosition = Vector3.Lerp(a, b, f * f);
                SoftPuff.Lay(r.transform, Root.TransformVector(b - a), 0.07f, 0.9f + 1.1f * f);
                SoftPuff.Fade(r, _mpb!, Mathf.Sin(f * Mathf.PI));
            }
        }

        void ActFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u) = h.At(t);
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var p = h.Pos(t);
            if (o.Sign != null)
                SignFrame(o, t, st, u);
            if (o.Mark != null)
            {
                float mark = Calm.Mark(h, t);
                Shown(o.Mark, mark > 0.01f);
                if (mark > 0.01f)
                {
                    if ((warn || on) && h.R > 0.0)
                    {
                        o.Mark.transform.localPosition = L(p, 0.13);
                        o.Mark.transform.localRotation = Slant(p);
                    }
                    _mpb!.Clear();
                    _mpb.SetColor(EmitId, WarnC * mark);
                    o.Mark.SetPropertyBlock(_mpb);
                }
            }
            var b = o.Body;
            float jolt = warn ? Mathf.Sin(now * (Calm.On ? 3f : 46f)) * (float)u : 0f;
            switch (h.Id)
            {
                case "lander":
                {
                    StarMotion.Lander(h, t, out double away, out double y);
                    Shown(b, away < 0.999);
                    var at = p - V(62, 0) * (float)away;
                    b.localPosition = U(at, y + 0.06 + (y > 0.5 ? 0.12 * Math.Sin(now * 3) : 0));
                    b.localRotation = Along(h.Dir) * Quaternion.Euler((float)(-10 * away), (float)(80 * away * (1 - away) * 2), y > 0.3 ? 2.5f * Mathf.Sin(now * 2.2f) + jolt : 0);
                    double blow = y < 6 && !on ? 1.0 - y / 6.0 : on ? Math.Max(0, 1 - u * 3) : 0.0;
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        var r = o.Puffs[k];
                        bool seen = blow > 0.05 && away < 0.2;
                        Shown(r, seen);
                        if (!seen)
                            continue;
                        float f = Mathf.Repeat(Hs(k, 1, 9821) + now * (Calm.On ? 0.5f : 1.5f), 1f), a = k * 2.399f;
                        r.transform.localPosition = U(p + V(Math.Cos(a), Math.Sin(a)) * (1.5f + 4.5f * f), 0.5 + 0.5 * f);
                        r.transform.localScale = Vector3.one * (0.5f + 1.1f * f);
                        SoftPuff.Face(r.transform, k * 40f);
                        SoftPuff.Fade(r, _mpb!, (float)blow * (1f - f));
                    }
                    break;
                }
                case "tram":
                {
                    bool there = StarMotion.Tram(h, t, out double round, out double lift);
                    Shown(b, there);
                    if (!there)
                        break;
                    double a = RingAngle(h.A) + round;
                    var at = OnRing(a, Vec2.Distance(h.A, h.Hub));
                    b.localPosition = U(at, 0.12 + lift);
                    b.localRotation = Along(OnRing(a - 1, 50) - OnRing(a, 50)) * Quaternion.Euler(0, 0, 1.6f * Mathf.Sin(now * 5f) + 5f * (float)Math.Min(1, lift));
                    break;
                }
                case "laser_grid":
                {
                    double f = ManorMotion.Out(h, t, 0.06, 0.12);
                    bool seen = f > 0.02 || (Calm.On ? warn : (warn && Mathf.Sin((float)(u * u) * 60f) > 0.86f));
                    Shown(o.Part, seen);
                    Shown(o.Flash, f > 0.02);
                    if (seen)
                        o.Part!.localScale = new Vector3(1f, (float)Math.Max((Calm.On ? 0.06 * Calm.Mark(h, t) : 0.04), f), 1f);
                    break;
                }
                case "bulkhead":
                {
                    double f = ManorMotion.Out(h, t, 0.3, 0.9);
                    o.Part!.localPosition = new Vector3(0, 9.3f * (1f - (float)(f * f)) + (warn ? 0.06f * jolt : 0f), 0);
                    break;
                }
                case "core_vent":
                {
                    double f = ManorMotion.Out(h, t, 0.12, 0.5);
                    Blow(o, now, warn ? 0.16 * u : f, p - h.Dir * 1.5f, p + h.Dir * 1.5f, 3.4f, f > 0.3 ? 8f : 1.6f, f > 0.3 ? 1.25f : 0.35f, 1.7f);
                    Shown(o.Flash, f > 0.02 || warn);
                    if (o.Flash != null && (f > 0.02 || warn))
                    {
                        _mpb!.Clear();
                        _mpb.SetColor(BaseId, new Color(0.3f, 1.6f, 1.4f, 0.6f) * (float)Math.Max(f, 0.35 * u));
                        o.Flash.SetPropertyBlock(_mpb);
                    }
                    break;
                }
                case "specimen": SpecimenFrame(o, t, now, p, warn, u); break;
                case "micrometeor": case "meteor":
                {
                    bool large = h.Id == "meteor";
                    double y = StarMotion.Falling(h, t, o.Roof + (large ? 6 : 0), large ? 0.55 : 0.5, out double there);
                    if (InHall(p) == false && o.Roof < 45 && y > Ceiling(p) + 0.5 && !OnHullSpot(p))
                        there = 0;   // (it hasn't come through the roof yet)
                    Shown(b, there > 0.02);
                    float r = large ? 1.5f : 0.62f;
                    if (there > 0.02)
                    {
                        var slant = new Vector3(0.35f, 1f, 0.2f);
                        b.localPosition = L(p, 0) + slant * (float)y + Vector3.up * (y > 0 ? r : r * 0.55f);
                        o.Part!.localRotation = o.Part2!.localRotation = Quaternion.Euler((float)y * 40f, (float)y * 23f, 0);
                        float hot = on ? 1f - 0.35f * (float)u : 1f;
                        o.Part.localScale = Vector3.one * r * (float)there;
                        o.Part2.localScale = Vector3.one * r * (y > 0 ? 1.12f : 0.7f + 0.27f * hot) * (float)there;
                    }
                    double burn = on ? 1.0 - 0.5 * u : there * 0.5;
                    Shown(o.Pool, burn > 0.02 && y <= 0);
                    if (o.Pool != null && y <= 0)
                    {
                        o.Pool.transform.localPosition = L(p, 0.09);
                        o.Pool.transform.localRotation = Slant(p);
                        o.Pool.transform.localScale = Vector3.one * (float)(h.R * (0.7 + 0.3 * burn));
                        SoftPuff.Fade(o.Pool, _mpb!, (Calm.On ? (float)burn * 0.9f : (float)burn * (0.75f + 0.25f * Mathf.Sin(now * 17f))));
                    }
                    if (y > 0 && there > 0.02)
                        for (int k = 0; k < o.Puffs.Count; k++)
                        {   // (its tail)
                            var q = o.Puffs[k];
                            Shown(q, true);
                            float f = (float)k / o.Puffs.Count;
                            q.transform.localPosition = b.localPosition + new Vector3(0.35f, 1f, 0.2f) * (f * (large ? 9f : 4f)) + new Vector3(Hs(k, 1, 9822) - 0.5f, 0, Hs(k, 2, 9822) - 0.5f) * r;
                            q.transform.localScale = Vector3.one * r * (1.25f - f);
                            SoftPuff.Face(q.transform, k * 50f + now * 200f);
                            SoftPuff.Fade(q, _mpb!, 1f - f);
                        }
                    else
                        Blow(o, now, on ? 1.0 - 0.6 * u : 0.0, p, p, (float)h.R * 1.3f, large ? 3.5f : 1.8f, large ? 0.7f : 0.38f, 1.3f);
                    break;
                }
                case "dead_satellite":
                {
                    bool there = ManorMotion.Crossing(h, t, 1.5, 1.8, out var at, out double fade);
                    Shown(b, there);
                    if (there)
                    {
                        double up = on ? 0.0 : 11.0 * (1.0 - fade);
                        b.localPosition = L(at, 0.05 + up);
                        b.localRotation = Along(h.Dir) * Quaternion.Euler(0, 0, on ? 4f * Mathf.Sin(now * (Calm.On ? 3f : 31f)) : (float)up * 14f);
                    }
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {   // (sparks off the plating)
                        var r = o.Puffs[k];
                        Shown(r, on);
                        if (!on)
                            continue;
                        float f = Mathf.Repeat(Hs(k, 1, 9823) + now * (Calm.On ? 0.5f : 2.6f), 1f);
                        var way = new Vector3(Hs(k, 2, 9823) - 0.5f, 0.5f * Hs(k, 3, 9823), Hs(k, 4, 9823) - 0.5f) * 3f;
                        r.transform.localPosition = L(at, 0.2) + way * f + Vector3.down * f * f * 0.6f;
                        SoftPuff.Lay(r.transform, Root.TransformVector(way), 0.04f, 0.3f);
                        SoftPuff.Fade(r, _mpb!, 1f - f);
                    }
                    break;
                }
                case "flytrap": TrapFrame(o, t, now, st, u); break;
                case "spores":
                {
                    double f = ManorMotion.Out(h, t, 0.35, 1.4);
                    b.localPosition = L(p, 0.03);
                    b.localScale = Vector3.one * (1f + (warn ? 0.35f * (float)u + 0.05f * jolt : 0f));
                    Blow(o, now, Math.Max(f, warn ? 0.12 * u : 0.0), p, p, (float)h.R * 1.75f, 2.4f, 1.0f, 0.55f);
                    break;
                }
                case "coolant":
                {
                    double f = ManorMotion.Out(h, t, 0.7, 1.2);
                    float r = (float)(h.R * (0.12 + 0.88 * f));
                    b.localPosition = L(p, 0.09);
                    b.localRotation = Slant(p);
                    o.Pool!.transform.localScale = new Vector3(r, 1f, r * (1f + 0.02f * Mathf.Sin(now * 6f)));
                    Blow(o, now, Math.Max(f * 0.8, warn ? 0.4 : 0.0), p, p, r * 1.4f, 1.6f, 0.55f, 0.7f);
                    break;
                }
                case "rupture":
                {
                    double f = ManorMotion.Out(h, t, 0.5, 0.8);
                    Shown(o.Pool, f > 0.02);
                    if (f > 0.02)
                        SoftPuff.Fade(o.Pool!, _mpb!, (float)f);
                    var near = OnRoad(p);
                    var side = Vec2.Normalize(p - near);
                    var hole = L(near + side * (WallOff - 0.3f), 2.4);
                    Rush(o, now, Math.Max(f, warn ? 0.3 : 0), (k, turn) =>
                    {
                        var from = p + h.Dir * (float)((Hs(k, turn, 9824) * 2 - 1) * h.HalfL * 1.3) - side * (float)(Hs(k, turn, 9825) * h.HalfW * 1.6);
                        return (L(from, 0.3 + 1.6 * Hs(k, turn, 9826)), hole);
                    }, 22);
                    Blow(o, now, f, near + side * (WallOff - 1f), near + side * (WallOff - 1f), 1.2f, 2f, 0.8f, 1.4f, 22);
                    break;
                }
                case "vacuum":
                {
                    double f = ManorMotion.Out(h, t, 0.4, 0.8);
                    var n = Right(h.Dir);
                    Rush(o, now, Math.Max(f, warn ? 0.4 : 0), (k, turn) =>
                    {
                        var lane = n * (float)((Hs(k, turn, 9827) * 2 - 1) * h.HalfW);
                        float y = 0.4f + 4f * Hs(k, turn, 9828);
                        return (L(h.A + h.Dir * (float)h.HalfL + lane, y), L(h.A - h.Dir * (float)h.HalfL + lane, y));
                    }, o.Puffs.Count);
                    break;
                }
            }
        }

        static bool OnHullSpot(Vec2 p) => p.Y > -18f && p.X > 36f && p.Y < 24f;

        /// <summary>A flat thing's turn to lie on the deck at p.</summary>
        Quaternion Slant(Vec2 p)
        {
            Vector3 a = L(p + V(1.2, 0)) - L(p - V(1.2, 0)), b = L(p + V(0, 1.2)) - L(p - V(0, 1.2)), n = Vector3.Cross(a, b).normalized;
            return Quaternion.FromToRotation(Vector3.up, n.y < 0f ? -n : n);
        }

        Vec2 OnRoad(Vec2 p)
        {
            var (_, i) = (0.0, T.RoadDist(p).I);
            Vec2 a = Wp[i], b = Wp[Wrap(i + 1)];
            return a + (b - a) * (float)Seg(p, a, b).T;
        }

        Vector3 _look;
        float _lookNow = -9f;

        /// <summary>It: the next grille rattles, two eyes in the dark behind it; it bursts out over its spot, looks at whoever's nearest, and goes back in.</summary>
        void SpecimenFrame(Act o, double t, float now, Vec2 p, bool warn, double u)
        {
            double f = StarMotion.Specimen(o.H, t);
            for (int k = 0; k < _ventMouths.Count; k++)
            {
                var (spot, grille, at, face) = _ventMouths[k];
                bool mine = Vec2.Distance(spot, p) < 0.1f;
                float open = mine ? (float)f : 0f, shake = mine && warn ? Mathf.Sin(now * (Calm.On ? 3f : 60f)) * (float)u * 7f : 0f;
                if (grille != null)
                    grille.localRotation = face * Quaternion.Euler(-105f * open + shake, 0, shake * 0.7f);
                if (!mine)
                    continue;
                var from = at + face * new Vector3(0, -0.4f, -1.2f);
                var to = L(p, 0.05);
                bool seen = f > 0.01 || (warn && u > 0.25);
                Shown(o.Body, seen);
                if (!seen)
                    break;
                var pos = Vector3.Lerp(from, to, (float)f) + Vector3.up * (1.1f * Mathf.Sin((float)f * Mathf.PI));
                o.Body.localPosition = pos;
                var look = Nearest(p, out bool any);
                // (its look goes over from one kart to the next: it doesn't jump, or it twitches when a whole field comes by)
                var want = any ? U(look, Lie(look) + 1.0) : U(p, 1.0) + face * Vector3.forward * 6f;
                float since = now - _lookNow;
                _look = since < 0f || since > 0.5f ? want : Vector3.Lerp(_look, want, 1f - Mathf.Exp(-5f * since));
                _lookNow = now;
                var way = _look - U(p);
                way.y = 0;
                o.Body.localRotation = Quaternion.Slerp(face, Quaternion.LookRotation(way.sqrMagnitude > 0.01f ? way : Vector3.forward, Vector3.up), (float)f);
                o.Body.localScale = Vector3.one * Mathf.Lerp(0.62f, 1.18f, (float)f);
                Scuttle(o.It!, now, 0.35f + 0.65f * (float)(1.0 - Math.Abs(2.0 * f - 1.0)), any ? Root.TransformPoint(_look) : (Vector3?)null);
                for (int k2 = 0; k2 < o.Puffs.Count; k2++)
                {
                    var r = o.Puffs[k2];
                    bool pf = warn;
                    Shown(r, pf);
                    if (!pf)
                        continue;
                    float g = Mathf.Repeat(Hs(k2, 1, 9829) + now * (Calm.On ? 0.5f : 1.4f), 1f);
                    r.transform.localPosition = at + face * new Vector3((Hs(k2, 2, 9829) - 0.5f) * 2.4f, (Hs(k2, 3, 9829) - 0.5f) * 2.4f, 0.2f + 1.6f * g);
                    r.transform.localScale = Vector3.one * (0.25f + 0.5f * g);
                    SoftPuff.Face(r.transform, k2 * 60f);
                    SoftPuff.Fade(r, _mpb!, (1f - g) * (float)u);
                }
            }
            if (!warn)
                foreach (var r in o.Puffs)
                    Shown(r, false);
        }

        /// <summary>The kart nearest to p, if there is one within 40 m.</summary>
        Vec2 Nearest(Vec2 p, out bool any)
        {
            any = false;
            float best = 1600f;
            var o = p;
            foreach (var k in _karts)
                if (Vec2.DistanceSquared(k, p) < best)
                {
                    best = Vec2.DistanceSquared(k, p);
                    o = k;
                    any = true;
                }
            return o;
        }

        void TrapFrame(Act o, double t, float now, KartHazardState st, double u)
        {
            var h = o.H;
            double along = StarMotion.Bite(h, t);
            bool on = st == KartHazardState.Active, warn = st == KartHazardState.Warn;
            float out_ = Mathf.Clamp01((float)(along / Vec2.Distance(h.A, h.B)));
            // the head's middle is its hazard's middle; low over the road while it's on, up and swaying when it isn't
            var mid = h.A + h.Dir * (float)along;
            float high = Mathf.Lerp(warn ? 3.4f + 0.8f * (float)u : 2.9f, 1.25f, on ? Mathf.Clamp01(out_ * 3f) : 0f), sway = on ? 0f : Mathf.Sin(now * 1.3f) * 0.6f;
            var head = o.Part!;
            head.localPosition = L(mid, high) + U(Right(h.Dir) * sway) - U(Vec2.Zero);
            head.localRotation = Along(h.Dir) * Quaternion.Euler(on ? 4f : warn ? -22f * (float)u : 8f + 6f * Mathf.Sin(now * 0.9f), sway * 14f, 5f * Mathf.Sin(now * 1.7f));
            float gape = warn ? 12f + 34f * (float)u : on ? (out_ > 0.96f ? 3f : 38f) + (u > 0.45 ? 9f * Mathf.Abs(Mathf.Sin(now * 9f)) : 0f) : 6f + 5f * Mathf.Sin(now * 1.1f);
            o.Bits[0].localRotation = Quaternion.Euler(gape * 0.6f, 0, 0);
            o.Bits[1].localRotation = Quaternion.Euler(-gape, 0, 0);
            Vector3 a = L(Root_(h), 0.4), b = head.localPosition + head.localRotation * new Vector3(0, 0, -1.4f), c = Vector3.Lerp(a, b, 0.4f) + Vector3.up * (3.4f - 1.4f * out_);
            for (int k = 2; k < o.Bits.Count; k++)
            {
                float f = (k - 2f) / (o.Bits.Count - 3f);
                Vector3 q = Vector3.Lerp(Vector3.Lerp(a, c, f), Vector3.Lerp(c, b, f), f), d = Vector3.Lerp(c - a, b - c, f);
                o.Bits[k].localPosition = q;
                o.Bits[k].localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
                o.Bits[k].localScale = new Vector3(1f, 1.25f + 0.5f * out_, 1f);
            }
        }

        // ------------------------------------------------------------------ the breach

        void BreachFrame(double t, float now, double f)
        {
            var e = T.Erupt!;
            double c = KaboomMotion.Into(e, t);
            bool open = c >= e.Warn - 0.2 && c < e.Warn + e.On + 0.6;
            // the chute's hatches
            double shut = ManorMotion.Out(e, t, 0.6, 1.0);
            foreach (var (leaf, side) in _hatches)
                leaf.localPosition = new Vector3(side * ChuteOff * (1f - (float)shut), 0, 0);
            // the beacons
            for (int k = 0; k < _beacons.Count; k++)
            {
                float lit = Calm.Level(_beacons[k].R, f > 0.02 && (Calm.On || Mathf.Sin(now * 7f + k * 1.3f) > -0.2f) ? 1f : 0f);   // (on for as long as it lasts)
                Shown(_beacons[k].R, lit > 0.02f);
                _beacons[k].R.transform.localScale = Vector3.one * lit;
            }
            // everything loose goes past the camera, down the station, the way the air goes
            var cam = Camera.main;
            if (cam != null)
            {
                var at = Root.InverseTransformPoint(cam.transform.position);
                var q = Flat(at);
                var rd = T.RoadDist(q);
                var way = U(Vec2.Normalize(Wp[Wrap(rd.I + 1)] - Wp[rd.I])) - U(Vec2.Zero);
                var side = Vector3.Cross(Vector3.up, way);
                bool inside = !OnHull(rd.I + 0.5);
                for (int k = 0; k < _loose.Count; k++)
                {
                    bool on = open && inside && f > (k % 30) / 30.0;
                    Shown(_loose[k], on);
                    if (!on)
                        continue;
                    float s = Mathf.Repeat(Hs(k, 1, 9831) + now * (0.45f + 0.35f * Hs(k, 2, 9831)), 1f);
                    // (forty metres of it, moving with the camera, blowing forward)
                    _loose[k].localPosition = at + way * (s * 44f - 8f) + side * ((Hs(k, 3, 9831) - 0.5f) * 15f + Mathf.Sin(now * 3f + k)) + Vector3.up * ((Hs(k, 4, 9831) - 0.32f) * 7f + 0.6f * Mathf.Sin(now * 5f + k * 2f));
                    _loose[k].localRotation = Quaternion.Euler(now * 400f + k * 40f, now * 310f + k * 77f, 0);
                    _loose[k].localScale = Vector3.one * SoftPuff.Near(_loose[k].position, 0.35f);   // (past the camera, not into it)
                }
            }
            // and meteors go by outside, wherever there's a window
            for (int k = 0; k < _shooting.Count; k++)
            {
                var r = _shooting[k];
                bool on = f > 0.05;
                Shown(r, on);
                if (!on)
                    continue;
                float u = Hs(k, 1, 9832) + now * (Calm.On ? 0.2f : 0.8f), g = Mathf.Repeat(u, 1f);
                int turn = Mathf.FloorToInt(u);
                float a = Hs(k, turn, 9833) * 6.283f, h = 6f + 26f * Hs(k, turn, 9834);
                Vector3 from = new Vector3(Mathf.Cos(a) * 40f, h, Mathf.Sin(a) * 40f), to = from + new Vector3(-Mathf.Sin(a) * 22f, -20f, Mathf.Cos(a) * 22f);
                r.transform.localPosition = Vector3.Lerp(from, to, g);
                SoftPuff.Lay(r.transform, _sky!.TransformVector(to - from), 0.32f, 3.2f);
                SoftPuff.Fade(r, _mpb!, Mathf.Sin(g * Mathf.PI));
            }
        }

        // ------------------------------------------------------------------ the light

        AmbientMode _ambientMode;
        bool _hasAmbient;
        Light? _sun;
        float _sunI, _open, _pink;
        Color _fog;
        Material? _box;

        /// <summary>Inside, the lamps' light is in the walls and the scene's own is even; out on the hull it's one hard sun and black shadow; pink
        /// under the greenhouse's glass; and red, all of it, in the breach.</summary>
        void LightFrame(double t, float now, float breach)
        {
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = AmbientMode.Flat;
                _box = RenderSettings.skybox;
                RenderSettings.skybox = null;   // (ours is drawn first; the game's own would be drawn over it)
            }
            var cam = Camera.main;
            float open = 0f, pink = 0f;
            if (cam != null)
            {
                var q = Flat(Root.InverseTransformPoint(cam.transform.position));
                if (InDomeWall(q))
                    pink = 1f;
                else if (OnHullSpot(q) && RoadDist(q) < 14)
                    open = 1f;
                else if (!InHall(q) && !InRing(q) && RoadDist(q) > 11 && !T.Rooms[0].Floor.HasPoint(q))
                    open = 1f;
            }
            _open = Mathf.MoveTowards(_open, open, Time.deltaTime * (Calm.On ? 1.2f : 2.2f));
            _pink = Mathf.MoveTowards(_pink, pink, Time.deltaTime * (Calm.On ? 1.2f : 1.8f));
            if (_sun == null)
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (_sun == null || l.intensity > _sunI))
                    {
                        _sun = l;
                        _sunI = l.intensity;
                        _fog = RenderSettings.fogColor;
                    }
            float pulse = Calm.On ? 0.8f : 0.72f + 0.28f * Mathf.Sin(now * 6.5f);   // LARGE: all of the station's light, in the breach
            if (_sun != null)
                _sun.intensity = _sunI * Mathf.Lerp(Mathf.Lerp(0.42f, 0.5f, _pink), 2.0f, _open) * (1f - 0.55f * breach * (1f - _open));
            var calm = Color.Lerp(Color.Lerp(new Color(1.22f, 1.2f, 1.26f), new Color(1.3f, 1.22f, 1.24f), _pink), new Color(0.42f, 0.46f, 0.62f), _open);
            RenderSettings.ambientLight = Color.Lerp(calm, new Color(1.75f, 0.42f, 0.34f) * pulse * Mathf.Lerp(1f, 0.55f, _open), breach * 0.85f);
            if (_sky != null)
            {
                if (cam != null)
                    _sky.position = cam.transform.position;
                _sky.localRotation = Quaternion.Euler(0, (float)(t * Turning), 0);
            }
        }

        public override void Gone()
        {
            if (_hasAmbient)
            {
                RenderSettings.ambientMode = _ambientMode;
                RenderSettings.skybox = _box;
            }
            _hasAmbient = false;
            if (_sun != null)
            {
                _sun.intensity = _sunI;
                RenderSettings.fogColor = _fog;
            }
            _sun = null;
        }

        /// <summary>A shudder all through the breach, a jolt where a bulkhead or a meteor comes down.</summary>
        public override double ShakeAt(Vec3 p)
        {
            if (T.Erupt == null)
                return 0.0;
            var q = new Vec2(p.X, p.Z);
            double near = 0.0;
            foreach (var h in T.Hazards)
                if (h.Id == "meteor" || h.Id == "bulkhead" || h.Id == "lander")
                {
                    double a = KaboomMotion.Into(h, _t0) - h.Warn;
                    if (a >= 0.0 && a < 0.4)
                        near = Math.Max(near, (1.0 - a / 0.4) * (1.0 - Vec2.Distance(q, h.Pos(_t0)) / 26.0));
                }
            return Math.Min(0.11, 0.045 * KaboomMotion.Rumble(T.Erupt, _t0) + 0.07 * near);
        }

        // ------------------------------------------------------------------ the sound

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
            {
                var cam = Camera.main;
                var at = cam != null ? Root.InverseTransformPoint(cam.transform.position) : Vector3.zero;
                var me = W3(Flat(at), at.y + 2.0);
                for (int k = 0; k < 5; k++)
                    if (At(e, 0.05 + k * 2.4))
                        AudioSystem.At("st_alarm", me, 0.8, 1.0);
                if (At(e, e.Warn))
                    AudioSystem.At("st_collapse", me, 1.1, 0.8);
            }
            foreach (var h in T.Hazards)
                foreach (var (id, warn, hit) in Cues)
                {
                    if (id != h.Id)
                        continue;
                    var p = W3(h.Pos(t), 1.0 + GroundH(h.Pos(t)));
                    if (warn != "" && At(h, 0.0)) AudioSystem.At(warn, p, 0.8, 1.0);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, 1.0, 1.0);
                }
        }

        /// <summary>Hazard, its warning's sound, its hit's ("" = none).</summary>
        public static readonly (string Id, string Warn, string Hit)[] Cues =
        {
            ("lander", "whoosh", "clunk"), ("tram", "truck_horn", "st_robot_step"), ("laser_grid", "clink", "ltw_zap"), ("bulkhead", "clunk", "st_slam"), ("core_vent", "fil_en_hiss", "steam"), ("specimen", "veh_rattle", "fil_en_squeak"),
            ("micrometeor", "", "clunk"), ("dead_satellite", "creak", "veh_rattle"), ("flytrap", "dl_groan", "st_claw"), ("spores", "glug", "whoosh"), ("coolant", "glug", "splat"), ("rupture", "lw_wall_crack", "fil_en_hiss"), ("meteor", "whoosh", "impact_heavy"),
        };
    }
}
