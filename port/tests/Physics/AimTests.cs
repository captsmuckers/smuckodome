// scripts/aim.gd (launch_dir, height_at, rising_at, _bisect) -> port/core/Physics/Aim.cs, against golden/aim
// (tools/port_export/aim.gd). Card L1-35.
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Physics;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Physics
{
    public class AimTests
    {
        static Vector3 V(System.Text.Json.JsonElement e, string key)
        {
            var l = e.DoubleList(key);
            return new Vector3((float)l[0], (float)l[1], (float)l[2]);
        }

        [Test]
        public void LaunchDir() => Golden.Run("aim", "launch_dir", item =>
        {
            var v = Aim.LaunchDir(V(item.In, "p0"), V(item.In, "target"), item.In.Double("speed"), item.In.Double("g"),
                item.In.Double("k"), item.In.Bool("lob"), V(item.In, "flat_dir"));
            return new[] { v.X, v.Y, v.Z };
        }, Tol.Float32);

        [Test]
        public void Arc() => Golden.Run("aim", "arc", item =>
        {
            double th = item.In.Double("th"), sp = item.In.Double("speed"), d = item.In.Double("d");
            double g = item.In.Double("g"), k = item.In.Double("k"), h = item.In.Double("h");
            int i0 = item.In.Int("i0");
            double ha = Aim.HeightAt(th, sp, d, g, k);
            return new
            {
                height_at = double.IsNegativeInfinity(ha) ? (object)"-inf" : ha,
                rising_at = Aim.RisingAt(th, sp, d, g, k),
                bisect_up = Aim.Bisect(i0, i0 + 1, h, sp, d, g, k, true),
                bisect_down = Aim.Bisect(i0, i0 + 1, h, sp, d, g, k, false),
            };
        });
    }
}
