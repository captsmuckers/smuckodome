using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The pier: boards with the sea showing through, iron legs with a skirt of weed, booths hung out over the water, half an arch of bulbs over the road every so
    /// often (the other halves went with the wheel, last time); and off its end the big wheel, forty metres of it, on a stand that has had enough.</summary>
    public sealed partial class BeachView
    {
        void Pier()
        {
            var iron = Painted(new Color(0.34f, 0.5f, 0.5f));
            var pale = Painted(WhiteP);
            // legs and what ties them
            for (int k = 0; k + 3 < _legs.Count; k += 4)
            {
                for (int q = 0; q < 4; q++)
                {
                    var p = _legs[k + q];
                    _fab.Tube(iron, U(p, -3.8), U(p, -0.35), 0.3f, 9, false);
                    _fab.Lathe(iron, U(p, -0.75), new[] { (0.3f, 0f), (0.5f, 0.3f), (0.5f, 0.42f) }, 9);
                    _fab.Lathe(Painted(new Color(0.24f, 0.3f, 0.16f)), U(p, -1.4), new[] { (0.34f, 0f), (0.37f, 0.5f), (0.33f, 0.86f) }, 9);   // (weed up to the tide line)
                    if (q < 3)
                    {
                        _fab.Beam(iron, U(p, -2.6), U(_legs[k + q + 1], -0.6), 0.09f);
                        _fab.Beam(iron, U(p, -0.6), U(_legs[k + q + 1], -2.6), 0.09f);
                    }
                    if (k >= 4 && Vec2.Distance(p, _legs[k + q - 4]) < 12f)
                        _fab.Beam(iron, U(p, -0.42), U(_legs[k + q - 4], -0.42), 0.2f, 0.3f);
                }
                _fab.Beam(iron, U(_legs[k], -0.32), U(_legs[k + 3], -0.32), 0.26f, 0.36f);
            }
            // the deck's edge, with cast-iron lace hanging from it
            for (double s = SPier; s < SPierEnd; s += 1.5)
                foreach (double lat in new[] { -9.65, 9.65 })
                {
                    Vector3 a = U(LineAt(s, lat), 0), b = U(LineAt(s + 1.5, lat), 0);
                    _fab.Beam(pale, a - Vector3.up * 0.14f, b - Vector3.up * 0.14f, 0.12f, 0.36f);
                    _fab.Beam(pale, a - Vector3.up * 0.3f, (a + b) * 0.5f - Vector3.up * 0.62f, 0.05f);
                    _fab.Beam(pale, (a + b) * 0.5f - Vector3.up * 0.62f, b - Vector3.up * 0.3f, 0.05f);
                }
            HalfArches();
            Booths();
            PierGate();
            _fab.Commit(Root, "pier");
        }

        /// <summary>From the landward rail a curved iron arm over the road's right half, bulbs along it; across from it its stump.</summary>
        void HalfArches()
        {
            var iron = Painted(Teal);
            Vector3? wasTip = null, wasPost = null;
            int n = 0;
            for (double s = SPier + 12; s < Sm(BeachTrack.PierEnd, 0.1); s += 17.0, n++)
            {
                Vec2 c = LineAt(s, 0), d = LineWay(s, 0), r = new Vec2(-d.Y, d.X);
                Vector3 A(double lat, double y) => U(c + r * (float)lat, y);
                Vector3 Arc(float u) => A(10.1 - 9.6 * Math.Sin(u * Math.PI * 0.5), 3.0 + 6.4 * (1.0 - Math.Cos(u * Math.PI * 0.5) + 0.0) * 0.35 + 5.2 * Math.Sin(u * Math.PI * 0.5));
                _fab.Tube(iron, A(10.1, -0.4), A(10.1, 3.2), 0.16f, 8);
                _fab.Lathe(_brass, A(10.1, 2.8), new[] { (0.16f, 0f), (0.3f, 0.2f), (0.3f, 0.32f), (0.16f, 0.5f) }, 8);
                const int N = 12;
                for (int k = 0; k < N; k++)
                {
                    Vector3 a = Arc((float)k / N), b = Arc((k + 1f) / N);
                    _fab.Beam(iron, a, b, 0.16f, 0.16f);
                    Bulb(a + Vector3.up * 0.26f, 0.15f, Party[(k + n) % Party.Length], k % 3);
                    if (k < N - 1 && k > 1)   // (a second bar under it, scrolls between)
                    {
                        _fab.Beam(iron, a - Vector3.up * 0.7f, b - Vector3.up * 0.7f, 0.08f);
                        _fab.Beam(iron, a, b - Vector3.up * 0.7f, 0.05f);
                    }
                }
                var tip = Arc(1f);
                Bulb(tip - Vector3.up * 0.25f, 0.4f, Warm, 3, 0f);
                _fab.Lathe(_brass, tip - Vector3.up * 0.05f, new[] { (0.46f, 0f), (0.3f, 0.2f), (0.08f, 0.4f) }, 10);
                if (wasTip is Vector3 w)
                    Festoon(w, tip, 1.1f, 0.85f, k => k % 2 == 0 ? Warm : PinkB, 0.12f);
                if (wasPost is Vector3 wp)
                    Festoon(wp, A(10.1, 3.4), 0.9f, 0.9f, null, 0.11f);
                (wasTip, wasPost) = (tip, A(10.1, 3.4));
                // the stump over there, bent out over the sea
                _fab.Tube(iron, A(-10.1, -0.4), A(-10.1, 2.4), 0.16f, 8);
                _fab.Beam(iron, A(-10.1, 2.4), A(-10.7, 3.5), 0.16f);
                _fab.Beam(iron, A(-10.7, 3.5), A(-12.0, 3.9), 0.13f);
                _fab.Beam(_wire, A(-12.0, 3.9), A(-12.4, 2.2), 0.04f);
            }
        }

        readonly List<(Vec2 P, Vec2 Face, int Kind)> _booths = new List<(Vec2, Vec2, int)>();

        void Booths()
        {
            var m = new PaintMesh();
            int n = 0;
            foreach (var (s, side) in new[] { (SPier - 9.0, 1.0), (SPier + 20.5, 1.0), (SPier + 37.5, -1.0), (SPier + 54.5, 1.0), (SPier + 71.5, -1.0), (SPier + 88.5, 1.0), (SPier + 105.5, 1.0), (SPierEnd - 9.0, -1.0) })
            {
                Vec2 p = LineAt(s, side * 12.6), f = Vec2.Normalize(LineAt(s, 0) - p);
                bool dry = Out(p) < 0.0;
                double y = dry ? Math.Max(0.0, Low(p)) : 0.0;
                _booths.Add((p, f, n));
                var F = Frame(p, y, f);
                Vector3 A(float x, float yy, float z) => F.MultiplyPoint3x4(new Vector3(x, yy, z));
                var q = Along(f);
                Color c = new[] { Lilac * 0.75f, Coral, Teal, Butter, Rose, Navy, Mint, Coral }[n % 8];
                _fab.Box(_oldWood, A(0, -0.08f, -0.2f), new Vector3(4.6f, 0.2f, 5.2f), q);
                if (!dry)
                    foreach (var (x, z) in new[] { (-1.9f, -2f), (1.9f, -2f), (-1.9f, 1.6f), (1.9f, 1.6f) })
                    {
                        _fab.Tube(Painted(new Color(0.34f, 0.5f, 0.5f)), A(x, -3.6f, z), A(x, 0, z), 0.16f, 7, false);
                        _fab.Beam(Painted(new Color(0.34f, 0.5f, 0.5f)), A(x, -2.2f, z), A(-x, -0.2f, z), 0.07f);
                    }
                // the hut: open to the road over a counter
                var wood = Painted(c);
                _fab.Box(wood, A(0, 1.5f, -2.0f), new Vector3(3.8f, 3f, 0.16f), q);
                foreach (float x in new[] { -1.85f, 1.85f })
                {
                    _fab.Box(wood, A(x, 1.5f, -0.5f), new Vector3(0.14f, 3f, 3f), q);
                    _fab.Box(Painted(WhiteP), A(x, 1.5f, 1.0f), new Vector3(0.2f, 3f, 0.2f), q);
                }
                _fab.Box(Painted(WhiteP), A(0, 0.55f, 1.0f), new Vector3(3.7f, 1.1f, 0.14f), q);
                for (int k = 0; k < 6; k++)
                    if (k % 2 == 0)
                        _fab.Box(wood, A(-1.55f + 0.62f * k, 0.55f, 1.04f), new Vector3(0.62f, 1.1f, 0.14f), q);
                _fab.Box(_oldWood, A(0, 1.14f, 1.05f), new Vector3(4.0f, 0.1f, 0.6f), q);
                // a pointed striped roof, scalloped, with bulbs round it
                m.At(F);
                const int N = 16;
                for (int k = 0; k < N; k++)
                {
                    float a0 = k * Mathf.PI * 2f / N, a1 = (k + 1) * Mathf.PI * 2f / N;
                    Vector3 R(float a) { float k2 = 1f / Mathf.Max(Mathf.Abs(Mathf.Cos(a)), Mathf.Abs(Mathf.Sin(a))); return new Vector3(Mathf.Cos(a) * k2 * 2.35f, 3.0f, -0.5f + Mathf.Sin(a) * k2 * 2.15f); }
                    Vector3 v0 = R(a0), v1 = R(a1), tip = new Vector3(0, 4.9f, -0.5f), nn = Vector3.Cross(v1 - v0, tip - v0).normalized;
                    if (nn.y < 0f) nn = -nn;
                    var col = k % 2 == 0 ? c : WhiteP;
                    m.Quad(v0, v1, tip, tip, nn, col);
                    m.Sheet(v0, v1, v1 - Vector3.up * 0.34f, v0 - Vector3.up * 0.34f, col);
                    Bulb(F.MultiplyPoint3x4(v0 - Vector3.up * 0.42f), 0.1f, k % 2 == 0 ? Warm : RedB, k % 3);
                }
                m.Ball(new Vector3(0, 5.05f, -0.5f), new Vector3(0.22f, 0.22f, 0.22f), C3(0.95, 0.68, 0.22));
                Goods(m, n);
                if (n % 3 == 0)
                    Lit(A(0, 2.6f, 0.2f), new Color(1f, 0.72f, 0.4f), 8, 14);
                // what it's for, in lights over the front
                Drawing(new[] { "moonbed", "fishtop", "pint", "gull", "lobster", "anchor", "martini", "crown" }[n % 8], A(0, 5.9f, 1.5f), Way(f), 2.6f, 0.2f, 0.075f);
                n++;
            }
            m.Commit(Root, "booths");
        }

        /// <summary>What's on the counter and the shelves (the mesh is in the booth's own frame).</summary>
        static void Goods(PaintMesh m, int kind)
        {
            switch (kind % 8)
            {
                case 0:   // the fortune teller: a cloth, a ball, stars on the back wall
                    m.Box(new Vector3(0, 1.22f, 1.05f), new Vector3(2.4f, 0.06f, 0.7f), C3(0.36, 0.14, 0.42), true);
                    m.Ball(new Vector3(0, 1.5f, 1.05f), new Vector3(0.24f, 0.24f, 0.24f), C3(0.72, 0.9, 1.0), 14, 9);
                    m.Bar(new Vector3(0, 1.22f, 1.05f), new Vector3(0, 1.34f, 1.05f), 0.2f, 0.14f, C3(0.95, 0.68, 0.22), 10);
                    for (int k = 0; k < 9; k++)
                        m.Disc(new Vector3(-1.5f + 0.38f * k, 1.7f + 0.9f * Hs(k, 1, 231), -1.9f), Vector3.forward, 0.09f, C3(1, 0.85, 0.4), 5);
                    break;
                case 1: case 4:   // cockles and whelks: tubs, a scale, lemons
                    for (int k = 0; k < 5; k++)
                    {
                        m.Bar(new Vector3(-1.4f + 0.7f * k, 1.2f, 1.05f), new Vector3(-1.4f + 0.7f * k, 1.42f, 1.05f), 0.2f, 0.27f, WhiteP, 10);
                        m.Ball(new Vector3(-1.4f + 0.7f * k, 1.42f, 1.05f), new Vector3(0.25f, 0.12f, 0.25f), new[] { C3(0.95, 0.6, 0.45), C3(0.95, 0.82, 0.25), C3(0.5, 0.42, 0.4) }[k % 3], 8, 5);
                    }
                    break;
                case 2: case 6:   // drink
                    for (int k = 0; k < 16; k++)
                    {
                        Vector3 b = new Vector3(-1.6f + 0.42f * (k % 8), k < 8 ? 1.5f : 2.2f, -1.75f);
                        m.Bar(b, b + Vector3.up * 0.3f, 0.09f, new[] { C3(0.2, 0.5, 0.25), C3(0.8, 0.45, 0.1), C3(0.75, 0.15, 0.15), C3(0.85, 0.85, 0.8) }[k * 5 % 4], 7);
                        m.Bar(b + Vector3.up * 0.3f, b + Vector3.up * 0.46f, 0.045f, 0.035f, C3(0.9, 0.8, 0.5), 6);
                    }
                    foreach (float y in new[] { 1.46f, 2.16f })
                        m.Box(new Vector3(0, y, -1.75f), new Vector3(3.5f, 0.06f, 0.34f), C3(0.45, 0.3, 0.2), true);
                    break;
                case 3: case 7:   // the rifle range: ducks going nowhere, two of them face down
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 b = new Vector3(-1.4f + 0.55f * k, 1.7f + 0.55f * (k % 2), -1.7f);
                        bool dead = k == 1 || k == 4;
                        m.Ball(b, new Vector3(0.22f, dead ? 0.06f : 0.15f, 0.05f), C3(0.98, 0.78, 0.2), 9, 6);
                        if (!dead)
                            m.Ball(b + new Vector3(0.17f, 0.17f, 0), new Vector3(0.1f, 0.1f, 0.05f), C3(0.98, 0.78, 0.2), 8, 5);
                    }
                    foreach (float x in new[] { -0.8f, 0.8f })
                        m.Bar(new Vector3(x, 1.24f, 1.3f), new Vector3(x + 0.2f, 1.3f, 0.5f), 0.035f, C3(0.2, 0.16, 0.14));
                    break;
                default:   // hats that were funny in July
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 b = new Vector3(-1.4f + 0.56f * k, 1.9f + 0.35f * (k % 2), -1.7f);
                        m.Bar(b, b + Vector3.forward * 0.04f, 0.26f, new[] { Coral, Navy, Butter }[k % 3], 12);
                        m.Ball(b + Vector3.forward * 0.05f, new Vector3(0.16f, 0.16f, 0.14f), new[] { Coral, Navy, Butter }[k % 3], 10, 6);
                    }
                    break;
            }
        }

        /// <summary>Where the pier begins: two white towers with onion domes; the clock on one stopped, the other has none.</summary>
        void PierGate()
        {
            double s = SPier + 1.0;
            Vec2 c = LineAt(s, 0), d = LineWay(s, 0), r = new Vec2(-d.Y, d.X);
            foreach (double side in new[] { -1.0, 1.0 })
            {
                Vec2 p = c + r * (float)(side * 11.6);
                var white = Painted(WhiteP);
                _fab.Lathe(white, U(p, -3), new[] { (1.75f, 0f), (1.75f, 3.4f), (1.5f, 3.6f), (1.45f, 9.8f), (1.8f, 10.1f), (1.8f, 10.5f), (1.35f, 10.6f), (1.35f, 12.2f), (1.7f, 12.4f), (1.7f, 12.7f) }, 10);
                _fab.Lathe(_copper, U(p, 9.7), new[] { (1.4f, 0f), (1.95f, 0.8f), (1.9f, 1.5f), (1.2f, 2.5f), (0.4f, 3.2f), (0.14f, 4.0f), (0f, 5.4f) }, 12);
                for (int k = 0; k < 10; k++)
                    Bulb(U(p, 7.35) + new Vector3(Mathf.Cos(k * 0.628f), 0, Mathf.Sin(k * 0.628f)) * 1.9f, 0.16f, Warm, k % 3);
                var m = new PaintMesh();
                m.At(U(p, 5.2), Way(-d));
                m.Bar(new Vector3(0, 0, 1.35f), new Vector3(0, 0, 1.56f), 0.95f, C3(0.95, 0.68, 0.22), 20);
                m.Disc(new Vector3(0, 0, 1.57f), Vector3.forward, 0.86f, side < 0 ? C3(0.95, 0.9, 0.78) : C3(0.12, 0.1, 0.12), 20);
                if (side < 0)
                {
                    m.Bar(new Vector3(0, 0, 1.6f), new Vector3(0.36f, 0.32f, 1.6f), 0.045f, Navy, 5);
                    m.Bar(new Vector3(0, 0, 1.6f), new Vector3(-0.1f, 0.7f, 1.6f), 0.03f, Navy, 5);
                }
                m.Commit(Root, "pier clock");
            }
            // strings between them, well over the road
            Festoon(U(c - r * 11.6f, 9.0), U(c + r * 11.6f, 9.0), 1.0f, 0.7f, null, 0.14f, 0);
            Festoon(U(c - r * 11.6f, 7.4), U(c + r * 11.6f, 7.4), -1.4f, 0.7f, k => k % 2 == 0 ? Warm : RedB, 0.13f, 0);
        }

        // ------------------------------------------------------------------ the big wheel

        const float WheelR = (float)BeachTrack.WheelR, CabinR = 16.6f;
        const int Cabins = 10;
        Transform _wheel = null!, _spin = null!;
        readonly List<Transform> _cabins = new List<Transform>();
        /// <summary>Which of its cabins come off, in the order Core's loose cabins do.</summary>
        static readonly int[] Loose = { 2, 9, 6, 4 };
        static Color[] CabinC => new[] { Coral, Teal, Butter, Rose, Sky_, Mint };   // (not a static: the paints are in another file)

        void BigWheel()
        {
            _wheel = Node("big wheel");
            _spin = Node("spin", _wheel);
            var red = Painted(new Color(0.84f, 0.24f, 0.18f));
            var white = Painted(WhiteP);
            const int N = 40;
            Vector3 At(float a, float r, float x) => new Vector3(x, Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            var bulbs = new[] { new PaintMesh(), new PaintMesh(), new PaintMesh() };
            void B(Vector3 p, float r, Color c, int k)
            {
                if (Hs(_bulbN++, 1, 9721) < 0.18f)
                    return;
                bulbs[k % 3].At(Matrix4x4.identity).Ball(p, Vector3.one * r, c, 5, 3);
            }
            foreach (float x in new[] { -1.0f, 1.0f })
            {
                for (int k = 0; k < N; k++)
                {
                    float a = k * Mathf.PI * 2f / N, b = (k + 1) * Mathf.PI * 2f / N;
                    _fab.Beam(k % 2 == 0 ? red : white, At(a, WheelR - 0.2f, x), At(b, WheelR - 0.2f, x), 0.34f, 0.4f);
                    _fab.Beam(red, At(a, WheelR - 2.4f, x), At(b, WheelR - 2.4f, x), 0.18f, 0.22f);
                    _fab.Beam(white, At(a, WheelR - 2.4f, x), At(b, WheelR - 0.3f, x), 0.1f);
                    _fab.Beam(white, At(b, WheelR - 2.4f, x), At(b, WheelR - 0.3f, x), 0.1f);
                    B(At(a, WheelR - 0.2f, x * 1.24f), 0.2f, k % 2 == 0 ? Warm : RedB, k);
                    B(At((a + b) * 0.5f, WheelR - 0.2f, x * 1.24f), 0.16f, Warm, k + 1);
                }
                for (int k = 0; k < Cabins * 2; k++)
                {
                    float a = k * Mathf.PI / Cabins;
                    _fab.Beam(k % 2 == 0 ? white : red, At(a, 1.2f, x * 1.5f), At(a, WheelR - 2.4f, x), 0.17f, 0.2f);
                    if (k % 2 == 0)
                        for (int q = 0; q < 9; q++)
                            B(At(a, 3.2f + 1.7f * q, x * Mathf.Lerp(1.62f, 1.2f, q / 8f)), 0.15f, Party[(k / 2 + q) % Party.Length], q);
                    float b = (k + 1) * Mathf.PI / Cabins;
                    _fab.Beam(red, At(a, 9.5f, x * 1.25f), At(b, 9.5f, x * 1.25f), 0.12f, 0.14f);
                }
                // a great star at the hub
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f, b = (k + 1) * Mathf.PI / 8f, ra = k % 2 == 0 ? 5.2f : 2.4f, rb = k % 2 == 0 ? 2.4f : 5.2f;
                    _fab.Beam(_goldLine, At(a, ra, x * 1.55f), At(b, rb, x * 1.55f), 0.16f, 0.2f);
                    B(At(a, ra, x * 1.75f), 0.2f, Amber, k);
                }
            }
            for (int k = 0; k < N; k++)
            {
                float a = k * Mathf.PI * 2f / N;
                _fab.Beam(white, At(a, WheelR - 0.2f, -1f), At(a, WheelR - 0.2f, 1f), 0.16f);
            }
            _fab.Tube(red, new Vector3(-2.3f, 0, 0), new Vector3(2.3f, 0, 0), 0.95f, 14);
            _fab.Tube(_brass, new Vector3(-2.5f, 0, 0), new Vector3(2.5f, 0, 0), 0.5f, 12);
            _fab.Commit(_spin, "wheel");
            for (int k = 0; k < 3; k++)
                if (bulbs[k].Commit(_spin, "wheel bulbs", false, _bulbM[k])?.GetComponent<Renderer>() is Renderer br)
                    _wheelBulbs.Add(br);
            for (int k = 0; k < Cabins; k++)
            {
                var c = Node("cabin", _wheel);
                CabinMesh(CabinC[k % CabinC.Length]).Commit(c, "cabin");
                _cabins.Add(c);
            }
            // its stand: two A-frames in the sea, a landing with a hut and a lever
            Vec2 d = BeachMotion.StandD, r = new Vec2(-d.Y, d.X), o = BeachTrack.BigWheel;
            float hub = WheelR + (float)BeachMotion.StandY;
            var iron = Painted(new Color(0.34f, 0.5f, 0.5f));
            foreach (float s in new[] { -1f, 1f })
            {
                Vec2 b = o + r * (s * 3.1f);
                foreach (float z in new[] { -10f, 10f })
                {
                    Vector3 f = U(b + r * (s * 3.4f) + d * z, -4), t = U(b + d * (z * 0.06f), hub - 0.6);
                    _fab.Beam(iron, f, t, 0.55f);
                    _fab.Beam(iron, f + Way(r) * (s * 1.3f), t, 0.3f);
                    for (int j = 1; j < 8; j++)
                        _fab.Beam(iron, Vector3.Lerp(f, t, j / 8f), Vector3.Lerp(f + Way(r) * (s * 1.3f), t, (j - 0.5f) / 8f), 0.13f);
                }
                foreach (float h in new[] { 0.25f, 0.55f })
                    _fab.Beam(iron, Vector3.Lerp(U(b + r * (s * 3.4f) + d * -10f, -4), U(b, hub), h), Vector3.Lerp(U(b + r * (s * 3.4f) + d * 10f, -4), U(b, hub), h), 0.24f);
                _fab.Box(iron, U(b, hub - 0.5), new Vector3(1.0f, 1.6f, 2.4f), Along(d));
            }
            Vec2 l0 = V(151, 37), l1 = V(166, 53.5);   // (the landing: from the pier's end round behind it)
            Vector3 la = U(l0, -0.1), lb = U(l1, -0.1), ld = (lb - la).normalized, lr = Vector3.Cross(Vector3.up, ld);
            _fab.Beam(_oldWood, la, lb, 5f, 0.2f);
            for (int k = 0; k <= 5; k++)
                foreach (float s in new[] { -2.4f, 2.4f })
                {
                    var p = Vector3.Lerp(la, lb, k / 5f) + lr * s;
                    _fab.Tube(iron, p - Vector3.up * 3.8f, p, 0.18f, 7, false);
                    _fab.Beam(white, p, p + Vector3.up * 1.1f, 0.1f);
                    if (k < 5)
                        _fab.Beam(white, p + Vector3.up * 1.05f, Vector3.Lerp(la, lb, (k + 1) / 5f) + lr * s + Vector3.up * 1.05f, 0.08f);
                }
            _leverAt = Vector3.Lerp(la, lb, 0.42f) + Vector3.up * 0.1f;
            _leverTo = la + ld * 1.5f + Vector3.up * 0.1f;
            _fab.Box(red, _leverAt + ld * 1.1f + Vector3.up * 0.5f, new Vector3(0.8f, 1f, 0.6f), Quaternion.LookRotation(ld));
            _fab.Beam(_steel, _leverAt + ld * 1.1f + Vector3.up * 1.0f, _leverAt + ld * 0.75f + Vector3.up * 1.75f, 0.07f);
            _fab.Box(Painted(Butter), Vector3.Lerp(la, lb, 0.86f) + Vector3.up * 1.5f, new Vector3(2.4f, 2.8f, 2.4f), Quaternion.LookRotation(ld));
            _fab.Lathe(_copper, Vector3.Lerp(la, lb, 0.86f) + Vector3.up * 2.9f, new[] { (2.0f, 0f), (1.2f, 0.7f), (0f, 1.8f) }, 8);
            _fab.Commit(Root, "wheel stand");
        }

        Vector3 _leverAt, _leverTo;

        /// <summary>A cabin hung by its top: a tub, a rail, two posts, a canopy; its floor 3.1 m under where it hangs.</summary>
        static PaintMesh CabinMesh(Color c)
        {
            var m = new PaintMesh();
            m.At(Matrix4x4.identity);
            Color gold = C3(0.95, 0.68, 0.22);
            m.Bar(new Vector3(0, -3.0f, 0), new Vector3(0, -2.75f, 0), 0.75f, 1.1f, c * 0.8f, 14, false);
            m.Bar(new Vector3(0, -2.75f, 0), new Vector3(0, -1.85f, 0), 1.1f, 1.28f, c, 14);
            m.Bar(new Vector3(0, -1.92f, 0), new Vector3(0, -1.76f, 0), 1.33f, gold, 14);
            m.Disc(new Vector3(0, -2.7f, 0), Vector3.up, 1.08f, C3(0.4, 0.28, 0.2), 14);
            m.Disc(new Vector3(0, -3.0f, 0), Vector3.down, 0.75f, c * 0.6f, 14);
            for (int k = 0; k < 7; k++)
            {   // (stripes down the tub)
                float a = k * Mathf.PI * 2f / 7f;
                m.Bar(new Vector3(Mathf.Cos(a) * 1.1f, -2.72f, Mathf.Sin(a) * 1.1f), new Vector3(Mathf.Cos(a) * 1.27f, -1.92f, Mathf.Sin(a) * 1.27f), 0.09f, WhiteP, 5);
            }
            foreach (float x in new[] { -1.18f, 1.18f })
                m.Bar(new Vector3(x, -1.8f, 0), new Vector3(x * 0.92f, -0.5f, 0), 0.055f, WhiteP);
            const int N = 14;
            for (int k = 0; k < N; k++)
            {
                float a = k * Mathf.PI * 2f / N, b = (k + 1) * Mathf.PI * 2f / N;
                Vector3 D(float q, float r, float y) => new Vector3(Mathf.Cos(q) * r, y, Mathf.Sin(q) * r);
                Vector3 p = D(a, 1.55f, -0.62f), q2 = D(b, 1.55f, -0.62f), t = new Vector3(0, 0.05f, 0), n = Vector3.Cross(q2 - p, t - p).normalized;
                if (n.y < 0f) n = -n;
                var col = k % 2 == 0 ? c : WhiteP;
                m.Quad(p, q2, t, t, n, col);
                m.Quad(p, q2, t, t, -n, col * 0.7f);
                m.Sheet(p, q2, D(b, 1.57f, -0.84f), D(a, 1.57f, -0.84f), col);
            }
            m.Ball(Vector3.zero, new Vector3(0.16f, 0.16f, 0.16f), gold, 8, 5);
            foreach (float z in new[] { -0.62f, 0.62f })
                m.Box(new Vector3(0, -2.38f, z), new Vector3(1.5f, 0.12f, 0.5f), C3(0.5, 0.16, 0.14), true);
            return m;
        }
    }
}
