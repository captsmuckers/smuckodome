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
        public static byte[] BakePlan()
        {
            int w = Floor.W * Px, h = Floor.H * Px;
            var img = new byte[w * h];
            foreach (var R in Floor.Rooms)
                Fill(img, w, h, R.X0, R.X1, R.Z0, R.Z1, 1);
            foreach (var b in Floor.AllBlocks())
                Fill(img, w, h, b[0], b[1], b[2], b[3], 2);
            double th = 0.17;
            var lines = new List<WallLine>(Floor.Walls);
            lines.AddRange(Floor.Outer);
            foreach (var wl in lines)
            {
                double a = wl.From, b = wl.To;
                var cuts = Floor.GapsFor(wl);
                GdSort.Custom(cuts, (p, q) => p[0] < q[0]);
                double cur = a;
                var pieces = new List<double[]>();
                foreach (var g in cuts)
                {
                    if (g[0] > cur)
                        pieces.Add(new[] { cur, g[0] });
                    cur = Math.Max(cur, g[1]);
                }
                if (cur < b)
                    pieces.Add(new[] { cur, b });
                foreach (var pc in pieces)
                    Wall(img, w, h, wl.Axis, wl.Coord, pc[0] - th, pc[1] + th, th, 3);
            }
            foreach (var win in Floor.Windows)
                Wall(img, w, h, win.Axis, win.Coord, win.Along - 1.0, win.Along + 1.0, th * 0.6, 4);
            return img;
        }

        /// <summary>minimap.gd:149-154 _wall.</summary>
        static void Wall(byte[] img, int w, int h, string axis, double c, double lo, double hi, double th, byte col)
        {
            if (axis == "z")
                Fill(img, w, h, lo, hi, c - th, c + th, col);
            else
                Fill(img, w, h, c - th, c + th, lo, hi, col);
        }

        /// <summary>minimap.gd:157-162 _fill: Rect2i from rounded corners, clipped to the image, end exclusive.</summary>
        static void Fill(byte[] img, int w, int h, double x0, double x1, double z0, double z1, byte col)
        {
            int x0i = (int)GdMath.RoundI((x0 - Floor.X0) * Px), y0i = (int)GdMath.RoundI((z0 - Floor.Z0) * Px);
            int x1i = (int)GdMath.RoundI((x1 - Floor.X0) * Px), y1i = (int)GdMath.RoundI((z1 - Floor.Z0) * Px);
            x0i = Math.Max(x0i, 0);
            y0i = Math.Max(y0i, 0);
            x1i = Math.Min(x1i, w);
            y1i = Math.Min(y1i, h);
            if (x1i <= x0i || y1i <= y0i)
                return;
            for (int y = y0i; y < y1i; y++)
                for (int x = x0i; x < x1i; x++)
                    img[y * w + x] = col;
        }

        /// <summary>minimap.gd:320-326 xform(): world (x, z) to the control's pixels, as Godot's Transform2D columns
        /// [x.x, x.y, y.x, y.y, origin.x, origin.y] (float32).</summary>
        public static float[] Xform(int view, Vector2 center, double yaw, Vector2 size)
        {
            if (view == Big)
            {
                // Transform2D(0.0, (BIG_PX, BIG_PX), 0.0, off): y.x = -sin(0) * BIG_PX = -0.0
                float bp = (float)BigPx;
                var off = new Vector2(12, 12) - new Vector2(Floor.X0, Floor.Z0) * bp;
                return new[] { bp, 0f, -0f * bp, bp, off.X, off.Y };
            }
            float s = (float)((Size * 0.5) / Range);
            float rot = (float)yaw;   // real_t
            float c = (float)Math.Cos(rot), sn = (float)Math.Sin(rot);
            float xx = c * s, xy = sn * s, yx = -sn * s, yy = c * s;
            var o = size * 0.5f;
            // A * Transform2D(0.0, -center): basis unchanged, origin = A.xform(-center)
            float bx = -center.X, by = -center.Y;
            float ox = xx * bx + yx * by + o.X;
            float oy = xy * bx + yy * by + o.Y;
            return new[] { xx, xy, yx, yy, ox, oy };
        }

        /// <summary>minimap.gd:330-331</summary>
        public static Vector2 ToMap(int view, Vector2 center, double yaw, Vector2 size, Vector2 p)
        {
            var t = Xform(view, center, yaw, size);
            return new Vector2(t[0] * p.X + t[2] * p.Y + t[4], t[1] * p.X + t[3] * p.Y + t[5]);
        }

        /// <summary>minimap.gd:334-337</summary>
        public static bool OnDisc(int view, Vector2 center, double yaw, Vector2 size, Vector2 p)
        {
            var q = ToMap(view, center, yaw, size, p);
            if (view == Big)
                return q.X >= 0 && q.Y >= 0 && q.X < size.X && q.Y < size.Y;
            return Vector2.Distance(q, size * 0.5f) <= Size * 0.5;
        }

        /// <summary>minimap.gd:340-351, the server branch: every coworker's (x, z) in crowd order.</summary>
        public static List<Vector2> ZedPositions(GdDict<int, DlZed> z)
        {
            var output = new List<Vector2>();
            foreach (var d in z.Values())
                output.Add(new Vector2((float)d.X, (float)d.Z));
            return output;
        }
    }
}
