// Card P4-FIL-06: games/floor_is_lava/game.gd _hits_hatch, _slab, _lids, _f_roof -> port/core/FloorIsLava/LavaBuild.Shell.cs,
// against golden/lava_build/shell.json (tools/port_export/lava_build.gd, card P4-FIL-01).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    public class LavaBuildCTests
    {
        /// <summary>A floor's slab (the classic holes and seeded random ones) and its lids (holes[k] = those holes), then
        /// _hits_hatch on 8 rects; the roof (floor 7). On a client and dedicated.</summary>
        [Test]
        public void Shell() => Golden.Run("lava_build", "shell", item =>
        {
            int k = item.In.Int("k");
            var m = LavaBuildJson.Fresh(item.In.Bool("dedicated"), k);
            if (!item.In.Has("holes"))
            {
                m.FRoof(k);
                return LavaBuildJson.Recs(m);
            }
            var hs = item.In.List("holes").Select(h => h.DoubleList()).ToList();
            m.Holes[k] = hs.Select(h => h.ToList()).ToList();
            m.SlabBoxes(k, LavaBuild.B(k) + LavaBuild.FH, hs, LavaBuildJson.ReadC(item.In.Get("col")));
            m.LidsOf(k);
            var d = LavaBuildJson.Recs(m);
            var hits = new List<object>();
            foreach (var e in item.Out.List("hits"))
            {
                var r = LavaBuildJson.ReadR(e[0]);
                hits.Add(new object[] { new[] { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y }, m.HitsHatch(k, r) });
            }
            d["hits"] = hits;
            return d;
        }, Tol.Float32);
    }
}
