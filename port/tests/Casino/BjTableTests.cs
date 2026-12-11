// scripts/lobby/casino/blackjack.gd:229-311, 352-368 betting_open / legal / _seat_of / _check_all_locked / _split / owner_of /
// button_enabled / _claim / _unclaim -> port/core/Casino/BjTable.cs, against golden/casino_blackjack/rules
// (tools/port_export/casino_blackjack.gd). Card P4-CAS-02b.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BjTableTests
    {
        [Test]
        public void Rules() => Golden.Run("casino_blackjack", "rules", item =>
        {
            var t = new BjTable { Phase = item.In.Str("phase"), Timer = item.In.Double("timer") };
            foreach (var c in item.In.List("claims"))
                t.Claims[c.Int(0)] = c.Long(1);
            foreach (var h in item.In.List("hands"))
                t.Hands[h.Int(0)] = new BjHand
                {
                    Pid = h.Long(1), Cards = h[2].IntList(), Bet = h.Long(3), Done = h[4].GetBoolean(), Dbl = h[5].GetBoolean(), T = h.Double(6),
                };
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                switch (op.Str(0))
                {
                    case "split": var sp = BjTable.Split(op.Str(1)); res = new List<object> { sp.Seat, sp.Key }; break;
                    case "seat_of": res = t.SeatOf(op.Long(1)); break;
                    case "owner_of": res = t.OwnerOf(op.Str(1)); break;
                    case "enabled": res = t.ButtonEnabled(op.Long(1), op.Str(2)); break;
                    case "legal": res = new List<object> { t.Legal(op.Str(1)), t.BettingOpen() }; break;
                    case "claim": t.Claim(op.Int(1), op.Long(2)); break;
                    case "unclaim": t.Unclaim(op.Int(1)); break;
                    default: t.CheckAllLocked(); break;
                }
                steps.Add(new { res, claims = BjTestData.Claims(t), hands = BjTestData.Hands(t), timer = t.Timer });
            }
            return steps;
        }, Tol.Exact);
    }
}
