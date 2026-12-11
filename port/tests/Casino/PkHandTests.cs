// scripts/lobby/casino/poker.gd:416-453, 676-733, 1008-1056 _leave, _maybe_start, _start_hand, _end_hand, tick -> PokerTable.Hand.cs,
// against golden/casino_poker (tools/port_export/casino_poker.gd). Card P4-CAS-04e.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PkHandTests
    {
        [Test]
        public void Sessions() => Golden.Run("casino_poker", "hand", item =>
        {
            var t = PkData.Table(item.In);
            var outs = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                PkData.Step(t, op);
                var out_ = PkData.Dump(t);
                out_["nights"] = PkData.Nights(t);
                outs.Add(out_);
            }
            return outs;
        }, Tol.Exact);
    }
}
