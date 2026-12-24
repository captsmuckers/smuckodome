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
    /// SUNNY BOARDWALK (track id "beach", the 2026-12-21 rework): a pleasure pier that was the grandest on the coast in about 1958, on the last hot
    /// evening of the season. Up the promenade past its hotels, over the old wooden rollercoaster (its track is the road), into the clown's mouth
    /// and out at his ear, out over the sea on the pier's old boards, through the ghost train and home over the sand past the bar. The course, its
    /// land and its timed hazards are Core's <see cref="BeachTrack"/>. This file: the land and the road; .Solid what stops a kart; .Skins the surfaces;
    /// .Sea the water, the sky and the light; .Front the promenade; .Coaster; .Fun the funhouse, its clown and its mirrors; .Pier with the big wheel; .Ghost;
    /// .Sands the beach and its bar; .Crew who's there (stand-ins by slot); .Hazards what moves (<see cref="BeachMotion"/>). All of it is made in
    /// code; it needs no packs.
    /// </summary>
    public sealed partial class BeachView : KitView
    {
        BeachTrack B => (BeachTrack)T;
        KartLand Ln => B.Land;

        protected override void Define()
        {
            Look["top"] = Col(0.44, 0.42, 0.66);
            Look["horizon"] = Col(0.98, 0.68, 0.56);
            Look["haze"] = Col(0.98, 0.68, 0.56);
            Look["ground"] = Col(0.5, 0.38, 0.34);
            Look["clouds"] = 0.2;
            Look["ambient"] = 1.5;
            Look["sun"] = 2.5;
            Look["sun_color"] = Col(1.0, 0.72, 0.46);
            Look["sun_rot"] = new List<object?> { -SunDeg, 38.5, 0.0 };
            Look["fog"] = Col(0.93, 0.66, 0.6);
            Look["fog_begin"] = 90.0;
            Look["fog_end"] = 900.0;
            Look["exposure"] = 1.05;
        }

        protected override void BuildScene()
        {
            Heights();
            MeshBuild.HeightField(Root, _h, Ln.NX, Ln.NZ, Ln.Cell, Ln.Origin);
            Collider(V3(900, 1, 900), V3(60, -12.0, 0));   // (nothing falls for ever)
            Solids_();
            if (!Draws)
                return;
            Later(Skins);
            Later(Sky);
            Later(Land);
            Later(Country);
            Later(Road);
            Later(Sea);
            Later(Front);
            Later(Coaster);
            Later(() => _fab = new Fab());   // (lamps in there)
            Later(Funhouse);
            Later(() => _fab = new Fab(Wide));
            Later(Pier);
            Later(BigWheel);
            Later(() => _fab = new Fab());
            Later(GhostTrain);
            Later(() => _fab = new Fab(Wide));
            Later(Sands);
            Later(Crew);
            Later(HazardLooks);
            Later(CommitBulbs);
        }

        /// <summary>(no grandstand: the people here are watching the sunset)</summary>
        protected override void Stands() { }

        // ------------------------------------------------------------------ small things

        static float Hs(int i, int k, int seed) => RockMesh.Hash(i, k, seed);
        static float Soft(double a, double b, double x) => (float)GdMath.SmoothStep(a, b, x);
        static Vector3 Way(Vec2 d) => U(d) - U(Vec2.Zero);
        static Quaternion Along(Vec2 d) => Quaternion.LookRotation(Way(d), Vector3.up);
        /// <summary>Local +z along d, +x to the driver's right, y up from height y.</summary>
        static Matrix4x4 Frame(Vec2 c, double y, Vec2 d) => Matrix4x4.TRS(U(c, y), Along(d), Vector3.one);
        static Vector3 P(double x, double y, double z) => U(V(x, z), y);
        static Color C3(double r, double g, double b) => new Color((float)r, (float)g, (float)b);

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

        /// <summary>Which way the road goes s metres round the lap, over `soft` metres either way.</summary>
        Vec2 Going(double s, double soft = 0.6) => Vec2.Normalize(T.AtLap(GdMath.FPosMod(s + soft, T.LapLen)) - T.AtLap(GdMath.FPosMod(s - soft, T.LapLen)));

        /// <summary>A spot s metres round the lap, lat metres to the driver's right.</summary>
        Vec2 Q(double s, double lat, double soft = 0.6)
        {
            s = GdMath.FPosMod(s, T.LapLen);
            var d = Going(s, soft);
            return T.AtLap(s) + new Vec2(-d.Y, d.X) * (float)lat;
        }

        /// <summary>The lap's distance at waypoint i, t of the way to the next.</summary>
        double Sm(int i, double t = 0.0) => T.Cum[i] + t * Vec2.Distance(Wp[i], Wp[(i + 1) % Wp.Count]);

        /// <summary>Metres round the lap where the road's nearest p.</summary>
        double LapNear(Vec2 p)
        {
            int i = T.RoadDist(p).I;
            return Sm(i, Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]).T);
        }

        KartHazard Haz(string id) => T.Hazards.Find(h => h.Id == id)!;
        KartShell Ghosts => T.Shells[0];
        Rect2 Fun => T.Rooms[0].Floor;
        bool InFun(Vec2 p, double grow = 0.0) => Fun.Grow((float)grow).HasPoint(p);

        // where the road changes (metres round the lap)
        double SClimb => Sm(BeachTrack.Climb, 0.02);
        double SFoot => Sm(BeachTrack.Foot, 0.72);
        double SPier => Sm(17, 0.62);
        double SPierEnd => Sm(23, 0.62);
        double SSand => Ghosts.S1 + 2.0;
        double SHome => Sm(28, 0.35);

        // ------------------------------------------------------------------ the land

        float[] _h = Array.Empty<float>();

        /// <summary>What the karts drive on: Core's heightmap wherever one belongs; past every wall the ground as it's drawn (so nothing that gets over a
        /// rail hangs in the air on the coaster's bank).</summary>
        void Heights()
        {
            _h = (float[])Ln.H.Clone();
            for (int iz = 0; iz < Ln.NZ; iz++)
                for (int ix = 0; ix < Ln.NX; ix++)
                {
                    var p = Ln.Origin + V(ix * Ln.Cell, iz * Ln.Cell);
                    if (RoadDist(p) < 12.3 || ShortcutDist(p) < 5.9 || Out(p) > -1.0)
                        continue;
                    _h[iz * Ln.NX + ix] = (float)Low(p);
                }
        }

        /// <summary>The ground's height as the collider has it: its own two triangles a cell.</summary>
        double Lie(Vec2 p)
        {
            double fx = ((double)p.X - Ln.Origin.X) / Ln.Cell, fz = ((double)p.Y - Ln.Origin.Y) / Ln.Cell;
            int ix = Math.Clamp((int)Math.Floor(fx), 0, Ln.NX - 2), iz = Math.Clamp((int)Math.Floor(fz), 0, Ln.NZ - 2);
            double u = GdMath.Clamp(fx - ix, 0.0, 1.0), v = GdMath.Clamp(fz - iz, 0.0, 1.0);
            int k = iz * Ln.NX + ix;
            double a = _h[k], b = _h[k + 1], c = _h[k + Ln.NX + 1], d = _h[k + Ln.NX];
            return u >= v ? a + (b - a) * u + (c - b) * v : a + (c - d) * u + (d - a) * v;
        }

        Vector3 L(Vec2 p, double lift = 0.0) => U(p, Lie(p) + lift);

        /// <summary>How far out to sea p is (m; below 0 = on land): the shore runs north to south, then west.</summary>
        static double Out(Vec2 p)
        {
            double south = GdMath.Lerp(74.0, 66.0, GdMath.SmoothStep(40.0, 80.0, p.X)) + 3.0 * Math.Sin(p.X * 0.045);
            return Math.Max(p.X - 124.0 - 2.0 * Math.Sin(p.Y * 0.06), p.Y - south);
        }

        /// <summary>The ground as it's drawn: sand under the coaster and the pier (they stand on their own legs), the dunes where the road goes over them, the beach going
        /// down into the sea.</summary>
        double Low(Vec2 p)
        {
            double d = RoadDist(p), y = 0.0;
            if (p.X > -9 && p.X < 74 && p.Y > 30)
            {
                double s = LapNear(p);
                if (s > SSand - 4.0 && s < SHome + 6.0)
                    y = Ln.ProfAt(s) * (1.0 - 0.5 * Soft(9.0, 26.0, d));
            }
            if (p.X > 9.5 && !InFun(p, 3.0))
                y += Soft(10.5, 17.0, d) * (0.55 * (Noise(p, 11f, 9702) - 0.62) + 0.3 * (Noise(p, 4.6f, 9703) - 0.5));
            double o = Out(p);
            return GdMath.Lerp(y, -3.4, GdMath.SmoothStep(-7.0, 17.0, o)) - (o > 17.0 ? Math.Min(6.0, (o - 17.0) * 0.05) : 0.0);
        }

        /// <summary>The country past the course: the town's hills to the west and north, the shore going on both ways.</summary>
        double Far(Vec2 p)
        {
            double y = Low(p), o = Out(p);
            double west = Math.Max(0.0, -46.0 - p.X), north = Math.Max(0.0, -128.0 - p.Y), e = Math.Sqrt(west * west + north * north);
            double up = Soft(0, 90, e) * (5 + 8 * Noise(p, 60f, 9704)) + Soft(60, 420, e) * (16 + 74 * Noise(p, 150f, 9705));
            return y + up * Soft(-14.0, -90.0, o);
        }

        /// <summary>The ground's colour at p: dry sand, wet sand, the wrack line, trodden paths, the hills' scorched grass.</summary>
        Color Earth(Vec2 p, double y, float steep)
        {
            float n = Noise(p, 9f, 9711), n2 = Noise(p, 27f, 9712), n3 = Noise(p, 2.3f, 9713);
            var c = Color.Lerp(new Color(0.8f, 0.62f, 0.42f), new Color(0.93f, 0.76f, 0.55f), n * 0.7f + n2 * 0.3f) * (0.88f + 0.2f * n3);
            double o = Out(p);
            c = Color.Lerp(c, new Color(0.52f, 0.39f, 0.29f), Soft(-4.5, 0.5, o + 1.5 * (n3 - 0.5)));   // (wet)
            c = Color.Lerp(c, new Color(0.3f, 0.26f, 0.16f), 0.7f * Soft(0.6, 0.75, Noise(p, 1.7f, 9714)) * (1f - Soft(0.0, 1.6, Math.Abs(o + 6.5 - 1.6 * n))));   // (weed)
            float hill = Soft(1.5, 7.0, y);
            c = Color.Lerp(c, Color.Lerp(new Color(0.42f, 0.4f, 0.2f), new Color(0.66f, 0.53f, 0.27f), n2), hill);
            c = Color.Lerp(c, new Color(0.56f, 0.4f, 0.33f), hill * Soft(0.5, 1.1, steep));
            c.a = 1f;
            return c;
        }

        Material _earth = null!;

        void Land()
        {
            const double Cell = 24.0;
            for (double z = -176; z < 112; z += Cell)
                for (double x = -56; x < 160; x += Cell)
                {
                    var c = V(x + Cell * 0.5, z + Cell * 0.5);
                    if (Out(c) > 40.0 || Fun.Grow(-15f).HasPoint(c))
                        continue;
                    int n = RoadDist(c) < 40 ? 16 : 8;
                    double q = Cell / n, X = x, Z = z;
                    Ground("sand", n + 1, n + 1, (i, j) => V(X + i * q, Z + j * q), Far, Earth, 5f, (float)Math.Max(1.0, q * 0.7), (i, j) =>
                    {
                        var p = V(X + (i + 0.5) * q, Z + (j + 0.5) * q);
                        return Out(p) > 26.0 || InFun(p, -1.0) || p.X < -5.0 && p.Y > -100 && p.Y < 64;   // (the promenade's own paving)
                    });
                }
        }

        void Country()
        {
            const double Cell = 90.0;
            for (double z = -626; z < 652; z += Cell)
                for (double x = -596; x < 160; x += Cell)
                {
                    if (Out(V(x, z)) > 30.0 && Out(V(x + Cell, z)) > 30.0)
                        continue;
                    double X = x, Z = z;
                    Ground("country", 11, 11, (i, j) => V(X + i * 9.0, Z + j * 9.0), p => p.X > -52 && p.X < 156 && p.Y > -172 && p.Y < 108 ? Far(p) - 0.4 : Far(p), Earth, 9f, 6f, (i, j) =>
                    {
                        Vec2 a = V(X + i * 9.0, Z + j * 9.0), b = a + V(9, 9);
                        return a.X > -56 && b.X < 160 && a.Y > -176 && b.Y < 112 || Out(b) > 40.0 && Out(a) > 40.0;
                    });
                }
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
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        var p = at(i, j);
                        double y = high(p);
                        double gx = (high(p + V(eps, 0)) - y) / eps, gz = (high(p + V(0, eps)) - y) / eps;
                        v.Add(U(p, y));
                        n.Add((Way(V(-gx, -gz)) + Vector3.up).normalized);
                        c.Add(tint(p, y, (float)Math.Sqrt(gx * gx + gz * gz)));
                        uv.Add(new Vector2(p.X, p.Y) / tile);
                    }
                Away.Post(() =>
                {
                    var m = new Mesh { name = name };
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

        // ------------------------------------------------------------------ the road

        /// <summary>The corner of a line lat metres to the right at waypoint i, mitred.</summary>
        Vec2 Corner(int i, double lat)
        {
            int n = Wp.Count;
            Vec2 p = Wp[(i + n - 1) % n], q = Wp[i % n], z = Wp[(i + 1) % n];
            Vec2 d0 = Vec2.Normalize(q - p), d1 = Vec2.Normalize(z - q), n0 = new Vec2(-d0.Y, d0.X), n1 = new Vec2(-d1.Y, d1.X), m = Vec2.Normalize(n0 + n1);
            return q + m * (float)(lat / Math.Max(0.5, Vec2.Dot(m, n0)));
        }

        /// <summary>The spot at lat on segment i, t of its way: lines along the road that bend with it, all at one t.</summary>
        Vec2 Line(int i, double t, double lat) => Vec2.Lerp(Corner(i, lat), Corner(i + 1, lat), (float)t);

        /// <summary>The same, s metres round the lap.</summary>
        Vec2 LineAt(double s, double lat)
        {
            s = GdMath.FPosMod(s, T.LapLen);
            int i = 0;
            while (i < Wp.Count - 1 && T.Cum[i + 1] <= s)
                i++;
            return Line(i, (s - T.Cum[i]) / Vec2.Distance(Wp[i], Wp[(i + 1) % Wp.Count]), lat);
        }

        /// <summary>Which way the road's line goes there (its own bend spread over the metre either side).</summary>
        Vec2 LineWay(double s, double lat) => Vec2.Normalize(LineAt(s + 0.8, lat) - LineAt(s - 0.8, lat));

        /// <summary>A ribbon laid along the road from s0 to s1 metres, lat0 to lat1 to its right: u across and v along in repeats of the texture
        /// (tu, tv metres). In pieces of 12 m where there are lamps, 40 m where not.</summary>
        void Ribbon(string name, Material m, double s0, double s1, double lat0, double lat1, double lift, float tu, float tv, Func<Vec2, bool>? skip = null, double step = 1.5, Func<Vec2, double>? high = null, int across = 0, bool shadow = false)
        {
            int nu = across > 0 ? across : Math.Max(1, (int)Math.Ceiling((lat1 - lat0) / 3.1));
            var cuts = new List<double>();
            for (double s = s0; s < s1 - 1e-6;)
            {
                cuts.Add(s);
                double e = Math.Min(s1, s + step);
                for (int lap = 0; lap < 2; lap++)
                    for (int i = 0; i <= Wp.Count; i++)
                        if (T.Cum[i] + lap * T.LapLen > s + 0.01 && T.Cum[i] + lap * T.LapLen < e)
                            e = T.Cum[i] + lap * T.LapLen;
                s = e;
            }
            cuts.Add(s1);
            RockMesh? r = null;
            double from = s0;
            for (int k = 0; k < cuts.Count - 1; k++)
            {
                if (r == null || cuts[k] - from > (InFun(LineAt(s0 + 3, 0)) || s0 >= Ghosts.S0 - 0.1 && s0 < Ghosts.S1 - 1 ? 11.9 : Wide))
                {
                    r?.Commit(Root, name, m, shadow);
                    r = new RockMesh();
                    from = cuts[k];
                }
                double sm = (cuts[k] + cuts[k + 1]) * 0.5;
                // (on the segment itself, so both ends of a piece are on its own straight)
                double wrap = GdMath.FPosMod(sm, T.LapLen), off = sm - wrap;
                int seg = 0;
                while (seg < Wp.Count - 1 && T.Cum[seg + 1] <= wrap)
                    seg++;
                double len = Vec2.Distance(Wp[seg], Wp[(seg + 1) % Wp.Count]);
                double t0 = (cuts[k] - off - T.Cum[seg]) / len, t1 = (cuts[k + 1] - off - T.Cum[seg]) / len;
                for (int u = 0; u < nu; u++)
                {
                    double a = GdMath.Lerp(lat0, lat1, (double)u / nu), b = GdMath.Lerp(lat0, lat1, (u + 1.0) / nu);
                    Vec2 p00 = Line(seg, t0, a), p10 = Line(seg, t0, b), p01 = Line(seg, t1, a), p11 = Line(seg, t1, b);
                    if (skip != null && skip((p00 + p11) * 0.5f))
                        continue;
                    Vector3 H(Vec2 p) => high != null ? U(p, high(p) + lift) : L(p, lift);
                    Vector3 v00 = H(p00), v10 = H(p10), v01 = H(p01), v11 = H(p11);
                    var n = Vector3.Cross(v01 - v00, v10 - v00).normalized;
                    if (n.y < 0f) n = -n;
                    int q = r.Vertex(v00, n, new Vector2((float)a / tu, (float)cuts[k] / tv), 1f);
                    r.Vertex(v10, n, new Vector2((float)b / tu, (float)cuts[k] / tv), 1f);
                    r.Vertex(v11, n, new Vector2((float)b / tu, (float)cuts[k + 1] / tv), 1f);
                    r.Vertex(v01, n, new Vector2((float)a / tu, (float)cuts[k + 1] / tv), 1f);
                    if (Vector3.Cross(v10 - v00, v11 - v00).y > 0f) { r.Index(q, q + 1, q + 2); r.Index(q, q + 2, q + 3); }
                    else { r.Index(q, q + 2, q + 1); r.Index(q, q + 3, q + 2); }
                }
            }
            r?.Commit(Root, name, m, shadow);
        }

        bool NearStaff(Vec2 p) => ShortcutDist(p) < 2.7;

        void Road()
        {
            double lap = T.LapLen;
            const double Up = 0.055, Edge = 0.075;
            // the promenade: red tarmac gone pink, cream kerb lines, slabs either side
            Ribbon("prom", _prom, SHome, lap + SClimb, -6, 6, Up, 6f, 6f);
            foreach (double s in new[] { -1.0, 1.0 })
                Ribbon("prom line", _creamLine, SHome, lap + SClimb, s > 0 ? 5.45 : -5.75, s > 0 ? 5.75 : -5.45, Edge, 2f, 4f);
            Ribbon("prom slabs", _slabs, SHome, lap + SClimb, 6, 9.6, 0.03, 4f, 4f);
            Ribbon("prom slabs", _slabs, SHome, lap + SClimb, -9.6, -6, 0.03, 4f, 4f);
            var dash = new RockMesh();
            for (double s = SHome + 2; s < lap + SClimb - 2; s += 5.0)
                Dash(dash, s, 0.0, 1.9, 0.11, Edge);
            dash.Commit(Root, "prom dashes", (Calm.On ? Painted(new Color(0.62f, 0.45f, 0.4f)) : _whiteLine), false);
            // over the coaster: boards across, white once
            Ribbon("coaster boards", _deck, SClimb, SFoot, -6, 6, Up, 5f, 5f);
            foreach (double s in new[] { -1.0, 1.0 })
                Ribbon("coaster edge boards", _deckEdge, SClimb, SFoot, s > 0 ? 6 : -9.35, s > 0 ? 9.35 : -6, Up, 5f, 5f);
            foreach (double s in new[] { -1.0, 1.0 })
                Ribbon("coaster edge", _redLine, SClimb, SFoot, s > 0 ? 5.6 : -5.95, s > 0 ? 5.95 : -5.6, Edge, 2f, 3f, NearStaff);
            // the bend at its foot, up to the clown: the fairground's own tarmac, blue, with stars worn into it
            Ribbon("fair", _fair, SFoot, DoorIn, -6, 6, Up, 6f, 6f);
            Ribbon("fair kerb", _slabs, SFoot, DoorIn, 6, 9.6, 0.03, 4f, 4f);
            Ribbon("fair kerb", _slabs, SFoot, DoorIn, -9.6, -6, 0.03, 4f, 4f);
            Bulbline(SFoot, DoorIn);
            // through him: a crooked floor, painted
            Ribbon("tongue", _tongue, DoorIn - 5.5, DoorIn + 2, -6.6, 6.6, Up + 0.02, 6f, 6f);
            Ribbon("crooked floor", _crooked, DoorIn + 2, DoorOut + 1, -9.7, 9.7, Up, 9.6f, 9.6f, null, 1.2);
            foreach (double s in new[] { -1.0, 1.0 })
                Ribbon("crooked edge", _goldLine, DoorIn + 2, DoorOut + 1, s > 0 ? 5.6 : -5.9, s > 0 ? 5.9 : -5.6, Edge, 2f, 3f, NearStaff);
            // out by the ear and round by the water to the pier
            Ribbon("fair", _fair, DoorOut + 1, SPier, -6, 6, Up, 6f, 6f);
            Ribbon("fair kerb", _slabs, DoorOut + 1, SPier, 6, 9.6, 0.03, 4f, 4f);
            Ribbon("fair kerb", _slabs, DoorOut + 1, SPier, -9.6, -6, 0.03, 4f, 4f);
            Bulbline(DoorOut + 1, SPier);
            // the pier: boards with the sea under them
            Ribbon("pier boards", _pierDeck, SPier, SPierEnd, -9.6, 9.6, 0.045, 4.8f, 4.8f, null, 1.2, _ => 0.0);
            foreach (double s in new[] { -1.0, 1.0 })
                Ribbon("pier edge", _creamLine, SPier, SPierEnd, s > 0 ? 5.7 : -5.9, s > 0 ? 5.9 : -5.7, 0.07, 2f, 4f, null, 1.5, _ => 0.0);
            // the ghost train's own dark floor, its edges in paint that shines
            Ribbon("ghost apron", _fair, SPierEnd, Ghosts.S0, -9.6, 9.6, 0.045, 6f, 6f);
            Ribbon("ghost floor", _black, Ghosts.S0, Ghosts.S1, -9.9, 9.9, Up, 4f, 4f);
            foreach (double s in new[] { -1.0, 1.0 })
                Ribbon("ghost edge", _uvGreen, Ghosts.S0, Ghosts.S1, s > 0 ? 5.65 : -5.95, s > 0 ? 5.95 : -5.65, Edge, 2f, 4f);
            var gd = new RockMesh();
            for (double s = Ghosts.S0 + 1; s < Ghosts.S1 - 1; s += 4.0)
                Dash(gd, s, 0.55, 1.6, 0.09, Edge);
            gd.Commit(Root, "ghost dashes", (Calm.On ? Painted(new Color(0.26f, 0.15f, 0.08f)) : _uvOrange), false);
            // boards over the sand, home
            Ribbon("sand boards", _sandDeck, Ghosts.S1, SHome, -6.2, 6.2, Up, 5f, 5f, null, 1.2);
            foreach (double s in new[] { -1.0, 1.0 })
                Ribbon("sand edge", _creamLine, Ghosts.S1, SHome, s > 0 ? 5.7 : -5.95, s > 0 ? 5.95 : -5.7, Edge, 2f, 4f);
            // the way to the staff door: a ramp of the same boards, then their lino
            var sc = T.Shortcuts[0];
            var pts = new List<Vec2> { Wp[BeachTrack.StaffIn] };
            pts.AddRange(sc.Pts);
            pts.Add(Wp[BeachTrack.StaffOut]);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vec2 a = pts[i], b = pts[i + 1], d = Vec2.Normalize(b - a), r = new Vec2(-d.Y, d.X) * (float)(sc.W * 0.5);
                float len = Vec2.Distance(a, b);
                RockMesh ramp = new RockMesh(), lino = new RockMesh(), line = new RockMesh();
                int ns = Math.Max(1, (int)Math.Ceiling(len));
                for (int k = 0; k < ns; k++)
                {
                    Vec2 p = a + d * (len * k / ns), q = a + d * (len * (k + 1) / ns), mid = (p + q) * 0.5f;
                    if (RoadDist(mid) < W * 0.5 - 0.3)
                        continue;
                    bool inn = InFun(mid);
                    (inn ? lino : ramp).Quad(L(p - r * 1.1f, 0.062), L(p + r * 1.1f, 0.062), L(q + r * 1.1f, 0.062), L(q - r * 1.1f, 0.062), Vector3.up, inn ? 3f : 5f);
                    if (RoadDist(mid) > W * 0.5 + 0.6)
                        foreach (float s in new[] { -1f, 1f })
                            line.Quad(L(p + r * s * 0.9f, 0.078), L(q + r * s * 0.9f, 0.078), L(q + r * s, 0.078), L(p + r * s, 0.078), Vector3.up, 2f);
                }
                if (i > 0 && InFun(a))
                    Disc(lino, a, (float)sc.W * 0.55f, 0.058);
                ramp.Commit(Root, "staff ramp", _deck, false);
                lino.Commit(Root, "staff lino", _lino, false);
                line.Commit(Root, "staff line", _yellowLine, false);
            }
        }

        void Dash(RockMesh m, double s, double lat, double len, double half, double lift)
        {
            Vec2 p = LineAt(s, lat), q = LineAt(s + len, lat), d = Vec2.Normalize(q - p), r = new Vec2(-d.Y, d.X) * (float)half;
            m.Quad(L(p - r, lift), L(p + r, lift), L(q + r, lift), L(q - r, lift), Vector3.up, 2f);
        }

        /// <summary>The fairground's road edge: a cream line, a bulb set into it every two metres.</summary>
        void Bulbline(double s0, double s1)
        {
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Ribbon("fair line", _creamLine, s0, s1, s > 0 ? 5.6 : -5.95, s > 0 ? 5.95 : -5.6, 0.075, 2f, 4f);
                int k = 0;
                for (double at = s0 + 1; at < s1 - 0.5; at += 2.0)
                    Bulb(L(LineAt(at, s * 6.2), 0.1), 0.11f, Amber, k++ % 3);
            }
        }

        void Disc(RockMesh m, Vec2 c, float r, double lift)
        {
            const int N = 18;
            Vector3 At(int i) => L(c + V(Math.Cos(i * Math.PI * 2 / N), Math.Sin(i * Math.PI * 2 / N)) * r, lift);
            for (int i = 0; i < N; i++)
                m.Tri(L(c, lift), At(i), At(i + 1), Vector3.up, 3f);
        }

        // ------------------------------------------------------------------ bulbs

        /// <summary>The old bulbs: every one a little ball in a mesh with its neighbours, all of a mesh doing the same thing: 0..2 chase each other, 3 is steady, 4 is
        /// on its last legs, 5 has gone.</summary>
        readonly Dictionary<(int Kind, int X, int Z), PaintMesh> _bulbs = new Dictionary<(int, int, int), PaintMesh>();
        /// <summary>The pier's own bulbs hang in lengths of it, so they can dance when the wheel goes by (their middle).</summary>
        readonly List<(Transform T, Vec2 Mid)> _dancing = new List<(Transform, Vec2)>();
        const float Length_ = 17f;
        readonly Material[] _bulbM = new Material[6];
        static readonly Color Warm = new Color(1f, 0.74f, 0.36f), Amber = new Color(1f, 0.56f, 0.14f), RedB = new Color(1f, 0.16f, 0.08f), BlueB = new Color(0.16f, 0.62f, 1f), GreenB = new Color(0.2f, 0.9f, 0.4f), PinkB = new Color(1f, 0.3f, 0.5f);
        static readonly Color[] Party = { Warm, RedB, Amber, BlueB, Warm, GreenB, PinkB };
        int _bulbN;

        /// <summary>Not null: bulbs go in here instead (a sign with a switch of its own).</summary>
        PaintMesh? _into;

        void Bulb(Vector3 at, float r, Color c, int kind = 3, float dead = 0.16f)
        {
            if (_into != null)
            {
                _into.At(Matrix4x4.identity).Ball(at, new Vector3(r, r * 1.12f, r), c, 6, 4);
                return;
            }
            int n = _bulbN++;
            if (Hs(n, 1, 9721) < dead) kind = 5;
            else if (Hs(n, 2, 9721) < 0.05f) kind = 4;
            // (over the pier's deck: X 1000 and a length of the pier)
            bool pier = at.x > 129f && at.x < 156f && at.z > -30f && at.z < 78f;
            var k = pier ? (kind, 1000, Mathf.FloorToInt(at.z / Length_)) : (kind, Mathf.FloorToInt(at.x / 48f), Mathf.FloorToInt(at.z / 48f));
            if (!_bulbs.TryGetValue(k, out var m))
                _bulbs[k] = m = new PaintMesh();
            if (r >= 0.12f)
            {   // (big enough to see it's round)
                m.At(Matrix4x4.identity).Ball(at, new Vector3(r, r * 1.12f, r), kind == 5 ? C3(0.5, 0.45, 0.4) : c, r > 0.24f ? 10 : 6, r > 0.24f ? 7 : 4);
                return;
            }
            // (an eight-sided drop: many of them, all small)
            m.At(Matrix4x4.identity);
            Vector3 u = Vector3.up * r * 1.15f, x = Vector3.right * r, z = Vector3.forward * r;
            var col = kind == 5 ? C3(0.5, 0.45, 0.4) : c;
            foreach (float sy in new[] { -1f, 1f })
                for (int q = 0; q < 4; q++)
                {
                    Vector3 a = q == 0 ? x : q == 1 ? z : q == 2 ? -x : -z, b = q == 0 ? z : q == 1 ? -x : q == 2 ? -z : x;
                    m.Quad(at + u * sy, at + a, at + (a + b) * 0.62f, at + b, (a + b + u * sy).normalized, col);
                }
        }

        /// <summary>A string of bulbs hung from a to b, sagging.</summary>
        void Festoon(Vector3 a, Vector3 b, float sag, float gap, Func<int, Color>? c = null, float r = 0.1f, int kind = 3, float dead = 0.16f)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a, b) / gap));
            Vector3 At(float u) => Vector3.Lerp(a, b, u) + Vector3.down * (sag * 4f * u * (1f - u));
            for (int k = 0; k < n; k++)
            {
                _fab.Beam(_wire, At((float)k / n), At((k + 1f) / n), 0.03f);
                if (k > 0)
                    Bulb(At((float)k / n) + Vector3.down * r * 1.3f, r, c != null ? c(k) : Party[k % Party.Length], kind < 3 ? (kind + k) % 3 : kind, dead);
            }
        }

        void CommitBulbs()
        {
            var lengths = new Dictionary<int, Transform>();
            foreach (var kv in _bulbs)
            {
                var on = Root;
                if (kv.Key.X == 1000 && !lengths.TryGetValue(kv.Key.Z, out on))
                {
                    lengths[kv.Key.Z] = on = Node("pier bulbs");
                    _dancing.Add((on, V(143, -(kv.Key.Z + 0.5f) * Length_)));
                }
                kv.Value.Commit(on!, "bulbs " + kv.Key.Kind, false, _bulbM[kv.Key.Kind]);
            }
            _bulbs.Clear();
            _fab.Commit(Root, "wires", false);
        }

        const float BulbLit = 2.2f;

        void BulbFrame(float now)
        {
            // (a light runs along the strings and the bad ones stutter; calm: steady, the bad ones only dim)
            for (int k = 0; k < 3; k++)
                _bulbM[k].SetColor(EmitId, Color.white * (Calm.On ? BulbLit : Mathf.Repeat(now * 1.6f - k / 3f, 1f) < 0.5f ? 3.4f : 0.7f));
            float bad = Calm.On ? 0f : Mathf.Sin(now * 17f) + Mathf.Sin(now * 7.3f) + Mathf.Sin(now * 31f);
            _bulbM[4].SetColor(EmitId, Color.white * (Calm.On ? 0.9f : bad > 0.3f ? 3f : bad > -0.4f ? 1f : 0.12f));
        }
    }
}
