using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;

namespace SmuckoDome.Core.Tests
{
    public class LoungeLinesTests
    {
        [Test]
        public void FortyLinesInOrderAndEveryMomentHasSome()
        {
            Assert.AreEqual(Enumerable.Range(1, 40), LoungeLines.All.Select(l => l.No));
            Assert.AreEqual(40, LoungeLines.All.Select(l => l.Text).Distinct().Count());
            foreach (LoungeMoment m in Enum.GetValues(typeof(LoungeMoment)))
            {
                bool poolOnly = m == LoungeMoment.Scratch || m == LoungeMoment.EightLost, dartsOnly = m == LoungeMoment.Bust || m == LoungeMoment.Bullseye;
                Assert.AreEqual(!dartsOnly, LoungeLines.For(m, false).Count > 0, m + " at pool");
                Assert.AreEqual(!poolOnly, LoungeLines.For(m, true).Count > 0, m + " at darts");
            }
            Assert.IsFalse(LoungeLines.For(LoungeMoment.Alone, true).Any(l => l.No == 38), "no stick at the dartboard");
        }

        [Test]
        public void EveryLineThatFitsIsAsLikely()
        {
            var r = new LoungeRemarks();
            var rnd = new Random(3);
            var n = new Dictionary<int, int>();
            int said = 0;
            for (int k = 0; k < 40000; k++)
            {
                r.Tick(30);
                var l = r.Say(LoungeMoment.Loss, false, true, _ => true, rnd.NextDouble);
                if (l == null) continue;
                said++;
                n[l.No] = n.TryGetValue(l.No, out var c) ? c + 1 : 1;
            }
            Assert.AreEqual(4, n.Count);
            foreach (var kv in n)
                Assert.AreEqual(0.25, (double)kv.Value / said, 0.012, "line " + kv.Key);
        }

        [Test]
        public void SheWaitsAndOnlySaysWhatIsRecorded()
        {
            var r = new LoungeRemarks();
            Func<double> yes = () => 0.0;
            Assert.IsNull(r.Say(LoungeMoment.Scratch, false, true, _ => false, yes), "nothing recorded: nothing said");
            Assert.IsNull(r.Say(LoungeMoment.Scratch, false, false, _ => true, yes), "serving, or talking");
            var a = r.Say(LoungeMoment.Scratch, false, true, _ => true, yes);
            Assert.IsNotNull(a);
            r.Tick(19);
            Assert.IsNull(r.Say(LoungeMoment.EightLost, false, true, _ => true, yes));
            r.Tick(1.1);
            var b = r.Say(LoungeMoment.Scratch, false, true, _ => true, yes);
            Assert.AreNotEqual(a!.No, b!.No, "not the same one twice running");
            r.Tick(49);
            Assert.IsNull(r.Say(LoungeMoment.Miss, false, true, _ => true, yes), "an ordinary shot waits longer");
            r.Tick(1.1);
            Assert.IsNotNull(r.Say(LoungeMoment.Miss, false, true, _ => true, yes));
            r.Tick(30);
            Assert.IsNotNull(r.Say(LoungeMoment.Scratch, false, true, l => l.No == 6 || l.No == b.No, yes));
        }

        /// <summary>Somebody practising alone, missing nearly everything: a word now and then, not at every throw or shot.</summary>
        [TestCase(true, 4.0)]
        [TestCase(false, 14.0)]
        public void SheDoesntTalkAtEveryMove(bool darts, double every)
        {
            var r = new LoungeRemarks();
            var rnd = new Random(5);
            int moves = 0, said = 0;
            for (double t = 0; t < 3600 * 5; t += every, moves++)
            {
                r.Tick(every);
                var m = darts ? LoungeRemarks.OfDart(0.3, 0, 0.1, false, false, true, 0, rnd.NextDouble)
                    : LoungeRemarks.OfPool(new PoolGame.Result { Call = PoolCall.Miss, First = 3 }, true, false, 0, rnd.NextDouble);
                if (m is LoungeMoment at && r.Say(at, darts, true, _ => true, rnd.NextDouble) != null)
                    said++;
            }
            double secs = 3600 * 5.0 / said;
            TestContext.WriteLine((darts ? "darts" : "pool") + ": a remark every " + secs.ToString("0") + " s, one in " + ((double)moves / said).ToString("0.0") + " moves");
            Assert.Greater(secs, 50);
            Assert.Less(secs, 150);
            Assert.Greater((double)moves / said, 5);
        }

