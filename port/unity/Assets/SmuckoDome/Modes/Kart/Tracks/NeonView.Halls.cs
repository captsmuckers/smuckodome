using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Signs;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>NEON CITY's big places as drawn: SMUCKO'S casino round its wheel, the inside of the arcade machine, the velvet lounge, the
    /// nightclub. Looks only, made in code; the solid shapes are .Solid's.</summary>
    public sealed partial class NeonView
    {
        /// <summary>Pieces of one place, joined by material (one mesh each).</summary>
        sealed class Heap
        {
            readonly Dictionary<Material, RockMesh> _m = new Dictionary<Material, RockMesh>();

            public RockMesh Of(Material m)
            {
                if (!_m.TryGetValue(m, out var r))
                    _m[m] = r = new RockMesh();
                return r;
            }

            /// <summary>A box round mid (turned by rot).</summary>
            public Heap Box(Material m, Vector3 mid, Vector3 size, Quaternion? rot = null, float tile = 4f)
            {
                var q = rot ?? Quaternion.identity;
                var r = Of(m);
                Vector3 h = size * 0.5f;
                foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                {
                    Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u);
                    Vector3 c = Vector3.Scale(n, h), a = Vector3.Scale(u, h), b = Vector3.Scale(v, h);
                    r.Quad(mid + q * (c - a - b), mid + q * (c + a - b), mid + q * (c + a + b), mid + q * (c - a + b), q * n, tile);
                }
                return this;
            }

            public void Put(Transform root, string name, bool shadow = false)
            {
                foreach (var kv in _m)
                    kv.Value.Commit(root, name, kv.Key, shadow);
                _m.Clear();
            }
        }

        /// <summary>One material for each name (what's drawn with the same one is one mesh).</summary>
        static readonly Dictionary<string, Material> _made = new Dictionary<string, Material>();

        static Material Lit(string name, Color c, float smooth = 0.3f, float metal = 0f)
        {
            if (_made.TryGetValue(name, out var had) && had != null)
                return had;
            var m = _made[name] = Mats.Lit(c, "neon_" + name);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        /// <summary>How strong a glow of 1 is drawn: over about 1 a colour washes out to white.</summary>
        const float GlowK = 0.42f;

        static Material Glows(string name, float r, float g, float b)
            => _made.TryGetValue("glow " + name, out var had) && had != null ? had : _made["glow " + name] = Mats.Glowing(Solid(new Color(r, g, b) * 0.06f), Solid(new Color(r, g, b) * GlowK), "neon_glow_" + name);

        static readonly Material?[] _tubes = new Material?[6];
        /// <summary>A tube of light in the k-th of the city's colours.</summary>
        static Material Tube(int k)
        {
            k = (k % 6 + 6) % 6;
            var c = Neons[k];
            return _tubes[k] != null ? _tubes[k]! : _tubes[k] = Glows("tube" + k, c.R * 2.2f, c.G * 2.2f, c.B * 2.2f);
        }

        static Vector3 Face(Vec2 d) => new Vector3(d.X, 0f, -d.Y);
        static Quaternion Turned(Vec2 d) => Quaternion.LookRotation(Face(d), Vector3.up);

        /// <summary>A hall's walls and ceiling, its own look inside and out, a line of light round its doorways.</summary>
        void Shell(Heap h, int room, Material inside, Material outside, Material trim, Material frame)
        {
            var r = T.Rooms[room];
            var mid = r.Floor.GetCenter();
            void Panel(Vec2 a, Vec2 b, double y0, double y1)
            {
                var d = Vec2.Normalize(b - a);
                var n = new Vec2(-d.Y, d.X);
                if (Vec2.Dot(n, mid - a) < 0f)
                    n = -n;
                float len = Vec2.Distance(a, b);
                foreach (var (m, off) in new[] { (inside, 0.25f), (outside, -0.25f) })
                    h.Box(m, U((a + b) * 0.5f + n * off, (y0 + y1) * 0.5), new Vector3(0.5f, (float)(y1 - y0), len), Turned(d), 6f);
            }
            foreach (var (a, b, k) in T.Walls())
                if (k == room)
                    Panel(a, b, 0.0, r.High);
            foreach (var g in T.Openings)
            {
                if (!g.Id.StartsWith(r.Id + "_", StringComparison.Ordinal))
                    continue;
                Panel(g.A, g.B, DoorHigh, r.High);
                var d = Vec2.Normalize(g.B - g.A);
                var n = new Vec2(-d.Y, d.X);
                foreach (float s in new[] { -0.62f, 0.62f })
                {
                    h.Box(frame, U((g.A + g.B) * 0.5f + n * s, DoorHigh + 0.1), new Vector3(0.16f, 0.22f, Vec2.Distance(g.A, g.B) + 0.4f), Turned(d));
                    foreach (var p in new[] { g.A, g.B })
                        h.Box(frame, U(p + n * s, DoorHigh * 0.5), new Vector3(0.16f, (float)DoorHigh, 0.22f), Turned(d));
                }
            }
            h.Box(inside, U(mid, r.High - 0.1), new Vector3(r.Floor.Size.X, 0.2f, r.Floor.Size.Y), null, 6f);
            h.Box(outside, U(mid, r.High + 0.6), new Vector3(r.Floor.Size.X + 1.2f, 1.2f, r.Floor.Size.Y + 1.2f), null, 6f);
            // a line of light along the top of the walls, inside and out
            foreach (var (grow, y) in new[] { (-0.62f, (float)r.High - 1.2f), (0.62f, (float)r.High + 0.3f) })
            {
                var f = r.Floor.Grow(grow);
                foreach (double z in new[] { f.Position.Y, f.End.Y })
                    h.Box(trim, U(V(mid.X, z), y), new Vector3(f.Size.X, 0.2f, 0.12f));
                foreach (double x in new[] { f.Position.X, f.End.X })
                    h.Box(trim, U(V(x, mid.Y), y), new Vector3(0.12f, 0.2f, f.Size.Y));
            }
        }

        /// <summary>Points along a room's walls, `step` apart, clear of its doorways and corners: where, and which way is in.</summary>
        IEnumerable<(Vec2 P, Vec2 In)> AlongWalls(int room, double step, double margin)
        {
            var mid = T.Rooms[room].Floor.GetCenter();
            foreach (var (a, b, k) in T.Walls())
            {
                if (k != room)
                    continue;
                var d = Vec2.Normalize(b - a);
                var n = new Vec2(-d.Y, d.X);
                if (Vec2.Dot(n, mid - a) < 0f)
                    n = -n;
                double len = Vec2.Distance(a, b) - margin * 2.0;
                int c = (int)(len / step);
                for (int i = 0; i <= c && len > 0.0; i++)
                    yield return (a + d * (float)(margin + (len - c * step) * 0.5 + i * step), n);
            }
        }

        /// <summary>A repeating picture from a function of the pixel.</summary>
        static Texture2D Pic(string name, int n, Func<int, int, Color> at)
        {
            var sheet = new Pics.Sheet<Color>(n * n, px =>
            {
                Pics.Rows(n, y =>
                {
                    for (int x = 0; x < n; x++)
                        px[y * n + x] = at(x, y);
                });
            });
            return Pics.Of(name, sheet, () => new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 6 });
        }

        /// <summary>A flat floor over a room (over the light grid, under the road).</summary>
        void FloorOver(Rect2 f, Material m, float tile)
        {
            var r = new RockMesh();
            for (float x = f.Position.X; x < f.End.X - 0.01f; x += 11f)
                for (float z = f.Position.Y; z < f.End.Y - 0.01f; z += 10.34f)
                {
                    float x1 = Math.Min(f.End.X, x + 11f), z1 = Math.Min(f.End.Y, z + 10.34f);
                    r.Quad(U(V(x, z), 0.03), U(V(x1, z), 0.03), U(V(x1, z1), 0.03), U(V(x, z1), 0.03), Vector3.up, tile);
                }
            r.Commit(Root, "floor", m, false);
        }

        /// <summary>A flat ring (or disc) of glow or paint round c.</summary>
        static void Ring(RockMesh m, Vector3 c, float r0, float r1, Vector3 face, int sides = 48, float a0 = 0f, float a1 = Mathf.PI * 2f)
        {
            for (int k = 0; k < sides; k++)
            {
                float a = a0 + (a1 - a0) * k / sides, b = a0 + (a1 - a0) * (k + 1) / sides;
                Vector3 A = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), B = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                m.Quad(c + A * r0, c + A * r1, c + B * r1, c + B * r0, face, 4f);
            }
        }

        // ------------------------------------------------------------------ the casino

        Transform? _wheel, _ballLight;

        void CasinoLook()
        {
            int room = T.Rooms.FindIndex(r => r.Id == "casino");
            var hall = T.Rooms[room];
            var carpet = Lit("carpet", Color.white, 0.08f);
            carpet.SetTexture("_BaseMap", Pic("neon_carpet", 256, (x, y) =>
            {   // gold rings and diamonds on deep red
                float u = (x + 0.5f) / 128f % 1f * 2f - 1f, v = (y + 0.5f) / 128f % 1f * 2f - 1f, r = Mathf.Sqrt(u * u + v * v), d = Mathf.Abs(u) + Mathf.Abs(v);
                bool gold = Mathf.Abs(r - 0.62f) < 0.045f || d < 0.3f && d > 0.2f || Mathf.Abs(d - 1f) < 0.05f && r > 0.7f;
                var c = gold ? new Color(0.8f, 0.52f, 0.13f) : d > 1f ? new Color(0.2f, 0.02f, 0.07f) : new Color(0.42f, 0.03f, 0.07f);
                return c * (0.88f + 0.12f * RockMesh.Hash(x, y, 7301)) + new Color(0, 0, 0, 1);
            }));
            var wine = Lit("wine", new Color(0.5f, 0.05f, 0.11f), 0.35f);
            var gold2 = Lit("gold", new Color(0.95f, 0.64f, 0.2f), 0.7f, 0.65f);
            var black = Lit("black", new Color(0.03f, 0.03f, 0.04f), 0.7f);
            var bulb = Glows("bulb", 3.2f, 2.1f, 0.8f);
            FloorOver(hall.Floor, carpet, 5f);
            var h = new Heap();
            Shell(h, room, wine, black, bulb, bulb);
            // gold columns down the walls, a cove of light between them, slot machines at their feet
            int k = 0;
            foreach (var (p, n) in AlongWalls(room, 6.0, 1.4))
            {
                h.Box(gold2, U(p + n * 0.75f, hall.High * 0.5 - 0.6), new Vector3(1.1f, (float)hall.High - 1.2f, 0.6f), Turned(n), 3f);
                h.Box(gold2, U(p + n * 0.85f, 0.6), new Vector3(1.6f, 1.2f, 0.9f), Turned(n));
                h.Box(bulb, U(p + n * 1.09f, hall.High * 0.55), new Vector3(0.14f, (float)hall.High * 0.6f, 0.06f), Turned(n));
                k++;
            }
            Slots(h, room, gold2, black);
            // over the wheel: rings of light one inside the other, hung on chains
            var up = U(NeonTrack.Wheel, 0.0);
            for (int q = 0; q < 5; q++)
            {
                float r = 15f - 3f * q, y = (float)hall.High - 4.5f - 2.0f * q;
                foreach (var face in new[] { Vector3.down, Vector3.up })
                    Ring(h.Of(q % 2 == 0 ? bulb : Tube(0)), up + Vector3.up * (y + (face.y > 0 ? 0.12f : 0f)), r - 0.45f, r, face, 40);
                for (int c = 0; c < 6; c++)
                {
                    float a = c * Mathf.PI / 3f + q * 0.3f;
                    h.Box(gold2, up + new Vector3(Mathf.Cos(a) * (r - 0.2f), (y + (float)hall.High) * 0.5f, Mathf.Sin(a) * (r - 0.2f)), new Vector3(0.07f, (float)hall.High - y, 0.07f));
                }
            }
            // its front: gold fins with bulbs up them, over the doors
            for (float x = hall.Floor.Position.X + 1.5f; x < hall.Floor.End.X - 1f; x += 3f)
            {
                if (x > -10f && x < 20f)
                    continue;
                h.Box(gold2, U(V(x, hall.Floor.End.Y + 0.9), 18.5), new Vector3(0.5f, 17f, 0.8f)).Box(bulb, U(V(x, hall.Floor.End.Y + 1.34), 18.5), new Vector3(0.14f, 16f, 0.08f));
            }
            h.Put(Root, "casino");
            foreach (var (x, z) in new[] { (-9.0, -122.0), (36.0, -122.0), (-9.0, -88.0), (36.0, -88.0) })
                Light(V3(x, 9.0, z), Col(1.0, 0.72, 0.4), 40.0, 420.0);
            Light(V3(13.5, 15.0, -104), Col(1.0, 0.8, 0.55), 40.0, 520.0);

            // the wheel: a gold bowl, 37 pockets, a spindle
            _wheel = new GameObject("roulette wheel").transform;
            _wheel.SetParent(Root, false);
            _wheel.localPosition = up;
            var rim = new ToyMesh().Lathe(Vector3.zero, C.Brown, new[] { (13.02f, 0f), (13.05f, 0.95f), (12.7f, 1.25f), (12.1f, 1.3f) }, 72).Lathe(Vector3.zero, C.Gold, new[] { (12.1f, 1.3f), (11.8f, 1.25f), (11.7f, 0.98f) }, 72);
            rim.Put(Root, "wheel's rim")!.localPosition = up;
            var red = Lit("pocket_red", new Color(0.78f, 0.03f, 0.05f), 0.6f);
            var green = Lit("pocket_green", new Color(0.02f, 0.5f, 0.16f), 0.6f);
            var w = new Heap();
            for (int q = 0; q < 37; q++)
            {
                float a0 = q * Mathf.PI * 2f / 37f, a1 = (q + 1) * Mathf.PI * 2f / 37f;
                Ring(w.Of(q == 0 ? green : q % 2 == 0 ? black : red), Vector3.up * 1.0f, 7.4f, 11.7f, Vector3.up, 3, a0, a1);
                w.Box(gold2, new Vector3(Mathf.Cos(a0) * 9.5f, 1.12f, Mathf.Sin(a0) * 9.5f), new Vector3(4.3f, 0.26f, 0.1f), Quaternion.Euler(0, -a0 * Mathf.Rad2Deg, 0));
            }
            w.Put(_wheel, "pockets");
            new ToyMesh().Lathe(Vector3.zero, C.Gold, new[] { (7.4f, 1.0f), (7.2f, 1.35f), (2.6f, 2.5f), (2.3f, 3.1f), (0f, 3.2f) }, 48).Put(_wheel, "cone");
            var arms = new ToyMesh();
            for (int q = 0; q < 4; q++)
            {
                var d = Quaternion.Euler(0, 90f * q, 0) * Vector3.forward;
                arms.Rod(new Vector3(0, 2.7f, 0) + d * 2f, new Vector3(0, 2.4f, 0) + d * 5.6f, 0.22f, C.Gold, 10).Ball(new Vector3(0, 2.4f, 0) + d * 5.8f, 0.5f, C.Gold);
            }
            arms.Put(_wheel, "turret");

            // outside: the name in tubes over the way in, and the screen beside it
            _kit ??= new SignKit(Root, 7203);
            var door = T.Openings.Find(g => g.Id == "casino_in")!;
            var over = (door.A + door.B) * 0.5f + V(0, 0.75);
            _kit.Name("SMUCKO'S", 'r', U(over + V(1, 0), DoorHigh + 2.5), Face(V(0, 1)), 2.35f, false);
            LilithScreen();
            _kit.Rooftop("crown", U(over + V(1, -1.5), hall.High + 1.2), Face(V(0, 1)), 6f);
            _kit.Neon("dice", U(V(13.5, -77.2), 9.0), Face(V(0, 1)), 7f);
        }

        /// <summary>Banks of slot machines along the walls, their screens all lit, a lamp on top of each.</summary>
        void Slots(Heap h, int room, Material gold2, Material black)
        {
            var red = Lit("slot_red", new Color(0.7f, 0.05f, 0.1f), 0.6f);
            var blue = Lit("slot_blue", new Color(0.1f, 0.12f, 0.55f), 0.6f);
            var white = Glows("reel", 1.5f, 1.35f, 1.1f);
            int k = 0;
            foreach (var (p, n) in AlongWalls(room, 1.5, 2.6))
            {
                k++;
                var at = p + n * 1.7f;
                if (k % 4 == 0 || RoadDist(at) < W * 0.5 + 2.2)
                    continue;
                var q = Turned(n);
                Vector3 o = U(at, 0.0);
                Vector3 L(float x, float y, float z) => o + q * new Vector3(x, y, z);
                h.Box(k % 8 < 4 ? red : blue, L(0, 1.1f, 0), new Vector3(1.15f, 2.2f, 0.8f), q);
                h.Box(gold2, L(0, 0.95f, 0.5f), new Vector3(1.2f, 0.12f, 0.35f), q);
                h.Box(Tube(k), L(0, 2.45f, 0), new Vector3(1.15f, 0.5f, 0.5f), q);
                h.Box(black, L(0, 1.5f, 0.41f), new Vector3(1.0f, 0.75f, 0.03f), q);
                for (int r = -1; r < 2; r++)
                {
                    h.Box(white, L(r * 0.31f, 1.5f, 0.43f), new Vector3(0.27f, 0.6f, 0.02f), q);
                    h.Box(Tube(k * 3 + r * 2 + 7), L(r * 0.31f, 1.5f, 0.445f), new Vector3(0.17f, 0.17f, 0.02f), q * Quaternion.Euler(0, 0, 45));
                }
                h.Box(gold2, L(0.66f, 1.6f, 0.1f), new Vector3(0.07f, 0.7f, 0.07f), q);
                h.Box(red, L(0.66f, 2.0f, 0.1f), new Vector3(0.2f, 0.2f, 0.2f), q);
            }
        }

        // ------------------------------------------------------------------ the plaza's fountain

        readonly List<(Transform T, float Phase)> _hoops = new List<(Transform, float)>();
        const float HoopsHigh = 15f;

        void FountainLook()
        {
            if (!Draws)
                return;
            var c = U(NeonTrack.RingC, 0.0);
            var h = new Heap();
            var stone = Lit("basin", new Color(0.1f, 0.09f, 0.16f), 0.8f);
            var water = Glows("fountain_water", 0.12f, 0.5f, 0.95f);
            Ring(h.Of(water), c + Vector3.up * 0.56f, 3.2f, 9.3f, Vector3.up, 56);
            for (int k = 0; k < 40; k++)
            {
                float a = k * Mathf.PI / 20f;
                var q = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                h.Box(stone, c + new Vector3(Mathf.Cos(a) * 9.8f, 0.7f, Mathf.Sin(a) * 9.8f), new Vector3(0.9f, 0.6f, 1.62f), q);
                h.Box(Tube(k / 5), c + new Vector3(Mathf.Cos(a) * 10.29f, 0.78f, Mathf.Sin(a) * 10.29f), new Vector3(0.06f, 0.16f, 1.62f), q);
            }
            for (int k = 0; k < 24; k++)
            {   // jets of light leaning in
                float a = k * Mathf.PI / 12f;
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j < 9; j++)
                {
                    float u = (j + 0.5f) / 9f;
                    h.Box(Tube(1 + k % 2), c + o * (8.6f - 5.0f * u) + Vector3.up * (0.6f + 20f * u * (1f - u) * 0.9f), Vector3.one * (0.24f - 0.12f * u), Quaternion.Euler(45, a * 57f, 45));
                }
            }
            h.Put(Root, "fountain");
            for (int k = 0; k < 7; k++)
            {
                var g = new GameObject("hoop of light").transform;
                g.SetParent(Root, false);
                g.localPosition = c;
                var m = new RockMesh();
                foreach (var f in new[] { Vector3.up, Vector3.down })
                    Ring(m, Vector3.zero, 2.7f, 3.1f, f, 40);
                m.Commit(g, "hoop", Tube(k), false);
                _hoops.Add((g, k / 7f));
            }
        }

        // ------------------------------------------------------------------ inside the arcade machine

        void ArcadeLook()
        {
            var sh = Arcade;
            Vec2 a = T.AtLap(sh.S0), b = T.AtLap(sh.S1), d = Vec2.Normalize(b - a), n = new Vec2(-d.Y, d.X), mid = (a + b) * 0.5f;
            float len = Vec2.Distance(a, b), half = (float)sh.HalfW, high = (float)sh.High, wide = half + (float)CabinetWall;
            var space = Lit("space", new Color(0.012f, 0.012f, 0.03f), 0.5f);
            var skin = Lit("cabinet", new Color(0.13f, 0.05f, 0.3f), 0.55f);
            var line = Glows("arcade_line", 0.25f, 1.6f, 1.0f);
            var q = Turned(d);
            var h = new Heap();
            // the cabinet: its sides inside and out, its lid, the front over the coin door
            foreach (float s in new[] { -1f, 1f })
            {
                h.Box(space, U(mid + n * s * (half + 0.5f), high * 0.5), new Vector3(1f, high, len), q);
                h.Box(skin, U(mid + n * s * (half + 1.5f), high * 0.5), new Vector3(1f, high, len), q);
                for (int k = 0; k < 4; k++)   // (stripes of light swept along its sides)
                    h.Box(Tube(k), U(mid + n * s * (wide + 0.05f), 2.0 + 1.1 * k), new Vector3(0.1f, 0.28f, len), q);
            }
            h.Box(space, U(mid, high + 0.25), new Vector3(wide * 2f, 0.5f, len), q);
            h.Box(skin, U(mid, high + 0.75), new Vector3(wide * 2f + 0.6f, 0.5f, len + 0.6f), q);
            foreach (var (p, o) in new[] { (a, -1f), (b, 1f) })
            {
                h.Box(skin, U(p - d * o * 0.5f, (high + CoinHigh) * 0.5), new Vector3(wide * 2f, high - (float)CoinHigh, 1f), q);
                h.Box(Tube(o < 0 ? 3 : 1), U(p + d * o * 0.08f, CoinHigh + 0.1), new Vector3(half * 2f, 0.24f, 0.14f), q);
                foreach (float s in new[] { -1f, 1f })
                    h.Box(Tube(o < 0 ? 3 : 1), U(p + n * s * half + d * o * 0.08f, CoinHigh * 0.5), new Vector3(0.24f, (float)CoinHigh, 0.14f), q);
            }
            // the game's own grid, floor to lid
            for (float s = 0f; s <= len + 0.01f; s += len / 12f)
            {
                var p = a + d * Mathf.Clamp(s, 0.1f, len - 0.1f);
                foreach (float w in new[] { -1f, 1f })
                    h.Box(line, U(p + n * w * (half - 0.03f), high * 0.5), new Vector3(0.04f, high, 0.07f), q);
                h.Box(line, U(p, high - 0.04), new Vector3(half * 2f, 0.04f, 0.07f), q);
            }
            for (float y = 1f; y < high; y += 2.6f)
                foreach (float w in new[] { -1f, 1f })
                    h.Box(line, U(mid + n * w * (half - 0.03f), y), new Vector3(0.04f, 0.07f, len), q);
            for (float x = -half; x <= half + 0.1f; x += half / 3f)
                h.Box(line, U(mid + n * x, high - 0.04), new Vector3(0.07f, 0.04f, len), q);
            h.Put(Root, "arcade machine");
            ArcadeCast(a, d, n, len, half, wide);
            ArcadeLevel(a, d, n, len, half, high);
            Light(W3(a + d * len * 0.25f, 8.0), Col(0.3, 1.0, 0.75), 26.0, 300.0);
            Light(W3(a + d * len * 0.75f, 8.0), Col(0.8, 0.35, 1.0), 26.0, 300.0);
            _kit ??= new SignKit(Root, 7203);
            _kit.Video("vw_kart", U(a - d * 0.1f, CoinHigh + 0.35), Face(-d), 16f, 4.3f);
            foreach (float s in new[] { -1f, 1f })
                _kit.Rooftop(s < 0 ? "bolt" : "rocket", U(a + d * 4f + n * s * 6f, high + 1.0), Face(-d), 6f);
        }

        // ------------------------------------------------------------------ the velvet lounge

        void LoungeLook()
        {
            var velvet = Lit("velvet", new Color(0.4f, 0.02f, 0.08f), 0.15f);
            var dark = Lit("lounge_dark", new Color(0.06f, 0.015f, 0.035f), 0.4f);
            var gold2 = Lit("gold", new Color(0.95f, 0.64f, 0.2f), 0.7f, 0.65f);
            var lamp = Glows("lounge_lamp", 2.4f, 0.5f, 0.35f);
            var h = new Heap();
            var ends = new List<Vec2>();
            int k = 0;
            foreach (var (a, b, side) in Lounge())
            {
                var d = Vec2.Normalize(b - a);
                var q = Turned(d);
                float len = Vec2.Distance(a, b);
                var m = (a + b) * 0.5f;
                k++;
                if (side == Vec2.Zero)
                {
                    h.Box(dark, U(m, LoungeHigh + 0.25), new Vector3((float)LoungeHalf * 2f + 0.8f, 0.5f, len + 0.3f), q);
                    ends.Add(m);
                    continue;
                }
                h.Box(dark, U(m + side * 0.2f, (LoungeHigh + 0.5) * 0.5), new Vector3(0.38f, (float)LoungeHigh + 0.5f, len + 0.05f), q);
                // folds of a curtain, a brass rail, a lamp here and there
                for (int f = 0; f < 3; f++)
                    h.Box(velvet, U(Vec2.Lerp(a, b, (f + 0.5f) / 3f) - side * 0.04f, LoungeHigh * 0.5), new Vector3(0.24f, (float)LoungeHigh, len / 3f * 0.7f), q * Quaternion.Euler(0, 45, 0));
                h.Box(gold2, U(m - side * 0.16f, 1.05), new Vector3(0.08f, 0.1f, len + 0.05f), q);
                if (k % 4 == 0)
                    h.Box(lamp, U(m - side * 0.25f, 3.2), new Vector3(0.22f, 0.5f, 0.3f), q);
                h.Box(Tube(0), U(m + side * 0.42f, LoungeHigh + 0.3), new Vector3(0.1f, 0.16f, len + 0.05f), q);
            }
            // strings of beads in both ways in (over the karts' heads in the middle)
            if (ends.Count > 1)
                foreach (var (p, d) in new[] { (ends[0], Vec2.Normalize(ends[1] - ends[0])), (ends[ends.Count - 1], Vec2.Normalize(ends[ends.Count - 1] - ends[ends.Count - 2])) })
                {
                    var n = new Vec2(-d.Y, d.X);
                    for (double x = -LoungeHalf + 0.15; x < LoungeHalf; x += 0.3)
                        for (double y = LoungeHigh - 0.2; y > (Math.Abs(x) < 2.9 ? 4.7 : 0.8) + 0.5 * RockMesh.Hash((int)(x * 10), 1, 7311); y -= 0.34)
                            h.Box((int)Math.Round(x / 0.3 + y / 0.34) % 3 == 0 ? Tube(0) : gold2, U(p + n * (float)x, y), Vector3.one * 0.15f, Quaternion.Euler(45, 0, 45));
                }
            h.Put(Root, "velvet lounge");
            if (ends.Count > 0)
                foreach (float f in new[] { 0.2f, 0.8f })
                    Light(W3(ends[(int)(f * (ends.Count - 1))], 4.6), Col(1.0, 0.2, 0.25), 13.0, 34.0);
            _kit ??= new SignKit(Root, 7203);
            if (ends.Count > 0)
                _kit.Rooftop("lips", U(ends[ends.Count / 2], LoungeHigh + 0.5), Face(V(1, 0)), 4.5f);
        }

        // ------------------------------------------------------------------ the nightclub

        /// <summary>The dance floor's tiles in four sets, each lit in its turn; the mirror ball; the lasers.</summary>
        readonly List<(Material M, Color C)> _tiles = new List<(Material, Color)>();
        Transform? _mirror;
        readonly List<Light> _floorLights = new List<Light>();
        readonly List<Transform> _lasers = new List<Transform>();

        void ClubLook()
        {
            int room = T.Rooms.FindIndex(r => r.Id == "club");
            var hall = T.Rooms[room];
            var black = Lit("club_wall", new Color(0.2f, 0.12f, 0.32f), 0.4f);
            var floor = Lit("club_floor", new Color(0.2f, 0.15f, 0.3f), 0.4f);
            var iron = Lit("club_iron", new Color(0.12f, 0.12f, 0.15f), 0.6f, 0.6f);
            FloorOver(hall.Floor, floor, 8f);
            var h = new Heap();
            Shell(h, room, black, black, Tube(2), Tube(0));
            int k = 0;
            foreach (var (p, n) in AlongWalls(room, 2.2, 1.0))
            {   // bars of light up the walls like a level meter
                float tall = 3f + 9f * RockMesh.Hash(k, 1, 7321);
                for (float y = 6.5f; y < 6.5f + tall; y += 0.9f)
                    h.Box(Tube(y > 13f ? 0 : y > 10f ? 2 : 1), U(p + n * 0.6f, y), new Vector3(1.5f, 0.42f, 0.12f), Turned(n));
                k++;
            }
            // its front, to the streets: bars that climb over the doors, a cat in neon between them
            for (float x = hall.Floor.Position.X + 1.5f; x < hall.Floor.End.X - 1f; x += 1.5f)
            {
                float mid = Mathf.Abs(x - 13.75f), tall = 2.5f + 7f * RockMesh.Hash((int)(x * 2f), 3, 7321);
                for (float y = (float)DoorHigh + 1.2f; y < DoorHigh + tall && mid > 5f; y += 0.8f)
                    h.Box(Tube(y > 18f ? 0 : y > 15f ? 2 : 1), U(V(x, hall.Floor.Position.Y - 0.6), y), new Vector3(1.1f, 0.4f, 0.12f));
            }
            _kit ??= new SignKit(Root, 7203);
            _kit.Neon("cat", U(V(13.75, hall.Floor.Position.Y - 0.6), DoorHigh + 1.5), Face(V(0, -1)), 9f);
            // a rig over the floor
            var c = U(NeonTrack.DanceFloor, 0.0);
            for (int q = 0; q < 2; q++)
                foreach (float s in new[] { -9f, 9f })
                    h.Box(iron, c + new Vector3(q == 0 ? s : 0, 17f, q == 0 ? 0 : s), new Vector3(q == 0 ? 0.5f : 24f, 0.5f, q == 0 ? 24f : 0.5f));
            // the bar along the south wall: a lit counter, shelves of bottles
            foreach (var (p, n) in AlongWalls(room, 1.0, 3.0))
            {
                if (p.Y < hall.Floor.End.Y - 0.5f || RoadDist(p + n * 3.4f) < W * 0.5 + 1.5)
                    continue;
                var t = Turned(n);
                h.Box(iron, U(p + n * 3.2f, 0.6), new Vector3(1.02f, 1.2f, 0.7f), t).Box(Tube(3), U(p + n * 3.57f, 0.55), new Vector3(1.02f, 0.5f, 0.05f), t);
                for (int s = 0; s < 3; s++)
                {
                    h.Box(Tube(1), U(p + n * 0.75f, 1.5 + 0.9 * s), new Vector3(1.02f, 0.06f, 0.45f), t);
                    for (int i = 0; i < 3; i++)
                        h.Box(Tube((int)(p.X * 7f) + i * 5 + s), U(p + V(0.33 * (i - 1), 0) + n * 0.75f, 1.8 + 0.9 * s), new Vector3(0.13f, 0.5f, 0.13f), t);
                }
            }
            // the DJ's booth on a tower over the middle of the floor (black: the floor's lights are right beside it)
            var booth = Lit("booth", new Color(0.03f, 0.02f, 0.045f), 0.3f);
            h.Box(booth, c + Vector3.up * 2.4f, new Vector3(2.2f, 3.6f, 2.2f)).Box(booth, c + Vector3.up * 4.4f, new Vector3(4.6f, 0.4f, 3.4f));
            foreach (float s in new[] { -1f, 1f })
                h.Box(booth, c + new Vector3(0, 5.1f, s * 1.5f), new Vector3(4.6f, 1.1f, 0.25f)).Box(Tube(0), c + new Vector3(0, 5.1f, s * 1.65f), new Vector3(4.2f, 0.7f, 0.06f));
            foreach (float x in new[] { -4.2f, 4.2f })
                for (int s = 0; s < 3; s++)
                {
                    h.Box(booth, c + new Vector3(x, 1.9f + 1.7f * s, 0), new Vector3(2.0f, 1.6f, 1.6f));
                    foreach (float z in new[] { -0.82f, 0.82f })
                        h.Box(iron, c + new Vector3(x, 1.9f + 1.7f * s, z), new Vector3(1.2f, 1.2f, 0.06f), Quaternion.Euler(0, 0, 45));
                }
            // the floor's rim and the rail round it
            Ring(h.Of(Tube(1)), c + Vector3.up * 0.93f, 12.75f, 13.0f, Vector3.up, 64);
            for (int q = 0; q < 32; q++)
            {
                float a = q * Mathf.PI / 16f;
                var p = c + new Vector3(Mathf.Cos(a) * 12.6f, 0, Mathf.Sin(a) * 12.6f);
                h.Box(iron, p + Vector3.up * 1.4f, new Vector3(0.08f, 1.0f, 0.08f));
                foreach (float y in new[] { 1.4f, 1.9f })
                    h.Box(iron, p + Vector3.up * y, new Vector3(0.06f, 0.06f, 2.5f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0));
            }
            h.Put(Root, "nightclub");
            // its tiles
            for (int s = 0; s < 4; s++)
            {
                var col = Neons[new[] { 0, 1, 2, 3 }[s]];
                var m = Mats.Glowing(Solid(new Color(col.R, col.G, col.B) * 0.1f), new Color(col.R, col.G, col.B), "neon_tile" + s);
                _tiles.Add((m, new Color(col.R, col.G, col.B)));
                var r = new RockMesh();
                for (int i = -8; i < 8; i++)
                    for (int j = -8; j < 8; j++)
                    {
                        if ((i + 2 * j + 48) % 4 != s || new Vector2(i + 0.5f, j + 0.5f).magnitude * 1.55f > 11.6f)
                            continue;
                        var p = c + new Vector3(i * 1.55f, 0.92f, j * 1.55f);
                        r.Quad(p + new Vector3(0.06f, 0, 0.06f), p + new Vector3(1.49f, 0, 0.06f), p + new Vector3(1.49f, 0, 1.49f), p + new Vector3(0.06f, 0, 1.49f), Vector3.up, 4f);
                    }
                r.Commit(Root, "tiles", m, false);
            }
            // the floor's own light, on the beat; the crowd: packed on the floor round the booth, and along the walls behind the road
            foreach (var (x, z) in new[] { (-9f, 0f), (9f, 0f), (0f, 9f), (0f, -9f) })
                if (Lights.Omni(Root, W3(NeonTrack.DanceFloor + V(x, z), 9.5), Col(1, 1, 1), 28.0, 100.0) is Light l)
                    _floorLights.Add(l);
            var crowd = new CrowdMesh();
            Color[] wear = { new Color(0.9f, 0.1f, 0.45f), new Color(0.1f, 0.7f, 0.85f), new Color(0.55f, 0.2f, 0.9f), new Color(0.95f, 0.75f, 0.2f), new Color(0.08f, 0.07f, 0.1f), new Color(0.8f, 0.8f, 0.85f) };
            for (int q = 0; q < 58; q++)
            {
                float a = q * 2.39996f, r = 6.2f + 5.4f * Mathf.Sqrt((q + 0.5f) / 58f);
                crowd.Person(c + new Vector3(Mathf.Cos(a) * r, (float)RimHigh, Mathf.Sin(a) * r), new Vector3(-Mathf.Cos(a), 0, -Mathf.Sin(a)), 900 + q, false, wear[q % wear.Length]);
            }
            crowd.Commit(Root, "dancers");
            crowd = new CrowdMesh();
            int who = 0;
            foreach (var (p, n) in AlongWalls(room, 1.3, 2.0))
            {
                who++;
                var at = p + n * (1.5f + 0.9f * RockMesh.Hash(who, 1, 7341));
                if (who % 5 != 0 && RoadDist(at) > W * 0.5 + 2.6 && p.Y < hall.Floor.End.Y - 0.5f)
                    crowd.Person(U(at), Face(n), 1000 + who, false, wear[who * 5 % wear.Length]);
            }
            crowd.Commit(Root, "drinkers");
            ClubFloor();
            // the mirror ball, and lasers from the rig
            _mirror = new GameObject("mirror ball").transform;
            _mirror.SetParent(Root, false);
            _mirror.localPosition = c + Vector3.up * 14.5f;
            var silver = Lit("mirror", new Color(0.8f, 0.85f, 0.95f), 0.95f, 0.9f);
            var spark = Glows("mirror_spark", 1.8f, 1.9f, 2.4f);
            var ball = new Heap();
            for (int i = 1; i < 12; i++)
                for (int j = 0; j < 24; j++)
                {
                    float la = Mathf.PI * i / 12f - Mathf.PI * 0.5f, lo = Mathf.PI * 2f * j / 24f;
                    var o = new Vector3(Mathf.Cos(la) * Mathf.Cos(lo), Mathf.Sin(la), Mathf.Cos(la) * Mathf.Sin(lo));
                    ball.Box(RockMesh.Hash(i, j, 7331) < 0.22f ? spark : silver, o * 1.9f, new Vector3(0.44f * Mathf.Cos(la) + 0.04f, 0.44f, 0.08f), Quaternion.LookRotation(o));
                }
            ball.Put(_mirror, "mirrors");
            for (int q = 0; q < 10; q++)
            {
                var l = new GameObject("laser").transform;
                l.SetParent(Root, false);
                float a = q * Mathf.PI / 5f;
                l.localPosition = c + new Vector3(Mathf.Cos(a) * 9f, 16.6f, Mathf.Sin(a) * 9f);
                new Heap().Box(Glows(q % 2 == 0 ? "laser_green" : "laser_pink", q % 2 == 0 ? 0.3f : 3f, q % 2 == 0 ? 3f : 0.3f, q % 2 == 0 ? 0.8f : 1.8f), Vector3.forward * 17f, new Vector3(0.05f, 0.05f, 34f)).Put(l, "beam");
                _lasers.Add(l);
            }
            foreach (var (x, z, col) in new[] { (-9.0, 74.0, Col(1.0, 0.2, 0.7)), (36.0, 74.0, Col(0.2, 0.7, 1.0)), (-9.0, 106.0, Col(0.5, 0.3, 1.0)), (36.0, 106.0, Col(1.0, 0.25, 0.6)) })
                Light(V3(x, 8.0, z), col, 40.0, 620.0);
        }

        /// <summary>What turns, blinks and flies, on the race's clock.</summary>
        public override void Frame(double t, double dt)
        {
            base.Frame(t, dt);
            if (!Draws)
                return;
            if (_wheel != null)
                _wheel.localRotation = Quaternion.Euler(0, (float)(t * 14.0 % 360.0), 0);
            if (_mirror != null)
                _mirror.localRotation = Quaternion.Euler(0, (float)(t * 24.0 % 360.0), 0);
            foreach (var (g, ph) in _hoops)
            {   // up they go, wide at the waist, gone at the top
                float u = (float)((t * 0.16 + ph) % 1.0), k = 0.35f + 0.95f * Mathf.Sin(Mathf.PI * u);
                g.localPosition = U(NeonTrack.RingC, 1.5 + HoopsHigh * u);
                g.localScale = new Vector3(k, 1f, k);
            }
            CityFrame(t);
            SkyFrame(t);
            PixelFrame(t);
            LilithFrame(t);
            PulseFrame(t);
            HazardFrame(t);
            DancerFrame(t);
            DragonFrame(t);
            CastFrame(t);
            // LARGE: every light in the town at once
            SetPower((float)NeonMotion.Power(T.Erupt, t));
            for (int k = 0; k < _tiles.Count; k++)
            {
                double beat = t * 2.0;   // (120 a minute: the floor's change is every 4 beats) LARGE while you're in the club
                bool on = ((int)Math.Floor(beat) + k) % 4 < 2;
                float fade = 1f - 0.55f * (float)(beat - Math.Floor(beat));
                // (calm: a slow wave of light over the floor, eight seconds from one to the next: it doesn't beat)
                float wave = 0.55f + 0.15f * Mathf.Sin((float)(t % 800.0) * Mathf.PI * 0.25f + k * Mathf.PI * 0.5f);
                _tiles[k].M.SetColor("_EmissionColor", (Calm.On ? _tiles[k].C * _power * wave : _tiles[k].C * _power * (on ? 1.25f * fade : 0.08f)));
            }
            for (int k = 0; k < _floorLights.Count; k++)
            {   // the floor's light thrown up on the crowd, drifting from colour to colour, twelve seconds each
                double at = t / 12.0 + k * 2;
                int n = (int)Math.Floor(at);
                Rgba a = Neons[n % 4], b = Neons[(n + 1) % 4];
                _floorLights[k].color = Color.Lerp(new Color(a.R, a.G, a.B), new Color(b.R, b.G, b.B), (float)(at - n));
                _floorLights[k].intensity = _power * 260f;
                if (!Calm.On)
                {   // (a new colour every bar, and it beats)
                    double beat = t * 2.0;
                    var c = Neons[((int)Math.Floor(beat / 4.0) + k * 2) % 4];
                    _floorLights[k].color = new Color(c.R, c.G, c.B);
                    _floorLights[k].intensity = _power * (160f + 340f * Mathf.Pow(1f - (float)(beat - Math.Floor(beat)), 1.6f));
                }
            }
            for (int k = 0; k < _lasers.Count; k++)
                _lasers[k].localRotation = Quaternion.Euler(38f + 22f * Mathf.Sin((float)t * 0.9f + k), k * 36f + 40f * Mathf.Sin((float)t * 0.6f + k * 0.7f), 0);
        }
    }
}
