// Card P4-FIL-05: games/floor_is_lava/game.gd _classic + _f_garage .. _f_attic -> port/core/FloorIsLava/LavaBuild.Classic.cs,
// against golden/lava_build/classic.json (tools/port_export/lava_build.gd, card P4-FIL-01).
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    public class LavaBuildBTests
    {
        /// <summary>Theme th's classic room on floor k (holes[k] = HOLES[th]), on a client and dedicated: ops per floor
        /// and the fixtures / climbs / routes / decoys it records.</summary>
        [Test]
        public void Classic() => Golden.Run("lava_build", "classic", item =>
        {
            int th = item.In.Int("th"), k = item.In.Int("k");
            var m = LavaBuildJson.Fresh(item.In.Bool("dedicated"), k);
            m.Holes[k] = LavaProcgen.GameHoles()[th];
            m.Classic(th, k);
            return LavaBuildJson.Recs(m);
        }, Tol.Float32);
    }
}
