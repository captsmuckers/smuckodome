// scripts/lobby/casino/poker.gd:456-457, 632-673 _in_hand, _eligible, _live, _can_act, _count, _next_where, _pot_total, table_chips -> PokerTable.Flags.cs,
// against golden/casino_poker (tools/port_export/casino_poker.gd). Card P4-CAS-03a.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PkFlagsTests
    {
        [Test]
        public void Flags() => Golden.Run("casino_poker", "flags", item =>
        {
            var t = PkData.Table(item.In);
            var per = Enumerable.Range(0, PokerTable.Seats).Select(i => (object)new List<bool> { t.Eligible(i), t.Live(i), t.CanAct(i) }).ToList();
            var next = Enumerable.Range(-1, 8).Select(f => (object)new List<int> { t.NextWhere(f, t.Live), t.NextWhere(f, t.CanAct), t.NextWhere(f, t.Eligible) }).ToList();
            return new
            {
                per, count = new List<int> { t.Count(t.Eligible), t.Count(t.Live), t.Count(t.CanAct) }, next, pot = t.PotTotal(), chips = t.TableChips(),
            };
        }, Tol.Exact);

        [Test]
        public void InHand() => Golden.Run("casino_poker", "flags", item =>
        {
            var t = PkData.Table(item.In);
            string s = t.Stage;
            Assert.That(t.InHand(), Is.EqualTo(s == "bet" || s == "deal" || s == "runout"), item.Id);
            return item.Out.ToObject();
        }, Tol.Exact);
    }
}
