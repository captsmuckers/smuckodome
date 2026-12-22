using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What's solid of Sunny Boardwalk, the same on every peer: a rail each side of the road all the way round (tall on the coaster and the pier, where there's a
    /// drop behind it), the funhouse and the ghost train with their roofs, the staff door's passage, what stands about behind the rails. All of it outside the
    /// road's edge + CLEAR.</summary>
    public sealed partial class BeachView
    {
        /// <summary>The rails' middle, either side of the road's; how high they stop a kart, and how high where there's a drop.</summary>
        const double RailLat = 9.35, RailHigh = 2.6, RailTall = 5.0;
        /// <summary>The funhouse's doorways' clear height; its lane's own walls inside (the mirrors); the staff passage's half width and height.</summary>
        const double DoorHigh = 8.6, LaneLat = 9.9, PassW = 3.6, PassHigh = 5.4, PassDoor = 7.2;
        /// <summary>The ghost train's walls.</summary>
        const double GhostWall = 0.4;

        enum Kind { Prom, Coaster, Fair, Pier, Sand }

        sealed class RailBit { public Vec2 A, B; public double Y0, Y1, S; public float Side; public Kind K; public bool Broken; }

        readonly List<RailBit> _rails = new List<RailBit>();
        double DoorIn, DoorOut;
        /// <summary>The funhouse lane's walls (the mirrors stand in them), and the staff passage's.</summary>
        readonly List<(Vec2 A, Vec2 B, float Side, double S)> _lane = new List<(Vec2, Vec2, float, double)>();
        readonly List<(Vec2 A, Vec2 B)> _pass = new List<(Vec2, Vec2)>();

        Kind KindAt(double s)
        {
            s = GdMath.FPosMod(s, T.LapLen);
            return s < SClimb || s >= SHome ? Kind.Prom : s < SFoot ? Kind.Coaster : s < SPier ? Kind.Fair : s < SPierEnd + 1.0 ? Kind.Pier : s < Ghosts.S1 ? Kind.Fair : Kind.Sand;
        }

        void Solids_()
        {
            double s = Sm(12);
            while (!InFun(T.AtLap(s))) s += 0.05;
            DoorIn = s;
            while (InFun(T.AtLap(s))) s += 0.05;
            DoorOut = s;
            Rails();
            FunSolid();
            GhostSolid();
            StaffSolid();
            // behind the rails: nobody gets there, but a kart thrown over one shouldn't end up in a hotel
            Collider(V3(2, 30, 190), V3(-15.6, 14, 0));
            Collider(V3(12, 16, 9), W3(BeachTrack.Bar.GetCenter(), 6));
            Collider(V3(7, 24, 7), W3(BeachTrack.HelterSkelter, 11));
        }

        /// <summary>Lines along the road from s0 to s1 (it may run past the lap's end), a piece every `step` metres, cut at the bends.</summary>
        IEnumerable<(Vec2 A, Vec2 B, double S0, double S1)> Pieces(double s0, double s1, double lat, double step)
        {
            for (int lap = 0; lap < 2; lap++)
                for (int i = 0; i < Wp.Count; i++)
                {
                    double off = lap * T.LapLen, a = Math.Max(s0, T.Cum[i] + off), b = Math.Min(s1, T.Cum[i + 1] + off), len = Vec2.Distance(Wp[i], Wp[(i + 1) % Wp.Count]);
                    if (b - a < 0.05)
                        continue;
                    int n = Math.Max(1, (int)Math.Round((b - a) / step));
                    for (int k = 0; k < n; k++)
                    {
                        double p = GdMath.Lerp(a, b, (double)k / n), q = GdMath.Lerp(a, b, (k + 1.0) / n);
                        yield return (Line(i, (p - off - T.Cum[i]) / len, lat), Line(i, (q - off - T.Cum[i]) / len, lat), p, q);
                    }
                }
        }

        void Rails()
        {
            void Run(double s0, double s1, float side)
            {
                var bits = new List<(Vec2 A, Vec2 B, double S0, double S1)>();
                foreach (var x in Pieces(s0, s1, side * RailLat, 3.0))
                {   // (short ones by the staff's ramp: the rail goes right up to it)
                    int n = ShortcutDist((x.A + x.B) * 0.5f) < 7.0 ? 6 : 1;
                    for (int k = 0; k < n; k++)
                        bits.Add((Vec2.Lerp(x.A, x.B, (float)k / n), Vec2.Lerp(x.A, x.B, (k + 1f) / n), GdMath.Lerp(x.S0, x.S1, (double)k / n), GdMath.Lerp(x.S0, x.S1, (k + 1.0) / n)));
                }
                foreach (var (a, b, p, q) in bits)
                {
                    var m = (a + b) * 0.5f;
                    if (Math.Min(ShortcutDist(m), Math.Min(ShortcutDist(a), ShortcutDist(b))) < 3.3 || Vec2.Distance(a, b) < 0.05f || RoadDist(m) < 8.8)
                        continue;
                    double at = (p + q) * 0.5;
                    var k = KindAt(at);
                    var r = new RailBit { A = a, B = b, Y0 = Ln.ProfAt(p), Y1 = Ln.ProfAt(q), S = GdMath.FPosMod(at, T.LapLen), Side = side, K = k };
                    if (k == Kind.Pier)
                        r.Y0 = r.Y1 = 0.0;
                    _rails.Add(r);
                    double high = k == Kind.Coaster || k == Kind.Pier ? RailTall : RailHigh;
                    Collider(V3(0.4, high + Math.Abs(r.Y1 - r.Y0), Vec2.Distance(a, b) + 0.15), W3(m, (r.Y0 + r.Y1) * 0.5 + high * 0.5 - 0.1), YawDeg(b - a));
                }
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Run(Ghosts.S1 + 0.02, T.LapLen + DoorIn - 0.02, side);
                Run(DoorOut + 0.02, Ghosts.S0 - 0.02, side);
            }
            // the ways the big wheel comes in over the rail and goes out through it
            Vec2 inn = Vec2.Zero, outt = Vec2.Zero;
            var e = T.Erupt!;
            for (double c = BeachMotion.Shake; c < e.Warn + e.On + 3.0; c += 0.02)
            {
                var w = BeachMotion.Wheel(B, e.Phase + c);
                if (c < e.Warn && RoadDist(w.P) > RailLat) inn = w.P;
                if (c > e.Warn + e.On && RoadDist(w.P) < RailLat) outt = w.P;
            }
            foreach (var r in _rails)
                r.Broken = Vec2.Distance((r.A + r.B) * 0.5f, inn) < 3.4f || Vec2.Distance((r.A + r.B) * 0.5f, outt) < 3.4f;
        }

        void FunSolid()
        {
            var room = T.Rooms[0];
            foreach (var (a, b, _) in T.Walls())
                Collider(V3(1.0, room.High + 2.0, Vec2.Distance(a, b)), W3((a + b) * 0.5f, room.High * 0.5 - 1.0), YawDeg(b - a));
            foreach (var g in T.Openings)
            {
                double y = g.Shortcut >= 0 ? PassDoor : DoorHigh;
                Collider(V3(1.0, room.High - y, Vec2.Distance(g.A, g.B)), W3((g.A + g.B) * 0.5f, (room.High + y) * 0.5), YawDeg(g.B - g.A));
            }
            Collider(V3(room.Floor.Size.X, 1.0, room.Floor.Size.Y), W3(room.Floor.GetCenter(), room.High + 0.5));
            // the lane inside: a wall of mirrors each side, open where the staff come out
            foreach (float side in new[] { -1f, 1f })
                foreach (var (a, b, p, q) in Pieces(DoorIn + 0.02, DoorOut - 0.02, side * LaneLat, 2.9))
                {
                    var m = (a + b) * 0.5f;
                    if (ShortcutDist(m) < PassW + 0.4)
                        continue;
                    _lane.Add((a, b, side, (p + q) * 0.5));
                    Collider(V3(0.5, 12, Vec2.Distance(a, b) + 0.1), W3(m, 5.5), YawDeg(b - a));
                }
        }

        /// <summary>The staff passage inside the funhouse: from their door to the mirrors, a wall each side and a ceiling.</summary>
        void StaffSolid()
        {
            var sc = T.Shortcuts[0];
            var pts = new List<Vec2>(sc.Pts) { Wp[BeachTrack.StaffOut] };
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vec2 a = pts[i], b = pts[i + 1], d = Vec2.Normalize(b - a);
                int n = Math.Max(1, (int)Math.Ceiling(Vec2.Distance(a, b)));
                for (int k = 0; k < n; k++)
                {
                    Vec2 p = Vec2.Lerp(a, b, (k + 0.5f) / n);
                    if (InFun(p) && RoadDist(p) > LaneLat + 0.6)
                        Collider(V3(PassW * 2.0 + 1.0, 0.6, Vec2.Distance(a, b) / n + 0.6), W3(p, Lie(p) + PassHigh + 0.3), YawDeg(d));
                }
            }
            foreach (float side in new[] { -1f, 1f })
            {
                // (its walls: the same line, moved over and mitred)
                var line = new List<Vec2>();
                for (int i = 0; i < pts.Count; i++)
                {
                    Vec2 d0 = Vec2.Normalize(i > 0 ? pts[i] - pts[i - 1] : pts[1] - pts[0]), d1 = Vec2.Normalize(i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]);
                    Vec2 n0 = new Vec2(-d0.Y, d0.X), n1 = new Vec2(-d1.Y, d1.X), m = Vec2.Normalize(n0 + n1);
                    line.Add(pts[i] + m * (float)(side * PassW / Math.Max(0.6f, Vec2.Dot(m, n0))));
                }
                for (int i = 0; i < line.Count - 1; i++)
                {
                    int n = Math.Max(1, (int)Math.Ceiling(Vec2.Distance(line[i], line[i + 1]) / 1.5f));
                    for (int k = 0; k < n; k++)
                    {
                        Vec2 a = Vec2.Lerp(line[i], line[i + 1], (float)k / n), b = Vec2.Lerp(line[i], line[i + 1], (k + 1f) / n), m = (a + b) * 0.5f;
                        bool inside = InFun(m, -0.2);
                        if (RoadDist(m) < (inside ? LaneLat - 0.1 : 8.9))
                            continue;
                        double y = Lie(m), high = inside ? PassHigh : 1.6;
                        if (inside)
                            _pass.Add((a, b));
                        else
                            _ramp.Add((a, b));
                        Collider(V3(0.3, high + 1.0, Vec2.Distance(a, b) + 0.1), W3(m, y + high * 0.5 - 0.5), YawDeg(b - a));
                    }
                }
            }
        }

        readonly List<(Vec2 A, Vec2 B)> _ramp = new List<(Vec2, Vec2)>();

        void GhostSolid()
        {
            var sh = Ghosts;
            foreach (double side in new[] { -1.0, 1.0 })
                foreach (var (a, b, _, _) in Pieces(sh.S0, sh.S1, side * (sh.HalfW + GhostWall * 0.5), 5.0))
                    Collider(V3(GhostWall, sh.High + 2.0, Vec2.Distance(a, b) + 0.1), W3((a + b) * 0.5f, sh.High * 0.5), YawDeg(b - a));
            foreach (var (a, b, _, _) in Pieces(sh.S0, sh.S1, 0.0, 5.0))
                Collider(V3(sh.HalfW * 2.0 + 1.0, 0.5, Vec2.Distance(a, b) + 0.1), W3((a + b) * 0.5f, sh.High + 0.25), YawDeg(b - a));
        }
    }
}
