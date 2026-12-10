// Card P4-FIL-07: games/floor_is_lava/game.gd _build_layout (data + hashes), _commit, _busy_on_back_wall, _free_spans,
// surge_for -> port/core/FloorIsLava/LavaBuild.Commit.cs, against golden/lava_build/tower.json and spans.json
// (tools/port_export/lava_build.gd, card P4-FIL-01). The hashes are what lab lava_seed_net compares between peers.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    public class LavaBuiltHashTests
    {
        static readonly Dictionary<long, LavaTower> Towers = new Dictionary<long, LavaTower>();

        static LavaTower TowerOf(long s)
        {
            if (!Towers.TryGetValue(s, out var t))
                Towers[s] = t = new LavaProcgen(LavaProcgen.GameHoles()).Generate(s);
            return t;
        }

        /// <summary>_build_layout(seed) for seed 0 (classic) and the 20 lava_tower seeds; seed 0 + 3 seeds dedicated:
        /// layout_hash and built_hash (exact), order, holes, surge_k, every op and record.</summary>
        [Test]
        public void Tower() => Golden.Run("lava_build", "tower", item =>
        {
            var m = new LavaBuild(item.In.Bool("dedicated"));
            m.BuildLayout(item.In.Long("s"));
            var d = LavaBuildJson.Recs(m);
            d["order"] = m.Order;
            d["holes"] = m.Holes;
            d["surge_k"] = m.SurgeK;
            d["layout_hash"] = m.LayoutHash;
            d["built_hash"] = m.BuiltHash;
            return d;
        }, Tol.Float32);

        /// <summary>The two hashes alone, exact (the peers' agreement test).</summary>
        [Test]
        public void Hashes()
        {
            foreach (var item in Golden.Items("lava_build", "tower"))
            {
                var m = new LavaBuild(item.In.Bool("dedicated"));
                m.BuildLayout(item.In.Long("s"));
                Golden.Check(item, m.LayoutHash, "layout_hash", Tol.Exact);
                Golden.Check(item, m.BuiltHash, "built_hash", Tol.Exact);
            }
        }

        /// <summary>_busy_on_back_wall + _free_spans on 4 generated towers' floors (holes[k] = the floor's holes).</summary>
        [Test]
        public void Spans() => Golden.Run("lava_build", "spans", item =>
        {
            var t = TowerOf(item.In.Long("s"));
            int k = item.In.Int("k");
            var m = new LavaBuild(false);
            for (int i = 0; i < t.Floors.Count; i++)
                m.Holes[i] = t.Floors[i].Holes;
            var busy = m.BusyOnBackWall(k, t.Floors[k].Recs, item.In.Double("y"));
            var b0 = busy.Select(b => b.ToList()).ToList();
            var free = LavaBuild.FreeSpans(-12.4, 12.4, busy);
            return new { busy = b0, sorted = busy, free };
        }, Tol.Float32);
    }
}
