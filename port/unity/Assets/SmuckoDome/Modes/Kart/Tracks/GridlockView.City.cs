using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Gridlock's towers. <see cref="Towers"/> packs them along both sides of every street and fills the blocks behind (from the
    /// course alone: the same on every peer; each is one solid box). <see cref="CityLooks"/> draws them, all the towers of
    /// one style within a block as one mesh: a shopfront, floors of windows (some lit), setbacks, cornices, what's on the roofs.
    /// </summary>
    public sealed partial class GridlockView
    {
        /// <summary>From the road's middle to the fronts: the road, CLEAR, and a little more pavement.</summary>
        const double Front = 8.3;

        /// <summary>One tower: C its middle, X along its front, Z out of its front (to the street).</summary>
        sealed class Tower
        {
            public Vec2 C, X, Z;
            public double Wide, Deep, High;
            public int Style, Seed;
            /// <summary>On a street (0) or filling in behind (1).</summary>
            public int Row;
            /// <summary>The road's piece it stands on; its shop front from the sign kit (-1: painted on); Bare: a sign hangs on it.</summary>
            public int Seg = -1, Front = -1;
            public bool Bare;
        }

        readonly List<Tower> _towers = new List<Tower>();
        /// <summary>The road's middle at street level, every half metre (what the towers keep clear of), and how clear.</summary>
        readonly Dictionary<(int, int), List<(Vec2 P, double Clear)>> _keep = new Dictionary<(int, int), List<(Vec2, double)>>();
        const double KeepCell = 12.0, KeepMax = 10.0;

        void Keep(Vec2 p, double clear)
        {
            var key = ((int)Math.Floor(p.X / KeepCell), (int)Math.Floor(p.Y / KeepCell));
            if (!_keep.TryGetValue(key, out var l))
                _keep[key] = l = new List<(Vec2, double)>();
            l.Add((p, clear));
        }

        static double RectDist(Tower t, Vec2 p)
        {
            var r = p - t.C;
            double x = Math.Abs(Vec2.Dot(r, t.X)) - t.Wide * 0.5, z = Math.Abs(Vec2.Dot(r, t.Z)) - t.Deep * 0.5;
            return Math.Sqrt(Math.Max(x, 0.0) * Math.Max(x, 0.0) + Math.Max(z, 0.0) * Math.Max(z, 0.0));
        }

        static bool Overlap(Tower a, Tower b)
        {
            var d = b.C - a.C;
            foreach (var n in new[] { a.X, a.Z, b.X, b.Z })
            {
                double ra = Math.Abs(Vec2.Dot(a.X, n)) * a.Wide * 0.5 + Math.Abs(Vec2.Dot(a.Z, n)) * a.Deep * 0.5;
                double rb = Math.Abs(Vec2.Dot(b.X, n)) * b.Wide * 0.5 + Math.Abs(Vec2.Dot(b.Z, n)) * b.Deep * 0.5;
                if (Math.Abs(Vec2.Dot(d, n)) > ra + rb - 0.02)
                    return false;
            }
            return true;
        }

        bool Fits(Tower t)
        {
            double reach = Math.Sqrt(t.Wide * t.Wide + t.Deep * t.Deep) * 0.5;
            int x0 = (int)Math.Floor((t.C.X - reach - KeepMax) / KeepCell), x1 = (int)Math.Floor((t.C.X + reach + KeepMax) / KeepCell);
            int z0 = (int)Math.Floor((t.C.Y - reach - KeepMax) / KeepCell), z1 = (int)Math.Floor((t.C.Y + reach + KeepMax) / KeepCell);
            for (int i = x0; i <= x1; i++)
                for (int j = z0; j <= z1; j++)
                    if (_keep.TryGetValue((i, j), out var near))
                        foreach (var (p, clear) in near)
                            if (RectDist(t, p) < clear)
                                return false;
            foreach (var r in new[] { T.Rooms[0].Floor.Grow(1.2f), AlleyTrack.Site.Grow(1.5f) })
                if (Overlap(t, new Tower { C = r.GetCenter(), X = V(1, 0), Z = V(0, 1), Wide = r.Size.X, Deep = r.Size.Y }))
                    return false;
            return !_towers.Exists(o => Vec2.Distance(o.C, t.C) < 60f && Overlap(o, t));
        }

        void Towers()
        {
            for (double s = 0.0; s < T.LapLen; s += 0.5)
            {
                var (dip, at) = T.DipAt(T.AtLap(s));
                if (dip == null)
                    Keep(T.AtLap(s), Front - 0.05);
                else if (!dip.RoofedAt(at))
                    Keep(T.AtLap(s), dip.HalfW + CutWall + 0.6);
            }
            foreach (var sc in T.Shortcuts)
                for (int i = 0; i < sc.Pts.Count - 1; i++)
                    for (float u = 0f; u <= 1f; u += 0.1f)
                        Keep(Vec2.Lerp(sc.Pts[i], sc.Pts[i + 1], u), sc.W * 0.5 + 3.5);
            // (a taxi waits in the mouth of an alley, the truck in its yard)
            foreach (var h in T.Hazards)
                if (h.Sway)
                    for (float u = -0.35f; u <= 1f; u += 0.1f)
                        Keep(Vec2.Lerp(h.A, h.B, u), h.R + 1.2);
            int n = Wp.Count, seed = 0;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % n];
                if (T.DipAt((a + b) * 0.5f).Dip is KartDip under && under.RoofedAt((T.Cum[i] + T.Cum[i + 1]) * 0.5))
                    continue;
                var d = Vec2.Normalize(b - a);
                double len = Vec2.Distance(a, b);
                bool ramp = T.DipAt((a + b) * 0.5f).Dip != null;
                foreach (float side in new[] { -1f, 1f })
                {
                    var r = new Vec2(-d.Y, d.X) * side;
                    double off = ramp ? T.Dips[0].HalfW + CutWall + 0.7 : Front;
                    for (double s = -14.0; s < len + 14.0;)
                    {
                        seed++;
                        double wide = 9.0 + 8.0 * RockMesh.Hash(seed, 1, 8001), deep = 13.0 + 6.0 * RockMesh.Hash(seed, 2, 8001);
                        Tower? got = null;
                        foreach (var (fw, fd) in new[] { (1.0, 1.0), (1.0, 0.7), (0.7, 1.0), (0.7, 0.6), (0.45, 0.7), (0.45, 0.4) })
                        {
                            double w = wide * fw, dp = deep * fd;
                            var t = new Tower { X = d, Z = -r, Wide = w, Deep = dp, Seed = seed, C = a + d * (float)(s + w * 0.5) + r * (float)(off + dp * 0.5) };
                            if (!Fits(t))
                                continue;
                            got = t;
                            break;
                        }
                        if (got == null)
                        {
                            s += 1.5;
                            continue;
                        }
                        Dress(got, i);
                        _towers.Add(got);
                        s += got.Wide + (RockMesh.Hash(seed, 3, 8001) < 0.12f ? 2.6 : 0.0);   // (an alley now and then)
                    }
                }
            }
            SideEnds();
            // the blocks behind
            var e = K.Extent().Grow(62f);
            for (double x = e.Position.X; x < e.End.X; x += 19.0)
                for (double z = e.Position.Y; z < e.End.Y; z += 19.0)
                {
                    seed++;
                    foreach (double w in new[] { 17.0, 12.0, 8.0 })
                    {
                        var t = new Tower { X = V(1, 0), Z = V(0, 1), Wide = w, Deep = w, Seed = seed, Row = 1, C = V(x + 9.5, z + 9.5) };
                        if (!Fits(t))
                            continue;
                        Dress(t, -1);
                        t.High += 18.0;
                        _towers.Add(t);
                        break;
                    }
                }
            foreach (var t in _towers)
                Collider(V3(t.Wide, t.High, t.Deep), W3(t.C, t.High * 0.5), YawDeg(t.Z));
        }

        /// <summary>A tower's height and style: giants on the avenue and round the hotel, old brick walk-ups on the way home.</summary>
        void Dress(Tower t, int seg)
        {
            float h = RockMesh.Hash(t.Seed, 4, 8001), k = RockMesh.Hash(t.Seed, 5, 8001);
            t.Seg = seg;
            bool home = seg >= 26 && seg <= 31, low = seg >= 16 && seg <= 22;
            t.High = home ? 17.5 + 21.0 * h : low ? 21.0 + 35.0 * h : 49.0 + 66.0 * h;
            t.High = Math.Round(t.High / Storey) * Storey + ShopH;
            if (t.Wide < 6.0 || t.Deep < 6.0)
                t.High = Math.Min(t.High, 38.5 + ShopH);
            t.Style = home || low ? (k < 0.45f ? 0 : k < 0.8f ? 1 : 4) : k < 0.17f ? 0 : k < 0.34f ? 1 : k < 0.6f ? 2 : k < 0.82f ? 3 : 4;
        }

        // ------------------------------------------------------------------ the looks

        /// <summary>A storey, a window's bay and the shopfront's height; a texture is 8 bays by 8 storeys.</summary>
        const double Storey = 3.5, Bay = 3.0, ShopH = 4.6;
        const int Styles = 5;

        Material _asphalt = null!, _yellow = null!, _paint = null!, _kerb = null!, _stone = null!, _iron = null!, _roof = null!, _shop = null!, _brass = null!, _lamp = null!, _timber = null!;
        readonly Material[] _wall = new Material[Styles];

        static Material Paint(string name, Color c, float smooth = 0.12f, float metal = 0f)
        {
            var m = Mats.Lit(c, name);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        static Material Skin(string surface, Color tint, string name, Color plain, float smooth = 0.12f)
        {
            var src = Dress_(surface);
            if (src == null)
                return Paint(name, plain, smooth);
            var m = new Material(src) { name = name };
            m.SetColor("_BaseColor", tint);
            return m;
        }

        static Material? Dress_(string surface) => SmuckoDome.Game.World.Dress.Surface(surface);

        void CityMaterials()
        {
            _asphalt = Skin("asphalt", new Color(1.55f, 1.6f, 1.45f), "city_asphalt", new Color(0.13f, 0.13f, 0.15f), 0.35f);
            _yellow = Paint("city_yellow", new Color(0.85f, 0.6f, 0.1f));
            _paint = Paint("city_paint", new Color(0.8f, 0.78f, 0.74f));
            _kerb = Paint("city_kerb", new Color(0.52f, 0.5f, 0.5f));
            _stone = Paint("city_stone", new Color(0.62f, 0.54f, 0.46f));
            _iron = Paint("city_iron", new Color(0.09f, 0.1f, 0.12f), 0.35f, 0.3f);
            _roof = Paint("city_roof", new Color(0.2f, 0.18f, 0.2f));
            _brass = Paint("city_brass", new Color(0.8f, 0.55f, 0.2f), 0.6f, 0.6f);
            _timber = Paint("city_timber", new Color(0.34f, 0.2f, 0.12f));
            _hole = Paint("city_hole", Color.black, 0f);
            _lamp = Mats.Glowing(new Color(0.9f, 0.75f, 0.5f), new Color(2.6f, 1.8f, 0.9f), "city_lamp");
            for (int k = 0; k < Styles; k++)
            {
                var (face, glow) = Facade(k);
                _wall[k] = Lit("city_wall_" + k, face, glow, k == 3 ? 0.75f : 0.15f);
            }
            var (sf, sg) = Shopfront();
            _shop = Lit("city_shop", sf, sg, 0.3f);
        }

        static Material Lit(string name, Texture2D face, Texture2D glow, float smooth)
        {
            var m = Mats.Glowing(Color.white, Color.white * 1.5f, name);
            m.SetTexture("_BaseMap", face);
            m.SetTexture("_EmissionMap", glow);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// <summary>Eight bays by eight storeys of a style's wall: 0 red brick, 1 brown stone, 2 pale stone piers, 3 glass, 4 concrete. A third
        /// of its windows are lit (the second texture).</summary>
        static (Texture2D Face, Texture2D Glow) Facade(int style)
        {
            const int N = 512, C = N / 8;
            var sheet = new Pics.Sheet<Color>(N * N, (px, gl) =>
            {
                var walls = new[] { new Color(0.5f, 0.21f, 0.15f), new Color(0.44f, 0.31f, 0.24f), new Color(0.7f, 0.62f, 0.52f), new Color(0.2f, 0.27f, 0.35f), new Color(0.48f, 0.46f, 0.46f) };
                var lits = new[] { new Color(1f, 0.72f, 0.35f), new Color(1f, 0.83f, 0.55f), new Color(1f, 0.6f, 0.25f), new Color(0.75f, 0.88f, 1f) };
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int bx = x / C, by = y / C;
                        float u = (x % C + 0.5f) / C, v = (y % C + 0.5f) / C;
                        var c = walls[style] * (0.86f + 0.2f * RockMesh.Hash(x / 3, y / 3, 8011 + style));
                        if (style <= 1)
                        {   // courses of brick
                            int row = y / 4;
                            if (y % 4 == 0 || (x + row % 2 * 5) % 10 == 0)
                                c *= 0.72f;
                            else
                                c *= 0.9f + 0.22f * RockMesh.Hash((x + row % 2 * 5) / 10, row, 8012);
                        }
                        // the window: its half width, foot and head
                        float hw = style == 3 ? 0.46f : style == 2 ? 0.27f : style == 4 ? 0.38f : 0.24f, lo = style == 3 ? 0.1f : 0.24f, hi = style == 3 ? 0.97f : style == 4 ? 0.74f : 0.82f;
                        float du = Mathf.Abs(u - 0.5f);
                        bool glass = du < hw && v > lo && v < hi;
                        if (style == 2 && du > 0.38f)
                            c *= 1.16f;   // (the piers)
                        if (style <= 2 && !glass && du < hw + 0.07f && (v > hi && v < hi + 0.1f || v < lo && v > lo - 0.07f))
                            c = new Color(0.72f, 0.65f, 0.56f);   // (lintel and sill)
                        var g = Color.black;
                        if (glass)
                        {
                            bool bar = style == 3 ? du > hw - 0.02f : du > hw - 0.035f || Mathf.Abs(v - (lo + hi) * 0.5f) < 0.022f || style == 4 && du < 0.02f;
                            float r = RockMesh.Hash(bx, by, 8020 + style);
                            bool on = r < (style == 3 ? 0.42f : 0.34f);
                            c = bar ? new Color(0.16f, 0.14f, 0.14f) : Color.Lerp(new Color(0.1f, 0.13f, 0.2f), new Color(0.45f, 0.36f, 0.4f), v * 0.8f);
                            if (on && !bar)
                            {
                                var l = lits[(int)(RockMesh.Hash(bx, by, 8030 + style) * 3.99f)];
                                float shade = 0.65f + 0.35f * v;
                                if (style != 3 && RockMesh.Hash(bx, by, 8040) < 0.5f && du > hw * 0.55f)
                                    shade *= 0.5f;   // (curtains)
                                g = l * (shade * (0.55f + 0.6f * RockMesh.Hash(bx, by, 8050)));
                                c = l * 0.45f;
                            }
                        }
                        c.a = g.a = 1f;
                        px[y * N + x] = c;
                        gl[y * N + x] = g;
                    }
                });
            }, out var glow);
            return (Tex("city_face_" + style, N, N, sheet), Tex("city_glow_" + style, N, N, glow));
        }

        /// <summary>Four shopfronts, 24 m by 4.6: lit windows with things in them, a rolled-down shutter, doors. No words.</summary>
        // LARGE: a row of lit panes between black posts, right beside the pavement
        static (Texture2D Face, Texture2D Glow) Shopfront()
        {
            const int NX = 1024, NY = 256, C = NX / 4;
            var sheet = new Pics.Sheet<Color>(NX * NY, (px, gl) =>
            {
                var frames = new[] { new Color(0.12f, 0.26f, 0.2f), new Color(0.4f, 0.1f, 0.1f), new Color(0.14f, 0.16f, 0.3f), new Color(0.32f, 0.2f, 0.1f) };
                var glows = new[] { new Color(1f, 0.78f, 0.45f), new Color(1f, 0.62f, 0.3f), new Color(0.7f, 0.9f, 1f), new Color(1f, 0.85f, 0.6f) };
                Pics.Rows(NY, y =>
                {
                    for (int x = 0; x < NX; x++)
                    {
                        int k = x / C;
                        float u = (x % C + 0.5f) / C, v = (y + 0.5f) / NY;
                        var c = (Calm.On ? Color.Lerp(frames[k], new Color(0.52f, 0.43f, 0.32f), 0.5f) * (0.9f + 0.15f * RockMesh.Hash(x / 4, y / 4, 8060)) : frames[k] * (0.9f + 0.15f * RockMesh.Hash(x / 4, y / 4, 8060)));   // (posts and glass close in tone: a row of them goes by right beside the road)
                        var g = Color.black;
                        bool door = u > 0.42f && u < 0.58f && v < 0.66f, pane = v > 0.17f && v < 0.68f && (u > 0.05f && u < 0.39f || u > 0.61f && u < 0.95f);
                        if (u < 0.02f || u > 0.98f)
                            c = new Color(0.45f, 0.4f, 0.36f);
                        else if (k == 1 && v < 0.7f)
                            c = new Color(0.42f, 0.42f, 0.44f) * (0.65f + 0.35f * Mathf.Abs(Mathf.Sin(v * 90f)));   // (a shutter)
                        else if (door || pane)
                        {
                            float w = door ? (u - 0.42f) / 0.16f : Mathf.Repeat((u - 0.05f) * 8f, 1f);
                            g = glows[k] * (0.55f + 0.5f * v) * (door ? (Calm.On ? 0.4f : 0.6f) : (Calm.On ? 0.5f : 0.95f));
                            // things on shelves against the light: round and square, some gone
                            if (pane)
                            {
                                float qx = u * 30f, qy = (v - 0.17f) * 11f;
                                int cx = (int)qx, cy = (int)qy;
                                float px0 = qx - cx - 0.5f, py0 = qy - cy, kind = RockMesh.Hash(cx + k * 40, cy, 8061);
                                if (py0 < 0.1f && cy < 4)
                                    g *= 0.4f;
                                else if (cy < 3 && kind > 0.3f && (kind > 0.65f ? px0 * px0 + (py0 - 0.42f) * (py0 - 0.42f) * 0.7f < 0.1f : Mathf.Abs(px0) < 0.28f && py0 < 0.35f + kind))
                                    g = Color.Lerp(g * 0.3f, new Color(kind, 0.35f, 1f - kind) * 0.5f, 0.5f);
                            }
                            if (w < 0.05f || w > 0.95f && door)
                                g = Calm.On ? g * 0.6f : Color.black;
                            c = g * 0.5f + (Calm.On ? new Color(0.12f, 0.11f, 0.1f) : new Color(0.05f, 0.05f, 0.06f));
                        }
                        else if (v > 0.72f && v < 0.92f)
                            c = Color.Lerp(frames[k], Color.white, 0.12f);   // (the blank board: the sign kit's place)
                        c.a = g.a = 1f;
                        px[y * NX + x] = c;
                        gl[y * NX + x] = g;
                    }
                });
            }, out var glow);
            return (Tex("city_shops", NX, NY, sheet), Tex("city_shops_glow", NX, NY, glow));
        }

        static Texture2D Tex(string name, int w, int h, Pics.Sheet<Color> px)
            => Pics.Of(name, w, h, px, TextureWrapMode.Repeat, 8);

        /// <summary>A flat face with its own texture corners: a (u0, v0), b (u1, v0), c (u1, v1), d (u0, v1), seen from n's side.</summary>
        static void Face(RockMesh m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float u0, float v0, float u1, float v1)
        {
            n.Normalize();
            int i = m.Vertex(a, n, new Vector2(u0, v0), 1f);
            m.Vertex(b, n, new Vector2(u1, v0), 1f);
            m.Vertex(c, n, new Vector2(u1, v1), 1f);
            m.Vertex(d, n, new Vector2(u0, v1), 1f);
            bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f;
            m.Index(i, ok ? i + 1 : i + 2, ok ? i + 2 : i + 1);
            m.Index(i, ok ? i + 2 : i + 3, ok ? i + 3 : i + 2);
        }

        /// <summary>The meshes in the making, by material and block.</summary>
        readonly Dictionary<(Material, int, int), RockMesh> _blocks = new Dictionary<(Material, int, int), RockMesh>();

        RockMesh Batch(Material mat, Vec2 p)
        {
            var key = (mat, (int)Math.Floor(p.X / 48.0), (int)Math.Floor(p.Y / 48.0));
            if (!_blocks.TryGetValue(key, out var m))
                _blocks[key] = m = new RockMesh();
            return m;
        }

        void FlushBlocks(string name, bool shadow = true)
        {
            foreach (var kv in _blocks)
                kv.Value.Commit(Root, name, kv.Key.Item1, shadow);
            _blocks.Clear();
        }

        /// <summary>Four walls of whole bays and storeys, y0 up to y1, in material mat.</summary>
        void Shaft(Tower t, Material mat, double wide, double deep, double y0, double y1, double high, int off)
        {
            var m = Batch(mat, t.C);
            foreach (var (n, x, len, half) in new[] { (t.Z, t.X, wide, deep), (-t.Z, -t.X, wide, deep), (t.X, -t.Z, deep, wide), (-t.X, t.Z, deep, wide) })
            {
                Vec2 a = t.C + n * (float)(half * 0.5) - x * (float)(len * 0.5), b = a + x * (float)len;
                float bays = Math.Max(1, (int)Math.Round(len / Bay)) / 8f, u = off % 8 / 8f, v = off / 8 % 8 / 8f;
                Face(m, U(a, y0), U(b, y0), U(b, y1), U(a, y1), U(n) - U(Vec2.Zero), u, v, u + bays, v + (float)((y1 - y0) / high));
            }
        }

        void Slab(Tower t, Material mat, double wide, double deep, double y0, double y1)
            => Bar(Batch(mat, t.C), t.C - t.X * (float)(wide * 0.5), t.C + t.X * (float)(wide * 0.5), (float)deep, y0, y1, 4f);

        void CityLooks()
        {
            foreach (var t in _towers)
            {
                int off = (int)(RockMesh.Hash(t.Seed, 6, 8001) * 63.9f);
                var stone = t.Style == 3 || t.Style == 4 ? _kerb : _stone;
                // (a real shop front takes its own depth out of the ground floor)
                double shy = t.Front >= 0 ? 2.0 * SmuckoDome.Game.World.Signs.SignKit.FrontD - 0.06 : 0.0;
                Shaft(t, t.Row == 0 ? _shop : _wall[t.Style], t.Wide, t.Deep - shy, 0.0, ShopH, t.Row == 0 ? ShopH : Storey * 8.0, t.Row == 0 ? off % 8 : off);
                Slab(t, stone, t.Wide + 0.5, t.Deep + 0.5, ShopH - 0.15, ShopH + 0.25);
                double y = ShopH, w = t.Wide, d = t.Deep;
                // the tall ones step in twice
                bool steps = t.High > 60.0 && t.Style != 3 && w > 9.0 && d > 9.0;
                foreach (double part in steps ? new[] { 0.55, 0.82, 1.0 } : new[] { 1.0 })
                {
                    double y1 = ShopH + Math.Round((t.High - ShopH) * part / Storey) * Storey;
                    Shaft(t, _wall[t.Style], w, d, y, y1, Storey * 8.0, off);
                    Slab(t, stone, w + 0.7, d + 0.7, y1 - 0.2, y1 + 0.6);
                    y = y1;
                    w *= 0.78;
                    d *= 0.78;
                }
                w /= 0.78;
                d /= 0.78;
                Slab(t, _roof, w - 0.6, d - 0.6, y + 0.5, y + 0.68);
                Roof(t, w, d, y + 0.6);
            }
            FlushBlocks("towers");
        }

        /// <summary>A water tower on legs, a hut, an aerial.</summary>
        void Roof(Tower t, double w, double d, double y)
        {
            float k = RockMesh.Hash(t.Seed, 7, 8001);
            if (w > 7.0 && d > 7.0)
                Bar(Batch(_kerb, t.C), t.C - t.X * 1.6f + t.Z * (float)(d * 0.2), t.C + t.X * 1.6f + t.Z * (float)(d * 0.2), 3f, y, y + 2.8);
            if (t.Style <= 1 && k < 0.75f && w > 6.0 && d > 6.0)
            {
                var c = t.C - t.Z * (float)(d * 0.14) + t.X * (float)(w * 0.18);
                foreach (var (a, b) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                    Bar(Batch(_iron, t.C), c + V(a, b) * 1.1f - V(0.1, 0), c + V(a, b) * 1.1f + V(0.1, 0), 0.2f, y, y + 3.0);
                Batch(_timber, t.C).Butte(U(c, y + 3.0), 1.7f, 1.7f, 3.4f, 0f, 8070, 12, 0.96f);
                Batch(_roof, t.C).Spike(U(c, y + 6.3), 2.1f, 1.9f, 8071, 12);
            }
            else if (t.High > 70.0 && k > 0.45f)
                Batch(_iron, t.C).Spike(U(t.C, y), 0.5f, 14f, 8072, 5);
        }
    }
}
