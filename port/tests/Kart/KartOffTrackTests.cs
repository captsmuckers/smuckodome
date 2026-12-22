// The off-track rescue (port-only, port/core/Kart/KartOffTrack.cs): the rule, its thresholds and where it puts a kart
// back; the CPU routes (main road and every shortcut, both lanes) and every grid slot never trip it, on every track.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartOffTrackTests
    {
        sealed class Body : IKartBody
        {
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public Vector3 BasisZ { get; set; } = Vector3.UnitZ;
        }

        sealed class Host : IKartRaceHost
        {
            public string Lab => "kart_offtrack";
            public void Announce(string text, bool big) { }
            public void Snd(string ev, Vector3 pos, double size, double pitch) { }
            public void SndTo(int pid, string ev, double vol) { }
            public void SndX(string ev, Vector3 pos, double size, double pitch, int skip) { }
            public void Fx(string kind, Vector3 pos, double size) { }
            public void LogLine(string line) { }
            public bool IsBot(int pid) => false;
            public bool InRoster(int pid) => false;
            public bool HasBody(int pid) => false;
            public void RecordStats() { }
            public double BotSkill(int pid) => 0.5;
        }

        const double Dt = 1.0 / 60.0;

        static (KartRace Race, KartRacer R) Fresh(string track)
        {
            var race = new KartRace(new Host(), KartTracks.Make(track)!, track);
            var r = race.Add(new KartRacer { Pid = 2, Cpu = true, Kart = new Body() });
            return (race, r);
        }

        /// <summary>The old Gizmo Works, a plain wide road round an infield: what the rule was measured on.</summary>
        static (KartRace Race, KartRacer R) OldGizmo()
        {
            var race = new KartRace(new Host(), GoldenTracks.Make("factory"), "factory");
            return (race, race.Add(new KartRacer { Pid = 2, Cpu = true, Kart = new Body() }));
        }

        /// <summary>One tick at pos: progress (the gates), then the rule.</summary>
        static bool Tick(KartRace race, KartRacer r, Vector2 pos)
        {
            race.Progress(r, pos);
            return race.OffTrack(r, pos, Dt);
        }

        static Vector2 V(double x, double y) => new Vector2((float)x, (float)y);

        [Test]
        public void ShortCutAcrossTheInfieldIsRescuedBehindWhereItLeft()
        {
            // the old Gizmo Works: up the start straight to (0, -40), then straight east across the infield at 15 m/s.
            var (race, r) = OldGizmo();
            var p = V(0, 5);
            while (p.Y > -40f)
            {
                Assert.IsFalse(Tick(race, r, p), "on the road at " + p);
                p.Y -= (float)(15.0 * Dt);
            }
            double leftS = -p.Y;   // (the start straight runs up x = 0 from the line: S = -z)
            bool rescued = false;
            double t = 0.0;
            for (; t < 5.0 && !rescued; t += Dt)
            {
                p.X += (float)(15.0 * Dt);
                rescued = Tick(race, r, p);
            }
            Assert.IsTrue(rescued, "cut across the infield: rescued");
            Assert.Less(p.X, (float)(race.T.W * 0.5 + KartRace.OffHard + 15.0 * (KartRace.OffHardT + 0.05)), "within the hard limit's time: " + p);
            double s = race.RescueS(r);
            Assert.LessOrEqual(s, leftS + 0.01, "back to where it was last on the course, not ahead");
            int wi = race.BehindWp(r, s);
            Assert.LessOrEqual(race.T.Cum[wi], leftS, "the rescue waypoint is behind where it left the road");
            race.Rescued(r);
            Assert.AreEqual(1L, Convert.ToInt64(race.LabM["offtrack"]));
            Assert.AreEqual(1, r.Rescues);
            Assert.Greater(r.RescueT, 0.0);
        }

        [Test]
        public void SoftAndHardLimits()
        {
            // the old Gizmo Works' start straight (x = 0, W 13): stand still at a set distance past the road edge.
            foreach (var (edge, expect) in new[] { (3.0, -1.0), (6.0, KartRace.OffSoftT), (KartRace.OffHard + 2.0, KartRace.OffHardT) })
            {
                var (race, r) = OldGizmo();
                var p = V(race.T.W * 0.5 + edge, -20);
                double t = 0.0;
                bool hit = false;
                for (; t < 4.0 && !hit; t += Dt)
                    hit = Tick(race, r, p);
                if (expect < 0.0)
                    Assert.IsFalse(hit, edge + " m off: inside the margin, never");
                else
                {
                    Assert.IsTrue(hit, edge + " m off: rescued");
                    Assert.AreEqual(expect, t, 2.5 * Dt, edge + " m off: after " + expect + " s");
                }
            }
        }

        [Test]
        public void DippingBackInDoesNotResetTheClock()
        {
            var (race, r) = OldGizmo();
            var off = V(race.T.W * 0.5 + 6.0, -20);
            var on = V(0, -20);
            double t = 0.0;
            bool hit = false;
            // 1 s out, 0.25 s in, out again: rescued about 0.75 s later (1.5 - 1 + 0.25), not 1.5 s
            for (int k = 0; k < 60; k++, t += Dt)
                Assert.IsFalse(Tick(race, r, off));
            for (int k = 0; k < 15; k++, t += Dt)
                Assert.IsFalse(Tick(race, r, on));
            double t0 = t;
            for (; t < 5.0 && !hit; t += Dt)
                hit = Tick(race, r, off);
            Assert.IsTrue(hit);
            Assert.Less(t - t0, 1.0, "the timer drained, not reset");
        }

        [Test]
        public void TheRoadOnTheFarSideOfTheInfieldDoesNotCount()
        {
            // Still in the first checkpoint window, on the old Gizmo Works' east road (a later stretch of the lap): rescued.
            var (race, r) = OldGizmo();
            Tick(race, r, V(0, -10));
            var p = V(132, 0);
            Assert.Less(race.T.RoadDist(p).D, 1.0, "(that is main road)");
            bool hit = false;
            for (int k = 0; k < 30 && !hit; k++)
                hit = Tick(race, r, p);
            Assert.IsTrue(hit);
            Assert.AreEqual(0, race.BehindWp(r, race.RescueS(r)), "back to the line's stretch");
        }

        /// <summary>Every CPU route (main road; every shortcut taken) on every track, driven at the bot lanes' widest
        /// (±2.8 m) and on the line: never past the soft margin, let alone rescued. And every grid slot is on the road.</summary>
        [Test]
        public void BotRoutesAndGridsNeverTripIt()
        {
            var report = new List<string>();
            foreach (var id in KartTracks.Ids)
            {
                double worst = -99.0;
                foreach (bool sc in new[] { false, true })
                    foreach (double lane in new[] { -2.8, 0.0, 2.8 })
                    {
                        var (race, r) = Fresh(id);
                        r.LabSc = sc;
                        race.Reroll(r, new GodotGlobalRandom(1));
                        var rt = r.Route;
                        int n = rt.Count;
                        for (int k = 0; k < n; k++)
                        {
                            Vector2 a = rt[k], b = rt[(k + 1) % n];
                            var d = (b - a);
                            double len = d.Length();
                            var side = new Vector2(-d.Y, d.X) / (float)len * (float)lane;
                            for (double u = 0.0; u < len; u += 0.5)
                            {
                                var p = a + d * (float)(u / len) + side;
                                bool hit = Tick(race, r, p);
                                worst = Math.Max(worst, r.Off);
                                Assert.IsFalse(hit, id + (sc ? " (shortcuts)" : "") + " lane " + lane + ": rescued at " + p + " off " + r.Off);
                            }
                        }
                        var past = rt[0] + (rt[1] - rt[0]) / (rt[1] - rt[0]).Length() * 3.0f;   // (over the line)
                        Assert.IsFalse(Tick(race, r, past));
                        Assert.AreEqual(1, r.Laps, id + ": the route drove a lap (every gate)");
                    }
                foreach (int cols in new[] { 2, 4 })
                {
                    var (race, r) = Fresh(id);
                    race.T.GridCols = cols;
                    for (int i = 0; i < race.T.GridSlots(); i++)
                    {
                        var g = race.T.GridPos(i);
                        Assert.Less(race.OffDist(r, V(g.X, g.Z)), 0.0, id + " grid slot " + i + " (" + cols + " cols)");
                    }
                }
                report.Add(id + " " + worst.ToString("0.0"));
            }
            TestContext.WriteLine("worst off-track distance on a CPU route: " + string.Join(", ", report));
        }
    }
}
