using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Kart
{
    /// <summary>Am I facing the wrong way? (2026-12-22: a new player was turned round and couldn't tell which way to go.) Worked out on each
    /// screen from the track's own line, so a client needs nothing sent. A shortcut counts by its own line: the road beside it may
    /// run the other way.</summary>
    public sealed class KartWay
    {
        /// <summary>Facing back this long before the sign comes; facing ahead this long before it goes.</summary>
        public const double After = 0.9, Until = 0.15;
        const double BackDot = -0.35, FineDot = 0.1, Look = 7.0;
        double _t;

        /// <summary>The sign is up; the shorter way round: -1 left, 1 right.</summary>
        public bool Wrong { get; private set; }
        public int Turn { get; private set; } = 1;

        public void Clear() { Wrong = false; _t = 0.0; }

        /// <summary>Which way the race goes at pos (length 1).</summary>
        public static Vector2 WayAt(KartTrack t, Vector2 pos)
        {
            double best = 1e9, s = 0.0;
            int n = t.Wp.Count;
            for (int i = 0; i < n; i++)
            {
                var r = KartTrack.Seg(pos, t.Wp[i], t.Wp[(i + 1) % n]);
                if (r.D < best)
                    (best, s) = (r.D, t.Cum[i] + (t.Cum[i + 1] - t.Cum[i]) * r.T);
            }
            var way = t.AtLap((s + Look) % t.LapLen) - t.AtLap(s);
            foreach (var c in t.Shortcuts)
                for (int i = 0; i + 1 < c.Pts.Count; i++)
                {
                    var r = KartTrack.Seg(pos, c.Pts[i], c.Pts[i + 1]);
                    if (r.D < best)
                        (best, way) = (r.D, c.Pts[i + 1] - c.Pts[i]);
                }
            return way.LengthSquared() > 1e-6f ? Vector2.Normalize(way) : new Vector2(0f, -1f);
        }

        /// <summary>Every frame while I race; pos and face in room space (x, z). free: it's mine to steer (not spinning, not being rescued).</summary>
        public void Step(KartTrack t, Vector2 pos, Vector2 face, bool free, double dt)
        {
            if (!free || face.LengthSquared() < 1e-6f)
            {
                Clear();
                return;
            }
            face = Vector2.Normalize(face);
            var way = WayAt(t, pos);
            double dot = Vector2.Dot(face, way), side = face.X * way.Y - face.Y * way.X;
            if (!Wrong)
            {
                _t = dot < BackDot ? _t + dt : 0.0;
                if (_t < After)
                    return;
                Wrong = true;
                Turn = side >= 0.0 ? 1 : -1;   // (x right, z towards me: a positive turn is to the right)
                _t = 0.0;
                return;
            }
            if (Math.Abs(side) > 0.25)
                Turn = side >= 0.0 ? 1 : -1;   // (dead astern it keeps its side)
            _t = dot > FineDot ? _t + dt : 0.0;
            if (_t >= Until)
                Clear();
        }
    }
}
