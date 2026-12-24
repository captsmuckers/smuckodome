using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// STAMPEDE VALLEY (track id "park", the 2026-12-21 rework of Pinecone Park): a national park in autumn, its busiest week, its
    /// wildlife fed up. In at the gate, past the campground, round the switchback, through a hollow redwood to the lookout,
    /// down through the bear's cave and the big downhill, round the lake (or over it), over the covered bridge and up home. The
    /// course, its land and its timed hazards are Core's <see cref="ParkTrack"/>. This file: the sky, the land, the road; .Solid
    /// what stops a kart; .Woods the trees and the far country; .Shells the redwood, the cave, the bridge; .Places the rest that
    /// stands; .Beasts the animals and people (stand-ins by slot); .Hazards what moves. All of it is made in code.
    /// </summary>
    public sealed partial class ParkView : KitView
    {
        ParkTrack P => (ParkTrack)T;

        protected override void Define()
        {
            Look["top"] = Col(0.16, 0.42, 0.82);
            Look["horizon"] = Col(0.74, 0.85, 0.96);
            Look["haze"] = Col(0.78, 0.86, 0.95);
            Look["ground"] = Col(0.5, 0.36, 0.2);
            Look["clouds"] = 0.3;
            Look["ambient"] = 1.5;
            Look["sun"] = 1.9;
            Look["sun_color"] = Col(1.0, 0.88, 0.7);
            Look["sun_rot"] = new List<object?> { -36.0, 38.0, 0.0 };
            Look["fog"] = Col(0.7, 0.78, 0.9);
            Look["fog_begin"] = 110.0;
            Look["fog_end"] = 1000.0;
            Look["exposure"] = 1.05;
        }

        protected override void BuildScene()
        {
            Cliff();
            MeshBuild.HeightField(Root, _h, ParkTrack.NX, ParkTrack.NZ, ParkTrack.Cell, ParkTrack.Origin);
            Collider(V3(900, 1, 900), V3(0, -12.0, -40));   // (nothing falls for ever)
            Shells();
            RampSolid();
            PlacesSolid();
            Woods();   // (its trunks are solid: on every peer)
            if (!Draws)
                return;
            Later(Sky);
            Later(Land);
            Later(Country);
            Later(Clouds);
            Later(Road);
            Later(Trail);
            Later(Water_);
            Later(ShellLooks);
            Later(Places);
            Elsewhere(Undergrowth);
            AfterAll(Beasts);
            Later(HazardLooks);
            Later(LeafFall);
        }

        // ------------------------------------------------------------------ the land

        static int Idx(int ix, int iz) => iz * ParkTrack.NX + ix;

        /// <summary>Core's heightmap, but for the cliff under the lookout.</summary>
        float[] _h = Array.Empty<float>();

        /// <summary>The land falls away past the lookout's rail (well off the road, so Core's ground is untouched wherever a kart
        /// belongs; one that jumps the rail falls below FallY and is put back).</summary>
        void Cliff()
        {
            _h = (float[])P.H.Clone();
            for (int iz = 0; iz < ParkTrack.NZ; iz++)
                for (int ix = 0; ix < ParkTrack.NX; ix++)
                {
                    var p = ParkTrack.Origin + V(ix * ParkTrack.Cell, iz * ParkTrack.Cell);
                    double edge = -149.0 - 5.0 * Noise(p, 11f, 9005), k = Soft(edge, edge - 7.0, p.Y) * Soft(-78, -52, p.X) * (1.0 - Soft(26, 44, p.X)) * Soft(12, 17, RoadDist(p));
                    _h[Idx(ix, iz)] -= (float)(k * (34.0 + 0.25 * Math.Max(0.0, -160.0 - p.Y)));
                }
        }

        /// <summary>A sky of our own, drawn first and close round the camera (inside the fog's start): deep blue overhead, pale at the
        /// mountains.</summary>
        void Sky()
        {
            var sheet = new Pics.Sheet<Color>(256, px =>
            {
                for (int k = 0; k < 256; k++)
                {
                    float up = k / 255f * 2f - 1f;
                    var c = Color.Lerp(new Color(0.8f, 0.87f, 0.95f), new Color(0.36f, 0.67f, 1.07f), Mathf.Pow(Mathf.Clamp01(up / 0.5f), 0.9f));
                    px[k] = Color.Lerp(c, new Color(0.17f, 0.42f, 0.93f), Mathf.Clamp01((up - 0.35f) / 0.6f));
                }
            });
            var m = new Material(Mats.Unlit(Color.white)) { name = "park_sky", renderQueue = 1000 };
            m.SetTexture("_BaseMap", Picture_("park_sky", 1, 256, sheet, true));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const int Nu = 24, Nv = 24;
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    float a = Mathf.PI * j / Nv, b = Mathf.PI * 2f * i / Nu;
                    var p = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    v.Add(p * 60f);
                    uv.Add(new Vector2(0.5f, 0.5f + 0.5f * p.y));
                    if (i == Nu || j == Nv)
                        continue;
                    int q = j * (Nu + 1) + i;
                    t.AddRange(new[] { q, q + 1, q + Nu + 2, q, q + Nu + 2, q + Nu + 1 });
                }
            var mesh = new Mesh { name = "park sky" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            SmuckoDome.Game.World.MeshCheck.Heal(mesh);
            _sky = RockMesh.Put(Root, "sky", mesh, m, false)?.transform;
        }

        Transform? _sky;

        /// <summary>The land's height as the collider has it: its own two triangles a cell (Core's is bilinear: a hair off).</summary>
        double Lie(Vec2 p)
        {
            double fx = ((double)p.X - ParkTrack.Origin.X) / ParkTrack.Cell, fz = ((double)p.Y - ParkTrack.Origin.Y) / ParkTrack.Cell;
            int ix = Math.Clamp((int)Math.Floor(fx), 0, ParkTrack.NX - 2), iz = Math.Clamp((int)Math.Floor(fz), 0, ParkTrack.NZ - 2);
            double u = GdMath.Clamp(fx - ix, 0.0, 1.0), v = GdMath.Clamp(fz - iz, 0.0, 1.0);
            double a = _h[Idx(ix, iz)], b = _h[Idx(ix + 1, iz)], c = _h[Idx(ix + 1, iz + 1)], d = _h[Idx(ix, iz + 1)];
            return u >= v ? a + (b - a) * u + (c - b) * v : a + (c - d) * u + (d - a) * v;
        }

        Vector3 L(Vec2 p, double lift = 0.0) => U(p, Lie(p) + lift);

        /// <summary>Smooth noise 0..1, `size` metres to a bump.</summary>
        internal static float Noise(Vec2 p, float size, int seed)
        {
            float x = p.X / size, y = p.Y / size;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(RockMesh.Hash(x0, y0, seed), RockMesh.Hash(x0 + 1, y0, seed), fx), Mathf.Lerp(RockMesh.Hash(x0, y0 + 1, seed), RockMesh.Hash(x0 + 1, y0 + 1, seed), fx), fy);
        }

        internal static float Soft(double a, double b, double x) => (float)GdMath.SmoothStep(a, b, x);

        double RiverDist(Vec2 p)
        {
            double d = 1e9;
            for (int k = 0; k < ParkTrack.River.Length - 1; k++)
                d = Math.Min(d, Seg(p, ParkTrack.River[k], ParkTrack.River[k + 1]).D);
            return d;
        }

        /// <summary>1 where trees would stand in the lookout's view.</summary>
        static float View(Vec2 p) => Soft(-134, -142, p.Y) * Soft(-46, -30, p.X) * (1f - Soft(40, 56, p.X));

        /// <summary>Down at the foot of the lookout's cliff?</summary>
        bool Below(Vec2 p) => Inside(p, 0.0) && Lie(p) < P.GroundH(p) - 22.0;

        /// <summary>How thick the wood is at p, 0..1: open round the lake and the downhill, and where the lookout looks out.</summary>
        float Thick(Vec2 p)
        {
            float w = 0.42f + 0.75f * (Noise(p, 34f, 9001) - 0.3f);
            w *= 1f - 0.93f * (1f - Soft(30, 52, Vec2.Distance(p, V(86, 6))));                                   // the meadow
            w *= 1f - 0.8f * (1f - Soft(9, 24, Seg(p, V(84, -84), V(92, -40)).D));                               // the big downhill, wide open
            if (!Below(p))
                w *= 1f - View(p);
            else
                w = Mathf.Max(w, 0.55f);
            w = Mathf.Max(w, 0.85f * (1f - Soft(26, 52, Vec2.Distance(p, V(-34, -104)))) * (1f - View(p)));       // the redwoods
            return Mathf.Clamp01(w);
        }

        /// <summary>The ground's colour at p: gold grass, leaf litter under the trees, bare earth by the road, mud by the water, rock
        /// where it's steep.</summary>
        Color Earth(Vec2 p, double y, float steep)
        {
            float n = Noise(p, 9f, 9002), n2 = Noise(p, 23f, 9003), n3 = Noise(p, 3.1f, 9004);
            var grass = Color.Lerp(new Color(0.72f, 0.55f, 0.23f), new Color(0.5f, 0.5f, 0.2f), Mathf.Clamp01(n2 * 1.7f - 0.45f));
            var litter = Color.Lerp(new Color(0.62f, 0.29f, 0.1f), new Color(0.72f, 0.44f, 0.14f), n);
            var c = Color.Lerp(grass, litter, Soft(0.3, 0.62, Thick(p) + 0.35 * (n - 0.5)));
            c *= 0.8f + 0.3f * n3 - 0.16f * Thick(p);
            double road = RoadDist(p) - W * 0.5;
            c = Color.Lerp(new Color(0.55f, 0.38f, 0.23f), c, Soft(0.2, 2.6, road + 1.6 * (n3 - 0.5)));
            c = Color.Lerp(c, new Color(0.68f, 0.52f, 0.4f) * (0.8f + 0.4f * n3), Soft(0.42, 0.75, steep));
            double wet = Math.Min(p.DistanceTo(ParkTrack.Pond) - ParkTrack.PondR - 2.5, RiverDist(p) - 5.0);
            c = Color.Lerp(new Color(0.46f, 0.33f, 0.2f), c, Soft(-0.5, 3.5, wet + 2.0 * (n3 - 0.5)));
            if (y < -0.3)
                c = Color.Lerp(c, new Color(0.2f, 0.2f, 0.14f), Soft(-0.3, -1.2, y));
            c.a = 1f;
            return c;
        }

        Material _earth = null!;

        /// <summary>Colour per corner times a texture of dabs and fallen leaves (vertex-lit: takes shadows, casts none).</summary>
        static Material EarthMat()
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int cx = x / 16, cy = y / 16;
                        float best = 1e9f, tone = 0f;
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                            {
                                int gx = (cx + i + 32) % 32, gy = (cy + j + 32) % 32;
                                float dx = (cx + i + RockMesh.Hash(gx, gy, 9011)) * 16f - x, dy = (cy + j + RockMesh.Hash(gx, gy, 9012)) * 16f - y, d = dx * dx + dy * dy;
                                if (d < best) { best = d; tone = RockMesh.Hash(gx, gy, 9013); }
                            }
                        float g = 0.8f + 0.2f * tone;
                        px[y * N + x] = new Color(g, g, g, 1f);
                    }
                });
                // leaves, each a pointed oval of its own colour
                var leaf = new[] { new Color(1.1f, 0.72f, 0.4f), new Color(1.15f, 1f, 0.55f), new Color(0.95f, 0.5f, 0.32f), new Color(0.72f, 0.6f, 0.5f) };
                for (int k = 0; k < 420; k++)
                {
                    float a = RockMesh.Hash(k, 1, 9014) * 6.28f, l = 6f + 5f * RockMesh.Hash(k, 2, 9014), ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    int ox = (int)(RockMesh.Hash(k, 3, 9014) * N), oy = (int)(RockMesh.Hash(k, 4, 9014) * N);
                    for (int j = -11; j <= 11; j++)
                        for (int i = -11; i <= 11; i++)
                        {
                            float u = (i * ca + j * sa) / l, v = (-i * sa + j * ca) / (l * 0.45f);
                            if (Mathf.Abs(u) + v * v > 1f)
                                continue;
                            px[((oy + j + N) % N) * N + (ox + i + N) % N] = leaf[k % 4] * (Mathf.Abs(v) < 0.14f ? 0.8f : 1f);
                        }
                }
                for (int i = 0; i < px.Length; i++)
                    px[i] = new Color(Mathf.Min(1f, px[i].r), Mathf.Min(1f, px[i].g), Mathf.Min(1f, px[i].b), 1f);
            });
            var m = new Material(Mats.VertexLit()) { name = "park_earth" };
            m.SetTexture("_BaseMap", Picture_("park_earth", N, N, sheet));
            m.SetFloat("_Smoothness", 0f);
            return m;
        }

        internal static Texture2D Picture_(string name, int w, int h, Pics.Sheet<Color> px, bool clamp = false)
            => Pics.Of(name, w, h, px, clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, 6);

        internal static Material Plain(string name, Color c, float smooth = 0.08f, float metal = 0f)
        {
            var m = Mats.Lit(c, name);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        /// <summary>A sheet of coloured ground: nu x nv corners of at(i, j), coloured by tint, its texture laid in metres.</summary>
        void Ground(string name, int nu, int nv, Func<int, int, Vec2> at, Func<Vec2, double> high, Func<Vec2, double, float, Color> tint, float tile, float eps, Func<int, int, bool>? skip = null)
        {
            var mat = _earth;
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
                        int a = j * nu + i, b = a + 1, d = a + nu, e = d + 1;   // (the collider's own diagonal)
                        t.Add(a); t.Add(b); t.Add(e);
                        t.Add(a); t.Add(e); t.Add(d);
                    }
                if (t.Count == 0)
                    return;
                Away.Post(() =>
                {
                    var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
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

        /// <summary>The heightmap, two quads to its cell each way, in blocks.</summary>
        void Land()
        {
            _earth = EarthMat();
            const int B = 17;   // (cells to a block)
            for (int z = 0; z < ParkTrack.NZ - 1; z += B)
                for (int x = 0; x < ParkTrack.NX - 1; x += B)
                {
                    int nx = Math.Min(B, ParkTrack.NX - 1 - x) * 2 + 1, nz = Math.Min(B, ParkTrack.NZ - 1 - z) * 2 + 1, x0 = x, z0 = z;
                    Ground("land", nx, nz, (i, j) => ParkTrack.Origin + V((x0 + i * 0.5) * ParkTrack.Cell, (z0 + j * 0.5) * ParkTrack.Cell), Lie, Earth, 5f, 2.2f);
                }
        }

        // ------------------------------------------------------------------ the road

        Material _tar = null!, _line = null!, _dirt = null!;

        void Road()
        {
            _tar = Plain("park_tar", Color.white, 0.14f);
            _tar.SetTexture("_BaseMap", Tar());
            _line = Plain("park_line", new Color(0.93f, 0.68f, 0.16f));
            _dirt = Plain("park_dirt", Color.white, 0.02f);
            _dirt.SetTexture("_BaseMap", DirtPic());
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % n];
                var d = Vec2.Normalize(b - a);
                var r = new Vec2(-d.Y, d.X);
                float len = Vec2.Distance(a, b), hw = (float)W * 0.5f;
                var road = new RockMesh();
                var line = new RockMesh();
                int ns = Math.Max(1, (int)Math.Ceiling(len));
                // (its edge is broken a little: earth and leaves over it)
                float Edge(float s, float side) => hw + 0.12f - 0.34f * Noise(a + d * s + r * (side * hw), 1.3f, 9020);
                for (int k = 0; k < ns; k++)
                {
                    float s0 = len * k / ns, s1 = len * (k + 1) / ns;
                    for (int q = 0; q < 8; q++)
                    {
                        float l0 = q == 0 ? -Edge(s0, -1f) : -hw + q * hw * 0.25f, l1 = q == 7 ? Edge(s0, 1f) : -hw + (q + 1) * hw * 0.25f;
                        float m0 = q == 0 ? -Edge(s1, -1f) : l0, m1 = q == 7 ? Edge(s1, 1f) : l1;
                        road.Quad(L(a + d * s0 + r * l0, 0.06), L(a + d * s0 + r * l1, 0.06), L(a + d * s1 + r * m1, 0.06), L(a + d * s1 + r * m0, 0.06), Vector3.up, 7f);
                    }
                    if (RockMesh.Hash(k, i, 9021) > 0.1f && s1 < len - 0.4f && s0 > 0.4f)
                        foreach (float o in new[] { -0.17f, 0.17f })
                            line.Quad(L(a + d * s0 + r * (o - 0.06f), 0.074), L(a + d * s0 + r * (o + 0.06f), 0.074), L(a + d * s1 + r * (o + 0.06f), 0.074), L(a + d * s1 + r * (o - 0.06f), 0.074), Vector3.up, 3f);
                }
                Fan(road, a, hw, 0.057);
                road.Commit(Root, "road", _tar, false);
                line.Commit(Root, "road line", _line, false);
            }
            // leaves blown onto the road from both sides
            var drift = new RockMesh();
            for (double s = 0.0; s < T.LapLen; s += 1.15)
                foreach (float side in new[] { -1f, 1f })
                {
                    int id = (int)(s * 10) + (side > 0 ? 7 : 0);
                    var p = T.AtLap(s);
                    var d = Going(s);
                    if (Under(s) != null || RockMesh.Hash(id, 1, 9022) > 0.25f + 0.6f * Thick(p))
                        continue;
                    float lat = side * (float)(W * 0.5 - 1.5 * Math.Pow(RockMesh.Hash(id, 2, 9022), 2.2) + 0.2);
                    LeafSpot(drift, p + new Vec2(-d.Y, d.X) * lat, 0.12f + 0.12f * RockMesh.Hash(id, 3, 9022), id, 0.082);
                }
            drift.Commit(Root, "leaves on the road", Plain("park_leaf", new Color(0.9f, 0.45f, 0.1f)), false);
        }

        /// <summary>A few leaves lying together.</summary>
        void LeafSpot(RockMesh m, Vec2 p, float size, int seed, double lift)
        {
            for (int k = 0; k < 4; k++)
            {
                float a = RockMesh.Hash(seed, k, 9023) * 6.28f;
                var q = p + V(RockMesh.Hash(seed, k + 9, 9023) - 0.5, RockMesh.Hash(seed, k + 18, 9023) - 0.5) * 1.3f;
                Vec2 f = V(Math.Cos(a), Math.Sin(a)) * size, g = new Vec2(-f.Y, f.X) * 0.45f;
                m.Quad(L(q - f, lift), L(q + g, lift), L(q + f, lift), L(q - g, lift), Vector3.up, 1f);
            }
        }

        void Fan(RockMesh m, Vec2 c, float r, double lift, int rings = 4)
        {
            const int N = 24;
            Vector3 At(int i, int k) => L(c + V(Math.Cos(i * Math.PI * 2 / N), Math.Sin(i * Math.PI * 2 / N)) * (r * k / rings), lift);
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < N; i++)
                    m.Quad(At(i, k), At(i + 1, k), At(i + 1, k + 1), At(i, k + 1), Vector3.up, 7f);
        }

        /// <summary>Old tar: warm grey, stones in it, cracks filled with darker tar, pale wheel tracks.</summary>
        static Texture2D Tar()
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float g = 0.27f + 0.05f * RockMesh.Hash(x / 2, y / 2, 9030) + 0.03f * RockMesh.Hash(x, y, 9031) + 0.03f * Mathf.Sin(x * Mathf.PI * 4f / N + 1f) * Mathf.Sin(y * Mathf.PI * 2f / N);
                        px[y * N + x] = new Color(g * 1.06f, g, g * 0.95f, 1f);
                    }
                });
                for (int k = 0; k < 9; k++)
                {   // (a wandering crack)
                    float x = RockMesh.Hash(k, 1, 9032) * N, y = RockMesh.Hash(k, 2, 9032) * N, a = RockMesh.Hash(k, 3, 9032) * 6.28f;
                    for (int s = 0; s < 150; s++)
                    {
                        a += (RockMesh.Hash(k, s / 5, 9033) - 0.5f) * 0.35f;
                        x += Mathf.Cos(a);
                        y += Mathf.Sin(a);
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                                px[(((int)y + j) % N + N) % N * N + (((int)x + i) % N + N) % N] = new Color(0.15f, 0.14f, 0.14f, 1f);
                    }
                }
            });
            return Picture_("park_tar", N, N, sheet);
        }

        static Texture2D DirtPic()
        {
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float g = 0.82f + 0.14f * RockMesh.Hash(x / 6, y / 6, 9040) + 0.1f * RockMesh.Hash(x / 2, y / 2, 9041);
                        bool stone = RockMesh.Hash(x / 9, y / 9, 9042) < 0.1f && (x % 9 - 4) * (x % 9 - 4) + (y % 9 - 4) * (y % 9 - 4) < 11;
                        px[y * N + x] = stone ? new Color(0.62f, 0.55f, 0.47f, 1f) : new Color(0.6f * g, 0.4f * g, 0.24f * g, 1f);
                    }
                });
            });
            return Picture_("park_dirt", N, N, sheet);
        }

        /// <summary>The hikers' trail: packed earth between split logs, hoof prints all over it.</summary>
        void Trail()
        {
            var sc = T.Shortcuts[0];
            var dirt = new RockMesh();
            var wood = new WildMesh();
            var print = new RockMesh();
            var pts = sc.Pts;
            float hw = (float)sc.W * 0.5f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vec2 a = pts[i], b = pts[i + 1], d = Vec2.Normalize(b - a), r = new Vec2(-d.Y, d.X);
                float len = Vec2.Distance(a, b);
                int n = Math.Max(1, (int)len);
                for (int k = 0; k < n; k++)
                {
                    float s0 = len * k / n, s1 = len * (k + 1) / n;
                    for (int q = -2; q < 2; q++)
                    {
                        Vector3 C(float s, int e) => L(a + d * s + r * (e * hw * 0.5f + (Math.Abs(e) == 2 ? 0.35f * (Noise(a + d * s + r * e, 1.1f, 9050) - 0.5f) : 0f)), 0.045);
                        dirt.Quad(C(s0, q), C(s0, q + 1), C(s1, q + 1), C(s1, q), Vector3.up, 4f);
                    }
                    var at = a + d * s0;
                    if (RoadDist(at) < W * 0.5 + 1.0)
                        continue;
                    if (k % 3 == 0)
                        foreach (float side in new[] { -1f, 1f })
                            if (RoadDist(at + r * side * hw) > W * 0.5 + 1.2)
                                wood.Limb(L(at + r * (side * (hw + 0.25f)), 0.12), L(at + d * 2.6f + r * (side * (hw + 0.25f)), 0.12), 0.17f, 0.15f, S.Bark, 6, k + i * 31, 0.1f, true, 0.4f, 0.8f);
                    for (int q = 0; q < 3; q++)
                    {   // (two half moons)
                        var c = at + d * RockMesh.Hash(k, q, 9051 + i) + r * ((RockMesh.Hash(k, q, 9052 + i) - 0.5f) * hw * 1.7f);
                        foreach (float o in new[] { -0.09f, 0.09f })
                            print.Quad(L(c + r * o - d * 0.17f, 0.055), L(c + r * (o * 1.9f), 0.055), L(c + r * o * 0.7f + d * 0.2f, 0.055), L(c + r * o * 0.25f, 0.055), Vector3.up, 1f);
                    }
                }
                if (i > 0)
                    Fan(dirt, a, hw, 0.043, 2);
            }
            dirt.Commit(Root, "trail", _dirt, false);
            wood.Commit(Root, "trail logs");
            print.Commit(Root, "hoof prints", Plain("park_print", new Color(0.27f, 0.17f, 0.1f)), false);
        }

        /// <summary>Which way the road goes, s metres round the lap.</summary>
        Vec2 Going(double s) => Vec2.Normalize(T.AtLap((s + 0.6) % T.LapLen) - T.AtLap((s - 0.6 + T.LapLen) % T.LapLen));

        /// <summary>The shell over the road there, if any.</summary>
        KartShell? Under(double s) => T.Shells.Find(q => s > q.S0 && s < q.S1);
    }
}
