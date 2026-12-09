// Card L1-39 wing_machine: scripts/lobby/casino/wing_machine.gd rules -> port/core/Casino/WingMachineRules.cs,
// against golden/casino_wing_machine (tools/port_export/casino_wing_machine.gd).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class WingMachineRulesTests
    {
        [Test]
        public void Mult() => Golden.Run("casino_wing_machine", "mult", item =>
        {
            double m = item.In.Double("m");
            return new { snapped = WingMachineRules.SnappedMult(m), pay = WingMachineRules.PayOf(item.In.Int("bet"), m), s = WingMachineRules.MultS(m) };
        }, Tol.Exact);

        [Test]
        public void Settle() => Golden.Run("casino_wing_machine", "settle", item =>
        {
            var st = new WingStats();
            int pid = item.In.Int("pid");
            long chips = item.In.Long("chips");
            string how = item.In.Str("how");
            string pname = "P" + pid;
            bool openBefore = WingMachineRules.BettingOpen(null);
            WingRound? rnd = WingMachineRules.OnBet(st, pid, item.In.Int("bet"));
            var afterBet = Rnd(rnd);
            bool openDuring = WingMachineRules.BettingOpen(rnd);
            rnd.Mult = item.In.Double("mult");
            rnd.Step = item.In.Int("step");
            WingSettle? s = null;
            object? ret = null;
            if (how == "cash")
            {
                s = WingMachineRules.CashOut(rnd, st, pname, "");
                ret = s == null ? 0L : s.Pay;
            }
            else if (how == "bust")
                s = WingMachineRules.Bust(rnd, st, chips);
            else
                s = WingMachineRules.WalkAway(rnd, st, pname, "");
            var settled = new List<object>();
            var calls = new List<string>();
            if (s != null)
            {
                settled.Add(new object[] { "", s.Pid, s.Bet, s.Pay, true });
                if (s.Callout != null)
                    calls.Add("callout " + s.Callout);
                if (s.Pity)
                    calls.Add("pity " + s.Pid);
                rnd = null;
            }
            var empty = WingMachineRules.CashOut(rnd, st, pname, "");
            return new Dictionary<string, object?>
            {
                ["betting_open_before"] = openBefore,
                ["legal_play"] = WingMachineRules.Legal("play"),
                ["legal_x"] = WingMachineRules.Legal("x"),
                ["rnd_after_bet"] = afterBet,
                ["betting_open_during"] = openDuring,
                ["ret"] = ret,
                ["settled"] = settled,
                ["calls"] = calls,
                ["rnd"] = Rnd(rnd),
                ["st"] = new { bet = st.Bet, busts = st.Busts, cashouts = st.Cashouts, paid = st.Paid, rounds = st.Rounds },
                ["cash_empty"] = empty == null ? 0L : empty.Pay,
            };
        }, Tol.Exact);

        [Test]
        public void Consts() => Golden.Run("casino_wing_machine", "consts", item => new
        {
            min_bet = WingMachineRules.MinBet,
            max_bet = WingMachineRules.MaxBet,
            start_bet = WingMachineRules.StartBet,
            steps = new int[0],
            bet_min = WingMachineRules.MinBet,
            bet_max = WingMachineRules.MaxBet,
            limit = WingMachineRules.MaxBet,
            st = new { rounds = 0, bet = 0, paid = 0, cashouts = 0, busts = 0 },
        });

        static Dictionary<string, object> Rnd(WingRound? r)
        {
            var d = new Dictionary<string, object>();
            if (r == null)
                return d;
            d["pid"] = r.Pid;
            d["bet"] = r.Bet;
            d["mult"] = r.Mult;
            d["step"] = r.Step;
            return d;
        }
    }
}
