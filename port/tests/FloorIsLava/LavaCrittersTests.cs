// Card P4-FIL-19: games/floor_is_lava/enemies.gd plan, room_scale_at, sized, _near_route, floor_cells ->
// port/core/FloorIsLava/LavaCritters.cs, against golden/lava_critters (tools/port_export/lava_critters.gd).
// Scale / Near / Cells build their towers with LavaBuild (they pass once FIL-04..07 are in).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    /// <summary>The exporter's fake world: the slabs (with floor kk - 1's hatches cut out) and the fixtures' boxes.</summary>
    sealed class LavaFakeWorld : ILavaCritterWorld
    {
        readonly LavaBuild _m;
        public LavaFakeWorld(LavaBuild m) => _m = m;

        public double GroundAt(double x, double z, double fromY, double toY)
        {
            double best = double.NegativeInfinity;
            for (int kk = 0; kk < 8; kk++)
            {
                double y = kk * LavaBuild.FH;
                if (y > fromY || y < toY)
                    continue;
                bool hole = false;
                if (kk >= 1 && kk - 1 < _m.Holes.Count)
                    foreach (var h in _m.Holes[kk - 1])
                        if (Math.Abs(x - h[0]) < h[2] * 0.5 && Math.Abs(z - h[1]) < h[3] * 0.5)
                            hole = true;
                if (!hole)
                    best = Math.Max(best, y);
            }
            foreach (var f in _m.Fixtures)
            {
                if (f.P.Y > fromY || f.P.Y < toY)
                    continue;
                if (Math.Abs(x - f.P.X) < f.S.X * 0.5 && Math.Abs(z - f.P.Z) < f.S.Z * 0.5)
                    best = Math.Max(best, f.P.Y);
            }
            return best;
        }

        public bool BoxHits(Vector3 c, Vector3 size)
        {
            foreach (var f in _m.Fixtures)
            {
                // GDScript: the components read as doubles; fc's y is computed in double, then stored as float32
                var fc = new Vector3(f.P.X, (float)((double)f.P.Y - f.S.Y * 0.5), f.P.Z);
                if (Math.Abs((double)c.X - fc.X) < ((double)size.X + f.S.X) * 0.5 && Math.Abs((double)c.Y - fc.Y) < ((double)size.Y + f.S.Y) * 0.5
                    && Math.Abs((double)c.Z - fc.Z) < ((double)size.Z + f.S.Z) * 0.5)
                    return true;
            }
            return false;
        }
    }

    public class LavaCrittersTests
    {
        static readonly Dictionary<long, LavaCritters> Towers = new Dictionary<long, LavaCritters>();

        static LavaCritters TowerOf(long s)
        {
            if (!Towers.TryGetValue(s, out var c))
            {
                var m = new LavaBuild(true);
                m.BuildLayout(s);
                Towers[s] = c = new LavaCritters(m, new LavaFakeWorld(m));
            }
            return c;
        }

        /// <summary>plan() for seeds 1..60 (en_lab's shuffled rooms) x off / some / lots, and the 20 lava_tower towers.</summary>
        [Test]
        public void Plan() => Golden.Run("lava_critters", "plan", item =>
        {
            if (item.Id == "digest")
                return new { digest = Digest() };
            var order = item.In.IntList("order");
            var d = new Dictionary<string, object?>();
            foreach (var p in item.Out.EnumerateObject())
                d[p.Name] = LavaCritters.Plan(item.In.Long("s"), order, p.Name, 7);
            return d;
        }, Tol.Exact);

        /// <summary>en_lab.gd digest(): lab lava_en_plan's "digest 204" check, the peers' agreement.</summary>
        static string Digest()
        {
            var all = new List<object>();
            for (int s = 1; s <= 60; s++)
            {
                var order = new Seeded(s, new object[] { "en_lab_order" }).Shuffled(new[] { 0, 1, 2, 3, 4, 5, 6 });
                foreach (var lvl in new[] { "off", "some", "lots" })
                    all.Add(LavaCritters.Plan(s, order, lvl, 7));
            }
            return Seeded.LayoutHash(all);
        }

        /// <summary>sized() for every kind at 6 scales.</summary>
        [Test]
        public void Sized() => Golden.Run("lava_critters", "sized", item =>
        {
            var r = LavaCritters.Sized(item.In.Str("kind"), item.In.Double("sc"));
            return new { fit = LavaBuildJson.V3(r.Fit), g = r.G };
        }, Tol.Float32);

        /// <summary>room_scale_at for k -1..8 on 5 towers.</summary>
        [Test]
        public void Scale() => Golden.Run("lava_critters", "scale", item =>
        {
            var m = TowerOf(item.In.Long("s")).Mode;
            return new { scale = Enumerable.Range(-1, 10).Select(k => (object)new object[] { k, LavaCritters.RoomScaleAt(m, k) }).ToList() };
        });

        /// <summary>_near_route on 200 seeded points per tower.</summary>
        [Test]
        public void Near() => Golden.Run("lava_critters", "near", item =>
        {
            var c = TowerOf(item.In.Long("s"));
            return new { near = item.Out.List("near").Select(e =>
            {
                var at = LavaBuildJson.ReadV3(e[1]);
                return (object)new object[] { e[0].GetInt32(), LavaBuildJson.V3(at), e[2].GetDouble(), c.NearRoute(e[0].GetInt32(), at, e[2].GetDouble()) };
            }).ToList() };
        }, Tol.Float32);

        /// <summary>floor_cells on floors 1..6 at two body sizes per tower (the fake world).</summary>
        [Test]
        public void Cells() => Golden.Run("lava_critters", "cells", item =>
        {
            var c = TowerOf(item.In.Long("s"));
            return new { cells = c.FloorCells(item.In.Int("k"), item.In.Double("rad")).Select(LavaBuildJson.V3).ToList() };
        }, Tol.Float32);
    }
}
