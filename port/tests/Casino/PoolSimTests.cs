using System;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Casino;

namespace SmuckoDome.Core.Tests
{
    public class PoolSimTests
    {
        const double R = PoolTableShape.R;

        static Func<double> Rnd(int seed) { var r = new Random(seed); return r.NextDouble; }

        static PoolSim Table(params (int Ball, double X, double Y)[] at)
        {
            var s = new PoolSim();
            s.Clear();
            foreach (var (b, x, y) in at)
                s.Put(b, x, y);
            return s;
        }

        static PoolShot Shot(double dx, double dy, double speed, double side = 0, double up = 0) =>
            PoolShot.Unpack(new PoolShot { Dx = dx, Dy = dy, Speed = speed, Side = side, Up = up }.Pack());

        [Test]
        public void StraightShotGoesIn()
        {
            // the object ball on the line from the head spot into a foot corner
            var p = PoolTableShape.Pockets[5];
            var s = Table((0, 0.05, 0.1), (3, 0.05 + (p.X - 0.05) * 0.5, 0.1 + (p.Y - 0.1) * 0.5));
            s.Strike(Shot(p.X - 0.05, p.Y - 0.1, 2.0));
            s.Run();
            Assert.IsFalse(s.On[3], "potted");
            Assert.IsTrue(s.Events.Any(e => e.Kind == PoolEv.Pot && e.A == 3 && e.B == 5));
        }

        [Test]
        public void StunStopsFollowRollsOnDrawComesBack()
        {
            double After(double up)
            {
                var s = Table((0, 0, -0.3), (1, 0, 0.0));
                s.Strike(Shot(0, 1, 2.2, 0, up));
                while (s.Step() && !s.Events.Any(e => e.Kind == PoolEv.Cushion)) { }
                return s.Y[0];
            }
            double contact = -2 * R, stun = After(-0.08), follow = After(0.4), draw = After(-0.45);
            Assert.AreEqual(contact, stun, 0.06, "stun: near enough dead");
            Assert.Greater(follow, contact + 0.15, "follow");
            Assert.Less(draw, contact - 0.15, "draw");
        }

        [Test]
        public void SideTurnsTheBallOffACushion()
        {
            double X(double side)
            {
                var s = Table((0, 0, 0.3));
                s.Strike(Shot(0, 1, 2.0, side));
                s.Run();
                return s.X[0];
            }
            Assert.AreEqual(0, X(0), 1e-6);
            Assert.AreEqual(X(0.4), -X(-0.4), 1e-6, "the same both ways");
            // sim +x is the right hand looking along +y: right side takes it to the right off the far cushion
            Assert.Greater(X(0.4), 0.05);
        }

        [Test]
        public void HalfBallCutLeavesNearThirtyDegrees()
        {
            var s = Table((0, 0, -0.5), (1, R, 0.0));
            s.Strike(Shot(0, 1, 1.5));
            while (s.Step() && s.Events.Count == 0) { }
            double a = Math.Atan2(s.Vx[1], s.Vy[1]) * 180 / Math.PI;
            Assert.AreEqual(30, a, 3.5, "the object ball along the line of the middles, a little throw");
            Assert.AreEqual(1.0, s.Vx[0] * s.Vx[1] + s.Vy[0] * s.Vy[1] < 0.15 ? 1.0 : 0.0, "the two part at nearly a right angle");
        }

        [Test]
        public void ARolledBallRunsAboutAsFarAsOnRealCloth()
        {
            // lag speed: up and back is about 2 table lengths; a 1 m/s roll goes v²/(2 mu g) = 4.6 m without cushions
            var s = Table((0, 0, -0.9));
            s.Strike(Shot(0, 1, 1.9));
            s.Run();
            int rails = s.Events.Count(e => e.Kind == PoolEv.Cushion);
            Assert.That(rails, Is.InRange(1, 3));
            Assert.That(s.Steps * PoolSim.Dt, Is.InRange(3.0, 12.0));
        }

        [Test]
        public void BreakSpreadsTheRackAndNothingBreaksTheTable()
        {
            int potted = 0;
            for (int seed = 0; seed < 60; seed++)
            {
                var s = new PoolSim();
                s.Rack(Rnd(seed));
                var bx = (double[])s.X.Clone();
                var by = (double[])s.Y.Clone();
                var r = new Random(seed + 1000);
                s.Strike(Shot((r.NextDouble() - 0.5) * 0.04, 1, 6.5 + r.NextDouble() * 1.5, 0, r.NextDouble() * 0.2 - 0.1));
                Check(s, "break " + seed);
                potted += s.Events.Count(e => e.Kind == PoolEv.Pot && e.A != 0);
                Assert.Greater(Enumerable.Range(1, 15).Count(i => !s.On[i] || Math.Abs(s.X[i] - bx[i]) + Math.Abs(s.Y[i] - by[i]) > 0.1), 6, "spread " + seed);
            }
            Assert.That(potted / 60.0, Is.InRange(0.2, 2.5), "balls a break");
        }

