// games/floor_is_lava/enemies.gd, the critters' plan (card P4-FIL-19): which floors get a critter (plan), the room's
// scale (room_scale_at), a kind's size in it (sized), the clearance from the ways up (_near_route) and the open floor
// a critter can stand on (floor_cells, its physics through ILavaCritterWorld). The state machine, moves, net and
// looks are PC FIL-19b. Golden: port/golden/lava_critters (tools/port_export/lava_critters.gd).
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.FloorIsLava
{
    /// <summary>The physics floor_cells asks (enemies.gd _ground_at and the body-box shape query).</summary>
    public interface ILavaCritterWorld
    {
        /// <summary>enemies.gd:711-715 _ground_at: the y of the ground hit by a ray from from_y down to to_y at (x, z)
        /// (a hit whose normal is under 0.6 up counts as none); -INF if none.</summary>
        double GroundAt(double x, double z, double fromY, double toY);

        /// <summary>A box (centre c, size, no rotation) touches something solid on layer 1 (players excluded).</summary>
        bool BoxHits(Vector3 c, Vector3 size);
    }

    /// <summary>enemies.gd 39-101, 122-164, 559-651.</summary>
    public sealed class LavaCritters
    {
        /// <summary>enemies.gd:39</summary>
        public static readonly GdDict<string, double> Chance = new GdDict<string, double> { ["off"] = 0.0, ["some"] = 0.35, ["lots"] = 0.7 };
        /// <summary>enemies.gd:41 per room (procgen.gd THEMES order).</summary>
        public static readonly string[][] ThemeKinds = { new[] { "rat" }, new[] { "rat", "wasp" }, new[] { "robot" }, new[] { "ghost" },
            new[] { "cat", "dog" }, new[] { "bat", "ghost" }, new[] { "spider", "bat" } };
        /// <summary>enemies.gd:42</summary>
        public static readonly string[] KindIds = { "rat", "wasp", "robot", "ghost", "cat", "dog", "bat", "spider" };
        /// <summary>enemies.gd:52-79 KINDS "fit" (the model box in a full-size room; 0 = free), in KindIds order.</summary>
        public static readonly Vector3[] Fit = { new Vector3(0, 0, 0.85f), new Vector3(0.75f, 0, 0.75f), new Vector3(0, 0.95f, 0),
            new Vector3(0, 1.3f, 0), new Vector3(0, 0.75f, 0), new Vector3(0, 0, 1.1f), new Vector3(0, 0.9f, 0), new Vector3(1.25f, 0, 0) };
        /// <summary>enemies.gd:52-79 KINDS "real" (a real critter's box), in KindIds order.</summary>
        public static readonly Vector3[] Real = { new Vector3(0, 0, 0.45f), new Vector3(0.3f, 0, 0.3f), new Vector3(0, 0.34f, 0),
            new Vector3(0, 0.7f, 0), new Vector3(0, 0.42f, 0), new Vector3(0, 0, 0.75f), new Vector3(0, 0.3f, 0), new Vector3(0.45f, 0, 0) };
        /// <summary>enemies.gd:96 m (flat) its wander goals keep from route waypoints and hatches.</summary>
        public const double RouteClear = 1.4;
        /// <summary>enemies.gd:97 body radius.</summary>
        public const double R = 0.35;
        /// <summary>enemies.gd:98</summary>
        public const double WallIn = 0.5;
        /// <summary>enemies.gd:101 the floor grid.</summary>
        public const double Cell = 0.5;

        /// <summary>The Floor Is Lava tower the critters live in (routes, holes, order, layout).</summary>
        public readonly LavaBuild Mode;
        readonly ILavaCritterWorld _world;
        readonly Dictionary<string, List<Vector3>> _cells = new Dictionary<string, List<Vector3>>();

        public LavaCritters(LavaBuild mode, ILavaCritterWorld world)
        {
            Mode = mode;
            _world = world;
        }

        /// <summary>enemies.gd:122-136 plan: per floor (0..nf-1) "" or the kind. The same on every peer.</summary>
        public static List<string> Plan(long seed, IReadOnlyList<int> order, string lvl, int nf)
        {
            var output = new List<string>();
            double ch = Chance.Has(lvl) ? Chance[lvl] : Chance["some"];
            for (int k = 0; k < nf; k++)
            {
                string kind = "";
                if (k >= 1 && k < order.Count)
                {
                    var s = new Seeded(seed, new object[] { "enemy", k });
                    float roll = s.F(0.0f, 1.0f);
                    string[] kinds = ThemeKinds[Math.Clamp(order[k], 0, ThemeKinds.Length - 1)];
                    string pick = s.Pick(kinds);
                    if (roll < ch)
                        kind = pick;
                }
                output.Add(kind);
            }
            return output;
        }

        /// <summary>enemies.gd:141-148 room_scale_at: 1 on the classic tower and on a fallback floor.</summary>
        public static double RoomScaleAt(LavaBuild? m, int k)
        {
            if (m == null || m.TowerSeed <= 0 || m.Layout == null)
                return 1.0;
            var floors = m.Layout.Floors;
            if (k < 0 || k >= floors.Count || k >= m.Order.Count || floors[k].Fallback)
                return 1.0;
            return LavaRooms.RoomScale(m.Order[k]);
        }

        /// <summary>enemies.gd:153-160 sized: [fit, g] (g: how much bigger than its full-size-room self).</summary>
        public static (Vector3 Fit, double G) Sized(string kind, double sc)
        {
            int i = Array.IndexOf(KindIds, kind);
            Vector3 fit = Fit[i];
            if (sc <= 1.001)
                return (fit, 1.0);
            Vector3 big = Real[i] * (float)sc;
            double g = Math.Max(big.X, Math.Max(big.Y, big.Z)) / (double)Math.Max(fit.X, Math.Max(fit.Y, fit.Z));
            return (big, Math.Max(g, 0.75));
        }

        /// <summary>enemies.gd:559-575 _near_route: by a way up (a route waypoint about this high) or a hatch.</summary>
        public bool NearRoute(int k, Vector3 at, double pad = 0.0)
        {
            double rc = RouteClear + pad;
            if (k < Mode.Routes.Count)
            {
                foreach (var r in Mode.Routes[k])
                    foreach (var w in r)
                    {
                        Vector3 wp = w.P;
                        if (Math.Abs((double)wp.Y - at.Y) < 1.6 + pad
                            && new Vector2((float)((double)wp.X - at.X), (float)((double)wp.Z - at.Z)).Length() < rc)
                            return true;
                    }
            }
            foreach (int kk in new[] { k - 1, k })
            {
                if (kk >= 0 && kk < Mode.Holes.Count)
                    foreach (var h in Mode.Holes[kk])
                        if (Math.Abs(h[0] - at.X) < h[2] * 0.5 + rc && Math.Abs(h[1] - at.Z) < h[3] * 0.5 + rc)
                            return true;
            }
            return false;
        }

        /// <summary>enemies.gd:583-650 floor_cells: the open floor of floor k a ground critter of radius rad can stand on,
        /// joined (4-way) to where people come up (floor k-1's hatches); cached per (k, rad).</summary>
        public List<Vector3> FloorCells(int k, double rad)
        {
            string key = GdFormat.F("%d:%.2f", k, rad);
            if (_cells.TryGetValue(key, out var cached))
                return cached;
            double b = LavaBuild.B(k);
            int nx = (int)(LavaBuild.HX * 2.0 / Cell);
            int nz = (int)(LavaBuild.HZ * 2.0 / Cell);
            var ok = new GdDict<Vector2I, Vector3>();
            double hh = Math.Clamp(rad * 1.4, 0.3, 0.9);
            var box = new Vector3((float)(rad * 2.0), (float)(hh * 2.0), (float)(rad * 2.0));
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    double x = -LavaBuild.HX + (i + 0.5) * Cell;
                    double z = -LavaBuild.HZ + (j + 0.5) * Cell;
                    if (Math.Abs(x) > LavaBuild.HX - rad - WallIn || Math.Abs(z) > LavaBuild.HZ - rad - WallIn)
                        continue;
                    double gy = _world.GroundAt(x, z, b + 0.3, b - 0.3);
                    if (gy < b - 0.08 || gy > b + 0.12)
                        continue;
                    if (_world.BoxHits(new Vector3((float)x, (float)(gy + hh + 0.06), (float)z), box))
                        continue;
                    ok[new Vector2I(i, j)] = new Vector3((float)x, (float)gy, (float)z);
                }
            var seeds = new List<Vector2I>();
            if (k - 1 >= 0 && k - 1 < Mode.Holes.Count)
                foreach (var h in Mode.Holes[k - 1])
                    foreach (var c in ok.Keys())
                    {
                        Vector3 p = ok[c];
                        if (Math.Abs(p.X - h[0]) < h[2] * 0.5 + 1.0 && Math.Abs(p.Z - h[1]) < h[3] * 0.5 + 1.0)
                            seeds.Add(c);
                    }
            var seen = new HashSet<Vector2I>();
            var parts = new List<List<Vector3>>();
            var starts = seeds.Count > 0 ? seeds : ok.Keys();
            var dirs = new[] { new Vector2I(1, 0), new Vector2I(-1, 0), new Vector2I(0, 1), new Vector2I(0, -1) };
            foreach (var s0 in starts)
            {
                if (seen.Contains(s0))
                    continue;
                var part = new List<Vector3>();
                var todo = new List<Vector2I> { s0 };
                seen.Add(s0);
                while (todo.Count > 0)
                {
                    var c = todo[todo.Count - 1];
                    todo.RemoveAt(todo.Count - 1);
                    part.Add(ok[c]);
                    foreach (var dd in dirs)
                    {
                        var n = new Vector2I(c.X + dd.X, c.Y + dd.Y);
                        if (ok.Has(n) && !seen.Contains(n))
                        {
                            seen.Add(n);
                            todo.Add(n);
                        }
                    }
                }
                parts.Add(part);
            }
            var output = new List<Vector3>();
            if (seeds.Count > 0)
            {
                foreach (var part in parts)
                    output.AddRange(part);
            }
            else
            {
                foreach (var part in parts)
                    if (part.Count > output.Count)
                        output = part;
            }
            _cells[key] = output;
            return output;
        }
    }
}
