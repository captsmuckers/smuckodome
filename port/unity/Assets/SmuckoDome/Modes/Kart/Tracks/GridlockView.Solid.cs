using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What's solid of Gridlock, the same on every peer: the hotel's walls and ceiling (Core's room), and the two tunnels
    /// (Core's dips): floor, walls, roof, the ground round their open ramps. The towers' own boxes are .City's.</summary>
    public sealed partial class GridlockView
    {
        /// <summary>Half a wall of the hotel; its doorways' height; the tunnels' walls.</summary>
        const double WallHalf = 0.5, DoorHigh = 9.0, CutWall = 1.6;

        /// <summary>One of the course's tunnels and the ground the view makes over it (whole metres).</summary>
        sealed class Cut
        {
            public readonly KartDip Dip;
            public readonly int First, Last;
            public readonly Rect2 Dig;
            /// <summary>The lap distances between which there's a roof.</summary>
            public readonly double Roof0 = -1.0, Roof1;

            /// <summary>At the grid's corners (whole metres): the floor's height, the ground's, is it open.</summary>
            public float[,] Floor = null!, Top = null!;
            public bool[,] Hole = null!;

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
                    foreach (var p in t.Offset(d.S0, d.S1, side * (d.HalfW + 4.0)))
                    {
                        lo = Vec2.Min(lo, p);
                        hi = Vec2.Max(hi, p);
                    }
                var a = V(Math.Floor(lo.X), Math.Floor(lo.Y));
                Dig = new Rect2(a, V(Math.Ceiling(hi.X), Math.Ceiling(hi.Y)) - a);
            }
        }

        readonly List<Cut> _cuts = new List<Cut>();

        void HotelSolid()
        {
            var room = T.Rooms[0];
            foreach (var (a, b, _) in T.Walls())
                Collider(V3(WallHalf * 2.0, room.High, Vec2.Distance(a, b)), W3((a + b) * 0.5f, room.High * 0.5), YawDeg(b - a));
            foreach (var g in T.Openings)
                Collider(V3(WallHalf * 2.0, room.High - DoorHigh, Vec2.Distance(g.A, g.B)), W3((g.A + g.B) * 0.5f, (room.High + DoorHigh) * 0.5), YawDeg(g.B - g.A));
            Collider(V3(room.Floor.Size.X, 1.0, room.Floor.Size.Y), W3(room.Floor.GetCenter(), room.High + 0.5));
        }

        /// <summary>Where the ground is open over the road (a ramp): its middle strip, wall to wall.</summary>
        bool Open(Vec2 p)
        {
            var (dip, s) = T.DipAt(p);
            return dip != null && dip.DepthAt(s) > 0.05 && !dip.RoofedAt(s) && RoadDist(p) < dip.HalfW + 0.3;
        }

        /// <summary>The road's depth at p under cut c, wall to wall and on under the walls (0 or less).</summary>
        double FloorY(Cut c, Vec2 p)
        {
            double best = c.Dip.HalfW + CutWall + 1.5, y = 0.0;
            for (int i = c.First; i <= c.Last; i++)
            {
                var r = Seg(p, Wp[i], Wp[(i + 1) % Wp.Count]);
                double s = T.Cum[i] + (T.Cum[i + 1] - T.Cum[i]) * r.T;
                if (r.D >= best || s <= c.Dip.S0 || s >= c.Dip.S1)
                    continue;   // (as Core's DipAt: past its end the stretch before still counts)
                best = r.D;
                y = -c.Dip.DepthAt(s);
            }
            return y;
        }

        double FloorAt(Vec2 p)
        {
            foreach (var c in _cuts)
                if (c.Dig.HasPoint(p))
                    return Math.Min(0.0, FloorY(c, p));
            return 0.0;
        }

        /// <summary>The ground's height at p: 0, but down with the road over the first metres of a ramp (no lip where it opens).</summary>
        double SurfaceY(Cut c, Vec2 p)
        {
            var (dip, s) = T.DipAt(p);
            return dip == c.Dip && !dip.RoofedAt(s) ? Math.Max(-0.06, FloorY(c, p)) : 0.0;
        }

        /// <summary>The floor and the ground over it on a grid of whole metres, the walls, the roof from below, the mouths' lintels.</summary>
        void CutSolid(Cut c)
        {
            var dip = c.Dip;
            int nx = (int)c.Dig.Size.X, nz = (int)c.Dig.Size.Y;
            Vec2 P(int i, int j) => c.Dig.Position + V(i, j);
            c.Floor = new float[nx + 1, nz + 1];
            c.Top = new float[nx + 1, nz + 1];
            c.Hole = new bool[nx + 1, nz + 1];
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    c.Floor[i, j] = (float)FloorY(c, P(i, j));
                    if (c.Floor[i, j] >= -0.0001f)
                        continue;   // (nothing dug here)
                    c.Hole[i, j] = Open(P(i, j));
                    c.Top[i, j] = (float)SurfaceY(c, P(i, j));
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
                        Cell(floor, P(i, j), f[i, j], f[i1, j], f[i1, j1], f[i, j1]);
                    if (!c.Hole[i, j] && !c.Hole[i1, j] && !c.Hole[i1, j1] && !c.Hole[i, j1])
                        Cell(top, P(i, j), g[i, j], g[i1, j], g[i1, j1], g[i, j1]);
                }
            Solid(dip.Id + " floor", floor);
            Solid(dip.Id + " top", top);
            foreach (var w in CutWalls(c))
                Collider(V3(CutWall, w.Top - w.Bottom, Vec2.Distance(w.A, w.B)), W3((w.A + w.B) * 0.5f + w.Out * (float)(CutWall * 0.5), (w.Top + w.Bottom) * 0.5), YawDeg(w.B - w.A));
            // (a mesh is solid from its front only: these keep the chase camera under the roof)
            for (double s = c.Roof0; s < c.Roof1; s += 4.0)
            {
                double e = Math.Min(c.Roof1, s + 4.0);
                Vec2 p0 = T.AtLap(s), p1 = T.AtLap(e);
                Collider(V3(dip.HalfW * 2.0 + 1.0, 0.3, Vec2.Distance(p0, p1) + 1.0), W3((p0 + p1) * 0.5f, -0.21), YawDeg(p1 - p0));
            }
            foreach (double s in new[] { c.Roof0, c.Roof1 })
            {
                var d = DirAtLap(s);
                Collider(V3(dip.HalfW * 2.0 + 1.0, 1.9, 0.8), W3(T.AtLap(s) + d * (s == c.Roof0 ? 0.4f : -0.4f), -0.05), YawDeg(d));
            }
        }

        Vec2 DirAtLap(double s) => Vec2.Normalize(T.AtLap(s + 0.5) - T.AtLap(s - 0.5));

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

        /// <summary>A cut's lap distances to break its pieces at: its ends, its roof's, every bend, and the shells'.</summary>
        List<double> Breaks(Cut c, double from)
        {
            var o = new List<double> { c.Dip.S0 + from, c.Roof0, c.Roof1, c.Dip.S1 - from };
            for (int i = 0; i < Wp.Count; i++)
                if (T.Cum[i] > c.Dip.S0 + from + 0.5 && T.Cum[i] < c.Dip.S1 - from - 0.5)
                    o.Add(T.Cum[i]);
            foreach (var sh in T.Shells)
                if (sh.S0 > c.Dip.S0 && sh.S1 < c.Dip.S1)
                {
                    o.Add(sh.S0);
                    o.Add(sh.S1);
                }
            o.Sort();
            return o;
        }

        /// <summary>A tunnel's walls in straight pieces of 6 m or less: the face's ends, which way is out, from the floor's foot to a
        /// knee-high kerb over the ground (open) or into the roof; S: where along the lap.</summary>
        List<(Vec2 A, Vec2 B, Vec2 Out, double Bottom, double Top, double S, double S0, double S1)> CutWalls(Cut c)
        {
            var o = new List<(Vec2, Vec2, Vec2, double, double, double, double, double)>();
            var cuts = Breaks(c, 3.0);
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
                        Vec2 a = Mitred(u0, side * c.Dip.HalfW, m), b = Mitred(u1, side * c.Dip.HalfW, m);
                        var d = Vec2.Normalize(b - a);
                        o.Add((a, b, new Vec2(-d.Y, d.X) * (float)side, -Math.Max(c.Dip.DepthAt(u0), c.Dip.DepthAt(u1)) - 1.0, c.Dip.RoofedAt(m) ? -0.02 : 0.9, m, u0, u1));
                    }
                }
            return o;
        }

        /// <summary>A metre of ground from its corner p, by its corners' heights.</summary>
        static void Cell(List<Vector3> v, Vec2 p, float y00, float y10, float y11, float y01)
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
    }
}
