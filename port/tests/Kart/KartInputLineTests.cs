// Port-only: a joined driver's numbered inputs on the server (core/Kart/KartInputLine.cs).
using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartInputLineTests
    {
        static KartInputLine.One In(int b, double x = 0.0) => new KartInputLine.One { B = b, Raw = new System.Numerics.Vector2((float)x, 0f) };

        /// <summary>The server plays 1200 ticks; the driver's inputs come `lag` ticks after they were made, those in a gap all at its end. For every tick: the number it counted
        /// and the stick it played. Steps and numbers never part.</summary>
        [Test]
        public void AGapCostsNoStep([Values(1, 2, 3, 5, 8, 12)] int gap, [Values(0, 1, 2)] int inHand)
        {
            var line = new KartInputLine();
            const int lag = 7;
            for (int s = 1; s <= 3 + inHand; s++)
                line.Add(s, In(2, Math.Sin(s * 0.02)));
            line.Follow(inHand);
            Assert.AreEqual(Math.Sin((3 + inHand) * 0.02), line.Latest.Raw.X, 1e-6);
            int first = line.Seq, steps = 0, made = 3 + inHand;
            var wait = new Queue<int>();
            for (int tick = 1; tick <= 1200; tick++)
            {
                made++;
                wait.Enqueue(made);
                bool hole = tick % 200 >= 100 && tick % 200 < 100 + gap;
                while (!hole && wait.Count > 0)
                    line.Add(wait.Peek(), In(2, Math.Sin(wait.Dequeue() * 0.02)));
                var o = line.Next();
                steps++;
                Assert.AreEqual(steps, line.Seq - first, "tick " + tick + ": as many steps as the number says");
                Assert.AreEqual(Math.Sin(line.Seq * 0.02), o.Raw.X, 0.02 * (gap + 1) + 0.01, "tick " + tick + ": nearly the stick of that number");
            }
            Assert.AreEqual(0, line.LeftOut);
            Assert.AreEqual(0, line.WentBack);
            Assert.AreEqual(6 * Math.Max(0, gap - inHand), line.Guessed);
        }

        /// <summary>Their own machine stood still: those inputs were never made. The count goes back to theirs, once, and then it's in step again.</summary>
        [Test]
        public void TheirMachineStoodStill([Values(3, 6, 20)] int ticks)
        {
            var line = new KartInputLine();
            int made = 0;
            for (int tick = 1; tick <= 600; tick++)
            {
                if (tick < 200 || tick >= 200 + ticks)
                    line.Add(++made, In(2));
                line.Next();
                if (tick < 200 || tick > 215 + ticks)
                    Assert.AreEqual(made, line.Seq, "tick " + tick);
            }
            Assert.AreEqual(ticks, line.WentBack);
        }

        /// <summary>Somebody who sends more than one a tick, or holds them back and sends them all at once, gets no more steps than there are ticks, and what's too much is
        /// left out.</summary>
        [Test]
        public void NobodyGainsTime()
        {
            var line = new KartInputLine();
            int made = 0, steps = 0;
            for (int tick = 1; tick <= 300; tick++)
            {
                line.Add(++made, In(2));
                line.Add(++made, In(2));
                line.Next();
                steps++;
                Assert.LessOrEqual(line.Waiting, KartInputLine.Most);
            }
            Assert.AreEqual(300, steps);
            Assert.Greater(line.LeftOut, 250);
        }

        /// <summary>A burst of a few too many, gone again within the second, costs nothing; one that stays is worked off one a second, down to a few in hand.</summary>
        [Test]
        public void ABurstCostsNothing()
        {
            var line = new KartInputLine();
            int made = 0;
            for (int tick = 1; tick <= 600; tick++)
            {
                int n = tick % 50 == 10 ? 6 : tick % 50 > 10 && tick % 50 <= 15 ? 0 : 1;
                for (int i = 0; i < n; i++)
                    line.Add(++made, In(2));
                line.Next();
                Assert.AreEqual(tick, line.Seq);
            }
            Assert.AreEqual(0, line.LeftOut + line.WentBack + line.Guessed);
            for (int i = 0; i < 8; i++)
                line.Add(++made, In(2));
            for (int tick = 1; tick <= 600; tick++)
            {
                line.Add(++made, In(2));
                int before = line.LeftOut;
                line.Next();
                Assert.LessOrEqual(line.LeftOut - before, 1);
            }
            Assert.Less(line.Waiting, KartInputLine.Ahead);
            Assert.AreEqual(5, line.LeftOut);
        }

        /// <summary>Nothing for so long that the server stopped counting: it begins again with the newest, not with a heap to work off.</summary>
        [Test]
        public void ALongSilence()
        {
            var line = new KartInputLine();
            line.Add(1, In(2)); line.Next();
            for (int s = 40; s <= 48; s++) line.Add(s, In(2));
            line.Next();
            Assert.AreEqual(46, line.Seq);
            Assert.AreEqual(KartInputLine.InHand, line.Waiting);
        }

        /// <summary>The drift button touched and let go again in a gap: it counts, for one tick. Held on from there: pressed once.</summary>
        [Test]
        public void ATapInAGapCounts()
        {
            var line = new KartInputLine();
            for (int s = 1; s <= 5; s++) { line.Add(s, In(2)); line.Next(); }
            for (int i = 0; i < 4; i++) line.Next();   // (6 to 9 are late)
            foreach (var (s, b) in new[] { (6, 2), (7, 2 | 16), (8, 2 | 16), (9, 2), (10, 2) }) line.Add(s, In(b));
            Assert.AreEqual(2 | 16, line.Next().B);
            Assert.AreEqual(10, line.Seq);
            line.Add(11, In(2));
            Assert.AreEqual(2, line.Next().B);
        }

        /// <summary>The drift button let go for a moment and held again, all of it in a gap: let go for one tick, then pressed again. (Left out until 2026-12-22: the
        /// server's kart went on in the old drift, the driver's had its boost and was in the next, the other way round.)</summary>
        [Test]
        public void LettingGoInAGapCounts()
        {
            var line = new KartInputLine();
            for (int s = 1; s <= 5; s++) { line.Add(s, In(2 | 16)); line.Next(); }
            for (int i = 0; i < 4; i++) Assert.AreEqual(2 | 16, line.Next().B);
            foreach (var (s, b) in new[] { (6, 2 | 16), (7, 2), (8, 2 | 16), (9, 2 | 16), (10, 2 | 16), (11, 2 | 16) }) line.Add(s, In(b));
            Assert.AreEqual(2, line.Next().B);
            Assert.AreEqual(2 | 16, line.Next().B);
            Assert.AreEqual(11, line.Seq);
        }

        /// <summary>One lost for good: guessed, and the next is played as itself.</summary>
        [Test]
        public void OneLost()
        {
            var line = new KartInputLine();
            line.Add(1, In(2, 0.1)); line.Next();
            line.Add(3, In(2, 0.3));
            Assert.AreEqual(0.1f, line.Next().Raw.X);
            Assert.AreEqual(2, line.Seq);
            Assert.AreEqual(0.3f, line.Next().Raw.X);
            Assert.AreEqual(3, line.Seq);
        }
    }
}