        /// <summary>Runs the shot a step at a time: energy only falls, no ball leaves the cloth or sinks into another.</summary>
        static void Check(PoolSim s, string what)
        {
            double e = s.Energy();
            while (true)
            {
                bool go = s.Step();
                double n = s.Energy();
                if (n > e * (1 + 1e-9) + 1e-12)
                    Assert.Fail(what + ": energy up " + e + " -> " + n + " at " + s.Steps);
                e = n;
                for (int i = 0; i < 16; i++)
                {
                    if (!s.On[i]) continue;
                    if (Math.Abs(s.X[i]) > PoolTableShape.HalfW + 0.04 || Math.Abs(s.Y[i]) > PoolTableShape.HalfL + 0.04 || double.IsNaN(s.X[i]))
                        Assert.Fail(what + ": ball " + i + " off the table at " + s.X[i] + "," + s.Y[i]);
                    for (int j = i + 1; j < 16; j++)
                        if (s.On[j] && Math.Sqrt((s.X[i] - s.X[j]) * (s.X[i] - s.X[j]) + (s.Y[i] - s.Y[j]) * (s.Y[i] - s.Y[j])) < 2 * R - 2e-6)
                            Assert.Fail(what + ": " + i + " in " + j + " at " + s.Steps);
                }
                if (!go) break;
            }
            Assert.Less(s.Steps, PoolSim.MaxSteps, what + ": it ends by itself");
            for (int i = 0; i < 16; i++)
                if (s.On[i])
                    Assert.IsTrue(PoolTableShape.OnCloth(s.X[i], s.Y[i]) || NearPocket(s.X[i], s.Y[i]), what + ": rests on the cloth " + s.X[i] + "," + s.Y[i]);
        }