        [Test]
        public void MomentsAreWhatHappened()
        {
            Func<double> lo = () => 0.0, hi = () => 0.99;
            Assert.AreEqual(LoungeMoment.EightLost, LoungeRemarks.OfPool(new PoolGame.Result { Call = PoolCall.Lose, EightLost = true, Foul = "scratch" }, false, true, 0, lo));
            Assert.AreEqual(LoungeMoment.Scratch, LoungeRemarks.OfPool(new PoolGame.Result { Call = PoolCall.Foul, Foul = "scratch" }, false, true, 0, lo));
            Assert.AreEqual(LoungeMoment.Lucky, LoungeRemarks.OfPool(new PoolGame.Result { Call = PoolCall.Potted, Own = 1, Detours = 3 }, false, true, 0, lo));
            Assert.AreEqual(LoungeMoment.Great, LoungeRemarks.OfPool(new PoolGame.Result { Call = PoolCall.Potted, Own = 1, Long = true }, false, true, 0, lo));
            Assert.IsNull(LoungeRemarks.OfPool(new PoolGame.Result { Call = PoolCall.Potted, Own = 1 }, false, true, 0, lo), "an ordinary pot");
            Assert.AreEqual(LoungeMoment.Drunk, LoungeRemarks.OfPool(new PoolGame.Result { Call = PoolCall.Miss, First = 3 }, false, true, 60, lo));
            Assert.AreEqual(LoungeMoment.Alone, LoungeRemarks.OfPool(new PoolGame.Result { Call = PoolCall.Miss, First = 3 }, true, false, 0, lo));
            Assert.AreEqual(LoungeMoment.Miss, LoungeRemarks.OfPool(new PoolGame.Result { Call = PoolCall.Foul, Foul = "none" }, false, false, 0, hi));
            Assert.AreEqual(LoungeMoment.Bullseye, LoungeRemarks.OfDart(0, 0, 0, false, false, false, 0, lo));
            Assert.AreEqual(LoungeMoment.Bust, LoungeRemarks.OfDart(0, 0, 0, true, false, false, 0, lo));
            Assert.AreEqual(LoungeMoment.Miss, LoungeRemarks.OfDart(0.3, 0, 0.1, false, false, false, 0, lo));
            Assert.AreEqual(LoungeMoment.Great, LoungeRemarks.OfDart(0, 0.105, 0.01, false, false, false, 0, lo));
            Assert.AreEqual(LoungeMoment.Lucky, LoungeRemarks.OfDart(0, 0.105, 0.06, false, false, false, 0, lo));
            Assert.IsNull(LoungeRemarks.OfDart(0, 0.13, 0.01, false, false, false, 0, lo));
        }

        [Test]
        public void ALongStraightPotIsNoticed()
        {
            var g = new PoolGame();
            g.Start(false, 0, new Random(1).NextDouble);
            g.Break = g.InHand = false;
            for (int i = 1; i < 16; i++) g.Sim.On[i] = i == 1 || i == 9 || i == 8;
            var p = PoolTableShape.Pockets[5];
            g.Sim.Put(8, -0.4, 0.2);
            g.Sim.Put(9, -0.4, 0.4);
            g.Sim.Put(1, 0.1, -0.1);
            double dx = p.X - 0.1, dy = p.Y + 0.1, l = Math.Sqrt(dx * dx + dy * dy);
            g.Sim.Put(0, 0.1 - dx / l * 0.4, -0.1 - dy / l * 0.4);
            g.Sim.Strike(PoolShot.Unpack(new PoolShot { Dx = dx, Dy = dy, Speed = 2.5 }.Pack()));
            g.Sim.Run();
            var r = g.Judge();
            Assert.AreEqual(PoolCall.Potted, r.Call);
            Assert.IsTrue(r.Long);
            Assert.AreEqual(0, r.Detours);
        }
    }
}
