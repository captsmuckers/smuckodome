// scripts/press_track.gd -> port/core/Net/PressTrack.cs, against golden/net/press_track.json (tools/port_export/net.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Net
{
    public class PressTrackTests
    {
        [Test]
        public void Steps() => Golden.Run("net", "press_track", item =>
        {
            var t = new PressTrack();
            var pcs = new List<int>();
            var ds = new List<int>();
            foreach (int b in item.In.IntList("steps"))
            {
                t.Step(b);
                pcs.Add(t.PackedPc());
                ds.Add(t.PackedD());
            }
            return new { packed_pc = pcs, packed_d = ds, final_pc = t.PackedPc(), final_d = t.PackedD() };
        });
    }
}
