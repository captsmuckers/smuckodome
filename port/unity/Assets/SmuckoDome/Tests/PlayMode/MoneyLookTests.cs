using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using P = SmuckoDome.Core.Casino.PegdropRules;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The looks of the casino's money corner and big games: what's drawn is what the rules say.</summary>
    public class MoneyLookTests
    {
        /// <summary>PegdropLook.Fine at 120 pictures a second: never far from the table's own BallAt, touching the peg at a strike, never
        /// inside one, no jumps, and at rest in the rolled slot.</summary>
        [Test]
        public void PegBallsAreDrawnWhereTheRulesHaveThem()
        {
            double off = 0, inside = 0, jump = 0;
            int strikes = 0, touching = 0;
            for (int n = 0; n < 60; n++)
            {
                var r = P.Sim(n * 17 % 1024, n * 37 % 256, n * 977 % 65536);
                var was = PegdropLook.Fine(r.Path, r.Hits, P.DropT);
                Assert.Less((was - r.Path[0]).Length(), 0.002, "it starts at the entry");
                double end = P.DropT + r.Path.Count / 30.0;
                for (double t = P.DropT; t < end; t += 1 / 120.0)
                {
                    var p = PegdropLook.Fine(r.Path, r.Hits, t);
                    off = Math.Max(off, (p - PegdropTable.BallAt(r.Path, t)).Length());
                    jump = Math.Max(jump, (p - was).Length());
                    foreach (var g in P.Pegs())
                        inside = Math.Max(inside, P.BallR + P.PegR - (p - g).Length());
                    was = p;
                }
                foreach (float h in r.Hits)
                {
                    var p = PegdropLook.Fine(r.Path, r.Hits, P.DropT + h + P.SimDt - P.Sample * P.SimDt);
                    double d = 1e9;
                    foreach (var g in P.Pegs())
                        d = Math.Min(d, Math.Abs((p - g).Length() - P.BallR - P.PegR));
                    strikes++;
                    if (d < 0.004)
                        touching++;
                }
                Assert.AreEqual(r.Slot, P.SlotOf(PegdropLook.Fine(r.Path, r.Hits, end + 1).X));
            }
            TestContext.WriteLine($"off {off:F3} inside {inside:F3} jump {jump:F3} touching {touching}/{strikes}");
            Assert.Less(off, 0.12, "metres from BallAt");
            Assert.Less(inside, 0.001, "metres into a peg");
            Assert.Less(jump, 0.12, "metres in one picture at 120 a second");
            Assert.Greater(touching, strikes * 0.9, "strikes drawn touching");
        }
    }

    /// <summary>The photographer's hands at these games (CasinoStudioTests): drop SLOT, mark PLACE, race, wheel.</summary>
    static class MoneyStudio
    {
        public static bool Do(Casino c, string[] p)
        {
            int k = 0;
            if (p.Length > 1)
                int.TryParse(p[1], out k);
            switch (p[0])
            {
                case "drop":
                    for (int s = 0; s < 4000; s++)
                    {
                        int lu = 380 + s * 31 % 260, lv = s * 7 % 256;
                        if (P.Sim(lu, lv, s, false).Slot != k)
                            continue;
                        c.PegDrop.OnMsg("_c_drop", new List<object?> { 1L, P.Pack(k, k & 3, lu, lv, s, 0.0) });
                        break;
                    }
                    return true;
                case "mark":
                    c.PegDrop.Ppos = k;
                    return true;
                case "race":
                    c.Derby.Timer = 0.01;
                    return true;
                case "wheel":
                    c.Spin.Spin(1);
                    return true;
            }
            return false;
        }
    }
}
