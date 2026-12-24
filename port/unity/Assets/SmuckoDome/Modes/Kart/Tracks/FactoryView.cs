using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// BOOM &amp; SONS (track id "factory", GIZMO WORKS until 2026-12-21): a filthy, colossal, badly run arms plant, and the karts are on its
    /// production line. Through the dispatch bay, round under the ladles, down two belts under three presses as tall as the hall (or straight
    /// through the furnace), round the paint shop, up past the robots, round the inside of a cooling tower, over the pipe bridge, down
    /// the slag heap, through the scrap yard and home across the field where they test the goods. The course, its land and its timed hazards are
    /// Core's <see cref="FactoryTrack"/>. This file: the sky, the land, the road; .Solid what stops a kart; .Skins the surfaces; .Hall, .Line
    /// and .Yard what stands there; .Hazards what moves (<see cref="WorksMotion"/>); .People who works there. All of it is made in code, with the
    /// packs' crates, sandbags and the like where they're installed.
    /// </summary>
    public sealed partial class FactoryView : KitView
    {
        FactoryTrack F => (FactoryTrack)T;
        static Vec2 Tower => FactoryTrack.Tower;
        KartLand Ln => F.Land;

        protected override void Define()
        {
            Look["top"] = Col(0.42, 0.55, 0.7);
            Look["horizon"] = Col(0.8, 0.84, 0.86);
            Look["haze"] = Col(0.8, 0.84, 0.86);
            Look["ground"] = Col(0.3, 0.28, 0.26);
            Look["clouds"] = 0.6;
            Look["ambient"] = 1.5;
            Look["sun"] = 1.75;
            Look["sun_color"] = Col(1.0, 0.95, 0.86);
            Look["sun_rot"] = new List<object?> { -40.0, 52.0, 0.0 };
            Look["fog"] = Col(0.72, 0.77, 0.8);
            Look["fog_begin"] = 70.0;
            Look["fog_end"] = 430.0;
            Look["exposure"] = 1.05;
        }

        protected override void BuildScene()
        {
            Heights();
            MeshBuild.HeightField(Root, _h, Ln.NX, Ln.NZ, Ln.Cell, Ln.Origin);
            Collider(V3(900, 1, 900), V3(10, -12.0, -45));   // (nothing falls for ever)
            WorksSolid();
            if (!Draws)
                return;
            Later(Skins);
            Later(Sky);
            Later(Land);
            Elsewhere(Road);
            Later(HallShell);
            Later(HallThings);
            Later(LineThings);
            Later(TowerLook);
            Later(YardThings);
            Later(Signs);
            Later(HazardLooks);
            Later(People);
        }

        /// <summary>(no grandstand: nobody has ever paid to watch this)</summary>
        protected override void Stands() { }

        // ------------------------------------------------------------------ the land

        /// <summary>What the karts drive on: Core's heightmap wherever a kart belongs, the view's own shapes well past the road.</summary>
        float[] _h = Array.Empty<float>();

        void Heights()
        {
            _h = (float[])Ln.H.Clone();
            for (int iz = 0; iz < Ln.NZ; iz++)
                for (int ix = 0; ix < Ln.NX; ix++)
                {
                    var p = Ln.Origin + V(ix * Ln.Cell, iz * Ln.Cell);
                    double d = RoadDist(p), y = _h[iz * Ln.NX + ix];
                    if (InHall(p, 3.5) || ShortcutDist(p) < 9.0)
                    {   // (the hall's floor: level with the road beside it, right into the corners and a cell past its walls)
                        if (InHall(p, 3.5) && ShortcutDist(p) > 9.0)
                            _h[iz * Ln.NX + ix] = (float)GdMath.Lerp(y, p.X < 48 ? 0.0 : Ln.RoadY(p), Soft(12.0, 14.0, d));
                        continue;
                    }
                    _h[iz * Ln.NX + ix] = (float)GdMath.Lerp(y, Wild(p), Soft(12.0, 16.0, d));   // (a cell's corner away from any runoff)
                }
        }

        bool InHall(Vec2 p, double grow) => T.Rooms[0].Floor.Grow((float)grow).HasPoint(p);
        static double FromTower(Vec2 p) => Vec2.Distance(p, FactoryTrack.Tower);

        /// <summary>The slag heap's humps (middle, how high, how wide).</summary>
        static readonly (double X, double Z, double H, double R)[] Heaps = { (-64, -56, 25, 17), (-58, -84, 21, 15), (-50, -104, 13, 13), (-19, -58, 13, 11), (-25, -42, 8, 9), (-60, -40, 11, 10) };

        /// <summary>The land where no road goes.</summary>
        double Wild(Vec2 p)
        {
            double r = FromTower(p);
            if (r < FactoryTrack.TowerR + 0.5)
                return PitY - 1.0;
            double y = 0.7 * (Noise(p, 13f, 9102) - 0.45) + 0.25 * (Noise(p, 4f, 9103) - 0.5);
            // (a heap stops short of the hall's walls)
            var hall = T.Rooms[0].Floor;
            double dx = Math.Max(0.0, Math.Max(hall.Position.X - p.X, p.X - hall.End.X)), dz = Math.Max(0.0, Math.Max(hall.Position.Y - p.Y, p.Y - hall.End.Y));
            double clear = Soft(3.5, 9.0, Math.Sqrt(dx * dx + dz * dz));
            foreach (var (x, z, h, w) in Heaps)
            {
                double q = Vec2.Distance(p, V(x, z)) / w;
                y = Math.Max(y, (h * (1.0 - 0.62 * q) + 1.6 * (Noise(p, 5f, 9104) - 0.5)) * clear);
            }
            // the proving ground: shot to pieces
            if (p.X < 14 && p.Y > 30)
                foreach (var (x, z, w) in Craters)
                {
                    double q = Vec2.Distance(p, V(x, z)) / w;
                    if (q < 1.5)
                        y += q < 1.0 ? -0.34 * w * (1.0 - q * q) : 0.3 * w * Math.Sin((q - 1.0) * Math.PI * 2.0) * 0.6;
                }
            return y;
        }

        static readonly (double X, double Z, double R)[] Craters = MakeCraters();

        static (double, double, double)[] MakeCraters()
        {
            var o = new List<(double, double, double)>();
            for (int k = 0; k < 34; k++)
                o.Add((-112 + 122 * RockMesh.Hash(k, 1, 9110), 34 + 74 * RockMesh.Hash(k, 2, 9110), 2.2 + 3.6 * RockMesh.Hash(k, 3, 9110)));
            return o.ToArray();
        }

        /// <summary>The land's height as the collider has it near the road, then the wild land's own (finer than the collider's cells; past
        /// everything a kart can reach).</summary>
        double Lie(Vec2 p)
        {
            double fx = ((double)p.X - Ln.Origin.X) / Ln.Cell, fz = ((double)p.Y - Ln.Origin.Y) / Ln.Cell;
            bool on = fx > 0.0 && fz > 0.0 && fx < Ln.NX - 1 && fz < Ln.NZ - 1;
            if (!on)
                return Wild(p) * 0.7;
            int ix = (int)Math.Floor(fx), iz = (int)Math.Floor(fz);
            double u = fx - ix, v = fz - iz;
            double a = _h[iz * Ln.NX + ix], b = _h[iz * Ln.NX + ix + 1], c = _h[(iz + 1) * Ln.NX + ix + 1], d = _h[(iz + 1) * Ln.NX + ix];
            double y = u >= v ? a + (b - a) * u + (c - b) * v : a + (c - d) * u + (d - a) * v;
            if (InHall(p, 0.0))
                return y;
            double far = RoadDist(p);
            // (the tower's ledge and the bridge's bank break off sharply behind their walls)
            bool sheer = FromTower(p) < FactoryTrack.TowerR + 0.5 || p.X < 32 && p.X > -14 && p.Y < -76;
            return far < 9.9 ? y : GdMath.Lerp(y, Wild(p), sheer ? Soft(9.9, 10.9, far) : Soft(9.9, 17.0, far));
        }

        Vector3 L(Vec2 p, double lift = 0.0) => U(p, Lie(p) + lift);

        /// <summary>Smooth noise 0..1, `size` metres to a bump.</summary>
        static float Noise(Vec2 p, float size, int seed)
        {
            float x = p.X / size, y = p.Y / size;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(RockMesh.Hash(x0, y0, seed), RockMesh.Hash(x0 + 1, y0, seed), fx), Mathf.Lerp(RockMesh.Hash(x0, y0 + 1, seed), RockMesh.Hash(x0 + 1, y0 + 1, seed), fx), fy);
        }

        static float Soft(double a, double b, double x) => (float)GdMath.SmoothStep(a, b, x);

        /// <summary>How much it's slag heap at p, 0..1.</summary>
        static float Slag(Vec2 p)
        {
            double k = 0.0;
            foreach (var (x, z, _, w) in Heaps)
                k = Math.Max(k, 1.0 - Soft(w * 0.85, w * 1.75, Vec2.Distance(p, V(x, z))));
            return (float)k;
        }

        /// <summary>The ground's colour at p: cinders and mud, slag black on the heap, oil in the scrap yard, shot-up sand where they test, wet concrete
        /// in the tower.</summary>
        Color Earth(Vec2 p, double y, float steep)
        {
            float n = Noise(p, 9f, 9120), n2 = Noise(p, 24f, 9121), n3 = Noise(p, 2.7f, 9122);
            var c = Color.Lerp(new Color(0.33f, 0.3f, 0.27f), new Color(0.25f, 0.26f, 0.25f), n2);
            c = Color.Lerp(c, new Color(0.29f, 0.33f, 0.19f), 0.6f * Soft(0.6, 0.8, n) * Soft(12, 30, RoadDist(p)));   // (what's left of the grass)
            c = Color.Lerp(c, new Color(0.47f, 0.38f, 0.26f), Soft(28, 40, p.Y) * (1f - Soft(6, 16, p.X)));          // (the proving ground)
            c = Color.Lerp(c, new Color(0.29f, 0.2f, 0.14f), 0.8f * (1f - Soft(24, 40, Vec2.Distance(p, V(-52, -4)))));  // (the scrap yard: rust and oil)
            c = Color.Lerp(c, new Color(0.115f, 0.1f, 0.11f), Slag(p));
            if (FromTower(p) < FactoryTrack.TowerR + 1.5)
                c = Color.Lerp(new Color(0.4f, 0.41f, 0.39f), new Color(0.27f, 0.32f, 0.28f), n);
            c *= 0.78f + 0.42f * n3 - 0.12f * n;
            c = Color.Lerp(c, c * 0.62f, Soft(0.6, 1.4, steep));
            c = Color.Lerp(c, new Color(0.09f, 0.085f, 0.085f), 0.6f * Soft(0.66, 0.72, Noise(p, 5f, 9123)) * (1f - Soft(10, 26, RoadDist(p))));   // (old oil)
            c.a = 1f;
            return c;
        }

        /// <summary>The land in blocks: two quads to the collider's cell near the road, coarser further off; not under the hall's floor.</summary>
        void Land()
        {
            var mat = EarthMat();
            double x0 = -258, z0 = -309, x1 = 279, z1 = 249;
            const double B = 24.0;
            for (double z = z0; z < z1; z += B)
                for (double x = x0; x < x1; x += B)
                {
                    var c = V(x + B * 0.5, z + B * 0.5);
                    if (T.Rooms[0].Floor.Grow(-13f).HasPoint(c))
                        continue;
                    double d = RoadDist(c);
                    int n = d < 26 ? 16 : d < 60 ? 8 : 4;
                    double q = B / n;
                    double X = x, Z = z;
                    Sheet("land", mat, n + 1, n + 1, (i, j) => V(X + i * q, Z + j * q), Lie, Earth, 5f, (float)Math.Max(1.0, q * 0.7), (i, j) => InHall(V(X + (i + 0.5) * q, Z + (j + 0.5) * q), -1.6));
                }
        }

        /// <summary>A sheet of coloured ground: nu x nv corners of at(i, j), coloured by tint, its texture laid in metres.</summary>
        void Sheet(string name, Material mat, int nu, int nv, Func<int, int, Vec2> at, Func<Vec2, double> high, Func<Vec2, double, float, Color> tint, float tile, float eps, Func<int, int, bool>? skip = null)
        {
            Elsewhere(() =>
            {
                var v = new List<Vector3>(nu * nv);
                var n = new List<Vector3>(nu * nv);
                var c = new List<Color>(nu * nv);
                var uv = new List<Vector2>(nu * nv);
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        var p = at(i, j);
                        double y = high(p);
                        double gx = (high(p + V(eps, 0)) - high(p - V(eps, 0))) / (2.0 * eps), gz = (high(p + V(0, eps)) - high(p - V(0, eps))) / (2.0 * eps);
                        v.Add(U(p, y));
                        n.Add((U(V(-gx, -gz), 1.0) - U(Vec2.Zero)).normalized);
                        c.Add(tint(p, y, (float)Math.Sqrt(gx * gx + gz * gz)));
                        uv.Add(new Vector2(p.X, p.Y) / tile);
                    }
                var t = new List<int>();
                for (int j = 0; j < nv - 1; j++)
                    for (int i = 0; i < nu - 1; i++)
                    {
                        if (skip != null && skip(i, j))
                            continue;
                        int a = j * nu + i, b = a + 1, d = a + nu, e = d + 1;
                        t.Add(a); t.Add(b); t.Add(e);
                        t.Add(a); t.Add(e); t.Add(d);
                    }
                if (t.Count == 0)
                    return;
                Away.Post(() =>
                {
                    var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    m.SetVertices(v);
                    m.SetNormals(n);
                    m.SetColors(c);
                    m.SetUVs(0, uv);
                    m.SetTriangles(t, 0);
                    m.RecalculateBounds();
                    RockMesh.Put(Root, name, m, mat, false);
                });
            });
        }

        // ------------------------------------------------------------------ the sky

        Material? _sky, _skyWas;

        /// <summary>A cold bright morning: pale at the edges, blue overhead, torn cloud and the brown smear of the works' own smoke (PictureSky.shader).</summary>
        void Sky()
        {
            const int W0 = 1024, H0 = 512;
            var sheet = new Pics.Sheet<Color>(W0 * H0, px =>
            {
                Pics.Rows(H0, y =>
                {
                    for (int x = 0; x < W0; x++)
                    {
                        float up = y / (float)(H0 - 1) * 2f - 1f, u = x / (float)W0;
                        var c = Color.Lerp(new Color(0.75f, 0.8f, 0.82f), new Color(0.32f, 0.54f, 0.82f), Mathf.Pow(Mathf.Clamp01(up / 0.5f), 0.7f));
                        c = Color.Lerp(c, new Color(0.14f, 0.32f, 0.64f), Mathf.Clamp01((up - 0.4f) / 0.6f));
                        float a = u * Mathf.PI * 2f, r = 1f / (Mathf.Max(0.05f, up) + 0.12f);
                        var q = V(Math.Cos(a) * r * 2.2, Math.Sin(a) * r * 2.2);
                        float cl = 0.55f * Noise(q, 1.3f, 9130) + 0.3f * Noise(q, 0.55f, 9131) + 0.15f * Noise(q, 0.24f, 9132);
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.46f, 0.66f, cl)) * Mathf.Clamp01(up * 9f) * 0.85f;
                        c = Color.Lerp(c, Color.Lerp(new Color(0.66f, 0.71f, 0.77f), new Color(1f, 0.98f, 0.94f), Mathf.InverseLerp(0.5f, 0.72f, cl)), k);
                        float smog = Mathf.Exp(-Mathf.Pow((up - 0.1f - 0.05f * Noise(V(u * 12, 0), 1f, 9133)) / 0.07f, 2f)) * Mathf.Clamp01(Noise(V(u * 7, up * 20), 1f, 9134) * 1.6f - 0.4f);
                        c = Color.Lerp(c, new Color(0.62f, 0.55f, 0.48f), 0.5f * smog);
                        px[y * W0 + x] = c;
                    }
                });
            });
            var src = Resources.Load<Material>(Mats.Dir + "PictureSky");
            if (src == null)
                return;   // (the look's own gradient, then)
            var tex = Pic("works_sky", W0, H0, sheet, false);
            tex.wrapModeV = TextureWrapMode.Clamp;
            _sky = new Material(src) { name = "works_sky" };
            _sky.SetTexture("_BaseMap", tex);
        }

        // ------------------------------------------------------------------ the road

        /// <summary>Is the road under a roof, s metres round?</summary>
        bool Inside(double s) => InHall(T.AtLap(s), 0.0);

        void Road()
        {
            int n = Wp.Count;
            var edge = new Dictionary<(int, bool), RockMesh>();
            for (int i = 0; i < n; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % n];
                var d = Vec2.Normalize(b - a);
                var r = new Vec2(-d.Y, d.X);
                float len = Vec2.Distance(a, b), hw = (float)W * 0.5f;
                int parts = Math.Max(1, (int)Math.Round(len / 9f));
                for (int part = 0; part < parts; part++)
                {
                    float s0 = len * part / parts, s1 = len * (part + 1) / parts;
                    var tar = new RockMesh();
                    var plate = new RockMesh();
                    int ns = Math.Max(1, (int)Math.Ceiling(s1 - s0));
                    for (int k = 0; k < ns; k++)
                    {
                        float u0 = Mathf.Lerp(s0, s1, (float)k / ns), u1 = Mathf.Lerp(s0, s1, (float)(k + 1) / ns);
                        var mid = a + d * ((u0 + u1) * 0.5f);
                        bool roof = InHall(mid, 0.0) || FromTower(mid) < FactoryTrack.TowerR + 0.5;
                        var m = roof ? plate : tar;
                        for (int q = -4; q < 4; q++)
                            m.Quad(L(a + d * u0 + r * (hw * q / 4f), 0.055), L(a + d * u0 + r * (hw * (q + 1) / 4f), 0.055), L(a + d * u1 + r * (hw * (q + 1) / 4f), 0.055), L(a + d * u1 + r * (hw * q / 4f), 0.055), Vector3.up, 6f);
                    }
                    if (part == 0)
                    {
                        bool roof = InHall(a, 0.0) || FromTower(a) < FactoryTrack.TowerR + 0.5;
                        Disc(roof ? plate : tar, a, hw, 0.052);
                    }
                    tar.Commit(Root, "road", _tar, false);
                    plate.Commit(Root, "road", _plate, false);
                }
            }
            // its edges: a yellow line, the same all the way, laid along the mitred corners
            foreach (double side in new[] { -1.0, 1.0 })
                for (int i = 0; i < n; i++)
                {
                    Vec2 Corner(int k, double lat)
                    {
                        Vec2 p = Wp[(k - 1 + n) % n], q = Wp[k % n], z = Wp[(k + 1) % n];
                        Vec2 d0 = Vec2.Normalize(q - p), d1 = Vec2.Normalize(z - q), n0 = new Vec2(-d0.Y, d0.X), n1 = new Vec2(-d1.Y, d1.X), m = Vec2.Normalize(n0 + n1);
                        return q + m * (float)(lat / Math.Max(0.5, Vec2.Dot(m, n0)));
                    }
                    Vec2 i0 = Corner(i, side * (W * 0.5 - 0.42)), i1 = Corner(i + 1, side * (W * 0.5 - 0.42)), o0 = Corner(i, side * (W * 0.5 + 0.06)), o1 = Corner(i + 1, side * (W * 0.5 + 0.06));
                    float len = Vec2.Distance(i0, i1);
                    int ns = Math.Max(1, (int)Math.Ceiling(len / 1.2f));
                    RockMesh? m = null;
                    for (int k = 0; k < ns; k++)
                    {
                        if (k % 8 == 0)
                        {
                            // LARGE: yellow and black stripes along the road, thirty a second
                            m?.Commit(Root, "road edge", (Calm.On ? _edgeLine : _stripe), false);
                            m = new RockMesh();
                        }
                        float t0 = (float)k / ns, t1 = (float)(k + 1) / ns;
                        Vec2 p0 = Vec2.Lerp(i0, i1, t0), p1 = Vec2.Lerp(i0, i1, t1), q0 = Vec2.Lerp(o0, o1, t0), q1 = Vec2.Lerp(o0, o1, t1);
                        if (ShortcutDist((p0 + q1) * 0.5f) < 3.0 && (i == FactoryTrack.FurnaceIn || i == FactoryTrack.FurnaceIn - 1 || i == FactoryTrack.FurnaceOut - 1 || i == FactoryTrack.FurnaceOut))
                            continue;   // (the way into the furnace)
                        float u0 = len * t0, u1 = len * t1;
                        int x = m!.Vertex(L(p0, 0.075), Vector3.up, new Vector2(u0 / 1.6f, 0f), 1f), y = m.Vertex(L(p1, 0.075), Vector3.up, new Vector2(u1 / 1.6f, 0f), 1f),
                            z = m.Vertex(L(q1, 0.075), Vector3.up, new Vector2(u1 / 1.6f, 1f), 1f), w = m.Vertex(L(q0, 0.075), Vector3.up, new Vector2(u0 / 1.6f, 1f), 1f);
                        if (side > 0) { m.Index(x, y, z); m.Index(x, z, w); }
                        else { m.Index(x, z, y); m.Index(x, w, z); }
                    }
                    m?.Commit(Root, "road edge", (Calm.On ? _edgeLine : _stripe), false);
                }
            // white dashes down the middle, out of doors
            var dash = new RockMesh();
            for (double s = 3.0; s < T.LapLen - 2.0; s += 5.0)
            {
                if (Inside(s) || Inside(s + 2.0) || FromTower(T.AtLap(s)) < FactoryTrack.TowerR + 3)
                    continue;
                Vec2 p = T.AtLap(s), q = T.AtLap(s + 1.9), d = Vec2.Normalize(q - p), r = new Vec2(-d.Y, d.X) * 0.1f;
                dash.Quad(L(p - r, 0.075), L(p + r, 0.075), L(q + r, 0.075), L(q - r, 0.075), Vector3.up, 2f);
            }
            dash.Commit(Root, "dashes", (Calm.On ? _dash : _white), false);
            // the way through the furnace
            var sc = T.Shortcuts[0];
            var pts = new List<Vec2> { Wp[FactoryTrack.FurnaceIn] };
            pts.AddRange(sc.Pts);
            pts.Add(Wp[FactoryTrack.FurnaceOut]);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vec2 a = pts[i], b = pts[i + 1], d = Vec2.Normalize(b - a), r = new Vec2(-d.Y, d.X) * (float)(sc.W * 0.5);
                float len = Vec2.Distance(a, b);
                var m = new RockMesh();
                var e = new RockMesh();
                int ns = Math.Max(1, (int)Math.Ceiling(len));
                for (int k = 0; k < ns; k++)
                {
                    Vec2 p = a + d * (len * k / ns), q = a + d * (len * (k + 1) / ns);
                    if (RoadDist((p + q) * 0.5f) < W * 0.5 - 0.1)
                        continue;
                    m.Quad(L(p - r, 0.045), L(p + r, 0.045), L(q + r, 0.045), L(q - r, 0.045), Vector3.up, 6f);
                    if (i > 0 && i < pts.Count - 2 && RoadDist((p + q) * 0.5f) > W * 0.5 + 2.4)
                        foreach (float side in new[] { -1f, 1f })
                            e.Quad(L(p + r * side, 0.07), L(q + r * side, 0.07), L(q + r * side * 0.93f, 0.07), L(p + r * side * 0.93f, 0.07), Vector3.up, 2f);
                }
                if (i > 0 && i < pts.Count - 1)
                    Disc(m, a, (float)sc.W * 0.5f, 0.043);
                m.Commit(Root, "furnace way", _plate, false);
                e.Commit(Root, "furnace way edge", _hotLine, false);
            }
        }

        void Disc(RockMesh m, Vec2 c, float r, double lift, int rings = 3)
        {
            const int N = 24;
            Vector3 At(int i, int k) => L(c + V(Math.Cos(i * Math.PI * 2 / N), Math.Sin(i * Math.PI * 2 / N)) * (r * k / rings), lift);
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < N; i++)
                    m.Quad(At(i, k), At(i + 1, k), At(i + 1, k + 1), At(i, k + 1), Vector3.up, 6f);
        }

        /// <summary>Metres round the lap at t (0..1) of segment i.</summary>
        double Lap(int i, double t) => GdMath.Lerp(T.Cum[i], T.Cum[i + 1], t);

        /// <summary>Which way the road goes, s metres round the lap.</summary>
        Vec2 Going(double s) => Vec2.Normalize(T.AtLap((s + 0.6) % T.LapLen) - T.AtLap((s - 0.6 + T.LapLen) % T.LapLen));
    }
}
