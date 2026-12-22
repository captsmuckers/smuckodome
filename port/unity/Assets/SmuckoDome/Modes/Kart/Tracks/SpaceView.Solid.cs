using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What stops a kart on Star Station, on every peer: plain boxes behind everything that's drawn. No solid thing is within 3 m of the
    /// road's edge. The walls run in lines (<see cref="Run"/>): the looks are drawn along the same ones.</summary>
    public sealed partial class SpaceView
    {
        /// <summary>A stretch of wall beside the road: from u0 to u1, off metres to the right of its middle, high over the road; what it's part of.</summary>
        public readonly struct Run
        {
            public readonly string Place;
            public readonly double U0, U1, Off, High;
            public Run(string place, double u0, double u1, double off, double high) { Place = place; U0 = u0; U1 = u1; Off = off; High = high; }
        }

        /// <summary>A corridor: its two walls' lines and its ceiling's height; where each wall stops for a hall is worked out from the hall.</summary>
        public sealed class Corridor
        {
            public string Place = "";
            public double L0, L1, R0, R1, High;
        }

        public readonly List<Run> Runs = new List<Run>();
        readonly List<Corridor> _ways = new List<Corridor>();

        static bool InHall(Vec2 p) => Vec2.Distance(p, CoreC) < HallR;
        static bool InRing(Vec2 p) => Vec2.Distance(p, RingC) < RingOut && Vec2.Distance(p, RingC) > RingIn;

        /// <summary>Is p in the waste chute's way? (From road to road: its points stop short of the walls beside both.)</summary>
        bool ByChute(Vec2 p, double grow)
        {
            var sc = T.Shortcuts[0];
            double d = Math.Min(ShortcutDist(p), Math.Min(KartTrack.Seg(p, T.Wp[sc.From], sc.Pts[0]).D, KartTrack.Seg(p, sc.Pts[sc.Pts.Count - 1], T.Wp[sc.To]).D));
            return d < sc.W * 0.5 + grow;
        }

        List<Vec2>? _chute;

        /// <summary>The chute as built: the shortcut's points, and on to the wall of the service deck it comes out through.</summary>
        List<Vec2> ChutePts
        {
            get
            {
                if (_chute != null)
                    return _chute;
                var sc = T.Shortcuts[0];
                _chute = new List<Vec2>(sc.Pts);
                Vec2 a = sc.Pts[sc.Pts.Count - 1], b = T.Wp[sc.To];
                float u = 0f;
                while (u < 1f && RoadDist(Vec2.Lerp(a, b, u)) > WallOff + 0.2)
                    u += 0.02f;
                if (u > 0.02f)
                    _chute.Add(Vec2.Lerp(a, b, u));
                return _chute;
            }
        }

        void Solid()
        {
            double o = WallOff;
            Corridor Add(string place, double l0, double l1, double r0, double r1, double high)
            {
                var c = new Corridor { Place = place, L0 = l0, L1 = l1, R0 = r0, R1 = r1, High = high };
                _ways.Add(c);
                Runs.Add(new Run(place, l0, l1, -o, high));
                Runs.Add(new Run(place, r0, r1, o, high));
                return c;
            }
            // the way in to the ring: its walls end where they meet the ring's outer one
            Add("avenue", 0.8, Meets(-o, 0.9, 3.0, p => Vec2.Distance(p, RingC) < RingOut), 0.8, Meets(o, 0.9, 3.0, p => Vec2.Distance(p, RingC) < RingOut), 10.0);
            // the spoke, out of the ring and in to the reactor
            Add("spoke", 12.9, Meets(-o, 14.6, 17.0, InHall), Meets(o, 13.0, 14.6, p => Vec2.Distance(p, RingC) < RingIn), Meets(o, 14.8, 17.0, InHall), 10.0);
            // past the vents, the airlock
            Add("vents", Meets(-o, 20.6, 22.0, p => !InHall(p)), 23.1, Meets(o, 20.6, 22.0, p => !InHall(p)), 23.1, 8.5);
            Add("airlock", 23.1, 24.0, 23.1, 24.0, 9.5);
            // home from the greenhouse
            Add("service", Meets(-o, 31.0, 32.5, p => Vec2.Distance(p, DomeC) > DomeR), 36.1, Meets(o, 31.0, 32.5, p => Vec2.Distance(p, DomeC) > DomeR), 36.1, 9.0);

            foreach (var r in Runs)
                WallAlong(r.U0, r.U1, r.Off, -1.0, r.High + 0.5, p => r.Place == "service" && ByChute(p, 1.4));
            foreach (var c in _ways)
                for (int i = (int)Math.Floor(Math.Min(c.L0, c.R0)); i < Math.Max(c.L1, c.R1); i++)
                {
                    double u0 = Math.Max(i, Math.Min(c.L0, c.R0)), u1 = Math.Min(i + 1, Math.Max(c.L1, c.R1));
                    int n = Math.Max(1, (int)Math.Ceiling(SegLen(i) * (u1 - u0) / 7.0));
                    for (int k = 0; k < n; k++)
                    {
                        double a = u0 + (u1 - u0) * k / n, b = u0 + (u1 - u0) * (k + 1) / n;
                        Slab(By(a, 0), By(b, 0), o * 2.0 + 3.0, Math.Max(RoadY(a), RoadY(b)) + c.High + 0.8, 1.0);
                    }
                }

            HangarSolid();
            RingSolid();
            // the reactor hall: its wall, its ceiling, the cage round the core
            RoundWall(CoreC, HallR, -1.0, HallHigh, 128, p => RoadDist(p) < o + 0.1);
            Collider(V3(HallR * 2 + 2, 1, HallR * 2 + 2), W3(CoreC, HallHigh + 0.5));
            RoundWall(CoreC, 8.4f, -1.0, HallHigh, 20, p => false, true);

            // the hull: a rail each side that nothing gets over
            WallAlong(24.0, Meets(-9.0, 26.6, 28.5, InDomeWall), -9.0, -2.0, 7.0, p => false);
            WallAlong(24.0, Meets(9.0, 26.6, 28.5, InDomeWall), 9.0, -2.0, 7.0, p => ByChute(p, 1.4));

            // the greenhouse: a round wall, open where the road and nothing else goes through, and a roof
            RoundWall(DomeC, (float)(DomeR - 0.4f), -2.0, 24.0, 72, p => RoadDist(p) < o + 0.4);
            Collider(V3(DomeR * 2, 1, DomeR * 2), W3(DomeC, 33.0));

            // the chute: a wall each side as soon as it's clear of the road's own runoff, and a lid
            var pts = ChutePts;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var d = Vec2.Normalize(pts[i + 1] - pts[i]);
                float len = Vec2.Distance(pts[i], pts[i + 1]);
                int n = Math.Max(1, (int)(len / 2f));
                for (int k = 0; k < n; k++)
                {
                    Vec2 a = pts[i] + d * (len * k / n), b = pts[i] + d * (len * (k + 1) / n), mid = (a + b) * 0.5f;
                    foreach (double side in new[] { -1.0, 1.0 })
                    {
                        var q = mid + Right(d) * (float)(side * (ChuteOff + 0.25));
                        if (RoadDist(q) < W * 0.5 + 3.3)
                            continue;
                        Collider(V3(0.5, 9, len / n + 0.5), W3(q, Lie(mid) + 3.5), YawDeg(d));
                    }
                    if (RoadDist(mid) > W * 0.5 + 4.0)
                        Slab(a, b, ChuteOff * 2 + 1, Math.Max(Lie(a), Lie(b)) + ChuteHigh + 0.5, 0.8);
                }
            }
        }

        const float ChuteOff = 3.75f, ChuteHigh = 6.8f;

        static bool InDomeWall(Vec2 p) => Vec2.Distance(p, DomeC) < DomeR - 0.4f;

        /// <summary>A wall along the course: 0.6 thick, its inner face at off; from lo to hi over the ground; none where gap says.</summary>
        void WallAlong(double u0, double u1, double off, double lo, double hi, Func<Vec2, bool> gap)
        {
            for (int i = (int)Math.Floor(u0); i < u1; i++)
            {
                double a = Math.Max(i, u0), b = Math.Min(i + 1, u1);
                int n = Math.Max(1, (int)Math.Ceiling(SegLen(i) * (b - a) / 3.0));
                for (int k = 0; k < n; k++)
                {
                    double ua = a + (b - a) * k / n, ub = a + (b - a) * (k + 1) / n;
                    Vec2 p = By(ua, off), q = By(ub, off), mid = (p + q) * 0.5f;
                    if (gap(mid) || Vec2.Distance(p, q) < 0.02f)
                        continue;
                    double y = RoadY((ua + ub) * 0.5);
                    Collider(V3(0.6, hi - lo, Vec2.Distance(p, q) + 0.4), W3(mid + Right(Way(i + 0.5)) * (float)(Math.Sign(off) * 0.3), y + (hi + lo) * 0.5), YawDeg(q - p));
                }
            }
        }

        /// <summary>A round wall about c, its inner face at r (or its outer one: the reactor's cage), in n flat pieces.</summary>
        void RoundWall(Vec2 c, float r, double lo, double hi, int n, Func<Vec2, bool> gap, bool outward = false)
        {
            float mid = outward ? r - 0.3f : r + 0.3f, len = 2f * mid * Mathf.Tan(Mathf.PI / n) + 0.1f;
            for (int k = 0; k < n; k++)
            {
                double a = (k + 0.5) * Math.PI * 2.0 / n;
                Vec2 d = V(Math.Cos(a), Math.Sin(a)), p = c + d * mid;
                if (gap(c + d * r))
                    continue;
                double y = Lie(c + d * (r - 1f));
                Collider(V3(0.6, hi - lo, len), W3(p, y + (lo + hi) * 0.5), YawDeg(Right(d)));
            }
        }

        /// <summary>A flat lid from a to b, wide across, its underside at y.</summary>
        void Slab(Vec2 a, Vec2 b, double wide, double y, double thick)
            => Collider(V3(wide, thick, Vec2.Distance(a, b) + 1.0), W3((a + b) * 0.5f, y + thick * 0.5), YawDeg(b - a));

        void HangarSolid()
        {
            var r = T.Rooms[0].Floor;
            float x0 = r.Position.X, z0 = r.Position.Y, x1 = r.End.X, z1 = r.End.Y;
            double h = T.Rooms[0].High;
            Collider(V3(1, h + 2, z1 - z0 + 2), V3(x0 - 0.5, h * 0.5, (z0 + z1) * 0.5));
            Collider(V3(1, h + 2, z1 - z0 + 2), V3(x1 + 0.5, h * 0.5, (z0 + z1) * 0.5));
            foreach (float z in new[] { z0 - 0.5f, z1 + 0.5f })
            {
                Collider(V3(-WallOff - x0, h + 2, 1), V3((x0 - WallOff) * 0.5, h * 0.5, z));
                Collider(V3(x1 - WallOff, h + 2, 1), V3((x1 + WallOff) * 0.5, h * 0.5, z));
                Collider(V3(WallOff * 2, h - 10, 1), V3(0, 11 + (h - 10) * 0.5, z));   // (over the way in and out)
            }
            Collider(V3(x1 - x0 + 2, 1, z1 - z0 + 2), V3((x0 + x1) * 0.5, h + 0.5, (z0 + z1) * 0.5));
            foreach (var (p, _, size) in Parked)
                Collider(V3(size * 0.62, 4, size * 0.9), W3(p, 2), 0);
        }

        /// <summary>The ships standing in the hangar: where, which way they look (degrees), how long.</summary>
        static readonly (Vec2 P, float Yaw, float Size)[] Parked = { (V(18.5, -13), 200f, 13f), (V(19, 6), 165f, 12f), (V(18.5, 25), 215f, 13f), (V(-19, 27), 20f, 11f) };

        /// <summary>Where round the ring its hall ends: at a bulkhead by the way in, and past the way out.</summary>
        double _ringA0, _ringA1;

        /// <summary>Is the ring's outer (or inner) wall open there, for the road?</summary>
        bool RingGap(double a, float r)
        {
            var p = OnRing(a, r);
            return RoadDist(p) < WallOff + 0.05;
        }

        void RingSolid()
        {
            var way = _ways[0];
            var spoke = _ways[1];
            _ringA0 = RingAngle(By(way.R1, WallOff));      // (the avenue's east wall meets the ring here)
            _ringA1 = RingAngle(By(spoke.L0, -WallOff));   // (and the spoke's south wall starts here)
            const double Step = 3.0;
            for (double a = _ringA0; a < _ringA1; a += Step)
                foreach (float r in new[] { RingIn, RingOut })
                {
                    double m = Math.Min(a + Step * 0.5, _ringA1);
                    if (RingGap(m, r) || (r == RingOut && a < RingAngle(By(way.L1, -WallOff)) - 1.0) || (r == RingIn && m > RingAngle(By(spoke.R0, WallOff))))
                        continue;
                    Vec2 p = OnRing(a, r), q = OnRing(a + Step, r), o = Vec2.Normalize(p - RingC) * (r == RingIn ? -0.3f : 0.3f);
                    Collider(V3(0.6, RingHigh + 2, Vec2.Distance(p, q) + 0.4), W3((p + q) * 0.5f + o, RingHigh * 0.5), YawDeg(q - p));
                }
            // the two bulkheads across it
            void Across(Vec2 p, Vec2 q, float side)
            {
                var d = q - p;
                Collider(V3(0.6, RingHigh + 2, d.Length()), W3((p + q) * 0.5f + Right(Vec2.Normalize(d)) * side, RingHigh * 0.5), YawDeg(d));
            }
            Across(OnRing(_ringA0, RingIn), OnRing(_ringA0, RingOut), RingBulk);
            Across(By(spoke.L0, -WallOff), OnRing(_ringA1, RingOut + 0.4), -RingBulk);
            for (double a = _ringA0 - 4; a < _ringA1 + 8; a += 7.5)
            {
                Vec2 p = OnRing(a, 50), q = OnRing(a + 7.5, 50);
                Collider(V3(RingOut - RingIn + 1, 1, Vec2.Distance(p, q) * 1.24 + 0.5), W3((p + q) * 0.5f, RingHigh + 0.5), YawDeg(q - p));
            }
        }

        /// <summary>Which side of its line the first bulkhead's box is (away from the hall).</summary>
        const float RingBulk = 0.3f;
    }
}
