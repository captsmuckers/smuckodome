using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-09: the pure parts of games/deadline/minimap.gd: the baked floor plan (119-160), the map transform
    /// (320-336) and the server-side coworker positions (340-351). The engine (Minimap.cs, P4-DL-52) turns the plan into a
    /// texture and draws. Golden: deadline_map/plan, xform, zeds (tools/port_export/deadline_map.gd); gate:
    /// DeadlineMapTests.
    /// </summary>
    public static class MinimapPlan
    {
        /// <summary>minimap.gd:25 texture pixels per metre.</summary>
        public const int Px = 6;
        /// <summary>minimap.gd:26 radar diameter.</summary>
        public const double Size = 140.0;
        /// <summary>minimap.gd:28 metres from the centre to the rim (small radar).</summary>
        public const double Range = 22.0;
        /// <summary>minimap.gd:32 canvas px per metre on the big map.</summary>
        public const double BigPx = 7.0;
        /// <summary>minimap.gd:46 enum { SMALL, BIG, HIDDEN }.</summary>
        public const int Small = 0, Big = 1, Hidden = 2;
        /// <summary>Plan colour indices: 0 transparent, then COL_FLOOR, COL_BLOCK, COL_WALL, COL_WINDOW (minimap.gd:36-39).</summary>
        public static readonly Rgba[] Colors =
        {
            Rgba.Transparent, new Rgba(0.36f, 0.4f, 0.44f, 1.0f), new Rgba(0.26f, 0.29f, 0.32f, 1.0f),
            new Rgba(0.86f, 0.9f, 0.92f, 1.0f), new Rgba(0.45f, 0.7f, 0.95f, 1.0f),
        };

        /// <summary>minimap.gd:121-146 bake_plan (with _wall 149-154, _fill 157-162): Floor.W * Px by Floor.H * Px colour
        /// indices into <see cref="Colors"/>, row-major (index = y * width + x).</summary>
        public static byte[] BakePlan() => throw new NotImplementedException();

        /// <summary>minimap.gd:320-326 xform(): world (x, z) to the control's pixels, as Godot's Transform2D columns
        /// [x.x, x.y, y.x, y.y, origin.x, origin.y] (float32).</summary>
        public static float[] Xform(int view, Vector2 center, double yaw, Vector2 size) => throw new NotImplementedException();

        /// <summary>minimap.gd:330-331</summary>
        public static Vector2 ToMap(int view, Vector2 center, double yaw, Vector2 size, Vector2 p) => throw new NotImplementedException();

        /// <summary>minimap.gd:334-337</summary>
        public static bool OnDisc(int view, Vector2 center, double yaw, Vector2 size, Vector2 p) => throw new NotImplementedException();

        /// <summary>minimap.gd:340-351, the server branch: every coworker's (x, z) in crowd order.</summary>
        public static List<Vector2> ZedPositions(GdDict<int, DlZed> z) => throw new NotImplementedException();
    }
}
