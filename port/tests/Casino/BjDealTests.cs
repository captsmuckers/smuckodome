// scripts/lobby/casino/blackjack.gd:221-259, 421-487 _card / on_bet / _anyone_live / _deal / _pay / on_gone / _state ->
// port/core/Casino/BjTable.Deal.cs, against golden/casino_blackjack/deal (tools/port_export/casino_blackjack.gd). Card P4-CAS-02c.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BjDealTests
    {
        [Test]
        public void Sessions() => Golden.Run("casino_blackjack", "deal", item =>
        {
            var t = new BjTable { Rng = new GodotRng(item.In.Long("seed")) };
            if (item.In.Bool("fill"))
            {
                t.Shoe = BlackjackRules.NewShoe(t.Rng);
                t.Shoe.RemoveRange(t.Shoe.Count - item.In.Int("pre_used"), item.In.Int("pre_used"));
            }
            var names = new Dictionary<long, string>();
            foreach (var p in item.In.List("names"))
                names[p.Long(0)] = p.Str(1);
            t.PlayerName = pid => names.TryGetValue(pid, out var n) ? n : null;
            var settles = new List<object>();
            t.Settle = (tid, pid, bet, pay, led) => settles.Add(new List<object> { tid, pid, bet, pay, led });
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? res = null;
                switch (op.Str(0))
                {
                    case "claim": t.Claim(op.Int(1), op.Long(2)); break;
                    case "bet": t.OnBet(op.Long(1), "bet", op.Long(2)); break;
                    case "double": t.OnBet(op.Long(1), "double", op.Long(2)); break;
                    case "deal": t.Deal(); break;
                    case "pay": t.Pay(); break;
                    case "gone": res = t.OnGone(op.Long(1)); break;
                    case "reset": t.Phase = "bets"; t.Timer = -1.0; t.Hands.Clear(); t.Dealer.Clear(); break;
                    default: break;
                }
                var s = t.State();
                steps.Add(new Dictionary<string, object?>
                {
                    ["res"] = res, ["phase"] = t.Phase, ["timer"] = t.Timer, ["dealer"] = t.Dealer.ToList(), ["hands"] = BjTestData.Hands(t),
                    ["claims"] = BjTestData.Claims(t), ["shoe"] = t.Shoe.Count, ["rng"] = t.Rng.State,
                    ["st"] = new { hands = t.St.Hands, blackjacks = t.St.Blackjacks, dealer_bj = t.St.DealerBj, busts = t.St.Busts },
                    ["settles"] = settles.ToList(), ["anyone_live"] = t.AnyoneLive(),
                    ["state"] = new
                    {
                        ph = s.Ph, t = s.T, dealer = s.Dealer,
                        seats = s.Seats.Select(r => (object)new List<object> { r.Name, r.Cards, r.Bet, r.Pid, r.Done }).ToList(),
                    },
                });
                settles.Clear();
            }
            return steps;
        }, Tol.Exact);
    }
}
