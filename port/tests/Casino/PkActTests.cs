// scripts/lobby/casino/poker.gd:775-787, 824-889 _advance, act, _timeout -> PokerTable.Act.cs,
// against golden/casino_poker (tools/port_export/casino_poker.gd). Card P4-CAS-04d.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PkActTests
    {
        [Test]
        public void Act() => Golden.Run("casino_poker", "act", item =>
        {
            var t = PkData.Table(item.In);
            var outs = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                switch (op.Str(0))
                {
                    case "timeout": t.Timeout(); break;
                    case "advance": t.Advance(op.Int(1)); break;
                    default: res = t.Act(op.Int(1), op.Str(2), op.Long(3)); break;
                }
                var out_ = PkData.Dump(t);
                out_["res"] = res;
                outs.Add(out_);
            }
            return outs;
        }, Tol.Exact);
    }
}
