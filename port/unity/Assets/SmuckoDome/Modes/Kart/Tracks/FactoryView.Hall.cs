using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The hall of Boom &amp; Sons: 84 by 104 m under a 30 m roof of girders and dirty skylights, one room with no walls between its shops.
    /// This file: the shell inside and out, the lamps, the dispatch bay with its racks, the big one on its cradle, the owner's glass office,
    /// the overhead chain that carries bombs round the whole place, the three missiles nobody has come to collect.</summary>
    public sealed partial class FactoryView
    {
        readonly Fab _fab = new Fab();
        static Vector3 Q(double x, double y, double z) => U(V(x, z), y);

        const float X0 = -14f, X1 = 70f, Z0 = -70f, Z1 = 34f, Roof = 30f;

        static readonly Rgba Furn = Col(1.0, 0.5, 0.17), Day = Col(0.72, 0.86, 1.0), Bulb = Col(1.0, 0.82, 0.55), Noon = Col(0.95, 0.97, 1.0);

        /// <summary>A lamp that is really there, its strength for the distance it hangs at (URP: 1/d2).</summary>
        Light? Lit(double x, double y, double z, Rgba c, double range, double power) => Lights.Omni(Root, V3(x, y, z), c, range, power);

        // ------------------------------------------------------------------ the shell

        /// <summary>A wall in panels between two corners, from y0 to y1, facing `face`; not where hole(along, y) says.</summary>
        void Panel(Material m, Vec2 a, Vec2 b, double y0, double y1, Vec2 face, float tile = 4f, Func<double, double, bool>? hole = null, double step = 4.0)
        {
            float len = Vec2.Distance(a, b);
            int n = Math.Max(1, (int)Math.Ceiling(len / step)), k = Math.Max(1, (int)Math.Ceiling((y1 - y0) / 6.0));
            var f = U(face) - U(Vec2.Zero);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < k; j++)
                {
                    double ya = y0 + (y1 - y0) * j / k, yb = y0 + (y1 - y0) * (j + 1) / k;
                    if (hole != null && hole((i + 0.5) / n * len, (ya + yb) * 0.5))
                        continue;
                    Vec2 p = Vec2.Lerp(a, b, (float)i / n), q = Vec2.Lerp(a, b, (float)(i + 1) / n);
                    Vector3 c0 = U(p, ya), c1 = U(q, ya), c2 = U(q, yb), c3 = U(p, yb);
                    _fab.In(m, (c0 + c2) * 0.5f).Quad(c0, c1, c2, c3, f, tile);
                }
        }

        void HallShell()
        {
            // the floor, laid on the land, in 12 m pieces
            for (int i = 0; i < 7; i++)
                for (int j = 0; j < 9; j++)
                {
                    var m = new RockMesh();
                    double dx = 1.5, dz = 104.0 / 72.0;
                    for (int a = 0; a < 8; a++)
                        for (int b = 0; b < 8; b++)
                        {
                            Vec2 p = V(X0 + i * 12 + a * dx, Z0 + (j * 8 + b) * dz), q = p + V(dx, dz);
                            m.Quad(L(p, 0.015), L(V(q.X, p.Y), 0.015), L(q, 0.015), L(V(p.X, q.Y), 0.015), Vector3.up, 6f);
                        }
                    m.Commit(Root, "hall floor", _floor, false);
                }
            // four walls: brick to 8 m, a band of tall windows, tin to the roof; the same outside
            foreach (var (a, b, room) in T.Walls())
            {
                var c = T.Rooms[0].Floor.GetCenter();
                var d = Vec2.Normalize(b - a);
                var n = new Vec2(-d.Y, d.X);
                if (Vec2.Dot(n, c - a) < 0) n = -n;
                float len = Vec2.Distance(a, b);
                bool Window(double s, double y) => y > 9.5 && y < 21.5 && s > 2 && s < len - 2 && (int)(s / 4.0) % 3 != 2;
                foreach (var (face, o) in new[] { (n, (float)WallHalf), (-n, (float)WallHalf) })
                {
                    Vec2 p = a + face * o, q = b + face * o;
                    Panel(_brick, p, q, -2.0, 9.4, face);
                    Panel(_brick, p, q, 9.4, 21.4, face, 4f, Window);
                    Panel(_tin, p, q, 21.4, Roof + (face == n ? 0 : 1.2), face);
                    int k = Math.Max(1, (int)Math.Ceiling(len / 4.0));
                    double w = len / k;
                    for (int i = 0; i < k; i++)
                        if (Window((i + 0.5) * w, 15))
                            Panel(_pane, a + d * (float)(i * w) + face * 0.18f, a + d * (float)((i + 1) * w) + face * 0.18f, 9.4, 21.4, face);
                }
                // sills, a string course, piers
                foreach (double y in new[] { 9.3, 21.5 })
                    _fab.Beam(_steel, U(a, y), U(b, y), 1.5f, 0.45f);
                for (double s = 0.6; s < len; s += 12.0)
                    _fab.Beam(_iron, U(a + d * (float)s + n * 0.75f, -0.5), U(a + d * (float)s + n * 0.75f, Roof), 0.7f, 0.9f);
            }
            foreach (var g in T.Openings)
            {
                var d = Vec2.Normalize(g.B - g.A);
                var n = new Vec2(-d.Y, d.X);
                double y = GroundH((g.A + g.B) * 0.5f) + DoorHigh;
                foreach (float s in new[] { -1f, 1f })
                    Panel(_tin, g.A + n * s * (float)WallHalf, g.B + n * s * (float)WallHalf, y, Roof + 1.2, n * s);
                _fab.Beam(_stripe, U(g.A, y), U(g.B, y), 1.5f, 1.1f, 1.6f);
                foreach (var e in new[] { g.A, g.B })
                    _fab.Beam(_yellow, U(e, -0.5), U(e, y + 0.6), 1.3f, 1.3f);
                // the door itself, rolled up under its lintel, bent where somebody didn't wait
                _fab.Tube(_steel, U(g.A, y + 1.5) + (U(n) - U(Vec2.Zero)) * 0.9f, U(g.B, y + 1.5) + (U(n) - U(Vec2.Zero)) * 0.9f, 1.0f, 12);
            }
            // the roof: tin, with a skylight down every third bay, girders under it
            for (int i = 0; i < 21; i++)
                for (int j = 0; j < 26; j++)
                {
                    bool sky = j % 4 == 1 && i % 7 != 0 && i > 0 && i < 20;
                    Vec2 p = V(X0 + i * 4, Z0 + j * 4), q = p + V(4, 4);
                    foreach (float up in new[] { -1f, 1f })
                    {
                        double y = up < 0 ? Roof : Roof + 1.0;
                        _fab.In(sky ? _pane : _tin, U(p, y)).Quad(U(p, y), U(V(q.X, p.Y), y), U(q, y), U(V(p.X, q.Y), y), Vector3.up * up);
                    }
                }
            for (double z = Z0 + 8; z < Z1; z += 12.0)
                _fab.Truss(_iron, Q(X0, 25.6, z), Q(X1, 25.6, z), 3.6f, 0f, 0.3f, 5.2f);
            foreach (double x in new[] { 0.0, 14.0, 28.0, 42.0, 56.0 })
                _fab.Beam(_iron, Q(x, 29.4, Z0), Q(x, 29.4, Z1), 0.5f, 0.8f);
            // the sawteeth on top, for whoever looks from outside; the chimneys
            for (double z = Z0 + 4; z < Z1 - 4; z += 14.0)
            {
                _fab.In(_tin, Q(28, 34, z)).Quad(Q(X0, 31, z + 12), Q(X1, 31, z + 12), Q(X1, 36, z), Q(X0, 36, z), Vector3.up + Vector3.back, 4f);
                _fab.In(_pane, Q(28, 34, z)).Quad(Q(X0, 31, z), Q(X1, 31, z), Q(X1, 36, z), Q(X0, 36, z), Vector3.forward, 4f);
                foreach (float x in new[] { X0, X1 })
                    _fab.In(_tin, Q(x, 34, z)).Tri(Q(x, 31, z), Q(x, 36, z), Q(x, 31, z + 12), x < 0 ? Vector3.left : Vector3.right, 4f);
            }
            foreach (var (x, z, h, r) in Stacks)
            {
                _fab.Lathe(_brick, Q(x, 0, z), new[] { (r * 1.35f, 0f), (r * 1.25f, 5f), (r, 8f), (r * 0.74f, h - 3f), (r * 0.92f, h - 2.4f), (r * 0.92f, h), (r * 0.6f, h) }, 16);
                foreach (float k in new[] { 0.45f, 0.62f, 0.8f })
                    _fab.Lathe(_iron, Q(x, h * k, z), new[] { (r * 1.02f, 0f), (r * 1.02f, 0.6f) }, 16);
            }
            _fab.Commit(Root, "hall");
            HallLight();
        }

        /// <summary>The chimneys (foot, height, half width).</summary>
        static readonly (double X, double Z, float H, float R)[] Stacks = { (78, -30, 62, 3.4f), (79, -4, 54, 3f), (80, 20, 66, 3.6f), (112, -62, 48, 3f), (-26, 12, 44, 2.6f) };

        // ------------------------------------------------------------------ the light

        readonly List<(Light L, float I, float K)> _fires = new List<(Light, float, float)>();
        readonly List<(Light L, float I)> _lamps = new List<(Light, float)>();

        void Fire(double x, double y, double z, double range, double power)
        {
            if (Lit(x, y, z, Furn, range, power) is Light l)
                _fires.Add((l, (float)power, (float)(x * 1.7 + z)));
        }

        /// <summary>A works lamp on a chain: a tin shade, a bulb, its light.</summary>
        void Pendant(double x, double y, double z, Rgba c, double range, double power, bool cold = false)
        {
            _fab.Beam(_black, Q(x, y + 1.6, z), Q(x, 26, z), 0.09f);
            _fab.Lathe(_green, Q(x, y, z), new[] { (1.5f, 0f), (1.35f, 0.25f), (0.5f, 1.1f), (0.3f, 1.6f), (0f, 1.65f) }, 14);
            _fab.Lathe(cold ? _coldLamp : _warmLamp, Q(x, y - 0.05, z), new[] { (0f, -0.35f), (0.55f, -0.15f), (0.7f, 0.1f), (1.4f, 0.08f) }, 12);
            if (Lit(x, y - 0.6, z, c, range, power) is Light l)
                _lamps.Add((l, (float)power));
        }

        void HallLight()
        {
            foreach (double z in new[] { 27.0, 12.0, -7.0, -24.0, -39.0 })
                Pendant(0, 13, z, z > 20 ? Day : Bulb, 34, z > 20 ? 330 : 240, z > 20);
            foreach (double z in new[] { -27.0, -10.0, 5.0 })
                Pendant(28, 15.5, z, Bulb, 34, 250);
            foreach (var (x, z) in new[] { (30.0, 21.0), (42.0, 24.0), (55.0, 19.0) })
                Pendant(x, 13.5, z, Day, 34, 330, true);
            foreach (double z in new[] { 2.0, -14.0, -30.0, -46.0, -61.0 })
                Pendant(56, 14, z, Day, 34, 300, true);
            Pendant(14, 13, 18, Bulb, 30, 190);
            // daylight through the roof: cold, wide, and shafts of it in the smoke
            foreach (var (x, z) in new[] { (14.0, 22.0), (14.0, -14.0), (40.0, -62.0), (62.0, 26.0) })
                Lit(x, 24, z, Day, 44, 420);
            foreach (var (x, z, w) in new[] { (-3.0, 20.0, 5f), (9.0, -4.0, 6f), (20.0, 6.0, 5f), (24.0, 24.0, 6f), (37.0, -62.0, 7f), (50.0, 10.0, 5f), (60.0, -22.0, 6f), (52.0, -44.0, 5f), (4.0, -30.0, 5f) })
            {
                var m = new RockMesh();
                var foot = Q(x + 7, 1, z + 5);
                var top = Q(x, 29.5, z);
                foreach (var side in new[] { new Vector3(1, 0, 0.35f), new Vector3(-0.35f, 0, 1) })
                {
                    var o = side.normalized * w;
                    int a = m.Vertex(foot - o * 1.25f, Vector3.up, new Vector2(0, 0), 1f);
                    m.Vertex(foot + o * 1.25f, Vector3.up, new Vector2(1, 0), 1f);
                    m.Vertex(top + o, Vector3.up, new Vector2(1, 1), 1f);
                    m.Vertex(top - o, Vector3.up, new Vector2(0, 1), 1f);
                    m.Index(a, a + 1, a + 2);
                    m.Index(a, a + 2, a + 3);
                }
                m.Commit(Root, "daylight", _shaft, false);
            }
            _fab.Commit(Root, "lamps", false);
        }

        // ------------------------------------------------------------------ what stands about in it

        void HallThings()
        {
            Later(() => Racks(-11.5, -41.0, 33.0, 4.4, 23.0, 1f, 0));
            Later(() => Racks(67.6, -52.0, 22.0, 4.4, 21.0, -1f, 1));
            Later(Stacks_);
            Later(BigOne);
            Later(Office);
            Later(Missiles);
            Later(Chain);
            Later(() => _fab.Commit(Root, "hall things"));
            Later(() => _toys.Put(Root, "stores"));
        }

        ToyMesh _toys = new ToyMesh();

        /// <summary>A crate at p (its bottom's middle), wood with iron corners; or the pack's.</summary>
        void Crate(Vector3 p, float w, float h, float d, float yaw, int seed)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            var paint = RockMesh.Hash(seed, 1, 9201) < 0.3f ? _green : _wood;
            _fab.Box(paint, p + Vector3.up * h * 0.5f, new Vector3(w, h, d), q, 2.2f);
            foreach (float y in new[] { 0.08f, h - 0.08f })
                foreach (float s in new[] { -1f, 1f })
                {
                    _fab.Box(_iron, p + Vector3.up * y + q * new Vector3(0, 0, s * d * 0.5f), new Vector3(w + 0.1f, 0.18f, 0.1f), q);
                    _fab.Box(_iron, p + Vector3.up * y + q * new Vector3(s * w * 0.5f, 0, 0), new Vector3(0.1f, 0.18f, d + 0.1f), q);
                }
        }

        /// <summary>A shell standing on its base: brass case, painted nose, a band.</summary>
        void ShellUp(ToyMesh m, Vector3 p, float r, float h, C nose)
        {
            m.At = Matrix4x4.Translate(p);
            m.Lathe(Vector3.zero, C.Gold, new[] { (r * 1.1f, 0f), (r * 1.1f, h * 0.05f), (r, h * 0.06f), (r, h * 0.55f) }, 9);
            m.Lathe(Vector3.zero, nose, new[] { (r, h * 0.55f), (r, h * 0.68f), (r * 0.78f, h * 0.85f), (r * 0.3f, h * 0.98f), (0f, h) }, 9);
        }

        /// <summary>A bomb lying along dir: a fat body, a fin box, a nose; drawn into m round p.</summary>
        static void BombBody(ToyMesh m, Vector3 p, Quaternion dir, float len, C body, C band)
        {
            var was = m.At;
            m.At = was * Matrix4x4.TRS(p, dir * Quaternion.Euler(90, 0, 0), Vector3.one * len);   // (its nose up the y)
            m.Lathe(new Vector3(0, -0.5f, 0), body, new[] { (0.05f, 0f), (0.1f, 0.14f), (0.175f, 0.36f), (0.19f, 0.56f), (0.17f, 0.76f), (0.1f, 0.92f), (0.03f, 0.99f), (0f, 1f) }, 14);
            m.Lathe(new Vector3(0, -0.5f, 0), band, new[] { (0.187f, 0.66f), (0.186f, 0.72f) }, 14);
            m.Lathe(new Vector3(0, 0.44f, 0), C.Silver, new[] { (0.06f, 0f), (0.045f, 0.06f), (0f, 0.075f) }, 8);
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0, 45 + 90 * k, 0);
                m.Box(q * new Vector3(0, -0.44f, 0.11f), new Vector3(0.015f, 0.18f, 0.16f), band, q);
                m.Box(q * new Vector3(0, -0.47f, 0.185f), new Vector3(0.27f, 0.12f, 0.015f), body, q);
            }
            m.At = was;
        }

        /// <summary>Racks to the roof along a wall (middle x, z0..z1): iron frames, five shelves, crates, shells, bombs, whatever fell off.
        /// open: which way it looks (+1 = east).</summary>
        void Racks(double x, double z0, double z1, double deep, double high, float open, int seed)
        {
            const double Bay = 6.0;
            int bays = (int)((z1 - z0) / Bay);
            double[] ys = { 0.1, 4.6, 8.8, 13.0, 17.2 };
            for (int i = 0; i <= bays; i++)
            {
                double z = z0 + i * Bay;
                foreach (double s in new[] { -0.5, 0.5 })
                    _fab.Beam(_oxide, Q(x + s * deep, 0, z), Q(x + s * deep, high, z), 0.32f);
                foreach (double y in ys)
                    if (y > 1)
                        _fab.Beam(_oxide, Q(x - deep * 0.5, y, z), Q(x + deep * 0.5, y, z), 0.24f);
                if (i % 2 == 0)
                    for (int k = 0; k < 4; k++)
                        _fab.Beam(_oxide, Q(x + (k % 2 == 0 ? -0.5 : 0.5) * deep, ys[k], z), Q(x + (k % 2 == 0 ? 0.5 : -0.5) * deep, ys[k + 1], z), 0.14f);
            }
            for (int i = 0; i < bays; i++)
                for (int k = 0; k < ys.Length; k++)
                {
                    double z = z0 + (i + 0.5) * Bay, y = ys[k];
                    if (k > 0)
                    {
                        foreach (double s in new[] { -0.5, 0.5 })
                            _fab.Beam(_orange, Q(x + s * deep, y, z - Bay * 0.5), Q(x + s * deep, y, z + Bay * 0.5), 0.16f, 0.34f);
                        _fab.Box(_wood, Q(x, y + 0.2, z), new Vector3((float)deep, 0.1f, (float)Bay - 0.3f), null, 3f);
                        y += 0.26;
                    }
                    int id = i * 7 + k + seed * 400;
                    float h = RockMesh.Hash(id, 1, 9210);
                    if (h < 0.34f)
                        for (int q = 0; q < 2; q++)
                        {
                            float w = 2.2f + 0.5f * RockMesh.Hash(id, q, 9211), tall = 1.5f + 1.2f * RockMesh.Hash(id, q, 9212);
                            Crate(Q(x, y, z - 1.4 + q * 2.8), w, tall, 2.4f, 8f * (RockMesh.Hash(id, q, 9213) - 0.5f), id + q);
                            if (RockMesh.Hash(id, q, 9214) < 0.5f && tall < 2f)
                                Crate(Q(x, y + tall, z - 1.4 + q * 2.8), 1.5f, 1.2f, 1.6f, 30f * (RockMesh.Hash(id, q, 9215) - 0.5f), id + 9 + q);
                        }
                    else if (h < 0.66f)
                    {
                        var nose = new[] { C.Red, C.Yellow, C.Teal, C.White }[(int)(RockMesh.Hash(id, 2, 9210) * 3.99f)];
                        for (int a = 0; a < 6; a++)
                            for (int b = 0; b < 3; b++)
                                if (RockMesh.Hash(id * 20 + a, b, 9216) > 0.1f)
                                    ShellUp(_toys, Q(x + (b - 1) * 1.15, y, z - 2.3 + a * 0.92), 0.36f, 2.3f + 0.5f * RockMesh.Hash(id, 4, 9210), nose);
                        _toys.At = Matrix4x4.identity;
                    }
                    else if (h < 0.92f)
                        for (int a = 0; a < 3; a++)
                            BombBody(_toys, Q(x, y + (a < 2 ? 0.75 : 2.05), z + (a < 2 ? a * 1.6 - 0.8 : 0)), Quaternion.Euler(0, 90f * open, 0), 3.7f, RockMesh.Hash(id, 5, 9210) < 0.5f ? C.Green : C.Navy, C.Yellow);
                }
            // a few lamps clipped on it
            for (int i = 1; i < bays; i += 3)
                _fab.Box(_warmLamp, Q(x + open * (deep * 0.5 + 0.1), 4.3, z0 + i * Bay), new Vector3(0.1f, 0.22f, 1.4f));
        }

        /// <summary>The two stacks in the dispatch bay: crates higher than anyone should, strapped with one strap.</summary>
        void Stacks_()
        {
            foreach (var l in Lumps)
            {
                if (!l.Id.StartsWith("crates", StringComparison.Ordinal))
                    continue;
                int seed = (int)l.Z;
                double y = 0;
                for (int k = 0; y < l.Sy + 4; k++)
                {
                    float h = 1.9f + 0.8f * RockMesh.Hash(k, seed, 9220);
                    double shrink = 1.0 - 0.16 * k;
                    if (shrink < 0.25)
                        break;
                    int nx = Math.Max(1, (int)(l.Sx * shrink / 2.4)), nz = Math.Max(1, (int)(l.Sz * shrink / 2.4));
                    for (int i = 0; i < nx; i++)
                        for (int j = 0; j < nz; j++)
                            if (k == 0 || RockMesh.Hash(i + k * 9, j, 9221 + seed) > 0.12f)
                                Crate(Q(l.X + (i - (nx - 1) * 0.5) * 2.4 + 0.3 * (RockMesh.Hash(k, i, 9222) - 0.5), y, l.Z + (j - (nz - 1) * 0.5) * 2.4), 2.2f, h, 2.2f, 14f * (RockMesh.Hash(i + k, j, 9223) - 0.5f), seed + i * 31 + j * 7 + k);
                    y += h;
                }
            }
        }

        /// <summary>The big one: a bomb 25 m long on its cradle, half painted, with people hitting it. A smiling face on its nose (theirs).</summary>
        void BigOne()
        {
            var foot = Q(14, 4.6, -22);
            var along = Quaternion.LookRotation(Q(14, 0, -40) - Q(14, 0, 0));   // (its nose to the north: the grid sees it all the way up the straight)
            var turn = along * Quaternion.Euler(90, 0, 0);
            const float Len = 25f;
            _fab.Lathe(_green, foot + along * new Vector3(0, 0, -Len * 0.5f), new[] { (0.9f, 0f), (1.9f, 2.5f), (3f, 7f), (3.35f, 12f), (3.35f, 17f), (3f, 20.4f) }, 24, turn);
            _fab.Lathe(_oxide, foot + along * new Vector3(0, 0, -Len * 0.5f), new[] { (3f, 20.4f), (2.2f, 22.8f), (1.1f, 24.5f), (0.5f, 25f) }, 24, turn);
            _fab.Lathe(_brass, foot + along * new Vector3(0, 0, Len * 0.5f), new[] { (0.7f, 0f), (0.55f, 0.7f), (0.2f, 1f), (0f, 1.05f) }, 12, turn);
            foreach (float y in new[] { 10f, 17f })
                _fab.Lathe(_yellow, foot + along * new Vector3(0, 0, -Len * 0.5f + y), new[] { (3.45f, 0f), (3.45f, 0.7f) }, 24, turn);
            for (int k = 0; k < 4; k++)
            {
                var q = along * Quaternion.Euler(0, 0, 45 + 90 * k);
                _fab.Box(_oxide, foot + q * new Vector3(0, 2.1f, -Len * 0.5f + 1.6f), new Vector3(0.22f, 2.8f, 4.2f), q);
                _fab.Box(_oxide, foot + q * new Vector3(0, 3.3f, -Len * 0.5f + 1.2f), new Vector3(4.6f, 0.2f, 2.6f), q);
            }
            foreach (double z in new[] { -13.0, -20.0, -27.0 })
            {   // the cradle
                _fab.Beam(_iron, Q(10.8, 0.3, z), Q(17.2, 0.3, z), 0.9f, 0.6f);
                foreach (double s in new[] { -1.0, 1.0 })
                    _fab.Beam(_iron, Q(14 + s * 2.9, 0.4, z), Q(14 + s * 2.5, 2.9, z), 0.7f);
            }
            // scaffolding down both sides, planks, a ladder somebody painted round
            foreach (double s in new[] { -1.0, 1.0 })
                for (double z = -32; z <= -12; z += 5)
                {
                    foreach (double w in new[] { 3.0, 3.35 })
                        _fab.Beam(_yellow, Q(14 + s * w, 0, z), Q(14 + s * w, 8.4, z), 0.1f);
                    if (z < -12)
                    {
                        _fab.Box(_wood, Q(14 + s * 3.1, 7.3, z + 2.5), new Vector3(0.8f, 0.09f, 5f), null, 2f);
                        _fab.Beam(_yellow, Q(14 + s * 3.35, 8.3, z), Q(14 + s * 3.35, 8.3, z + 5), 0.08f);
                    }
                }
            // the face, painted on its cheeks by hand: eyes and a grin, both sides of the nose
            foreach (float s in new[] { -1f, 1f })
            {
                var side = along * new Vector3(s, 0, 0);
                Vector3 On(float z, float up, float lift)
                {   // (on the nose's own curve)
                    float r = z < 7.9f ? 3.0f + (7.9f - z) * 0.1f : z < 10.3f ? Mathf.Lerp(3.0f, 2.2f, (z - 7.9f) / 2.4f) : Mathf.Lerp(2.2f, 1.1f, (z - 10.3f) / 1.7f);
                    float a = Mathf.Clamp(up / r, -1.4f, 1.4f);
                    return foot + along * new Vector3(0, Mathf.Sin(a) * (r + lift), z) + side * (Mathf.Cos(a) * (r + lift));
                }
                var white = new RockMesh();
                var black = new RockMesh();
                void Spot(RockMesh m, float z, float up, float r, float lift)
                {
                    for (int k = 0; k < 16; k++)
                    {
                        float a = k * Mathf.PI / 8f, b = (k + 1) * Mathf.PI / 8f;
                        m.Tri(On(z, up, lift), On(z + Mathf.Cos(a) * r, up + Mathf.Sin(a) * r, lift), On(z + Mathf.Cos(b) * r, up + Mathf.Sin(b) * r, lift), side + Vector3.up * 0.2f);
                    }
                }
                Spot(black, 8.6f, 1.3f, 0.86f, 0.05f);
                Spot(white, 8.6f, 1.3f, 0.72f, 0.08f);
                Spot(black, 8.9f, 1.25f, 0.3f, 0.11f);
                for (int k = 0; k < 9; k++)
                {   // (teeth)
                    float z0 = 6.4f + k * 0.5f, z1 = z0 + 0.5f, u0 = -0.75f + 0.05f * (z0 - 8.5f) * (z0 - 8.5f), u1 = -0.75f + 0.05f * (z1 - 8.5f) * (z1 - 8.5f);
                    black.Quad(On(z0, u0 + 0.12f, 0.05f), On(z1, u1 + 0.12f, 0.05f), On(z1, u1 - 0.95f, 0.05f), On(z0, u0 - 0.95f, 0.05f), side);
                    white.Quad(On(z0 + 0.04f, u0, 0.08f), On(z1 - 0.04f, u1, 0.08f), On(z1 - 0.04f, u1 - 0.8f, 0.08f), On(z0 + 0.04f, u0 - 0.8f, 0.08f), side);
                }
                white.Commit(Root, "grin", _white, false);
                black.Commit(Root, "grin", _black, false);
            }
        }

        readonly List<Transform> _blinds = new List<Transform>();
        /// <summary>The floor of the owner's office.</summary>
        const double OfficeY = 10.8;

        /// <summary>The owner's office: a glass box on legs over the press line, a carpet, a desk, a drinks trolley, blinds for the bad moments.</summary>
        void Office()
        {
            double x0 = 10, x1 = 18.6, z0 = -5, z1 = 8.6, y0 = OfficeY - 0.5, y1 = 15.4;
            foreach (var (x, z) in OfficeLegs)
                _fab.Beam(_steel, Q(x, 0, z), Q(x, y0, z), 0.6f);
            _fab.Box(_cream, Q((x0 + x1) * 0.5, y0 + 0.2, (z0 + z1) * 0.5), new Vector3((float)(x1 - x0) + 0.6f, 0.45f, (float)(z1 - z0) + 0.6f));
            _fab.Box(_cream, Q((x0 + x1) * 0.5, y1 + 0.2, (z0 + z1) * 0.5), new Vector3((float)(x1 - x0) + 1.2f, 0.45f, (float)(z1 - z0) + 1.2f));
            _fab.Box(_oxide, Q((x0 + x1) * 0.5, y0 + 0.46, (z0 + z1) * 0.5), new Vector3((float)(x1 - x0) - 0.4f, 0.06f, (float)(z1 - z0) - 0.4f));
            foreach (double x in new[] { x0, x1 })
                for (double z = z0; z <= z1 + 0.01; z += (z1 - z0) / 4)
                    _fab.Beam(_brass, Q(x, y0, z), Q(x, y1, z), 0.2f);
            foreach (double z in new[] { z0, z1 })
                for (double x = x0; x <= x1 + 0.01; x += (x1 - x0) / 3)
                    _fab.Beam(_brass, Q(x, y0, z), Q(x, y1, z), 0.2f);
            var glass = new RockMesh();
            glass.Quad(Q(x1, y0, z0), Q(x1, y0, z1), Q(x1, y1, z1), Q(x1, y1, z0), Vector3.right);
            glass.Quad(Q(x0, y0, z0), Q(x0, y0, z1), Q(x0, y1, z1), Q(x0, y1, z0), Vector3.left);
            glass.Quad(Q(x0, y0, z0), Q(x1, y0, z0), Q(x1, y1, z0), Q(x0, y1, z0), Vector3.forward);
            glass.Quad(Q(x0, y0, z1), Q(x1, y0, z1), Q(x1, y1, z1), Q(x0, y1, z1), Vector3.back);
            glass.Commit(Root, "office glass", _glass, false);
            // the desk, the lamp, a bottle, a globe-sized ashtray
            _fab.Box(_wood, Q(15.6, OfficeY + 0.75, 1.8), new Vector3(1.3f, 0.14f, 3.4f), null, 2f);
            foreach (double z in new[] { 0.5, 3.1 })
                _fab.Box(_wood, Q(15.6, OfficeY + 0.35, z), new Vector3(1.1f, 0.7f, 0.5f), null, 2f);
            _fab.Lathe(_warmLamp, Q(15.4, OfficeY + 1.1, 3.0), new[] { (0.3f, 0f), (0.16f, 0.3f), (0f, 0.31f) }, 10);
            Lit(14.5, y1 - 0.9, 2, Bulb, 13, 26);
            foreach (var (x, z, along) in new[] { (x1 - 0.12, 1.8, false), (x0 + 0.12, 1.8, false), (14.3, z0 + 0.12, true), (14.3, z1 - 0.12, true) })
            {
                var g = Node("blind");
                g.localPosition = Q(x, y1, z);
                var f = new Fab();
                float w = along ? (float)(x1 - x0) - 0.4f : (float)(z1 - z0) - 0.4f;
                for (int k = 0; k < 14; k++)
                    f.Box(_cream, new Vector3(0, -0.16f - 0.32f * k, 0), along ? new Vector3(w, 0.27f, 0.05f) : new Vector3(0.05f, 0.27f, w), Quaternion.Euler(along ? 22 : 0, 0, along ? 0 : 22));
                f.Commit(g, "blind", false);
                _blinds.Add(g);
            }
        }

        /// <summary>Three missiles, 22 m, waiting to be collected since the spring; a gantry; pigeons.</summary>
        void Missiles()
        {
            _fab.Box(_iron, Q(40.75, 0.6, -57), new Vector3(11.5f, 1.2f, 12f));
            _fab.Box(_stripe, Q(40.75, 1.25, -57), new Vector3(11.6f, 0.12f, 12.1f), null, 1.6f);
            foreach (var (x, z, m, tip) in new[] { (38.0, -59.5, _white, _oxide), (43.6, -59.5, _cream, _orange), (40.75, -54.2, _white, _oxide) })
            {
                var p = Q(x, 1.3, z);
                _fab.Lathe(_black, p, new[] { (1.0f, 0f), (0.75f, 0.9f) }, 16);
                _fab.Lathe(m, p, new[] { (1.25f, 0.9f), (1.25f, 15.5f) }, 18);
                _fab.Lathe(tip, p, new[] { (1.25f, 15.5f), (1.1f, 17.4f), (0.62f, 19.6f), (0.12f, 21f), (0f, 21.1f) }, 18);
                foreach (float y in new[] { 5f, 10f, 15.2f })
                    _fab.Lathe(tip, p, new[] { (1.28f, y), (1.28f, y + 0.5f) }, 18);
                for (int k = 0; k < 4; k++)
                {
                    var q = Quaternion.Euler(0, 45 + 90 * k, 0);
                    _fab.Box(tip, p + q * new Vector3(0, 2.2f, 1.9f), new Vector3(0.16f, 2.6f, 1.5f), q);
                    _fab.Box(tip, p + q * new Vector3(0, 9.5f, 1.6f), new Vector3(0.12f, 1.2f, 0.8f), q);
                }
            }
            for (double y = 5; y <= 17; y += 6)
            {
                _fab.Box(_steel, Q(40.75, y, -56.9), new Vector3(3.0f, 0.16f, 5f));
                foreach (double x in new[] { 39.3, 42.2 })
                    _fab.Beam(_yellow, Q(x, y + 1.05, -59.4), Q(x, y + 1.05, -54.4), 0.09f);
            }
            foreach (double x in new[] { 39.3, 42.2 })
                foreach (double z in new[] { -59.4, -54.4 })
                    _fab.Beam(_steel, Q(x, 1.2, z), Q(x, 18, z), 0.24f);
        }

        // ------------------------------------------------------------------ the overhead chain

        sealed class Way
        {
            public readonly List<Vector3> P = new List<Vector3>();
            readonly List<float> _s = new List<float>();
            public float Len;

            /// <summary>A round trip through these corners, rounded off.</summary>
            public Way(Vector3[] c, float round)
            {
                for (int i = 0; i < c.Length; i++)
                {
                    Vector3 a = c[(i - 1 + c.Length) % c.Length], b = c[i], d = c[(i + 1) % c.Length];
                    float r = Mathf.Min(round, Vector3.Distance(a, b) * 0.45f, Vector3.Distance(d, b) * 0.45f);
                    Vector3 p = b + (a - b).normalized * r, q = b + (d - b).normalized * r;
                    for (int k = 0; k <= 8; k++)
                    {
                        float t = k / 8f;
                        P.Add(Vector3.Lerp(Vector3.Lerp(p, b, t), Vector3.Lerp(b, q, t), t));
                    }
                }
                P.Add(P[0]);
                _s.Add(0f);
                for (int i = 1; i < P.Count; i++)
                    _s.Add(Len += Vector3.Distance(P[i - 1], P[i]));
            }

            public (Vector3 P, Vector3 D) At(float s)
            {
                s = Mathf.Repeat(s, Len);
                int lo = 0, hi = _s.Count - 1;
                while (hi - lo > 1)
                {
                    int m = (lo + hi) / 2;
                    if (_s[m] <= s) lo = m; else hi = m;
                }
                var d = P[hi] - P[lo];
                return (P[lo] + d * Mathf.InverseLerp(_s[lo], _s[hi], s), d.normalized);
            }
        }

        Way _chain = null!;
        readonly List<(Transform T, int I)> _hung = new List<(Transform, int)>();

        /// <summary>The chain: a rail round the hall, over the lines, that never stops; a bomb on every hook but the ones where it's fallen off.</summary>
        void Chain()
        {
            _chain = new Way(new[] { Q(6.5, 17.5, 26), Q(6.5, 17.5, -46), Q(13, 18.5, -62), Q(25, 19, -60), Q(33, 21, -46.5), Q(51, 21, -46), Q(61.5, 18, -56), Q(61.5, 17.5, 8), Q(52, 17, 24.5), Q(40, 16.5, 27), Q(22, 18, 27) }, 7f);
            for (int i = 0; i < _chain.P.Count - 1; i++)
                _fab.Beam(_yellow, _chain.P[i] + Vector3.up * 0.25f, _chain.P[i + 1] + Vector3.up * 0.25f, 0.26f, 0.42f);
            for (float s = 0; s < _chain.Len; s += 11f)
            {
                var p = _chain.At(s).P;
                _fab.Beam(_iron, p + Vector3.up * 0.4f, new Vector3(p.x, 26f, p.z), 0.12f);
            }
            var mesh = new Mesh[3];
            for (int k = 0; k < 3; k++)
            {
                var m = new ToyMesh();
                m.Rod(new Vector3(0, 0, 0), new Vector3(0, -1.2f, 0), 0.07f, C.Dark).Box(new Vector3(0, -0.05f, 0), new Vector3(0.3f, 0.35f, 0.7f), C.Dark);
                foreach (float z in new[] { -0.8f, 0.8f })
                    m.Rod(new Vector3(0, -1.2f, 0), new Vector3(0, -1.9f, z), 0.05f, C.Dark);
                BombBody(m, new Vector3(0, -2.3f, 0), Quaternion.identity, 3.6f, new[] { C.Green, C.Wine, C.Navy }[k], k == 1 ? C.White : C.Yellow);
                mesh[k] = m.Done("hung bomb");
            }
            int n = (int)(_chain.Len / 6.5f);
            for (int i = 0; i < n; i++)
            {
                if (RockMesh.Hash(i, 1, 9230) < 0.1f)
                    continue;
                var g = RockMesh.Put(Root, "hung bomb", mesh[i % 3], ToyMesh.Mat, true)!;
                _hung.Add((g.transform, i));
            }
            _hungN = n;
        }

        int _hungN;

        void HallFrame(double t, float now, float melt)
        {
            foreach (var (h, i) in _hung)
            {
                var (p, d) = _chain.At((float)(t * 1.7 % _chain.Len) + i * _chain.Len / _hungN);
                h.localPosition = p;
                h.localRotation = Quaternion.LookRotation(d) * Quaternion.Euler(5f * Mathf.Sin(now * 1.3f + i), 0, (4f + 9f * melt) * Mathf.Sin(Beat(h, now, 1.7f + melt) + i * 2f));
            }
            foreach (var b in _blinds)
            {
                float k = Mathf.Lerp(0.09f, 1f, Mathf.SmoothStep(0f, 1f, _alarm * 1.2f));
                b.localScale = new Vector3(1f, k, 1f);
            }
        }

        // ------------------------------------------------------------------ helpers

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

        static Quaternion Along(Vec2 d) => Quaternion.LookRotation(U(d) - U(Vec2.Zero), Vector3.up);
    }
}
