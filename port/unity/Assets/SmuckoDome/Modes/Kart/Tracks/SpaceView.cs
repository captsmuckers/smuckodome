using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// STAR STATION (track id "space", the 2026-12-21 rework): a space station that has seen better centuries. Across the hangar, more
    /// than half way round the inside of the great ring with the planet wheeling past its windows, in along a spoke and round the
    /// reactor, down the vent corridor, out through the airlock over the hull among the stars, down through the greenhouse and
    /// home. The course, its land and its timed hazards are Core's <see cref="SpaceTrack"/>. This file: the sky, the light, the deck,
    /// where things are along the course; .Solid what stops a kart, on every peer; .Halls the hangar, the ring and the reactor;
    /// .Ways the corridors, the airlock and the chute; .Outside the hull, the station from outside and the greenhouse; .Life who lives there;
    /// .Hazards what moves. All of it is made in code.
    /// </summary>
    public sealed partial class SpaceView : KitView
    {
        SpaceTrack S => (SpaceTrack)T;

        protected override void Define()
        {
            Look["top"] = Col(0.0, 0.0, 0.02);
            Look["horizon"] = Col(0.02, 0.01, 0.05);
            Look["haze"] = Col(0.02, 0.01, 0.05);
            Look["ground"] = Col(0.0, 0.0, 0.02);
            Look["clouds"] = 0.0;
            Look["sky_energy"] = 0.5;
            Look["ambient"] = 1.0;
            Look["sun"] = 0.9;
            Look["sun_color"] = Col(1.0, 0.95, 0.86);
            Look["sun_rot"] = new List<object?> { -58.0, 28.0, 0.0 };
            Look["fog"] = Col(0.02, 0.02, 0.05);
            Look["fog_begin"] = 600.0;
            Look["fog_end"] = 4000.0;
            Look["exposure"] = 1.1;
        }

        protected override void BuildScene()
        {
            _h = S.Land.H;
            Mitres();
            MeshBuild.HeightField(Root, _h, S.Land.NX, S.Land.NZ, S.Land.Cell, S.Land.Origin);
            Collider(V3(900, 1, 900), V3(40, -12.0, -60));   // (nothing falls for ever)
            Solid();
            if (!Draws)
                return;
            Later(Surfaces);
            Later(LampPlan);
            Later(Sky);
            Later(Deck);
            Later(Hangar);
            Later(RingHall);
            Later(CoreHall);
            Later(Ways);
            Later(Outside);
            Later(Greenhouse);
            Later(Life);
            Later(HazardLooks);
            Later(CommitGlows);
        }

        /// <summary>No grandstands in a hangar.</summary>
        protected override void Stands() { }

        // ------------------------------------------------------------------ where things are

        float[] _h = Array.Empty<float>();
        Vec2[] _mit = Array.Empty<Vec2>();

        /// <summary>The land's height as the collider has it: its own two triangles a cell.</summary>
        double Lie(Vec2 p)
        {
            var l = S.Land;
            double fx = ((double)p.X - l.Origin.X) / l.Cell, fz = ((double)p.Y - l.Origin.Y) / l.Cell;
            int ix = Math.Clamp((int)Math.Floor(fx), 0, l.NX - 2), iz = Math.Clamp((int)Math.Floor(fz), 0, l.NZ - 2);
            double u = GdMath.Clamp(fx - ix, 0.0, 1.0), v = GdMath.Clamp(fz - iz, 0.0, 1.0);
            double a = _h[iz * l.NX + ix], b = _h[iz * l.NX + ix + 1], c = _h[(iz + 1) * l.NX + ix + 1], d = _h[(iz + 1) * l.NX + ix];
            return u >= v ? a + (b - a) * u + (c - b) * v : a + (c - d) * u + (d - a) * v;
        }

        Vector3 L(Vec2 p, double lift = 0.0) => U(p, Lie(p) + lift);

        /// <summary>Where on the map a place in the mesh is.</summary>
        static Vec2 Flat(Vector3 v) => new Vec2(v.x, -v.z);

        int Wrap(int i) => ((i % Wp.Count) + Wp.Count) % Wp.Count;

        /// <summary>At each waypoint, which way and how far a line one metre to the driver's right runs.</summary>
        void Mitres()
        {
            _mit = new Vec2[Wp.Count];
            for (int i = 0; i < Wp.Count; i++)
            {
                Vec2 a = Vec2.Normalize(Wp[i] - Wp[Wrap(i - 1)]), b = Vec2.Normalize(Wp[Wrap(i + 1)] - Wp[i]);
                Vec2 n0 = new Vec2(-a.Y, a.X), n1 = new Vec2(-b.Y, b.X), m = Vec2.Normalize(n0 + n1);
                _mit[i] = m / Math.Max(0.5f, Vec2.Dot(m, n0));
            }
        }

        /// <summary>A spot by the course: u = the waypoint it's past plus how far to the next (0..1), off = metres to the driver's right. Lines of one
        /// off run beside the road at just that distance and never cross.</summary>
        Vec2 By(double u, double off)
        {
            int i = (int)Math.Floor(u);
            float t = (float)(u - i), o = (float)off;
            return Vec2.Lerp(Wp[Wrap(i)] + _mit[Wrap(i)] * o, Wp[Wrap(i + 1)] + _mit[Wrap(i + 1)] * o, t);
        }

        double SegLen(int i) => Vec2.Distance(Wp[Wrap(i)], Wp[Wrap(i + 1)]);

        Vec2 Way(double u)
        {
            int i = (int)Math.Floor(u);
            return Vec2.Normalize(Wp[Wrap(i + 1)] - Wp[Wrap(i)]);
        }

        static Vec2 Right(Vec2 d) => new Vec2(-d.Y, d.X);

        double RoadY(double u) => Lie(By(u, 0.0));

        /// <summary>The first u from u0 toward u1 where the line `off` beside the road is at a spot that will do (u1 if none).</summary>
        double Meets(double off, double u0, double u1, Func<Vec2, bool> will)
        {
            int n = (int)(Math.Abs(u1 - u0) * 200) + 1;
            for (int k = 0; k <= n; k++)
            {
                double u = u0 + (u1 - u0) * k / n;
                if (will(By(u, off)))
                    return u;
            }
            return u1;
        }

        static readonly Vec2 RingC = SpaceTrack.Ring, CoreC = SpaceTrack.Core, DomeC = SpaceTrack.Dome;
        /// <summary>The ring's inner and outer walls and its ceiling; the reactor hall's wall and ceiling; how far a corridor's walls are from the
        /// middle of the road.</summary>
        const float RingIn = 39f, RingOut = 61f, RingHigh = 14f, HallR = 27.5f, HallHigh = 40f, WallOff = 8.6f;
        const float DomeR = (float)SpaceTrack.DomeR;

        /// <summary>A spot in the ring: a = degrees clockwise from its west side, r metres out.</summary>
        static Vec2 OnRing(double a, double r) => RingC - V(Math.Cos(a * Math.PI / 180.0), Math.Sin(a * Math.PI / 180.0)) * (float)r;

        static double RingAngle(Vec2 p)
        {
            var d = RingC - p;
            double a = Math.Atan2(d.Y, d.X) * 180.0 / Math.PI;
            return a < -100.0 ? a + 360.0 : a;
        }

        static float Hs(int i, int k, int seed) => RockMesh.Hash(i, k, seed);
        static float Soft(double a, double b, double x) => (float)GdMath.SmoothStep(a, b, x);

        // ------------------------------------------------------------------ surfaces and lamps

        readonly StationMesh.Lamps _lampPlan = new StationMesh.Lamps();
        Material _deck = null!, _wall = null!, _skin = null!, _stripe = null!, _glass = null!, _dark = null!;
        readonly Dictionary<string, (RockMesh Mesh, Color C)> _glows = new Dictionary<string, (RockMesh, Color)>();

        static readonly Color Cyan = new Color(0.25f, 1.5f, 2.2f), Magenta = new Color(2.2f, 0.3f, 1.4f), Amber = new Color(2.3f, 1.15f, 0.25f), Warm = new Color(2.1f, 1.75f, 1.25f),
            Cold = new Color(1.5f, 1.85f, 2.2f), Alarm = new Color(2.6f, 0.16f, 0.1f), Lime = new Color(0.7f, 2.1f, 0.4f), Violet = new Color(1.1f, 0.45f, 2.3f), Pink = new Color(2.2f, 0.65f, 1.7f);

        static Material Sheet_(string name, Texture2D tex)
        {
            var m = new Material(Mats.VertexLit()) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Smoothness", 0f);
            return m;
        }

        void Surfaces()
        {
            _deck = Sheet_("star_deck", StationMesh.Pictures.Deck());
            _wall = Sheet_("star_wall", StationMesh.Pictures.Wall());
            _skin = Sheet_("star_skin", StationMesh.Pictures.Hull());
            _stripe = Sheet_("star_stripe", StationMesh.Pictures.Stripes());
            _glass = Mats.Unlit(new Color(0.45f, 0.75f, 0.95f, 0.07f), "star_glass", true);
            _dark = Mats.Unlit(new Color(0.012f, 0.012f, 0.02f), "star_dark");
        }

        /// <summary>The mesh all glass of this colour and place goes into (one draw a section and colour).</summary>
        RockMesh Glows(string where, Color c)
        {
            string k = where + ColorUtility.ToHtmlStringRGB(c * 0.35f);
            if (!_glows.TryGetValue(k, out var g))
                _glows[k] = g = (new RockMesh(), c);
            return g.Mesh;
        }

        void CommitGlows()
        {
            var mats = new Dictionary<Color, Material>();
            foreach (var (mesh, c) in _glows.Values)
            {
                if (!mats.TryGetValue(c, out var m))
                    mats[c] = m = Mats.Unlit(new Color(c.r, c.g, c.b, 1f), "star_glow");
                mesh.Commit(Root, "lights", m, false);
            }
        }

        /// <summary>A lit bar.</summary>
        void Tube(string where, Color c, Vector3 a, Vector3 b, float r)
        {
            var m = Glows(where, c);
            var d = (b - a).normalized;
            var u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized * r;
            var w = Vector3.Cross(u, d);
            var o = new[] { u, w, -u, -w };
            for (int i = 0; i < 4; i++)
                m.Quad(a + o[i], a + o[(i + 1) % 4], b + o[(i + 1) % 4], b + o[i], o[i] + o[(i + 1) % 4]);
        }

        void Lamp(Vec2 p, double y, Color c, float reach, float power = 1f)
        {
            float top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            _lampPlan.Add(U(p, y), c / top * power, reach);
        }

        /// <summary>Every lamp there is, before any wall is made.</summary>
        void LampPlan()
        {
            // the hangar: floods along both sides, the field's blue on the west
            for (int k = 0; k < 5; k++)
            {
                double z = -18 + k * 12;
                Lamp(V(-15, z), 17, Warm, 21, 0.75f);
                Lamp(V(15, z), 17, Warm, 21, 0.85f);
                Lamp(V(-30, z), 8, Cyan, 17, 0.6f);
                Lamp(V(26, z), 6, Amber, 12, 0.6f);
            }
            // the ring: shop light on the inside, the planet's on the outside
            for (double a = -44; a < 226; a += 7.5)
            {
                int k = (int)Math.Round((a + 44) / 7.5);
                var c = new[] { Magenta, Cyan, Amber, Cyan, Warm, Lime }[k % 6];
                Lamp(OnRing(a, 40.5), 4.2, c, 9.5f, 0.85f);
                Lamp(OnRing(a, 50), 11.5, Warm, 15f, 0.62f);
                Lamp(OnRing(a, 60.5), 5.5, new Color(0.35f, 0.6f, 1f), 13f, 0.5f);
            }
            // the corridors
            void Line(double u0, double u1, double step, double high, Color c, float reach, float power, double off = 0.0)
            {
                for (int i = (int)Math.Floor(u0); i < u1; i++)
                {
                    double len = SegLen(i);
                    for (double s = step * 0.5; s < len; s += step)
                    {
                        double u = i + s / len;
                        if (u >= u0 && u <= u1)
                            Lamp(By(u, off), RoadY(u) + high, c, reach, power);
                    }
                }
            }
            Line(0.8, 2.4, 9, 8.5, Warm, 13, 0.85f);
            Line(1.0, 2.4, 9, 1.5, Amber, 7, 0.55f, -8.2);
            Line(13.0, 16.1, 7.5, 9.0, Amber, 13, 0.9f);
            Line(21.3, 23.1, 9, 7.5, Lime, 11, 0.6f);
            Line(21.3, 23.1, 9, 1.2, Alarm, 7, 0.55f, 8.2);
            Line(23.1, 24.0, 6, 8.0, Cold, 13, 0.95f);
            Line(31.6, 36.1, 9, 7.5, Amber, 12, 0.8f);
            Line(31.6, 36.1, 11, 1.5, Cyan, 8, 0.7f, -8.2);
            // the reactor
            for (int k = 0; k < 6; k++)
            {
                double a = k * Math.PI / 3.0;
                foreach (double y in new[] { 9.0, 21.0, 33.0 })
                    Lamp(CoreC + V(Math.Cos(a), Math.Sin(a)) * 9f, y, new Color(0.35f, 1f, 0.9f), 21, 0.5f);
                Lamp(CoreC + V(Math.Cos(a + 0.4), Math.Sin(a + 0.4)) * 25f, 15, Violet, 13, 0.6f);
            }
            // the greenhouse
            for (int k = 0; k < 9; k++)
                Lamp(DomeC + V(Math.Cos(k * 2.4), Math.Sin(k * 2.4)) * (6f + 2.6f * k), 13, k % 3 == 0 ? Pink : new Color(1f, 0.95f, 0.8f), 19, k % 3 == 0 ? 0.5f : 0.42f);
            // the chute
            var sc = T.Shortcuts[0].Pts;
            for (int i = 0; i < sc.Count - 1; i++)
                for (float s = 3f; s < Vec2.Distance(sc[i], sc[i + 1]); s += 8f)
                {
                    var p = Vec2.Lerp(sc[i], sc[i + 1], s / Vec2.Distance(sc[i], sc[i + 1]));
                    Lamp(p, Lie(p) + 5.5, Lime, 9, 0.7f);
                }
        }

        // ------------------------------------------------------------------ the sky

        Transform? _sky;
        /// <summary>How fast the stars wheel past (degrees a second: the station turns).</summary>
        const float Turning = 0.9f;

        /// <summary>Our own sky, close round the camera and drawn first: deep violet dust, stars, a banded giant with a ring, a small moon.</summary>
        void Sky()
        {
            _sky = new GameObject("sky").transform;
            _sky.SetParent(Root, false);
            Material Back(string name, Color c, Texture2D? tex, int q, bool add = false)
            {
                var m = new Material(Mats.Unlit(c, name, true, add)) { name = name, renderQueue = 1000 + q };
                if (tex != null)
                    m.SetTexture("_BaseMap", tex);
                m.SetFloat("_ZWrite", 0f);
                return m;
            }
            // the dust
            const int Wd = 512, Hd = 256;
            var sheet = new Pics.Sheet<Color>(Wd * Hd, px =>
            {
                Pics.Rows(Hd, y =>
                {
                    for (int x = 0; x < Wd; x++)
                    {
                        float th = Mathf.PI * (y + 0.5f) / Hd, ph = 2f * Mathf.PI * x / Wd;
                        var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        float n = Dust(d * 2.2f, 9201), n2 = Dust(d * 5f + Vector3.one * 7f, 9202), n3 = Dust(d * 11f, 9203);
                        float band = Mathf.Exp(-Mathf.Pow(Vector3.Dot(d, new Vector3(0.35f, 0.8f, 0.48f).normalized) / 0.34f, 2f));
                        float cloud = Mathf.Clamp01(band * (0.35f + 1.1f * n * n2 + 0.35f * n3 - 0.15f)), veil = Mathf.Clamp01((n - 0.45f) * 1.6f);
                        var c = new Color(0.012f, 0.012f, 0.035f) + new Color(0.34f, 0.1f, 0.42f) * (cloud * 0.8f) + new Color(0.05f, 0.26f, 0.34f) * (veil * n2 * 0.55f) + new Color(0.6f, 0.34f, 0.22f) * (cloud * cloud * n3 * 0.6f);
                        c.a = 1f;
                        px[y * Wd + x] = c;
                    }
                });
            });
            var ball = new RockMesh();
            const int Nu = 32, Nv = 16;
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    float th = Mathf.PI * j / Nv, ph = 2f * Mathf.PI * i / Nu;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    ball.Vertex(d * 60f, -d, new Vector2((float)i / Nu, (float)j / Nv), 1f);
                    if (i == Nu || j == Nv)
                        continue;
                    int q = j * (Nu + 1) + i;
                    ball.Index(q, q + 1, q + Nu + 2);
                    ball.Index(q, q + Nu + 2, q + Nu + 1);
                }
            ball.Commit(_sky, "dust", Back("star_dust", Color.white, Picture_("star_dust", Wd, Hd, sheet), 0), false);
            // the stars: small, a few of them big and coloured
            var stars = new[] { new RockMesh(), new RockMesh(), new RockMesh() };
            for (int k = 0; k < 1500; k++)
            {
                float y = Hs(k, 1, 9210) * 2f - 1f, a = Hs(k, 2, 9210) * 6.283f, r = Mathf.Sqrt(1f - y * y);
                var d = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                Vector3 u = Vector3.Cross(d, Vector3.up).normalized, w = Vector3.Cross(u, d);
                float big = 0.045f + 0.16f * Mathf.Pow(Hs(k, 3, 9210), 7f);
                stars[k % 7 == 0 ? 1 : k % 11 == 0 ? 2 : 0].Quad(d * 58f - u * big, d * 58f - w * big, d * 58f + u * big, d * 58f + w * big, -d);
            }
            stars[0].Commit(_sky, "stars", Back("star_white", new Color(1.5f, 1.55f, 1.7f), null, 1), false);
            stars[1].Commit(_sky, "stars", Back("star_blue", new Color(0.9f, 1.4f, 2.3f), null, 1), false);
            stars[2].Commit(_sky, "stars", Back("star_gold", new Color(2.2f, 1.4f, 0.7f), null, 1), false);
            // the planet, low, so it fills the ring's windows; its night side is painted on
            Globe("planet", new Vector3(-46f, 5f, 26f), 21f, Back("star_planet", Color.white, Banded(), 3), new Vector3(0.2f, 0.45f, 0.87f));
            Globe("moon", new Vector3(34f, 22f, -38f), 3.4f, Back("star_moon", Color.white, Rocky(), 3), new Vector3(0.4f, 0.5f, 0.75f));
            var ring = new RockMesh();
            var tilt = Quaternion.LookRotation(new Vector3(-46f, 5f, 26f)) * Quaternion.Euler(-14f, 0f, 24f);
            foreach (var (r0, r1) in new[] { (26f, 29.5f), (30.2f, 31f), (31.8f, 35.5f) })
                for (int i = 0; i < 96; i++)
                {
                    Vector3 P(float r, int k) => new Vector3(-46f, 5f, 26f) + tilt * new Vector3(Mathf.Cos(k * Mathf.PI / 48f), 0f, Mathf.Sin(k * Mathf.PI / 48f)) * r;
                    // (the half that passes behind the planet isn't drawn)
                    var mid = P((r0 + r1) * 0.5f, i) - new Vector3(-46f, 5f, 26f);
                    if (Vector3.Dot(mid, new Vector3(-46f, 5f, 26f)) > 0f && Vector3.ProjectOnPlane(mid, new Vector3(-46f, 5f, 26f)).magnitude < 21f)
                        continue;
                    ring.Quad(P(r0, i), P(r0, i + 1), P(r1, i + 1), P(r1, i), -mid + Vector3.up);
                }
            ring.Commit(_sky, "its ring", Back("star_ring", new Color(0.95f, 0.72f, 0.5f, 0.6f), null, 4), false);
        }

        void Globe(string name, Vector3 at, float r, Material m, Vector3 sunward)
        {
            var g = new RockMesh();
            const int Nu = 40, Nv = 24;
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    float th = Mathf.PI * j / Nv, ph = 2f * Mathf.PI * i / Nu;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    g.Vertex(d * r, d, new Vector2((float)i / Nu, (float)j / Nv), 1f);
                    if (i == Nu || j == Nv)
                        continue;
                    // (its back is never drawn: nothing there writes depth)
                    if (Vector3.Dot(d, at.normalized) > 0.25f)
                        continue;
                    int q = j * (Nu + 1) + i;
                    g.Index(q, q + 1, q + Nu + 2);
                    g.Index(q, q + Nu + 2, q + Nu + 1);
                }
            var o = g.Commit(_sky!, name, m, false);
            if (o == null)
                return;
            o.transform.localPosition = at;
            _ = sunward;
        }

        static float Dust(Vector3 p, int seed)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = Mathf.SmoothStep(0, 1, p.x - x), fy = Mathf.SmoothStep(0, 1, p.y - y), fz = Mathf.SmoothStep(0, 1, p.z - z);
            float H(int i, int j, int k) => RockMesh.Hash(x + i + (z + k) * 57, y + j, seed);
            float L4(int k) => Mathf.Lerp(Mathf.Lerp(H(0, 0, k), H(1, 0, k), fx), Mathf.Lerp(H(0, 1, k), H(1, 1, k), fx), fy);
            return Mathf.Lerp(L4(0), L4(1), fz);
        }

        /// <summary>The giant: teal and cream and rust bands, curling into each other, one great storm, night on one side.</summary>
        static Texture2D Banded()
        {
            const int Wd = 512, Hd = 256;
            var sheet = new Pics.Sheet<Color>(Wd * Hd, px =>
            {
                var bands = new[] { new Color(0.1f, 0.36f, 0.42f), new Color(0.85f, 0.74f, 0.55f), new Color(0.16f, 0.5f, 0.55f), new Color(0.8f, 0.42f, 0.22f), new Color(0.93f, 0.83f, 0.66f), new Color(0.12f, 0.42f, 0.5f), new Color(0.66f, 0.32f, 0.2f), new Color(0.2f, 0.45f, 0.5f) };
                Pics.Rows(Hd, y =>
                {
                    for (int x = 0; x < Wd; x++)
                    {
                        float th = Mathf.PI * y / Hd, ph = 2f * Mathf.PI * x / Wd;
                        var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        float curl = Dust(new Vector3(d.x * 5f, d.y * 14f, d.z * 5f), 9221) - 0.5f, fine = Dust(new Vector3(d.x * 14f, d.y * 40f, d.z * 14f), 9222) - 0.5f;
                        float v = (float)y / Hd * 11f + curl * 1.3f + fine * 0.35f;
                        // (the storm)
                        var eye = new Vector3(0.78f, -0.28f, -0.56f).normalized;
                        float s = Vector3.Distance(d, eye);
                        var up = new Color(0.9f, 0.3f, 0.16f);
                        int k = Mathf.FloorToInt(v);
                        var c = Color.Lerp(bands[((k % 8) + 8) % 8], bands[(((k + 1) % 8) + 8) % 8], Mathf.SmoothStep(0.25f, 0.75f, v - k));
                        if (s < 0.24f)
                            c = Color.Lerp(Color.Lerp(up, new Color(1f, 0.75f, 0.5f), 0.5f + 0.5f * Mathf.Sin(s * 90f + Mathf.Atan2(d.y - eye.y, d.x - eye.x) * 2f)), c, Mathf.SmoothStep(0f, 1f, (s - 0.15f) / 0.09f));
                        float sun = Vector3.Dot(d, new Vector3(0.55f, 0.35f, -0.76f)), lit = Mathf.SmoothStep(0.03f, 1.15f, Mathf.Clamp01((sun + 0.22f) / 0.8f));
                        c = c * (0.03f + 1.05f * lit) + new Color(0.02f, 0.1f, 0.14f) * (1f - lit);
                        c.a = 1f;
                        px[y * Wd + x] = c;
                    }
                });
            });
            return Picture_("star_planet", Wd, Hd, sheet);
        }

        static Texture2D Rocky()
        {
            const int Wd = 256, Hd = 128;
            var sheet = new Pics.Sheet<Color>(Wd * Hd, px =>
            {
                Pics.Rows(Hd, y =>
                {
                    for (int x = 0; x < Wd; x++)
                    {
                        float th = Mathf.PI * y / Hd, ph = 2f * Mathf.PI * x / Wd;
                        var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        float n = Dust(d * 4f, 9231) * 0.6f + Dust(d * 11f, 9232) * 0.4f, lit = Mathf.Clamp01(Vector3.Dot(d, new Vector3(-0.3f, 0.5f, 0.8f)) + 0.35f);
                        var c = Color.Lerp(new Color(0.5f, 0.42f, 0.5f), new Color(0.85f, 0.78f, 0.74f), Mathf.SmoothStep(0.35f, 0.6f, n)) * (0.05f + lit);
                        c.a = 1f;
                        px[y * Wd + x] = c;
                    }
                });
            });
            return Picture_("star_moon", Wd, Hd, sheet);
        }

        static Texture2D Picture_(string name, int w, int h, Pics.Sheet<Color> px)
            => Pics.Of(name, px, () => new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, anisoLevel = 4 });

        // ------------------------------------------------------------------ the deck

        /// <summary>Whether that far round is under the open sky (the hull), in the greenhouse.</summary>
        static bool OnHull(double u) => u > 24.0 && u < 27.35;
        bool InDome(Vec2 p) => Vec2.Distance(p, DomeC) < DomeR - 0.8f;

        /// <summary>The road all the way round: dark treaded plates between two worn orange lines, a paler shoulder out to the walls. Its light is
        /// each place's own.</summary>
        void Deck()
        {
            var bands = new[] { (-8.7f, -6.9f, 1), (-6.9f, -5.45f, 1), (-5.45f, -5.1f, 2), (-5.1f, -2.6f, 0), (-2.6f, 0f, 0), (0f, 2.6f, 0), (2.6f, 5.1f, 0), (5.1f, 5.45f, 2), (5.45f, 6.9f, 1), (6.9f, 8.7f, 1) };
            for (int i = 0; i < Wp.Count; i++)
            {
                int ns = Math.Max(1, (int)Math.Round(SegLen(i) / 1.9));
                bool hull = OnHull(i + 0.5);
                var m = new StationMesh(_lampPlan) { Ambient = hull ? new Color(0.8f, 0.82f, 0.9f) : new Color(0.34f, 0.35f, 0.42f) };
                for (int k = 0; k < ns; k++)
                {
                    double u0 = i + (double)k / ns, u1 = i + (k + 1.0) / ns;
                    bool dome = InDome(By(u0, 0));
                    foreach (var (l0, l1, kind) in bands)
                    {
                        if (dome && Math.Abs(l0 + l1) * 0.5f > 6.9f)
                            continue;   // (it's soil there)
                        var tint = kind == 2 ? new Color(1f, 0.5f, 0.1f) * (Hs(i * 40 + k, l0 > 0 ? 1 : 0, 9301) < 0.12f ? 0.55f : 1f)
                            : kind == 1 ? new Color(0.78f, 0.76f, 0.74f) : new Color(0.46f, 0.47f, 0.52f);
                        if (dome)
                            tint *= new Color(0.85f, 1f, 0.8f);
                        double s0 = SegLen(i) * k / ns, s1 = SegLen(i) * (k + 1) / ns;
                        m.Quad(L(By(u0, l0), 0.05), L(By(u0, l1), 0.05), L(By(u1, l1), 0.05), L(By(u1, l0), 0.05), Vector3.up, tint,
                            new Vector2(l0 / 4f, (float)s0 / 4f), new Vector2(l1 / 4f, (float)s0 / 4f), new Vector2(l1 / 4f, (float)s1 / 4f), new Vector2(l0 / 4f, (float)s1 / 4f));
                    }
                    // cat's eyes down the middle
                    if (k % 2 == 0)
                    {
                        var c = L(By((u0 + u1) * 0.5, 0), 0.065);
                        Vector3 f = (L(By(u1, 0)) - L(By(u0, 0))).normalized * 0.42f, r = (L(By(u0, 1)) - L(By(u0, 0))).normalized * 0.07f;
                        Glows("deck" + i / 6, hull ? Cold : dome ? Pink : new Color(0.2f, 0.95f, 1.35f)).Quad(c - f - r, c - f + r, c + f + r, c + f - r, Vector3.up);
                    }
                }
                m.Commit(Root, "deck", _deck);
            }
        }
    }
}
