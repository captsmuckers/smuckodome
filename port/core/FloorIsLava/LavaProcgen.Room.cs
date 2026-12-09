// games/floor_is_lava/procgen.gd part 5: the room's own furniture placed (_room_group, _try_place, _fill_walls, _tease;
// procgen.gd:1266-1416).
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaProcgen
    {
        /// <summary>procgen.gd:1266 _room_group: one of the room's furniture groups (rooms.gd PLAN entry g) where it fits.</summary>
        public LavaItem? RoomGroup(Seeded rng, int k, int theme, RoomGroup g, List<Rect2> used, List<Rect2> reserved, List<List<double>> holes,
            List<Rect2> routeRects, List<Rect2> sets)
        {
            var rm = Rm!;
            var col = Pal[theme];
            string kind = g.Kind;
            if (kind == "tease")
                return Tease(rng, g.Name, col, used, reserved, holes, routeRects, sets);
            var snapU = rm.Uses.Duplicate();
            var snapI = rm.Idn.Duplicate();
            var lay = rm.Layout(g, col[rng.I(0, col.Length - 1)]);
            if (lay == null)
                return null;
            bool walled = kind != "set" || (lay.Wall ?? false);
            int n = kind == "set" ? 36 : 20;
            for (int t = 0; t < n; t++)
            {
                var f = Dirs[rng.I(0, 3)];
                Vector2 c;
                if (walled)
                {
                    // z = 0 of the layout on the wall whose inward normal is f
                    double halfU = Absf(f.X) > 0.5 ? LavaCtx.HZ : LavaCtx.HX;
                    double len = lay.Len ?? 2.0;
                    double span = halfU - len * 0.5 - 0.1;
                    if (span < 0.0)
                        continue;
                    c = WallC(f, Sn(rng.F((float)-span, (float)span), 0.05));
                }
                else
                {
                    double cx = rng.OnGrid(-LavaCtx.HX + 2.5, LavaCtx.HX - 2.5, 0.05);
                    double cz = rng.OnGrid(-LavaCtx.HZ + 2.2, LavaCtx.HZ - 2.2, 0.05);
                    c = V2(cx, cz);
                }
                var res = TryPlace(lay, kind, f, c, used, reserved, routeRects);
                if (res != null)
                    return res;
            }
            rm.Uses = snapU;
            rm.Idn = snapI;
            return null;
        }

        /// <summary>procgen.gd:1304 _try_place: a laid-out group turned to f at c, if it fits (a run keeps the units that
        /// fit from its start). null if not.</summary>
        LavaItem? TryPlace(RoomLayout lay, string kind, Vector2 f, Vector2 c, List<Rect2> used, List<Rect2> reserved, List<Rect2> routeRects)
        {
            var pl = LavaRooms.Place(lay, c, f);
            int cut = 999;   // a run: the first unit that doesn't fit (the ones before it stay)
            foreach (var pc in pl.Pieces)
            {
                var r = pc.Rect;
                double top = pc.Top;
                bool solid = top > 0.0;
                bool fits = Encloses(RoomIn, r) && FreeUnder(r, used, reserved, solid ? 0.4 : 0.05, solid ? top : 0.0);
                if (fits && solid && !Away(r, NotOver(routeRects, top), top < Elev ? 0.4 : 0.8))
                    fits = false;
                if (!fits)
                {
                    if (!lay.Units.HasValue)
                        return null;
                    cut = System.Math.Min(cut, pc.G ?? 0);
                }
            }
            if (cut == 0)
                return null;
            if (cut < 999)
            {
                var keep = new List<Rec>();
                foreach (var r in pl.Recs)
                    if ((r.G ?? 0) < cut)
                        keep.Add(r);
                var kp = new List<Piece>();
                foreach (var pc in pl.Pieces)
                    if ((pc.G ?? 0) < cut)
                        kp.Add(pc);
                pl = new RoomLayout { Recs = keep, Pieces = kp };
            }
            var rects = new List<Rect2>();
            foreach (var pc in pl.Pieces)
                rects.Add(pc.Rect);
            // the whole group as one rect first (sets: tease placement looks for it)
            var all = rects[0];
            foreach (var r in rects)
                all = all.Merge(r);
            rects.Insert(0, all);
            var decs = new List<LavaDecoy>();   // (a tall piece is a dead end too: you climb it and it goes nowhere)
            foreach (var pc in pl.Pieces)
            {
                if (pc.Top >= TallDead && !(pc.Prop ?? false))
                {
                    var cr = pc.Rect;
                    decs.Add(new LavaDecoy { What = "tall furniture", P = new Vector3(cr.GetCenter().X, (float)pc.Top, cr.GetCenter().Y), Soft = true });
                }
            }
            return new LavaItem { Kind = kind, Recs = pl.Recs, Rects = rects, Decoys = decs };
        }

        /// <summary>procgen.gd:1348 _fill_walls: the walls' free stretches lined with the room's low furniture.</summary>
        public List<LavaItem> FillWalls(Seeded rng, int theme, List<Rect2> used, List<Rect2> reserved, List<Rect2> routeRects)
        {
            var rm = Rm!;
            var output = new List<LavaItem>();
            var col = Pal[theme];
            var fills = LavaCatalogue.Fill[theme];
            foreach (int wi in rng.Shuffled(new[] { 0, 1, 2, 3 }))
            {
                var f = Dirs[wi];
                double half = Absf(f.X) > 0.5 ? LavaCtx.HZ : LavaCtx.HX;
                double u = -half + 0.1;
                int tries = 0;
                while (u < half - 0.8 && tries < 40 && output.Count < FillMax)
                {
                    tries += 1;
                    var snapU = rm.Uses.Duplicate();
                    var snapI = rm.Idn.Duplicate();
                    var fe = fills[rng.I(0, fills.Length - 1)];
                    var lay = rm.Layout(fe, col[rng.I(0, col.Length - 1)]);
                    if (lay == null)
                    {
                        u += 0.6;
                        continue;
                    }
                    double len = lay.Len!.Value;
                    var res = TryPlace(lay, "fill", f, WallC(f, u + len * 0.5), used, reserved, routeRects);
                    if (res == null)
                    {
                        rm.Uses = snapU;
                        rm.Idn = snapI;
                        u += 0.6;
                        continue;
                    }
                    used.AddRange(res.Rects);
                    output.Add(res);
                    var all = res.Rects[0];
                    u = (double)(Absf(f.X) > 0.5 ? all.End.Y : all.End.X) + rng.F(0.2f, 0.9f);
                }
            }
            return output;
        }

        /// <summary>procgen.gd:1387 _tease: something hung from the ceiling 5.6-7.4 m up that nothing reaches.</summary>
        LavaItem? Tease(Seeded rng, string look, Rgba[] col, List<Rect2> used, List<Rect2> reserved, List<List<double>> holes,
            List<Rect2> routeRects, List<Rect2> sets)
        {
            var rm = Rm!;
            for (int t = 0; t < 14; t++)
            {
                var sel = rm.UpperPick("any", false);
                if (sel == null)
                    return null;
                double cx = rng.OnGrid(-LavaCtx.HX + 2.0, LavaCtx.HX - 2.0, 0.1);
                double cz = rng.OnGrid(-LavaCtx.HZ + 2.0, LavaCtx.HZ - 2.0, 0.1);
                var cc = V2(cx, cz);
                if (t < 6 && sets.Count > 0)
                    cc = sets[rng.I(0, sets.Count - 1)].GetCenter();   // (over a set: the lamp over the table)
                var f = Dirs[rng.I(0, 3)];
                var tsz = LavaRooms.RectOf(Vector2.Zero, f, V2(sel.W, sel.D)).Size;
                var r = new Rect2(cc - tsz * 0.5f, tsz);
                double th = Sn(rng.F(5.6f, 7.4f), 0.1);
                bool near = false;
                foreach (var h in holes)
                    if (Reach.RectGap(r, HoleRect(h)) < 2.0)
                        near = true;
                if (near || !Away(r, routeRects, 2.5))
                    continue;
                bool free = true;
                var rg = r.Grow(0.8f);
                foreach (var u in used)
                {
                    if (rg.Intersects(u) && !InSets(u, sets))
                    {
                        free = false;
                        break;
                    }
                }
                if (!free || !Encloses(RoomIn, r) || !ClearOfWays(r, th))
                    continue;
                var recs = rm.EmitUpper(sel, cc, th, f, col[rng.I(0, col.Length - 1)]);
                SetHigh(r, th);
                return new LavaItem { Kind = "tease", Recs = recs, Rects = new List<Rect2> { r } };
            }
            return null;
        }
    }
}
