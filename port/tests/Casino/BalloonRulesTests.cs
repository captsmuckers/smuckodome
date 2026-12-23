// Card L1-39 balloon: scripts/lobby/casino/balloon.gd rules -> port/core/Casino/BalloonRules.cs,
// against golden/casino_balloon (tools/port_export/casino_balloon.gd).
using System.Collections.Generic;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BalloonRulesTests
    {
        [Test]
        public void Curve() => Golden.Run("casino_balloon", "curve", item =>
        {
            double x = item.In.Double("x");
            return item.In.Str("f") == "mult_at" ? BalloonRules.MultAt(x) : BalloonRules.PopPoint(x);
        }, Tol.Exact);

        [Test]
        public void Pay() => Golden.Run("casino_balloon", "pay", item => BalloonRules.PayOf(item.In.Int("bet"), item.In.Double("m")));

        [Test]
        public void Lab() => Golden.Run("casino_balloon", "lab", item =>
        {
            var r = BalloonRules.LabRtp(item.In.Int("n"), item.In.Long("seed"));
            return new { rounds = r.Rounds, rtp = r.Rtp, won = r.Won, instant = r.Instant };
        }, Tol.Exact);

        [Test]
        public void Start() => Golden.Run("casino_balloon", "start", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var t = new BalloonTable { Phase = "bets", TUp = 3.0, ForcePop = item.In.Double("force_pop") };
            BalloonRules.Start(t, rng);
            return new { phase = t.Phase, t_up = t.TUp, pop_at = t.PopAt, force_pop = t.ForcePop, state = rng.State };
        }, Tol.Exact);

        [Test]
        public void Buttons() => Golden.Run("casino_balloon", "buttons", item =>
        {
            if (item.In.Str("f") == "split")
            {
                var sp = BalloonRules.Split(item.In.Str("bid"));
                return (object)new object[] { sp.Station, sp.Key };
            }
            var t = Table(item.In.Get("state"));
            var enabled = new List<List<bool>>();
            foreach (int pid in item.In.IntList("pids"))
            {
                var row = new List<bool>();
                foreach (string bid in item.In.StrList("bids"))
                    row.Add(BalloonRules.ButtonEnabled(t, pid, bid));
                enabled.Add(row);
            }
            var owner = new List<int>();
            foreach (string pl in item.In.StrList("places"))
                owner.Add(BalloonRules.OwnerOf(t, pl));
            return new { open = BalloonRules.BettingOpen(t), enabled, owner };
        });

        [Test]
        public void Cash() => Golden.Run("casino_balloon", "cash", item =>
        {
            var s = item.In.Get("state");
            var t = Table(s);
            t.TUp = item.In.Double("t_up");
            t.PopAt = item.In.Double("pop_at");
            int pid = item.In.Int("pid");
            int pay = BalloonRules.CashOut(t, pid, "P" + pid, out bool settled, out string? callout);
            var settles = new List<object>();
            if (settled)
                settles.Add(new object[] { "balloon", pid, t.Bets[pid].Bet, pay, true });
            var callouts = new List<string>();
            if (callout != null)
                callouts.Add(callout);
            var outs = new List<double>();
            foreach (var b in s.List("bets"))
                outs.Add(t.Bets[b.Int(0)].Out);
            return new { pay, outs, settles, callouts };
        }, Tol.Exact, names: Renamed.Casino);

        static BalloonTable Table(JsonElement s)
        {
            var t = new BalloonTable { Phase = s.Str("phase"), SeatOf = s.IntList("seat_of").ToArray() };
            foreach (var b in s.List("bets"))
                t.Bets[b.Int(0)] = new BalloonBet { Bet = b.Int(1), St = b.Int(2), Out = b.Double(3) };
            return t;
        }
    }
}
