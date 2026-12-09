using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.GrandmasNap
{
    /// <summary>
    /// games/grandmas_nap/procgen.gd, part B (card L1-19b): the walk-grid validator (grid :290-298, Sight :302-319,
    /// measure :323-386, _safe_route :433-478), generate() and bot_route(). Uses port/core/Procgen/Walk.cs
    /// (scripts/procgen/walk.gd, card L1-17).
    /// </summary>
    public static partial class GrandmasNapProcgen
    {
        /// <summary>procgen.gd:145-176 generate: seed 0 = the classic house; else rows, safe, then up to MAX_ATT cover
        /// attempts judged by measure(); all failing = the classic cover with fallback = true.</summary>
        public static GnLayout Generate(long s)
        {
            if (s == 0)
            {
                var c = new GnLayout
                {
                    Seed = 0,
                    Rows = new List<int>(ClassicRows),
                    Safe = ClassicSafe,
                    Cover = Classic.Select(x => x.Clone()).ToList(),
                    Attempt = 0,
                    Fallback = false,
                    Fails = new GdDict<string, int>(),
                };
                c.M = Measure(c.Cover);
                return c;
            }
            var outL = new GnLayout
            {
                Seed = s,
                Rows = GenRows(s),
                Safe = new Seeded(s, new object[] { "gn_safe" }).I(0, 2),
            };
            var fails = new GdDict<string, int>();
            for (int att = 0; att < MaxAtt; att++)
            {
                var cov = GenCover(s, att);
                string why;
                var m = new GnMeasure();
                if (cov.Count == 0)
                    why = "place";
                else
                {
                    m = Measure(cov);
                    why = Judge(m);
                }
                if (why != "")
                {
                    fails[why] = fails.Get(why, 0) + 1;
                    continue;
                }
                outL.Cover = cov;
                outL.M = m;
                outL.Attempt = att;
                outL.Fallback = false;
                outL.Fails = fails;
                return outL;
            }
            outL.Cover = Classic.Select(x => x.Clone()).ToList();
            outL.M = Measure(outL.Cover);
            outL.Attempt = MaxAtt;
            outL.Fallback = true;
            outL.Fails = fails;
            return outL;
        }

        /// <summary>procgen.gd:323-386 measure.</summary>
        public static GnMeasure Measure(IReadOnlyList<GnCover> cover, bool full = false)
        {
            var g = GridOf(cover);
            int n = g.W * g.H;
            var m = new GnMeasure { Doors = g.AllConnected(Links) };
            var dw = g.Distances(FortC);
            int sealedCount = 0;   // standing cells of the house nobody can walk to (a nook behind the cover)
            for (int k = 0; k < n; k++)
            {
                if (dw[k] < 0 && g.Walkable(k) && House.HasPoint(g.CellCenter(k)))
                    sealedCount += 1;
            }
            m.Sealed = sealedCount;
            bool keepHit = false;
            foreach (var c in cover)
            {
                foreach (var kr in RoomDef(c.R).Keep)
                    keepHit = keepHit || kr.Intersects(Foot(c));
            }
            m.Keep = keepHit;
            if (!m.Doors || m.Sealed > 0 || keepHit)
                return m;   // (no point in the sight lines)
            var sight = new Sight(g);
            // what she (and Grandpa) see of the living room's standing cells: walk.gd sees(), all round, SIGHT_RANGE
            var roomCells = new List<int>();   // the living room's standing cells
            int roomSeen = 0;
            for (int k = 0; k < n; k++)
            {
                if (!g.Walkable(k) || !Room.HasPoint(g.CellCenter(k)))
                    continue;
                roomCells.Add(k);
                roomSeen += sight.At(k);
            }
            int roomFree = roomCells.Count;
            m.SeenFrac = (double)roomSeen / Math.Max(roomFree, 1);
            // the safest route through her room (Dijkstra on cell cost 1, + EXPO_W seen)
            var route = SafeRoute(g, sight, DoorW, DoorE);
            int expo = 0;
            foreach (int k in route)
                expo += sight.At(k);
            m.RouteM = route.Count * Cell;
            m.ExpoM = expo * Cell;
            // pockets: tall living-room pieces with a shadow (standing cells hidden only because of that piece) by the route
            int pockets = 0;
            Vector2 eye = Seats[0];
            foreach (var c in cover)
            {
                if (!Kinds[c.K].Tall || c.R != "living")
                    continue;
                Rect2 f = Foot(c);
                int near = 0;
                foreach (int k in roomCells)
                {
                    Vector2 p = g.CellCenter(k);
                    if ((double)p.DistanceTo(eye) > SightRange || sight.At(k) != 0 || !SegHitsRect(eye, p, f))
                        continue;
                    foreach (int rk in route)
                    {
                        if ((double)g.CellCenter(rk).DistanceTo(p) <= PocketR)
                        {
                            near += 1;
                            break;
                        }
                    }
                }
                if (near >= PocketCells)
                    pockets += 1;
            }
            m.Pockets = pockets;
            m.Route = route;
            if (full)
            {
                var trip = SafeRoute(g, sight, FortC, JarFront);
                int te = 0;
                foreach (int k in trip)
                    te += sight.At(k);
                m.TripM = trip.Count * Cell;
                m.TripExpoM = te * Cell;
            }
            return m;
        }

        /// <summary>procgen.gd:482-489 bot_route: every 4th point of the walk path (and the last), (x, z).</summary>
        public static List<Vector2> BotRoute(IReadOnlyList<GnCover> cover)
        {
            var g = GridOf(cover);
            var pts = new List<Vector2>();
            var p = g.Path(new Vector2(-10.4f, -4.25f), new Vector2(10.4f, -4.25f));
            for (int i = 0; i < p.Count; i++)
            {
                if (i % 4 == 0 || i == p.Count - 1)
                    pts.Add(p[i]);
            }
            return pts;
        }

        // ------------------------------------------------------------------ part B helpers

        /// <summary>procgen.gd:290-298 grid: the validator grid of the house with this cover.</summary>
        static Walk GridOf(IReadOnlyList<GnCover> cover)
        {
            var g = new Walk(Grid, Cell, BodyR);
            foreach (var w in WallRects())
                g.BlockRect(w);
            foreach (var f in Fixed)
                g.BlockRect(f.Rect, f.Sight);
            foreach (var c in cover)
                g.BlockRect(Foot(c), Kinds[c.K].Tall);
            return g;
        }

        /// <summary>procgen.gd:433-478 _safe_route: cells of the cheapest walk a -> b (4 neighbours; a step costs 1,
        /// + EXPO_W into a seen cell). Empty if none. A bucket queue keyed by int cost; the cost array is a
        /// PackedFloat32Array (float): GDScript reads it as float32, does the arithmetic in double and stores back
        /// float32.</summary>
        static List<int> SafeRoute(Walk g, Sight sight, Vector2 a, Vector2 b)
        {
            int s = g.FreeCellNear(a);
            int t = g.FreeCellNear(b);
            if (s < 0 || t < 0)
                return new List<int>();
            int n = g.W * g.H;
            var cost = new float[n];
            for (int i = 0; i < n; i++)
                cost[i] = float.PositiveInfinity;
            var prev = new int[n];
            for (int i = 0; i < n; i++)
                prev[i] = -1;
            cost[s] = 0.0f;
            // (costs are small integers: a bucket queue)
            var buckets = new Dictionary<int, List<int>> { { 0, new List<int> { s } } };
            int cur = 0;
            int maxb = 0;
            while (cur <= maxb)
            {
                List<int> lst;
                if (!buckets.TryGetValue(cur, out lst))
                    lst = new List<int>();
                buckets.Remove(cur);
                foreach (int u in lst)
                {
                    if ((double)cost[u] < cur)
                        continue;
                    if (u == t)
                    {
                        var path = new List<int>();
                        int v = t;
                        while (v >= 0)
                        {
                            path.Add(v);   // out.push_front(v): build from t back to s, then reverse
                            v = prev[v];
                        }
                        path.Reverse();
                        return path;
                    }
                    int ux = u % g.W;
                    int[] cand = { ux > 0 ? u - 1 : -1, ux < g.W - 1 ? u + 1 : -1, u - g.W, u + g.W };
                    foreach (int v in cand)
                    {
                        if (v < 0 || v >= n || !g.Walkable(v))
                            continue;
                        double c = cost[u] + 1.0 + (sight.At(v) != 0 ? ExpoW : 0.0);
                        if (c < cost[v])
                        {
                            cost[v] = (float)c;
                            prev[v] = u;
                            int bi = (int)c;
                            if (!buckets.TryGetValue(bi, out var bl))
                            {
                                bl = new List<int>();
                                buckets[bi] = bl;
                            }
                            bl.Add(v);
                            maxb = Math.Max(maxb, bi);
                        }
                    }
                }
                cur += 1;
            }
            return new List<int>();
        }

        /// <summary>procgen.gd:302-319 Sight: what she (or Grandpa) sees from her chair, per cell, computed when
        /// first asked (-1 unknown, 0, 1).</summary>
        sealed class Sight
        {
            readonly Walk _g;
            readonly int[] _seen;

            public Sight(Walk g)
            {
                _g = g;
                _seen = new int[g.W * g.H];
                for (int i = 0; i < _seen.Length; i++)
                    _seen[i] = -1;
            }

            public int At(int k)
            {
                if (_seen[k] < 0)
                {
                    Vector2 cc = _g.CellCenter(k);
                    _seen[k] = 0;
                    foreach (var e in Seats)
                    {
                        if ((double)cc.DistanceTo(e) <= SightRange && _g.Sees(e, cc))
                        {
                            _seen[k] = 1;
                            break;
                        }
                    }
                }
                return _seen[k];
            }
        }
    }
}