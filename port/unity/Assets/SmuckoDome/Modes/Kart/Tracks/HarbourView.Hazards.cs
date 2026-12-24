using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Pirate Cove's timed hazards as drawn (Core's KartHazards on the race clock, <see cref="CoveMotion"/>): each marks its reach on the
    /// road through its warning and is exactly on it while it's active. The broadside: drums, both ships' guns in ripples, their smoke
    /// over the water, their shot over the causeway and down on the road.
    /// </summary>
    public sealed partial class HarbourView
    {
        static readonly int EmitId = Shader.PropertyToID("_EmissionColor");
        static readonly Color WarnC = new Color(2.6f, 0.62f, 0.08f);

        sealed class Act
        {
            public KartHazard H = null!;
            public Transform Body = null!;
            public Renderer? Mark, Pool, Glow;
            public Transform? Part, Line;
            public Tube? Arm;
            public readonly List<Hand> Hands = new List<Hand>();
            public readonly List<Renderer> Puffs = new List<Renderer>(), Fire = new List<Renderer>();
            /// <summary>Which way is off the road from its spot, and its road's own way there.</summary>
            public Vec2 Out, Along;
            public int N;
        }

        readonly List<Act> _acts = new List<Act>();
        KartHazard? _loose;
        MaterialPropertyBlock _mpb = null!;
        double _t0;
        Material _smokeM = null!, _fireM = null!, _dropM = null!, _dustM = null!;
        Light? _blast, _blast2;

        void HazardLooks()
        {
            _mpb = new MaterialPropertyBlock();
            var warn = Mats.Glowing(new Color(0.2f, 0.06f, 0.02f), WarnC, "cove_warn");
            _smokeM = SoftPuff.Mat(new Color(0.93f, 0.88f, 0.82f, 0.82f), "cove_smoke");
            _dustM = SoftPuff.Mat(new Color(0.86f, 0.7f, 0.5f, 0.8f), "cove_dust");
            _dropM = SoftPuff.Mat(new Color(0.9f, 0.97f, 0.98f, 0.9f), "cove_drop", true);
            _fireM = SoftPuff.Mat(new Color(2.0f, 0.78f, 0.13f, 0.9f), "cove_fire", true);
            Material slime = Plain("cove_slops", new Color(0.4f, 0.46f, 0.08f), 0.5f), wet = Plain("cove_wet", new Color(0.2f, 0.46f, 0.46f), 0.9f), scorch = Plain("cove_scorch", new Color(0.05f, 0.04f, 0.04f), 0.1f), ember = Mats.Glowing(new Color(0.3f, 0.08f, 0.02f), new Color(2.6f, 0.75f, 0.1f), "cove_ember");
            Mesh ring = RockMesh.Ring(0.88f);
            _loose = T.Hazards.Find(h => h.Id == "loose_cannon");
            foreach (var h in T.Hazards)
            {
                var o = new Act { H = h, Body = Node("hazard " + h.Id), Out = OffRoad(h), N = _acts.Count };
                o.Along = Going(LapNear(h.A), 1.5);
                if (h.R > 0.0 && h.A == h.B)
                {
                    o.Mark = RockMesh.Put(Root, "warning", ring, warn, false)!.GetComponent<Renderer>();
                    o.Mark.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R);
                }
                else
                    o.Mark = Strip(h, warn);
                switch (h.Id)
                {
                    case "cargo_net": Net(o); break;
                    case "gibbet": Cage(o); break;
                    case "rum_barrel":
                    {
                        var m = new WildMesh();
                        Barrel(m, new Vector3(-1.15f, 0, 0), Quaternion.Euler(0, 0, -90), 1.18f, 2.3f, 3);
                        foreach (float x in new[] { -1.16f, 1.16f })
                            m.Limb(new Vector3(x, 0, 0), new Vector3(x * 1.02f, 0, 0), 0.55f, 0.55f, S.Paint, 14, 0, 0, true, 0.5f, 0.6f);
                        m.Commit(o.Body, "barrel");
                        Pool(o, 8, _dustM);
                        break;
                    }
                    case "brawl":
                        for (int k = 0; k < 6; k++)
                            o.Hands.Add(Rig("brawler", k, o.Body));
                        Pool(o, 16, _dustM);
                        break;
                    case "slops":
                        o.Pool = Blot(o.Body, slime, 11);
                        o.Hands.Add(Rig("window_thrower", 0));
                        o.Part = new ToyMesh().Lathe(new Vector3(0, -0.16f, 0), C.Tan, new[] { (0f, 0f), (0.16f, 0f), (0.23f, 0.36f), (0.19f, 0.36f), (0.14f, 0.06f) }, 10).Put(Root, "bucket");
                        Drops(o, 12, SoftPuff.Mat(new Color(0.5f, 0.52f, 0.16f, 0.95f), "cove_slop", true));
                        break;
                    case "fort_gun":
                        for (int k = 0; k < 3; k++)
                        {
                            var g = Rig("gunner", k);
                            var side = new Vec2(-_gunD.Y, _gunD.X);
                            var p = _gunP - _gunD * (k == 1 ? 2.4f : 1.7f) + side * (k == 0 ? -1.7f : k == 1 ? 0.2f : 1.7f);
                            Set(g, U(p, GroundH(_gunP) + 1.2), Along(k == 1 ? _gunD : _gunP - p + _gunD * 1.5f));
                            o.Hands.Add(g);
                        }
                        Pool(o, 26, _smokeM);
                        Flames(o, 10);
                        break;
                    case "powder_keg":
                    {
                        var m = new WildMesh();
                        Barrel(m, new Vector3(-0.6f, 0, 0), Quaternion.Euler(0, 0, -90), 0.62f, 1.2f, 5, S.Tar);
                        m.Limb(new Vector3(-0.12f, 0, 0), new Vector3(0.12f, 0, 0), 0.65f, 0.65f, S.Paint, 14, 0, 0, false, 0.7f, 0.8f);
                        m.Commit(o.Body, "keg");
                        o.Pool = Blot(Root, scorch, 13);
                        Pool(o, 22, _smokeM);
                        Flames(o, 40);
                        break;
                    }
                    case "dock_wave":
                        o.Part = Node("wave");
                        Wave(o.Part, h);
                        o.Pool = Sheet(o, wet);
                        Drops(o, 34, _dropM);
                        break;
                    case "loose_cannon":
                        CannonMesh(C.Wine, 1.3f).Put(o.Body, "loose cannon");
                        Pool(o, 6, _dustM);
                        break;
                    case "lamp_oil":
                    {
                        var m = new WildMesh();
                        var l = new RockMesh();
                        Lantern(m, l, Vector3.zero, 0.55f);
                        m.Commit(o.Body, "lamp");
                        l.Commit(o.Body, "flame", LampM, false);
                        o.Pool = Blot(Root, ember, 17);
                        Flames(o, 38);
                        break;
                    }
                    case "tentacle":
                        o.Arm = new Tube(Root, "kraken's arm", ArmRings, Hide_);
                        Drops(o, 18, _dropM);
                        break;
                    case "fish":
                        for (int k = 0; k < 26; k++)
                        {
                            var g = Node("cod", o.Body);
                            var m = new WildMesh();
                            Fish(m, Vector3.zero, Quaternion.identity, 0.75f, k % 4 == 0 ? S.Slate : k % 4 == 1 ? S.Rose : S.Trim);
                            m.Commit(g, "cod", false);
                        }
                        o.Pool = Blot(Root, wet, 19);
                        o.Hands.Add(Rig("fishwife", 0));
                        o.Part = Barrow();
                        break;
                    case "recoil":
                        Pool(o, 18, _smokeM);
                        break;
                    case "cannon_shot":
                        o.Part = RockMesh.Put(o.Body, "shot", RockMesh.Ball(3, 0.06f, true, 12, 8), Plain("cove_iron", new Color(0.07f, 0.07f, 0.09f), 0.6f, 0.4f), true)!.transform;
                        o.Pool = Blot(Root, ember, 23 + o.N);
                        Pool(o, 14, _smokeM);
                        Flames(o, 30);
                        break;
                }
                _acts.Add(o);
            }
            Battle();
            _blast = Flash();
            _blast2 = Flash();
        }

        Light Flash()
        {
            var g = new GameObject("blast");
            g.transform.SetParent(Root, false);
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.6f, 0.24f);
            l.range = 26f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            return l;
        }

        void Pool(Act o, int n, Material m)
        {
            for (int k = 0; k < n; k++)
                o.Puffs.Add(Quad_(m));
        }

        void Drops(Act o, int n, Material m) => Pool(o, n, m);

        void Flames(Act o, int n)
        {
            for (int k = 0; k < n; k++)
                o.Fire.Add(Quad_(_fireM));
        }

        Renderer Quad_(Material m)
        {
            var r = RockMesh.Put(Root, "puff", SoftPuff.Quad, m, false)!.GetComponent<Renderer>();
            r.gameObject.SetActive(false);
            return r;
        }

        /// <summary>A splash of something flat, radius 1, its edge ragged.</summary>
        static Renderer Blot(Transform parent, Material m, int seed)
        {
            var b = new RockMesh();
            const int N = 36;
            float R(int i) => 0.86f + 0.14f * Mathf.Sin(i * 6.283f / N * 5f + seed) * Hs(i % N / 2, seed, 9901) + 0.04f * Hs(i % N, seed, 9902);
            for (int i = 0; i < N; i++)
            {
                float a = i * 6.2832f / N, c = (i + 1) * 6.2832f / N;
                b.Tri(Vector3.zero, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Mathf.Min(1f, R(i)), new Vector3(Mathf.Cos(c), 0, Mathf.Sin(c)) * Mathf.Min(1f, R(i + 1)), Vector3.up);
            }
            return b.Commit(parent, "blot", m, false)!.GetComponent<Renderer>();
        }

        Quaternion Slant(Vec2 p)
        {
            Vector3 a = L(p + V(1.2, 0)) - L(p - V(1.2, 0)), b = L(p + V(0, 1.2)) - L(p - V(0, 1.2)), n = Vector3.Cross(a, b).normalized;
            return Quaternion.FromToRotation(Vector3.up, n.y < 0f ? -n : n);
        }

        /// <summary>The strip a moving one sweeps (or the box one covers), over the road: its two edges, its ends, chevrons the way it comes.</summary>
        Renderer? Strip(KartHazard h, Material warn)
        {
            Vec2 a, b;
            float half;
            var d = h.A == h.B ? h.Dir : Vec2.Normalize(h.B - h.A);
            if (h.R > 0.0)
                (a, b, half) = (h.A - d * (float)h.R, h.B + d * (float)h.R, (float)h.R);
            else if (h.A == h.B)
            {   // (a box that stays: its long way; what comes at it comes from off the road)
                bool across = h.HalfW > h.HalfL;
                d = across ? -OffRoad(h) : h.Dir;
                float l = (float)Math.Max(h.HalfL, h.HalfW);
                (a, b, half) = (h.A - d * l, h.A + d * l, (float)Math.Min(h.HalfL, h.HalfW));
            }
            else   // (the cannon: it rolls the way it points)
                (a, b, half) = (h.A - d * (float)h.HalfL, h.B + d * (float)h.HalfL, (float)h.HalfW);
            var n = new Vec2(-d.Y, d.X);
            float len = Vec2.Distance(a, b);
            int parts = Math.Max(1, (int)(len / 1.2f));
            var m = new RockMesh();
            Vector3 Q_(Vec2 p) => L(p, 0.13);
            for (int k = 0; k < parts; k++)
            {
                Vec2 p = a + d * (len * k / parts), q = a + d * (len * (k + 1) / parts);
                if (RoadDist((p + q) * 0.5f) > W * 0.5 + 0.8 && h.Shortcut < 0)
                    continue;
                foreach (float s in new[] { -1f, 1f })
                    m.Quad(Q_(p + n * s * half), Q_(q + n * s * half), Q_(q + n * s * (half - 0.2f)), Q_(p + n * s * (half - 0.2f)), Vector3.up);
                if (k == 0 || k == parts - 1)
                {
                    var e = k == 0 ? a : b;
                    var i = k == 0 ? d : -d;
                    m.Quad(Q_(e + n * half), Q_(e - n * half), Q_(e - n * half + i * 0.2f), Q_(e + n * half + i * 0.2f), Vector3.up);
                }
                if (k % 2 == 0)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vec2 tip = (p + q) * 0.5f + d * 0.55f, tail = (p + q) * 0.5f - d * 0.25f + n * s * half * 0.55f;
                        m.Quad(Q_(tip), Q_(tail), Q_(tail - d * 0.3f), Q_(tip - d * 0.3f), Vector3.up);
                    }
            }
            return m.Commit(Root, "warning", warn, false)?.GetComponent<Renderer>();
        }

        // ------------------------------------------------------------------ what each one is

        /// <summary>The cargo net: a bulging sack of rope with crates, casks, cod and a surprised octopus in it, a deckhand hanging on outside.</summary>
        void Net(Act o)
        {
            var g = Node("net", o.Body);
            var m = new WildMesh();
            const float R = 1.3f;
            Crate(m, new Vector3(-0.35f, -0.9f, 0.1f), 20, 1.0f, 1);
            Crate(m, new Vector3(0.45f, -0.75f, -0.35f), 50, 0.8f, 2);
            Barrel(m, new Vector3(0.2f, -0.1f, 0.35f), Quaternion.Euler(50, 0, 40), 0.36f, 0.9f, 3);
            Sack(m, new Vector3(-0.4f, 0.1f, -0.3f), 0.5f, 4);
            for (int k = 0; k < 7; k++)
                Fish(m, new Vector3(-0.5f + 0.17f * k, 0.55f + 0.1f * Mathf.Sin(k), 0.3f * Mathf.Cos(k * 2f)), Quaternion.Euler(20f * k, 50f * k, 0), 0.6f, k % 2 == 0 ? S.Trim : S.Slate);
            m.Blob(new Vector3(0.62f, 0.3f, 0.5f), new Vector3(0.36f, 0.42f, 0.36f), S.Orange, 5, 0.05f, 0.2f, 0.9f, null, 10, 7);
            // the ropes: two lays of them round it, gathered to a ring
            for (int k = 0; k < 14; k++)
                foreach (float w in new[] { -1f, 1f })
                {
                    Vector3 P(float f)
                    {
                        float a = k * 0.4488f + w * f * 2.4f, y = Mathf.Lerp(-1.25f, 1.9f, f), r = f < 0.62f ? R * Mathf.Sqrt(Mathf.Max(0.02f, 1f - Mathf.Pow(f / 0.62f * 2f - 1f, 2f) * (f < 0.31f ? 1f : 0.55f))) : R * 0.67f * (1f - (f - 0.62f) / 0.38f);
                        return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    }
                    for (int q = 0; q < 9; q++)
                        m.Limb(P(q / 9f), P((q + 1) / 9f), 0.032f, 0.032f, S.Rope, 4, 0, 0, false, 0.6f, 0.8f);
                }
            m.Limb(new Vector3(0, 1.8f, 0), new Vector3(0, 2.15f, 0), 0.13f, 0.1f, S.Tar, 7, 0, 0, true, 0.6f, 0.8f);
            m.Commit(g, "cargo net");
            foreach (float x in new[] { -1f, 1f })
                new ToyMesh().Ball(Vector3.zero, 0.11f, C.White).Ball(new Vector3(0, 0, 0.08f), 0.05f, C.Black).Put(g, "eye", false)!.localPosition = new Vector3(0.62f + 0.14f * x, 0.42f, 0.84f);
            var man = Rig("deckhand", 3, g);   // (not one of Core's slots: he comes with the net)
            man.Body.localPosition = new Vector3(-1.15f, -0.4f, -0.5f);
            man.Body.localRotation = Quaternion.Euler(0, 65, 0) * Quaternion.Euler(12, 0, 0);
            Swing(man.ArmL, -150, 0, 8);
            Swing(man.ArmR, -160, 0, -8);
            Swing(man.LegL, -35);
            Swing(man.LegR, 22);
            o.Hands.Add(man);
            o.Part = g;
            o.Line = Stretch("crane rope", S.Rope, 0.055f);
        }

        /// <summary>The cage: iron hoops and bars, a chain, somebody still in it.</summary>
        void Cage(Act o)
        {
            var g = Node("cage", o.Body);
            var m = new WildMesh();
            float Rad(float y) => y < 0.4f ? 0.86f : y < 2.0f ? 1.02f : Mathf.Lerp(1.02f, 0.12f, (y - 2.0f) / 0.9f);
            const int N = 11;
            for (int k = 0; k < N; k++)
            {
                float a = k * Mathf.PI * 2f / N;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 last = d * Rad(0f);
                foreach (float y in new[] { 0.4f, 1.2f, 2.0f, 2.35f, 2.65f, 2.9f })
                {
                    var p = d * Rad(y) + Vector3.up * y;
                    m.Limb(last, p, 0.05f, 0.05f, S.Tar, 5, 0, 0, false, 0.8f, 0.95f);
                    last = p;
                }
                foreach (float y in new[] { 0f, 0.95f, 2.0f })
                {
                    float b = a + Mathf.PI * 2f / N;
                    m.Limb(d * Rad(y) + Vector3.up * y, new Vector3(Mathf.Cos(b) * Rad(y), y, Mathf.Sin(b) * Rad(y)), 0.075f, 0.075f, S.Russet, 5, 0, 0, false, 0.3f, 0.45f);
                }
            }
            m.Limb(new Vector3(0, -0.06f, 0), new Vector3(0, 0.04f, 0), 0.9f, 0.9f, S.Tar, 14, 0, 0, false, 0.6f, 0.7f).Limb(new Vector3(0, 0.03f, 0), new Vector3(0, 0.05f, 0), 0.9f, 0.01f, S.Tar, 14, 0, 0, false, 0.6f, 0.7f);
            m.Limb(new Vector3(0, 2.85f, 0), new Vector3(0, 3.15f, 0), 0.14f, 0.1f, S.Tar, 8, 0, 0, true, 0.8f, 0.9f);
            m.Commit(g, "gibbet");
            // sat with its legs out through the bars, a hat still on
            var b2 = Rig("hanged_skeleton", 0, g);
            b2.Body.localPosition = new Vector3(0, -0.6f, 0.05f);
            Swing(b2.LegL, -82, 0, -8);
            Swing(b2.LegR, -70, 0, 14);
            Swing(b2.ArmL, -28, 0, -16);
            Swing(b2.ArmR, -96, 0, 24);
            new ToyMesh().Lathe(new Vector3(0.02f, 1.68f, 0), C.Brown, new[] { (0.3f, 0f), (0.19f, 0.02f), (0.17f, 0.17f), (0f, 0.2f) }, 10, Quaternion.Euler(8, 0, 12)).Put(b2.Body, "hat", false);
            o.Hands.Add(b2);
            o.Part = g;
            // its chain, made long, its top links pulled up through the beam
            var c = new WildMesh();
            Chain(c, Vector3.zero, new Vector3(0, 14f, 0), 0f, 34, 0.12f);
            o.Line = Node("chain", o.Body);
            c.Commit(o.Line, "chain", false);
        }

        /// <summary>A rope one metre long from its origin up its own y, to stretch between two points.</summary>
        Transform Stretch(string name, S s, float r)
        {
            var g = Node(name);
            new WildMesh().Limb(Vector3.zero, Vector3.up, r, r, s, 6, 0, 0, false, 0.5f, 0.7f).Commit(g, name, false);
            return g;
        }

        static void Between(Transform? t, Vector3 a, Vector3 b)
        {
            if (t == null)
                return;
            t.localPosition = a;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            t.localScale = new Vector3(1f, Vector3.Distance(a, b), 1f);
        }

        /// <summary>The wave's crest, along the road, curling in toward it (+z).</summary>
        void Wave(Transform g, KartHazard h)
        {
            var body = new RockMesh();
            var foam = new RockMesh();
            const int N = 14, Q_ = 9;
            Vector3 P(int i, int q)
            {
                float f = (float)i / N, u = f * 2f - 1f, end = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(u, 6f))), wob = 0.86f + 0.2f * Hs(i, 1, 9921);
                // (a long back rising out of the water behind it, a lip thrown forward over a hollow face)
                float[] zs = { -4.6f, -3.2f, -2.0f, -1.0f, -0.2f, 0.6f, 1.15f, 1.35f, 1.0f, 0.35f }, ys = { -0.6f, 0.15f, 0.8f, 1.35f, 1.7f, 1.8f, 1.6f, 1.2f, 1.1f, 0.0f };
                return new Vector3(u * (float)h.HalfL * 1.06f, ys[q] * end * wob, zs[q] * (0.7f + 0.3f * end));
            }
            for (int i = 0; i < N; i++)
                for (int q = 0; q < Q_; q++)
                    (q >= 5 ? foam : body).Quad(P(i, q), P(i + 1, q), P(i + 1, q + 1), P(i, q + 1), P(i, q) + Vector3.up - new Vector3(P(i, q).x, 0, 0));
            for (int k = 0; k < 44; k++)
                foam.Blob(P((int)(Hs(k, 2, 9921) * N), 5 + k % 3) + new Vector3(0.4f * (Hs(k, 3, 9921) - 0.5f), 0.12f * Hs(k, 4, 9921), 0.25f * Hs(k, 5, 9921)), 0.12f + 0.16f * Hs(k, 6, 9921));
            var teal = Plain("cove_wave", new Color(0.12f, 0.5f, 0.5f), 0.85f);
            teal.SetFloat("_Cull", 0f);
            var white = Plain("cove_foam", new Color(0.93f, 0.95f, 0.92f), 0.2f);
            white.SetFloat("_Cull", 0f);
            body.Commit(g, "wave", teal, false);
            foam.Commit(g, "foam", white, false);
        }

        /// <summary>Water lying over the wave's box: unit wide (x, along the road) and deep (z: 0 at the dock's edge, 1 its far side), foam at its edge.</summary>
        Renderer Sheet(Act o, Material wet)
        {
            var b = new RockMesh();
            var f = new RockMesh();
            const int N = 20;
            float E(int i) => 0.92f + 0.08f * Mathf.Sin(i * 1.9f);
            for (int i = 0; i < N; i++)
            {
                float x0 = (float)i / N - 0.5f, x1 = (i + 1f) / N - 0.5f;
                b.Quad(new Vector3(x0, 0, 0), new Vector3(x1, 0, 0), new Vector3(x1, 0, E(i + 1)), new Vector3(x0, 0, E(i)), Vector3.up);
                f.Quad(new Vector3(x0, 0.012f, E(i) - 0.07f), new Vector3(x1, 0.012f, E(i + 1) - 0.07f), new Vector3(x1, 0.012f, Mathf.Min(1f, E(i + 1) + 0.03f)), new Vector3(x0, 0.012f, Mathf.Min(1f, E(i) + 0.03f)), Vector3.up);
                if (i % 3 != 2)
                    f.Quad(new Vector3(x0, 0.012f, E(i) - 0.3f), new Vector3(x1, 0.012f, E(i + 2) - 0.34f), new Vector3(x1, 0.012f, E(i + 2) - 0.3f), new Vector3(x0, 0.012f, E(i) - 0.27f), Vector3.up);
            }
            var r = b.Commit(o.Body, "wash", wet, false)!.GetComponent<Renderer>();
            f.Commit(r.transform, "wash foam", Plain("cove_foam", new Color(0.93f, 0.95f, 0.92f), 0.2f), false);
            return r;
        }

        Transform Barrow()
        {
            var g = Node("barrow");
            var m = new WildMesh();
            m.Box(new Vector3(0, 0.75f, 0), new Vector3(1.1f, 0.12f, 1.6f), S.Plank).Box(new Vector3(0, 1.0f, 0.8f), new Vector3(1.1f, 0.5f, 0.1f), S.Canvas2, Quaternion.Euler(20, 0, 0));
            foreach (float x in new[] { -1f, 1f })
                m.Box(new Vector3(x * 0.58f, 0.98f, 0), new Vector3(0.1f, 0.45f, 1.7f), S.Canvas2, Quaternion.Euler(0, 0, -x * 12f)).Limb(new Vector3(x * 0.42f, 0.7f, -0.6f), new Vector3(x * 0.45f, 0.95f, -1.7f), 0.05f, 0.05f, S.Bark, 5).Limb(new Vector3(x * 0.4f, 0.7f, -0.6f), new Vector3(x * 0.42f, 0f, -0.75f), 0.05f, 0.05f, S.Bark, 5);
            for (int k = 0; k < 8; k++)
            {
                float a = k * 0.7854f, b = a + 0.7854f;
                m.Limb(new Vector3(0, 0.38f + 0.36f * Mathf.Sin(a), 0.75f + 0.36f * Mathf.Cos(a)), new Vector3(0, 0.38f + 0.36f * Mathf.Sin(b), 0.75f + 0.36f * Mathf.Cos(b)), 0.06f, 0.06f, S.Bark, 5).Limb(new Vector3(0, 0.38f, 0.75f), new Vector3(0, 0.38f + 0.36f * Mathf.Sin(a), 0.75f + 0.36f * Mathf.Cos(a)), 0.03f, 0.03f, S.Bark, 4);
            }
            m.Commit(g, "barrow");
            return g;
        }

        // ------------------------------------------------------------------ the battle

        sealed class Gun
        {
            public bool Enemy;
            public int K;
            public bool Away;
            public readonly List<Renderer> Smoke = new List<Renderer>();
            public Renderer Fire = null!;
            public Transform Ball = null!;
            public readonly List<Renderer> Splash = new List<Renderer>();
        }

        readonly List<Gun> _guns = new List<Gun>();

        void Battle()
        {
            var iron = Plain("cove_iron", new Color(0.07f, 0.07f, 0.09f), 0.6f, 0.4f);
            var ball = RockMesh.Ball(3, 0.06f, true, 10, 7);
            foreach (bool enemy in new[] { false, true })
                foreach (bool away in enemy ? new[] { false } : new[] { false, true })
                    for (int k = 0; k < CoveMotion.Guns; k++)
                    {
                        var g = new Gun { Enemy = enemy, K = k, Away = away, Fire = Quad_(_fireM) };
                        for (int q = 0; q < 4; q++)
                            g.Smoke.Add(Quad_(_smokeM));
                        g.Ball = RockMesh.Put(Root, "ball", ball, iron, false)!.transform;
                        g.Ball.localScale = Vector3.one * 0.42f;
                        for (int q = 0; q < 4; q++)
                            g.Splash.Add(Quad_(_dropM));
                        _guns.Add(g);
                    }
        }

        /// <summary>Every gun of both ships: a tongue of fire, smoke that hangs over the water, the ball across to the other ship, its splash.</summary>
        void BattleFrame(double t, float now)
        {
            var e = T.Erupt!;
            // (the battle's light over the water: one steady glow between the ships for as long as they fire)
            bool battle = false;
            float flash = 0f;   // LARGE: (lively) every gun lights the sea up
            Vector3 where = U((Hull(true).C + Hull(false).C) * 0.5f, 5.0);
            foreach (var g in _guns)
            {
                double since = CoveMotion.Fired(e, g.Enemy, g.K, t - (g.Away ? 0.5 : 0.0));
                var p = CoveMotion.Muzzle(g.Enemy, g.K, g.Away, out double y);
                var other = Hull(!g.Enemy);
                var o = Vec2.Normalize(p - (Hull(g.Enemy).C + Hull(g.Enemy).D * Vec2.Dot(p - Hull(g.Enemy).C, Hull(g.Enemy).D)));
                Vector3 at = U(p, y), way = Way(o);
                float s = (float)since;
                battle |= s < 3f;
                bool lit = s < (Calm.On ? 1.1f : 0.16f);   // (a glow at the muzzle that comes and goes, no flash)
                Shown(g.Fire, lit);
                if (lit)
                {
                    g.Fire.transform.localPosition = at + way * 1.7f;
                    SoftPuff.Lay(g.Fire.transform, Root.TransformDirection(way), 0.85f, 2.3f);
                    SoftPuff.Fade(g.Fire, _mpb, Calm.On ? s < 0.5f ? 0.7f : 0f : 1f - s / 0.2f);
                    if (!Calm.On && 1f - s * 5f > flash)
                        (flash, where) = (1f - s * 5f, at + Vector3.up * 2f);
                }
                for (int q = 0; q < g.Smoke.Count; q++)
                {
                    float a = s - 0.04f * q, life = 3.4f + 0.7f * q;
                    bool on = a > 0f && a < life;
                    Shown(g.Smoke[q], on);
                    if (!on)
                        continue;
                    float f = a / life, go = 1f - Mathf.Exp(-3.2f * a);
                    var tr = g.Smoke[q].transform;
                    tr.localPosition = at + way * ((1.0f + 1.5f * q) * go + 0.8f) + Way(-SunTo) * (1.6f * a) + Vector3.up * (1.0f * a + 0.3f * q) + new Vector3(Hs(g.K, q, 9931) - 0.5f, 0, Hs(g.K, q + 4, 9931) - 0.5f) * (1.6f * go);
                    tr.localScale = Vector3.one * (0.7f + 2.4f * go + 0.7f * a);
                    SoftPuff.Face(tr, g.K * 47f + q * 80f + a * 14f);
                    SoftPuff.Fade(g.Smoke[q], _mpb, Mathf.Min(1f, 1.7f * (1f - f)));
                }
                // the ball, high over the causeway; every third falls short
                const float Fly = 1.7f;
                bool fly = s < Fly;
                Shown(g.Ball, fly);
                bool sea = g.Away;
                float hitF = 0.24f + 0.56f * ((g.K * 3 + 1) % CoveMotion.Guns) / (CoveMotion.Guns - 1);
                bool shortOf = (g.K + (int)(t / 3.0)) % 3 != 1;
                var to = sea ? p + o * 42f + V(6 * (g.K % 3 - 1), 0) : other.C + other.D * (other.Len * hitF) + Vec2.Normalize(p - (other.C + other.D * (other.Len * hitF))) * (shortOf ? (g.Enemy ? 11.5f : 15f) : g.Enemy ? 7.6f : 10f);
                double ty = sea || shortOf ? SeaY : 4.0;
                if (fly)
                {
                    float u = s / Fly;
                    g.Ball.localPosition = Vector3.Lerp(at, U(to, ty), u) + Vector3.up * (4f * 12.5f * u * (1f - u));
                }
                for (int q = 0; q < g.Splash.Count; q++)
                {
                    float a = s - Fly;
                    bool on = a > 0f && a < 1.15f;
                    Shown(g.Splash[q], on);
                    if (!on)
                        continue;
                    float b = q * 1.6f + g.K, rise = 9f - 1.4f * q;
                    var v = new Vector3(Mathf.Cos(b) * (0.5f + 0.7f * q), rise - 16f * a, Mathf.Sin(b) * (0.5f + 0.7f * q));
                    var tr = g.Splash[q].transform;
                    tr.localPosition = U(to, ty) + new Vector3(v.x * a, rise * a - 8f * a * a, v.z * a);
                    SoftPuff.Lay(tr, Root.TransformDirection(v.y > -2f ? v : -v), 0.8f + 0.5f * a, 1.6f);
                    SoftPuff.Fade(g.Splash[q], _mpb, 1.3f - a);
                }
            }
            float bright = Calm.On ? 0.3f * Calm.Level(_guns, battle ? 1f : 0f) : flash;
            _sea.SetColor(FlashId, new Color(1.6f, 0.85f, 0.35f) * bright);
            _sea.SetVector(FlashAtId, Root.TransformPoint(where));
            if (_blast2 != null)
            {
                _blast2.transform.localPosition = where;
                _blast2.intensity = 260f * bright;
            }
        }

        // ------------------------------------------------------------------ every frame

        public override void Frame(double t, double dt)
        {
            if (!Draws || _mpb == null)
                return;
            float now = Time.time;
            _boom = 0f;
            CrewFrame(t, now);
            foreach (var o in _acts)
                ActFrame(o, t, now);
            KrakenFrame(t, now);
            ShipFrame(t, now);
            BattleFrame(t, now);
            TownFrame(now);
            WreckFrame(now);
            FlagFrame(now);
            _beam.localRotation = Quaternion.Euler(0, now * 26f, 0);
            if (_blast != null)
            {
                // (one steady glow for as long as anything goes off, and two seconds more; it takes another place only once it's out)
                _boomNow = 0.35f * Calm.Level(_blast, Calm.Held(_blast, _boom > 0f, 2.2f) ? 1f : 0f);
                if (!Calm.On)
                    _boomNow = _boom;
                if (_boom > 0f && (!Calm.On || _boomNow < 0.02f))
                    _blast.transform.localPosition = _boomAt;
                _blast.intensity = 130f * _boomNow;
            }
            LightFrame(now, t);
            Sounds(_t0, t);
            _t0 = t;
        }

        float _boom, _boomNow;
        Vector3 _boomAt;

        void Boom(Vector3 at, float k)
        {
            if (k > _boom)
                (_boom, _boomAt) = (k, at);
        }

        /// <summary>A fire standing on a disc of radius r at p, f strong (0..1): tongues licking up all over it.</summary>
        void Burn(Act o, Vector3 p, float r, float f, float now, float high = 1.9f)
        {
            for (int k = 0; k < o.Fire.Count; k++)
            {
                var q = o.Fire[k];
                bool on = f > 0.02f;
                Shown(q, on);
                if (!on)
                    continue;
                float u = Hs(k, 1, 9941) + now * ((Calm.On ? 0.35f : 1.5f) + (Calm.On ? 0.1f : 0.8f) * Hs(k, 2, 9941)), a = Mathf.Repeat(u, 1f), w = k * 2.4f, d = r * 0.9f * Mathf.Sqrt((k + 0.5f) / o.Fire.Count);
                float hh = high * (1.15f - 0.5f * d / Mathf.Max(0.1f, r)) * f;
                q.transform.localPosition = p + new Vector3(Mathf.Cos(w) * d, 0.1f + hh * (0.25f + 0.75f * a), Mathf.Sin(w) * d);
                SoftPuff.Lay(q.transform, Vector3.up + Root.right * (0.3f * Mathf.Sin(now * (Calm.On ? 2f : 9f) + k)), 0.33f * (1.1f - a) * Mathf.Max(0.4f, f) * Mathf.Min(1.3f, r * 0.6f), hh * 0.55f);
                SoftPuff.Fade(q, _mpb, 1.4f * (1f - a));
            }
        }

        /// <summary>Puffs thrown out from p since s seconds: a blast's smoke, rolling up and thinning.</summary>
        void Billow(Act o, Vector3 p, float s, float life, float reach, float size, Vector3 drift = default)
        {
            for (int k = 0; k < o.Puffs.Count; k++)
            {
                var r = o.Puffs[k];
                float a = s - 0.12f * Hs(k, 3, 9951), l = life * (0.7f + 0.3f * Hs(k, 4, 9951));
                bool on = a > 0f && a < l;
                Shown(r, on);
                if (!on)
                    continue;
                float go = 1f - Mathf.Exp(-4f * a), w = k * 2.4f, up = Hs(k, 5, 9951);
                r.transform.localPosition = p + new Vector3(Mathf.Cos(w) * (1f - 0.6f * up), 0.25f + 1.3f * up, Mathf.Sin(w) * (1f - 0.6f * up)) * (reach * go) + Vector3.up * (1.2f * a) + drift * (go + 0.4f * a);
                r.transform.localScale = Vector3.one * (size * (0.4f + 0.9f * go));
                SoftPuff.Face(r.transform, k * 53f + a * 20f);
                SoftPuff.Fade(r, _mpb, 1.6f * (1f - a / l));
            }
        }

        void ActFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u) = h.At(t);
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var p = h.Pos(t);
            float since = (float)KaboomMotion.Since(h, t), into = (float)KaboomMotion.Into(h, t), hitS = into < 0f ? 999f : into - (float)h.Warn;
            if (hitS < 0f)
                hitS = 999f;
            if (o.Mark != null)
            {
                float mark = Calm.Mark(h, t);
                Shown(o.Mark, mark > 0.01f);
                if (mark > 0.01f)
                {
                    if ((warn || on) && h.R > 0.0 && h.A == h.B)
                    {
                        o.Mark.transform.localPosition = L(p, 0.13);
                        o.Mark.transform.localRotation = Slant(p);
                    }
                    _mpb.Clear();
                    _mpb.SetColor(EmitId, WarnC * mark);
                    o.Mark.SetPropertyBlock(_mpb);
                }
            }
            var b = o.Body;
            float jolt = warn ? Mathf.Sin(now * (Calm.On ? 3f : 46f)) * (float)u : 0f, ground = (float)GroundH(p);
            switch (h.Id)
            {
                case "cargo_net":
                {
                    // a slow heavy bag turning on its rope, out over the road and back; hauled up out of the way between
                    float up = (float)CoveMotion.Hauled(h, t);
                    var at = U(p, ground + 1.75 + 6.0 * up + 0.12 * Math.Sin(now * 2.0));
                    b.localPosition = at;
                    var top = (_jib - at).normalized;
                    b.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, top, 0.75f)) * Quaternion.Euler(0, 40f * Mathf.Sin(now * 0.55f) + 22f * jolt, 0);
                    float squash = 1f + 0.04f * Mathf.Sin(now * 4f);
                    o.Part!.localScale = new Vector3(squash, 2f - squash, squash);
                    Between(o.Line, b.localPosition + b.localRotation * new Vector3(0, 2.1f, 0), _jib);
                    Swing(o.Hands[0].LegL, -35f + 40f * Mathf.Sin(now * 7f));
                    Swing(o.Hands[0].LegR, 10f - 40f * Mathf.Sin(now * 7f));
                    break;
                }
                case "gibbet":
                {
                    // light and wild on a long chain: it spins, it rattles
                    float up = (float)CoveMotion.Hauled(h, t);
                    var at = U(p, ground + 0.45 + 5.5 * up);
                    var chain = _cageTop - (at + Vector3.up * 3.1f);
                    var turn = Quaternion.FromToRotation(Vector3.up, chain.normalized);
                    b.localPosition = at;
                    float spin = 190f * (float)(h.Cycle(t) % 2 == 0 ? 1 : -1) * (on ? (float)u : 0f) + 6f * jolt;
                    o.Part!.localRotation = turn * Quaternion.Euler(4f * Mathf.Sin(now * (Calm.On ? 6.5f : 13f)) * (on ? 1f : 0.2f), spin, 3f * Mathf.Sin(now * (Calm.On ? 5.5f : 11f)) * (on ? 1f : 0.2f));
                    o.Line!.localPosition = o.Part.localRotation * new Vector3(0, 3.1f, 0);
                    o.Line.localRotation = Quaternion.FromToRotation(Vector3.up, _cageTop - (at + o.Line.localPosition)) * Quaternion.Euler(0, spin, 0);
                    o.Line.localScale = new Vector3(1f, (_cageTop - (at + o.Line.localPosition)).magnitude / 14f, 1f);
                    Swing(o.Hands[0].ArmL, -28f + (on ? 30f * Mathf.Sin(now * 9f) : 0f), 0, -16);
                    Swing(o.Hands[0].LegL, -82f + (on ? 12f * Mathf.Sin(now * 10f) : 0f), 0, -8);
                    break;
                }
                case "rum_barrel":
                {
                    bool there = KaboomMotion.BoulderAt(h, t, out var at, out double rolled);
                    Shown(b, there || warn);
                    var d = Vec2.Normalize(h.B - h.A);
                    if (!there)
                        at = h.A - d * (float)(KaboomMotion.RollIn / h.On * Vec2.Distance(h.A, h.B));   // (at the top of the street, let go in a moment)
                    b.localPosition = L(at, 1.2 + (there ? 0.13 * Math.Abs(Math.Sin(now * (Calm.On ? 5.5 : 11.0))) : 0.03 * jolt));
                    b.localRotation = Along(d) * Quaternion.Euler((float)(rolled / 1.2 * 57.3), 0, 0) * Quaternion.Euler(0, 0, 3f * Mathf.Sin(now * 7f));
                    b.localScale = Vector3.one * (float)(1.0 - ManorMotion.Smooth(0.35, 0.6, since) * (since < 2f ? 1.0 : 0.0));
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        var r = o.Puffs[k];
                        Shown(r, there);
                        if (!there)
                            continue;
                        float a = Mathf.Repeat(k / 8f + now * (Calm.On ? 0.5f : 1.4f), 1f);
                        r.transform.localPosition = L(at - d * (1.2f + 3.2f * a), 0.3 + 0.7 * a);
                        r.transform.localScale = Vector3.one * (0.4f + 0.7f * a);
                        SoftPuff.Face(r.transform, k * 47f);
                        SoftPuff.Fade(r, _mpb, 0.8f * (1f - a));
                    }
                    break;
                }
                case "brawl": Brawl(o, t, now, warn, on, (float)u, since); break;
                case "slops": Slops(o, t, now, warn, (float)u, into); break;
                case "fort_gun":
                {
                    // the match, the ears, then a sheet of fire over half the road
                    float kick = hitS < 2f ? (float)CoveMotion.Recoil(hitS) : 0f;
                    var gun = Frame(_gunP - _gunD * (0.6f + 0.95f * kick), GroundH(_gunP) + 1.2 + 0.12 * Math.Sin(Math.Min(1.0, hitS * 5.0) * Math.PI), _gunD);
                    _roadGun.localPosition = gun.GetColumn(3);
                    _roadGun.localRotation = Along(_gunD) * Quaternion.Euler(2.5f + jolt * 0.8f, 0, 0);
                    float ears = warn ? Mathf.Clamp01((float)u * 3f) : on ? 1f : Mathf.Clamp01(1f - since);
                    if (into < 0f)
                        ears = 0f;
                    foreach (var g in o.Hands)
                    {
                        g.Body.localPosition = g.Home + Vector3.up * (on ? 0.12f * Mathf.Abs(Mathf.Sin(now * (Calm.On ? 7f : 14f))) * (1f - (float)u) : 0f);
                        g.Body.localRotation = g.Face * Quaternion.Euler(16f * ears, 0, 0);
                        if (g.K == 1)
                            Swing(g.ArmR, Mathf.Lerp(-30f, -92f, ears));
                        else
                        {
                            Swing(g.ArmL, -165f * ears, 0, 38f * ears);
                            Swing(g.ArmR, -165f * ears, 0, -38f * ears);
                        }
                        Swing(g.LegL, -20f * ears);
                    }
                    var side = Way(new Vec2(-_gunD.Y, _gunD.X));
                    Vector3 a0 = U(_gunP + _gunD * 1.9f, GroundH(_gunP) + 2.0), box = U(h.A, ground);
                    var into_ = Way(_gunD);
                    for (int k = 0; k < o.Fire.Count; k++)
                    {
                        var q = o.Fire[k];
                        bool lit = on && u < 0.3 || warn && k == 0;
                        Shown(q, lit);
                        if (!lit)
                            continue;
                        if (warn)
                        {   // (sparks at the touch-hole)
                            q.transform.localPosition = gun.MultiplyPoint3x4(new Vector3(0, (Calm.On ? 1.45f + 0f : 1.45f + 0.1f * Mathf.Sin(now * 40f)), -0.95f));
                            SoftPuff.Lay(q.transform, Vector3.up, 0.16f, (Calm.On ? 0.36f : 0.3f + 0.12f * Mathf.Sin(now * 50f)));
                            SoftPuff.Fade(q, _mpb, 1f);
                            continue;
                        }
                        float f = (float)u / 0.3f, w = (k / (o.Fire.Count - 1f) - 0.5f) * 2f;
                        var way = (into_ * 1f + side * (w * 0.28f) + Vector3.down * 0.14f).normalized;
                        q.transform.localPosition = a0 + way * (3.1f + 1.2f * f - 0.6f * Mathf.Abs(w));
                        SoftPuff.Lay(q.transform, Root.TransformDirection(way), 0.75f, 3.1f);
                        SoftPuff.Fade(q, _mpb, 1.2f - f);
                    }
                    if (on)
                        Boom(a0 + into_ * 2f, 1f - (float)u * 3f);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {   // (its smoke rolls out over exactly its box, and stays for the whole of its time)
                        var r = o.Puffs[k];
                        float a = hitS, life = (float)h.On + 1.1f;
                        bool seen = a < life;
                        Shown(r, seen);
                        if (!seen)
                            continue;
                        float go = Mathf.Min(1f, a * 6f), x = (Hs(k, 1, 9961) - 0.5f) * 2f * (float)(h.HalfL - 0.3), z = (Hs(k, 2, 9961) - 0.5f) * 2f * (float)(h.HalfW - 0.3), f = Mathf.Clamp01((a - (float)h.On) / 1.1f);
                        r.transform.localPosition = Vector3.Lerp(a0, box + side * x + into_ * z + Vector3.up * (0.5f + 1.5f * Hs(k, 3, 9961)), go) + Vector3.up * (0.8f * a);
                        r.transform.localScale = Vector3.one * (0.5f + 0.7f * go + 0.3f * a);
                        SoftPuff.Face(r.transform, k * 61f + a * 25f);
                        SoftPuff.Fade(r, _mpb, 1f - f);
                    }
                    break;
                }
                case "powder_keg":
                {
                    bool keg = CoveMotion.Keg(h, t, out double way, out double fuse);
                    Shown(b, keg);
                    var home = p + o.Out * 5.2f;
                    var at = Vec2.Lerp(home, p, (float)way);
                    b.localPosition = L(at, 0.66 + 0.03 * Math.Abs(jolt)) + Vector3.up * (0.9f * (1f - (float)way) * 0.6f);
                    b.localRotation = Along(-o.Out) * Quaternion.Euler((float)way * 5.2f / 0.62f * 57.3f, 0, 0) * Quaternion.Euler(0, 0, jolt * 3f);
                    b.localScale = Vector3.one * ((Calm.On ? 1f + 0.12f * (float)(fuse * fuse) : 1f + 0.12f * (float)(fuse * fuse) * (0.5f + 0.5f * Mathf.Sin(now * 34f))));
                    float after = hitS;
                    bool blast = after < h.On + 2.5f;
                    Shown(o.Pool, after < 5f);
                    o.Pool!.transform.localPosition = L(p, 0.105);
                    o.Pool.transform.localRotation = Slant(p);
                    o.Pool.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R) * Mathf.Clamp01(5f - after);
                    if (warn)
                        for (int k = 0; k < o.Fire.Count; k++)
                        {
                            Shown(o.Fire[k], k < 3);
                            if (k >= 3)
                                continue;
                            o.Fire[k].transform.localPosition = b.localPosition + Vector3.up * 0.8f + Hs(k, (Calm.On ? 3 : (int)(now * 20f)), 9962) * 0.2f * Vector3.right;
                            SoftPuff.Lay(o.Fire[k].transform, Vector3.up + Root.right * (Hs(k, (Calm.On ? 3 : (int)(now * 20f)), 9963) - 0.5f), 0.13f, 0.4f);
                            SoftPuff.Fade(o.Fire[k], _mpb, 1f);
                        }
                    else
                        Burn(o, U(p, ground), (float)h.R, on ? 1f - 0.45f * (float)u : Mathf.Clamp01(1f - since * 3f) * (blast ? 0.55f : 0f), now, on ? 3.6f - 1.6f * (float)u : 1.6f);
                    Billow(o, U(p, ground + 0.4f), hitS, 2.4f, 2.0f, 1.9f);
                    if (on)
                        Boom(U(p, ground + 2f), 1.2f - 1.4f * (float)u);
                    break;
                }
                case "dock_wave":
                {
                    // it humps up out of the dock's water, breaks over the edge, lies on the boards while it's slippery, runs off
                    float f = (float)ManorMotion.Out(h, t, h.Warn * 0.8, 0.9), dn = Mathf.Clamp01(hitS < 90f ? hitS * 1.4f : 0f);
                    var outw = o.Out;
                    Vec2 edge = h.A + outw * (float)h.HalfW, far = h.A - outw * (float)h.HalfW;
                    bool any = f > 0.01f;
                    Shown(o.Part, any && dn < 0.98f);
                    Shown(o.Pool, any);
                    var face = Along(-outw);
                    float reach = warn ? f : 1f;
                    o.Part!.localPosition = U(Vec2.Lerp(edge + outw * 7.5f, edge + outw * 2.2f, reach) - outw * (3.4f * dn), Mathf.Lerp((float)SeaY - 0.3f, ground - 0.1f, reach));
                    o.Part.localRotation = face;
                    o.Part.localScale = new Vector3(1f, (warn ? 0.25f + 1.2f * f : 1.45f * (1f - dn * dn)), 1f);
                    b.localPosition = U(edge, ground + 0.12);
                    b.localRotation = face;
                    o.Pool!.transform.localScale = new Vector3((float)h.HalfL * 2f, 1f, (float)h.HalfW * 2f * (warn ? Mathf.Clamp01(f * f * 1.4f - 0.4f) : f));
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        var r = o.Puffs[k];
                        float a = hitS - 0.02f * k + 0.25f;
                        bool seen = hitS < 90f && a > 0f && a < 0.9f;
                        Shown(r, seen);
                        if (!seen)
                            continue;
                        var v = Way(-outw) * (1f + 3f * Hs(k, 1, 9964)) + Vector3.up * (4.5f + 3f * Hs(k, 2, 9964)) + Way(o.Along) * (4f * (Hs(k, 3, 9964) - 0.5f));
                        r.transform.localPosition = U(edge, ground + 0.4) + Way(o.Along) * ((Hs(k, 4, 9964) - 0.5f) * 5.6f) + v * a + Vector3.down * (6f * a * a);
                        SoftPuff.Lay(r.transform, Root.TransformDirection(v + Vector3.down * (12f * a)), 0.24f, 0.6f);
                        SoftPuff.Fade(r, _mpb, 1.2f - a);
                    }
                    break;
                }
                case "loose_cannon":
                {
                    var d = Vec2.Normalize(h.B - h.A);
                    b.localPosition = L(p, 0.08 + 0.05 * Math.Abs(jolt)) - Way(d) * 0.25f;
                    b.localRotation = Along(d) * Quaternion.Euler(0, jolt * 2f, 1.5f * Mathf.Sin(now * 1.3f));
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        Shown(o.Puffs[k], on);
                        if (!on)
                            continue;
                        float a = Mathf.Repeat(k / 6f + now * (Calm.On ? 0.5f : 1.7f), 1f);
                        o.Puffs[k].transform.localPosition = L(p, 0.2 + 0.5 * a) - Way(d) * ((u < 0.5 ? 1f : -1f) * (1.6f + 1.4f * a)) + Way(new Vec2(-d.Y, d.X)) * (k % 2 == 0 ? 0.6f : -0.6f);
                        o.Puffs[k].transform.localScale = Vector3.one * (0.25f + 0.5f * a);
                        SoftPuff.Face(o.Puffs[k].transform, k * 47f);
                        SoftPuff.Fade(o.Puffs[k], _mpb, 0.6f * (1f - a));
                    }
                    break;
                }
                case "lamp_oil":
                {
                    double f = CoveMotion.Lamp(h, t);
                    Shown(b, f > 0.02);
                    var hang = U(p, HarbourTrack.GunDeckY + DeckHigh - 5.5);
                    b.localPosition = Vector3.Lerp(U(p, ground + 0.4), hang, (float)f);
                    b.localRotation = Quaternion.Euler(14f * Mathf.Sin(Beat(b, now, warn ? 7f : 1.6f)) + (1f - (float)f) * 200f, 0, 9f * Mathf.Sin(now * 1.9f));
                    float burn = (float)ManorMotion.Out(h, t, 0.06, 0.6);
                    Shown(o.Pool, burn > 0.02f);
                    o.Pool!.transform.localPosition = L(p, 0.115);
                    o.Pool.transform.localRotation = Slant(p);
                    float r = (float)h.R * (on ? Mathf.Clamp01(0.75f + (float)u * 4f) : burn);
                    o.Pool.transform.localScale = new Vector3(r, 1f, r);
                    Burn(o, U(p, ground), r, burn, now, 1.7f);
                    if (on)
                        Boom(U(p, ground + 1.5f), (Calm.On ? 0.32f : 0.32f + 0.06f * Mathf.Sin(now * 21f)));
                    break;
                }
                case "tentacle":
                {
                    ArmFrame(o.Arm!, h, t, now);
                    // water off it as it comes up, a great slap of spray as it lands
                    var root = U(ArmRoot(h), SeaY);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {
                        var r = o.Puffs[k];
                        bool slap = hitS < 0.9f;
                        float a = slap ? hitS : warn ? Mathf.Repeat((float)u * 3.2f + k / (float)o.Puffs.Count, 1f) * 0.8f : -1f;
                        Shown(r, a >= 0f);
                        if (a < 0f)
                            continue;
                        Vector3 from = slap ? U(h.A + o.Out * (float)((Hs(k, 1, 9971) - 0.4) * h.HalfW * 2.2) + h.Dir * (k % 2 == 0 ? 1.1f : -1.1f), ground + 0.2) : root + new Vector3(Mathf.Cos(k * 2.4f), 0, Mathf.Sin(k * 2.4f)) * 1.2f;
                        Vector3 v = (slap ? Way(h.Dir) * ((k % 2 == 0 ? 1f : -1f) * (2f + 3f * Hs(k, 2, 9971))) : new Vector3(Mathf.Cos(k * 2.4f), 0, Mathf.Sin(k * 2.4f)) * 1.6f) + Vector3.up * (3.5f + 4f * Hs(k, 3, 9971));
                        r.transform.localPosition = from + v * a + Vector3.down * (7f * a * a);
                        SoftPuff.Lay(r.transform, Root.TransformDirection(v + Vector3.down * (14f * a)), slap ? 0.26f : 0.34f, slap ? 0.6f : 0.8f);
                        SoftPuff.Fade(r, _mpb, 1.3f - a * 1.3f);
                    }
                    break;
                }
                case "fish": Cod(o, t, now, warn, on, (float)u); break;
                case "recoil":
                {
                    float f = on ? 1f : warn ? 0f : Mathf.Clamp01(1f - since * 0.7f);
                    if (into < 0f)
                        f = 0f;
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {   // (powder smoke all down the waist)
                        var r = o.Puffs[k];
                        Shown(r, f > 0.02f);
                        if (f <= 0.02f)
                            continue;
                        float a = Mathf.Repeat(Hs(k, 1, 9981) + now * 0.45f, 1f), s = ((k + 0.5f) / o.Puffs.Count - 0.5f) * 2f * (float)h.HalfL, x = (k % 2 == 0 ? 1f : -1f) * Mathf.Lerp(2.4f, 0.4f, a);
                        r.transform.localPosition = U(h.A + h.Dir * s + new Vec2(-h.Dir.Y, h.Dir.X) * x, ground + 0.7 + 1.7 * a);
                        r.transform.localScale = Vector3.one * (0.8f + 1.0f * a);
                        SoftPuff.Face(r.transform, k * 47f + now * 10f);
                        SoftPuff.Fade(r, _mpb, f * Mathf.Min(1f, 4f * a) * 1.4f * (1f - a));
                    }
                    break;
                }
                case "cannon_shot":
                {
                    bool up = CoveMotion.Shot(h, t, ground, out var at, out double y, out _);
                    Shown(o.Part, up);
                    if (up)
                    {
                        o.Part!.localPosition = U(at, y);
                        o.Part.localScale = Vector3.one * 0.62f;
                        for (int k = 0; k < o.Puffs.Count; k++)
                        {   // (it smokes as it comes)
                            bool seen = CoveMotion.Shot(h, t - 0.045 * (k + 1), ground, out var was, out double wy, out _);
                            Shown(o.Puffs[k], seen);
                            if (!seen)
                                continue;
                            o.Puffs[k].transform.localPosition = U(was, wy);
                            o.Puffs[k].transform.localScale = Vector3.one * (0.42f + 0.05f * k);
                            SoftPuff.Face(o.Puffs[k].transform, k * 47f);
                            SoftPuff.Fade(o.Puffs[k], _mpb, 0.8f * (1f - k / (float)o.Puffs.Count));
                        }
                    }
                    else
                        Billow(o, U(p, ground + 0.3f), hitS, 2.0f, 1.9f, 1.5f);
                    float f = on ? 1f : Mathf.Clamp01(1f - since * 2.2f);
                    if (into < 0f || warn)
                        f = 0f;
                    Shown(o.Pool, f > 0.02f);
                    o.Pool!.transform.localPosition = L(p, 0.115);
                    o.Pool.transform.localRotation = Slant(p);
                    o.Pool.transform.localScale = new Vector3((float)h.R * f, 1f, (float)h.R * f);
                    Burn(o, U(p, ground), (float)h.R, on ? 1f - 0.35f * (float)u : f * 0.6f, now, on && u < 0.25 ? 3.2f : 1.7f);
                    if (on)
                        Boom(U(p, ground + 1.8f), 1f - 1.6f * (float)u);
                    break;
                }
            }
        }

        /// <summary>Six of them: out of the tavern's door in a heap, round and round on their spot in a cloud of dust, dragged back in.</summary>
        void Brawl(Act o, double t, float now, bool warn, bool on, float u, float since)
        {
            var h = o.H;
            float f = (float)ManorMotion.Out(h, t, 1.0, 1.8);
            for (int k = 0; k < o.Hands.Count; k++)
            {
                var q = o.Hands[k];
                // (two first, the rest piling after them)
                float g = warn ? Mathf.Clamp01(f * 1.6f - 0.12f * k) : f;
                if (on)
                    g = 1f;
                Shown(q.Body, g > 0.02f);
                if (g <= 0.02f)
                    continue;
                float a = now * (2.6f + 0.35f * k) * (k % 2 == 0 ? 1f : -1f) + k * 1.05f, r = 0.55f + 0.85f * Hs(k, 1, 9991) * (0.7f + 0.3f * Mathf.Sin(now * 5f + k));
                Vec2 spot = h.A + V(Math.Cos(a), Math.Sin(a)) * r, at = Vec2.Lerp(_tavernDoor, spot, Mathf.SmoothStep(0f, 1f, g));
                float hop = Mathf.Abs(Mathf.Sin(now * 9f + k * 1.3f));
                double y = GdMath.Lerp(_tavern.Y, GroundH(at), Math.Min(1.0, g * 2.0));
                q.Body.localPosition = U(at, y + 0.05 + 0.55 * hop * g);
                bool home = !warn && !on;
                q.Body.localRotation = Along(home ? h.A - _tavernDoor : h.A - spot + V(0.01, 0)) * Quaternion.Euler(home ? -60f : 35f * Mathf.Sin(now * 8f + k * 2f), 0, home ? 0f : 40f * Mathf.Sin(now * 7f + k));
                Swing(q.ArmL, -95f + 80f * Mathf.Sin(now * (Calm.On ? 9f : 17f) + k), 0, -20f);
                Swing(q.ArmR, -95f - 80f * Mathf.Sin(now * (Calm.On ? 10f : 19f) + k), 0, 20f);
                Swing(q.LegL, 65f * Mathf.Sin(now * (Calm.On ? 6.5f : 13f) + k));
                Swing(q.LegR, -65f * Mathf.Sin(now * (Calm.On ? 7f : 14f) + k));
            }
            for (int k = 0; k < o.Puffs.Count; k++)
            {
                var r = o.Puffs[k];
                bool seen = on || f > 0.6f;
                Shown(r, seen);
                if (!seen)
                    continue;
                float a = Mathf.Repeat(Hs(k, 2, 9991) + now * (Calm.On ? 0.5f : 1.2f), 1f), w = k * 2.4f + Mathf.Floor(Hs(k, 2, 9991) + now * (Calm.On ? 0.5f : 1.2f)), d = (float)h.R * (0.5f + 0.4f * Hs(k, 3, 9991));
                r.transform.localPosition = L(h.A, 0.35 + 1.3 * a) + new Vector3(Mathf.Cos(w) * d, 0, Mathf.Sin(w) * d);
                r.transform.localScale = Vector3.one * (0.45f + 0.55f * a);
                SoftPuff.Face(r.transform, k * 47f + now * 60f);
                SoftPuff.Fade(r, _mpb, 1.5f * (1f - a) * Mathf.Min(1f, a * 6f));
            }
        }

        void Slops(Act o, double t, float now, bool warn, float u, float into)
        {
            var h = o.H;
            // upstairs: leans out, looks both ways, tips it
            var l = _bucketHouse!;
            var f = l.Face;
            var win = U(l.C + f * (float)(l.Deep * 0.5 - 0.42), l.Y + 3.75);
            float lean = warn ? Mathf.SmoothStep(0f, 1f, u * 1.6f) : into >= 0f ? Mathf.Clamp01(1.4f - (into - (float)h.Warn)) : 0f, tip = warn ? Mathf.SmoothStep(0f, 1f, (u - 0.62f) / 0.2f) : lean;
            var g = o.Hands[0];
            g.Body.localPosition = win + Way(f) * (-0.35f + 0.4f * lean) + Vector3.down * 1.3f;
            g.Body.localRotation = Along(f) * Quaternion.Euler(4f + 26f * lean, warn && u < 0.5f ? 32f * Mathf.Sin(u * 12f) : 0f, 0);
            Swing(g.ArmL, -70f - 26f * lean, 0, 8f);
            Swing(g.ArmR, -70f - 26f * lean, 0, -8f);
            Shown(g.LegL, false);
            Shown(g.LegR, false);
            var hold = win + Way(f) * (0.35f + 0.8f * lean) + Vector3.up * (0.05f - 0.25f * lean);
            o.Part!.localPosition = hold;
            o.Part.localRotation = Along(f) * Quaternion.Euler(125f * tip, 0, 0);
            float ground = (float)GroundH(h.A);
            for (int k = 0; k < o.Puffs.Count; k++)
            {
                float a = into - ((float)h.Warn - 0.52f) - 0.022f * k, fly = 0.5f;
                bool seen = into >= 0f && a > 0f && a < fly;
                Shown(o.Puffs[k], seen);
                if (!seen)
                    continue;
                float q = a / fly;
                var to = U(h.A + V(Math.Cos(k * 2.4), Math.Sin(k * 2.4)) * (1.0f * Hs(k, 1, 9992)), ground + 0.1);
                Vector3 At(float x) => Vector3.Lerp(hold, to, x) + Vector3.up * (1.2f * 4f * x * (1f - x) * 0.5f);
                o.Puffs[k].transform.localPosition = At(q);
                SoftPuff.Lay(o.Puffs[k].transform, Root.TransformDirection(At(q + 0.05f) - At(q)), 0.2f, 0.45f);
                SoftPuff.Fade(o.Puffs[k], _mpb, 1f);
            }
            double pool = ManorMotion.Out(h, t, 0.12, 1.6);
            Shown(o.Body, pool > 0.02);
            o.Body.localPosition = L(h.A, 0.11);
            o.Body.localRotation = Slant(h.A);
            o.Body.localScale = new Vector3((float)(h.R * pool), 1f, (float)(h.R * pool));
        }

        /// <summary>The fishwife's barrow goes over and the day's catch is all over the cobbles, slapping about.</summary>
        void Cod(Act o, double t, float now, bool warn, bool on, float u)
        {
            var h = o.H;
            double f = ManorMotion.Out(h, t, 0.7, 1.4);
            var by = h.A + o.Out * 5.7f;
            float tip = (float)ManorMotion.Out(h, t, 0.9, 1.6);
            o.Part!.localPosition = L(by, 0.02);
            o.Part.localRotation = Along(-o.Out) * Quaternion.Euler(0, 0, 0) * Quaternion.Euler(58f * tip, 0, 0);
            var g = o.Hands[0];
            Vec2 stand = by + o.Out * 1.75f + o.Along * 0.3f;
            g.Body.localPosition = L(stand, 0.02 + (on ? 0.1 * Math.Abs(Math.Sin(now * 8.0)) : 0.0));
            g.Body.localRotation = Along(-o.Out) * Quaternion.Euler(0, on ? 18f * Mathf.Sin(now * 5f) : 0f, 0);
            Swing(g.ArmL, on ? -40f : -62f);
            Swing(g.ArmR, on ? -140f + 45f * Mathf.Sin(now * (Calm.On ? 6.5f : 13f)) : -62f);
            float ground = (float)GroundH(h.A);
            for (int k = 0; k < o.Body.childCount; k++)
            {
                var c = o.Body.GetChild(k);
                if (c.name != "cod")
                    continue;
                float each = Mathf.Clamp01((float)f * 1.5f - 0.5f * Hs(k, 1, 9993));
                if (on)
                    each = 1f;
                Shown(c, each > 0.01f);
                float a = k * 2.4f, r = ((float)h.R - 0.3f) * Mathf.Sqrt((k + 0.5f) / 26f), flop = on ? Mathf.Max(0f, Mathf.Sin(now * (7f + 4f * Hs(k, 2, 9993)) + k)) : 0f;
                Vector3 from = L(by - o.Out * 0.9f, 0.8), to = U(h.A + V(Math.Cos(a), Math.Sin(a)) * r, ground + 0.17 + 0.3 * flop);
                c.localPosition = Vector3.Lerp(from, to, each) + Vector3.up * (1.3f * Mathf.Sin(each * Mathf.PI));
                c.localRotation = Quaternion.Euler(18f * flop, k * 73f + 20f * flop, 90f * Hs(k, 3, 9993) + 40f * flop);
            }
            Shown(o.Pool, f > 0.02);
            o.Pool!.transform.localPosition = L(h.A, 0.105);
            o.Pool.transform.localScale = new Vector3((float)(h.R * f), 1f, (float)(h.R * f));
        }

        // ------------------------------------------------------------------ shaking, sounds

        /// <summary>The ground jumps when an arm lands near, when shot or a keg goes up near, and through the broadside by the ships.</summary>
        public override double ShakeAt(Vec3 p)
        {
            var q = new Vec2(p.X, p.Z);
            double most = 0.0;
            foreach (var h in T.Hazards)
            {
                double s = KaboomMotion.Into(h, _t0) - h.Warn;
                if (s < 0.0 || s > 0.7)
                    continue;
                double k = h.Id == "tentacle" ? 0.16 : h.Id == "powder_keg" || h.Id == "cannon_shot" ? 0.12 : h.Id == "fort_gun" ? 0.1 : 0.0;
                if (k > 0.0)
                    most = Math.Max(most, k * (1.0 - s / 0.7) * Math.Max(0.0, 1.0 - Vec2.Distance(q, h.Pos(_t0)) / 34.0));
            }
            double ships = Math.Max(0.0, 1.0 - Seg(q, HarbourTrack.ShipA, HarbourTrack.ShipB).D / 60.0);
            return Math.Min(0.16, most + 0.035 * ships * CoveMotion.Fire(T.Erupt, _t0));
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
            var cam = Camera.main;
            var ear = cam != null ? Root.InverseTransformPoint(cam.transform.position) : Vector3.zero;
            Vec3 Near_(Vector3 at, float most)   // (a far gun is still heard: no farther off than `most`)
            {
                var d = at - ear;
                return ToGd(ear + (d.magnitude > most ? d.normalized * most : d));
            }
            if (T.Erupt is KartHazard e)
            {
                for (int k = 0; k < 9; k++)   // the drums: a slow beat, then a roll
                    if (At(e, k < 6 ? 0.02 + k * 0.36 : 2.16 + (k - 6) * 0.2))
                        AudioSystem.At("st_kaiju_step", Near_(_ships[0].Body.localPosition, 8f), 0.9, k % 3 == 0 ? 1.45 : 1.9);
                foreach (var g in _guns)
                {
                    double a = CoveMotion.Fired(e, g.Enemy, g.K, t), b = CoveMotion.Fired(e, g.Enemy, g.K, t0);
                    if (!g.Away && a < b && a < 0.5 && g.K % 2 == 0)
                    {
                        var at = U(CoveMotion.Muzzle(g.Enemy, g.K, false, out double y), y);
                        AudioSystem.At("st_cannon", Near_(at, g.Enemy ? 10f : 8f), Mathf.Clamp(1.45f - (at - ear).magnitude / 170f, 0.4f, 1.15f) * (e.At(t).S == KartHazardState.Active ? 1f : 0.6f), 0.8 + 0.25 * Hs(g.K, 2, 9994));
                    }
                }
            }
            foreach (var h in T.Hazards)
                foreach (var (id, warn, wp, hit, hp) in Cues)
                {
                    if (id != h.Id || h.Id == "recoil")
                        continue;
                    var p = W3(h.Pos(t), 1.0 + GroundH(h.Pos(t)));
                    if (warn != "" && At(h, 0.0)) AudioSystem.At(warn, p, 0.8, wp);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, 1.0, hp);
                    if (id == "gibbet")
                        for (int k = 1; k < 4; k++)   // (iron on iron, all the way over and back)
                            if (At(h, h.Warn + h.On * k / 4.0)) AudioSystem.At("ltw_chain", p, 0.6, 1.1 + 0.15 * k);
                    if (id == "cargo_net" && At(h, h.Warn + h.On * 0.5)) AudioSystem.At("creak", p, 0.9, 0.6);
                    if (id == "brawl")
                        for (int k = 1; k < 6; k++)
                            if (At(h, h.Warn + k * 0.5)) AudioSystem.At(k % 2 == 0 ? "slap" : "oof", p, 0.8, 0.9 + 0.1 * k);
                }
        }

        /// <summary>Hazard, its warning's sound and pitch, its hit's ("" = none).</summary>
        static readonly (string Id, string Warn, double WarnPitch, string Hit, double HitPitch)[] Cues =
        {
            ("cargo_net", "creak", 0.65, "whoosh", 0.6), ("brawl", "dl_groan", 1.2, "veh_crash_wood", 1.0), ("rum_barrel", "creak", 1.0, "veh_rattle", 0.7), ("slops", "whistle", 1.0, "splat", 1.0), ("fort_gun", "fuse", 1.0, "st_cannon", 1.0),
            ("gibbet", "ltw_chain", 0.8, "ltw_chain", 1.0), ("powder_keg", "fuse", 1.0, "dl_explosion", 1.0), ("dock_wave", "glug", 0.7, "splash", 0.8), ("loose_cannon", "creak", 0.8, "veh_rattle", 0.55), ("lamp_oil", "creak", 1.2, "molotov", 1.0),
            ("tentacle", "splash", 0.6, "st_slam", 1.1), ("fish", "oof", 1.35, "splat", 0.9), ("cannon_shot", "whistle", 0.6, "boom", 1.0),
        };
    }
}
