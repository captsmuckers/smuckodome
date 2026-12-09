using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.CritterCourt
{
    /// <summary>
    /// games/critter_court/procgen.gd, part B (card L1-20b): generate() and the validator (_q :260-261, walk_of
    /// :265-277, check :281-343, sight_of :347-358, _lane_open :363-403, _lane_push :407-412). Uses
    /// port/core/Procgen/Walk.cs (scripts/procgen/walk.gd, card L1-17).
    /// </summary>
    public static partial class CritterCourtProcgen
    {
        /// <summary>procgen.gd:155-173 generate: a set for (seed, round, court size); s &lt;= 0 = classic, tries 0.</summary>
        public static CcCover Generate(long s, int roundN, int sizeI)
        {
            CcGeom g = Geom(sizeI);
            var why = new GdDict<string, int>();
            if (s <= 0)
                return new CcCover { Items = Classic(g), Tries = 0, Why = why };
            for (int a = 0; a < Tries; a++)
            {
                var r = new Seeded(s, new object[] { "cc_cover", roundN, sizeI, a });
                List<CcItem> half = Half(r, g);
                if (half.Count == 0)
                {
                    why["place"] = why.Get("place", 0) + 1;
                    continue;
                }
                List<CcItem> items = Mirrored(half);
                string bad = Check(items, sizeI, out _);
                if (bad == "")
                    return new CcCover { Items = items, Tries = a + 1, Why = why };
                string key = GdStrings.GetSlice(bad, " ", 0);
                why[key] = why.Get(key, 0) + 1;
            }
            return new CcCover { Items = Classic(g), Tries = 0, Why = why, Fallback = true };
        }

        /// <summary>procgen.gd:281-343 check: "" or why not (exact GDScript text, e.g. "spawn blocked (team 0, 3 players,
        /// at (-4.95, -5.5))"; str(Vector2) = GdFormat.Str). When it returns "", sight is sight_of (:347-358);
        /// otherwise sight = -1.0 (GDScript only writes out["sight"] on success).</summary>
        public static string Check(IReadOnlyList<CcItem> items, int sizeI, out double sight)
        {
            sight = -1.0;
            CcGeom g = Geom(sizeI);
            double hx = g.Hx;
            double hz = g.Hz;
            int n = items.Count;
            if (n % 2 != 0)
                return "symmetry odd count";
            // (compared as footprints: a box turned by yaw or -yaw has the same one, so the classic set counts too)
            var firstHalf = new List<CcItem>(n / 2);
            for (int i = 0; i < n / 2; i++)
                firstHalf.Add(items[i]);
            if (Seeded.LayoutHash(Foot(Mirrored(firstHalf))) != Seeded.LayoutHash(Foot(items)))
                return "symmetry halves differ";
            foreach (CcItem it in items)
            {
                Rect2 rc = RectOf(it);
                if (rc.Position.X < -hx || rc.End.X > hx || rc.Position.Y < EdgeZ || rc.End.Y > EdgeZ + hz * 2.0)
                    return "outside the court";
                if (new Vector2((float)it.X, (float)it.Z).DistanceTo(new Vector2(Pen.X, Pen.Z)) < MudR + 1.5)
                    return "pen cover by the Pen";
            }
            Walk w = WalkOf(items, sizeI);
            // (GDScript also builds a `starts` list here and never reads it: not ported)
            int reachTotal = 0;
            var dists = new List<List<int>> { new List<int>(), new List<int>() };
            for (int t = 0; t < 2; t++)
            {
                var pts = new List<Vector2>();
                for (int nn = 1; nn <= TeamMax[sizeI]; nn++)
                {
                    foreach (Vector2 sp in Spawns(g, t, nn))
                    {
                        foreach (double dx in new[] { -Jitter, 0.0, Jitter })
                        {
                            if (!w.IsFree(Q(sp + new Vector2((float)dx, 0f))))
                                return GdFormat.F("spawn blocked (team %d, %d players, at %s)", t, nn, GdFormat.Str(sp));
                        }
                        pts.Add(Q(sp));
                    }
                }
                foreach (Vector2 p in Golds(g, t))
                {
                    if (!w.IsFree(Q(p)))
                        return GdFormat.F("gold covered at %s", GdFormat.Str(p));
                    pts.Add(Q(p));
                }
                foreach (Vector2 p in Landing(g, t))
                {
                    if (!w.IsFree(Q(p)))
                        return GdFormat.F("landing covered at %s", GdFormat.Str(p));
                    pts.Add(Q(p));
                }
                Vector2 front = new Vector2((float)(Side(t) * 1.0), (float)g.Cz);
                pts.Add(Q(front));
                List<int> un = w.Unreachable(pts);
                if (un.Count > 0)
                    return GdFormat.F("cut off: %d points (team %d)", un.Count, t);
                reachTotal += w.ReachCount(pts[0]);
                // walking distances from the lone spawn (the BFS above, cached) to the net, each spawn of a 4-player team, the
                // golds and the landing
                int[] df = w.Distances(pts[0]);
                var targets = new List<Vector2> { front };
                targets.AddRange(Spawns(g, t, 4));
                targets.AddRange(Golds(g, t));
                targets.AddRange(Landing(g, t));
                foreach (Vector2 p in targets)
                    dists[t].Add(df[w.FreeCellNear(Q(p))]);
            }
            if (reachTotal != w.FreeCount())
                return GdFormat.F("sealed %d cells nobody reaches", w.FreeCount() - reachTotal);
            if (dists[0].Count != dists[1].Count)
                return "unfair mirrored distances differ";
            for (int i = 0; i < dists[0].Count; i++)
                if (dists[0][i] != dists[1][i])
                    return "unfair mirrored distances differ";
            // lanes: three strips along z on each half, each passable from the net to the baseline inside the strip
            for (int t = 0; t < 2; t++)
            {
                for (int l = 0; l < 3; l++)
                {
                    double z0 = EdgeZ + hz * 2.0 * l / 3.0;
                    if (!LaneOpen(w, t, hx, z0, z0 + hz * 2.0 / 3.0))
                        return GdFormat.F("lane %d walled off (team %d)", l, t);
                }
            }
            sight = SightOf(items, sizeI, w);
            return "";
        }

        /// <summary>procgen.gd:260-261 _q: a query point nudged 1 cm toward the net (a point on a cell edge would snap
        /// to different cells on the two sides; the nudge keeps the two halves' cells mirror images). The nudge math is
        /// double (GDScript float), stored back to float32 by the Vector2 constructor.</summary>
        static Vector2 Q(Vector2 p) => new Vector2((float)(p.X - GdMath.Sign(p.X) * 0.01), (float)(p.Y + 0.003));

        /// <summary>procgen.gd:265-277 walk_of: the court's walk grid with these items: the border, the net's
        /// player barrier (see-through), the Pen fence boxes (walk only), then the cover pieces (walk + sight).</summary>
        static Walk WalkOf(IReadOnlyList<CcItem> items, int sizeI)
        {
            CcGeom g = Geom(sizeI);
            double hx = g.Hx;
            double hz = g.Hz;
            var w = new Walk(new Rect2((float)-hx, (float)EdgeZ, (float)(hx * 2.0), (float)(hz * 2.0)), Cell, Body);
            w.BlockBorder();
            w.BlockRect(new Rect2(-0.5f, (float)EdgeZ, 1.0f, (float)(hz * 2.0)), false);   // the net's player barrier (see-through)
            foreach (CcBox b in FenceBoxes())
                w.BlockBox(b.C, b.S, b.Yaw, false);
            foreach (CcItem it in items)
            {
                Vector3 s = Kinds[it.K].Size;
                w.BlockBox(new Vector2((float)it.X, (float)it.Z), new Vector2(s.X, s.Z), it.Yaw, true);
            }
            return w;
        }

        /// <summary>procgen.gd:347-358 sight_of: the share of RED-spawn -> BLUE-spawn sight lines (4-player teams)
        /// the cover leaves open. w null = build the grid (the GDScript default).</summary>
        static double SightOf(IReadOnlyList<CcItem> items, int sizeI, Walk? w = null)
        {
            CcGeom g = Geom(sizeI);
            w ??= WalkOf(items, sizeI);
            int seen = 0;
            int tot = 0;
            foreach (Vector2 a in Spawns(g, 0, 4))
            {
                foreach (Vector2 b in Spawns(g, 1, 4))
                {
                    tot++;
                    if (w.Sees(Q(a), Q(b)))
                        seen++;
                }
            }
            return (double)seen / Math.Max(tot, 1.0);
        }

        /// <summary>procgen.gd:289-290 foot (the check's lambda): the items as [kind, footprint] pairs, the shape
        /// Seeded.LayoutHash hashes for the symmetry comparison.</summary>
        static List<object> Foot(IReadOnlyList<CcItem> arr)
        {
            var o = new List<object>(arr.Count);
            foreach (CcItem it in arr)
                o.Add(new List<object> { it.K, RectOf(it) });
            return o;
        }

        /// <summary>procgen.gd:363-403 _lane_open: a BFS on the court grid kept inside one strip (z0..z1) of team
        /// t's half: from any free cell within 1.5 m of the net to any free cell within 1.2 m of the baseline. Cover
        /// may narrow a lane, never close it. (hx is passed but unused, as in the GDScript.)</summary>
        static bool LaneOpen(Walk w, int t, double hx, double z0, double z1)
        {
            // the strip as a cell rectangle: columns of team t's half, rows whose centres lie in z0..z1
            int c0 = t == 0 ? 0 : w.W / 2;
            int c1 = t == 0 ? w.W / 2 : w.W;
            int r0 = Math.Max((int)Math.Ceiling((z0 - w.Origin.Y) / w.Cell - 0.5), 0);
            int r1 = Math.Min((int)Math.Floor((z1 - w.Origin.Y) / w.Cell - 0.5), w.H - 1);
            int near = (int)(1.5 / w.Cell);        // columns next to the net
            int far = (int)(1.2 / w.Cell);         // ...and the baseline
            byte[] g = w.Grid;
            int cols = c1 - c0;
            var seen = new byte[cols * (r1 - r0 + 1)];
            var q = new int[cols * (r1 - r0 + 1)];
            int tail = 0;
            int ww = w.W;
            for (int r = r0; r <= r1; r++)
            {
                for (int j = 0; j < near; j++)
                {
                    int c = t == 0 ? (ww / 2 - 1 - j) : (ww / 2 + j);
                    if ((g[r * ww + c] & Walk.WalkBit) == 0)
                    {
                        seen[(r - r0) * cols + c - c0] = 1;
                        q[tail] = r * ww + c;
                        tail++;
                    }
                }
            }
            int head = 0;
            while (head < tail)
            {
                int u = q[head];
                head++;
                int uc = u % ww;
                int ur = u / ww;
                int fromBase = t == 0 ? uc : (ww - 1 - uc);
                if (fromBase < far)
                    return true;
                // the four neighbours, kept inside the strip
                if (uc > c0)
                    tail = LanePush(g, seen, q, tail, u - 1, (ur - r0) * cols + uc - 1 - c0);
                if (uc < c1 - 1)
                    tail = LanePush(g, seen, q, tail, u + 1, (ur - r0) * cols + uc + 1 - c0);
                if (ur > r0)
                    tail = LanePush(g, seen, q, tail, u - ww, (ur - 1 - r0) * cols + uc - c0);
                if (ur < r1)
                    tail = LanePush(g, seen, q, tail, u + ww, (ur + 1 - r0) * cols + uc - c0);
            }
            return false;
        }

        /// <summary>procgen.gd:407-412 _lane_push: queue cell v (strip index si) for the lane BFS when it is not
        /// seen yet and walkable; returns the new tail.</summary>
        static int LanePush(byte[] g, byte[] seen, int[] q, int tail, int v, int si)
        {
            if (seen[si] == 0 && (g[v] & Walk.WalkBit) == 0)
            {
                seen[si] = 1;
                q[tail] = v;
                return tail + 1;
            }
            return tail;
        }
    }
}