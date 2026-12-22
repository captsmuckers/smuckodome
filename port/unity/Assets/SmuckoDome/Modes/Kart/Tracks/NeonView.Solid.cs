using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>What's solid of NEON CITY, the same on every peer: the casino's and the club's halls (Core's rooms), the arcade machine
    /// (Core's shell), the velvet lounge round the shortcut, the round thing in the middle of each place, the data tunnel
    /// (<see cref="RoadCut"/>). The towers' own boxes are where they're placed.</summary>
    public sealed partial class NeonView
    {
        /// <summary>Half a hall's wall; its doorways' height; the arcade machine's walls and its coin door's height; half the lounge's
        /// room, its ceiling; the plaza's island (the lounge stands close to it).</summary>
        const double WallHalf = 0.5, DoorHigh = 11.0, CabinetWall = 2.0, CoinHigh = 9.0, LoungeHalf = 3.7, LoungeHigh = 6.4, FountainR = 10.5;
        const double RimHigh = 0.9;

        RoadCut _cut = null!;

        KartRoom Hall(string id) => T.Rooms.Find(r => r.Id == id)!;
        KartShell Arcade => T.Shells[0];

        void HallsSolid()
        {
            foreach (var (a, b, room) in T.Walls())
                Collider(V3(WallHalf * 2.0, T.Rooms[room].High, Vec2.Distance(a, b)), W3((a + b) * 0.5f, T.Rooms[room].High * 0.5), YawDeg(b - a));
            foreach (var g in T.Openings)
            {
                double high = Hall(g.Id.Substring(0, g.Id.IndexOf('_'))).High;
                Collider(V3(WallHalf * 2.0, high - DoorHigh, Vec2.Distance(g.A, g.B)), W3((g.A + g.B) * 0.5f, (high + DoorHigh) * 0.5), YawDeg(g.B - g.A));
            }
            foreach (var r in T.Rooms)
                Collider(V3(r.Floor.Size.X, 1.0, r.Floor.Size.Y), W3(r.Floor.GetCenter(), r.High + 0.5));
        }

        void ArcadeSolid()
        {
            var sh = Arcade;
            var (left, right) = T.ShellWalls(sh);
            foreach (var (wall, side) in new[] { (left, -1f), (right, 1f) })
                for (int i = 0; i < wall.Count - 1; i++)
                {
                    var d = Vec2.Normalize(wall[i + 1] - wall[i]);
                    Collider(V3(CabinetWall, sh.High, Vec2.Distance(wall[i], wall[i + 1])), W3((wall[i] + wall[i + 1]) * 0.5f + new Vec2(-d.Y, d.X) * (float)(side * CabinetWall * 0.5), sh.High * 0.5), YawDeg(d));
                }
            Vec2 a = T.AtLap(sh.S0), b = T.AtLap(sh.S1), along = Vec2.Normalize(b - a);
            double wide = (sh.HalfW + CabinetWall) * 2.0;
            Collider(V3(wide, 1.0, Vec2.Distance(a, b)), W3((a + b) * 0.5f, sh.High + 0.5), YawDeg(along));
            foreach (var p in new[] { a + along * 0.5f, b - along * 0.5f })   // (over the coin door, and over the way out)
                Collider(V3(wide, sh.High - CoinHigh, 1.0), W3(p, (sh.High + CoinHigh) * 0.5), YawDeg(along));
        }

        /// <summary>The lounge's walls and ceiling in short pieces, where they're clear of the main road: ends of the piece, which way is
        /// out (zero: the ceiling's middle line).</summary>
        List<(Vec2 A, Vec2 B, Vec2 Out)> Lounge()
        {
            var o = new List<(Vec2, Vec2, Vec2)>();
            var pts = T.Shortcuts[0].Pts;
            foreach (double side in new[] { -1.0, 0.0, 1.0 })
            {
                var line = new List<Vec2>();
                for (int i = 0; i < pts.Count; i++)
                {
                    Vec2 d0 = Vec2.Normalize(pts[Math.Max(1, i)] - pts[Math.Max(1, i) - 1]), d1 = i < pts.Count - 1 ? Vec2.Normalize(pts[i + 1] - pts[i]) : d0;
                    Vec2 n0 = new Vec2(-d0.Y, d0.X), n = Vec2.Normalize(n0 + new Vec2(-d1.Y, d1.X));
                    line.Add(pts[i] + n * (float)(side * LoungeHalf / Vec2.Dot(n, n0)));
                }
                for (int i = 0; i < line.Count - 1; i++)
                {
                    int n = Math.Max(1, (int)Math.Round(Vec2.Distance(line[i], line[i + 1])));
                    for (int k = 0; k < n; k++)
                    {
                        Vec2 a = Vec2.Lerp(line[i], line[i + 1], (float)k / n), b = Vec2.Lerp(line[i], line[i + 1], (float)(k + 1) / n), d = Vec2.Normalize(b - a);
                        if (Math.Min(RoadDist(a), RoadDist(b)) > W * 0.5 + Clear + (side == 0.0 ? 1.0 : 0.25))
                            o.Add((a, b, new Vec2(-d.Y, d.X) * (float)side));
                    }
                }
            }
            return o;
        }

        void LoungeSolid()
        {
            foreach (var (a, b, side) in Lounge())
                if (side == Vec2.Zero)
                    Collider(V3(LoungeHalf * 2.0 + 0.8, 0.5, Vec2.Distance(a, b) + 0.6), W3((a + b) * 0.5f, LoungeHigh + 0.25), YawDeg(b - a));
                else
                    Collider(V3(0.4, LoungeHigh + 0.5, Vec2.Distance(a, b) + 0.1), W3((a + b) * 0.5f + side * 0.2f, (LoungeHigh + 0.5) * 0.5), YawDeg(b - a));
        }

        /// <summary>Is p by the arcade machine (no towers against its sides)?</summary>
        bool ByArcade(Vec2 p, double r) => Seg(p, T.AtLap(Arcade.S0), T.AtLap(Arcade.S1)).D < Arcade.HalfW + CabinetWall + r;
    }
}
