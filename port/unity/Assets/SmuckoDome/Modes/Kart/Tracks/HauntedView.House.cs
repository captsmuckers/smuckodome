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
    /// The manor's rooms, on a giant's scale: ceilings of 24 to 28 m, and in each room a few huge things to steer by (the hall's clock
    /// and staircase, the ballroom's organ, the conservatory's plants and fountain, the library's bookcases). Walls, floors
    /// and ceilings are made in pieces of 8 m or so, each lit by the lamps nearest it (at most eight lights reach one object). The big pieces
    /// that a kart could drive into are solid, on every peer (<see cref="Giants"/>).
    /// </summary>
    public sealed partial class HauntedView
    {
        const float Pane = 8f;
        Material _wood = null!, _panel = null!, _gold = null!, _iron = null!, _marble = null!, _dark = null!, _brick = null!, _glass = null!, _window = null!, _carpet = null!, _carpetEdge = null!, _leaf = null!, _flesh = null!, _books = null!;

        /// <summary>A lamp of the house's: the witching hour turns its colour (<see cref="HouseLight"/>).</summary>
        readonly List<(Light L, Color C, float I, float Ph)> _lamps = new List<(Light, Color, float, float)>();

        /// <summary>A light counted with the kit's (its limit is for the whole track).</summary>
        void HouseLight(Vec2 p, double y, Rgba c, double range, double energy)
        {
            if (!Draws)
                return;
            if (Lights.Omni(Root, W3(p, y), c, range * 1.15, energy * 2.2) is Light l)
                _lamps.Add((l, l.color, l.intensity, p.X * 1.7f + p.Y));
        }

        Material Paper(string surface, Color tint, string name, Color plain, float smooth = 0.15f)
        {
            var src = Dress.Surface(surface);
            var m = src != null ? new Material(src) { name = name } : Mats.Lit(plain, name);
            if (src != null)
                m.SetColor("_BaseColor", tint);
            else
                m.SetFloat("_Smoothness", smooth);
            return m;
        }

        void HouseMaterials()
        {
            _wood = Paper("lounge_floor", new Color(0.95f, 0.66f, 0.48f), "manor_wood", new Color(0.24f, 0.13f, 0.09f), 0.35f);
            _panel = Paper("lounge_baseboard", new Color(0.9f, 0.62f, 0.48f), "manor_panel", new Color(0.2f, 0.11f, 0.08f), 0.3f);
            _gold = Mats.Lit(new Color(0.72f, 0.52f, 0.2f), "manor_gold");
            _gold.SetFloat("_Metallic", 0.6f);
            _gold.SetFloat("_Smoothness", 0.6f);
            _iron = Mats.Lit(new Color(0.09f, 0.13f, 0.13f), "manor_iron");
            _marble = Rock(new Color(0.86f, 0.8f, 0.74f), "manor_marble", 0.55f);
            _dark = Rock(new Color(0.16f, 0.13f, 0.17f), "manor_dark", 0.5f);
            _brick = Rock(new Color(0.55f, 0.48f, 0.62f), "manor_stone");
            _glass = Mats.Unlit(new Color(0.2f, 0.42f, 0.5f, 0.3f), "manor_glass", true);
            _window = Mats.Glowing(new Color(0.08f, 0.13f, 0.24f), new Color(0.1f, 0.2f, 0.42f), "manor_window");
            _carpet = Mats.Glowing(new Color(0.42f, 0.05f, 0.08f), Color.black, "manor_carpet");
            _carpet.SetFloat("_Smoothness", 0.05f);
            _carpetEdge = Mats.Glowing(new Color(0.75f, 0.55f, 0.2f), new Color(0.22f, 0.15f, 0.04f), "manor_carpet_edge");
            _leaf = Mats.Lit(new Color(0.16f, 0.42f, 0.17f), "manor_leaf");
            _flesh = Mats.Lit(new Color(0.55f, 0.12f, 0.3f), "manor_flower");
            _books = Mats.Lit(Color.white, "manor_books");
            _books.SetTexture("_BaseMap", BookSpines());
            _books.SetFloat("_Smoothness", 0.2f);
            foreach (var m in new[] { _wood, _panel, _marble, _dark })   // (matt: all there is to reflect is the night sky, and it made the floors blue)
                m.SetFloat("_Smoothness", 0.1f);
        }

        /// <summary>A texture of shelves full of books, 8 m to a repeat: four shelves of giant spines.</summary>
        static Texture2D BookSpines()
        {
            const int N = 512, Shelf = 128;
            var sheet = new Pics.Sheet<Color32>(N * N, px =>
            {
                Color[] kinds = { new Color(0.45f, 0.1f, 0.1f), new Color(0.12f, 0.26f, 0.2f), new Color(0.13f, 0.17f, 0.36f), new Color(0.4f, 0.26f, 0.1f), new Color(0.3f, 0.12f, 0.3f), new Color(0.5f, 0.42f, 0.28f) };
                var wood = new Color(0.17f, 0.09f, 0.05f);
                for (int i = 0; i < px.Length; i++)
                    px[i] = wood * 0.45f;
                for (int row = 0; row < 4; row++)
                {
                    int y0 = row * Shelf;
                    for (int y = y0; y < y0 + 12; y++)
                        for (int x = 0; x < N; x++)
                            px[y * N + x] = wood * (y == y0 + 11 ? 1.8f : 1.1f);
                    int at = 0, k = 0;
                    while (at < N)
                    {
                        int w = Math.Min(N - at, 12 + (int)(RockMesh.Hash(k, row, 71) * 20f));
                        int h = 78 + (int)(RockMesh.Hash(k, row, 72) * 32f);
                        var c = kinds[(int)(RockMesh.Hash(k, row, 73) * 5.99f)] * (0.75f + 0.5f * RockMesh.Hash(k, row, 74));
                        bool gone = RockMesh.Hash(k, row, 75) < 0.06f;
                        for (int x = at; x < at + w && !gone; x++)
                            for (int y = y0 + 12; y < y0 + 12 + h; y++)
                            {
                                float u = (x - at + 0.5f) / w, round = 0.55f + 0.45f * Mathf.Sin(u * Mathf.PI);
                                int v = y - y0 - 12;
                                bool band = v > 10 && v < 15 || v > h - 16 && v < h - 11 || w > 20 && v > h * 0.55f && v < h * 0.7f && u > 0.25f && u < 0.75f;
                                var q = (band ? new Color(0.72f, 0.55f, 0.22f) : c) * round;
                                q.a = 1f;
                                px[y * N + x] = q;
                            }
                        at += w;
                        k++;
                    }
                }
                for (int i = 0; i < px.Length; i++)
                    px[i].a = 255;
            });
            return Pics.Of("manor_books", sheet, () => new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 });
        }

        // ------------------------------------------------------------------ building pieces

        /// <summary>An upright face from a to b, y0 to y1, seen from `face`'s side, in panes.</summary>
        void Upright(Vec2 a, Vec2 b, double y0, double y1, Vec2 face, Material m, float tile, string name)
        {
            float len = Vec2.Distance(a, b);
            if (len < 0.05f || y1 - y0 < 0.05)
                return;
            int n = Math.Max(1, (int)Math.Round(len / Pane)), v = Math.Max(1, (int)Math.Round((y1 - y0) / Pane));
            var f = U(face) - U(Vec2.Zero);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < v; j++)
                {
                    var q = new RockMesh();
                    Vec2 p0 = Vec2.Lerp(a, b, (float)i / n), p1 = Vec2.Lerp(a, b, (float)(i + 1) / n);
                    double h0 = y0 + (y1 - y0) * j / v, h1 = y0 + (y1 - y0) * (j + 1) / v;
                    q.Quad(U(p0, h0), U(p1, h0), U(p1, h1), U(p0, h1), f, tile);
                    q.Commit(Root, name, m, false);
                }
        }

        /// <summary>A level face over a rectangle, up or down, in panes; two materials: a chequer of `check` metres.</summary>
        void Level(Rect2 r, double y, bool up, Material m, float tile, string name, Material? other = null, float check = 4f)
        {
            for (float x = r.Position.X; x < r.End.X - 0.01f; x += Pane)
                for (float z = r.Position.Y; z < r.End.Y - 0.01f; z += Pane)
                {
                    RockMesh p = new RockMesh(), o = new RockMesh();
                    float step = other != null ? check : Pane;
                    for (float i = x; i < Math.Min(x + Pane, r.End.X) - 0.01f; i += step)
                        for (float j = z; j < Math.Min(z + Pane, r.End.Y) - 0.01f; j += step)
                        {
                            float x1 = Math.Min(i + step, r.End.X), z1 = Math.Min(j + step, r.End.Y);
                            bool alt = other != null && (((int)Math.Floor((i - r.Position.X) / step) + (int)Math.Floor((j - r.Position.Y) / step)) & 1) == 1;
                            (alt ? o : p).Quad(U(V(i, j), y), U(V(x1, j), y), U(V(x1, z1), y), U(V(i, z1), y), up ? Vector3.up : Vector3.down, tile);
                        }
                    p.Commit(Root, name, m, false);
                    if (other != null)
                        o.Commit(Root, name, other, false);
                }
        }

        /// <summary>A box, drawn only, in a material laid in metres.</summary>
        void Block(Vec2 p, double y, Vec3 size, Material m, double yawDeg = 0.0, float tile = 6f)
        {
            var b = new RockMesh();
            double a = -yawDeg * Math.PI / 180.0;
            Vec2 ex = V(Math.Cos(a), Math.Sin(a)) * (size.X * 0.5f), ez = V(-Math.Sin(a), Math.Cos(a)) * (size.Z * 0.5f);
            Vector3 C(int i, int j, int k) => U(p + ex * i + ez * k, y + size.Y * 0.5 * j);
            var o = U(p, y);
            foreach (var (u, v, w) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
            {
                Vector3[] q = u != 0 ? new[] { C(u, -1, -1), C(u, 1, -1), C(u, 1, 1), C(u, -1, 1) }
                    : v != 0 ? new[] { C(-1, v, -1), C(1, v, -1), C(1, v, 1), C(-1, v, 1) } : new[] { C(-1, -1, w), C(1, -1, w), C(1, 1, w), C(-1, 1, w) };
                b.Quad(q[0], q[1], q[2], q[3], (q[0] + q[2]) * 0.5f - o, tile);
            }
            b.Commit(Root, "block", m);
        }

        /// <summary>A turned shape standing at p (radius and height, foot to top).</summary>
        void Turned(Vec2 p, (float R, float Y)[] prof, Material m, int sides = 14, string name = "turned")
        {
            for (int j0 = 0; j0 < prof.Length - 1; j0 += 3)
            {
                var b = new RockMesh();
                for (int j = j0; j < Math.Min(j0 + 3, prof.Length - 1); j++)
                    for (int i = 0; i < sides; i++)
                    {
                        Vector3 At(int s, int k)
                        {
                            double a = (s % sides) * Math.PI * 2.0 / sides;
                            return U(p + V(Math.Cos(a), Math.Sin(a)) * prof[k].R, prof[k].Y);
                        }
                        double c = (i + 0.5) * Math.PI * 2.0 / sides;
                        var f = U(V(Math.Cos(c), Math.Sin(c))) - U(Vec2.Zero) + Vector3.up * (prof[j].R - prof[j + 1].R) * 0.5f;
                        b.Quad(At(i, j), At(i + 1, j), At(i + 1, j + 1), At(i, j + 1), f, 6f);
                    }
                b.Commit(Root, name, m);
            }
        }

        /// <summary>A giant column, floor to ceiling: solid on every peer.</summary>
        void Column(Vec2 p, double r, double h, Material? m, Material? trim)
        {
            Claim(p, r);
            Collider(V3(r * 1.9, h, r * 1.9), W3(p, h * 0.5));
            if (!Draws)
                return;
            float q = (float)r, y = (float)h;
            Turned(p, new[] { (q * 1.35f, 0f), (q * 1.35f, 0.9f), (q * 1.05f, 1.5f), (q, 2f), (q * 0.95f, y * 0.35f), (q * 0.9f, y * 0.7f), (q * 0.88f, y - 2.6f) }, m!, 14, "column");
            Turned(p, new[] { (q * 0.95f, y - 2.6f), (q * 1.15f, y - 2.1f), (q * 1.6f, y - 0.7f), (q * 1.6f, y) }, trim!, 14, "capital");
        }

        /// <summary>A tall arched window in a wall, glowing with the moon: middle p at floor level, its face looking along `face`.</summary>
        void Window(Vec2 p, Vec2 face, double w, double y0, double y1, Material glow, Material frame)
        {
            var side = new Vec2(-face.Y, face.X);
            var b = new RockMesh();
            var f = U(face) - U(Vec2.Zero);
            Vector3 P(double u, double y, double o) => U(p + side * (float)u + face * (float)o, y);
            double hw = w * 0.5, spring = y1 - hw * 1.3;
            b.Quad(P(-hw, y0, 0.06), P(hw, y0, 0.06), P(hw, spring, 0.06), P(-hw, spring, 0.06), f);
            const int N = 10;
            Vector3 Arc(int k, double o)
            {
                double a = Math.PI * k / N;
                return P(-Math.Cos(a) * hw, spring + Math.Pow(Math.Sin(a), 0.8) * (y1 - spring), o);
            }
            for (int k = 0; k < N; k++)
                b.Tri(P(0, spring, 0.06), Arc(k, 0.06), Arc(k + 1, 0.06), f);
            b.Commit(Root, "window", glow, false);
            // the bars, and a frame round it
            var m = new RockMesh();
            void Bar(Vector3 a, Vector3 c, float t)
            {
                var d = (c - a).normalized;
                var n = Vector3.Cross(d, f.normalized) * t * 0.5f;
                var o = f.normalized * 0.12f;
                m.Quad(a - n + o, a + n + o, c + n + o, c - n + o, f);
            }
            for (int k = 1; k < 4; k++)
                Bar(P(-hw + w * k / 4, y0, 0.06), P(-hw + w * k / 4, spring + (k == 2 ? y1 - spring : (y1 - spring) * 0.8), 0.06), 0.16f);
            for (double y = y0 + 3.0; y < spring + 0.1; y += 3.0)
                Bar(P(-hw, y, 0.06), P(hw, y, 0.06), 0.16f);
            Bar(P(-hw, y0, 0.06), P(-hw, spring, 0.06), 0.7f);
            Bar(P(hw, y0, 0.06), P(hw, spring, 0.06), 0.7f);
            Bar(P(-hw - 0.5, y0, 0.06), P(hw + 0.5, y0, 0.06), 0.8f);
            for (int k = 0; k < N; k++)
                Bar(Arc(k, 0.06), Arc(k + 1, 0.06), 0.7f);
            m.Commit(Root, "window frame", frame, false);
        }

        // ------------------------------------------------------------------ the shell

        void HouseLooks()
        {
            if (Draws)
            {
                HouseMaterials();
                HazardMaterials();
                Later(Shell);
                Later(Floors);
                Later(Outside);
            }
            Giants();
        }

        sealed class Style { public Material Wall = null!, Low = null!, Ceil = null!, Floor = null!; public Material? Floor2; public float WallTile = 6f, FloorTile = 6f; public double LowTop = 5.0; }
        readonly Dictionary<string, Style> _style = new Dictionary<string, Style>();

        void Shell()
        {
            _style["hall"] = new Style { Wall = Paper("lounge_wallpaper", new Color(0.85f, 0.42f, 0.45f), "hall_paper", new Color(0.36f, 0.07f, 0.1f)), Low = _panel, Ceil = _wood, Floor = _marble, Floor2 = _dark };
            _style["ballroom"] = new Style { Wall = Paper("lounge_wallpaper_dark", new Color(1f, 0.8f, 0.5f), "ballroom_paper", new Color(0.42f, 0.3f, 0.13f)), Low = _panel, Ceil = _wood, Floor = _wood, FloorTile = 5f };
            _style["library"] = new Style { Wall = Paper("lounge_wallpaper_dark", new Color(0.4f, 0.7f, 0.5f), "library_paper", new Color(0.09f, 0.2f, 0.14f)), Low = _panel, Ceil = _wood, Floor = _wood, FloorTile = 4f };
            _style["conservatory"] = new Style { Wall = _glass, Low = _brick, Ceil = _glass, Floor = Rock(new Color(0.34f, 0.42f, 0.33f), "conservatory_floor"), LowTop = 2.4 };
            foreach (var (a, b, k, o) in _walls)
            {
                Face(a, b, k, 0.0);
                Face(a, b, o, 0.0);
            }
            foreach (var g in T.Openings)
            {
                var mid = (g.A + g.B) * 0.5f;
                var n = Vec2.Normalize(new Vec2(-(g.B - g.A).Y, (g.B - g.A).X));
                foreach (int side in new[] { -1, 1 })
                    Face(g.A, g.B, RoomAt(mid + n * side * 2f), DoorHigh, side < 0 ? -n : n);
                // the jambs and the head, in gilt wood
                var d = Vec2.Normalize(g.B - g.A);
                foreach (var (p, s) in new[] { (g.A, 1f), (g.B, -1f) })
                    Block(p + d * s * -0.25f, DoorHigh * 0.5, V3(1.3, DoorHigh, 1.6), _panel, YawDeg(n));
                Block(mid, DoorHigh + 0.35, V3(Vec2.Distance(g.A, g.B) + 2.4, 0.9, 1.7), _gold, YawDeg(n));
            }
            foreach (var r in T.Rooms)
            {
                var st = _style[r.Id];
                if (r.Id == "conservatory")
                {
                    GlassRoof(r);
                    continue;
                }
                Level(r.Floor, r.High - 0.02, false, st.Ceil, 6f, "ceiling");
                // beams across it, every 10 m or so
                int n = (int)(r.Floor.Size.X / 10f);
                for (int i = 1; i < n; i++)
                    Block(V(r.Floor.Position.X + r.Floor.Size.X * i / n, r.Floor.GetCenter().Y), r.High - 0.6, V3(1.1, 1.3, r.Floor.Size.Y), _panel);
            }
        }

        /// <summary>One side of a wall as room k sees it (-1 = from outside), from y0 up.</summary>
        void Face(Vec2 a, Vec2 b, int k, double y0, Vec2? toward = null)
        {
            var n = Vec2.Normalize(new Vec2(-(b - a).Y, (b - a).X));
            var mid = (a + b) * 0.5f;
            Vec2 f;
            if (toward is Vec2 t)
                f = t;
            else if (k >= 0)
                f = T.Rooms[k].Floor.Grow(-0.5f).HasPoint(mid + n * 2f) ? n : -n;
            else
                f = RoomAt(mid + n * 2f) < 0 ? n : -n;
            var off = f * (float)(WallHalf + 0.02);
            if (k < 0)
            {
                double top = 0.0;
                foreach (var r in T.Rooms)
                    if (r.Floor.Grow(0.6f).HasPoint(mid))
                        top = Math.Max(top, r.High);
                bool glass = T.Rooms.Exists(r => r.Id == "conservatory" && r.Floor.Grow(0.6f).HasPoint(mid)) && !T.Rooms.Exists(r => r.Id != "conservatory" && r.Floor.Grow(0.6f).HasPoint(mid));
                Upright(a + off, b + off, y0, glass ? Math.Max(y0, 2.4) : top, f, _brick, 6f, "outside wall");
                return;
            }
            var st = _style[T.Rooms[k].Id];
            double h = T.Rooms[k].High;
            if (st.Wall == _glass)
            {
                // glass only where it's an outside wall; the house's own stone where it isn't
                bool inner = T.Rooms.Exists(r => r.Id != "conservatory" && r.Floor.HasPoint(mid - f * 2f));
                Upright(a + off, b + off, y0, inner ? h : Math.Max(y0, st.LowTop), f, _brick, 6f, "conservatory wall");
                if (!inner)
                    GlassWall(a, b, Math.Max(y0, st.LowTop), h, f);
                return;
            }
            if (y0 < st.LowTop)
            {
                Upright(a + off, b + off, y0, st.LowTop, f, st.Low, 5f, "wainscot");
                Rail(a, b, f, st.LowTop, 0.35, _gold);
            }
            Upright(a + off, b + off, Math.Max(y0, st.LowTop), h, f, st.Wall, 6f, "wall");
            Rail(a, b, f, h - 1.5, 0.8, _gold);
        }

        void Rail(Vec2 a, Vec2 b, Vec2 f, double y, double high, Material m)
            => Block((a + b) * 0.5f + f * (float)(WallHalf + 0.12), y, V3(0.3, high, Vec2.Distance(a, b)), m, YawDeg(b - a));

        // ------------------------------------------------------------------ the conservatory's iron and glass

        void GlassWall(Vec2 a, Vec2 b, double y0, double y1, Vec2 f)
        {
            Upright(a, b, y0, y1, f, _glass, 6f, "glass");
            double len = Vec2.Distance(a, b), yaw = YawDeg(b - a);
            int n = Math.Max(1, (int)Math.Round(len / 4.0));
            for (int i = 0; i <= n; i++)
                Block(Vec2.Lerp(a, b, (float)i / n), (y0 + y1) * 0.5, V3(i % 2 == 0 ? 0.5 : 0.22, y1 - y0, i % 2 == 0 ? 0.5 : 0.22), _iron, yaw);
            for (double y = y0; y <= y1 + 0.1; y += (y1 - y0) / 4.0)
                Block((a + b) * 0.5f, y, V3(0.3, 0.3, len), _iron, yaw);
        }

        /// <summary>A ridged glass roof on iron ribs, over the closed (solid) ceiling line.</summary>
        void GlassRoof(KartRoom r)
        {
            float x0 = r.Floor.Position.X, x1 = r.Floor.End.X, z0 = r.Floor.Position.Y, z1 = r.Floor.End.Y, zm = (z0 + z1) * 0.5f;
            double lo = r.High, hi = r.High + 9.0;
            int n = (int)Math.Round((x1 - x0) / Pane);
            for (int i = 0; i < n; i++)
            {
                float a = x0 + (x1 - x0) * i / n, b = x0 + (x1 - x0) * (i + 1) / n;
                foreach (var (za, zb, ya, yb) in new[] { (z0, zm, lo, hi), (zm, z1, hi, lo) })
                {
                    var g = new RockMesh();
                    g.Quad(U(V(a, za), ya), U(V(b, za), ya), U(V(b, zb), yb), U(V(a, zb), yb), Vector3.down);
                    g.Commit(Root, "glass roof", _glass, false);
                    var k = new RockMesh();
                    void Rib(Vector3 p, Vector3 q, float w)
                    {
                        var s = Vector3.Cross((q - p).normalized, Vector3.up).normalized * w;
                        var d = Vector3.down * w * 2f;
                        k.Quad(p - s + d, p + s + d, q + s + d, q - s + d, Vector3.down);
                        k.Quad(p - s, p - s + d, q - s + d, q - s, -s);
                        k.Quad(p + s, p + s + d, q + s + d, q + s, s);
                    }
                    Rib(U(V(a, za), ya), U(V(a, zb), yb), 0.3f);
                    for (int c = 1; c < 4; c++)
                        Rib(U(V(a, za + (zb - za) * c / 4f), ya + (yb - ya) * c / 4.0), U(V(b, za + (zb - za) * c / 4f), ya + (yb - ya) * c / 4.0), 0.12f);
                    k.Commit(Root, "roof ribs", _iron, false);
                }
            }
        }

        // ------------------------------------------------------------------ floors and the road over them

        void Floors()
        {
            foreach (var r in T.Rooms)
            {
                var st = _style[r.Id];
                Level(r.Floor, 0.025, true, st.Floor, st.FloorTile, "floor", st.Floor2, 4f);
            }
            // the road indoors: a crimson runner with gilt edges; flagstones through the conservatory
            var flag = Rock(new Color(0.62f, 0.6f, 0.56f), "conservatory_road", 0.3f);
            int garden = T.Rooms.FindIndex(r => r.Id == "conservatory");
            for (int i = 0; i < Wp.Count; i++)
            {
                RoadPieces(i, _carpet, 0.05, p => Indoors(p, 0.5) && RoomAt(p) != garden);
                RoadPieces(i, flag, 0.05, p => RoomAt(p) == garden);
            }
            RoadEdges();
            // the shortcut's: narrower, green
            var green = Mats.Lit(new Color(0.07f, 0.24f, 0.16f), "manor_carpet_green");
            green.SetFloat("_Smoothness", 0.05f);
            var sc = T.Shortcuts[0];
            var pts = new List<Vec2>(sc.Pts) { Wp[sc.To] };
            pts.Insert(0, Wp[sc.From]);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Strip(pts[i], pts[i + 1], sc.W, 0.042, green);
                if (i > 0)
                {   // (round the bends)
                    var g = RockMesh.Put(Root, "carpet bend", RockMesh.Ring(0f), green, false)!;
                    g.transform.localPosition = U(pts[i], 0.041);
                    g.transform.localScale = new Vector3((float)sc.W * 0.5f, 1f, (float)sc.W * 0.5f);
                }
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    var d = Vec2.Normalize(pts[i + 1] - pts[i]);
                    var o = new Vec2(-d.Y, d.X) * (float)(side * (sc.W * 0.5 - 0.15));
                    Strip(pts[i] + o, pts[i + 1] + o, 0.22, 0.046, _carpetEdge);
                }
            }
        }

        void Strip(Vec2 a, Vec2 b, double w, double y, Material m)
        {
            var d = Vec2.Normalize(b - a);
            var r = new Vec2(-d.Y, d.X) * (float)(w * 0.5);
            int n = Math.Max(1, (int)Math.Ceiling(Vec2.Distance(a, b) / Pane));
            for (int i = 0; i < n; i++)
            {
                Vec2 p = Vec2.Lerp(a, b, (float)i / n), q = Vec2.Lerp(a, b, (float)(i + 1) / n);
                var g = new RockMesh();
                g.Quad(U(p - r, y), U(p + r, y), U(q + r, y), U(q - r, y), Vector3.up, 4f);
                g.Commit(Root, "carpet", m, false);
            }
        }

        void RoadEdges()
        {
            for (int i = 0; i < Wp.Count - 1; i++)
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    if (!Indoors(Vec2.Lerp(Wp[i], Wp[i + 1], 0.5f)) && !Indoors(Wp[i + 1]))
                        continue;
                    var o = T.Offset(Math.Max(0.0, T.Cum[i] - 1.0), T.Cum[i + 1] + 1.0, side * (W * 0.5 - 0.35));
                    Vec2 a = o[o.Count - 3], b = o[o.Count - 2];
                    int n = Math.Max(1, (int)(Vec2.Distance(a, b) / 2f));
                    for (int k = 0; k < n; k++)
                    {
                        Vec2 p = Vec2.Lerp(a, b, (float)k / n), q = Vec2.Lerp(a, b, (float)(k + 1) / n);
                        if (Indoors(p) && Indoors(q))
                            Strip(p, q, 0.35, 0.062, _carpetEdge);
                    }
                }
        }

        // ------------------------------------------------------------------ the front and the towers, from the start straight

        void Outside()
        {
            var lit = Mats.Glowing(new Color(0.5f, 0.3f, 0.1f), new Color(1.5f, 0.85f, 0.3f), "manor_lit");
            var slate = Rock(new Color(0.2f, 0.18f, 0.27f), "manor_slate");
            Rect2 all = T.Rooms[0].Floor;
            foreach (var r in T.Rooms)
                all = all.Expand(r.Floor.Position).Expand(r.Floor.End);
            // rows of lit windows on the front (over and beside the doors) and the east side
            foreach (double x in new[] { -112.0, -98.0, -84.0, -70.0, -56.0, -42.0, -22.0, 20.0 })
                Window(V(x, -52 + WallHalf), V(0, 1), 5.0, 4.0, 17.0, lit, _marble);
            Window(V(0, -52 + WallHalf), V(0, 1), 11.0, 13.0, 26.0, lit, _marble);
            foreach (double z in new[] { -66.0, -84.0, -102.0, -124.0, -144.0, -164.0 })
                Window(V(30 + WallHalf, z), V(1, 0), 5.0, 4.0, 17.0, lit, _marble);
            // steep roofs over the three closed rooms
            foreach (var r in T.Rooms)
            {
                if (r.Id == "conservatory")
                    continue;
                float x0 = r.Floor.Position.X - 1.2f, x1 = r.Floor.End.X + 1.2f, z0 = r.Floor.Position.Y - 1.2f, z1 = r.Floor.End.Y + 1.2f;
                double lo = r.High + 1.0, hi = r.High + 17.0;
                Vec2 a = V((x0 + x1) * 0.5 - (x1 - x0) * 0.2, (z0 + z1) * 0.5), b = V((x0 + x1) * 0.5 + (x1 - x0) * 0.2, (z0 + z1) * 0.5);
                var m = new RockMesh();
                m.Quad(U(V(x0, z1), lo), U(V(x1, z1), lo), U(b, hi), U(a, hi), new Vector3(0, 0.6f, -1), 5f);
                m.Quad(U(V(x0, z0), lo), U(V(x1, z0), lo), U(b, hi), U(a, hi), new Vector3(0, 0.6f, 1), 5f);
                m.Tri(U(V(x0, z0), lo), U(V(x0, z1), lo), U(a, hi), new Vector3(-1, 0.6f, 0), 5f);
                m.Tri(U(V(x1, z0), lo), U(V(x1, z1), lo), U(b, hi), new Vector3(1, 0.6f, 0), 5f);
                m.Commit(Root, "roof", slate);
            }
            // towers at the corners and either side of the doors, witch's-hat roofs
            foreach (var (x, z, rad, h) in new[] { (-17.0, -50.0, 3.6, 40.0), (17.0, -50.0, 3.6, 40.0), (32.0, -50.0, 5.0, 50.0), (-126.0, -50.0, 5.0, 46.0), (32.0, -178.0, 5.0, 44.0) })
            {
                float r = (float)rad, y = (float)h;
                Turned(V(x, z), new[] { (r * 1.1f, 0f), (r, 2f), (r * 0.96f, y * 0.5f), (r * 0.94f, y), (r * 1.2f, y + 1f), (r * 1.2f, y + 2.5f) }, _brick, 12, "tower");
                Turned(V(x, z), new[] { (r * 1.45f, y + 2.4f), (r * 0.7f, y + 9f), (r * 0.25f, y + 16f), (0.02f, y + 21f) }, slate, 12, "tower roof");
                foreach (double wy in new[] { h * 0.42, h * 0.72 })
                    Window(V(x, z + rad * 0.98), V(0, 1), 2.0, wy, wy + 5.0, lit, _marble);
            }
            HouseLight(V(-12, -45), 9.0, Col(1.0, 0.65, 0.3), 26.0, 60.0);
            HouseLight(V(12, -45), 9.0, Col(1.0, 0.65, 0.3), 26.0, 60.0);
        }
    }
}
