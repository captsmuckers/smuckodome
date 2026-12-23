using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// FROSTBITE PASS (track id "snow", the 2026-12-21 rework): up a mountain from the inside, down it on the outside. Out of the
    /// village into a glacier's snout, round the great ice hall, out through the cable-car station, along the yeti's ridge, down the
    /// race piste and home over a frozen lake with something under it. The course and its timed hazards are Core's
    /// <see cref="SnowTrack"/>. This file: the low sun, the land, the road, the mountains, the pines; .Ice the glacier and its halls;
    /// .Lake the ice and what swims below; .Ridge the yeti's. All of it is made in code.
    /// </summary>
    public sealed partial class SnowView : KitView
    {
        static readonly int MapSt = Shader.PropertyToID("_BaseMap_ST"), BaseId = Shader.PropertyToID("_BaseColor"), EmitId = Shader.PropertyToID("_EmissionColor");

        SnowTrack N => (SnowTrack)T;

        protected override void Define()
        {
            Look["top"] = Col(0.16, 0.3, 0.6);
            Look["horizon"] = Col(1.0, 0.78, 0.62);
            Look["haze"] = Col(0.9, 0.75, 0.75);
            Look["ground"] = Col(0.5, 0.58, 0.75);
            Look["clouds"] = 0.0;
            Look["ambient"] = 1.0;
            Look["sun"] = 2.3;
            Look["sun_color"] = Col(1.0, 0.74, 0.48);
            Look["sun_rot"] = new List<object?> { -19.0, 128.0, 0.0 };
            Look["fog"] = Col(0.74, 0.74, 0.9);
            Look["fog_begin"] = 120.0;
            Look["fog_end"] = 1500.0;
            Look["exposure"] = 1.08;
        }

        protected override void BuildScene()
        {
            MeshBuild.HeightField(Root, N.Land.H, N.Land.NX, N.Land.NZ, N.Land.Cell, N.Land.Origin);
            IceSolid();
            RidgeSolid();
            VillageSolid();
            Pines();   // (their trunks are solid: on every peer)
            if (!Draws)
                return;
            Later(SnowMats);
            Later(Sky);
            Later(Land);
            Later(Country);
            Later(Road);
            Later(IceLooks);
            Later(LakeLooks);
            Later(RidgeLooks);
            Later(StationLooks);
            Later(VillageLooks);
            Later(RunLooks);
            Later(People);
            Later(HazardLooks);
            Later(SlideLooks);
        }

        // ------------------------------------------------------------------ heights

        /// <summary>The land as the collider has it: its own two triangles a cell (Core's is bilinear: a hair off).</summary>
        double Lie(Vec2 p)
        {
            var l = N.Land;
            double fx = (p.X - l.Origin.X) / l.Cell, fz = (p.Y - l.Origin.Y) / l.Cell;
            int ix = Math.Clamp((int)Math.Floor(fx), 0, l.NX - 2), iz = Math.Clamp((int)Math.Floor(fz), 0, l.NZ - 2), k = iz * l.NX + ix;
            double x = GdMath.Clamp(fx - ix, 0.0, 1.0), z = GdMath.Clamp(fz - iz, 0.0, 1.0);
            double a = l.H[k], b = l.H[k + 1], c = l.H[k + l.NX], d = l.H[k + l.NX + 1];
            return x > z ? a + (b - a) * x + (d - b) * z : a + (c - a) * z + (d - c) * x;
        }

        Vector3 L(Vec2 p, double lift = 0.0) => U(p, Lie(p) + lift);

        Vec2 Going(double s) => Vec2.Normalize(T.AtLap((s + 0.6) % T.LapLen) - T.AtLap((s - 0.6 + T.LapLen) % T.LapLen));

        /// <summary>The point s metres round the lap, lat to the right of the middle.</summary>
        Vec2 By(double s, double lat)
        {
            var d = Going(s);
            return T.AtLap((s + T.LapLen) % T.LapLen) + new Vec2(-d.Y, d.X) * (float)lat;
        }

        double Lap(int seg, double t) => T.Cum[seg] + (T.Cum[seg + 1] - T.Cum[seg]) * t;

        Transform Node(string name, Transform? parent = null)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent != null ? parent : Root, false);
            return g;
        }

        // ------------------------------------------------------------------ paints

        Material _snow = null!, _piste = null!, _ice = null!, _white = null!, _peak = null!, _berm = null!, _stone = null!, _puff = null!;

        void SnowMats()
        {
            _snow = new Material(Mats.VertexLit()) { name = "snow_land" };
            _snow.SetTexture("_BaseMap", DriftPic());
            _snow.SetFloat("_Smoothness", 0.12f);
            _piste = Plain("snow_piste", Color.white, 0.22f);
            _piste.SetTexture("_BaseMap", PistePic());
            var pic = IcePic();
            // (light comes through the ice: it glows with its own picture)
            _ice = Mats.Glowing(new Color(0.7f, 0.86f, 0.95f), new Color(0.42f, 0.56f, 0.66f), "snow_ice");
            _ice.SetTexture("_BaseMap", pic);
            _ice.SetTexture("_EmissionMap", pic);
            _ice.SetFloat("_Smoothness", 0.62f);
            _peak = new Material(Mats.VertexLit()) { name = "snow_peaks" };
            _peak.SetFloat("_Smoothness", 0.05f);
            _berm = Plain("snow_berm", new Color(0.95f, 0.97f, 1f), 0.1f);
            _stone = Plain("snow_stone", new Color(0.5f, 0.52f, 0.62f), 0.06f);
            _stone.SetTexture("_BaseMap", RockMesh.Basalt());
            _stone.SetVector(MapSt, new Vector4(0.4f, 0.4f, 0, 0));
            _puff = SoftPuff.Mat(new Color(0.95f, 0.97f, 1f, 0.75f), "snow_puff");
            _mpb = new MaterialPropertyBlock();
            _white = Mats.Glowing(new Color(0.9f, 0.97f, 1f), new Color(1.5f, 2.3f, 2.9f), "snow_daylight");
        }

        /// <summary>Wind-packed snow: soft ripples, a glint here and there.</summary>
        static Texture2D DriftPic()
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float a = y + 9f * Mathf.Sin(x * Mathf.PI * 2f / 256f) + 4f * Mathf.Sin(x * Mathf.PI * 6f / 512f + 1f);
                        float g = 0.95f + 0.018f * Mathf.Sin(a * Mathf.PI * 2f / 64f) + 0.05f * (Hs(x / 2, y / 2, 8011) - 0.5f);
                        if (Hs(x, y, 8012) > 0.9985f)
                            g = 1.2f;
                        px[y * N + x] = new Color(g * 0.985f, g * 0.99f, g, 1f);
                    }
                });
            });
            return Picture_("snow_drift", N, N, sheet);
        }

        /// <summary>The groomed road: u across it, corduroy along it, tracks worn in, blue where it's ice.</summary>
        static Texture2D PistePic()
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N, rib = Mathf.Repeat(u * 64f, 1f), g = 0.86f + 0.12f * Mathf.Sin(rib * Mathf.PI);
                        var c = new Color(0.86f, 0.92f, 1f) * g;
                        float worn = 0f;
                        foreach (float w in new[] { 0.27f, 0.36f, 0.62f, 0.71f })
                        {
                            float d = Mathf.Abs(u - w - 0.008f * Mathf.Sin(y * Mathf.PI * 2f / N + w * 20f)) * 30f;
                            worn = Mathf.Max(worn, Mathf.Clamp01(1f - d));
                        }
                        float n = 0.6f * Mathf.PerlinNoise(x * 0.02f, 7f + Mathf.PingPong(y, 256) * 0.02f) + 0.4f * Hs(x / 6, y / 14, 8021);
                        c = Color.Lerp(c, new Color(0.5f, 0.68f, 0.86f) * (0.9f + 0.2f * n), Mathf.Clamp01(worn * 0.75f + Mathf.Clamp01((n - 0.62f) * 4f) * 0.55f));
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            return Picture_("snow_piste", N, N, sheet);
        }

        /// <summary>Old ice: big facets of blue, white cracks through them, bubbles caught in rows.</summary>
        static Texture2D IcePic()
        {
            const int N = 1024, C = 6;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float fx = x * (float)C / N, fy = y * (float)C / N, d1 = 9f, d2 = 9f, tone = 0f, lean = 0f;
                        int cx = (int)fx, cy = (int)fy;
                        for (int j = -2; j <= 2; j++)
                            for (int i = -2; i <= 2; i++)
                            {
                                int gx = (cx + i + C) % C, gy = (cy + j + C) % C;
                                float dx = cx + i + 0.05f + 0.9f * Hs(gx, gy, 8031) - fx, dy = cy + j + 0.05f + 0.9f * Hs(gx, gy, 8032) - fy, d = Mathf.Sqrt(dx * dx + dy * dy);
                                if (d < d1) { d2 = d1; d1 = d; tone = Hs(gx, gy, 8033); lean = dx * (Hs(gx, gy, 8034) - 0.5f) + dy * (Hs(gx, gy, 8035) - 0.5f); }
                                else if (d < d2) d2 = d;
                            }
                        // (old and new ice in soft bands, bent; the breaks only show here and there)
                        float px2 = x * Mathf.PI * 2f / N, py2 = y * Mathf.PI * 2f / N;
                        float band = 0.5f + 0.5f * Mathf.Sin(py2 * 3f + 1.4f * Mathf.Sin(px2 * 2f) + 0.8f * Mathf.Sin(px2 * 3f + py2 * 2f)), haze = 0.5f + 0.5f * Mathf.Sin(px2 * 2f - py2 + 1.7f * Mathf.Sin(py2 * 2f + 2f));
                        float e = d2 - d1, k = Mathf.Clamp01(0.3f + 0.12f * band + 0.14f * haze + 0.34f * tone + 0.6f * lean);
                        var c = Color.Lerp(new Color(0.08f, 0.33f, 0.56f), new Color(0.6f, 0.9f, 1f), k);
                        float show = Mathf.Clamp01((0.5f + 0.5f * Mathf.Sin(px2 * 4f + 2f * Mathf.Sin(py2 * 3f)) - 0.45f) * 3f);
                        c = Color.Lerp(c, new Color(0.85f, 0.98f, 1f), show * (0.3f * Mathf.Pow(Mathf.Clamp01(1f - e / 0.2f), 2f) + (e < 0.014f ? 0.5f : 0f)));
                        float b = Hs(x / 7, y / 7, 8036), bx = x % 7 - 3f, by = y % 7 - 3f;
                        if (b > 0.985f && bx * bx + by * by < 9f)
                            c = Color.Lerp(c, new Color(0.8f, 0.97f, 1f), 0.6f);
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            return Picture_("snow_ice", N, N, sheet);
        }

        /// <summary>The wild kit's own colours, brighter: what stands in the shade all day, or in the ice.</summary>
        static Material Bright(float k)
        {
            var m = new Material(WildMesh.Mat) { name = "snow_bright" };
            m.SetColor(BaseId, new Color(1.15f, 1.15f, 1.18f));
            return m;
        }

        static void Put(Transform parent, string name, WildMesh m, Material mat, bool shadow)
        {
            if (m.Verts > 0)
                RockMesh.Put(parent, name, m.ToMesh(name), mat, shadow);
        }

        // ------------------------------------------------------------------ the sky

        Transform? _sky;

        /// <summary>A winter evening's: gold round the sun, rose along the mountains, deep cold blue overhead, high thin cloud lit from below.</summary>
        void Sky()
        {
            const int Wd = 512, Hd = 256;
            var sheet = new Pics.Sheet<Color>(Wd * Hd, px =>
            {
                Pics.Rows(Hd, y =>
                {
                    for (int x = 0; x < Wd; x++)
                    {
                        float up = y / (Hd - 1f) * 2f - 1f, a = x * Mathf.PI * 2f / Wd;
                        float near = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(a - SunAz), 2.2f);
                        var low = Color.Lerp(new Color(0.72f, 0.62f, 0.95f), new Color(1.9f, 1.15f, 0.58f), near);
                        var c = Color.Lerp(low, Color.Lerp(new Color(0.3f, 0.5f, 1.0f), new Color(0.75f, 0.75f, 0.95f), near * 0.6f), Mathf.Pow(Mathf.Clamp01(up / 0.42f), 0.75f));
                        c = Color.Lerp(c, new Color(0.07f, 0.2f, 0.62f), Mathf.Clamp01((up - 0.3f) / 0.65f));
                        var q = V(Math.Cos(a) * 7.0 + up * 5.0, Math.Sin(a) * 7.0 + up * 30.0);
                        float n = 0.6f * Noise(q, 2.6f, 8041) + 0.4f * Noise(q, 0.8f, 8042), band = Mathf.Clamp01(1f - Mathf.Abs(up - 0.4f) / 0.3f);
                        c = Color.Lerp(c, Color.Lerp(new Color(0.95f, 0.7f, 0.9f), new Color(2.1f, 1.35f, 0.85f), near), 0.75f * band * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n - 0.52f) * 4f)));
                        c.a = 1f;
                        px[y * Wd + x] = c;
                    }
                });
            });
            var tex = Pics.Of("snow_sky", sheet, () => new Texture2D(Wd, Hd, TextureFormat.RGBAHalf, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp });
            var mat = new Material(Mats.Unlit(Color.white)) { name = "snow_sky", renderQueue = 1000 };
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const int Nu = 32, Nv = 24;
            for (int j = 0; j <= Nv; j++)
                for (int i = 0; i <= Nu; i++)
                {
                    float a = Mathf.PI * j / Nv, b = Mathf.PI * 2f * i / Nu;
                    var p = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    v.Add(p * 80f);
                    uv.Add(new Vector2((float)i / Nu, 0.5f + 0.5f * p.y));
                    if (i == Nu || j == Nv)
                        continue;
                    int q = j * (Nu + 1) + i;
                    t.AddRange(new[] { q, q + 1, q + Nu + 2, q, q + Nu + 2, q + Nu + 1 });
                }
            var mesh = new Mesh { name = "snow sky" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            _sky = RockMesh.Put(Root, "sky", mesh, mat, false)?.transform;
        }

        /// <summary>Which way round the sky the sun is, as the picture goes round (from the light itself, so they agree).</summary>
        static readonly float SunAz = SunAngle();

        static float SunAngle()
        {
            var d = Quaternion.Euler(19f, 180f - 128f, 0) * Vector3.back;
            return Mathf.Atan2(d.z, d.x);
        }

        // ------------------------------------------------------------------ the land

        void Sheet(string name, int nu, int nv, Func<int, int, Vec2> at, Func<Vec2, double> high, Func<Vec2, double, float, Color> tint, float tile, float eps, Func<int, int, bool>? skip, Material mat, bool shadow, bool facets = false)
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
                        double y = high(p), gx = (high(p + V(eps, 0)) - high(p - V(eps, 0))) / (2.0 * eps), gz = (high(p + V(0, eps)) - high(p - V(0, eps))) / (2.0 * eps);
                        var up = (U(V(-gx, -gz), 1.0) - U(Vec2.Zero)).normalized;
                        v.Add(U(p, y));
                        n.Add(up);
                        c.Add(tint(p, y, up.y));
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
                if (facets)   // (every face its own: cut rock, not cloth)
                {
                    var (v2, n2, c2, u2) = (new List<Vector3>(t.Count), new List<Vector3>(t.Count), new List<Color>(t.Count), new List<Vector2>(t.Count));
                    for (int q = 0; q < t.Count; q += 3)
                    {
                        Vector3 a = v[t[q]], b = v[t[q + 1]], d = v[t[q + 2]], f = Vector3.Cross(b - a, d - a).normalized, w = (a + b + d) / 3f;
                        if (f.y < 0f)
                            f = -f;
                        var k = tint(V(w.x, -w.z), w.y, f.y);
                        for (int e = 0; e < 3; e++)
                        {
                            v2.Add(v[t[q + e]]); n2.Add(f); c2.Add(k); u2.Add(uv[t[q + e]]);
                            t[q + e] = q + e;
                        }
                    }
                    (v, n, c, uv) = (v2, n2, c2, u2);
                }
                Away.Post(() =>
                {
                    var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    m.SetVertices(v);
                    m.SetNormals(n);
                    m.SetColors(c);
                    m.SetUVs(0, uv);
                    m.SetTriangles(t, 0);
                    m.RecalculateBounds();
                    RockMesh.Put(Root, name, m, mat, shadow);
                });
            });
        }

        /// <summary>Snow, and bare rock where it's too steep to lie.</summary>
        static Color White(Vec2 p, double y, float flat)
        {
            float n = Noise(p, 11f, 8051), n2 = Noise(p, 3.1f, 8052);
            var c = Color.Lerp(new Color(0.84f, 0.9f, 1f), new Color(1f, 1f, 1f), n);
            return Color.Lerp(new Color(0.3f, 0.31f, 0.37f) * (0.75f + 0.5f * n2), c, Soft(0.6, 0.78, flat + 0.16 * (n2 - 0.5)));
        }

        void Land()
        {
            const int B = 24;
            var l = N.Land;
            for (int z = 0; z < l.NZ - 1; z += B)
                for (int x = 0; x < l.NX - 1; x += B)
                {
                    int x0 = x, z0 = z;
                    Vec2 At(int i, int j) => l.Origin + V((x0 + i) * l.Cell, (z0 + j) * l.Cell);
                    Sheet("land", Math.Min(B, l.NX - 1 - x) + 1, Math.Min(B, l.NZ - 1 - z) + 1, At, p => l.At(p), White, 7f, 1.5f,
                        (i, j) => LakeR(At(i, j)) < 0.93 && LakeR(At(i + 1, j)) < 0.93 && LakeR(At(i, j + 1)) < 0.93 && LakeR(At(i + 1, j + 1)) < 0.93, _snow, true);
                }
        }

        /// <summary>How far out in the lake p is: 0 its middle, 1 its shore.</summary>
        static double LakeR(Vec2 p)
        {
            double x = (p.X - SnowTrack.Lake.X) / SnowTrack.LakeR.X, z = (p.Y - SnowTrack.Lake.Y) / SnowTrack.LakeR.Y;
            return Math.Sqrt(x * x + z * z);
        }

        static readonly Vec2 Mid = V(-21, -36);

        /// <summary>The land beyond the map: down into the next valley, then the big mountains.</summary>
        double Far(Vec2 p)
        {
            var l = N.Land;
            Vec2 hi = l.Origin + V((l.NX - 1) * l.Cell, (l.NZ - 1) * l.Cell), q = V(Math.Clamp(p.X, l.Origin.X, hi.X), Math.Clamp(p.Y, l.Origin.Y, hi.Y));
            double off = Vec2.Distance(p, q), edge = l.At(q), r = Vec2.Distance(p, Mid);
            double y = GdMath.Lerp(edge, -14.0 + 10.0 * Noise(p, 60f, 8061), Soft(0, 90, off));
            float ridge = 1f - Mathf.Abs(Noise(p, 210f, 8062) * 2f - 1f), sharp = 1f - Mathf.Abs(Noise(p, 74f, 8063) * 2f - 1f), fine = 1f - Mathf.Abs(Noise(p, 27f, 8064) * 2f - 1f);
            return y + Soft(230, 560, r) * (50.0 + 250.0 * ridge * ridge + 95.0 * sharp * (0.3 + ridge) + 26.0 * fine);
        }

        void Country()
        {
            // rings round the map, coarser as they go
            const int Nu = 220, Nv = 74;
            Vec2 At(int i, int j)
            {
                double a = i * Math.PI * 2.0 / Nu, r = 1.0 + 0.012 * j + 0.0008 * j * j;
                double c = Math.Cos(a), s = Math.Sin(a), k = 1.0 / Math.Max(Math.Abs(c), Math.Abs(s));   // (from the map's square to a circle)
                double w = Math.Min(1.0, j / 12.0);
                return Mid + V(c, s) * (float)(179.0 * r * GdMath.Lerp(k, 1.25, w));
            }
            Sheet("mountains", Nu + 1, Nv, At, Far, (p, y, flat) => White(p, y, flat + 0.1f), 30f, 5f, null, _peak, false, true);
        }

        // ------------------------------------------------------------------ the road

        void Road()
        {
            float hw = (float)W * 0.5f;
            var bank = new Blocks();
            Berms(hw);
            var road = new RockMesh();
            var lats = new double[9];
            for (int q = 0; q <= 8; q++)
                lats[q] = -hw - 0.25 + (hw * 2.0 + 0.5) * q / 8.0;
            var rows = Rows(1.5, lats);
            for (int k = 0; k < rows.Count; k++)
            {
                int first = 0;
                for (int q = 0; q <= 8; q++)
                {
                    int id = road.Vertex(L(rows[k].P[q], 0.06), Vector3.up, new Vector2(q / 8f, (float)rows[k].S / 11f), 1f);
                    first = q == 0 ? id : first;
                }
                if (k == 0 || LakeR(rows[k].P[4]) < 0.9)
                    continue;   // (over the lake: swept ice)
                for (int q = 0; q < 8; q++)
                {
                    int a = first - 9 + q, b = a + 1, c = a + 9, d = c + 1;
                    road.Index(a, c, b); road.Index(b, c, d);
                    road.Index(a, b, c); road.Index(b, d, c);
                }
            }
            road.Commit(Root, "road", _piste, false);
            // thrown-up snow along its edges, and marker poles: red on the right, blue on the left
            for (double s = 1.0; s < T.LapLen; s += 1.6)
                foreach (float side in new[] { -1f, 1f })
                {
                    int id = (int)(s * 10) * 2 + (side > 0 ? 1 : 0);
                    var p = By(s, side * (hw + 0.7 + 0.3 * Hs(id, 1, 8071)));
                    if (RoadDist(p) < hw + 0.35 || ShortcutDist(p) < 3.3 || Vec2.Distance(p, Vec2.Zero) < 8f)
                        continue;
                    bool lake = LakeR(p) < 0.96;
                    if (!lake || (int)(s / 1.6) % 10 == 0)
                        if ((int)(s / 1.6) % 5 == 0 && !InIce(p))
                    {
                        var foot = L(By(s, side * (hw + 1.15)));
                        bank.At(p).Limb(foot, foot + Vector3.up * 2.1f, 0.05f, 0.05f, side > 0 ? S.Paint : S.Canvas1, 5, 0, 0f, true, 0.7f, 0.9f).Limb(foot + Vector3.up * 1.5f, foot + Vector3.up * 1.85f, 0.065f, 0.065f, S.Snow, 5, 0, 0f, false, 0.9f, 1f);
                    }
                }
            bank.Commit(Root, "banks", true);
        }

        /// <summary>Rows across the whole lap, step metres apart, at these places across it: on Core's own mitred lines, so nothing folds
        /// over itself in a bend.</summary>
        List<(double S, Vec2[] P)> Rows(double step, double[] lats)
        {
            var lines = Array.ConvertAll(lats, l => T.Offset(0.0, T.LapLen, l));
            var o = new List<(double, Vec2[])>();
            for (int i = 0; i < Wp.Count; i++)
            {
                int n = Math.Max(1, (int)Math.Round((T.Cum[i + 1] - T.Cum[i]) / step));
                for (int k = i == 0 ? 0 : 1; k <= n; k++)
                {
                    int at = i, kk = k;
                    o.Add((Lap(i, (double)k / n), Array.ConvertAll(lines, l => Vec2.Lerp(l[at], l[at + 1], (float)kk / n))));
                }
            }
            return o;
        }

        /// <summary>What the groomer throws up: a soft uneven bank along each edge of the road, open where the other way goes off.</summary>
        void Berms(float hw)
        {
            var m = new RockMesh();
            foreach (float side in new[] { -1f, 1f })
            {
                int last = -1;
                var lats = new double[6];
                for (int q = 0; q <= 5; q++)
                    lats[q] = side * (hw + 0.15 + 0.34 * q);
                var rows = Rows(1.2, lats);
                for (int i = 0; i < rows.Count; i++)
                {
                    var (s, p) = rows[i];
                    var mid = p[2];
                    double open = Math.Min(ShortcutDist(mid) - 3.2, RoadDist(mid) - hw - 0.4);
                    if (open <= 0.0 || Vec2.Distance(mid, Vec2.Zero) < 9f)
                    {
                        last = -1;
                        continue;
                    }
                    float big = (LakeR(mid) < 0.96 ? 0.22f : 0.5f) * (0.65f + 0.75f * Noise(mid, 3.4f, 8072)) * Mathf.Clamp01((float)open);
                    int first = -1;
                    var across = (U(p[5]) - U(p[0])).normalized;
                    for (int q = 0; q <= 5; q++)
                    {
                        float f = q / 5f, up = big * Mathf.Sin(Mathf.PI * Mathf.Pow(f, 0.75f));
                        int id = m.Vertex(L(p[q], up - 0.03), (across * (f - 0.42f) * big * 3f + Vector3.up).normalized, new Vector2(f, (float)s / 4f), 1f);
                        first = q == 0 ? id : first;
                    }
                    if (last >= 0)
                        for (int q = 0; q < 5; q++)
                        {
                            int a = last + q, b = a + 1, c = first + q, d = c + 1;
                            if (side < 0f) { m.Index(a, b, c); m.Index(b, d, c); }
                            else { m.Index(a, c, b); m.Index(b, c, d); }
                        }
                    last = first;
                }
            }
            m.Commit(Root, "berms", _berm, false);
        }

        // ------------------------------------------------------------------ the pines

        bool PineOk(Vec2 p)
            => SpotOk(p, 1.0) && !Taken(p) && LakeR(p) > 1.05 && OffIce(p) && !(p.Y < -98.0 && p.X > -88 && p.X < 30) && Vec2.Distance(p, _yetiAt) > 27f && T.Hazards.TrueForAll(h => h.A == h.B || Seg(p, h.A, h.B).D > 4.0);

        /// <summary>Thick below, thin up high; snow on every bough.</summary>
        void Pines()
        {
            var trees = new List<(int K, Vec2 P, Matrix4x4 M)>();
            var l = N.Land;
            const float Step = 6.4f;
            int id = 0;
            for (float x = l.Origin.X + 3; x < l.Origin.X + 357; x += Step)
                for (float z = l.Origin.Y + 3; z < l.Origin.Y + 357; z += Step)
                {
                    id++;
                    var p = V(x + Step * Hs(id, 1, 8081), z + Step * Hs(id, 2, 8081));
                    if (p.X > l.Origin.X + 358 || p.Y > l.Origin.Y + 358)
                        continue;
                    double y = l.At(p);
                    if (Hs(id, 3, 8081) < 0.25f + 0.5f * Soft(8, 26, y) || Noise(p, 34f, 8082) < 0.4f || !PineOk(p))
                        continue;
                    Claim(p, 1.6);
                    if (RoadDist(p) < 30.0 || ShortcutDist(p) < 20.0)
                        Collider(V3(0.9, 6, 0.9), W3(p, y + 2.5), 0.0);
                    float size = 0.8f + 0.5f * Hs(id, 4, 8081);
                    if (Draws)
                        trees.Add((id % 4, p, Matrix4x4.TRS(L(p, -0.15), Quaternion.Euler(0, id * 47f, 0), Vector3.one * size)));
                }
            Elsewhere(() =>
            {
                var wood = new Grove(ParkView.Blocks.Side);
                var kinds = new WildMesh[4];
                for (int k = 0; k < 4; k++)
                    kinds[k] = SnowPine(k, 9f + 3f * k);
                foreach (var t in trees)
                    wood.Add(t.P, kinds[t.K], t.M);
                wood.Commit(Elsewhere, Root, "pines", () => WildMesh.Leaves, true);
            });
        }

        static WildMesh SnowPine(int seed, float tall)
        {
            var m = new WildMesh().Limb(Vector3.down * 0.5f, Vector3.up * tall * 0.5f, 0.32f, 0.2f, S.Bark, 6, seed);
            const int N = 5;
            for (int k = 0; k < N; k++)
            {
                float f = (float)k / N, y = tall * (0.14f + 0.72f * f), r = tall * 0.25f * (1f - 0.78f * f), h = tall * 0.3f;
                m.Skirt(new Vector3(0, y, 0), r, h, S.Pine, seed + k, 0.8f, 1f, 9);
                m.Skirt(new Vector3(0, y + h * 0.13f, 0), r * 1.0f, h * 0.9f, S.Snow, seed + k + 40, 0.65f, 1f, 6);   // (what lies on the boughs)
            }
            return m;
        }

        // ------------------------------------------------------------------ the light

        AmbientMode _ambientMode;
        Material? _box;
        bool _hasAmbient;
        float _in;

        public override void Frame(double t, double dt)
        {
            if (!Draws)
                return;
            float now = Time.time;
            LightFrame();
            SlideFrame(t, now);
            LakeFrame(t, now);
            RidgeFrame(t, now);
            StationFrame(t, now);
            PeopleFrame(t, now);
            foreach (var o in _acts)
                ActFrame(o, t, now);
            ArrowsFrame(t, now);
            Sounds(_t0, t);
            _t0 = t;
        }

        /// <summary>Blue shade under the open sky; inside the glacier the light comes through the ice, from everywhere.</summary>
        void LightFrame()
        {
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                // (the game's own gradient sky is drawn after every solid thing, so over ours: out of the way while we're here)
                _box = RenderSettings.skybox;
                RenderSettings.skybox = null;
            }
            var cam = Camera.main;
            float inside = 0f;
            if (cam != null)
            {
                var at = Root.InverseTransformPoint(cam.transform.position);
                inside = InIce(V(at.x, -at.z)) ? 1f : 0f;
                if (_sky != null)
                    _sky.position = cam.transform.position;
            }
            _in = Mathf.MoveTowards(_in, inside, Time.deltaTime * 1.8f);
            RenderSettings.fogStartDistance = Mathf.Lerp(120f, 2f, (float)_white01);
            RenderSettings.fogEndDistance = Mathf.Lerp(1500f, 85f, Mathf.Pow((float)_white01, 0.35f));
            RenderSettings.fogColor = Color.Lerp(new Color(0.74f, 0.74f, 0.9f), new Color(0.93f, 0.95f, 1f), (float)_white01);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.76f, 0.88f, 1.16f), new Color(0.6f, 0.84f, 1.05f), _in);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.84f, 0.84f, 1.0f), new Color(0.46f, 0.68f, 0.88f), _in);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.74f, 0.72f, 0.82f), new Color(0.36f, 0.54f, 0.72f), _in);
        }

        /// <summary>(the hotel and the bar stand where the kit's stands would)</summary>
        protected override void Stands() { }

        public override void Gone()
        {
            if (_hasAmbient)
            {
                RenderSettings.ambientMode = _ambientMode;
                RenderSettings.skybox = _box;
            }
            _hasAmbient = false;
        }
    }
}
