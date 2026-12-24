using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Under Gridlock: the subway (tiles, columns, strip lights, two parked trains with the middle torn out) and the sewer (a
    /// round brick pipe, green water either side of the road). The solid shapes are .Solid's; this draws them.</summary>
    public sealed partial class GridlockView
    {
        Material _tiles = null!, _bed = null!, _ceiling = null!, _tube = null!, _bricks = null!, _slime = null!, _pave = null!, _train = null!, _seat = null!, _glassLit = null!, _concrete = null!, _rail = null!;

        void UnderMaterials()
        {
            if (_tiles != null)
                return;
            _tiles = Paint("city_tiles", Color.white, 0.45f);
            _tiles.SetTexture("_BaseMap", Tiles());
            _bed = Skin("concrete_c", new Color(0.4f, 0.38f, 0.4f), "city_bed", new Color(0.16f, 0.15f, 0.17f));
            _concrete = Skin("concrete_b", new Color(0.95f, 0.9f, 0.88f), "city_concrete", new Color(0.4f, 0.39f, 0.4f));
            _ceiling = Paint("city_ceiling", new Color(0.2f, 0.21f, 0.23f));
            _tube = Mats.Glowing(new Color(0.9f, 0.95f, 1f), (Calm.On ? new Color(1.2f, 1.4f, 1.45f) : new Color(2.2f, 2.5f, 2.6f)), "city_tube");
            _bricks = Paint("city_bricks", Color.white, 0.3f);
            _bricks.SetTexture("_BaseMap", SewerBrick());
            _slime = Mats.Glowing(new Color(0.07f, 0.17f, 0.05f), new Color(0.03f, 0.11f, 0.015f), "city_slime");
            _slime.SetFloat("_Smoothness", 0.25f);
            _train = Paint("city_train", new Color(0.62f, 0.66f, 0.7f), 0.6f, 0.55f);
            _seat = Paint("city_seat", new Color(0.9f, 0.42f, 0.1f), 0.4f);
            // LARGE: white panes right beside you, a dozen a second
            _glassLit = Mats.Glowing((Calm.On ? new Color(0.58f, 0.56f, 0.52f) : new Color(0.5f, 0.6f, 0.62f)), (Calm.On ? new Color(0.13f, 0.1f, 0.06f) : new Color(0.75f, 0.95f, 0.95f)), "city_train_glass");   // (warm and low, near the body's own tone: you ride right beside it, white panes flashed a dozen times a second over half the picture)
            _rail = Paint("city_rail", new Color(0.6f, 0.58f, 0.55f), 0.7f, 0.7f);
        }

        /// <summary>Subway tiles, 4 m to a repeat: small white ones, some cracked or grimy, with a green and gold band at eye height.</summary>
        static Texture2D Tiles()
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int row = y / 16, col = (x + row % 2 * 16) % N / 32;
                        bool gap = y % 16 < 1 || (x + row % 2 * 16) % 32 < 1;
                        float h = RockMesh.Hash(col, row, 8201), v = (float)y / N;
                        var c = new Color(0.78f, 0.77f, 0.7f) * (0.84f + 0.2f * h);
                        if (v > 0.56f && v < 0.72f)
                            c = (v < 0.595f || v > 0.69f ? new Color(0.72f, 0.5f, 0.14f) : new Color(0.06f, 0.34f, 0.26f)) * (0.8f + 0.35f * h);
                        if (h > 0.992f)
                            c *= 0.35f;   // (missing)
                        c *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(v * 5f + 0.4f * RockMesh.Hash(x / 24, 1, 8202)));   // (dirt at the foot)
                        if (gap)
                            c *= 0.55f;
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            return Tex("city_tiles", N, N, sheet);
        }

        /// <summary>Old sewer brick, 4 m to a repeat, green and black with damp.</summary>
        static Texture2D SewerBrick()
        {
            const int N = 512;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int row = y / 32, off = (x + row % 2 * 32) % N;
                        float h = RockMesh.Hash(off / 64, row, 8211), damp = RockMesh.Hash(x / 64, y / 64, 8212);
                        var c = Color.Lerp(new Color(0.5f, 0.26f, 0.17f), new Color(0.32f, 0.36f, 0.2f), damp * 0.7f) * (0.7f + 0.45f * h);
                        if (y % 32 < 3 || off % 64 < 3)
                            c = new Color(0.13f, 0.14f, 0.1f);
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            return Tex("city_sewer", N, N, sheet);
        }

        void CutLooks(Cut c)
        {
            UnderMaterials();
            bool subway = c.Dip.Id == "subway";
            GroundOver(c);
            var cuts = Breaks(c, 0.0);
            cuts.Add(c.Dip.S0 + 4.0);
            cuts.Add(c.Dip.S1 - 4.0);
            cuts.Sort();
            for (int k = 0; k < cuts.Count - 1; k++)
            {
                double len = cuts[k + 1] - cuts[k];
                int n = Math.Max(1, (int)Math.Ceiling(len / 6.0));
                for (int q = 0; q < n && len > 0.05; q++)
                    Length(c, cuts[k] + len * q / n, cuts[k] + len * (q + 1) / n, subway);
            }
            foreach (var w in CutWalls(c))
                WallLook(c, w.A, w.B, w.Out, w.Bottom, w.Top, w.S, w.S0, w.S1, subway);
            foreach (double s in new[] { c.Roof0, c.Roof1 })
                Mouth(c, s, subway);
            if (subway)
                Station(c);
            else
                Sewer(c);
        }

        /// <summary>The pavement over and round a tunnel, in pieces of 8 m.</summary>
        void GroundOver(Cut c)
        {
            int nx = (int)c.Dig.Size.X, nz = (int)c.Dig.Size.Y;
            for (int j0 = 0; j0 < nz; j0 += 8)
                for (int i0 = 0; i0 < nx; i0 += 8)
                {
                    var m = new RockMesh();
                    var low = new RockMesh();
                    for (int j = j0; j < Math.Min(j0 + 8, nz); j++)
                        for (int i = i0; i < Math.Min(i0 + 8, nx); i++)
                        {
                            Vec2 a = c.Dig.Position + V(i, j), b = a + V(1, 0), d = a + V(1, 1), e = a + V(0, 1);
                            var g = c.Top;
                            if (!c.Hole[i, j] && !c.Hole[i + 1, j] && !c.Hole[i + 1, j + 1] && !c.Hole[i, j + 1])
                                m.Quad(U(a, g[i, j]), U(b, g[i + 1, j]), U(d, g[i + 1, j + 1]), U(e, g[i, j + 1]), Vector3.up, 6f);
                            var f = c.Floor;
                            if ((c.Hole[i, j] || c.Hole[i + 1, j] || c.Hole[i + 1, j + 1] || c.Hole[i, j + 1]) && f[i, j] > -3f)   // (a ramp's own floor, under its road and sides: nothing shows through at a bend)
                                low.Quad(U(a, f[i, j] - 0.02), U(b, f[i + 1, j] - 0.02), U(d, f[i + 1, j + 1] - 0.02), U(e, f[i, j + 1] - 0.02), Vector3.up, 4f);
                        }
                    low.Commit(Root, "ramp floor", _bed, false);
                    m.Commit(Root, "pavement", _pave, false);
                }
        }

        /// <summary>One length of floor, road and ceiling between two lap distances on one straight.</summary>
        void Length(Cut c, double s0, double s1, bool subway)
        {
            double mid = (s0 + s1) * 0.5, hw = s0 < c.Dip.S0 + 3.9 || s1 > c.Dip.S1 - 3.9 ? c.Dip.HalfW + 2.0 : c.Dip.HalfW + 0.1;
            bool roof = c.Dip.RoofedAt(mid);
            double y0 = -c.Dip.DepthAt(s0) + 0.02, y1 = -c.Dip.DepthAt(s1) + 0.02, half = W * 0.5;
            RockMesh side = new RockMesh(), road = new RockMesh(), top = new RockMesh(), line = new RockMesh(), wet = new RockMesh();
            void Strip(RockMesh m, double u0, double u1, double lift, Vector3 face, float tile = 4f)
                => m.Quad(U(Mitred(s0, u0, mid), y0 + lift), U(Mitred(s0, u1, mid), y0 + lift), U(Mitred(s1, u1, mid), y1 + lift), U(Mitred(s1, u0, mid), y1 + lift), face, tile);
            Strip(side, -hw, -half, 0.0, Vector3.up);
            Strip(side, half, hw, 0.0, Vector3.up);
            Strip(road, -half, 0.0, 0.0, Vector3.up, 6f);
            Strip(road, 0.0, half, 0.0, Vector3.up, 6f);
            foreach (double k in new[] { -1.0, 1.0 })
                Strip(line, k * (half - 0.12), k * (half + 0.12), 0.03, Vector3.up);
            if (!subway && roof)
                foreach (double k in new[] { -1.0, 1.0 })
                    Strip(wet, k * (half + 0.45), k * (hw - 0.05), 0.05, Vector3.up, 5f);
            side.Commit(Root, "tunnel side", subway ? _concrete : _bed, false);
            road.Commit(Root, "tunnel road", subway ? _bed : _asphalt, false);
            line.Commit(Root, "edge line", _yellow, false);
            wet.Commit(Root, "green water", _slime, false);
            if (!roof)
                return;
            const int N = 10;
            for (int k = 0; k < N; k++)
            {
                double u0 = -hw + 2 * hw * k / N, u1 = -hw + 2 * hw * (k + 1) / N;
                double Arch(double u, double y) => subway ? Math.Min(-0.4, y + 6.5) : Math.Min(-0.35, y + 4.2 + 3.1 * Math.Sqrt(Math.Max(0.0, 1.0 - u * u / (hw * hw))));
                top.Quad(U(Mitred(s0, u0, mid), Arch(u0, y0)), U(Mitred(s0, u1, mid), Arch(u1, y0)), U(Mitred(s1, u1, mid), Arch(u1, y1)), U(Mitred(s1, u0, mid), Arch(u0, y1)), Vector3.down, 4f);
            }
            top.Commit(Root, "tunnel roof", subway ? _ceiling : _bricks, false);
        }

        void WallLook(Cut c, Vec2 a, Vec2 b, Vec2 outw, double y0, double y1, double s, double s0, double s1, bool subway)
        {
            var m = new RockMesh();
            var inw = U(-outw) - U(Vec2.Zero);
            double f0 = -c.Dip.DepthAt(s0), f1 = -c.Dip.DepthAt(s1);
            // (a wall's texture runs from the floor's level up, 4 m to a repeat)
            float len = Vec2.Distance(a, b);
            int i = m.Vertex(U(a, y0), inw, new Vector2(0f, (float)((y0 - f0) / 4.0)), 1f);
            m.Vertex(U(b, y0), inw, new Vector2(len / 4f, (float)((y0 - f1) / 4.0)), 1f);
            m.Vertex(U(b, y1), inw, new Vector2(len / 4f, (float)((y1 - f1) / 4.0)), 1f);
            m.Vertex(U(a, y1), inw, new Vector2(0f, (float)((y1 - f0) / 4.0)), 1f);
            bool front = Vector3.Dot(Vector3.Cross(U(b, y0) - U(a, y0), U(b, y1) - U(a, y0)), inw) > 0f;
            m.Index(i, front ? i + 1 : i + 2, front ? i + 2 : i + 1);
            m.Index(i, front ? i + 2 : i + 3, front ? i + 3 : i + 2);
            bool roof = c.Dip.RoofedAt(s);
            m.Commit(Root, "tunnel wall", subway ? _tiles : roof ? _bricks : _concrete, false);
            if (roof)
                return;
            var cap = new RockMesh();
            Bar(cap, a + outw * (float)(CutWall * 0.5), b + outw * (float)(CutWall * 0.5), (float)CutWall + 0.2f, -0.05, y1 + 0.02);
            cap.Commit(Root, "kerb wall", _stone, false);
        }

        /// <summary>The lintel over a tunnel's mouth.</summary>
        void Mouth(Cut c, double s, bool subway)
        {
            var d = DirAtLap(s) * (s == c.Roof0 ? 1f : -1f);
            var r = new Vec2(-d.Y, d.X) * (float)(c.Dip.HalfW + 0.8);
            var at = T.AtLap(s) + d * 0.45f;
            var m = new RockMesh();
            Bar(m, at - r, at + r, 1.0f, subway ? -1.7 : -1.2, 1.5);
            m.Commit(Root, "mouth", subway ? _tiles : _concrete);
        }

        /// <summary>Lights, columns and rails; the parked trains.</summary>
        void Station(Cut c)
        {
            RockMesh tube = new RockMesh(), iron = new RockMesh(), rail = new RockMesh();
            int k = 0;
            for (double s = c.Roof0 + 3.0; s < c.Roof1 - 1.0; s += 6.0, k++)
            {
                var p = T.AtLap(s);
                var d = DirAtLap(s);
                var r = new Vec2(-d.Y, d.X);
                double y = -c.Dip.DepthAt(s);
                foreach (float side in new[] { -1f, 1f })
                {
                    var q = p + r * side * 3.4f;
                    Bar(tube, q - d * (Calm.On ? 3.05f : 1.5f), q + d * (Calm.On ? 3.05f : 1.5f),   /* (calm: one line of light, no gaps) */
                        0.22f, Math.Min(-0.62, y + 6.2), Math.Min(-0.5, y + 6.32));
                    var post = p + r * side * (float)(c.Dip.HalfW - 0.35);
                    if (!InShell(s))
                        Bar(iron, post - d * 0.22f, post + d * 0.22f, 0.44f, y, Math.Min(-0.4, y + 6.5));
                }
                Bar(iron, p - r * (float)c.Dip.HalfW, p + r * (float)c.Dip.HalfW, 0.5f, Math.Min(-0.9, y + 5.98), Math.Min(-0.38, y + 6.5));
                if (k % 2 == 0)
                    CityLight(p, y + 5.2, Col(0.86, 0.95, 1.0), 19.0, 78.0);
            }
            var cuts = Breaks(c, 0.0);
            for (int i = 0; i < cuts.Count - 1; i++)
            {
                double s0 = cuts[i], s1 = cuts[i + 1], mid = (s0 + s1) * 0.5;
                if (!c.Dip.RoofedAt(mid))
                    continue;
                int n = Math.Max(1, (int)Math.Ceiling((s1 - s0) / 2.0));
                for (int q = 0; q < n && s1 - s0 > 0.05; q++)
                    foreach (double lat in new[] { -2.6, -1.1, 1.1, 2.6 })
                    {
                        double u0 = s0 + (s1 - s0) * q / n, u1 = s0 + (s1 - s0) * (q + 1) / n;
                        Vector3 P(double u, double l) => U(Mitred(u, l, mid), -c.Dip.DepthAt(u) + 0.075);
                        rail.Quad(P(u0, lat - 0.055), P(u0, lat + 0.055), P(u1, lat + 0.055), P(u1, lat - 0.055), Vector3.up, 3f);
                    }
            }
            tube.Commit(Root, "strip light", _tube, false);
            iron.Commit(Root, "subway iron", _iron, false);
            rail.Commit(Root, "rails", _rail, false);
            foreach (var sh in T.Shells)
                Trains(sh);
        }

        bool InShell(double s) => T.Shells.Exists(sh => s > sh.S0 - 0.8 && s < sh.S1 + 0.8);

        /// <summary>Two trains side by side, the walls between them gone: you drive in at their ends and out at the others. Their far
        /// sides are the tunnel's walls: windows, doors, seats, straps.</summary>
        void Trains(KartShell sh)
        {
            double len = sh.S1 - sh.S0, y = GroundH(T.AtLap((sh.S0 + sh.S1) * 0.5)), m = (sh.S0 + sh.S1) * 0.5;
            RockMesh skin = new RockMesh(), glass = new RockMesh(), seat = new RockMesh(), pole = new RockMesh(), light = new RockMesh();
            Vec2 At(double s, double lat) => Mitred(s, lat, m);
            foreach (double side in new[] { -1.0, 1.0 })
            {
                double w = side * (sh.HalfW - 0.12);
                // the side: a skirt, a window band broken by doors, the curve into the roof
                Bar(skin, At(sh.S0, w), At(sh.S1, w), 0.2f, y, y + 1.15);
                Bar(skin, At(sh.S0, w), At(sh.S1, w), 0.2f, y + 2.7, y + 4.2);
                for (double s = sh.S0; s < sh.S1 - 0.5; s += len / 8.0)
                {
                    double e = s + len / 8.0;
                    Bar(skin, At(s, w), At(s + 0.5, w), 0.22f, y + 1.1, y + 2.75);
                    Bar(glass, At(s + 0.5, w * 1.004), At(e, w * 1.004), 0.12f, y + 1.15, y + 2.7);
                    bool door = (int)Math.Round((s - sh.S0) / (len / 8.0)) % 3 == 1;
                    if (!door)
                    {
                        Bar(seat, At(s + 0.6, side * (sh.HalfW - 0.6)), At(e - 0.1, side * (sh.HalfW - 0.6)), 0.75f, y + 0.4, y + 0.55);
                        Bar(seat, At(s + 0.6, side * (sh.HalfW - 0.3)), At(e - 0.1, side * (sh.HalfW - 0.3)), 0.12f, y + 0.55, y + 1.15);
                    }
                    var p = At(s + 0.25, side * (sh.HalfW - 1.35));
                    Bar(pole, p - V(0.04, 0), p + V(0.04, 0), 0.08f, y, y + 4.4);
                }
                // the roof of each train: up from its side, over, and down to a torn edge above the road
                var arc = new[] { (sh.HalfW - 0.05, 4.1), (sh.HalfW - 0.45, 4.9), (sh.HalfW - 1.4, 5.35), (sh.HalfW - 3.2, 5.55), (sh.HalfW - 5.4, 5.5) };
                for (int k = 0; k < arc.Length - 1; k++)
                    for (int q = 0; q < 8; q++)
                    {
                        double s0 = sh.S0 + len * q / 8, s1 = sh.S0 + len * (q + 1) / 8;
                        double torn = k == arc.Length - 2 ? 0.7 * RockMesh.Hash(q, k, 8221) : 0.0;
                        Vector3 a = U(At(s0, side * arc[k].Item1), y + arc[k].Item2), b = U(At(s1, side * arc[k].Item1), y + arc[k].Item2);
                        Vector3 c = U(At(s1, side * (arc[k + 1].Item1 + torn)), y + arc[k + 1].Item2), d = U(At(s0, side * (arc[k + 1].Item1 + torn)), y + arc[k + 1].Item2);
                        skin.Quad(a, b, c, d, Vector3.down, 3f);
                        skin.Quad(a, b, c, d, Vector3.up, 3f);
                    }
                Bar(light, At(sh.S0 + 1.0, side * (sh.HalfW - 2.6)), At(sh.S1 - 1.0, side * (sh.HalfW - 2.6)), 0.3f, y + 5.36, y + 5.44);
                Bar(pole, At(sh.S0 + 0.3, side * (sh.HalfW - 1.35)), At(sh.S1 - 0.3, side * (sh.HalfW - 1.35)), 0.07f, y + 4.36, y + 4.43);
                // the cab ends' frames: you see what you're driving into
                foreach (double s in new[] { sh.S0, sh.S1 })
                {
                    Bar(skin, At(s, side * (sh.HalfW - 0.1)), At(s, side * (sh.HalfW - 1.1)), 0.35f, y, y + 4.3);
                    Bar(light, At(s - 0.2, side * (sh.HalfW - 0.4)), At(s - 0.2, side * (sh.HalfW - 0.8)), 0.12f, y + 0.8, y + 1.1);
                }
            }
            skin.Commit(Root, "train", _train, false);
            glass.Commit(Root, "train windows", _glassLit, false);
            seat.Commit(Root, "seats", _seat, false);
            pole.Commit(Root, "poles", _rail, false);
            light.Commit(Root, "train lights", _tube, false);
            CityLight(T.AtLap(m), y + 4.4, Col(1.0, 0.93, 0.78), 18.0, 70.0);
        }

        void Sewer(Cut c)
        {
            RockMesh rib = new RockMesh(), cage = new RockMesh();
            int k = 0;
            for (double s = c.Roof0 + 4.0; s < c.Roof1 - 1.0; s += 9.0, k++)
            {
                var p = T.AtLap(s);
                var d = DirAtLap(s);
                var r = new Vec2(-d.Y, d.X);
                double y = -c.Dip.DepthAt(s);
                float side = k % 2 == 0 ? 1f : -1f;
                var q = p + r * side * (float)(c.Dip.HalfW - 0.25);
                Bar(cage, q - d * 0.35f, q + d * 0.35f, 0.4f, y + 3.4, y + 3.8);
                CityLight(p + r * side * 4.5f, y + 3.9, Calm.On ? Col(1.0, 0.76, 0.42) : k % 3 == 2 ? Col(0.55, 1.0, 0.5) : Col(1.0, 0.72, 0.4), Calm.On ? 22.0 : 19.0, Calm.On ? 70.0 : 90.0);
                for (int i = 0; i < 10; i++)
                {   // a rib of darker stone round the pipe
                    double u0 = -7.45 + 1.49 * i, u1 = u0 + 1.49;
                    double Y(double u) => y + 4.1 + 3.1 * Math.Sqrt(Math.Max(0.0, 1.0 - u * u / 57.0));
                    Vec2 a = p + r * (float)u0, b = p + r * (float)u1;
                    rib.Quad(U(a - d * 0.35f, Math.Min(-0.45, Y(u0))), U(a + d * 0.35f, Math.Min(-0.45, Y(u0))), U(b + d * 0.35f, Math.Min(-0.45, Y(u1))), U(b - d * 0.35f, Math.Min(-0.45, Y(u1))), Vector3.down, 3f);
                }
            }
            rib.Commit(Root, "sewer rib", _concrete, false);
            cage.Commit(Root, "sewer lamp", _lamp, false);
        }

        /// <summary>The city's own lamps (flat 1 / d² falloff: strong ones).</summary>
        readonly List<(Light L, Color C, float I)> _lights = new List<(Light, Color, float)>();

        void CityLight(Vec2 p, double y, Rgba c, double range, double energy)
        {
            if (Draws && Lights.Omni(Root, W3(p, y), c, range, energy) is Light l)
                _lights.Add((l, l.color, l.intensity));
        }
    }
}
