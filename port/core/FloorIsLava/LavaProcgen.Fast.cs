// games/floor_is_lava/procgen.gd part 4: the fast way (_fast_try, procgen.gd:1138-1247).
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaProcgen
    {
        /// <summary>procgen.gd:1138 _fast_try: two hard moves. Either a rope column under the hatch (three ropes, a lunge
        /// between each), or a rope with a lunge up to a second rope onto a runway and a long jump to the hatch shelf.</summary>
        LavaItem? FastTry(Seeded rng, int k, int theme, List<Rect2> used, List<Rect2> reserved, List<List<double>> holes)
        {
            var rm = Rm!;
            var D = Reach.Designed();
            var col = Pal[theme];
            var c = Ident();
            Func<double> lunge = () => Sn(rng.F((float)(D.Lunge.Up - 0.15), (float)(D.Lunge.Up + 0.15)), 0.1);
            var wps = new List<Waypoint>();
            var rects = new List<Rect2>();
            var isos = new List<RectTop>();
            var elev = new List<RectTop>();
            var perches = new List<RectTop>();
            Func<Vector2, Vector2> mid = p =>   // a step toward the middle of the room from p
                Absf(p.X) / LavaCtx.HX > Absf(p.Y) / LavaCtx.HZ ? new Vector2(-Math.Sign(p.X), 0.0f) : new Vector2(0.0f, -Math.Sign(p.Y));
            var inf = double.PositiveInfinity;
            if (rng.Chance(0.5))
            {
                double hx = rng.OnGrid(-LavaCtx.HX + 1.6, LavaCtx.HX - 1.6, 0.1);
                double hz = rng.OnGrid(-LavaCtx.HZ + 1.6, LavaCtx.HZ - 1.6, 0.1);
                var hc = V2(hx, hz);
                if (!HatchOk(hc, k, holes))
                    return null;
                double a1 = Sn(rng.F(2.6f, 3.2f), 0.1);
                double b0 = Sn(a1 + lunge(), 0.1);
                double b1 = Sn(b0 + rng.F(1.2f, 1.7f), 0.1);
                double c0 = Sn(b1 + lunge(), 0.1);
                if (c0 > LavaCtx.CLEAR - 0.6)
                    return null;
                var rr = new Rect2(hc - new Vector2(0.15f, 0.15f), new Vector2(0.3f, 0.3f));
                if (!Free(rr.Grow(0.45f), used, reserved, 0.5, NoRects, inf) || !IsoClear(rr, b0 - RopeUp))
                    return null;
                var st = hc + mid(hc) * 1.3f;
                if (!Free(new Rect2(st - new Vector2(0.3f, 0.3f), new Vector2(0.6f, 0.6f)), used, reserved, 0.2))
                    return null;
                c.Rope(hc.X, hc.Y, 0.4, a1);
                c.Rope(hc.X, hc.Y, b0, b1);
                c.Rope(hc.X, hc.Y, c0, LavaCtx.FH + 0.3);
                c.Hatch(hc.X, hc.Y, 1.4, 1.4);
                rects.Add(rr);
                rects.Add(new Rect2(st - new Vector2(1.4f, 1.4f), new Vector2(2.8f, 2.8f)));   // (and where the bots set off: kept clear)
                elev.Add(new RectTop(rr, LavaCtx.FH));
                isos.Add(new RectTop(rr, b0 - 0.3));
                var wa = c.Clmb(hc.X, 0.0, hc.Y, Vector3.Zero, 0.4, a1);
                wa.Lunge = true;
                var wb = c.Clmb(hc.X, a1, hc.Y, Vector3.Zero, b0, b1);
                wb.Lunge = true;
                wps = new List<Waypoint> { c.Go(st.X, 0.0, st.Y), wa, wb, c.Clmb(hc.X, b1, hc.Y, Vector3.Zero, c0, LavaCtx.FH + 0.3, new Vector3(hc.X, (float)LavaCtx.FH, hc.Y)) };
            }
            else
            {
                // a rope, a lunge up to a second rope that leaves you on a runway, a long jump onto a small landing,
                // and the rope down through the hatch beside it
                var d = Dirs[rng.I(0, 3)];
                double hR = Sn(rng.F(4.4f, (float)(JumpTop - 0.1)), 0.1);
                double hL = Sn(Math.Min(hR + rng.F(0.0f, (float)D.Long.Rise), JumpTop), 0.1);
                var selR = rm.UpperPick("run", false);
                var selL = rm.UpperPick(k >= 2 ? "land" : "any", false);
                if (selR == null || selL == null)
                    return null;
                var fR = new Vector2(Math.Abs(d.Y), Math.Abs(d.X));   // (its long side along d)
                double ln = selR.W;
                var fL = Dirs[rng.I(0, 3)];
                var lsz = LavaRooms.RectOf(Vector2.Zero, fL, V2(selL.W, selL.D)).Size;
                double ls = Absf(d.X) * lsz.X + Absf(d.Y) * lsz.Y;   // (the landing's length along d)
                double gap = Sn(rng.F((float)(D.Long.Gap - 0.2), (float)(D.Long.Gap + 0.2)), 0.1);
                // the runway's middle, then the rope behind its back end, the landing past its front end, the hatch past that
                double ax = rng.OnGrid(-LavaCtx.HX + 1.0, LavaCtx.HX - 1.0, 0.1);
                double az = rng.OnGrid(-LavaCtx.HZ + 1.0, LavaCtx.HZ - 1.0, 0.1);
                var ac = V2(ax, az);
                var asz = LavaRooms.RectOf(Vector2.Zero, fR, V2(selR.W, selR.D)).Size;
                var ra = new Rect2(ac - asz * 0.5f, asz);
                var bc = ac + d * (float)(ln * 0.5 + gap + ls * 0.5);
                var rb = new Rect2(bc - lsz * 0.5f, lsz);
                var hc = bc + d * (float)(ls * 0.5 + 1.15);
                var rp = ac - d * (float)(ln * 0.5 + 0.5);
                var rr = new Rect2(rp - new Vector2(0.15f, 0.15f), new Vector2(0.3f, 0.3f));
                var rh = new Rect2(hc - new Vector2(0.15f, 0.15f), new Vector2(0.3f, 0.3f));
                if (!HatchOk(hc, k, holes))
                    return null;
                double b0 = Sn(rng.F(3.5f, (float)(hR - 0.8)), 0.1);
                double a1 = Sn(b0 - lunge(), 0.1);
                if (a1 < 2.0)
                    return null;
                if (!Free(ra, used, reserved, 0.5, NoRects, hR) || !Free(rb, used, reserved, 0.5, new List<Rect2> { ra }, hL)
                    || !Free(rr.Grow(0.3f), used, reserved, 0.4, new List<Rect2> { rb }, inf))
                    return null;
                if (!Free(new Rect2(hc - new Vector2(0.6f, 0.6f), new Vector2(1.2f, 1.2f)), used, reserved, 0.3, new List<Rect2> { ra }, inf))
                    return null;
                var st = rp - d * 1.3f;
                if (!Free(new Rect2(st - new Vector2(0.3f, 0.3f), new Vector2(0.6f, 0.6f)), used, reserved, 0.2))
                    return null;
                if (!IsoClear(rr, b0 - RopeUp) || !IsoClear(ra, hR - IsoUp) || !IsoClear(rb, hL - IsoUp) || !IsoClear(rh, hL + 0.4 - RopeUp))
                    return null;
                if (!BandClear(ra, hR, NoTops) || !BandClear(rb, hL, new List<RectTop> { new RectTop(ra, hR) }))
                    return null;
                double y0 = Sn(hL + 0.4, 0.1);
                c.Rope(rp.X, rp.Y, 0.4, a1);
                c.Rope(rp.X, rp.Y, b0, hR + 0.3);
                c.Rope(hc.X, hc.Y, y0, LavaCtx.FH + 0.3);
                int n0 = c.Recs.Count;
                Upper(c, rng, ac, hR, col, new UpOpt(selR, fR));
                c.Recs[n0].Way = true;
                n0 = c.Recs.Count;
                Upper(c, rng, bc, hL, col, new UpOpt(selL, fL));
                c.Recs[n0].Way = true;
                c.Hatch(hc.X, hc.Y, 1.4, 1.4);
                rects.AddRange(new[] { ra, rb, rr, rh, new Rect2(st - new Vector2(1.4f, 1.4f), new Vector2(2.8f, 2.8f)), ra.Merge(rb).Grow(0.2f), rr.Merge(ra).Grow(0.2f) });
                perches.AddRange(new[] { new RectTop(ra, hR), new RectTop(rb, hL) });
                elev.AddRange(new[] { new RectTop(ra, hR), new RectTop(rb, hL), new RectTop(rr, hR + 0.3), new RectTop(rh, LavaCtx.FH) });
                isos.AddRange(new[] { new RectTop(rr, b0 - 0.3), new RectTop(ra, hR), new RectTop(rb, hL), new RectTop(rh, y0 - 0.3) });
                var wa = c.Clmb(rp.X, 0.0, rp.Y, Vector3.Zero, 0.4, a1);
                wa.Lunge = true;
                var wb = c.Clmb(rp.X, a1, rp.Y, Vector3.Zero, b0, hR + 0.3);
                wps = new List<Waypoint>
                {
                    c.Go(st.X, 0.0, st.Y), wa, wb, c.Go(ac.X - d.X * (ln * 0.5 - 0.6), hR, ac.Y - d.Y * (ln * 0.5 - 0.6)),
                    Hs(LongWp(c, ra, hR, rb, hL, d), rb),
                    c.Clmb(hc.X, hL, hc.Y, Vector3.Zero, y0, LavaCtx.FH + 0.3, new Vector3(hc.X, (float)LavaCtx.FH, hc.Y)),
                };
            }
            wps[0].Way = "fast";
            c.Route(wps);
            return new LavaItem
            {
                Kind = "fast", Recs = c.Recs, Rects = rects, Routes = c.Routes, Decoys = new List<LavaDecoy>(), Hole = c.Holes[0],
                Perches = perches, Iso = isos, Elev = elev, IsWay = true,
            };
        }
    }
}
