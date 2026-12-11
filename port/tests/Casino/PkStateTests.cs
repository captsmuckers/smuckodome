// scripts/lobby/casino/poker.gd:1074-1162 _state, pack, unpack -> PokerTable.Pack.cs,
// against golden/casino_poker (tools/port_export/casino_poker.gd). Card P4-CAS-05.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PkStateTests
    {
        static object? Plain(object? v) => v switch
        {
            byte[] b => b.Select(x => (int)x).ToList(),
            _ => v,
        };

        [Test]
        public void State() => Golden.Run("casino_poker", "state", item =>
        {
            var t = PkData.Table(item.In);
            var s = t.State();
            var p = PokerTable.Pack(s);
            var pj = p.Select(Plain).ToList();
            if (p[11] is object?[] r && r.Length == 2)
                pj[11] = new List<object?> { r[0], Plain(r[1]) };
            return new Dictionary<string, object?> { ["state"] = s, ["pack"] = pj, ["unpack"] = PokerTable.Unpack(p) };
        }, Tol.Exact);
    }
}
