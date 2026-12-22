using System;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;

namespace SmuckoDome.Core.Tests
{
    public class DartsTests
    {
        [Test]
        public void TheBoardIsTheBoard()
        {
            Assert.AreEqual(50, DartBoard.Points(0, 0));
            Assert.AreEqual(25, DartBoard.Points(0.01, 0));
            Assert.AreEqual(20, DartBoard.Points(0, 0.13));
            Assert.AreEqual(60, DartBoard.Points(0, 0.103));
            Assert.AreEqual(40, DartBoard.Points(0, 0.166));
            Assert.AreEqual(0, DartBoard.Points(0, 0.18));
            Assert.AreEqual(6, DartBoard.Points(0.13, 0), "6 on the right");
            Assert.AreEqual(11, DartBoard.Points(-0.13, 0), "11 on the left");
            Assert.AreEqual(3, DartBoard.Points(0, -0.13));
            Assert.AreEqual((1, 1), DartBoard.At(0.13 * Math.Sin(Math.PI / 10), 0.13 * Math.Cos(Math.PI / 10)));
            foreach (int n in DartBoard.Ring)
                foreach (int t in new[] { 1, 2, 3 })
                {
                    var (x, y) = DartBoard.Bed(n, t);
                    Assert.AreEqual((n, t), DartBoard.At(x, y));
                }
            Assert.AreEqual(210, DartBoard.Ring.Sum());
        }

        /// <summary>A player at this buzz throws at a bed n times. Careful: holds their breath and lets go as the hand crosses the aim, as well as
        /// people time things (some 60 ms off). Careless: whenever.</summary>
        static (double Bed, double Number, double Off) Throws(double buzz, bool careful, int number, int times, int n = 4000)
        {
            var r = new Random(5);
            var g = DartHand.Gauss(r.NextDouble);
            var (ax, ay) = DartBoard.Bed(number, times);
            int bed = 0, num = 0;
            double off = 0;
            for (int k = 0; k < n; k++)
            {
                int seed = r.Next();
                double t0 = 1 + r.NextDouble() * 3;
                var d = new DartThrow { AimX = ax, AimY = ay, BreathFrom = careful ? t0 : -1, BreathTo = -1 };
                double best = 9, at = t0 + 0.7;
                if (careful)
                {
                    for (double t = t0 + 0.55; t < t0 + 2.4; t += 0.02)
                    {
                        var (sx, sy) = DartHand.Sway(seed, t, buzz, d.BreathFrom);
                        double m = Math.Sqrt(sx * sx + sy * sy);
                        if (m < best) { best = m; at = t; }
                    }
                    at += g() * 0.06;
                    d.Release = at;
                    d.Press = at - 0.7 + g() * 0.08;
                }
                else
                {
                    d.Release = at;
                    d.Press = at - (0.35 + r.NextDouble() * 0.8);
                }
                var (x, y) = DartHand.Land(d, seed, buzz, g);
                var hit = DartBoard.At(x, y);
                bed += hit == (number, times) ? 1 : 0;
                num += hit.Number == number ? 1 : 0;
                off += Math.Sqrt((x - ax) * (x - ax) + (y - ay) * (y - ay));
            }
            return ((double)bed / n, (double)num / n, off / n);
        }

        [Test]
        public void ASoberCarefulHandIsAPubPlayers()
        {
            var t20 = Throws(0, true, 20, 3);
            var bull = Throws(0, true, 25, 2);
            TestContext.WriteLine("sober careful: T20 " + t20 + " bull " + bull + " careless " + Throws(0, false, 20, 3));
            Assert.That(t20.Bed, Is.InRange(0.12, 0.32), "the treble");
            Assert.That(t20.Number, Is.InRange(0.65, 0.95), "a 20 of some sort");
            Assert.That(bull.Bed, Is.InRange(0.08, 0.28), "the bull");
        }

