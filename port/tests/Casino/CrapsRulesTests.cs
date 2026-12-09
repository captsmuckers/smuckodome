// Card L1-39 craps: scripts/lobby/casino/craps.gd rules -> port/core/Casino/CrapsRules.cs,
// against golden/casino_craps (tools/port_export/casino_craps.gd).
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class CrapsRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_craps", "consts", item => new
        {
            min_bet = CrapsRules.MinBet,
            max_bet = CrapsRules.MaxBet,
            start_bet = CrapsRules.StartBet,
            shooter_idle = CrapsRules.ShooterIdle,
            cocked = CrapsRules.Cocked,
            limit = CrapsRules.Limit,
        });

        [Test]
        public void Decide() => Golden.Run("casino_craps", "decide", item =>
        {
            var d = CrapsRules.Decide(item.In.Int("point"), item.In.Int("tot"));
            return new Dictionary<string, object> { ["point"] = d.Point, ["pass"] = d.Pass, ["dont"] = d.Dont };
        });

        [Test]
        public void Legal() => Golden.Run("casino_craps", "legal", item => new { legal = CrapsRules.Legal(item.In.Str("kind")) });

        [Test]
        public void UpFace() => Golden.Run("casino_craps", "up_face", item =>
            new { face = CrapsRules.UpFace(V(item.In.Get("x")), V(item.In.Get("y")), V(item.In.Get("z"))) });

        [Test]
        public void Bets() => Golden.Run("casino_craps", "bets", item =>
        {
            var bets = new List<CrapsBet>();
            foreach (var op in item.In.List("ops"))
                CrapsRules.OnBet(bets, op.Int(0), op.Str(1), op.Int(2));
            var mine = new List<object>();
            for (int pid = 1; pid <= 4; pid++)
                mine.Add(CrapsRules.Mine(bets, pid));
            return new { bets = Rows(bets), totals = CrapsRules.BetTotals(bets), mine };
        });

        [Test]
        public void Rolls() => Golden.Run("casino_craps", "rolls", item =>
        {
            var s = item.In.Get("start");
            var t = new CrapsTable { Point = s.Int("point"), Shooter = s.Int("shooter"), LastRolls = s.IntList("last") };
            foreach (var b in s.List("bets"))
                t.Bets.Add(new CrapsBet { Pid = b.Int(0), Kind = b.Str(1), Amt = b.Int(2) });
            var steps = new List<object>();
            foreach (var r in item.In.List("rolls"))
            {
                int by = r.Int(0);
                var settles = new List<object>();
                foreach (var x in CrapsRules.Rolled(t, by, "P" + by, r.Int(1), r.Int(2)))
                    settles.Add(new object[] { x.Pid, x.Amt, x.Pay, x.Flag });
                steps.Add(new
                {
                    point = t.Point,
                    msg = t.Msg,
                    led = t.Led,
                    last = new List<int>(t.LastRolls),
                    shooter = t.Shooter,
                    settles,
                    bets = Rows(t.Bets),
                });
            }
            var totals = new List<int>();
            for (int tot = 2; tot <= 12; tot++)
                totals.Add(t.Totals.Get(tot, 0));
            return new { steps, totals, rolls = t.Rolls };
        });

        static Vector3 V(JsonElement e) => new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());

        static List<object> Rows(List<CrapsBet> bets)
        {
            var o = new List<object>();
            foreach (var b in bets)
                o.Add(new object[] { b.Pid, b.Kind, b.Amt });
            return o;
        }
    }
}
