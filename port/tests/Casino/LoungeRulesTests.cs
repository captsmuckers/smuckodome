// Card L1-39 lounge: scripts/lobby/casino/lounge.gd rules -> port/core/Casino/LoungeRules.cs,
// against golden/casino_lounge (tools/port_export/casino_lounge.gd).
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class LoungeRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_lounge", "consts", item =>
        {
            var seats = new List<object>();
            foreach (var s in LoungeRules.Seats())
                seats.Add(new object[] { s.Kind, s.Yaw, s.H });
            return new
            {
                sit_up = LoungeRules.SitUp,
                sit_back = LoungeRules.SitBack,
                stand_out = LoungeRules.StandOut,
                seat_h = new[] { LoungeRules.SeatH("stool"), LoungeRules.SeatH("club"), LoungeRules.SeatH("booth") },
                juke_gap = LoungeRules.JukeGap,
                seats,
                seat_count = LoungeRules.SeatCount(),
            };
        }, Tol.Exact);

        [Test]
        public void Look() => Golden.Run("casino_lounge", "look", item =>
        {
            var a = item.In.Get("from");
            var b = item.In.Get("to");
            var from = new Vector3((float)a[0].GetDouble(), (float)a[1].GetDouble(), (float)a[2].GetDouble());
            var to = new Vector3((float)b[0].GetDouble(), (float)b[1].GetDouble(), (float)b[2].GetDouble());
            return new { yaw = LoungeRules.Look(from, to) };
        }, Tol.Exact);

        [Test]
        public void Juke() => Golden.Run("casino_lounge", "juke", item =>
        {
            double cd = 0.0;
            var steps = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                string r = "";
                if (op.Str(0) == "next")
                    r = LoungeRules.NextSong(ref cd);
                else
                    cd = LoungeRules.JukeTick(cd, op.Double(1));
                steps.Add(new object[] { r, cd });
            }
            return new { steps };
        }, Tol.Exact);

        [Test]
        public void Sit() => Golden.Run("casino_lounge", "sit", item =>
        {
            double syncT = 0.0;
            int busy = item.In.Int("busy");
            string r = LoungeRules.SitDown(item.In.Int("i"), item.In.Str("seated"), item.In.Bool("taken") && item.In.Int("i") >= 0,
                busy == 1 || busy == 2, item.In.Bool("sit_ok"), out bool moved, ref syncT);
            return new { r, moved, sync_t = syncT };
        });
    }
}
