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

        /// <summary>Their own machine stood still: those inputs were never made. The count goes back to theirs, once, with one in hand, and then it's in step again.</summary>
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
                    Assert.AreEqual(tick < 200 ? made : made - 1, line.Seq, "tick " + tick);
            }
            Assert.AreEqual(ticks + 1, line.WentBack);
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

        /// <summary>A burst of a few too many, gone again within the second, costs nothing; one that stays is left out, half a second later at the latest, down to two in hand.</summary>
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
                line.Next();
                if (tick > KartInputLine.Look)
                    Assert.AreEqual(KartInputLine.InHand, line.Waiting);
            }
            Assert.AreEqual(8 - KartInputLine.InHand, line.LeftOut);
            Assert.AreEqual(0, line.Guessed);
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

        static readonly float[] Bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };

        /// <summary>A stick that isn't a number, straight from a message: no stick. The server's handling then has nothing but numbers, with the help's part of the message
        /// spoilt as well. (Before 2026-12-23 one of these threw in the server's tick.)</summary>
        [Test]
        public void NoStickThatIsNoNumber([ValueSource(nameof(Bad))] float bad, [Values(false, true)] bool helped)
        {
            var line = new KartInputLine();
            var o = In(2 | (helped ? KartHelp.Bit : 0));
            o.Raw = new System.Numerics.Vector2(bad, 0.5f);
            var p = o;
            p.Raw = new System.Numerics.Vector2(0.5f, bad);
            o.Did = p.Did = new KartHelp.Did { Steer = bad, Thr = bad, Hand = bad };
            Assert.IsTrue(line.Take(2, new[] { o, p }));
            for (int i = 0; i < 2; i++)
            {
                var got = line.Next();
                Assert.AreEqual(System.Numerics.Vector2.Zero, got.Raw);
                var inp = helped ? KartHelp.Given(new KartDriveState(30.0, KartTune.Fast), got.Raw, got.B, 0, KartTune.Fast, got.Did)
                    : KartInput.From(KartRace.CtlFrom(got.Raw, got.B, 0, KartTune.Fast));
                Assert.IsTrue(Math.Abs(inp.Steer) <= 1.0 && Math.Abs(inp.Thr) <= 1.0, inp.Steer + " " + inp.Thr);
            }
        }

        /// <summary>And a stick pushed further than it goes.</summary>
        [Test]
        public void NoStickLongerThanOne()
        {
            var line = new KartInputLine();
            line.Take(1, new[] { In(2, 50.0) });
            Assert.AreEqual(1f, line.Next().Raw.X);
        }

        /// <summary>One message with a number out of the blue: the driver's own go on counting. (All of them were old from then on, and nobody drove that kart any more.)</summary>
        [Test]
        public void OneWildNumberChangesNothing([Values(500, 1000000, 1 << 30, int.MaxValue)] int wild, [Values(0, 100)] int after)
        {
            var line = new KartInputLine();
            int made = 0;
            for (int tick = 1; tick <= 300; tick++)
            {
                if (tick == after + 1)
                    Assert.IsFalse(line.Take(wild, new[] { In(2), In(2), In(2) }));
                Assert.IsTrue(line.Take(++made, new[] { In(2, tick / 1000.0) }));
                Assert.AreEqual(tick / 1000.0, line.Next().Raw.X, 1e-6);
                Assert.AreEqual(made, line.Seq);
            }
            Assert.AreEqual(0, line.LeftOut + line.WentBack + line.Guessed);
        }

        /// <summary>After a long silence (or for somebody whose first messages were all lost) the numbers really are far on: the third in a row is believed.</summary>
        [Test]
        public void ReallyThatFarOn([Values(0, 50)] int before)
        {
            var line = new KartInputLine();
            for (int s = 1; s <= before; s++) { line.Take(s, new[] { In(2) }); line.Next(); }
            Assert.IsFalse(line.Take(5000, new[] { In(2) }));
            Assert.IsFalse(line.Take(5002, new[] { In(2) }));
            Assert.IsTrue(line.Take(5003, new[] { In(2, 0.5) }));
            Assert.AreEqual(0.5f, line.Next().Raw.X);
            Assert.AreEqual(5003, line.Seq);
        }

        /// <summary>However many come at once, the driver's own are played from the first tick on, and a good second later at most there are as few in hand as ever. (With 12 to 18 the
        /// queue pushed out the very one that was due, one a tick: not one of theirs was played any more. The PC's host stood still for 0.25 s, 2026-12-23.)</summary>
        [Test]
        public void HoweverManyComeAtOnce([Range(0, 30)] int ahead) => AtOnce(ahead);
        [Test]
        public void EvenMoreAtOnce([Values(60, 89, 90, 91, 92, 100, 300)] int ahead) => AtOnce(ahead);

        static void AtOnce(int ahead)
        {
            var line = new KartInputLine();
            int made = 0;
            void One() { made++; line.Add(made, In(2, made / 1000.0)); }
            One();
            line.Next();
            for (int i = 0; i < ahead; i++)
                One();
            for (int tick = 1; tick <= 600; tick++)
            {
                One();
                int left = line.LeftOut;
                var o = line.Next();
                Assert.AreEqual(line.Seq / 1000.0, o.Raw.X, 1e-5, "tick " + tick + ": its own stick");
                if (ahead < KartInputLine.Far)
                    Assert.LessOrEqual(line.LeftOut - left, 1, "tick " + tick + ": a few too many go one by one, half a metre each");
                if (tick > KartInputLine.Look + KartInputLine.Step * 5)
                    Assert.Less(line.Waiting, KartInputLine.Ahead, "tick " + tick);
            }
            Assert.AreEqual(0, line.Guessed);
        }

        /// <summary>Every third one late, as with pictures of uneven length: the count goes back until none is. (It only did when eight in a row were late: 7 to 18 of
        /// sixty a second were guessed on the PC, on a good connection, for good.)</summary>
        [Test]
        public void EveryThirdLate([Values(1, 2, 4)] int by, [Values(2, 3, 5)] int every)
        {
            var line = new KartInputLine();
            var due = new Queue<int>();
            int guessed = 0;
            for (int tick = 1; tick <= 900; tick++)
            {
                due.Enqueue(tick);
                if (tick % every < every - 1 || tick % (every * by) == 0)   // (now and then nothing, and then all of it)
                    while (due.Count > (tick % every == 0 ? by : 0))
                        line.Add(due.Peek(), In(2, due.Dequeue() / 1000.0));
                int g = line.Guessed;
                var o = line.Next();
                if (line.Guessed == g)
                    Assert.AreEqual(line.Seq / 1000.0, o.Raw.X, 1e-5, "tick " + tick + ": not guessed, so it's the one with that number");
                guessed = tick == 300 ? line.Guessed : guessed;
            }
            Assert.LessOrEqual(line.Guessed - guessed, 1, "after five seconds");
            Assert.Less(line.WentBack, 20);
        }

        /// <summary>The steering help let go of a slide, and that comes late, or is one of those left out: it lets go here too, once.</summary>
        [Test]
        public void LettingGoOfASlideIsNeverLost([Values("in time", "late", "late with more", "left out")] string how)
        {
            var line = new KartInputLine();
            int s = 0;
            void Come(bool letGo = false) { var o = In(2 | KartHelp.Bit); o.Did.LetGo = letGo; line.Add(++s, o); }
            for (int i = 0; i < 5; i++) { Come(); line.Next(); }
            if (how.StartsWith("late"))
                line.Next();
            if (how == "left out")
                for (int i = 0; i < 5; i++) Come();
            Come(true);
            if (how == "late with more")
                Come();
            if (how == "left out")
                for (int i = 0; i < 12; i++) Come();
            int times = 0;
            for (int i = 0; i < 60; i++)
            {
                bool now = line.Next().Did.LetGo;
                times += now ? 1 : 0;
                if (i == 0 && how != "left out")
                    Assert.IsTrue(now, "at once");
                Come();
            }
            Assert.AreEqual(1, times);
        }

        /// <summary>A machine that builds its kart anew in the middle of a race counts from 1 again: a moment later its inputs count. (They were all old, for good.)</summary>
        [Test]
        public void FromOneAgain()
        {
            var line = new KartInputLine();
            for (int s = 1; s <= 2000; s++) { line.Take(s, new[] { In(2) }); line.Next(); }
            for (int s = 1; s <= 100; s++)
            {
                Assert.AreEqual(s >= KartInputLine.Sure, line.Take(s, new[] { In(2, s / 1000.0) }));
                var o = line.Next();
                if (s > KartInputLine.Sure)
                    Assert.AreEqual(s, line.Seq);
                if (s >= KartInputLine.Sure)
                    Assert.AreEqual(s / 1000.0, o.Raw.X, 1e-6);
            }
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
