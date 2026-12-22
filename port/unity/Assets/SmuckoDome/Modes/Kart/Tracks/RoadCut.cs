using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// A stretch of road that goes underground (Core's <see cref="KartDip"/>) and the flat ground round it, on a grid of whole metres: the
    /// floor, the ground over it, the walls, the roof, the lintels at its two mouths. The same on every peer. (Gridlock's, Ghoul Manor's
    /// and Jungle Ruins' tunnels are older copies of this, each inside its own view.)
    /// </summary>
    public sealed class RoadCut
    {
        /// <summary>The walls' thickness; how far in from the dip's ends they start.</summary>
        public const double Wall = 1.6, FromEnd = 3.0;

        /// <summary>A straight piece of wall: its face's ends, which way is out, its foot and top, its middle and ends along the lap.</summary>
        public readonly struct Piece
        {
            public readonly Vec2 A, B, Out;
            public readonly double Bottom, Top, S, S0, S1;
            public Piece(Vec2 a, Vec2 b, Vec2 o, double bottom, double top, double s, double s0, double s1)
            {
                A = a; B = b; Out = o; Bottom = bottom; Top = top; S = s; S0 = s0; S1 = s1;
            }
        }

        readonly KartTrack _t;
        readonly int _first, _last;
        public readonly KartDip Dip;
        /// <summary>The square of ground this makes instead of the track's flat one (whole metres).</summary>
        public readonly Rect2 Dig;
        /// <summary>The lap distances between which there's a roof.</summary>
        public readonly double Roof0 = -1.0, Roof1;
        /// <summary>At the grid's corners: the floor's height, the ground's, is it open to the sky.</summary>
        public readonly float[,] Floor, Top;
        public readonly bool[,] Hole;
        public int Nx => (int)Dig.Size.X;
        public int Nz => (int)Dig.Size.Y;

        static Vec2 P2(double x, double z) => new Vec2((float)x, (float)z);

        public RoadCut(KartTrack t, KartDip d)
        {
            _t = t;
            Dip = d;
            while (t.Cum[_first + 1] < d.S0)
                _first++;
            _last = _first;
            while (t.Cum[_last + 1] < d.S1)
                _last++;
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
            var a = P2(Math.Floor(lo.X), Math.Floor(lo.Y));
            Dig = new Rect2(a, P2(Math.Ceiling(hi.X), Math.Ceiling(hi.Y)) - a);
            Floor = new float[Nx + 1, Nz + 1];
            Top = new float[Nx + 1, Nz + 1];
            Hole = new bool[Nx + 1, Nz + 1];
            for (int j = 0; j <= Nz; j++)
                for (int i = 0; i <= Nx; i++)
                {
                    var p = Corner(i, j);
                    double y = FloorY(p);
                    Floor[i, j] = (float)y;
                    if (y >= -0.0001)
                        continue;   // (nothing dug here)
                    var (dip, s) = t.DipAt(p);
                    bool open = dip == d && !d.RoofedAt(s);
                    Hole[i, j] = open && d.DepthAt(s) > 0.05 && t.RoadDist(p).D < d.HalfW + 0.3;
                    Top[i, j] = open ? (float)Math.Max(-0.06, y) : 0f;   // (down with the road over a ramp's first metres: no lip)
                }
        }

        public Vec2 Corner(int i, int j) => Dig.Position + P2(i, j);

        /// <summary>The road's depth at p, wall to wall and on under the walls (0 or less).</summary>
        public double FloorY(Vec2 p)
        {
            double best = Dip.HalfW + Wall + 1.5, y = 0.0;
            for (int i = _first; i <= _last; i++)
            {
                Vec2 a = _t.Wp[i], b = _t.Wp[(i + 1) % _t.Wp.Count], d = b - a;
                double k = Math.Clamp(Vec2.Dot(p - a, d) / d.LengthSquared(), 0f, 1f);
                double dist = Vec2.Distance(p, a + d * (float)k), s = _t.Cum[i] + (_t.Cum[i + 1] - _t.Cum[i]) * k;
                if (dist >= best || s <= Dip.S0 || s >= Dip.S1)
                    continue;
                best = dist;
                y = -Dip.DepthAt(s);
            }
            return y;
        }

        public Vec2 Going(double s) => Vec2.Normalize(_t.AtLap(s + 0.5) - _t.AtLap(s - 0.5));

        /// <summary>The point s metres round the lap, lat to the right, on the mitred line of the segment that `of` metres is on (so
        /// pieces meet at the bends).</summary>
        public Vec2 Mitred(double s, double lat, double of)
        {
            int i = 0;
            while (i < _t.Cum.Count - 2 && _t.Cum[i + 1] < of)
                i++;
            var l = _t.Offset(_t.Cum[i] - 1.0, _t.Cum[i + 1] + 1.0, lat);
            return Vec2.Lerp(l[1], l[2], (float)((s - _t.Cum[i]) / (_t.Cum[i + 1] - _t.Cum[i])));
        }

        /// <summary>The lap distances to break its pieces at: its ends (less `from`), its roof's, every bend.</summary>
        public List<double> Breaks(double from)
        {
            var o = new List<double> { Dip.S0 + from, Roof0, Roof1, Dip.S1 - from };
            for (int i = 0; i < _t.Wp.Count; i++)
                if (_t.Cum[i] > Dip.S0 + from + 0.5 && _t.Cum[i] < Dip.S1 - from - 0.5)
                    o.Add(_t.Cum[i]);
            o.Sort();
            return o;
        }

        /// <summary>The walls in pieces of 6 m or less, from under the floor to a kerb over the ground (open) or into the roof.</summary>
        public List<Piece> Walls()
        {
            var o = new List<Piece>();
            var cuts = Breaks(FromEnd);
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
                        Vec2 a = Mitred(u0, side * Dip.HalfW, m), b = Mitred(u1, side * Dip.HalfW, m), d = Vec2.Normalize(b - a);
                        o.Add(new Piece(a, b, new Vec2(-d.Y, d.X) * (float)side, -Math.Max(Dip.DepthAt(u0), Dip.DepthAt(u1)) - 1.0, Dip.RoofedAt(m) ? -0.02 : 0.9, m, u0, u1));
                    }
                }
            return o;
        }

        /// <summary>Makes it solid under root; box(size, middle, yaw in degrees) is the view's own box collider.</summary>
        public void Solid(Transform root, Action<Vec3, Vec3, double> box)
        {
            static double Yaw(Vec2 d) => Math.Atan2(d.X, d.Y) * 180.0 / Math.PI;
            static Vec3 At(Vec2 p, double y) => new Vec3(p.X, (float)y, p.Y);
            static Vec3 Size(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);
            var floor = new List<Vector3>();
            var top = new List<Vector3>();
            for (int j = 0; j < Nz; j++)
                for (int i = 0; i < Nx; i++)
                {
                    if (Floor[i, j] < -0.0001f || Floor[i + 1, j] < -0.0001f || Floor[i + 1, j + 1] < -0.0001f || Floor[i, j + 1] < -0.0001f)
                        Metre(floor, i, j, Floor);
                    if (Covered(i, j))
                        Metre(top, i, j, Top);
                }
            Sheet(root, Dip.Id + " floor", floor);
            Sheet(root, Dip.Id + " top", top);
            foreach (var w in Walls())
                box(Size(Wall, w.Top - w.Bottom, Vec2.Distance(w.A, w.B)), At((w.A + w.B) * 0.5f + w.Out * (float)(Wall * 0.5), (w.Top + w.Bottom) * 0.5), Yaw(w.B - w.A));
            // (a mesh is solid from its front only: these keep the chase camera under the roof)
            double across = Dip.HalfW * 2.0 + 1.0;
            for (double s = Roof0; s < Roof1; s += 4.0)
            {
                Vec2 p0 = _t.AtLap(s), p1 = _t.AtLap(Math.Min(Roof1, s + 4.0));
                if (Vec2.Distance(p0, p1) > 0.01f)
                    box(Size(across, 0.3, Vec2.Distance(p0, p1) + 1.0), At((p0 + p1) * 0.5f, -0.21), Yaw(p1 - p0));
            }
            // (and at each bend a piece across the joint, or the outside of it is open)
            for (int i = 1; i < _t.Wp.Count; i++)
                if (_t.Cum[i] > Roof0 + 0.5 && _t.Cum[i] < Roof1 - 0.5)
                    box(Size(across, 0.3, 2.0 * Math.Min(5.0, Math.Min(_t.Cum[i] - Roof0, Roof1 - _t.Cum[i]))), At(_t.Wp[i], -0.21), Yaw(Going(_t.Cum[i])));
            foreach (double s in new[] { Roof0, Roof1 })
                box(Size(across, 1.9, 0.8), At(_t.AtLap(s) + Going(s) * (s == Roof0 ? 0.4f : -0.4f), -0.05), Yaw(Going(s)));
        }

        /// <summary>Is there ground over the metre whose corner is i, j?</summary>
        public bool Covered(int i, int j) => !Hole[i, j] && !Hole[i + 1, j] && !Hole[i + 1, j + 1] && !Hole[i, j + 1];

        void Metre(List<Vector3> v, int i, int j, float[,] y)
        {
            Vector3 C(int a, int b)
            {
                var p = Corner(a, b);
                return new Vector3(p.X, y[a, b], -p.Y);
            }
            Vector3 p0 = C(i, j), p1 = C(i + 1, j), p2 = C(i + 1, j + 1), p3 = C(i, j + 1);
            v.Add(p0); v.Add(p1); v.Add(p2);
            v.Add(p0); v.Add(p2); v.Add(p3);
        }

        /// <summary>A static mesh collider facing up over these triangles (rays only hit front faces).</summary>
        static void Sheet(Transform root, string name, List<Vector3> v)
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
            g.transform.SetParent(root, false);
            g.AddComponent<MeshCollider>().sharedMesh = m;
        }
    }
}
