using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>pb_bots.gd:236-254 _walkable: five rays between two feet points (PhysX in Unity, a table in the test).</summary>
    public interface IPbNavWorld
    {
        bool Walkable(Vector3 a, Vector3 b);
    }

    /// <summary>
    /// scripts/modes/paintball/pb_bots.gd, the waypoint graph (card P4-PB-07): 199 NAV_LINK, 257-281 _links (cached on
    /// the map), 284-327 _path (Dijkstra over the links), 331-346 _near, 374-389 _nearest_refill, 393-410 _cover_spot.
    /// Golden: port/golden/pb_bots/{links,near,path,refill,cover}.json.
    /// </summary>
    public static class PbNav
    {
        /// <summary>pb_bots.gd:199 waypoints further apart than this are never linked.</summary>
        public const double NavLink = 24.0;

        /// <summary>pb_bots.gd:257-281 _links: pairs that can walk to each other (slopes up to stairs steepness), cached on m.</summary>
        public static List<List<(int To, double Cost)>> Links(PbMapData m, IPbNavWorld w)
        {
            if (m.NavLinks.Count == m.Nav.Count)
                return m.NavLinks;
            var nav = m.Nav;
            var links = new List<List<(int To, double Cost)>>();
            for (int i = 0; i < nav.Count; i++)
                links.Add(new List<(int To, double Cost)>());
            for (int i = 0; i < nav.Count; i++)
            {
                for (int j = i + 1; j < nav.Count; j++)
                {
                    Vector3 a = nav[i], b = nav[j];
                    float flat = new Vector2(b.X - a.X, b.Z - a.Z).LengthGd();
                    if (flat > NavLink || Math.Abs((double)b.Y - a.Y) > Math.Max(0.6, flat * 0.62))
                        continue;
                    if (w.Walkable(a, b))
                    {
                        double c = a.DistanceTo(b);
                        links[i].Add((j, c));
                        links[j].Add((i, c));
                    }
                }
            }
            m.NavLinks = links;
            return links;
        }

        /// <summary>pb_bots.gd:284-327 _path: waypoint indices, [] when there is none.</summary>
        public static List<int> Path(PbMapData m, IPbNavWorld w, Vector3 from, Vector3 goal)
        {
            var nav = m.Nav;
            var links = Links(m, w);
            int n = nav.Count;
            var dist = new double[n];
            var prev = new int[n];
            for (int i = 0; i < n; i++)
            {
                dist[i] = 1e9;
                prev[i] = -1;
            }
            foreach (int i in Near(m, w, from))
                dist[i] = nav[i].DistanceTo(from);
            var ends = new Dictionary<int, double>();
            foreach (int i in Near(m, w, goal))
                ends[i] = nav[i].DistanceTo(goal);
            if (ends.Count == 0)
                return new List<int>();
            var done = new bool[n];
            int best = -1;
            double bestC = 1e9;
            while (true)
            {
                int u = -1;
                double ud = 1e9;
                for (int i = 0; i < n; i++)
                {
                    if (!done[i] && dist[i] < ud)
                    {
                        ud = dist[i];
                        u = i;
                    }
                }
                if (u < 0 || ud >= bestC)
                    break;
                done[u] = true;
                if (ends.TryGetValue(u, out double eu) && ud + eu < bestC)
                {
                    bestC = ud + eu;
                    best = u;
                }
                foreach (var e in links[u])
                {
                    if (ud + e.Cost < dist[e.To])
                    {
                        dist[e.To] = ud + e.Cost;
                        prev[e.To] = u;
                    }
                }
            }
            var o = new List<int>();
            if (best < 0)
                return o;
            for (int c = best; c >= 0; c = prev[c])
                o.Insert(0, c);
            return o;
        }

        /// <summary>pb_bots.gd:331-346 _near: the nearest few (up to 4) waypoints a body at pos can walk to.</summary>
        public static List<int> Near(PbMapData m, IPbNavWorld w, Vector3 pos)
        {
            var nav = m.Nav;
            var order = new List<(float Dist, int I)>();
            for (int i = 0; i < nav.Count; i++)
            {
                Vector3 wp = nav[i];
                if (Math.Abs((double)wp.Y - pos.Y) < 1.4)
                    order.Add((new Vector2(wp.X - pos.X, wp.Z - pos.Z).LengthGd(), i));
            }
            GodotSort(order, (a, b) => a.Dist < b.Dist);
            var o = new List<int>();
            foreach (var e in order)
            {
                if (e.Dist > NavLink || o.Count >= 4)
                    break;
                if (w.Walkable(pos, nav[e.I]))
                    o.Add(e.I);
            }
            return o;
        }

        // ---- Godot's SortArray (core/templates/sort_array.h), exactly: introsort over 16 elements, then the final
        // insertion sort. GdSort.Custom is a stable merge sort above 16 elements, which orders ties differently from
        // Godot; _near sorts the whole nav list (~50 waypoints) and equal distances are common on the grid-laid maps
        // (park: waypoints 22 and 28 both 8.77 m from a deck point), and the tie order decides which _walkable rays run.
        const int IntroThreshold = 16;

        static void GodotSort<T>(List<T> list, Func<T, T, bool> less)
        {
            int n = list.Count;
            if (n == 0)
                return;
            var a = list.ToArray();
            IntroSort(a, 0, n, BitLog(n) * 2, less);
            FinalInsertionSort(a, 0, n, less);
            for (int i = 0; i < n; i++)
                list[i] = a[i];
        }

        static int BitLog(int n)
        {
            int k = 0;
            for (; n != 1; n >>= 1)
                k++;
            return k;
        }

        static T MedianOf3<T>(T a, T b, T c, Func<T, T, bool> less)
        {
            if (less(a, b))
            {
                if (less(b, c))
                    return b;
                return less(a, c) ? c : a;
            }
            if (less(a, c))
                return a;
            return less(b, c) ? c : b;
        }

        static int Partitioner<T>(T[] a, int first, int last, T pivot, Func<T, T, bool> less)
        {
            while (true)
            {
                while (less(a[first], pivot))
                    first++;
                last--;
                while (less(pivot, a[last]))
                    last--;
                if (!(first < last))
                    return first;
                (a[first], a[last]) = (a[last], a[first]);
                first++;
            }
        }

        static void IntroSort<T>(T[] a, int first, int last, int maxDepth, Func<T, T, bool> less)
        {
            while (last - first > IntroThreshold)
            {
                if (maxDepth == 0)
                {
                    PartialSort(a, first, last, last, less);
                    return;
                }
                maxDepth--;
                int cut = Partitioner(a, first, last, MedianOf3(a[first], a[first + (last - first) / 2], a[last - 1], less), less);
                IntroSort(a, cut, last, maxDepth, less);
                last = cut;
            }
        }

        static void PushHeap<T>(T[] a, int first, int hole, int top, T value, Func<T, T, bool> less)
        {
            int parent = (hole - 1) / 2;
            while (hole > top && less(a[first + parent], value))
            {
                a[first + hole] = a[first + parent];
                hole = parent;
                parent = (hole - 1) / 2;
            }
            a[first + hole] = value;
        }

        static void AdjustHeap<T>(T[] a, int first, int hole, int len, T value, Func<T, T, bool> less)
        {
            int top = hole;
            int second = 2 * hole + 2;
            while (second < len)
            {
                if (less(a[first + second], a[first + (second - 1)]))
                    second--;
                a[first + hole] = a[first + second];
                hole = second;
                second = 2 * (second + 1);
            }
            if (second == len)
            {
                a[first + hole] = a[first + (second - 1)];
                hole = second - 1;
            }
            PushHeap(a, first, hole, top, value, less);
        }

        static void PartialSort<T>(T[] a, int first, int last, int middle, Func<T, T, bool> less)
        {
            // make_heap
            int len = middle - first;
            if (len >= 2)
            {
                int parent = (len - 2) / 2;
                while (true)
                {
                    AdjustHeap(a, first, parent, len, a[first + parent], less);
                    if (parent == 0)
                        break;
                    parent--;
                }
            }
            for (int i = middle; i < last; i++)
            {
                if (less(a[i], a[first]))
                {
                    // pop_heap(first, middle, i, a[i])
                    T v = a[i];
                    a[i] = a[first];
                    AdjustHeap(a, first, 0, middle - first, v, less);
                }
            }
            // sort_heap
            while (middle - first > 1)
            {
                middle--;
                T v = a[middle];
                a[middle] = a[first];
                AdjustHeap(a, first, 0, middle - first, v, less);
            }
        }

        static void UnguardedLinearInsert<T>(T[] a, int last, T value, Func<T, T, bool> less)
        {
            int next = last - 1;
            while (less(value, a[next]))
            {
                a[last] = a[next];
                last = next;
                next--;
            }
            a[last] = value;
        }

        static void InsertionSort<T>(T[] a, int first, int last, Func<T, T, bool> less)
        {
            if (first == last)
                return;
            for (int i = first + 1; i != last; i++)
            {
                T val = a[i];
                if (less(val, a[first]))
                {
                    for (int k = i; k > first; k--)
                        a[k] = a[k - 1];
                    a[first] = val;
                }
                else
                    UnguardedLinearInsert(a, i, val, less);
            }
        }

        static void FinalInsertionSort<T>(T[] a, int first, int last, Func<T, T, bool> less)
        {
            if (last - first > IntroThreshold)
            {
                InsertionSort(a, first, first + IntroThreshold, less);
                for (int i = first + IntroThreshold; i != last; i++)
                    UnguardedLinearInsert(a, i, a[i], less);
            }
            else
                InsertionSort(a, first, last, less);
        }

        /// <summary>pb_bots.gd:374-389 _nearest_refill (team 0/1): the own bucket's side, or a nearer paint jug.</summary>
        public static Vector3 NearestRefill(PbMapData m, int team, Vector3 pos, IReadOnlyList<PbPickup> pickups)
        {
            Vector3 best = m.Bases[team < 0 ? m.Bases.Count + team : team];   // (GDScript arrays take negative indices)
            if (team >= 0 && team < m.Buckets.Count)
            {
                Vector3 bk = m.Buckets[team];
                Vector3 to = m.Bases[team] - bk;
                to.Y = 0f;
                best = bk + (to.LengthGd() > 0.1 ? to.Normalized() : GdVec.Right) * 1.1f;
            }
            float bd = best.DistanceTo(pos);
            foreach (var pk in pickups)
            {
                if (pk.Kind == "jug" && pk.Ent != null && !pk.Ent.Dead)
                {
                    float d = pk.Ent.Pos.DistanceTo(pos);
                    if (d < bd)
                    {
                        bd = d;
                        best = pk.Ent.Pos;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// pb_bots.gd:393-410 _cover_spot (enemy null: the enemy base): the nearest map.cover spot within 14 m with its
        /// obstacle between it and the enemy, on this floor. All +inf (Vector3.INF) = none.
        /// </summary>
        public static Vector3 CoverSpot(PbMapData m, int team, Vector3 pos, Vector3? enemy)
        {
            Vector3 best = GdVec.Inf;
            double bd = 14.0;
            int et = 1 - team;
            Vector3 ep = enemy ?? m.Bases[et < 0 ? m.Bases.Count + et : et];
            foreach (var (spot, obst) in m.Cover)
            {
                Vector2 toObst = new Vector2(obst.X - spot.X, obst.Z - spot.Z).Normalized();
                Vector2 toEnemy = new Vector2(ep.X - spot.X, ep.Z - spot.Z).Normalized();
                if (toObst.Dot(toEnemy) < 0.4 || Math.Abs(spot.Y - ((double)pos.Y - 0.85)) > 1.5)
                    continue;   // not between us and them, or on another floor
                float d = spot.DistanceTo(pos);
                if (d < bd)
                {
                    bd = d;
                    best = spot;
                }
            }
            return best;
        }
    }
}
