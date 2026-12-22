using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// What's solid of Ghoul Manor, the same on every peer and drawn by none of it (the looks are the other files'): the
    /// house's walls, the walls over its doorways and its closed ceilings (Core's rooms), and the catacombs: the floor (Core's
    /// GroundH as a mesh), the earth's surface over and round them, the tunnel's walls.
    /// </summary>
    public sealed partial class HauntedView
    {
        /// <summary>Half a wall's thickness; how high the doorways are; how thick the catacombs' walls are.</summary>
        const double WallHalf = 0.5, DoorHigh = 10.0, CryptWall = 1.6;

        KartDip Dip => T.Dips[0];
        /// <summary>The ground the view makes itself (whole metres): the catacombs and a little round them.</summary>
        Rect2 _dig;
        /// <summary>The house's walls, each once: its ends and the rooms on its sides (B = -1: outdoors).</summary>
        readonly List<(Vec2 A, Vec2 B, int Room, int Other)> _walls = new List<(Vec2, Vec2, int, int)>();

        double High(int room) => room < 0 ? 0.0 : T.Rooms[room].High;

        /// <summary>Which room p is in, -1 = none.</summary>
        int RoomAt(Vec2 p) => T.Rooms.FindIndex(r => r.Floor.HasPoint(p));

        /// <summary>Is p in the house, or within m metres of it?</summary>
        bool Indoors(Vec2 p, double m = 0.0) => T.Rooms.Exists(r => r.Floor.Grow((float)m).HasPoint(p));

        void HouseSolid()
        {
            foreach (var (a, b, k) in T.Walls())
            {
                int i = _walls.FindIndex(w => Vec2.Distance(w.A, a) < 0.01f && Vec2.Distance(w.B, b) < 0.01f);
                if (i < 0)
                    _walls.Add((a, b, k, -1));
                else
                    _walls[i] = (a, b, _walls[i].Room, k);
            }
            foreach (var (a, b, k, o) in _walls)
            {
                double h = Math.Max(High(k), High(o));
                Collider(V3(WallHalf * 2.0, h, Vec2.Distance(a, b) + WallHalf * 2.0 * (AtCorner(a) || AtCorner(b) ? 1.0 : 0.0)), W3((a + b) * 0.5f, h * 0.5), YawDeg(b - a));
            }
            foreach (var g in T.Openings)
            {
                double h = 0.0;
                foreach (var r in T.Rooms)
                    if (r.Floor.Grow(0.1f).HasPoint((g.A + g.B) * 0.5f))
                        h = Math.Max(h, r.High);
                Collider(V3(WallHalf * 2.0, h - DoorHigh, Vec2.Distance(g.A, g.B)), W3((g.A + g.B) * 0.5f, (h + DoorHigh) * 0.5), YawDeg(g.B - g.A));
            }
            foreach (var r in T.Rooms)
            {
                Collider(V3(r.Floor.Size.X, 1.0, r.Floor.Size.Y), W3(r.Floor.GetCenter(), r.High + 0.5));
                NoScenery.Add(r.Floor.Grow(3f));
            }
        }

        bool AtCorner(Vec2 p) => T.Rooms.Exists(r => Math.Min(Math.Abs(p.X - r.Floor.Position.X), Math.Abs(p.X - r.Floor.End.X)) < 0.1f
            && Math.Min(Math.Abs(p.Y - r.Floor.Position.Y), Math.Abs(p.Y - r.Floor.End.Y)) < 0.1f);

        // ------------------------------------------------------------------ the catacombs

        /// <summary>Before BuildGround: the slabs leave this out.</summary>
        void Dig()
        {
            Vec2 lo = new Vec2(1e9f, 1e9f), hi = -lo;
            foreach (double side in new[] { -1.0, 1.0 })
                foreach (var p in T.Offset(Dip.S0, Dip.S1, side * (Dip.HalfW + 4.0)))
                {
                    lo = Vec2.Min(lo, p);
                    hi = Vec2.Max(hi, p);
                }
            var a = V(Math.Floor(lo.X), Math.Floor(lo.Y));
            _dig = new Rect2(a, V(Math.Ceiling(hi.X), Math.Ceiling(hi.Y)) - a);
            GroundCuts.Add(_dig);
        }

        /// <summary>Where the ground is open over the road (the grave, the way out): its middle strip, wall to wall.</summary>
        bool Open(Vec2 p)
        {
            var (dip, s) = T.DipAt(p);
            return dip != null && dip.DepthAt(s) > 0.05 && !dip.RoofedAt(s) && RoadDist(p) < Dip.HalfW + 0.3;
        }

        /// <summary>The floor and the surface, on a grid of whole metres. The hole's ragged edge is under the trench's walls.</summary>
        void CatacombsSolid()
        {
            int nx = (int)_dig.Size.X, nz = (int)_dig.Size.Y;
            Vec2 P(int i, int j) => _dig.Position + V(i, j);
            var floor = new List<Vector3>();
            var top = new List<Vector3>();
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    var c = new[] { P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1) };
                    bool any = false, open = false;
                    foreach (var p in c)
                    {
                        any |= FloorY(p) < -0.0001;
                        open |= Open(p);
                    }
                    if (any)
                        Cell(floor, c, FloorY);
                    if (!open)
                        Cell(top, c, SurfaceY);
                }
            Solid("catacombs floor", floor);
            Solid("catacombs top", top);
            foreach (var w in CryptWalls())
            {
                double len = Vec2.Distance(w.A, w.B);
                Collider(V3(CryptWall, w.Top - w.Bottom, len), W3((w.A + w.B) * 0.5f + w.Out * (float)(CryptWall * 0.5), (w.Top + w.Bottom) * 0.5), YawDeg(w.B - w.A));
            }
            // the roof from below too (a mesh is solid from its front only): the chase camera stays under it
            for (double s = RoofS0; s < RoofS1; s += 4.0)
            {
                double e = Math.Min(RoofS1, s + 4.0);
                Vec2 p0 = T.AtLap(s), p1 = T.AtLap(e);
                Collider(V3(Dip.HalfW * 2.0 + 1.0, 0.3, Vec2.Distance(p0, p1) + 1.0), W3((p0 + p1) * 0.5f, -0.21), YawDeg(p1 - p0));
            }
            // the end walls over the tunnel's two mouths: the ground's own edge there
            foreach (double s in new[] { RoofS0, RoofS1 })
            {
                var at = T.AtLap(s);
                var d = Vec2.Normalize(T.AtLap(s + 0.5) - T.AtLap(s - 0.5));
                Collider(V3(Dip.HalfW * 2.0 + 1.0, 1.9, 0.8), W3(at + d * (s == RoofS0 ? 0.4f : -0.4f), -0.05), YawDeg(d));
            }
        }

        /// <summary>The road's depth at p, wall to wall and on under the walls.</summary>
        double FloorY(Vec2 p)
        {
            double best = Dip.HalfW + CryptWall + 1.5, y = 0.0;
            for (int i = HauntedTrack.GraveTop; i <= HauntedTrack.ClimbTop; i++)
            {
                var r = Seg(p, Wp[i], Wp[i + 1]);
                if (r.D >= best)
                    continue;
                best = r.D;
                y = -Dip.DepthAt(T.Cum[i] + (T.Cum[i + 1] - T.Cum[i]) * r.T);
            }
            return y;
        }

        /// <summary>The ground's height at p: 0, but down with the road over the first metres of a ramp (no lip where it opens).</summary>
        double SurfaceY(Vec2 p)
        {
            var (dip, s) = T.DipAt(p);
            return dip != null && !dip.RoofedAt(s) ? Math.Max(-0.06, FloorY(p)) : 0.0;
        }

        double _roofS0 = -1.0, _roofS1;
        /// <summary>The lap distances between which there's a roof.</summary>
        double RoofS0 { get { FindRoof(); return _roofS0; } }
        double RoofS1 { get { FindRoof(); return _roofS1; } }

        void FindRoof()
        {
            if (_roofS0 >= 0.0)
                return;
            for (double s = Dip.S0; s < Dip.S1; s += 0.05)
                if (Dip.RoofedAt(s))
                {
                    if (_roofS0 < 0.0)
                        _roofS0 = s;
                    _roofS1 = s;
                }
        }

        /// <summary>The tunnel's walls in straight pieces of 6 m or less: the face's ends, which way is out, from the floor's
        /// foot to a knee-high kerb over the ground (open) or into the roof.</summary>
        List<(Vec2 A, Vec2 B, Vec2 Out, double Bottom, double Top, double S)> CryptWalls()
        {
            var o = new List<(Vec2, Vec2, Vec2, double, double, double)>();
            const double From = 3.0;
            var cuts = new List<double> { Dip.S0 + From, RoofS0, RoofS1, Dip.S1 - From };
            for (int i = 0; i < Wp.Count; i++)
                if (T.Cum[i] > Dip.S0 + From + 0.5 && T.Cum[i] < Dip.S1 - From - 0.5)
                    cuts.Add(T.Cum[i]);
            cuts.Sort();
            foreach (double side in new[] { -1.0, 1.0 })
            {
                // (the mitred corners, so a point s metres along maps to one on the wall's own line)
                for (int k = 0; k < cuts.Count - 1; k++)
                {
                    double s0 = cuts[k], s1 = cuts[k + 1];
                    if (s1 - s0 < 0.05)
                        continue;
                    int seg = 0;
                    while (T.Cum[seg + 1] < (s0 + s1) * 0.5)
                        seg++;
                    var line = T.Offset(T.Cum[seg] - 1.0, T.Cum[seg + 1] + 1.0, side * Dip.HalfW);
                    double Len = T.Cum[seg + 1] - T.Cum[seg];
                    Vec2 At(double s) => Vec2.Lerp(line[1], line[2], (float)((s - T.Cum[seg]) / Len));
                    int n = Math.Max(1, (int)Math.Ceiling((s1 - s0) / 6.0));
                    for (int q = 0; q < n; q++)
                    {
                        double u0 = s0 + (s1 - s0) * q / n, u1 = s0 + (s1 - s0) * (q + 1) / n, m = (u0 + u1) * 0.5;
                        Vec2 a = At(u0), b = At(u1);
                        var d = Vec2.Normalize(b - a);
                        var outw = new Vec2(-d.Y, d.X) * (float)side;
                        double deep = Math.Max(Dip.DepthAt(u0), Dip.DepthAt(u1));
                        o.Add((a, b, outw, -deep - 1.0, Dip.RoofedAt(m) ? -0.02 : 0.9, m));
                    }
                }
            }
            return o;
        }

        static void Cell(List<Vector3> v, Vec2[] c, Func<Vec2, double> y)
        {
            Vector3 a = U(c[0], y(c[0])), b = U(c[1], y(c[1])), d = U(c[2], y(c[2])), e = U(c[3], y(c[3]));
            v.AddRange(new[] { a, b, d, a, d, e });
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
