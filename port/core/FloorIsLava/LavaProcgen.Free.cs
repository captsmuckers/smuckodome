// games/floor_is_lava/procgen.gd part 2: where things may go (procgen.gd:503-622, 944-962, 1250-1254, 1299-1302, 1419-1424).
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaProcgen
    {
        static readonly List<Rect2> NoRects = new List<Rect2>();
        static readonly List<RectTop> NoTops = new List<RectTop>();

        /// <summary>procgen.gd:506 _free_under.</summary>
        bool FreeUnder(Rect2 r, List<Rect2> used, List<Rect2> reserved, double margin, double top) =>
            Free(r, NotOver(used, top), reserved, margin, NoRects, top);

        /// <summary>procgen.gd:511 _not_over: rects less the things hung HEAD_ROOM over a piece `top` high.</summary>
        List<Rect2> NotOver(List<Rect2> rects, double top)
        {
            var keep = new List<Rect2>();
            foreach (var u in rects)
            {
                int i = HighIndex(u);
                if (!(i >= 0 && High[i].Top - 0.25 >= top + HeadRoom))
                    keep.Add(u);
            }
            return keep;
        }

        /// <summary>procgen.gd:519 _free: r is free: inside the room, off the reserved areas, `margin` clear of everything
        /// in used (and of `more`); top: the iso and band rules (INF = unknown, treated as tall).</summary>
        public bool Free(Rect2 r, List<Rect2> used, List<Rect2> reserved, double margin, List<Rect2>? more = null, double top = double.PositiveInfinity)
        {
            if (!Encloses(RoomIn, r))
                return false;
            if (top < 3.0)
            {
                // flush on a wall or well off it: no slot to get stuck in between
                var end = r.End;
                double[] gs = { r.Position.X + LavaCtx.HX, LavaCtx.HX - end.X, r.Position.Y + LavaCtx.HZ, LavaCtx.HZ - end.Y };
                foreach (var g in gs)
                    if (g > 0.1 && g < 0.6)
                        return false;
            }
            foreach (var u in reserved)
                if (r.Intersects(u))
                    return false;
            var rg = r.Grow((float)margin);
            foreach (var u in used)
                if (rg.Intersects(u))
                    return false;
            if (more != null)
                foreach (var u in more)
                    if (rg.Intersects(u))
                        return false;
            return ClearOfWays(r, top);
        }

        /// <summary>procgen.gd:540 _clear_of_ways: the iso and band rules alone.</summary>
        bool ClearOfWays(Rect2 r, double top)
        {
            foreach (var e in IsoList)
                if (top > e.Top - IsoUp && Reach.RectGap(r, e.R) < Iso)
                    return false;
            if (top >= Elev && top < double.PositiveInfinity)
            {
                var band = Reach.Designed().Band;
                foreach (var w in Wayp)
                {
                    if (Absf(top - w.Top) <= BandDy)
                    {
                        double g = Reach.RectGap(r, w.R);
                        if (g > band[0] && g < band[1])
                            return false;
                    }
                }
            }
            return true;
        }

        /// <summary>procgen.gd:554 _away.</summary>
        static bool Away(Rect2 r, List<Rect2> rects, double d)
        {
            foreach (var u in rects)
                if (Reach.RectGap(r, u) < d)
                    return false;
            return true;
        }

        /// <summary>procgen.gd:562 _hatch_ok: a hatch at c (1.4 x 1.4) is fine.</summary>
        public static bool HatchOk(Vector2 c, int k, List<List<double>> holes)
        {
            var hr = new Rect2(c - new Vector2(0.7f, 0.7f), new Vector2(1.4f, 1.4f));
            if (!Encloses(new Rect2((float)-LavaCtx.HX, (float)-LavaCtx.HZ, (float)(LavaCtx.HX * 2.0), (float)(LavaCtx.HZ * 2.0)).Grow(-0.3f), hr))
                return false;
            foreach (var h in holes)
            {
                var hc = HoleRect(h).GetCenter();
                float dx = c.X - hc.X;
                float dy = c.Y - hc.Y;
                if (MathF.Sqrt(dx * dx + dy * dy) < Spread)
                    return false;
            }
            foreach (var lp in Lamps)
                if (Reach.RectGap(hr, new Rect2(lp - new Vector2(0.35f, 0.35f), new Vector2(0.7f, 0.7f))) < 0.3)
                    return false;
            if (k == NF - 1)
                foreach (var rk in RoofKeep)
                    if (hr.Intersects(rk.Grow(1.0f)))
                        return false;
            return true;
        }

        /// <summary>procgen.gd:601 _iso_clear: nothing whose top is over `low` within ISO of r.</summary>
        bool IsoClear(Rect2 r, double low, List<RectTop>? mine = null)
        {
            foreach (var e in ElevList)
                if (e.Top > low && Reach.RectGap(r, e.R) < Iso)
                    return false;
            if (mine != null)
                foreach (var e in mine)
                    if (e.Top > low && Reach.RectGap(r, e.R) < Iso)
                        return false;
            return true;
        }

        /// <summary>procgen.gd:612 _band_clear: the band rule for a new perch of a way up.</summary>
        bool BandClear(Rect2 r, double top, List<RectTop> mine)
        {
            if (top < Elev)
                return true;
            var band = Reach.Designed().Band;
            var all = new List<RectTop>(ElevList);
            all.AddRange(mine);
            foreach (var e in all)
            {
                if (e.Top >= Elev && Absf(top - e.Top) <= BandDy)
                {
                    double g = Reach.RectGap(r, e.R);
                    if (g > band[0] && g < band[1])
                        return false;
                }
            }
            return true;
        }

        /// <summary>procgen.gd:944 _wall_of: the inward normal of the wall r stands flush against, else ZERO.</summary>
        public static Vector2 WallOf(Rect2 r)
        {
            double g = LavaRooms.WallGap + 0.03;
            if (r.Position.Y < -LavaCtx.HZ + g)
                return new Vector2(0, 1);
            if (r.End.Y > LavaCtx.HZ - g)
                return new Vector2(0, -1);
            if (r.Position.X < -LavaCtx.HX + g)
                return new Vector2(1, 0);
            if (r.End.X > LavaCtx.HX - g)
                return new Vector2(-1, 0);
            return Vector2.Zero;
        }

        /// <summary>procgen.gd:958 _flush.</summary>
        public static double Flush(Vector2 wn, double depth)
        {
            double half = Absf(wn.X) > 0.5 ? LavaCtx.HX : LavaCtx.HZ;
            return -half + LavaRooms.WallGap + depth * 0.5;   // (in the wall's own direction: times wn's sign below)
        }

        /// <summary>procgen.gd:1250 _chain_away.</summary>
        static bool ChainAway(bool real, Rect2 r, double top, List<Rect2> routeRects)
        {
            if (real || top < 2.5)
                return true;
            return Away(r, routeRects, FalseAway);
        }

        /// <summary>procgen.gd:1299 _wall_c: the point on the wall whose inward normal is f, u along it.</summary>
        public static Vector2 WallC(Vector2 f, double u) =>
            Absf(f.X) > 0.5 ? V2(-LavaCtx.HX * f.X, u) : V2(u, -LavaCtx.HZ * f.Y);

        /// <summary>procgen.gd:1419 _in_sets.</summary>
        static bool InSets(Rect2 r, List<Rect2> sets)
        {
            foreach (var s in sets)
                if (Encloses(s.Grow(0.05f), r))
                    return true;
            return false;
        }
    }
}
