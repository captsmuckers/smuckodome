using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What's solid of Boom &amp; Sons, the same on every peer: the hall's walls, roof and machines, the furnace with the way through it, the
    /// cooling tower with its two doorways, the barriers along the road out of doors. All of it stands outside the road's edge + CLEAR.</summary>
    public sealed partial class FactoryView
    {
        /// <summary>Half a wall of the hall; its doorways' height; the tower's doorways' height over the road; the pit's black water.</summary>
        const double WallHalf = 0.5, DoorHigh = 12.0, TowerDoor = 11.0, PitY = -6.0;
        /// <summary>The furnace's body (narrower than Core's plot: the runoff), and the way through its south end.</summary>
        const double FurX0 = 36.6, FurX1 = 47.4, FurZ0 = -40.0, FurZ1 = -3.0, WayZ0 = -15.2, WayZ1 = -5.6, WayHigh = 6.4;
        /// <summary>The presses' frames: their legs this far either side of the line's middle.</summary>
        const double PressX = 28.0, PressLeg = 9.7;

        /// <summary>Machines and stacks on the hall's floor (middle x z, size x y z): solid, and .Hall / .Line dress them.</summary>
        static readonly (string Id, double X, double Z, double Sx, double Sy, double Sz)[] Lumps =
        {
            ("racks_w", -11.5, -4.0, 5.0, 24.0, 74.0), ("cupola", -8.5, -62.0, 7.0, 24.0, 7.0), ("taps", 15.0, -68.45, 30.0, 14.0, 3.1), ("pit", 13.85, -41.2, 6.7, 1.3, 8.4),
            ("big_one", 14.0, -22.0, 6.8, 9.0, 26.0), ("crates_a", 13.5, 16.0, 7.0, 7.0, 6.0), ("crates_b", 13.5, 26.0, 8.0, 9.0, 7.0), ("missiles", 40.75, -57.0, 11.5, 22.0, 12.0),
            ("vats", 42.0, 1.0, 10.0, 5.0, 8.0), ("mixer", 42.0, 7.2, 5.0, 11.0, 4.4), ("tanks_s", 42.0, 31.65, 40.0, 12.0, 4.7), ("tank_se", 63.0, 27.0, 9.0, 14.0, 9.0),
            ("racks_e", 67.6, -15.0, 4.8, 22.0, 74.0), ("robot_2", 65.6, -54.8, 1.8, 9.0, 1.8),
        };

        double _sOut, _sIn, _sTower0, _sTower1;
        /// <summary>The barriers' pieces: along the road, the outer face away from it.</summary>
        readonly List<(Vec2 A, Vec2 B, double Y0, double Y1, double S, float Side)> _walls = new List<(Vec2, Vec2, double, double, double, float)>();
        /// <summary>The tower's wall in arcs, and its doorways' (angles as Atan2(z, x), the road's height there).</summary>
        readonly List<(double A0, double A1)> _arcs = new List<(double, double)>();
        readonly List<(double A0, double A1, double Y)> _doors = new List<(double, double, double)>();

        void WorksSolid()
        {
            var room = T.Rooms[0];
            foreach (var (a, b, _) in T.Walls())
                Collider(V3(WallHalf * 2.0, room.High + 2.0, Vec2.Distance(a, b)), W3((a + b) * 0.5f, room.High * 0.5 - 1.0), YawDeg(b - a));
            foreach (var g in T.Openings)
            {
                double y = GroundH((g.A + g.B) * 0.5f) + DoorHigh;
                Collider(V3(WallHalf * 2.0, room.High - y, Vec2.Distance(g.A, g.B)), W3((g.A + g.B) * 0.5f, (room.High + y) * 0.5), YawDeg(g.B - g.A));
            }
            Collider(V3(room.Floor.Size.X, 1.0, room.Floor.Size.Y), W3(room.Floor.GetCenter(), room.High + 0.5));
            foreach (var l in Lumps)
                Collider(V3(l.Sx, l.Sy, l.Sz), V3(l.X, l.Sy * 0.5, l.Z));
            // the furnace: its body, its south wall, what's over the way through
            double fx = (FurX0 + FurX1) * 0.5, fw = FurX1 - FurX0;
            Collider(V3(fw, 30.0, WayZ0 - FurZ0), V3(fx, 15.0, (FurZ0 + WayZ0) * 0.5));
            Collider(V3(fw, 30.0, FurZ1 - WayZ1), V3(fx, 15.0, (WayZ1 + FurZ1) * 0.5));
            Collider(V3(fw, 30.0 - WayHigh, WayZ1 - WayZ0), V3(fx, (30.0 + WayHigh) * 0.5, (WayZ0 + WayZ1) * 0.5));
            foreach (var h in T.Hazards)
                if (h.Id == "press")
                    foreach (double s in new[] { -1.0, 1.0 })
                        Collider(V3(1.6, 28.0, 3.0), V3(PressX + s * PressLeg, 14.0, h.A.Y));
            foreach (var (x, z) in OfficeLegs)
                Collider(V3(0.6, 10.5, 0.6), V3(x, 5.25, z));
            TowerSolid();
            Barriers();
        }

        static readonly (double X, double Z)[] OfficeLegs = { (10.4, -4.4), (18.0, -4.4), (10.4, 8.0), (18.0, 8.0) };

        static Vec2 OnTower(double a, double r) => FactoryTrack.Tower + V(Math.Cos(a) * r, Math.Sin(a) * r);

        void TowerSolid()
        {
            const double R = FactoryTrack.TowerR;
            // where the road goes through its wall
            const int N = 1440;
            const double Tau = Math.PI * 2.0;
            bool Way(int k) => RoadDist(OnTower(k * Tau / N, R + 0.6)) < 8.6;
            int start = 0;
            while (!Way(start) || Way(start + 1))
                start++;
            start++;   // (the first bit of wall past a doorway)
            for (int k = start; k < start + N;)
            {
                bool way = Way(k);
                int e = k;
                while (e < start + N && Way(e) == way)
                    e++;
                if (way)
                    _doors.Add((k * Tau / N, e * Tau / N, Ln.RoadY(OnTower((k + e) * Math.PI / N, R))));
                else
                    _arcs.Add((k * Tau / N, e * Tau / N));
                k = e;
            }
            void Ring(double a0, double a1, double y0, double y1)
            {
                int n = Math.Max(1, (int)Math.Ceiling((a1 - a0) * R / 3.0));
                for (int i = 0; i < n; i++)
                {
                    Vec2 p = OnTower(a0 + (a1 - a0) * i / n, R + 0.6), q = OnTower(a0 + (a1 - a0) * (i + 1) / n, R + 0.6);
                    Collider(V3(1.2, y1 - y0, Vec2.Distance(p, q) + 0.1), W3((p + q) * 0.5f, (y0 + y1) * 0.5), YawDeg(q - p));
                }
            }
            foreach (var (a0, a1) in _arcs)
                Ring(a0, a1, -9.0, 34.0);
            foreach (var (a0, a1, y) in _doors)
                Ring(a0, a1, y + TowerDoor, 34.0);
        }

        /// <summary>Along the road out of doors, both sides, CLEAR past its edge: a parapet on the tower's ledge, the bridge's pipes, whatever they
        /// had lying about after that. Open where the tipper drives in and out.</summary>
        void Barriers()
        {
            double s = 0.0;
            while (InHall(T.AtLap(s), 0.0)) s += 0.05;
            _sOut = s;
            while (FromTower(T.AtLap(s)) > FactoryTrack.TowerR) s += 0.05;
            _sTower0 = s;
            while (FromTower(T.AtLap(s)) < FactoryTrack.TowerR) s += 0.05;
            _sTower1 = s;
            s = T.LapLen - 0.01;
            while (InHall(T.AtLap(s), 0.0)) s -= 0.05;
            _sIn = s;
            const double Lat = 9.2;
            void Run(double s0, double s1, float side)
            {
                var cuts = new List<double> { s0 };
                for (int i = 0; i < Wp.Count; i++)
                    if (T.Cum[i] > s0 + 0.01 && T.Cum[i] < s1 - 0.01)
                        cuts.Add(T.Cum[i]);
                cuts.Add(s1);
                var line = T.Offset(s0, s1, side * Lat);
                for (int i = 0; i < line.Count - 1; i++)
                {
                    int n = Math.Max(1, (int)Math.Ceiling(Vec2.Distance(line[i], line[i + 1]) / 4.2));
                    for (int k = 0; k < n; k++)
                    {
                        Vec2 a = Vec2.Lerp(line[i], line[i + 1], (float)k / n), b = Vec2.Lerp(line[i], line[i + 1], (float)(k + 1) / n), m = (a + b) * 0.5f;
                        if (side > 0 && TipperGap(m))
                            continue;
                        double y0 = Ln.ProfAt(GdMath.Lerp(cuts[i], cuts[i + 1], (double)k / n)), y1 = Ln.ProfAt(GdMath.Lerp(cuts[i], cuts[i + 1], (k + 1.0) / n));
                        _walls.Add((a, b, y0, y1, GdMath.Lerp(cuts[i], cuts[i + 1], (k + 0.5) / n), side));
                        Collider(V3(0.8, 3.4 + Math.Abs(y1 - y0), Vec2.Distance(a, b) + 0.2), W3(m, (y0 + y1) * 0.5 - 0.05), YawDeg(b - a));
                    }
                }
            }
            Run(_sOut - 0.4, _sIn + 0.4, -1f);
            Run(_sOut - 0.4, _sTower0 + 4.0, 1f);
            Run(_sTower1 - 4.0, _sIn + 0.4, 1f);
        }

        /// <summary>Would a barrier at p stand in the tipper's way?</summary>
        bool TipperGap(Vec2 p)
        {
            var h = T.Hazards.Find(x => x.Id == "tipper")!;
            double len = Vec2.Distance(h.A, h.B), v = len / h.On;
            for (double u = -WorksMotion.TipLead * v; u < len + WorksMotion.TipTrail * v; u += 1.0)
                if (Vec2.Distance(p, TipperAt(h, u).P) < 4.6)
                    return true;
            return false;
        }

        /// <summary>The tipper's way, `along` metres past its hazard's A: straight on its line over its whole reach, curving in from the scrap yard
        /// before it and up over the heap after it.</summary>
        static (Vec2 P, Vec2 D) TipperAt(KartHazard h, double along)
        {
            Vec2 At(double u)
            {
                double len = Vec2.Distance(h.A, h.B), x = u < -3.0 ? Math.Pow(-3.0 - u, 1.6) * 0.42 : u > len + 3.0 ? Math.Pow(u - len - 3.0, 1.6) * 0.36 : 0.0;
                var d = h.Dir;
                return h.A + d * (float)u + new Vec2(d.Y, -d.X) * (float)x;   // (out to its left: west)
            }
            Vec2 p = At(along), q = At(along + 0.4);
            return (p, Vec2.Normalize(q - p));
        }
    }
}