        static bool NearPocket(double x, double y) => PoolTableShape.Pockets.Any(p => Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y)) < 0.13);

        [Test]
        public void AThousandRandomShotsKeepTheLaws()
        {
            for (int seed = 0; seed < 25; seed++)
            {
                var r = new Random(seed);
                var s = new PoolSim();
                s.Rack(r.NextDouble);
                for (int k = 0; k < 40; k++)
                {
                    if (!s.On[0]) { var (x, y) = s.Nearest(0, 0, PoolTableShape.Head); s.Put(0, x, y); }
                    double a = r.NextDouble() * Math.PI * 2;
                    s.Strike(Shot(Math.Cos(a), Math.Sin(a), 0.1 + r.NextDouble() * 7.9, r.NextDouble() - 0.5, r.NextDouble() - 0.5));
                    Check(s, seed + "/" + k);
                }
            }
        }

        [Test]
        public void TheSameShotComesOutTheSameEverywhere()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var a = new PoolSim();
                a.Rack(Rnd(seed));
                var b = new PoolSim();   // (the other end: from the wire)
                for (int k = 0; k < 6; k++)
                {
                    b.Unpack(a.Pack());
                    Assert.AreEqual(a.Hash(), b.Hash());
                    var r = new Random(seed * 100 + k);
                    var wire = new PoolShot { Dx = r.NextDouble() - 0.5, Dy = 1, Speed = 1 + r.NextDouble() * 7, Side = r.NextDouble() - 0.5, Up = r.NextDouble() - 0.5 }.Pack();
                    a.Unpack(a.Pack());
                    a.Strike(PoolShot.Unpack(wire));
                    b.Strike(PoolShot.Unpack(wire));
                    a.Run();
                    int n = 0;
                    while (b.Step()) n++;   // (a step at a time, as a client plays it)
                    Assert.AreEqual(a.Hash(), b.Hash(), "shot " + seed + "/" + k);
                    Assert.AreEqual(a.Events.Count, b.Events.Count);
                    if (!a.On[0]) { var (x, y) = a.Nearest(0, 0, PoolTableShape.Head); a.Put(0, x, y); }
                }
            }
        }

        [Test]
        public void AKnownBreakKeepsItsResult()
        {
            // (a changed number here means old and new builds would disagree about a shot: bump the protocol if you mean it)
            var s = new PoolSim();
            uint x = 12345;
            s.Rack(() => { x = x * 1664525 + 1013904223; return (x >> 8) / 16777216.0; });
            s.Strike(Shot(0.01, 1, 7.5));
            s.Run();
            TestContext.WriteLine("hash " + s.Hash() + " steps " + s.Steps);
            Assert.AreEqual(Known, s.Hash());
        }
        const long Known = 3276380338333148478;

        [Test]
        public void NonsenseShotsAreMadeLegal()
        {
            var s = PoolShot.Unpack(new long[] { 0, 0, long.MaxValue / 2, 1000000, -1000000 });
            Assert.AreEqual(PoolShot.MaxSpeed, s.Speed);
            Assert.AreEqual(PoolShot.MaxOff, Math.Sqrt(s.Side * s.Side + s.Up * s.Up), 1e-9);
            Assert.AreEqual(1, s.Dy);
            Assert.DoesNotThrow(() => new PoolShot { Dx = double.NaN, Dy = double.PositiveInfinity, Speed = double.NaN }.Pack());
        }

        [Test]
        public void AimLineFindsTheBallAndTheCushion()
        {
            var s = Table((0, 0, 0), (5, 0.01, 0.5));
            var (b, x, y) = s.FirstAlong(0, 1);
            Assert.AreEqual(5, b);
            Assert.AreEqual(2 * R, Math.Sqrt((x - 0.01) * (x - 0.01) + (y - 0.5) * (y - 0.5)), 1e-6);
            Assert.AreEqual(-1, s.FirstAlong(1, 0).Ball);
        }
    }

    public class PoolGameTests
    {
        static PoolGame Game(bool alone = false)
        {
            var g = new PoolGame();
            g.Start(alone, 0, new Random(1).NextDouble);
            g.Break = false;
            g.InHand = false;
            return g;
        }

        /// <summary>A shot that "happened": the balls that dropped, the first ball met.</summary>
        static PoolGame.Result Play(PoolGame g, int first, params int[] pots)
        {
            g.Sim.Events.Clear();
            if (first > 0)
                g.Sim.Events.Add(new PoolSim.Event { Step = 1, Kind = PoolEv.Ball, A = 0, B = first, V = 1 });
            foreach (int b in pots)
            {
                g.Sim.Events.Add(new PoolSim.Event { Step = 9, Kind = PoolEv.Pot, A = b, B = 1, V = 1 });
                g.Sim.On[b] = false;
            }
            return g.Judge();
        }

        static void Off(PoolGame g, params int[] balls) { foreach (int b in balls) g.Sim.On[b] = false; }

        [Test]
        public void RackIsLegal()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                var g = new PoolGame();
                g.Start(false, 1, new Random(seed).NextDouble);
                Assert.AreEqual(1, g.Turn);
                Assert.AreEqual(15, Enumerable.Range(1, 15).Count(i => g.Sim.On[i]));
                double maxY = Enumerable.Range(1, 15).Max(i => g.Sim.Y[i]);
                var back = Enumerable.Range(1, 15).Where(i => g.Sim.Y[i] > maxY - 0.01).OrderBy(i => g.Sim.X[i]).ToList();
                Assert.AreEqual(5, back.Count);
                Assert.AreNotEqual(PoolGame.KindOf(back[0]), PoolGame.KindOf(back[4]), "a solid and a stripe in the corners");
                Assert.IsTrue(g.InHand);
                Assert.IsTrue(g.Place(0.1, PoolTableShape.Head - 0.1));
                Assert.IsFalse(g.Place(0.1, PoolTableShape.Head + 0.1), "behind the head string for the break");
                Assert.IsFalse(g.Place(5, 0));
            }
        }

        [Test]
        public void OpenTableThenGroups()
        {
            var g = Game();
            var r = Play(g, 9, 9);
            Assert.AreEqual(PoolCall.Potted, r.Call);
            Assert.AreEqual(0, g.Turn);
            Assert.AreEqual(2, g.GroupOf(0));
            Assert.AreEqual(1, g.GroupOf(1));
            r = Play(g, 10);
            Assert.AreEqual(PoolCall.Miss, r.Call);
            Assert.AreEqual(1, g.Turn);
            Assert.IsFalse(g.InHand);
            r = Play(g, 1, 11);   // (the other's ball down: no go on)
            Assert.AreEqual(PoolCall.Miss, r.Call);
            Assert.AreEqual(0, g.Turn);
        }

        [Test]
        public void FoulsGiveBallInHand()
        {
            var g = Game();
            var r = Play(g, 0);
            Assert.AreEqual("none", r.Foul);
            Assert.IsTrue(g.InHand);
            Assert.AreEqual(1, g.Turn);
            r = Play(g, 8);
            Assert.AreEqual("wrong", r.Foul, "the 8 first on an open table");
            r = Play(g, 3, 3, 0);
            Assert.AreEqual("scratch", r.Foul);
            Assert.AreEqual(0, g.Group0, "a foul gives nobody a group");
            Assert.IsTrue(g.Sim.On[0]);
            Assert.IsTrue(g.InHand);
            Assert.IsTrue(g.Place(0.2, 0.4), "anywhere on the table");
            g.Group0 = 1;
            g.Turn = 0;
            r = Play(g, 12);
            Assert.AreEqual("wrong", r.Foul);
        }

        [Test]
        public void EightEarlyLosesLastWins()
        {
            var g = Game();
            g.Group0 = 1;
            var r = Play(g, 1, 8);
            Assert.AreEqual(PoolCall.Lose, r.Call);
            Assert.IsTrue(r.EightLost);
            Assert.AreEqual(1, g.Winner);

            g = Game();
            g.Group0 = 1;
            Off(g, 1, 2, 3, 4, 5, 6, 7);
            Assert.IsTrue(g.Legal(0, 8));
            r = Play(g, 8, 8);
            Assert.AreEqual(PoolCall.Win, r.Call);
            Assert.AreEqual(0, g.Winner);

            g = Game();
            g.Group0 = 1;
            Off(g, 1, 2, 3, 4, 5, 6, 7);
            Assert.AreEqual(PoolCall.Lose, Play(g, 8, 8, 0).Call, "with the cue ball");
            Assert.AreEqual(1, g.Winner);

            g = Game();
            g.Group0 = 1;
            Off(g, 1, 2, 3, 4, 5, 6);
            Assert.AreEqual(PoolCall.Lose, Play(g, 7, 7, 8).Call, "the last of your own and the 8 in one shot");

            g = Game();
            g.Group0 = 1;
            Off(g, 1, 2, 3, 4, 5, 6, 7);
            Assert.AreEqual(PoolCall.Lose, Play(g, 9, 8).Call, "off the wrong ball");
        }

        [Test]
        public void EightOffTheBreakGoesBack()
        {
            var g = Game();
            g.Break = true;
            var r = Play(g, 1, 8, 3);
            Assert.AreEqual(PoolCall.Potted, r.Call);
            Assert.IsTrue(g.Sim.On[8]);
            Assert.AreEqual(-1, g.Winner);
            Assert.AreEqual(0, g.Group0, "still open after the break");
            Assert.AreEqual(0, g.Turn);
        }

        [Test]
        public void TheClockRunsOut()
        {
            var g = Game();
            Assert.IsNull(g.TickClock(44.9));
            var r = g.TickClock(0.2);
            Assert.AreEqual("clock", r!.Foul);
            Assert.AreEqual(1, g.Turn);
            Assert.IsTrue(g.InHand);
            Assert.AreEqual(PoolGame.ShotClock, g.Clock);
        }

        [Test]
        public void AloneNobodyElsesTurnAndNoClock()
        {
            var g = Game(true);
            Assert.IsNull(g.TickClock(1000));
            Play(g, 0);
            Assert.AreEqual(0, g.Turn);
            Play(g, 3, 3, 0);
            Assert.IsTrue(g.InHand);
            Off(g, 1, 2, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15);
            Assert.AreEqual(PoolCall.Win, Play(g, 8, 8).Call);
        }

        [Test]
        public void WholeRandomGamesEnd()
        {
            for (int seed = 0; seed < 12; seed++)
            {
                var g = new PoolGame();
                var r = new Random(seed);
                g.Start(false, seed % 2, r.NextDouble);
                int n = 0;
                while (g.Winner < 0 && n++ < 600)
                {
                    if (g.InHand && !g.Break)
                    {
                        var (x, y) = g.Sim.Nearest(0, r.NextDouble() - 0.5, r.NextDouble() * 2 - 1);
                        g.Place(x, y);
                    }
                    // at a legal ball, straight
                    var t = Enumerable.Range(1, 15).Where(b => g.Legal(g.Turn, b)).OrderBy(_ => r.Next()).First();
                    g.Sim.Strike(PoolShot.Unpack(new PoolShot { Dx = g.Sim.X[t] - g.Sim.X[0], Dy = g.Sim.Y[t] - g.Sim.Y[0], Speed = 1 + r.NextDouble() * 5 }.Pack()));
                    g.Sim.Run();
                    g.Judge();
                    var h = new PoolGame();
                    h.Sim.Unpack(g.Sim.Pack());
                    h.UnpackRules(g.PackRules());
                    Assert.AreEqual(g.Sim.Hash(), h.Sim.Hash());
                    Assert.AreEqual(g.Turn, h.Turn);
                    Assert.IsTrue(g.Sim.On[0], "always a cue ball between shots");
                }
                Assert.GreaterOrEqual(g.Winner, 0, "game " + seed);
            }
        }
    }
}
