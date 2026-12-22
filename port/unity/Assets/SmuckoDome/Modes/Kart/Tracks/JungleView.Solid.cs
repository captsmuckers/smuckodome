using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What's solid of Jungle Ruins, the same on every peer: the pyramid round its chamber, the stair, the vault and the tunnel
    /// (Core's dip and shell), the cliff behind the fall. The heads, the camp and the trees are where they're drawn.</summary>
    public sealed partial class JungleView
    {
        /// <summary>The way in's height; the arch over the stair; the underground walls' thickness.</summary>
        const double DoorHigh = 14.0, StairHigh = 3.2, CutWall = 1.6;

        KartRoom Room => T.Rooms[0];

        void TempleSolid()
        {
            var o = JungleTrack.Pyramid;
            var r = Room.Floor;
            double top = Room.High;
            var door = T.Openings.Find(g => g.Id == "door")!;
            var stair = T.Openings.Find(g => g.Id == "stair")!;
            void Block(double x0, double x1, double z0, double z1, double y0, double y1)
                => Collider(V3(x1 - x0, y1 - y0, z1 - z0), V3((x0 + x1) * 0.5, (y0 + y1) * 0.5, (z0 + z1) * 0.5));
            float x0 = o.Position.X, x1 = o.End.X, z0 = o.Position.Y, z1 = o.End.Y, rx0 = r.Position.X, rx1 = r.End.X, rz0 = r.Position.Y, rz1 = r.End.Y;
            Block(x0, rx0, z0, z1, 0, top);                                   // west
            Block(rx0, x1, z0, rz0, 0, top);                                  // north
            Block(rx1, x1, rz0, door.A.Y, 0, top);                            // east, both sides of the way in and over it
            Block(rx1, x1, door.B.Y, z1, 0, top);
            Block(rx1, x1, door.A.Y, door.B.Y, DoorHigh, top);
            Block(rx0, stair.A.X, rz1, z1, 0, top);                           // south, round the stair's arch
            Block(stair.B.X, rx1, rz1, z1, 0, top);
            Block(stair.A.X, stair.B.X, rz1, rz1 + 8.0, StairHigh, top);
            Block(stair.A.X, stair.B.X, rz1 + 8.0, z1, 0, top);
            Block(rx0, rx1, rz0, rz1, top, top + 1.0);                        // the ceiling
            Collider(V3(JungleTrack.IdolR * 1.7, 12, JungleTrack.IdolR * 1.7), W3(JungleTrack.Idol, 6.0), 0.0);
            foreach (var (p, r0) in Columns)
                Collider(V3(r0 * 2.5, 20, r0 * 2.5), W3(p, 9.0), 0.0);
            Block(x1, GateOut, GateN, door.A.Y, 0, GateHigh);                 // the gatehouse
            Block(x1, GateOut, door.B.Y, GateS, 0, GateHigh);
            Block(x1, GateOut, door.A.Y, door.B.Y, DoorHigh, GateHigh);
            Collider(V3(JungleTrack.IdolR * 1.7, 12, JungleTrack.IdolR * 1.7), W3(JungleTrack.Idol, 6.0), 45.0);
        }

        // ------------------------------------------------------------------ the dip (as Gridlock's tunnels)

        /// <summary>The way down, the vault, the tunnel and the way up, and the ground the view makes over them (even metres, the land's grid).</summary>
        sealed class Cut
        {
            public readonly KartDip Dip;
            public readonly int First, Last;
            public readonly Rect2 Dig;
            /// <summary>The lap distances between which there's a roof.</summary>
            public readonly double Roof0 = -1.0, Roof1;
            /// <summary>At the grid's corners (whole metres): the floor's height, the ground's, is it open.</summary>
            public readonly float[,] Floor, Top;
            public readonly bool[,] Hole;

            public Cut(KartTrack t, KartDip d)
            {
                Dip = d;
                while (t.Cum[First + 1] < d.S0)
                    First++;
                Last = First;
                while (t.Cum[Last + 1] < d.S1)
                    Last++;
                for (double s = d.S0; s < d.S1; s += 0.05)
                    if (d.RoofedAt(s))
                    {
                        if (Roof0 < 0.0)
                            Roof0 = s;
                        Roof1 = s;
                    }
                Vec2 lo = new Vec2(1e9f, 1e9f), hi = -lo;
                foreach (double side in new[] { -1.0, 1.0 })
                    foreach (var p in t.Offset(d.S0, d.S1, side * (d.HalfW + 5.0)))
                    {
                        lo = Vec2.Min(lo, p);
                        hi = Vec2.Max(hi, p);
                    }
                var a = V(Math.Floor(lo.X * 0.5) * 2.0, Math.Floor(lo.Y * 0.5) * 2.0);
                Dig = new Rect2(a, V(Math.Ceiling(hi.X * 0.5) * 2.0, Math.Ceiling(hi.Y * 0.5) * 2.0) - a);
                int nx = (int)Dig.Size.X, nz = (int)Dig.Size.Y;
                Floor = new float[nx + 1, nz + 1];
                Top = new float[nx + 1, nz + 1];
                Hole = new bool[nx + 1, nz + 1];
            }
        }

        Cut _cut = null!;

        /// <summary>Where the ground is open over the road (the stair, the sinkhole): wall to wall.</summary>
        bool Open(Vec2 p) => Open(p, T.DipAt(p));

        bool Open(Vec2 p, (KartDip? Dip, double S) at)
        {
            var (dip, s) = at;
            return dip != null && dip.DepthAt(s) > 0.05 && !dip.RoofedAt(s) && RoadDist(p) < dip.HalfW + 0.3;
        }

        /// <summary>The road's depth at p, wall to wall and on under the walls (0 or less).</summary>
        double FloorY(Vec2 p)
        {
            var dip = _cut.Dip;
            double best = dip.HalfW + CutWall + 1.5, y = 0.0;
            for (int i = _cut.First; i <= _cut.Last; i++)
            {
                var r = Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]);
                double s = T.Cum[i] + (T.Cum[i + 1] - T.Cum[i]) * r.T;
                if (r.D >= best || s <= dip.S0 || s >= dip.S1)
                    continue;
                best = r.D;
                y = -dip.DepthAt(s);
            }
            return y;
        }

        /// <summary>The ground's height over and round the dip: the surface, but down with the road over a ramp's first metres.</summary>
        double CutTop(Vec2 p) => CutTop(p, T.DipAt(p), FloorY(p));

        double CutTop(Vec2 p, (KartDip? Dip, double S) at, double floor)
        {
            var (dip, s) = at;
            return dip != null && !dip.RoofedAt(s) ? Math.Max(-0.06, floor) : Indoors(p) ? 0.0 : Surf(p);
        }

        void CutSolid()
        {
            var c = _cut;
            var dip = c.Dip;
            int nx = (int)c.Dig.Size.X, nz = (int)c.Dig.Size.Y;
            Vec2 P(int i, int j) => c.Dig.Position + V(i, j);
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    var p = P(i, j);
                    double y = FloorY(p);
                    var at = T.DipAt(p);
                    c.Floor[i, j] = (float)y;
                    c.Hole[i, j] = c.Floor[i, j] < -0.0001f && Open(p, at);
                    c.Top[i, j] = (float)CutTop(p, at, y);
                }
            var floor = new List<Vector3>();
            var top = new List<Vector3>();
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int i1 = i + 1, j1 = j + 1;
                    var f = c.Floor;
                    var g = c.Top;
                    if (f[i, j] < -0.0001f || f[i1, j] < -0.0001f || f[i1, j1] < -0.0001f || f[i, j1] < -0.0001f)
                        Metre(floor, P(i, j), f[i, j], f[i1, j], f[i1, j1], f[i, j1]);
                    if (!c.Hole[i, j] && !c.Hole[i1, j] && !c.Hole[i1, j1] && !c.Hole[i, j1])
                        Metre(top, P(i, j), g[i, j], g[i1, j], g[i1, j1], g[i, j1]);
                }
            Solid("vault floor", floor);
            Solid("vault top", top);
            foreach (var w in CutWalls())
                Collider(V3(CutWall, w.Top - w.Bottom, Vec2.Distance(w.A, w.B)), W3((w.A + w.B) * 0.5f + w.Out * (float)(CutWall * 0.5), (w.Top + w.Bottom) * 0.5), YawDeg(w.B - w.A));
            // the tunnel's own walls, inside the vault's
            var sh = Shell("flooded_tunnel");
            var (left, right) = T.ShellWalls(sh);
            foreach (var (wall, side) in new[] { (left, -1f), (right, 1f) })
                for (int i = 0; i < wall.Count - 1; i++)
                {
                    var d = Vec2.Normalize(wall[i + 1] - wall[i]);
                    Collider(V3(3.2, 8.4, Vec2.Distance(wall[i], wall[i + 1]) + 0.4), W3((wall[i] + wall[i + 1]) * 0.5f + new Vec2(-d.Y, d.X) * (side * 1.6f), -4.6), YawDeg(d));
                }
            foreach (var (s, side) in Pillars())
                Collider(V3(1.8, 8, 1.8), W3(By(s, side * 10.7), -4.5), 0.0);
            // (a mesh is solid from its front only: these keep the chase camera under the roof)
            for (double s = c.Roof0; s < c.Roof1; s += 4.0)
            {
                Vec2 p0 = T.AtLap(s), p1 = T.AtLap(Math.Min(c.Roof1, s + 4.0));
                Collider(V3(dip.HalfW * 2.0 + 1.0, 0.3, Vec2.Distance(p0, p1) + 1.0), W3((p0 + p1) * 0.5f, -0.21), YawDeg(p1 - p0));
            }
            // (and at each bend a piece across the joint, or the outside of it is open)
            for (int i = 1; i < Wp.Count; i++)
                if (T.Cum[i] > c.Roof0 + 0.5 && T.Cum[i] < c.Roof1 - 0.5)
                {
                    double len = 2.0 * Math.Min(5.0, Math.Min(T.Cum[i] - c.Roof0, c.Roof1 - T.Cum[i]));
                    Collider(V3(dip.HalfW * 2.0 + 1.0, 0.3, len), W3(Wp[i], -0.21), YawDeg(Going(T.Cum[i] - 0.1) + Going(T.Cum[i] + 0.1)));
                }
            var end = Going(c.Roof1);
            Collider(V3(dip.HalfW * 2.0 + 1.0, 1.9, 0.8), W3(T.AtLap(c.Roof1) - end * 0.4f, -0.05), YawDeg(end));
        }

        /// <summary>The point s metres round the lap, lat to the right, on the mitred line of the segment that `of` metres is on (so
        /// pieces meet at the bends).</summary>
        Vec2 Mitred(double s, double lat, double of)
        {
            int i = 0;
            while (i < T.Cum.Count - 2 && T.Cum[i + 1] < of)
                i++;
            var l = T.Offset(T.Cum[i] - 1.0, T.Cum[i + 1] + 1.0, lat);
            return Vec2.Lerp(l[1], l[2], (float)((s - T.Cum[i]) / (T.Cum[i + 1] - T.Cum[i])));
        }

        /// <summary>The lap distances to break the dip's pieces at: its ends, its roof's, every bend, the tunnel's.</summary>
        List<double> Breaks(double from)
        {
            var dip = _cut.Dip;
            var sh = Shell("flooded_tunnel");
            var o = new List<double> { dip.S0 + from, _cut.Roof0, _cut.Roof1, dip.S1 - from, sh.S0, sh.S1 };
            for (int i = 0; i < Wp.Count; i++)
                if (T.Cum[i] > dip.S0 + from + 0.5 && T.Cum[i] < dip.S1 - from - 0.5)
                    o.Add(T.Cum[i]);
            o.Sort();
            return o;
        }

        /// <summary>The dip's walls in straight pieces of 6 m or less: the face's ends, which way is out, from under the floor to a
        /// knee-high parapet over the ground (open) or into the roof; S: where along the lap.</summary>
        List<(Vec2 A, Vec2 B, Vec2 Out, double Bottom, double Top, double S, double S0, double S1)> CutWalls()
        {
            var o = new List<(Vec2, Vec2, Vec2, double, double, double, double, double)>();
            var dip = _cut.Dip;
            var cuts = Breaks(3.0);
            foreach (double side in new[] { -1.0, 1.0 })
                for (int k = 0; k < cuts.Count - 1; k++)
                {
                    double s0 = cuts[k], s1 = cuts[k + 1];
                    if (s1 - s0 < 0.05)
                        continue;
                    int n = Math.Max(1, (int)Math.Ceiling((s1 - s0) / 6.0));
                    for (int q = 0; q < n; q++)
                    {
                        double u0 = s0 + (s1 - s0) * q / n, u1 = s0 + (s1 - s0) * (q + 1) / n, m = (u0 + u1) * 0.5;
                        // (the first starts square across the road, or the inside of the bend before it is open for some metres)
                        Vec2 a = k == 0 && q == 0 ? By(u0, side * dip.HalfW) : Mitred(u0, side * dip.HalfW, m), b = Mitred(u1, side * dip.HalfW, m);
                        var d = Vec2.Normalize(b - a);
                        o.Add((a, b, new Vec2(-d.Y, d.X) * (float)side, -Math.Max(dip.DepthAt(u0), dip.DepthAt(u1)) - 1.0, dip.RoofedAt(m) ? -0.02 : 1.0, m, u0, u1));
                    }
                }
            return o;
        }

        static void Metre(List<Vector3> v, Vec2 p, float y00, float y10, float y11, float y01)
        {
            Vector3 a = U(p, y00), b = U(p + V(1, 0), y10), d = U(p + V(1, 1), y11), e = U(p + V(0, 1), y01);
            v.Add(a); v.Add(b); v.Add(d);
            v.Add(a); v.Add(d); v.Add(e);
        }

        /// <summary>A static mesh collider facing up over these triangles (rays only hit front faces).</summary>
        void Solid(string name, List<Vector3> v)
        {
            var t = new int[v.Count];
            for (int i = 0; i < t.Length; i += 3)
            {
                bool up = Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]).y > 0f;
                t[i] = i;
                t[i + 1] = up ? i + 1 : i + 2;
                t[i + 2] = up ? i + 2 : i + 1;
            }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(Root, false);
            g.AddComponent<MeshCollider>().sharedMesh = m;
        }

        // ------------------------------------------------------------------ the cliff

        /// <summary>The cliff's foot along the road (z); the two rock legs its lip stands on, and how thick they are.</summary>
        const double CliffZ = -162.0;
        static readonly (Vec2 P, double R)[] Legs_ = { (V(55.5, -137.5), 2.4), (V(101.3, -137.2), 2.0) };

        void CliffSolid()
        {
            Collider(V3(66, 34, 30), V3(79, 15, CliffZ - 15.0));                     // its face, x 46 to 112
            Collider(V3(18, 30, 26), W3(V(121, -179), 14), -45.0);
            Collider(V3(46, 9, 18.5), V3(77, 19.5, -153));                           // the lip, over the road
            foreach (var (p, r) in Legs_)
            {
                Collider(V3(r * 1.7, 18, r * 1.7), W3(p, 8.0), 20.0);
                Claim(p, r + 1.5);
            }
            for (double x = 46; x < 130; x += 8)
                for (double z = -166; z > -206; z -= 8)
                    Claim(V(x, z), 6.0);
        }
    }
}
