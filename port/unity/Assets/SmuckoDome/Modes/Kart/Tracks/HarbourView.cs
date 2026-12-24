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
    /// PIRATE COVE (track id "harbour", the 2026-12-21 rework): a lawless harbour late on a golden afternoon, a storm coming in off the
    /// sea and a battle going on in the bay. Along the quay, up the tavern street, round the fort on its cliff, down past the gallows into
    /// the smugglers' cave, through a colossal wrecked galleon, along the kraken's causeway and home (or over the warship's deck). The
    /// course, its land and its timed hazards are Core's <see cref="HarbourTrack"/>. This file: the land, the road, the far country;
    /// .Solid what stops a kart; .Sea the water, the sky and the light; .Town the quay and the street; .Cliff the fort, the gallows, the
    /// cave; .Ships the warships; .Wreck the galleon; .Crew people and beasts (stand-ins by slot); .Kraken; .Hazards what moves. All
    /// of it is made in code; it needs no packs.
    /// </summary>
    public sealed partial class HarbourView : KitView
    {
        HarbourTrack H => (HarbourTrack)T;

        protected override void Define()
        {
            Look["top"] = Col(0.2, 0.42, 0.66);
            Look["horizon"] = Col(0.8, 0.7, 0.62);
            Look["haze"] = Col(0.8, 0.7, 0.62);
            Look["ground"] = Col(0.4, 0.34, 0.26);
            Look["clouds"] = 0.3;
            Look["ambient"] = 1.5;
            Look["sun"] = 2.1;
            Look["sun_color"] = Col(1.0, 0.86, 0.66);
            Look["sun_rot"] = new List<object?> { -31.0, -64.0, 0.0 };
            Look["fog"] = Col(0.76, 0.69, 0.64);
            Look["fog_begin"] = 90.0;
            Look["fog_end"] = 1150.0;
            Look["exposure"] = 1.05;
        }

        protected override void BuildScene()
        {
            Shape();
            MeshBuild.HeightField(Root, _h, H.Land.NX, H.Land.NZ, H.Land.Cell, H.Land.Origin);
            Collider(V3(900, 1, 900), V3(-60, -12.0, 0));   // (nothing falls for ever)
            Walls_();
            if (!Draws)
                return;
            Later(Paints);
            Later(Sky);
            Later(Land);
            AfterAll(Country);
            Later(Road);
            Later(Paving);
            Later(Verges_);
            Later(Sea);
            Later(Town);
            Later(Cliffs);
            Later(Cave);
            Later(Warships);
            Later(Wreck);
            Later(Causeway);
            Later(Home);
            Later(Kraken);
            Later(Crew);
            Later(HazardLooks);
        }

        // ------------------------------------------------------------------ small things

        static float Hs(int i, int k, int seed) => RockMesh.Hash(i, k, seed);
        static float Soft(double a, double b, double x) => (float)GdMath.SmoothStep(a, b, x);
        static Vector3 Way(Vec2 d) => U(d) - U(Vec2.Zero);
        static Quaternion Along(Vec2 d) => Quaternion.LookRotation(Way(d), Vector3.up);
        /// <summary>Local +z along d, +x to the driver's right, y up from height y.</summary>
        static Matrix4x4 Frame(Vec2 c, double y, Vec2 d) => Matrix4x4.TRS(U(c, y), Along(d), Vector3.one);

        static float Noise(Vec2 p, float size, int seed)
        {
            float x = p.X / size, y = p.Y / size;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hs(x0, y0, seed), Hs(x0 + 1, y0, seed), fx), Mathf.Lerp(Hs(x0, y0 + 1, seed), Hs(x0 + 1, y0 + 1, seed), fx), fy);
        }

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

        static Texture2D Picture_(string name, int w, int h, Pics.Sheet<Color> px, bool clamp = false)
            => Pics.Of(name, w, h, px, clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, 6);

        static Material Plain(string name, Color c, float smooth = 0.08f, float metal = 0f)
        {
            var m = Mats.Lit(c, name);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        /// <summary>Which way the road goes s metres round the lap, over `soft` metres either way.</summary>
        Vec2 Going(double s, double soft = 0.6) => Vec2.Normalize(T.AtLap((s + soft) % T.LapLen) - T.AtLap((s - soft + T.LapLen) % T.LapLen));

        /// <summary>A spot s metres round the lap, lat metres to the driver's right.</summary>
        Vec2 Q(double s, double lat, double soft = 0.6)
        {
            s = GdMath.FPosMod(s, T.LapLen);
            var d = Going(s, soft);
            return T.AtLap(s) + new Vec2(-d.Y, d.X) * (float)lat;
        }

        KartShell Shell(string id) => T.Shells.Find(s => s.Id == id)!;

        /// <summary>The lap's distance at waypoint i, t of the way to the next.</summary>
        double Sm(int i, double t = 0.0) => T.Cum[i] + t * Vec2.Distance(Wp[i], Wp[(i + 1) % Wp.Count]);

        static readonly Vec2 Rock0 = HarbourTrack.Lighthouse;

        // ------------------------------------------------------------------ the land

        /// <summary>Core's heightmap, with the country round the course made steeper than Core needs it (never near a road).</summary>
        float[] _h = Array.Empty<float>();
        int NX => H.Land.NX;
        int NZ => H.Land.NZ;
        double Cell => H.Land.Cell;
        Vec2 Org => H.Land.Origin;
        int Idx(int ix, int iz) => iz * NX + ix;

        void Shape()
        {
            _h = (float[])H.Land.H.Clone();
            var cave_ = Shell("cave");
            for (int iz = 0; iz < NZ; iz++)
                for (int ix = 0; ix < NX; ix++)
                {
                    var p = Org + V(ix * Cell, iz * Cell);
                    var (d, i, _) = Near(p);
                    if (d < 10.5)
                        continue;
                    double y = _h[Idx(ix, iz)];
                    if (p.X > -112 && p.X < -110 && p.Y > -5 && p.Y < 77)
                        _h[Idx(ix, iz)] = _h[Idx(ix - 1, iz)];   // (the sand she lies in goes right across under the galleon)
                    if (y < -0.5 || p.X > -122 && p.Y > 40 && ShortcutDist(p) < 8.0)   // (the sea's bed; the gangplanks')
                        continue;
                    double free = Soft(10.5, 14.0, d);
                    float n = Noise(p, 11f, 9601), n2 = Noise(p, 27f, 9602);
                    // the cove under the fort: inside the bend the ground breaks off to a little beach (the street's houses keep their footing)
                    if (p.X > -118 && p.X < -70 && p.Y > -136 && p.Y < -62)
                    {
                        double k = i >= 5 && i < 9 ? Soft(20.0, 25.0, d) : i == 4 ? 0.0 : Soft(11.0, 15.5, d);
                        k *= Soft(6.0, 11.0, Vec2.Distance(p, HarbourTrack.Gallows)) * Soft(-72, -78, p.X);
                        double foot = GdMath.Lerp(2.6, 0.2, Soft(-122, -92, p.Y)) + 1.2 * (n - 0.5);
                        y = GdMath.Lerp(y, Math.Min(y, foot), k);
                    }
                    // west of the gallows road, and behind the cave: a cliff over it
                    double over = Sm(i, Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]).T);   // (not into the cave itself)
                    double west = (over > cave_.S0 - 4.0 && over < cave_.S1 + 4.0 ? Soft(18.0, 21.0, d) : 1.0) * Soft(-134.5, -141.0, p.X) * (1.0 - Soft(-52, -24, p.Y)) * Soft(-186, -158, p.Y);
                    y += west * free * (11.0 + 9.0 * n2 + 4.0 * (n - 0.5));
                    // behind the fort, and up the hill behind the town
                    y += Soft(-190, -201, p.Y) * (7.0 + 9.0 * n2);
                    double town = Soft(-66, -44, p.X) * Soft(-84, -100, p.Y) * free;
                    y += town * (0.16 * Math.Max(0.0, d - 12.0) + 2.0 * (n2 - 0.4));
                    y += Soft(26, 51, p.X) * (1.0 - Soft(70, 96, p.Y)) * (3.0 + 6.0 * n2);
                    // the beaches run down to the water
                    if (i >= 15 && i <= 18 && p.Y > -32)
                    {
                        y -= 0.9 * Soft(-117.5, -112.5, p.X) * free * (1.0 - Soft(-6, 0, p.Y) + Soft(74, 80, p.Y));
                        if (p.X < -112)
                            y -= Soft(102, 116, p.Y) * free * (y + 0.9);
                    }
                    if (p.X < -142 && p.Y > -30)   // (dunes)
                        y += (1.0 - Soft(94, 112, p.Y)) * (2.6 * n + 5.0 * Soft(-160, -186, p.X) - 0.6);
                    _h[Idx(ix, iz)] = (float)y;
                }
            // the cave: the water comes in on the left of its dock
            var cave = Shell("cave");
            for (int iz = 0; iz < NZ; iz++)
                for (int ix = 0; ix < NX; ix++)
                {
                    var p = Org + V(ix * Cell, iz * Cell);
                    if (p.X < -122 || p.X > -100 || p.Y < -90 || p.Y > -10)
                        continue;
                    var (d, i, right) = Near(p);
                    double s = Sm(i, Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]).T);
                    if (!right && d > 11.4 && d < 24.0 && s > cave.S0 + 16.0 && s < cave.S1 + 8.0 && p.X > -122)
                        _h[Idx(ix, iz)] = (float)Math.Min(_h[Idx(ix, iz)], HarbourTrack.SeaBed);
                }
        }

        /// <summary>The nearest stretch of road: how far, which, and whether p is to its right.</summary>
        (double D, int I, bool Right) Near(Vec2 p)
        {
            float best = 1e18f;
            int at = 0, n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                Vec2 u = Wp[i], v = Wp[i + 1 < n ? i + 1 : 0];
                float ux = v.X - u.X, uy = v.Y - u.Y, px = p.X - u.X, py = p.Y - u.Y, k = (px * ux + py * uy) / (ux * ux + uy * uy);
                k = k < 0f ? 0f : k > 1f ? 1f : k;
                px -= ux * k;
                py -= uy * k;
                float d = px * px + py * py;
                if (d < best)
                    (best, at) = (d, i);
            }
            Vec2 a = Wp[at], b = Wp[(at + 1) % Wp.Count] - a, q = p - a;
            return (Math.Sqrt(best), at, b.X * q.Y - b.Y * q.X > 0f);
        }

        /// <summary>The land's height as the collider has it: its own two triangles a cell.</summary>
        double Lie(Vec2 p)
        {
            double fx = ((double)p.X - Org.X) / Cell, fz = ((double)p.Y - Org.Y) / Cell;
            int ix = Math.Clamp((int)Math.Floor(fx), 0, NX - 2), iz = Math.Clamp((int)Math.Floor(fz), 0, NZ - 2);
            double u = GdMath.Clamp(fx - ix, 0.0, 1.0), v = GdMath.Clamp(fz - iz, 0.0, 1.0);
            double a = _h[Idx(ix, iz)], b = _h[Idx(ix + 1, iz)], c = _h[Idx(ix + 1, iz + 1)], d = _h[Idx(ix, iz + 1)];
            return u >= v ? a + (b - a) * u + (c - b) * v : a + (c - d) * u + (d - a) * v;
        }

        Vector3 L(Vec2 p, double lift = 0.0) => U(p, Lie(p) + lift);

        bool Inside(Vec2 p, double grow = 0.0) => p.X > Org.X - grow && p.Y > Org.Y - grow && p.X < Org.X + (NX - 1) * Cell + grow && p.Y < Org.Y + (NZ - 1) * Cell + grow;

        /// <summary>The country past the map: jungle hills north, west and east of the harbour, the open sea south of it.</summary>
        double Far(Vec2 p)
        {
            var q = Vec2.Min(Vec2.Max(p, Org), Org + V((NX - 1) * Cell, (NZ - 1) * Cell));
            double e = Vec2.Distance(p, q), edge = Lie(q);
            double coast = 104.0 + 26.0 * (Noise(p, 60f, 9611) - 0.5) - 0.1 * Math.Abs(p.X + 60.0);
            double land = 1.0 - Soft(coast - 34.0, coast, p.Y);
            double hill = Noise(p, 120f, 9612), sharp = 1.0 - Math.Abs(2.0 * Noise(p, 58f, 9613) - 1.0);
            double up = Soft(0, 170, e) * (14 + 52 * hill + 24 * sharp) + Soft(150, 420, e) * (20 + 95 * hill * sharp);
            double to = GdMath.Lerp(-6.0, up + Math.Max(edge, 1.0), land);
            return GdMath.Lerp(edge, to, Soft(0, 40, e));
        }

        double High(Vec2 p) => Inside(p) ? Lie(p) : Far(p);

        /// <summary>The ground's colour at p: sand by the water, trodden earth by the road, thick green up the hills, rock where it's steep.</summary>
        Color Earth(Vec2 p, double y, float steep)
        {
            float n = Noise(p, 9f, 9621), n2 = Noise(p, 23f, 9622), n3 = Noise(p, 3.1f, 9623);
            var grass = Color.Lerp(new Color(0.34f, 0.46f, 0.15f), new Color(0.62f, 0.6f, 0.24f), Mathf.Clamp01(n2 * 1.7f - 0.4f));
            var sand = Color.Lerp(new Color(0.86f, 0.7f, 0.46f), new Color(0.95f, 0.82f, 0.58f), n);
            bool beach = p.X < -108 && p.Y > -34;
            float dry = Soft(1.2, 3.4, y + 2.0 * (n - 0.5));
            var c = Color.Lerp(sand, grass, beach ? Soft(3.4, 6.5, y + 2.5 * (n - 0.5)) : dry);
            c *= 0.82f + 0.3f * n3;
            if (Inside(p))
            {
                double road = RoadDist(p) - W * 0.5;
                c = Color.Lerp(new Color(0.55f, 0.43f, 0.3f) * (0.85f + 0.25f * n3), c, beach ? 1f : Soft(0.5, 5.0, road + 2.4 * (n3 - 0.5)));
            }
            c = Color.Lerp(c, new Color(0.47f, 0.33f, 0.22f) * (0.75f + 0.5f * n3), Soft(0.7, 1.25, steep));
            c = Color.Lerp(c, new Color(0.55f, 0.43f, 0.28f), Soft(0.15, -0.6, y + 0.3 * (n3 - 0.5)));   // (wet sand)
            c = Color.Lerp(c, new Color(0.1f, 0.24f, 0.22f), Soft(-0.7, -2.2, y));
            if (p.X < -108 && p.Y > -84 && p.Y < -28)
            {   // (the cave's floor: wet, dark, trodden)
                var sh = Shell("cave");
                double s = LapNear(p);
                if (s > sh.S0 - 3.0 && s < sh.S1 + 3.0)
                    c = Color.Lerp(c, new Color(0.24f, 0.19f, 0.16f) * (0.8f + 0.5f * n3), Soft(-3.0, 3.0, Math.Min(s - sh.S0, sh.S1 - s)) * (1f - Soft(17, 20, RoadDist(p))));
            }
            c.a = 1f;
            return c;
        }

        Color FarTint(Vec2 p, double y, float steep)
        {
            float n = Noise(p, 34f, 9624), n2 = Noise(p, 13f, 9625);
            var c = Color.Lerp(new Color(0.11f, 0.22f, 0.09f), new Color(0.27f, 0.36f, 0.13f), n) * (0.8f + 0.4f * n2);
            c = Color.Lerp(c, new Color(0.5f, 0.42f, 0.36f) * (0.8f + 0.4f * n2), Soft(0.75, 1.2, steep));
            c = Color.Lerp(new Color(0.9f, 0.76f, 0.5f), c, Soft(1.0, 4.0, y + 2.0 * (n2 - 0.5)));
            c.a = 1f;
            return c;
        }

        Material _earth = null!;

        static Material EarthMat()
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {   // (dabs of paint, tufts and pebbles)
                        int cx = x / 16, cy = y / 16;
                        float best = 1e9f, tone = 0f;
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                            {
                                int gx = (cx + i + 32) % 32, gy = (cy + j + 32) % 32;
                                float dx = (cx + i + Hs(gx, gy, 9631)) * 16f - x, dy = (cy + j + Hs(gx, gy, 9632)) * 16f - y, d = dx * dx + dy * dy;
                                if (d < best) { best = d; tone = Hs(gx, gy, 9633); }
                            }
                        float g = 0.82f + 0.18f * tone - (tone > 0.93f && best < 18f ? 0.22f : 0f) + 0.03f * (Hs(x / 2, y / 2, 9634) - 0.5f);
                        px[y * N + x] = new Color(Mathf.Min(1f, g), Mathf.Min(1f, g), Mathf.Min(1f, g), 1f);
                    }
                });
            });
            var m = new Material(Mats.VertexLit()) { name = "cove_earth" };
            m.SetTexture("_BaseMap", Picture_("cove_earth", N, N, sheet));
            m.SetFloat("_Smoothness", 0f);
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
                        n.Add((Way(V(-gx, -gz)) + Vector3.up).normalized);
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

        void Land()
        {
            const int B = 17;   // (cells to a block: eight lamps light an object)
            for (int z = 0; z < NZ - 1; z += B)
                for (int x = 0; x < NX - 1; x += B)
                {
                    int nx = Math.Min(B, NX - 1 - x) * 2 + 1, nz = Math.Min(B, NZ - 1 - z) * 2 + 1, x0 = x, z0 = z;
                    Ground("land", nx, nz, (i, j) => Org + V((x0 + i * 0.5) * Cell, (z0 + j * 0.5) * Cell), Lie, Earth, 5f, 2.2f);
                }
            Elsewhere(Tufts);
        }

        /// <summary>Tufts of grass where it's green, stones on the beach.</summary>
        void Tufts()
        {
            var m = new Dictionary<int, WildMesh>();
            for (int k = 0; k < 2600; k++)
            {
                var p = Org + V(Hs(k, 1, 9641) * (NX - 1) * Cell, Hs(k, 2, 9641) * 320.0);
                double y = Lie(p), d = RoadDist(p);
                if (d < 7.4 || ShortcutDist(p) < 5.0 || y < -0.2 || T.IsWater(p) || Taken(p, 0.4) || Paved(p) || InShell(p))
                    continue;
                int b = (int)(p.X + 200) / 60 * 16 + (int)(p.Y + 210) / 60;
                if (!m.TryGetValue(b, out var w))
                    m[b] = w = new WildMesh();
                if (y < 2.2 && p.Y > -40)
                {
                    if (k % 3 == 0)
                        w.Crag(L(p), 0.2f + 0.5f * Hs(k, 3, 9641), 0.3f, 0.2f + 0.5f * Hs(k, 4, 9641), k * 50f, k, k % 2 == 0 ? S.Tan : S.Rock, 6, 0.6f, 0.4f, 0.9f);
                    else
                        w.Tuft(L(p), 0.5f + 0.5f * Hs(k, 3, 9641), S.Straw, k, 5);
                }
                else
                    w.Tuft(L(p), 0.5f + 0.7f * Hs(k, 3, 9641), k % 4 == 0 ? S.Straw : S.Olive, k, 6);
            }
            foreach (var w in m.Values)
                w.Commit(Root, "tufts", false);
        }

        bool InShell(Vec2 p)
        {
            foreach (var sh in T.Shells)
                for (double s = sh.S0 - 2.0; s <= sh.S1 + 2.0; s += 3.0)
                    if (Vec2.Distance(T.AtLap(s), p) < sh.HalfW + 1.0)
                        return true;
            return false;
        }

        // ------------------------------------------------------------------ the far country

        void Country()
        {
            const int B = 12;
            double cx = (NX - 1) * Cell / 16.0, cz = (NZ - 1) * Cell / 25.0;
            const int X0 = -36, X1 = 52, Z0 = -32, Z1 = 27;
            for (int z = Z0; z < Z1; z += B)
                for (int x = X0; x < X1; x += B)
                {
                    int x0 = x, z0 = z;
                    Ground("country", Math.Min(B, X1 - x) + 1, Math.Min(B, Z1 - z) + 1, (i, j) => Org + V((x0 + i) * cx, (z0 + j) * cz), p => Inside(p, -0.5) ? Lie(p) - 0.05 : Far(p), FarTint, 9f, 7f,
                        (i, j) => x0 + i >= 0 && x0 + i < 16 && z0 + j >= 0 && z0 + j < 25);
                }
            var skirt = new WildMesh();   // (under the map's edge: no slits)
            Vec2 lo = Org, hi = Org + V((NX - 1) * Cell, (NZ - 1) * Cell);
            void Edge(Vec2 a, Vec2 b, Vec2 o)
            {
                int n = (int)(Vec2.Distance(a, b) / 1.5f);
                for (int k = 0; k < n; k++)
                {
                    Vec2 p = Vec2.Lerp(a, b, (float)k / n), q = Vec2.Lerp(a, b, (k + 1f) / n);
                    skirt.Quad(L(p, -6), L(q, -6), L(q), L(p), Way(o), S.Olive, 0.2f, 0.5f);
                }
            }
            Edge(lo, V(hi.X, lo.Y), V(0, -1)); Edge(lo, V(lo.X, hi.Y), V(-1, 0)); Edge(V(hi.X, lo.Y), hi, V(1, 0));
            skirt.Commit(Root, "map skirt", false);
            // the jungle: round crowns by the thousand, palms standing out of them
            var tpl = new[]
            {
                new WildMesh().Blob(new Vector3(0, 4.5f, 0), new Vector3(5f, 5f, 5f), S.Fir, 1, 0.32f, 0.18f, 0.95f, null, 7, 4),
                new WildMesh().Blob(new Vector3(0, 4f, 0), new Vector3(5.4f, 4.2f, 5.4f), S.Olive, 2, 0.32f, 0.16f, 0.8f, null, 7, 4),
                new WildMesh().Blob(new Vector3(0, 5f, 0), new Vector3(4.2f, 5.6f, 4.2f), S.Pine, 3, 0.32f, 0.25f, 1f, null, 7, 4),
                Palm(4, 13f, 2, 6, 2),
            };
            var far = new Dictionary<(int, int), WildMesh>();
            void Tree(Vec2 p, double y, int k, float size)
            {
                var at = ((int)Math.Floor(p.X / 110.0), (int)Math.Floor(p.Y / 110.0));
                if (!far.TryGetValue(at, out var m))
                    far[at] = m = new WildMesh();
                float a = Noise(p, 38f, 9651);
                m.Add(tpl[Hs(k, 6, 9652) < 0.13f ? 3 : a < 0.4f ? 0 : a < 0.62f ? 1 : 2], Matrix4x4.TRS(U(p, y - 0.8), Quaternion.Euler(0, k * 47f, 0), Vector3.one * size));
            }
            for (int k = 0; k < 15000; k++)
            {
                double ang = k * 2.39996, rr = 105.0 + 390.0 * Math.Sqrt((k + 0.5) / 15000.0);
                var p = V(-66 + Math.Cos(ang) * rr + 9.0 * (Hs(k, 1, 9653) - 0.5), -50 + Math.Sin(ang) * rr + 9.0 * (Hs(k, 2, 9653) - 0.5));
                if (Inside(p, 2.0))
                    continue;
                double y = Far(p);
                if (y < 3.0 || Noise(p, 70f, 9654) < 0.2f)
                    continue;
                Tree(p, y, k, 0.95f + 0.75f * Hs(k, 5, 9653));
            }
            for (int k = 0; k < 2400; k++)
            {   // and inside the map, up its slopes
                var p = Org + V(Hs(k, 1, 9655) * (NX - 1) * Cell, Hs(k, 2, 9655) * 300.0);
                double y = Lie(p), d = RoadDist(p);
                bool hill = p.X < -139 && p.Y < -44 || p.Y < -176 || p.X > -36 && p.Y < -122 || p.X < -168 && p.Y < 80;
                if (!hill || d < 17.0 || y < 2.5 || Taken(p, 4.0) || HarbourTrack.FortYard.Grow(6f).HasPoint(p))
                    continue;
                Tree(p, y, k + 20000, 0.55f + 0.4f * Hs(k, 5, 9655));
            }
            foreach (var m in far.Values)
                m.Commit(Root, "jungle", false);
            // palms by the water, each its own
            var near = new WildMesh();
            for (int k = 0; k < 260; k++)
            {
                var p = Org + V(Hs(k, 1, 9656) * (NX - 1) * Cell, -130 + Hs(k, 2, 9656) * 250.0);
                double y = Lie(p), d = RoadDist(p);
                if (d < 13.0 || y < 0.3 || y > 7.0 || T.IsWater(p) || Taken(p, 3.0) || Paved(p) || InShell(p) || ShortcutDist(p) < 12.0 || p.X > -113 && p.X < -76 && p.Y < -62 || p.X > -64 && p.Y > -100)
                    continue;
                Claim(p, 2.5);
                near.Add(Palm(k, 7f + 5f * Hs(k, 3, 9656), 7), Matrix4x4.TRS(L(p, -0.2), Quaternion.Euler(0, k * 77f, 0), Vector3.one));
            }
            near.Commit(Root, "palms");
        }

        /// <summary>A coconut palm, its foot at 0: a leaning ringed trunk, a burst of drooping fronds.</summary>
        static WildMesh Palm(int seed, float tall, int parts, int fronds = 9, int segs = 3)
        {
            var m = new WildMesh();
            float lean = 1.2f + 2.2f * Hs(seed, 1, 9661);
            Vector3 P(float f) => new Vector3(lean * f * f, tall * f, 0.25f * Mathf.Sin(f * 3f));
            for (int k = 0; k < parts; k++)
                m.Limb(P((float)k / parts), P((k + 1f) / parts), 0.3f - 0.16f * k / parts, 0.24f - 0.16f * k / parts, S.Bark, 6, seed + k, 0.1f, false, 0.4f, 0.75f);
            var top = P(1f);
            for (int k = 0; k < fronds; k++)
            {
                float a = k * (6.3f / fronds) + seed, l = tall * 0.2f + 1.8f, droop = 0.45f + 0.4f * Hs(k, 2, seed);
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = new Vector3(-o.z, 0, o.x);
                Vector3 last = top;
                for (int q = 1; q <= segs; q++)
                {
                    float f = (float)q / segs, w0 = 0.55f * Mathf.Sin(Mathf.PI * (0.15f + 0.8f * (f - 1f / segs))), w1 = q == segs ? 0.05f : 0.62f * Mathf.Sin(Mathf.PI * (0.15f + 0.8f * f));
                    var next = top + o * (l * f * (1f - 0.12f * f)) + Vector3.up * (l * (0.55f * f - droop * 1.6f * f * f));
                    foreach (float s in new[] { -1f, 1f })   // (a keel: two leaves of it, hanging)
                        m.Quad(last, last + side * (s * w0) + Vector3.down * w0 * 0.5f, next + side * (s * w1) + Vector3.down * w1 * 0.5f, next, Vector3.up + side * s * 0.4f, k % 3 == 0 ? S.Olive : S.Fir, 0.45f + 0.15f * q, 0.6f + 0.13f * q);
                    last = next;
                }
            }
            for (int k = 0; k < 3 && segs > 2; k++)
                m.Blob(top + new Vector3(Mathf.Cos(k * 2f) * 0.25f, -0.25f, Mathf.Sin(k * 2f) * 0.25f), Vector3.one * 0.2f, S.Bark, k, 0f, 0.3f, 0.7f, null, 6, 4);
            return m;
        }

        // ------------------------------------------------------------------ the road

        Material _cobble = null!, _flag = null!, _dirt = null!, _slab = null!;

        void Paints()
        {
            _earth = EarthMat();
            _cobble = Plain("cove_cobble", Color.white, 0.22f);
            _cobble.SetTexture("_BaseMap", Stones("cove_cobble", 11, 16, 0.32f, new Color(0.5f, 0.45f, 0.42f), (Calm.On ? new Color(0.42f, 0.375f, 0.35f) : new Color(0.2f, 0.17f, 0.16f)), 9671));
            _flag = Plain("cove_flag", Color.white, 0.14f);
            _flag.SetTexture("_BaseMap", Stones("cove_flag", 4, 6, 0.12f, new Color(0.66f, 0.56f, 0.45f), (Calm.On ? new Color(0.55f, 0.465f, 0.375f) : new Color(0.3f, 0.24f, 0.2f)), 9672));
            _slab = Plain("cove_slab", Color.white, 0.3f);
            _slab.SetTexture("_BaseMap", Stones("cove_slab", 3, 4, 0.1f, new Color(0.45f, 0.45f, 0.42f), (Calm.On ? new Color(0.37f, 0.385f, 0.355f) : new Color(0.12f, 0.17f, 0.15f)), 9673));
            const int N = 256;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float g = 0.8f + 0.14f * Hs(x / 6, y / 6, 9674) + 0.1f * Hs(x / 2, y / 2, 9675);
                        bool stone = Hs(x / 9, y / 9, 9676) < 0.1f && (x % 9 - 4) * (x % 9 - 4) + (y % 9 - 4) * (y % 9 - 4) < 11;
                        px[y * N + x] = stone ? new Color(0.6f, 0.52f, 0.44f, 1f) : new Color(0.64f * g, 0.47f * g, 0.31f * g, 1f);
                    }
                });
            });
            _dirt = Plain("cove_dirt", Color.white, 0.03f);
            _dirt.SetTexture("_BaseMap", Picture_("cove_dirt", N, N, sheet));
        }

        /// <summary>Stones laid in rows, nx by ny to the tile, each its own tone and a little out of line, dark between.</summary>
        static Texture2D Stones(string name, int nx, int ny, float round, Color stone, Color gap, int seed)
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float fy = (y + 0.5f) / N * ny;
                        int r = (int)fy;
                        float fx = (x + 0.5f) / N * nx + (r % 2) * 0.5f + 0.25f * Hs(r, 7, seed);
                        int c = Mathf.FloorToInt(fx) % nx;
                        float u = Mathf.Abs(fx - Mathf.Floor(fx) - 0.5f) * 2f, v = Mathf.Abs(fy - r - 0.5f) * 2f;
                        float wob = 0.1f * Hs(x / 9, y / 9, seed + 1), px_ = 2f * nx / N, edge = 0.04f + 0.05f * Hs(c, r, seed + 2);
                        // (a rounded box: how deep inside it)
                        float ax = Mathf.Max(0f, u - (1f - round)) / round, ay = Mathf.Max(0f, v - (1f - round)) / round;
                        float inn = 1f - Mathf.Sqrt(ax * ax + ay * ay) - edge / round * 0.35f - wob * 0.3f;
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inn / (0.2f + px_)));
                        float tone = Calm.On ? 0.93f + 0.12f * Hs(c, r, seed + 3) + 0.04f * (Hs(x / 5, y / 5, seed + 4) - 0.5f) + 0.03f * Mathf.Clamp01(inn)
                            : 0.72f + 0.5f * Hs(c, r, seed + 3) + 0.08f * (Hs(x / 5, y / 5, seed + 4) - 0.5f) + 0.12f * Mathf.Clamp01(inn);   // (stones and joints close in tone: they're driven over)
                        var col = Color.Lerp(gap, stone * tone, k);
                        if (Hs(c, r, seed + 5) < 0.16f)
                            col = Color.Lerp(col, new Color(col.r * 1.12f, col.g * 0.96f, col.b * 0.8f), 0.8f);
                        col.a = 1f;
                        px[y * N + x] = col;
                    }
                });
            });
            return Picture_(name, N, N, sheet);
        }

        enum Bed { Cobble, Flag, Dirt, Planks, Sand, Deck, Slab }

        Bed BedAt(double s) => s < Sm(8, 0.3) ? Bed.Cobble : s < Sm(12, 0.1) ? Bed.Flag : s < Shell("cave").S0 + 13.0 ? Bed.Dirt : s < Shell("cave").S1 + 1.0 ? Bed.Planks
            : s < Shell("galleon").S0 - 1.0 ? Bed.Sand : s < Shell("galleon").S1 + 1.5 ? Bed.Deck : s < Sm(23, 0.3) ? Bed.Slab : Bed.Cobble;

        void Road()
        {
            int n = Wp.Count;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % n];
                var d = Vec2.Normalize(b - a);
                var r = new Vec2(-d.Y, d.X);
                float len = Vec2.Distance(a, b), hw = (float)W * 0.5f;
                int ns = Math.Max(1, (int)Math.Ceiling(len));
                var beds = new Dictionary<Bed, RockMesh>();
                RockMesh Of(Bed q) => beds.TryGetValue(q, out var m) ? m : beds[q] = new RockMesh();
                float Rough(Bed q) => q == Bed.Dirt || q == Bed.Sand ? 0.9f : 0.12f;
                for (int k = 0; k < ns; k++)
                {
                    float s0 = len * k / ns, s1 = len * (k + 1) / ns;
                    var bed = BedAt(T.Cum[i] + s0 + 0.01);
                    if (bed == Bed.Planks || bed == Bed.Deck)
                        continue;
                    var road = Of(bed);
                    float Edge(float s, float side) => hw + 0.15f - Rough(bed) * Noise(a + d * s + r * (side * hw), 1.3f, 9681);
                    for (int q = 0; q < 8; q++)
                    {
                        float l0 = q == 0 ? -Edge(s0, -1f) : -hw + q * hw * 0.25f, l1 = q == 7 ? Edge(s0, 1f) : -hw + (q + 1) * hw * 0.25f;
                        float m0 = q == 0 ? -Edge(s1, -1f) : l0, m1 = q == 7 ? Edge(s1, 1f) : l1;
                        road.Quad(L(a + d * s0 + r * l0, 0.06), L(a + d * s0 + r * l1, 0.06), L(a + d * s1 + r * m1, 0.06), L(a + d * s1 + r * m0, 0.06), Vector3.up, Tile(bed));
                    }
                }
                var at = BedAt(T.Cum[i] + 0.05);
                if (at != Bed.Planks && at != Bed.Deck)
                    Fan(Of(at), a, hw, 0.057, Tile(at));
                foreach (var kv in beds)
                    kv.Value.Commit(Root, "road", kv.Key == Bed.Cobble ? _cobble : kv.Key == Bed.Flag ? _flag : kv.Key == Bed.Slab ? _slab : _dirt, false);
            }
            // planks: the dock in the cave, the galleon's gun deck
            Boards(Shell("cave").S0 + 13.0, Shell("cave").S1 + 1.2, -8.6, 7.0, S.Plank, 0.3f);
            Boards(Shell("galleon").S0 - 7.0, Shell("galleon").S1 + 1.6, -11.6, 11.6, S.Plank, 0.42f);
            // the beach: old boards thrown down over the sand
            var m2 = new WildMesh();
            for (double s = Shell("cave").S1 + 2.0; s < Shell("galleon").S0 - 7.0; s += 0.95)
            {
                int k = (int)(s * 10);
                float off = 1.4f * (Hs(k, 1, 9682) - 0.5f), sk = 0.35f * (Hs(k, 2, 9682) - 0.5f), t = (Calm.On ? 0.48f : 0.35f) + (Calm.On ? 0.1f : 0.35f) * Hs(k, 3, 9682);
                foreach (float h in new[] { -1f, 1f })
                {
                    if (Hs(k, 4 + (int)h, 9682) < 0.2f)
                        continue;
                    float l0 = off + h * 0.15f, l1 = off + h * (4.2f + 0.9f * Hs(k, 7 + (int)h, 9682));
                    m2.Quad(L(Q(s - 0.3, l0), 0.085), L(Q(s + 0.35, l0), 0.085), L(Q(s + 0.35 + sk, l1), 0.085), L(Q(s - 0.3 + sk, l1), 0.085), Vector3.up, S.Plank, t, t + 0.15f, 0f, 4f);
                }
            }
            m2.Commit(Root, "beach boards", false);
            // kerbstones along the cobbles, the flags and the causeway
            var kerb = new WildMesh();
            for (int i = 0; i < n; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % n], d = Vec2.Normalize(b - a), r = new Vec2(-d.Y, d.X);
                float len = Vec2.Distance(a, b);
                for (float s = 0.5f; s < len - 0.4f; s += 1.05f)
                {
                    var bed = BedAt(T.Cum[i] + s);
                    if (bed != Bed.Cobble && bed != Bed.Slab)
                        continue;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var p = a + d * s + r * (side * ((float)W * 0.5f + 0.22f));
                        if (RoadDist(p) < W * 0.5 + 0.12 || ShortcutDist(p) < 3.0)
                            continue;
                        kerb.At = Matrix4x4.TRS(L(p, 0.05), Along(d), Vector3.one);
                        kerb.Box(Vector3.zero, new Vector3(0.36f, 0.09f, 1.04f), S.Rock, null, (Calm.On ? 0.7f : 0.62f) + (Calm.On ? 0.1f : 0.3f) * Hs((int)(s * 3), i, 9683));
                    }
                }
            }
            kerb.Commit(Root, "kerbs", false);
        }

        static float Tile(Bed b) => b == Bed.Cobble ? 5f : b == Bed.Slab ? 7f : 6f;

        /// <summary>Boards laid across the way from s0 to s1, from lat a to lat b (each three widths long, with their gaps).</summary>
        void Boards(double s0, double s1, double a, double b, S strip, float tone)
        {
            const float Wide = 0.46f;
            var m = new WildMesh();
            int n = (int)((s1 - s0) / Wide), parts = 0;
            for (int k = 0; k < n; k++)
            {
                double s = s0 + Wide * k;
                float cut = Mathf.Lerp((float)a, (float)b, 0.25f + 0.5f * Hs(k, 1, 9684));
                foreach (var (l0, l1, q) in new[] { ((float)a, cut - 0.02f, 0), (cut + 0.02f, (float)b, 1) })
                {
                    float t = (Calm.On ? tone + 0.1f + 0.12f * Hs(k, q + 2, 9684) : tone + 0.32f * Hs(k, q + 2, 9684));
                    const int Bits = 4;
                    for (int j = 0; j < Bits; j++)
                    {
                        float x0 = Mathf.Lerp(l0, l1, (float)j / Bits), x1 = Mathf.Lerp(l0, l1, (j + 1f) / Bits);
                        m.Quad(L(Q(s, x0, 4.0), 0.07), L(Q(s, x1, 4.0), 0.07), L(Q(s + Wide - 0.05, x1, 4.0), 0.07), L(Q(s + Wide - 0.05, x0, 4.0), 0.07), Vector3.up, strip, t, t + 0.1f, x0, x1);
                    }
                }
                for (int j = 0; j < 10; j++)
                {
                    double x0 = GdMath.Lerp(a, b, j / 10.0), x1 = GdMath.Lerp(a, b, (j + 1) / 10.0);
                    m.Quad(L(Q(s - 0.02, x0, 4.0), 0.06), L(Q(s - 0.02, x1, 4.0), 0.06), L(Q(s + Wide, x1, 4.0), 0.06), L(Q(s + Wide, x0, 4.0), 0.06), Vector3.up, S.Tar, 0.05f, 0.05f);
                }
                if (++parts == 40)   // (pieces: eight lamps each)
                {
                    m.Commit(Root, "boards", false);
                    m = new WildMesh();
                    parts = 0;
                }
            }
            m.Commit(Root, "boards", false);
        }

        void Fan(RockMesh m, Vec2 c, float r, double lift, float tile, int rings = 4)
        {
            const int N = 24;
            Vector3 At(int i, int k) => L(c + V(Math.Cos(i * Math.PI * 2 / N), Math.Sin(i * Math.PI * 2 / N)) * (r * k / rings), lift);
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < N; i++)
                    m.Quad(At(i, k), At(i + 1, k), At(i + 1, k + 1), At(i, k + 1), Vector3.up, tile);
        }

        /// <summary>Is p on the harbour's paving: the quay, the market, the foot of the street?</summary>
        bool Paved(Vec2 p) => p.X > -10.2 && p.X < 27 && p.Y > -78 && p.Y < 108 && p.Y < 100 + 0.4 * p.X || p.X > -20 && p.X <= -10.2 && p.Y > -78 && p.Y < -64;

        /// <summary>The stone either side of the road where it's a street, the fort's or the causeway: out to the walls.</summary>
        void Verges_()
        {
            var sheets = new Dictionary<(Bed, int), RockMesh>();
            for (double s = Sm(1, 0.6); s < Sm(23, 0.9); s += 1.5)
            {
                var bed = BedAt(s);
                if (bed != Bed.Cobble && bed != Bed.Flag && bed != Bed.Slab)
                    continue;
                var key = (bed, (int)(s / 45.0));
                if (!sheets.TryGetValue(key, out var m))
                    sheets[key] = m = new RockMesh();
                foreach (double side in new[] { -1.0, 1.0 })
                    for (int q = 0; q < 4; q++)
                    {
                        double l0 = 5.3 + 1.2 * q, l1 = l0 + 1.2;
                        Vec2 a = Q(s, side * l0, 2.5), b = Q(s + 1.5, side * l0, 2.5), c = Q(s + 1.5, side * l1, 2.5), d = Q(s, side * l1, 2.5), mid = (a + c) * 0.5f;
                        if (Paved(mid) || RoadDist(mid) < 5.1 || ShortcutDist(mid) < 3.0 || Lie(mid) < -0.3 || Vec2.Distance(a, b) < 0.15f || Vec2.Dot(b - a, Going(s, 2.5)) < 0f)
                            continue;
                        m.Quad(L(a, 0.036), L(b, 0.036), L(c, 0.036), L(d, 0.036), Vector3.up, 6f);
                    }
            }
            foreach (var kv in sheets)
                kv.Value.Commit(Root, "verge", kv.Key.Item1 == Bed.Slab ? _slab : _flag, false);
        }

        void Paving()
        {
            for (int bz = 0; bz < 7; bz++)
            {
                var m = new RockMesh();
                for (int iz = 0; iz < 20; iz++)
                    for (int ix = 0; ix < 28; ix++)
                    {   // (on the land's own half cells, so it lies flat on it)
                        var p = Org + V(((-20 - Org.X) / Cell + ix * 0.5 + 0.0) * Cell, 0);
                        double x = Math.Floor((-21.0 - Org.X) / Cell) * Cell + Org.X + ix * 1.8, z = -78 + (bz * 20 + iz) * 1.35;
                        Vec2 a = V(x, z), b = V(x + 1.8, z), c = V(x + 1.8, z + 1.35), d = V(x, z + 1.35), mid = (a + c) * 0.5f;
                        if (!Paved(mid) || RoadDist(mid) < W * 0.5 - 0.9 || T.IsWater(mid) || Lie(mid) < -0.05)
                            continue;
                        m.Quad(L(a, 0.03), L(b, 0.03), L(c, 0.03), L(d, 0.03), Vector3.up, 6f);
                    }
                m.Commit(Root, "paving", _flag, false);
            }
        }
    }
}
