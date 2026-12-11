// scripts/lobby/casino/poker.gd:462-534 _claim_of, seat_of_pid, _split, options_for, owner_of, button_enabled -> PokerTable.Query.cs,
// against golden/casino_poker (tools/port_export/casino_poker.gd). Card P4-CAS-03b.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PkQueryTests
    {
        [Test]
        public void Query() => Golden.Run("casino_poker", "query", item =>
        {
            var t = PkData.Table(item.In);
            var pids = new List<long> { 0, 99 };
            pids.AddRange(PkData.Pids);
            return new Dictionary<string, object?>
            {
                ["split"] = item.In.StrList("bids").Select(b => (object)PokerTable.Split(b)).ToList(),
                ["seat_of"] = pids.Select(p => t.SeatOfPid(p)).ToList(),
                ["claim_of"] = pids.Select(p => t.ClaimOf(p)).ToList(),
                ["options"] = Enumerable.Range(0, PokerTable.Seats).Select(i =>
                {
                    var o = t.OptionsFor(i);
                    return (object)new List<object> { o.Call, o.Min, o.Max, o.Raise };
                }).ToList(),
                ["owner"] = new[] { "s0", "s1", "s2", "s3", "s4", "s5", "s6", "s-1", "x", "" }.Select(p => t.OwnerOf(p)).ToList(),
                ["enabled"] = item.In.List("asked").Select(a => t.ButtonEnabled(a.Long(0), a.Str(1))).ToList(),
            };
        }, Tol.Exact);
    }
}
