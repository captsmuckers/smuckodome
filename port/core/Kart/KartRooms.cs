using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>A room the road goes through (port-only, Ghoul Manor): its floor, in XZ. Its walls are its four sides less the
    /// track's <see cref="KartOpening"/>s; rooms next door share a wall.</summary>
    public sealed class KartRoom
    {
        public string Id = "";
        public Rect2 Floor;
        /// <summary>Its ceiling's height (m).</summary>
        public double High = 12.0;
    }

    /// <summary>A doorway: the stretch A..B of a wall (along X or Z) that isn't there. Shortcut: the shortcut that uses it, -1 =
    /// the main road.</summary>
    public sealed class KartOpening
    {
        public string Id = "";
        public Vector2 A, B;
        public int Shortcut = -1;
    }

    public partial class KartTrack
    {
        /// <summary>The building on the course, if it has one: data only, for the view and the tests (walls aren't solid in
        /// Core; the off-track rescue does that job).</summary>
        public List<KartRoom> Rooms = new List<KartRoom>();
        public List<KartOpening> Openings = new List<KartOpening>();

        /// <summary>Every piece of wall: each room's sides, less the openings on them. A wall two rooms share comes once for
        /// each (Room says whose side it is).</summary>
        public List<(Vector2 A, Vector2 B, int Room)> Walls()
        {
            var o = new List<(Vector2, Vector2, int)>();
            for (int k = 0; k < Rooms.Count; k++)
            {
                Vector2 p = Rooms[k].Floor.Position, q = p + Rooms[k].Floor.Size;
                Side(o, k, true, p.Y, p.X, q.X);
                Side(o, k, true, q.Y, p.X, q.X);
                Side(o, k, false, p.X, p.Y, q.Y);
                Side(o, k, false, q.X, p.Y, q.Y);
            }
            return o;
        }

        /// <summary>One side from..to: along X at z = at, or along Z at x = at.</summary>
        void Side(List<(Vector2, Vector2, int)> o, int room, bool alongX, float at, float from, float to)
        {
            var gaps = new List<(float A, float B)>();
            foreach (var g in Openings)
            {
                float a0 = alongX ? g.A.Y : g.A.X, b0 = alongX ? g.B.Y : g.B.X;
                if (Math.Abs(a0 - at) > 0.01f || Math.Abs(b0 - at) > 0.01f)
                    continue;
                float a = alongX ? g.A.X : g.A.Y, b = alongX ? g.B.X : g.B.Y;
                gaps.Add((Math.Min(a, b), Math.Max(a, b)));
            }
            gaps.Sort((x, y) => x.A.CompareTo(y.A));
            float s = from;
            foreach (var (a, b) in gaps)
            {
                if (b <= s || a >= to)
                    continue;
                if (a > s)
                    o.Add(Piece(alongX, at, s, a, room));
                s = b;
            }
            if (s < to)
                o.Add(Piece(alongX, at, s, to, room));
        }

        static (Vector2, Vector2, int) Piece(bool alongX, float at, float a, float b, int room)
            => alongX ? (new Vector2(a, at), new Vector2(b, at), room) : (new Vector2(at, a), new Vector2(at, b), room);
    }
}
