// scripts/lobby/casino/poker.gd:393-413, 754-772 _esc, _put, _post -> PokerTable.Money.cs,
// against golden/casino_poker (tools/port_export/casino_poker.gd). Card P4-CAS-04a.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PkMoneyTests
    {
        [Test]
        public void Ops() => Golden.Run("casino_poker", "money", item =>
        {
            var t = PkData.Table(item.In);
            var outs = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                switch (op.Str(0))
                {
                    case "esc": t.Esc(op.Int(1)); break;
                    case "put": t.Put(op.Int(1), op.Long(2)); break;
                    case "post": t.Post(op.Int(1), op.Long(2), op.Str(3)); break;
                    default: t.Occ[op.Int(1)]!.Stack = op.Long(2); t.Esc(op.Int(1)); break;
                }
                outs.Add(PkData.Dump(t));
            }
            return outs;
        }, Tol.Exact);
    }
}
