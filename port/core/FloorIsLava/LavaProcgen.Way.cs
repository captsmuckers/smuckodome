// games/floor_is_lava/procgen.gd part 3: the ways up and the false chains (_way, _way_try, _first_perch, _fur_opts,
// _upper_opts, _hs, _long_wp, _upper; procgen.gd:585-1123, 1256-1259).
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>A thing hung up or on a wall for a perch: {"sel", "f"}.</summary>
    public sealed record UpOpt(UpperSel Sel, Vector2 F);

    public sealed partial class LavaProcgen
    {
        /// <summary>A perch of a way being laid out (procgen.gd _way_try "pr"): {"r", "top", "how", "d", "gap", "run_d",
        /// "iso", "wall", "it", "n", "pair", "f", "up"}.</summary>
        sealed class PerchE
        {
            public Rect2 R;
            public double Top;
            public string? How;
            public Vector2? D;
            public double Gap;
            public Vector2? RunD;
            public bool Iso;
            public Vector2 Wall;
            public CatItem? It;
            public int N;
            public bool Pair;
            public Vector2 F;
            public UpOpt? Up;
        }

        /// <summary>A place for the next perch (_fur_opts / _upper_opts): {"r", "f", "n", "pair", "wall", "run_d", "up"}.</summary>
        sealed class Opt
        {
            public Rect2 R;
            public Vector2 F;
            public int N;
            public bool Pair;
            public Vector2 Wall;
            public Vector2? RunD;
            public UpOpt? Up;
        }

        sealed class RopeE
        {
            public Vector2 P;
            public double Y0, Y1;
            public int At;
        }

        /// <summary>procgen.gd:585 _way: a way up (kind: "safe", "long1", "long2", "fast") ending in a new hatch, or a "false"
        /// chain. null when it found no room.</summary>
        public LavaItem? Way(Seeded rng, int k, int theme, string kind, List<Rect2> used, List<Rect2> reserved, List<List<double>> holes, List<Rect2> routeRects)
        {
            int n = kind == "safe" || kind == "long1" || kind == "long2" ? 40 : 80;
            for (int t = 0; t < n; t++)
            {
                var r = kind == "fast" ? FastTry(rng, k, theme, used, reserved, holes) : WayTry(rng, k, theme, kind, used, reserved, holes, routeRects);
                if (r != null)
                {
                    if (kind != "false")
                    {
                        Wayp.AddRange(r.Perches);
                        IsoList.AddRange(r.Iso);
                    }
                    ElevList.AddRange(r.Elev);
                    if (kind == "false")   // (not under the ways up: a body climbing beside one hits it)
                        foreach (var pp in r.Perches)
                            if (pp.Top >= HungMin)
                                SetHigh(pp.R, pp.Top);
                    return r;
                }
            }
            return null;
        }

        /// <summary>procgen.gd:624 _way_try.</summary>
        LavaItem? WayTry(Seeded rng, int k, int theme, string kind, List<Rect2> used, List<Rect2> reserved, List<List<double>> holes, List<Rect2> routeRects)
        {
            var rm = Rm!;
            bool real = kind != "false";
            var D = Reach.Designed();
            double fm = rm.FMax();
            string exit = "none";
            double goal;
            if (real)
            {
                exit = rng.Chance(0.6) ? "rim" : "rope";
                goal = exit == "rim" ? LavaCtx.TOPP : Sn(rng.F(4.6f, 5.4f), 0.1);
            }
            else
            {
                goal = Sn(rng.F(3.6f, 5.8f), 0.1);
            }
            int nlong = kind == "long1" ? 1 : (kind == "long2" ? 2 : 0);
            if (!real && k >= 2 && rng.Chance(0.5))
                nlong = 1;   // (a false chain looks like the real ones: a long jump to nowhere)
            var tail = new List<(string Kind, double Top, PerchPick? It)>();
            double target = goal;
            if (nlong > 0)
            {
                double hl = Sn(exit == "rim" ? rng.F((float)(LavaCtx.TOPP - 1.75), (float)JumpTop)
                    : rng.F((float)(Math.Min(goal, JumpTop) - 0.6), (float)Math.Min(goal, JumpTop)), 0.1);
                if (exit == "rim")
                    tail.Add(("mantle", goal, null));
                target = hl;
                for (int i = 0; i < nlong; i++)
                {
                    tail.Insert(0, ("long", target, null));
                    target = Sn(target - rng.F(0.0f, (float)D.Long.Rise), 0.1);
                }
                if (target < IsoUp + 0.6)
                    return null;   // (what's past a long jump must be out of reach from the floor)
            }
            // the climb, as links: [kind, top, furniture]
            double pmax = real ? LavaRooms.PerchMax : FalsePerchMax;
            var it0 = rm.PerchPickAt(0.75, 1.25, pmax);
            if (it0 == null)
                return null;
            double h0 = it0.H;
            double h = h0;
            var links = new List<(string Kind, double Top, PerchPick? It)>();
            double lastMax = 1.5;
            bool veh = IsVeh(it0.It.Id);
            while (target - h > lastMax && links.Count < 10)
            {
                double x = rng.F(0.0f, 1.0f);
                string lk = "jump";
                double[] win = real ? new[] { 0.6, 0.9 } : new[] { 0.2, 0.9 };
                double rise = Sn(rng.F((float)win[0], (float)win[1]), 0.1);
                if (x < RopeP[k] && h >= 2.0 && target - h >= 2.6)
                {
                    lk = "rope";
                    rise = Sn(rng.F(2.0f, 2.4f), 0.1);
                }
                else if (!real && x < RopeP[k] + DropP[k] && h >= 3.0 && links.Count >= 2 && links[links.Count - 1].Kind != "drop")
                {
                    lk = "drop";
                    win = new[] { -0.9, -0.4 };
                    rise = -Sn(rng.F(0.4f, 0.9f), 0.1);
                }
                else if (rng.Chance(MantleP[k]) || h > JumpTop)
                {
                    lk = "mantle";   // (over JUMP_TOP a jump hits the ceiling: pull-ups only)
                    win = new[] { 1.1, 1.5 };
                    rise = Sn(rng.F(1.1f, 1.5f), 0.1);
                }
                double top = Sn(h + rise, 0.1);
                PerchPick? itm = null;
                bool upObj = top > HungMin + 0.4 && rng.Chance(real ? UpP : 0.8);
                if (lk != "rope" && top <= fm + 0.001 && !upObj)
                {
                    itm = rm.PerchPickAt(h + win[0], Math.Min(h + win[1], fm), pmax);
                    if (itm == null && lk == "mantle")
                        itm = rm.PerchPickAt(h + 0.8, Math.Min(h + 1.7, fm), pmax);   // (a shorter or a longer pull-up onto furniture)
                    if (itm != null && veh && IsVeh(itm.It.Id))
                        itm = null;
                    if (itm == null)
                    {
                        if (top < HungMin && h + win[1] < HungMin)
                            return null;
                    }
                    else
                    {
                        top = itm.H;
                        veh = veh || IsVeh(itm.It.Id);
                    }
                }
                if (itm == null && lk != "rope" && top <= HungMin)
                {
                    double t2 = Sn(Math.Max(top, HungMin + 0.05), 0.1);
                    if (t2 - h > 1.75 + 0.001 || lk == "drop")   // (a pull-up of up to 1.75 m: under Reach.safe() step 1.82)
                        return null;
                    if (lk == "jump" && t2 - h > 0.9 + 0.001)
                        lk = "mantle";
                    top = t2;
                }
                h = top;
                links.Add((lk, h, itm));
            }
            if (target - h > lastMax)
                return null;
            bool plain = true;   // (pull-ups only would be a staircase: the validator throws that out)
            foreach (var l in links)
                if (l.Kind != "mantle")
                    plain = false;
            if (plain && real && nlong == 0)
                return null;
            double fin = target - h;
            if (fin > 0.05 || (real && exit == "rim" && nlong == 0))
            {
                if (fin < 1.0 && h > JumpTop)
                    return null;
                links.Add((fin >= 1.0 ? "mantle" : "jump", target, null));
            }
            links.AddRange(tail);
            if (real && links.Count < RampMin[k] - 1)
                return null;   // (too short for this floor)
            int isoFrom = links.Count - tail.Count;
            // lay the perches out
            var col = Pal[theme];
            var pr = new List<PerchE>();
            var ropes = new List<RopeE>();
            var p0 = FirstPerch(rng, it0, h0, used, reserved, real);
            if (p0 == null)
                return null;
            var r0 = p0.R;
            if (!Free(r0, used, reserved, 0.5, NoRects, h0) || !ChainAway(real, r0, h0, routeRects))
                return null;
            if (real && !BandClear(r0, h0, NoTops))
                return null;
            p0.Top = h0;
            pr.Add(p0);
            var dir = Dirs[rng.I(0, 3)];
            if (p0.Wall != Vector2.Zero)
                dir = new Vector2(-p0.Wall.Y, p0.Wall.X) * (rng.Chance(0.5) ? 1.0f : -1.0f);   // (along its wall)
            for (int li = 0; li < links.Count; li++)
            {
                string lk = links[li].Kind;
                double top = links[li].Top;
                var itm = links[li].It;
                var prev = pr[pr.Count - 1];
                var a = prev.R;
                var aw = prev.Wall;
                bool last = li == links.Count - 1;
                string nxt = li + 1 < links.Count ? links[li + 1].Kind : "";
                bool iso = real && li >= isoFrom;
                bool ok = false;
                var cand = new List<Vector2> { dir, new Vector2(dir.Y, -dir.X), new Vector2(-dir.Y, dir.X) };
                if (lk == "long" && prev.RunD != null)
                {
                    cand = new List<Vector2> { prev.RunD.Value };   // straight on off the runway's far end
                }
                else
                {
                    var mid = -a.GetCenter() / new Vector2((float)LavaCtx.HX, (float)LavaCtx.HZ);
                    var sc = new List<(Vector2 Q, double S)>();
                    foreach (var q in cand)
                    {
                        double along = aw != Vector2.Zero && Absf(Dot(q, aw)) < 0.1 ? 1.0 : 0.0;
                        double s = Dot(q, mid) + rng.F(-0.6f, 0.6f) + (q == dir ? 0.25 : 0.0) + (itm != null ? 1.5 * along : 0.9 * along);
                        sc.Add((q, s));
                    }
                    GdSort.Custom(sc, (x1, y1) => x1.S > y1.S);
                    cand = new List<Vector2>();
                    foreach (var e in sc)
                        cand.Add(e.Q);
                }
                var alts = new List<PerchPick?> { itm };
                if (itm != null)
                {
                    bool vb = false;
                    foreach (var q in pr)
                        vb = vb || q.It != null && IsVeh(q.It.Id);
                    foreach (var al in rm.Alts(top, itm.It.Id, vb))
                        alts.Add(al);
                }
                for (int ai = 0; ai < alts.Count * cand.Count; ai++)
                {
                    var alt = alts[ai / cand.Count];
                    var d = cand[ai % cand.Count];
                    double gap = 0.0;
                    switch (lk)
                    {
                        case "mantle":
                            gap = alt == null && prev.It != null ? 0.45 : 0.0;   // (furniture -> a hung shelf: off its edge)
                            break;
                        case "jump":
                        case "drop":
                            gap = Sn(rng.F((float)(D.Short.Gap - 0.2), (float)(D.Short.Gap + 0.2)), 0.1);
                            break;
                        case "long":
                            gap = Sn(rng.F((float)(D.Long.Gap - 0.2), (float)(D.Long.Gap + 0.2)), 0.1);
                            break;
                        case "rope":
                            gap = Sn(rng.F(0.7f, 0.9f), 0.1) + 0.3 + 0.35;
                            break;
                    }
                    double ha = Absf(d.X) * a.Size.X * 0.5 + Absf(d.Y) * a.Size.Y * 0.5;
                    var side = new Vector2(Math.Abs(d.Y), Math.Abs(d.X));
                    var opts = alt != null ? FurOpts(rng, a, aw, d, gap, alt, top) : UpperOpts(rng, k, a, aw, d, gap, lk, nxt, last, real, exit);
                    bool placed = false;
                    foreach (var o in opts)
                    {
                        var b = o.R;
                        var bs = b.Size;
                        var bc = b.GetCenter();
                        double hb = Absf(d.X) * bs.X * 0.5 + Absf(d.Y) * bs.Y * 0.5;
                        var runD = o.RunD;
                        if (runD != null && !RoomIn.HasPoint(bc + d * (float)(hb + D.Long.Gap + 1.2)))
                            continue;   // (no room past this runway for the long jump and its landing)
                        if (nxt == "long" && runD == null)
                        {
                            // a square runway between two long jumps: the next one goes on or turns; one of them must fit
                            bool fits = false;
                            foreach (var d2 in new[] { d, new Vector2(d.Y, -d.X), new Vector2(-d.Y, d.X) })
                                if (RoomIn.HasPoint(bc + d2 * (float)(bs.X * 0.5 + D.Long.Gap + 1.2)))
                                    fits = true;
                            if (!fits)
                                continue;
                        }
                        // clear of everything else, and of this way's perches but the one it comes from
                        var mine = new List<Rect2>();
                        var mineT = new List<RectTop>();
                        for (int q = 0; q < pr.Count - 1; q++)
                            mine.Add(pr[q].R);
                        for (int q = 0; q < pr.Count; q++)
                            mineT.Add(new RectTop(pr[q].R, pr[q].Top));
                        var mineT1 = mineT.GetRange(0, mineT.Count - 1);
                        if (!Free(b, used, reserved, 0.5, mine, top) || !ChainAway(real, b, top, routeRects))
                            continue;
                        if (real && !BandClear(b, top, mineT1))
                            continue;
                        if (iso && !IsoClear(b, top - IsoUp, mineT1))   // (but the perch it comes from by design)
                            continue;
                        var ropeC = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                        if (lk == "rope")
                        {
                            double off = Dot(bc - a.GetCenter(), side);
                            ropeC = a.GetCenter() + d * (float)(ha + gap - 0.35 - 0.15) + side * (float)off * 0.5f;
                            var rr = new Rect2(ropeC - new Vector2(0.15f, 0.15f), new Vector2(0.3f, 0.3f));
                            if (!Free(rr, used, reserved, 0.4, mine, top + 0.3))
                                continue;
                        }
                        if (last && real)
                        {
                            var hc = exit == "rim" ? bc : bc + d * (float)(hb + 1.15);
                            if (!HatchOk(hc, k, holes))
                                continue;
                            if (exit == "rope")
                            {
                                var rr2 = new Rect2(hc - new Vector2(0.6f, 0.6f), new Vector2(1.2f, 1.2f));
                                if (!Free(rr2, used, reserved, 0.3, mine) || rr2.Intersects(b))
                                    continue;
                            }
                        }
                        if (lk == "rope")
                            ropes.Add(new RopeE { P = ropeC, Y0 = Sn(prev.Top + rng.F(0.0f, 0.4f), 0.1), Y1 = top + 0.3, At = li });
                        var en = new PerchE { R = b, Top = top, How = lk, D = d, Gap = gap, RunD = runD, Iso = iso, Wall = o.Wall };
                        if (alt != null)
                        {
                            en.It = alt.It;
                            en.N = o.N;
                            en.Pair = o.Pair;
                            en.F = o.F;
                        }
                        else if (o.Up != null)
                        {
                            en.Up = o.Up;
                        }
                        pr.Add(en);
                        dir = d;
                        placed = true;
                        break;
                    }
                    if (placed)
                    {
                        ok = true;
                        break;
                    }
                }
                if (!ok)
                    return null;
            }
            if (!real)
            {
                // a false chain's top stays well away from the hatches
                var tp = pr[pr.Count - 1].R;
                foreach (var hh2 in holes)
                    if (Reach.RectGap(tp, HoleRect(hh2)) < 2.5)
                        return null;
            }
            // build it
            var c = Ident();
            var wps = new List<Waypoint>();
            var rects = new List<Rect2>();
            var perches = new List<RectTop>();
            var isos = new List<RectTop>();
            var elev = new List<RectTop>();
            for (int i = 0; i < pr.Count; i++)
            {
                var p = pr[i];
                var r = p.R;
                double top = p.Top;
                var cc = r.GetCenter();
                int n0 = c.Recs.Count;
                if (p.It != null)
                    c.Recs.Add(rm.Emit(p.It, top, p.N, p.Pair, cc, p.F, col[rng.I(0, col.Length - 1)]));
                else
                    Upper(c, rng, cc, top, col, p.Up!);
                if (real)
                    c.Recs[n0].Way = true;   // (the perch's own box, not its bands)
                rects.Add(r);
                string how0 = p.How ?? "";
                if (i > 0 && (how0 == "jump" || how0 == "long" || how0 == "drop" || how0 == "rope"))
                    rects.Add(pr[i - 1].R.Merge(r).Grow(0.2f));   // the air between the two perches stays clear too
                perches.Add(new RectTop(r, top));
                elev.Add(new RectTop(r, top));
                if (p.Iso)
                    isos.Add(new RectTop(r, top));
                string how = p.How ?? "mantle";
                if (how == "rope")
                {
                    RopeE rp = null!;
                    foreach (var q in ropes)
                        if (q.At == i - 1)
                            rp = q;
                    c.Rope(rp.P.X, rp.P.Y, rp.Y0, rp.Y1);
                    var rrect = new Rect2(rp.P - new Vector2(0.15f, 0.15f), new Vector2(0.3f, 0.3f));
                    rects.Add(rrect);
                    elev.Add(new RectTop(rrect, rp.Y1));
                    wps.Add(c.Clmb(rp.P.X, pr[i - 1].Top, rp.P.Y, Vector3.Zero, rp.Y0, rp.Y1));
                    wps.Add(Hs(c.Go(cc.X, top, cc.Y), r));
                }
                else if (i == 0 || how == "mantle")
                {
                    wps.Add(Hs(c.Go(cc.X, top, cc.Y), r));
                }
                else if (how == "long")
                {
                    var pa = pr[i - 1];
                    wps.Add(Hs(LongWp(c, pa.R, pa.Top, p.R, p.Top, p.D!.Value), r));
                }
                else
                {
                    var w = Hs(c.Jp(cc.X, top, cc.Y), r);
                    var dd = p.D!.Value;
                    w.Jd = Sn(Absf(dd.X) * r.Size.X * 0.5 + Absf(dd.Y) * r.Size.Y * 0.5 + p.Gap + 0.2, 0.01);
                    wps.Add(w);
                }
            }
            var hole = new List<double>();
            if (real)
            {
                var lp = pr[pr.Count - 1];
                var lr = lp.R;
                var d = lp.D ?? new Vector2(1, 0);
                var hc = lr.GetCenter();
                if (exit == "rope")
                {
                    double hb = Absf(d.X) * lr.Size.X * 0.5 + Absf(d.Y) * lr.Size.Y * 0.5;
                    hc = lr.GetCenter() + d * (float)(hb + 1.15);
                }
                c.Hatch(hc.X, hc.Y, 1.4, 1.4);
                hole = c.Holes[0];
                // where you come out on the floor above: 1.7 m off the hatch, toward the middle of the room
                var upc = hc + (Absf(hc.X) / LavaCtx.HX > Absf(hc.Y) / LavaCtx.HZ ? new Vector2(-Math.Sign(hc.X), 0.0f) : new Vector2(0.0f, -Math.Sign(hc.Y))) * 1.7f;
                if (exit == "rim")
                {
                    wps.Add(c.Up(upc.X, upc.Y));
                }
                else
                {
                    double y0 = Sn(lp.Top + 0.4, 0.1);
                    c.Rope(hc.X, hc.Y, y0, LavaCtx.FH + 0.3);
                    var hr = new Rect2(hc - new Vector2(0.15f, 0.15f), new Vector2(0.3f, 0.3f));
                    rects.Add(hr);
                    elev.Add(new RectTop(hr, LavaCtx.FH));
                    if (nlong > 0)
                        isos.Add(new RectTop(hr, y0 - 0.3));   // (the hatch rope: nothing tall next to it either)
                    wps.Add(c.Clmb(hc.X, lp.Top, hc.Y, Vector3.Zero, y0, LavaCtx.FH + 0.3, new Vector3(hc.X, (float)LavaCtx.FH, hc.Y)));
                }
                wps[0].Way = kind;
                c.Route(wps);
            }
            else
            {
                var tp2 = pr[pr.Count - 1].R;
                c.Decoys.Add(new LavaDecoy { What = "false chain", P = new Vector3(tp2.GetCenter().X, (float)pr[pr.Count - 1].Top, tp2.GetCenter().Y), Soft = true });
            }
            return new LavaItem
            {
                Kind = real ? kind : "false", Recs = c.Recs, Rects = rects, Routes = c.Routes, Decoys = c.Decoys, Hole = hole,
                Perches = perches, Iso = isos, Elev = elev, IsWay = true,
            };
        }

        /// <summary>procgen.gd:965 _first_perch: the first perch of a way (null = {}).</summary>
        PerchE? FirstPerch(Seeded rng, PerchPick it0, double h0, List<Rect2> used, List<Rect2> reserved, bool real)
        {
            var rm = Rm!;
            var it = it0.It;
            int n = rm.PerchN(it, h0);
            PerchE? output = null;
            for (int t = 0; t < 8; t++)
            {
                bool walled = it.Wall == 2 || it.Wall == 1 && rng.Chance(real ? 0.6 : 0.45);
                if (walled)
                {
                    var wn = Dirs[rng.I(0, 3)];
                    var fp = LavaRooms.Foot(it, h0, n, false);
                    var s = Absf(wn.X) > 0.5 ? new Vector2(fp.Y, fp.X) : fp;
                    double fl = Flush(wn, fp.Y);
                    double half = Absf(wn.X) > 0.5 ? LavaCtx.HZ : LavaCtx.HX;
                    double hs = (double)(Absf(wn.X) > 0.5 ? s.Y : s.X) * 0.5;
                    double u = Sn(rng.F((float)(-half + hs + LavaRooms.WallGap), (float)(half - hs - LavaRooms.WallGap)), 0.05);
                    // (into the corner rather than a slot beside it)
                    if (u - hs < -half + 0.65)
                        u = -half + hs + LavaRooms.WallGap;
                    else if (u + hs > half - 0.65)
                        u = half - hs - LavaRooms.WallGap;
                    var c = Absf(wn.X) > 0.5 ? V2(fl * wn.X, u) : V2(u, fl * wn.Y);
                    output = new PerchE { R = new Rect2(c - s * 0.5f, s), It = it, N = n, Pair = false, F = wn, Wall = wn };
                }
                else if (it.Wall <= 1)
                {
                    bool pair = it.Pair && rng.Chance(0.5);
                    var f = Dirs[rng.I(0, 3)];
                    var fp2 = LavaRooms.Foot(it, h0, n, pair);
                    var s2 = Absf(f.X) > 0.5 ? new Vector2(fp2.Y, fp2.X) : fp2;
                    double cx = rng.OnGrid(-LavaCtx.HX + 1.5, LavaCtx.HX - 1.5, 0.05);
                    double cz = rng.OnGrid(-LavaCtx.HZ + 1.5, LavaCtx.HZ - 1.5, 0.05);
                    var c2 = V2(cx, cz);
                    output = new PerchE { R = new Rect2(c2 - s2 * 0.5f, s2), It = it, N = n, Pair = pair, F = f, Wall = Vector2.Zero };
                }
                else
                {
                    continue;
                }
                if (Free(output.R, used, reserved, 0.5, NoRects, h0))
                    return output;
            }
            return output;
        }

        /// <summary>procgen.gd:1005 _fur_opts: where a piece of furniture can stand off perch a in direction d.</summary>
        List<Opt> FurOpts(Seeded rng, Rect2 a, Vector2 aw, Vector2 d, double gap, PerchPick itm, double top)
        {
            var rm = Rm!;
            var it = itm.It;
            int n = rm.PerchN(it, top);
            var output = new List<Opt>();
            var side = new Vector2(Math.Abs(d.Y), Math.Abs(d.X));
            double ha = Absf(d.X) * a.Size.X * 0.5 + Absf(d.Y) * a.Size.Y * 0.5;
            var ac = a.GetCenter();
            var fp = LavaRooms.Foot(it, top, n, false);
            bool wallOk = it.Wall >= 1;
            bool freeOk = it.Wall <= 1;
            // 1. along a's wall
            if (wallOk && aw != Vector2.Zero && Absf(Dot(aw, d)) < 0.1)
            {
                var s = Absf(aw.X) > 0.5 ? new Vector2(fp.Y, fp.X) : fp;
                double hb = Absf(d.X) * s.X * 0.5 + Absf(d.Y) * s.Y * 0.5;
                var bc = ac + d * (float)(ha + gap + hb);
                double fl = Flush(aw, fp.Y);
                if (Absf(aw.X) > 0.5)
                    bc.X = (float)(fl * aw.X);
                else
                    bc.Y = (float)(fl * aw.Y);
                output.Add(new Opt { R = new Rect2(bc - s * 0.5f, s), F = aw, N = n, Pair = false, Wall = aw });
            }
            // 2. its back on the wall ahead (a jump: the gap may give 0.2 m to meet it)
            if (wallOk && gap > 0.0)
            {
                var f = -d;
                var s2 = Absf(f.X) > 0.5 ? new Vector2(fp.Y, fp.X) : fp;
                double hb2 = Absf(d.X) * s2.X * 0.5 + Absf(d.Y) * s2.Y * 0.5;
                double lim = (Absf(d.X) > 0.5 ? LavaCtx.HX : LavaCtx.HZ) - LavaRooms.WallGap;   // the wall ahead, along d
                double edge = Dot(ac, d) + ha;
                double g2 = lim - edge - hb2 * 2.0;
                if (Absf(g2 - gap) <= 0.2)
                {
                    double la = Absf(d.Y) * a.Size.X * 0.5 + Absf(d.X) * a.Size.Y * 0.5;
                    double lb = Absf(d.Y) * s2.X * 0.5 + Absf(d.X) * s2.Y * 0.5;
                    double om = Math.Min(la, lb) - 0.35;
                    double off = om > 0.0 ? Sn(rng.F((float)-om, (float)om), 0.05) : 0.0;
                    var bc2 = ac + d * (float)(ha + g2 + hb2) + side * (float)off;
                    output.Add(new Opt { R = new Rect2(bc2 - s2 * 0.5f, s2), F = f, N = n, Pair = false, Wall = f });
                }
            }
            // 3. out in the room
            if (freeOk)
            {
                bool pair = it.Pair && rng.Chance(0.5);
                var fp3 = LavaRooms.Foot(it, top, n, pair);
                var f3 = rng.Chance(0.5) ? d : side;
                var s3 = Absf(f3.X) > 0.5 ? new Vector2(fp3.Y, fp3.X) : fp3;
                double hb3 = Absf(d.X) * s3.X * 0.5 + Absf(d.Y) * s3.Y * 0.5;
                double la3 = Absf(d.Y) * a.Size.X * 0.5 + Absf(d.X) * a.Size.Y * 0.5;
                double lb3 = Absf(d.Y) * s3.X * 0.5 + Absf(d.X) * s3.Y * 0.5;
                double om3 = Math.Min(la3, lb3) - 0.35;
                double off3 = om3 > 0.0 ? Sn(rng.F((float)-om3, (float)om3), 0.05) : 0.0;
                var bc3 = ac + d * (float)(ha + gap + hb3) + side * (float)off3;
                var r3 = new Rect2(bc3 - s3 * 0.5f, s3);
                if (WallOf(r3) == Vector2.Zero)
                    output.Add(new Opt { R = r3, F = f3, N = n, Pair = pair, Wall = Vector2.Zero });
            }
            return output;
        }

        /// <summary>procgen.gd:1063 _upper_opts: where a perch over the furniture can go off a in direction d.</summary>
        List<Opt> UpperOpts(Seeded rng, int k, Rect2 a, Vector2 aw, Vector2 d, double gap, string lk, string nxt, bool last, bool real, string exit)
        {
            var rm = Rm!;
            string role = "any";
            Vector2? runD = null;
            if (nxt == "long")
                role = lk == "long" ? "square" : "run";
            else if (lk == "long" && k >= 2)
                role = "land";
            if (last && real && exit == "rim")
                role = "rim";
            var side = new Vector2(Math.Abs(d.Y), Math.Abs(d.X));
            double ha = Absf(d.X) * a.Size.X * 0.5 + Absf(d.Y) * a.Size.Y * 0.5;
            double la = Absf(d.Y) * a.Size.X * 0.5 + Absf(d.X) * a.Size.Y * 0.5;
            var output = new List<Opt>();
            if (aw != Vector2.Zero && Absf(Dot(aw, d)) < 0.1)
            {
                // on a's wall: a wall cabinet or a shelf, its back on the wall, its length along it
                var sel = rm.UpperPick(role, true);
                if (sel != null)
                {
                    var bs = LavaRooms.RectOf(Vector2.Zero, aw, V2(sel.W, sel.D)).Size;
                    double hb = Absf(d.X) * bs.X * 0.5 + Absf(d.Y) * bs.Y * 0.5;
                    var fc = a.GetCenter() + d * (float)(ha + gap + hb);
                    double fl = Flush(aw, sel.D);
                    if (Absf(aw.X) > 0.5)
                        fc.X = (float)(fl * aw.X);
                    else
                        fc.Y = (float)(fl * aw.Y);
                    output.Add(new Opt { R = new Rect2(fc - bs * 0.5f, bs), RunD = role == "run" ? d : (Vector2?)null, Wall = aw, Up = new UpOpt(sel, aw) });
                }
            }
            for (int pick = 0; pick < 2; pick++)
            {
                var sel2 = rm.UpperPick(role, false);
                if (sel2 == null)
                    continue;
                // hung: a runway's long side along d, else either way round
                var f = role == "run" || rng.Chance(0.5) ? side : d;
                var bs2 = LavaRooms.RectOf(Vector2.Zero, f, V2(sel2.W, sel2.D)).Size;
                if (role == "run")
                    runD = d;
                double hb2 = Absf(d.X) * bs2.X * 0.5 + Absf(d.Y) * bs2.Y * 0.5;
                double lb = Absf(d.Y) * bs2.X * 0.5 + Absf(d.X) * bs2.Y * 0.5;
                double offMax = Math.Min(la, lb) - 0.35;
                var offs = new List<double> { offMax > 0.0 ? Sn(rng.F((float)-offMax, (float)offMax), 0.05) : 0.0 };
                if (offMax > 0.0)
                {
                    offs.Add(-offMax);
                    offs.Add(offMax);
                }
                foreach (var off in offs)
                {
                    var bc = a.GetCenter() + d * (float)(ha + gap + hb2) + side * (float)off;
                    bc = V2(Sn(bc.X, 0.05), Sn(bc.Y, 0.05));
                    var r = new Rect2(bc - bs2 * 0.5f, bs2);
                    output.Add(new Opt { R = r, RunD = runD, Wall = Vector2.Zero, Up = new UpOpt(sel2, f) });
                }
            }
            return output;
        }

        /// <summary>procgen.gd:1113 _hs: a bot waypoint onto a perch, with the perch's half size.</summary>
        static Waypoint Hs(Waypoint w, Rect2 r)
        {
            w.Hs = r.Size * 0.5f;
            return w;
        }

        /// <summary>procgen.gd:1120 _long_wp: the bot waypoint of a long jump from runway a onto b.</summary>
        static Waypoint LongWp(LavaCtx c, Rect2 ra, double aTop, Rect2 rb, double bTop, Vector2 d)
        {
            double ha = Absf(d.X) * ra.Size.X * 0.5 + Absf(d.Y) * ra.Size.Y * 0.5;
            var ac = ra.GetCenter();
            var e = ac + d * (float)(ha - 0.05);
            var back = ac - d * (float)Math.Max(ha - 0.45, 0.0);
            var rbc = rb.GetCenter();
            var w = c.Go(rbc.X, bTop, rbc.Y);
            w.A = "long";
            w.E = new Vector3(e.X, (float)aTop, e.Y);
            w.Rb = new Vector3(back.X, (float)aTop, back.Y);
            return w;
        }

        /// <summary>procgen.gd:1258 _upper: a perch that isn't furniture (rooms.gd emit_upper()).</summary>
        void Upper(LavaCtx c, Seeded rng, Vector2 cc, double top, Rgba[] col, UpOpt up) =>
            c.Recs.AddRange(Rm!.EmitUpper(up.Sel, cc, top, up.F, col[rng.I(0, col.Length - 1)]));
    }
}
