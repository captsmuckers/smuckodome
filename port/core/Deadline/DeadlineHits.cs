using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>A coworker along a ray: the entry t and whether it went through the head (_ray_zombie's [t, head?]).</summary>
    public readonly struct ZedHit
    {
        public readonly double T;
        public readonly bool Head;

        public ZedHit(double t, bool head)
        {
            T = t;
            Head = head;
        }
    }

    /// <summary>
    /// Card P4-DL-06 (part 1): hit geometry of game.gd, all static: _head_pos, _ray_sphere, _ray_cyl, _ray_zombie,
    /// _wobble, _ceil_clip (game.gd:1995-2077, 2167-2202). Golden: deadline_rules/rays, wobble; gate: DeadlineHitsTests.
    /// Vector math is Godot's 32-bit Vector3 (System.Numerics); scalars stay double as GDScript's float.
    /// </summary>
    public static class DeadlineHits
    {
        /// <summary>game.gd:1995-2000 the head centre (crawlers: low, ahead of the body).</summary>
        public static Vector3 HeadPos(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:2004-2012 entry t, or -1.</summary>
        public static double RaySphere(Vector3 o, Vector3 a, Vector3 c, double r) => throw new NotImplementedException();

        /// <summary>game.gd:2016-2040 entry t into an upright cylinder (side, then the caps), or -1.</summary>
        public static double RayCyl(Vector3 o, Vector3 a, Vector2 c2, double r, double y0, double y1) => throw new NotImplementedException();

        /// <summary>game.gd:2045-2060 null = missed.</summary>
        public static ZedHit? RayZombie(Vector3 o, Vector3 a, DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:2066-2077 a random direction within `spread` of `a`: two randf from `rng`, or from the global
        /// generator `g` when rng is null.</summary>
        public static Vector3 Wobble(Vector3 a, double spread, GodotRng? rng, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>game.gd:2167-2202 where a camera ray stops above the wall tops (&lt;= t1).</summary>
        public static double CeilClip(Vector3 o, Vector3 a, double t0, double t1) => throw new NotImplementedException();
    }

    /// <summary>
    /// Card P4-DL-06 (part 2): game.gd's lag-rewind history (_zhist, _zhist_push, _seen: 2079-2122). Golden:
    /// deadline_rules/seen; gate: DeadlineHitsTests.Seen. _view_lag (2097-2104) reads ENet's round trip: engine side.
    /// </summary>
    public sealed class ZHistory
    {
        /// <summary>[[time, {id: [x, y, z, yaw]}], ...] newest last.</summary>
        public readonly List<(double Time, GdDict<int, double[]> Snap)> Hist = new List<(double, GdDict<int, double[]>)>();

        /// <summary>game.gd:2083-2091 snapshot every coworker now, drop entries older than ZHIST_T (keep 2).</summary>
        public void Push(double now, GdDict<int, DlZed> z) => throw new NotImplementedException();

        /// <summary>game.gd:2108-2122 the coworker as seen `lag` seconds ago (a copy with the old x/y/z/yaw), or itself.</summary>
        public DlZed Seen(DlZed d, double lag, double now) => throw new NotImplementedException();
    }
}