        [Test]
        public void EveryDrinkMakesItWorse()
        {
            double last = 0;
            foreach (double b in new[] { 0.0, 20, 45, 70, 90 })   // (sober, TIPSY, BUZZED, WASTED, LEGLESS)
            {
                var c = Throws(b, true, 20, 3);
                var w = Throws(b, false, 20, 3);
                TestContext.WriteLine("buzz " + b + ": careful " + c + "  careless " + w);
                Assert.Greater(c.Off, last, "at " + b);
                Assert.Greater(w.Off, c.Off, "careless is worse at " + b);
                last = c.Off;
            }
            Assert.Less(Throws(90, false, 20, 3).Number, 0.35);
        }

        [Test]
        public void TheBreathStillsItThenRunsOut()
        {
            Assert.AreEqual(1, DartHand.Still(5, -1, -1));
            Assert.AreEqual(0.3, DartHand.Still(1.5, 1, -1), 1e-9);
            Assert.Greater(DartHand.Still(1 + DartHand.Breath + 0.5, 1, -1), 1.3, "too long");
            Assert.AreEqual(1, DartHand.Still(9, 1, -1), 1e-6);
            Assert.AreEqual(1, DartHand.Still(3, 1, 2), 1e-6, "let out in time: no harm");
            Assert.Less(DartHand.Still(1 + DartHand.Breath + 60, 1, 1e9), 1.01, "holding it for ever helps nobody");
            for (double t = 0; t < 8; t += 0.01)   // (nothing jumps)
                Assert.Less(Math.Abs(DartHand.Still(t + 0.01, 1, -1) - DartHand.Still(t, 1, -1)), 0.06);
        }

        [Test]
        public void TimingMatters()
        {
            Assert.AreEqual(0, DartHand.Timing(0.7).Bad);
            Assert.Greater(DartHand.Timing(0.1).Bad, 0.7);
            Assert.IsTrue(DartHand.Timing(0.1).Early);
            Assert.Greater(DartHand.Timing(2.5).Bad, 0.9);
        }

        [Test]
        public void StraightInStraightOut()
        {
            var g = new DartsGame();
            g.Start(false, 1);
            Assert.AreEqual(1, g.Turn);
            foreach (int p in new[] { 60, 60, 60 }) Assert.IsTrue(g.Score(p));
            Assert.IsTrue(g.Over);
            Assert.IsFalse(g.Score(20), "three darts");
            Assert.AreEqual(121, g.Left[1]);
            g.Next();
            Assert.AreEqual(0, g.Turn);
            g.Score(0); g.Score(0); g.Score(0); g.Next();
            g.Score(60); g.Score(60);
            Assert.AreEqual(1, g.Left[1]);
            g.Score(5);
            Assert.IsTrue(g.Bust && g.Over);
            Assert.AreEqual(121, g.Left[1], "a bust: the turn never was");
            g.Next();
            Assert.AreEqual(301, g.Left[0]);
            g.Score(1); g.Score(1); g.Score(1); g.Next();
            g.Score(60); g.Score(57); g.Score(4);
            Assert.AreEqual(1, g.Winner, "exactly nothing left, on any bed");
            Assert.AreEqual(9, g.Thrown[1]);
            Assert.IsFalse(g.Score(1));
        }

        [Test]
        public void BustOnTheFirstDartEndsTheTurn()
        {
            var g = new DartsGame();
            g.Start(true, 0);
            g.Left[0] = g.TurnFrom = 3;
            g.Score(20);
            Assert.IsTrue(g.Over && g.Bust);
            Assert.AreEqual(3, g.Left[0]);
            g.Next();
            Assert.AreEqual(0, g.Turn, "alone: me again");
            g.Score(3);
            Assert.AreEqual(0, g.Winner);
        }

        [Test]
        public void TheClockLosesADartNotTheGame()
        {
            var g = new DartsGame();
            g.Start(false, 0);
            Assert.IsFalse(g.TickClock(29));
            Assert.IsTrue(g.TickClock(2));
            Assert.AreEqual(1, g.Dart);
            Assert.AreEqual(301, g.Left[0]);
            g.Start(true, 0);
            Assert.IsFalse(g.TickClock(1000));
        }

        [Test]
        public void StateTravels()
        {
            var g = new DartsGame();
            g.Start(false, 1);
            g.Score(60); g.Score(7);
            var h = new DartsGame();
            h.Unpack(g.Pack());
            Assert.AreEqual(g.Pack(), h.Pack());
        }
    }
}
