// scripts/lobby/casino/poker.gd:934-1005 _showdown, _win_uncontested, _pay -> PokerTable.Pay.cs,
// against golden/casino_poker (tools/port_export/casino_poker.gd). Card P4-CAS-04b.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PkPayTests
    {
        [Test]
        public void Pay() => Golden.Run("casino_poker", "pay", item =>
        {
            var t = PkData.Table(item.In);
            var op = item.In.Get("op");
            switch (op.Str(0))
            {
                case "showdown": t.Showdown(); break;
                case "uncontested": t.WinUncontested(op.Int(1)); break;
                default:
                    var won = new GdDict<int, long>();
                    foreach (var w in op[1].EnumerateArray())
                        won[w.Int(0)] = w.Long(1);
                    t.Pay(won);
                    break;
            }
            return PkData.Dump(t);
        }, Tol.Exact);
    }
}
