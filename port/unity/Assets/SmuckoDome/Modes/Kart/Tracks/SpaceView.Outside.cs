using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using W_ = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Star Station from outside: the hull road and its rails, the ring, the reactor's tower and the hangar seen from it, solar wings and
    /// dishes; and the greenhouse, glass and jungle.</summary>
    public sealed partial class SpaceView
    {
        static readonly Color HullTint = new Color(0.86f, 0.86f, 0.9f), HullWarm = new Color(0.92f, 0.78f, 0.6f), HullBlue = new Color(0.5f, 0.6f, 0.72f);

        void Outside()
        {
            HullRoad();
            RingOutside();
            var m = new StationMesh(null);
            Vec2 Dir(double a) => V(Math.Cos(a), Math.Sin(a));
            // the reactor's tower: a drum, a stepped cap, a crown of lights
            foreach (var (r0, y0, r1, y1, tint) in new[] { (28.7f, -9f, 28.7f, 44f, HullTint), (28.7f, 44f, 24f, 49f, HullWarm), (24f, 49f, 12f, 52f, HullTint), (12f, 52f, 10f, 60f, HullBlue), (10f, 60f, 0.1f, 62f, HullWarm) })
                m.Sheet(56, y1 - y0 > 20 ? 7 : 1, 22, (y1 - y0 + Mathf.Abs(r0 - r1)) / 8f, (u, v) => U(CoreC + Dir(u * Math.PI * 2) * Mathf.Lerp(r0, r1, v), Mathf.Lerp(y0, y1, v)), p => p - U(CoreC, p.y) + Vector3.up * (r0 != r1 ? 20 : 0), (u, v) => tint * (0.9f + 0.12f * Hs((int)(u * 14), (int)(v * 7), 9601)),
                    (u, v) => y1 - y0 > 20 && Mathf.Lerp(y0, y1, v) < 13f && RoadDist(CoreC + Dir(u * Math.PI * 2) * r0) < WallOff + 1.5);
            for (int k = 0; k < 28; k++)
            {
                double a = k * Math.PI / 14;
                for (int y = 0; y < 5; y++)
                    if (Hs(k, y, 9602) < 0.6f)
                        Tube("tower", y % 2 == 0 ? new Color(1.7f, 1.2f, 0.6f) : new Color(0.5f, 1.4f, 1.7f), U(CoreC + Dir(a) * 28.78f, 17 + y * 5.5), U(CoreC + Dir(a + 0.07) * 28.78f, 17 + y * 5.5), 0.32f);
            }
            // the hangar's outside: all of it but its open side
            var r = T.Rooms[0].Floor;
            float x0 = r.Position.X - 1.2f, z0 = r.Position.Y - 1.2f, x1 = r.End.X + 1.2f, z1 = r.End.Y + 1.2f, h = (float)T.Rooms[0].High + 1.4f;
            void Face(Vec2 a, Vec2 b, Vector3 way, Func<float, float, bool>? skip = null)
                => m.Sheet(16, 8, Vec2.Distance(a, b) / 8f, (h + 8) / 8f, (u, v) => U(Vec2.Lerp(a, b, u), -8 + (h + 8) * v), _ => way, (u, v) => (v > 0.8f ? HullWarm : HullTint) * (0.88f + 0.14f * Hs((int)(u * 8), (int)(v * 5), 9603)), skip);
            bool Mouth(float u, float v) => Math.Abs(Mathf.Lerp(x0, x1, u)) < WallOff + 1.2f && -8 + (h + 8) * v < 12f;
            Face(V(x1, z0), V(x1, z1), U(V(1, 0)));
            Face(V(x0, z0), V(x1, z0), U(V(0, -1)), Mouth);
            Face(V(x0, z1), V(x1, z1), U(V(0, 1)), Mouth);
            m.Sheet(8, 8, 7.8f, 7.8f, (u, v) => U(V(Mathf.Lerp(x0, x1, u), Mathf.Lerp(z0, z1, v)), h), _ => Vector3.up, (_, _) => HullTint * 0.9f);
            for (int k = 0; k < 7; k++)
                m.Box(U(V(Mathf.Lerp(x0 + 6, x1 - 6, Hs(k, 1, 9604)), Mathf.Lerp(z0 + 6, z1 - 6, Hs(k, 2, 9604))), h + 1.2), new Vector3(4 + 6 * Hs(k, 3, 9604), 2.4f, 4 + 6 * Hs(k, 4, 9604)), Quaternion.identity, k % 2 == 0 ? HullBlue : HullWarm, 8f);
            // the corridors' outsides
            foreach (var c in _ways)
                foreach (var (a, b) in Steps(Math.Min(c.L0, c.R0) + (c.Place == "avenue" ? 0.05 : 0.0), Math.Max(c.L1, c.R1), 5.0))
                {
                    float o = WallOff + 1.0f, top = (float)c.High + 1.6f;
                    Vector3 P(double u, float off, double y) => U(By(u, off), RoadY(u) + y);
                    // (not where it has come out into one of the great rooms)
                    bool Indoors(float off) => Array.Exists(new[] { a, (a + b) * 0.5, b }, u => InHall(By(u, off)) || InDome(By(u, off)) || (InRing(By(u, off)) && RingAngle(By(u, off)) > _ringA0 && RingAngle(By(u, off)) < _ringA1 && c.Place != "vents" && c.Place != "airlock"));
                    if (Indoors(0))
                        continue;
                    m.Quad(P(a, -o, top), P(a, o, top), P(b, o, top), P(b, -o, top), Vector3.up, HullTint, new Vector2(0, 0), new Vector2(2.4f, 0), new Vector2(2.4f, 0.6f), new Vector2(0, 0.6f));
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (Styles[c.Place].Window > 0 && side == Styles[c.Place].Side || ByChute(By((a + b) * 0.5, side * o), 2.0) || Indoors(side * o))
                            continue;
                        m.Quad(P(a, side * o, -7), P(b, side * o, -7), P(b, side * o, top), P(a, side * o, top), P(a, side * (o + 5), 0) - P(a, side * o, 0), HullTint * 0.92f, Vector2.zero, new Vector2(0.6f, 0), new Vector2(0.6f, 2.2f), new Vector2(0, 2.2f));
                    }
                }
            // the chute's outside
            var pts = ChutePts;
            for (int i = 1; i < pts.Count - 1; i++)
                m.Pipe(new[] { U(pts[i], Lie(pts[i]) + 3.0), U(pts[i + 1], Lie(pts[i + 1]) + 3.0) }, 5.6f, HullBlue, 12, 8f);
            m.Commit(Root, "station", _skin);
            Wings();
        }

        void RingOutside()
        {
            var profile = new[] { (61.5f, -6f), (61.5f, 0.6f), (61.5f, 11.4f), (60.2f, 14.6f), (56f, 16.2f), (50f, 16.8f), (44f, 16.2f), (39.8f, 14.6f), (38.5f, 11.4f), (38.5f, -6f), (50f, -9f), (61.5f, -6f) };
            for (int part = 0; part < 8; part++)
            {
                var m = new StationMesh(null);
                for (int k = 0; k < 6; k++)
                {
                    double a0 = -90 + part * 45 + k * 7.5, a1 = a0 + 7.5, am = a0 + 3.75;
                    double an = am > _ringA1 + 90 ? am - 360 : am;
                    bool inside = an > _ringA0 && an < _ringA1;
                    // (its bays as the hall inside counts them: the skylights are open here too)
                    int bay = (int)Math.Floor((a0 + 0.01 - (Math.Ceiling(_ringA0 / BayDeg) * BayDeg - BayDeg)) / BayDeg);
                    for (int q = 0; q < profile.Length - 1; q++)
                    {
                        var (r0, y0) = profile[q];
                        var (r1, y1) = profile[q + 1];
                        if (inside && (q == 1 || (((bay % 2) + 2) % 2 == 1 && q is >= 3 and <= 6)))
                            continue;
                        if ((q == 0 || q == 1 || q == 8) && RoadDist(OnRing(am, (r0 + r1) * 0.5)) < WallOff + 3.2)
                            continue;   // (a corridor goes through)
                        Vector3 P(double a, float r, float y) => U(OnRing(a, r), y);
                        var tint = (q is 3 or 7 ? HullWarm : q is 5 or 4 ? HullBlue : HullTint) * (0.88f + 0.14f * Hs(part * 6 + k, q, 9611));
                        float len = Vector2.Distance(new Vector2(r0, y0), new Vector2(r1, y1)) / 8f;
                        m.Sheet(2, 2, 1f, len, (u, v) => P(a0 + (a1 - a0) * u, Mathf.Lerp(r0, r1, v), Mathf.Lerp(y0, y1, v)), p => p - U(RingC + Vec2.Normalize(Flat(p) - RingC) * 50f, 5), (_, _) => tint);
                        if (!inside && q == 1)
                            foreach (double y in new[] { 3.5, 8.0 })
                                if (Hs(part * 6 + k, (int)y, 9612) < 0.75f)
                                    Tube("tower", new Color(1.7f, 1.2f, 0.6f), P(a0 + 1.2, 61.6f, (float)y), P(a1 - 1.2, 61.6f, (float)y), 0.4f);
                    }
                }
                m.Commit(Root, "ring outside", _skin);
            }
            // two more spokes, for show
            var s = new StationMesh(null);
            foreach (double a in new[] { 95.0, -28.0 })
                s.Pipe(new[] { U(OnRing(a, 39.5), 7.5), U(CoreC + Vec2.Normalize(OnRing(a, 39.5) - CoreC) * 28f, 7.5) }, 3.4f, HullWarm, 12, 8f);
            s.Commit(Root, "spokes", _skin);
        }

        /// <summary>The hull road's edges: plating past the shoulder, a kerb and a handrail, its underside and the trusses down to the station.</summary>
        void HullRoad()
        {
            var m = new StationMesh(null);
            var s = new StationMesh(null);
            double end = 27.4;
            int k = 0;
            foreach (var (a, b) in Steps(24.0, end, 2.4))
            {
                k++;
                Vector3 P(double u, double off, double y) => U(By(u, off), RoadY(u) + y);
                foreach (float side in new[] { -1f, 1f })
                {
                    var mid = By((a + b) * 0.5, side * 9.0);
                    if (ByChute(mid, 1.3) || InDomeWall(mid))
                        continue;
                    var into = P(a, 0, 0) - P(a, side * 9, 0);
                    m.Quad(P(a, side * 8.6, 0.04), P(b, side * 8.6, 0.04), P(b, side * 10.6, 0.04), P(a, side * 10.6, 0.04), Vector3.up, HullTint, Vector2.zero, new Vector2(0.3f, 0), new Vector2(0.3f, 0.25f), new Vector2(0, 0.25f));
                    s.Quad(P(a, side * 9.0, 0), P(b, side * 9.0, 0), P(b, side * 9.0, 0.7), P(a, side * 9.0, 0.7), into, Color.white, new Vector2(k, 0), new Vector2(k + 1, 0), new Vector2(k + 1, 0.35f), new Vector2(k, 0.35f));
                    m.Quad(P(a, side * 9.0, 0.7), P(b, side * 9.0, 0.7), P(b, side * 9.5, 0.7), P(a, side * 9.5, 0.7), Vector3.up, HullWarm, Vector2.zero, new Vector2(0.3f, 0), new Vector2(0.3f, 0.06f), new Vector2(0, 0.06f));
                    m.Quad(P(a, side * 10.6, 0.04), P(b, side * 10.6, 0.04), P(b, side * 10.6, -2.6), P(a, side * 10.6, -2.6), -into, HullTint * 0.9f, Vector2.zero, new Vector2(0.3f, 0), new Vector2(0.3f, 0.33f), new Vector2(0, 0.33f));
                    m.Pipe(new[] { P(a, side * 9.25, 0.7), P(a, side * 9.25, 2.0) }, 0.07f, HullWarm, 5);
                    m.Pipe(new[] { P(a, side * 9.25, 2.0), P(b, side * 9.25, 2.0) }, 0.06f, HullWarm, 5);
                    m.Pipe(new[] { P(a, side * 9.25, 1.4), P(b, side * 9.25, 1.4) }, 0.045f, HullWarm, 4);
                    if (k % 2 == 0)
                        Tube("hull", side < 0 ? new Color(2.4f, 0.4f, 0.2f) : new Color(0.3f, 2.2f, 0.7f), P(a, side * 9.25, 2.1), P(a, side * 9.25, 2.35), 0.1f);
                    // legs down into the dark, crossed
                    m.Pipe(new[] { P(a, side * 10, -2.4), P(b, side * 7, -16) }, 0.3f, HullBlue, 5);
                    m.Pipe(new[] { P(b, side * 10, -2.4), P(a, side * 7, -16) }, 0.3f, HullBlue, 5);
                }
                m.Quad(P(a, -10.6, -2.6), P(b, -10.6, -2.6), P(b, 10.6, -2.6), P(a, 10.6, -2.6), Vector3.down, HullTint * 0.6f, Vector2.zero, new Vector2(0.3f, 0), new Vector2(0.3f, 2.6f), new Vector2(0, 2.6f));
            }
            // the station's belly far below
            for (int q = 0; q < 26; q++)
            {
                var p = V(36 + 80 * Hs(q, 1, 9621), -22 + 40 * Hs(q, 2, 9621));
                float w = 8 + 12 * Hs(q, 3, 9621), d = 8 + 12 * Hs(q, 4, 9621), h = 4 + 7 * Hs(q, 5, 9621);
                m.Box(U(p, -20 + h * 0.5), new Vector3(w, h, d), Quaternion.identity, (q % 3 == 0 ? HullWarm : q % 3 == 1 ? HullTint : HullBlue) * 0.75f, 8f);
                if (q % 2 == 0)
                    Tube("hull", new Color(1.5f, 1.0f, 0.5f), U(p + V(-w * 0.3, 0), -20 + h + 0.05), U(p + V(w * 0.3, 0), -20 + h + 0.05), 0.25f);
            }
            m.Commit(Root, "hull road", _skin);
            s.Commit(Root, "hull kerb", _stripe);
        }

        readonly List<Transform> _dishes = new List<Transform>();

        /// <summary>Solar wings, dishes, masts: past the rails, up among the stars.</summary>
        void Wings()
        {
            var m = new StationMesh(null);
            var cells = new RockMesh();
            var frame = new RockMesh();
            foreach (var (root, away, tilt) in new[] { (U(V(104, -4), 16), new Vector3(0.95f, 0.06f, 0.3f), 24f), (U(V(108, 14), 9), new Vector3(1f, -0.05f, -0.15f), -18f), (U(V(66, -14), 22), new Vector3(0.3f, 0.55f, 0.35f), 40f), (U(V(-34, -40), 22), new Vector3(-1f, 0.12f, 0.2f), 20f) })
            {
                var d = away.normalized;
                var up = Quaternion.AngleAxis(tilt, d) * Vector3.Cross(d, Vector3.Cross(Vector3.up, d)).normalized;
                var side = Vector3.Cross(up, d).normalized;
                m.Pipe(new[] { root, root + d * 52f }, 0.45f, HullWarm, 7);
                for (int k = 0; k < 7; k++)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector3 a = root + d * (5f + k * 6.8f) + side * s * 0.8f, b = a + d * 6.2f, w = side * s * 7.5f;
                        frame.Quad(a, b, b + w, a + w, up);
                        frame.Quad(a, b, b + w, a + w, -up);
                        for (int i = 0; i < 4; i++)
                            for (int j = 0; j < 5; j++)
                            {
                                Vector3 q = a + d * (0.12f + i * 1.52f) + w * (0.02f + j * 0.196f) + up * 0.05f, e = d * 1.38f, f = w * 0.18f;
                                cells.Quad(q, q + e, q + e + f, q + f, up);
                                q -= up * 0.1f;
                                cells.Quad(q, q + e, q + e + f, q + f, -up);
                            }
                    }
            }
            var blue = Mats.Lit(new Color(0.05f, 0.1f, 0.32f), "star_cells");
            blue.SetFloat("_Smoothness", 0.85f);
            blue.SetFloat("_Metallic", 0.4f);
            cells.Commit(Root, "solar cells", blue, false);
            frame.Commit(Root, "solar frames", Mats.Lit(new Color(0.75f, 0.76f, 0.8f), "star_frame"), false);
            // dishes that keep turning, looking for somebody
            foreach (var (p, y, r) in new[] { (V(66, -8), 13.0, 5f), (V(104, 4), 13.0, 3.6f), (V(28, 8), 12.0, 3.2f), (V(46, 22), 7.0, 4f) })
            {
                m.Pipe(new[] { U(p, -16), U(p, y) }, 0.5f, HullTint, 8);
                var g = Node("dish");
                g.localPosition = U(p, y + 0.3);
                var t = new ToyMesh();
                t.Lathe(Vector3.zero, C.White, new[] { (0f, 0f), (r * 0.5f, 0.35f), (r * 0.85f, 1.1f), (r, 1.7f), (r * 0.97f, 1.75f), (r * 0.8f, 1.2f), (r * 0.45f, 0.5f), (0f, 0.2f) }, 18, Quaternion.Euler(-55, 0, 0)).Ball(Vector3.zero, r * 0.18f, C.Orange);
                var tip = Quaternion.Euler(-55, 0, 0) * new Vector3(0, r * 0.75f, 0);
                t.Rod(Vector3.zero, tip, 0.07f, C.Silver, 5).Ball(tip, 0.25f, C.TailLamp);
                t.Put(g, "dish", false);
                _dishes.Add(g);
            }
            m.Commit(Root, "masts", _skin);
        }

        // ------------------------------------------------------------------ the greenhouse

        void Greenhouse()
        {
            var amb = new Color(0.42f, 0.36f, 0.42f);
            var soil = Sheet_("star_soil", StationMesh.Pictures.Soil());
            // the ground: the course's own land, wet black earth, moss where it's level
            var g = new StationMesh(_lampPlan) { Ambient = amb };
            g.Sheet(44, 44, 17, 17, (u, v) => L(DomeC + V(u - 0.5, v - 0.5) * (DomeR * 2f), -0.03), _ => Vector3.up, (u, v) =>
            {
                var p = DomeC + V(u - 0.5, v - 0.5) * (DomeR * 2f);
                float n = Hs((int)(p.X * 0.35f), (int)(p.Y * 0.35f), 9631);
                return Color.Lerp(new Color(0.42f, 0.32f, 0.26f), new Color(0.36f, 0.6f, 0.24f), Mathf.Clamp01(n * 1.6f - 0.3f) * Soft(7, 9.5, RoadDist(p)));
            }, (u, v) => Vec2.Distance(V(u - 0.5, v - 0.5) * (DomeR * 2f), Vec2.Zero) > DomeR + 0.6);
            g.Commit(Root, "earth", soil);
            // the glass: a wall to head height, then ribs and panes up to a crown
            var m = new StationMesh(_lampPlan) { Ambient = new Color(0.6f, 0.55f, 0.62f) };
            var pane = new RockMesh();
            const int Nm = 28, Np = 7;
            double foot = 3.0;
            Vector3 D(double i, double j)
            {
                double a = i * Math.PI * 2 / Nm, up = j * Math.PI * 0.5 / Np;
                return U(DomeC + V(Math.Cos(a), Math.Sin(a)) * (DomeR * (float)Math.Cos(up)), foot + (DomeR - 4) * Math.Sin(up));
            }
            bool Way(Vector3 p) { var q = Flat(p); return RoadDist(q) < WallOff + 0.6 && p.y < Lie(q) + 9.5; }
            for (int i = 0; i < Nm; i++)
            {
                double a = i * Math.PI * 2 / Nm;
                for (int j = 0; j < Np; j++)
                {
                    if (!Way(D(i, j)) && !Way(D(i, j + 0.7)))
                        m.Pipe(new[] { D(i, j), D(i, j + 0.5), D(i, j + 1) }, j < 3 ? 0.26f : 0.18f, new Color(0.92f, 0.9f, 0.86f), 6);
                    if (j > 0 && !Way(D(i + 0.5, j)))
                        m.Pipe(new[] { D(i, j), D(i + 0.5, j), D(i + 1, j) }, 0.15f, new Color(0.85f, 0.5f, 0.3f), 5);
                    if (!Way(D(i + 0.5, j + 0.5)))
                        pane.Quad(D(i, j), D(i + 1, j), D(i + 1, j + 1), D(i, j + 1), U(DomeC, 8) - D(i + 0.5, j + 0.5));
                }
                // the foot: a kerb wall round it down to the ground (none where the road goes through)
                foreach (double q in new[] { 0.25, 0.75 })
                {
                    double b = (i + q) * Math.PI * 2 / Nm, hw = Math.PI / Nm * 0.5;
                    var p = DomeC + V(Math.Cos(b), Math.Sin(b)) * DomeR;
                    if (RoadDist(p) < WallOff + 0.6)
                        continue;
                    m.Sheet(1, 2, 0.95f, 1.5f, (u, v) => U(DomeC + V(Math.Cos(b - hw + 2 * hw * u), Math.Sin(b - hw + 2 * hw * u)) * (DomeR - 0.3f), Lie(p) - 1 + v * Math.Max(3.0, 5.0 - Lie(p) + 1)), x => U(DomeC, x.y) - x, (_, _) => new Color(0.72f, 0.42f, 0.32f));
                }
            }
            m.Commit(Root, "greenhouse", _skin);
            pane.Commit(Root, "panes", Mats.Unlit(new Color(0.95f, 0.55f, 0.85f, 0.1f), "star_pane", true), false);
            // the two arches the road goes through
            var s = new StationMesh(null);
            foreach (double u in new[] { Meets(0, 26.6, 28.5, InDomeWall), Meets(0, 31.0, 32.5, p => !InDomeWall(p)) })
            {
                var f = Matrix4x4.TRS(U(By(u, 0), RoadY(u)), Along(this.Way(u)), Vector3.one);
                var arch = new List<Vector3>();
                for (int k = 0; k <= 16; k++)
                {
                    float a = Mathf.PI * k / 16f;
                    arch.Add(f.MultiplyPoint3x4(new Vector3(Mathf.Cos(a) * 9.6f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.6f) * 9.8f, 0)));   // (sin(pi) is a hair under 0 in floats: its power is NaN, and the whole mesh with it)
                }
                s.Pipe(arch, 0.55f, Color.white, 8);
                for (int k = 1; k < 16; k++)
                    Tube("dome", k % 2 == 0 ? Pink : Lime, Vector3.Lerp(arch[k], f.MultiplyPoint3x4(new Vector3(0, 4, 0)), 0.07f), Vector3.Lerp(arch[k + 1 > 16 ? 16 : k + 1], f.MultiplyPoint3x4(new Vector3(0, 4, 0)), 0.07f), 0.08f);
            }
            s.Commit(Root, "arches", _stripe);
            // rows of grow lamps slung across under the crown
            for (int k = -2; k <= 2; k++)
            {
                float z = k * 9f, half = Mathf.Sqrt(Mathf.Max(0, 25f * 25f - z * z));
                for (float x = -half; x < half - 3; x += 7f)
                {
                    Vector3 a = U(DomeC + V(x, z), 19.5), b = U(DomeC + V(x + 5, z), 19.5);
                    Tube("dome", Pink, a, b, 0.2f);
                    m = new StationMesh(null);
                }
                if (k % 2 == 0)
                    Light(W3(DomeC + V(0, z * 1.1), 14), Col(1.0, 0.6, 0.9), 24.0, 1.0);
            }
            Jungle();
        }

        void Jungle()
        {
            var big = new WildMesh();
            var low = new WildMesh();
            var toy = new ToyMesh();
            var fly = T.Hazards.Find(h => h.Id == "flytrap")!;
            int put = 0;
            for (int k = 0; k < 900 && put < 330; k++)
            {
                float a = Hs(k, 1, 9641) * 6.283f, r = Mathf.Sqrt(Hs(k, 2, 9641)) * (DomeR - 1.6f);
                var p = DomeC + V(Mathf.Cos(a), Mathf.Sin(a)) * r;
                double d = RoadDist(p);
                if (d < 8.0 || ShortcutDist(p) < 6 || Seg(p, fly.A - fly.Dir * 5f, fly.B).D < 3.4)
                    continue;
                put++;
                var at = L(p, -0.05);
                float t = Hs(k, 3, 9641), edge = DomeR - r;
                if (t < 0.1f && d > 11 && edge > 6)
                    Palm(big, at, 8f + 6f * Hs(k, 4, 9641), k);
                else if (t < 0.2f && d > 10 && edge > 4)
                    Toadstool(big, toy, at, 2.6f + 4.5f * Hs(k, 5, 9641), k);
                else if (t < 0.62f)
                    Fern(low, at, 1.2f + 1.7f * Hs(k, 6, 9641), k, d < 9.5 ? 0.7f : 1f);
                else if (t < 0.8f)
                    low.Blob(at + Vector3.up * 0.4f, new Vector3(0.9f, 0.8f, 0.9f) * (0.6f + 0.9f * Hs(k, 7, 9641)), k % 3 == 0 ? W_.Red : k % 3 == 1 ? W_.Pine : W_.Olive, k);
                else
                {   // (a pitcher of something, glowing)
                    float h = 0.8f + 1.0f * Hs(k, 8, 9641);
                    toy.Lathe(at, k % 2 == 0 ? C.Purple : C.Pink, new[] { (0f, 0f), (0.07f, 0.02f), (0.09f, h * 0.45f), (0.3f, h * 0.7f), (0.34f, h * 0.92f), (0.42f, h), (0.3f, h * 0.97f), (0f, h * 0.8f) }, 9).Ball(at + Vector3.up * h * 0.9f, 0.17f, C.Sign);
                }
            }
            // vines down from the ribs
            for (int k = 0; k < 60; k++)
            {
                double a = Hs(k, 1, 9642) * 6.283, r = 8 + 20 * Hs(k, 2, 9642);
                var p = DomeC + V(Math.Cos(a), Math.Sin(a)) * (float)r;
                double top = 3 + 30 * Math.Sqrt(Math.Max(0, 1 - r * r / (DomeR * DomeR))) - 0.6, len = 3 + 7 * Hs(k, 3, 9642);
                if (RoadDist(p) < 9.5)
                    len = Math.Min(len, top - Lie(p) - 9.0);
                if (len < 1)
                    continue;
                Vector3 x = U(p, top);
                for (int q = 0; q < 6; q++)
                {
                    Vector3 y = x + Vector3.down * (float)(len / 6) + new Vector3(Hs(k, q, 9643) - 0.5f, 0, Hs(k, q, 9644) - 0.5f) * 0.6f;
                    low.Limb(x, y, 0.06f, 0.05f, W_.Olive, 4, k);
                    low.Blob(y, new Vector3(0.28f, 0.22f, 0.28f), q % 3 == 0 ? W_.Red : W_.Pine, k * 7 + q, 0.3f, 0.3f, 1f, null, 6, 4);
                    x = y;
                }
            }
            big.Commit(Root, "trees");
            low.Commit(Root, "undergrowth", false);
            toy.Put(Root, "pitchers", false);
        }

        static void Fern(WildMesh m, Vector3 at, float h, int seed, float spread)
        {
            int n = 7 + (int)(4 * Hs(seed, 1, 9651));
            var s = seed % 5 == 0 ? W_.Olive : seed % 7 == 0 ? W_.Gold : W_.Pine;
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.5f * Hs(seed, k, 9652)) * Mathf.PI * 2f / n, l = h * (0.8f + 0.4f * Hs(seed, k + 20, 9652));
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var w = new Vector3(-o.z, 0, o.x);
                Vector3 p0 = at;
                for (int q = 1; q <= 4; q++)
                {
                    float t = q / 4f, wide0 = 0.26f * l * Mathf.Sin(Mathf.PI * Mathf.Max(0.12f, (q - 1) / 4f)), wide1 = q == 4 ? 0.01f : 0.26f * l * Mathf.Sin(Mathf.PI * t);
                    var p1 = at + o * (l * 0.95f * spread * t) + Vector3.up * (l * (1.15f * t - 0.95f * t * t));
                    m.Quad(p0 - w * wide0, p0 + w * wide0, p1 + w * wide1, p1 - w * wide1, Vector3.up + o * 0.3f, s, 0.2f + 0.2f * q - 0.2f, 0.25f + 0.2f * q);
                    p0 = p1;
                }
            }
        }

        static void Palm(WildMesh m, Vector3 at, float h, int seed)
        {
            var lean = new Vector3(Hs(seed, 1, 9661) - 0.5f, 0, Hs(seed, 2, 9661) - 0.5f) * 3f;
            Vector3 a = at, top = at + lean + Vector3.up * h, mid = at + lean * 0.3f + Vector3.up * h * 0.5f;
            m.Limb(a, mid, 0.42f, 0.3f, W_.Bark, 8, seed, 0.12f).Limb(mid, top, 0.3f, 0.22f, W_.Bark, 8, seed + 1, 0.1f);
            for (int k = 0; k < 9; k++)
            {
                float an = (k + 0.4f * Hs(seed, k, 9662)) * Mathf.PI * 2f / 9f, l = 3.6f + 1.4f * Hs(seed, k + 9, 9662);
                var o = new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an));
                var w = new Vector3(-o.z, 0, o.x);
                Vector3 p0 = top;
                for (int q = 1; q <= 5; q++)
                {
                    float t = q / 5f, w0 = 0.55f * Mathf.Sin(Mathf.PI * Mathf.Clamp(0.15f + (q - 1) / 5f, 0, 1)), w1 = q == 5 ? 0.02f : 0.55f * Mathf.Sin(Mathf.PI * (0.15f + t * 0.85f));
                    var p1 = top + o * (l * t) + Vector3.up * (1.5f * t - 3.4f * t * t);
                    m.Quad(p0 - w * w0 - Vector3.up * w0 * 0.4f, p0, p1, p1 - w * w1 - Vector3.up * w1 * 0.4f, Vector3.up, W_.Pine, 0.35f, 0.75f);
                    m.Quad(p0 + w * w0 - Vector3.up * w0 * 0.4f, p0, p1, p1 + w * w1 - Vector3.up * w1 * 0.4f, Vector3.up, W_.Pine, 0.45f, 0.95f);
                    p0 = p1;
                }
            }
        }

        /// <summary>A toadstool as tall as a house, its gills lit.</summary>
        static void Toadstool(WildMesh m, ToyMesh toy, Vector3 at, float h, int seed)
        {
            m.Limb(at, at + Vector3.up * h, 0.16f * h, 0.1f * h, W_.Straw, 9, seed, 0.1f);
            float r = h * (0.42f + 0.2f * Hs(seed, 1, 9671));
            var c = new[] { C.Red, C.Orange, C.Purple, C.Teal }[seed % 4];
            toy.Lathe(at + Vector3.up * h * 0.93f, c, new[] { (r * 0.2f, 0.06f), (r, 0f), (r * 0.98f, r * 0.12f), (r * 0.75f, r * 0.42f), (r * 0.35f, r * 0.6f), (0f, r * 0.64f) }, 14)
                .Lathe(at + Vector3.up * (h * 0.93f - 0.02f), C.Sign, new[] { (0.12f * h, 0f), (r * 0.9f, 0.02f), (r * 0.9f, 0.05f) }, 14);
            for (int k = 0; k < 6; k++)
            {
                float a = k * 1.05f + seed, q = r * (0.35f + 0.4f * Hs(seed, k, 9672));
                toy.Ball(at + Vector3.up * (h * 0.93f + r * 0.62f * Mathf.Sqrt(Mathf.Max(0, 1 - q * q / (r * r))) + 0.02f) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * q, 0.07f * h * 0.5f + 0.06f, C.Cream, 0.4f);
            }
        }
    }
}
