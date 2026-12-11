// scripts/lobby/casino/poker.gd:790-819, 892-931 _round_done, _set_actor, _end_street, _deal_one_street, _deal_street -> PokerTable.Street.cs,
// against golden/casino_poker (tools/port_export/casino_poker.gd). Card P4-CAS-04c.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PkStreetTests
    {
        [Test]
        public void Street() => Golden.Run("casino_poker", "street", item =>
        {
            var t = PkData.Table(item.In);
            bool done = t.RoundDone();
            var op = item.In.Get("op");
            switch (op.Str(0))
            {
                case "end_street": t.EndStreet(); break;
                case "deal_street": t.DealStreet(); break;
                case "deal_one": t.DealOneStreet(); break;
                default: t.SetActor(op.Int(1)); break;
            }
            var out_ = PkData.Dump(t);
            out_["round_done"] = done;
            return out_;
        }, Tol.Exact);
    }
}
