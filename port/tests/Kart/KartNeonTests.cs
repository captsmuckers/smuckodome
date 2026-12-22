// NEON CITY (port-only, port/core/Kart/TrackData.Neon.cs): the three arms and the round place at the end of each, the arcade machine and its bugs,
// the tunnel under the middle, the power surge. (Its slopes and tunnel walls: KartDipTests; its hazards and laps: KartHazardTests.)
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartNeonTests
    {
        static NeonTrack City() => (NeonTrack)KartTracks.Make("neon")!;

        /// <summary>A Y: round the wheel, the plaza and the dance floor, 200 degrees or more each and all the same way; two of them indoors, in at one door and
        /// out at the other.</summary>
        [Test]
        public void ThreeArmsAndThreeRounds()
        {
            var t = City();
            foreach (var mid in new[] { NeonTrack.Wheel, NeonTrack.RingC, NeonTrack.DanceFloor })
            {
                double round = 0.0, near = 99.0;
                var a = Vector2.Zero;
                for (double s = 0.0; s < t.LapLen; s += 0.5)
                {
                    var b = t.AtLap(s) - mid;
                    near = Math.Min(near, b.LengthGd());
                    if (b.LengthGd() < NeonTrack.RingR + 1.0 && a != Vector2.Zero)
                        round += Math.Atan2(a.X * b.Y - a.Y * b.X, a.Dot(b)) * 180.0 / Math.PI;
                    a = b.LengthGd() < NeonTrack.RingR + 1.0 ? b : Vector2.Zero;
                }
                Assert.That(round, Is.InRange(200.0, 300.0), "clockwise round " + mid);
                Assert.GreaterOrEqual(near - t.W * 0.5 - NeonTrack.IslandR, 0.9, "the island in the middle");
            }
            var doors = new List<string>();
            foreach (var room in t.Rooms)
            {
                bool was = room.Floor.HasPoint(t.AtLap(0.0));
                for (double s = 0.0; s < t.LapLen; s += 0.1)
                {
                    var p = t.AtLap(s);
                    if (room.Floor.HasPoint(p) != was)
                        doors.Add(t.Openings.Find(g => KartTrack.Seg(p, g.A, g.B).D < 0.2)?.Id ?? "a wall at " + p);
                    was = room.Floor.HasPoint(p);
                }
            }
            CollectionAssert.AreEqual(new[] { "casino_in", "casino_out", "club_in", "club_out" }, doors);
            KartCityTests.ShellIsClear(t, t.Shells[0]);
            Assert.GreaterOrEqual(t.Shells[0].S1 - t.Shells[0].S0, 30.0, "inside the arcade machine");
        }

        /// <summary>Down after the plaza, under the middle of town, up at the club's door.</summary>
        [Test]
        public void TheDataTunnel()
        {
            var t = City();
            Assert.AreEqual(0.0, t.GroundH(t.Wp[NeonTrack.TunnelTop]), 0.05);
            Assert.AreEqual(-8.0, t.GroundH(t.Wp[NeonTrack.TunnelBend]), 0.01);
            Assert.AreEqual(-8.0, t.GroundH(t.Wp[NeonTrack.TunnelUp - 1]), 0.01);
            Assert.AreEqual(0.0, t.GroundH(t.Wp[NeonTrack.ClubIn]), 0.05);
            Assert.GreaterOrEqual(t.Dips[0].RoofAt - 1.0, 6.0);
            for (double s = t.Dips[0].S0; s < t.Dips[0].S1; s += 1.0)
                for (double o = 0.0; o < t.LapLen; o += 1.0)
                    if (o < t.Dips[0].S0 - 40.0 || o > t.Dips[0].S1 + 40.0)
                        Assert.Greater(t.AtLap(s).DistanceTo(t.AtLap(o)), t.Dips[0].HalfW + t.W * 0.5 + 3.0, "under the road at " + t.AtLap(o));
        }

        [Test]
        public void EveryoneHasTheirPlace()
        {
            KartCityTests.SlotsMatch(City());
            KartCityTests.HazardsReach(City());
        }

        /// <summary>The bugs take one step at a time, 3 m or less, and always leave a way past; the ball leaves the inside of the wheel's road.</summary>
        [Test]
        public void TheBugsMarchAndTheBallRolls()
        {
            var t = City();
            foreach (var h in t.Hazards.FindAll(q => q.Id == "pixel_bug"))
                for (int k = 0; k < h.Spots!.Length; k++)
                    Assert.LessOrEqual(h.Spots[k].DistanceTo(h.Spots[(k + 1) % h.Spots.Length]), 3.01);
            var ball = t.Hazards.Find(q => q.Id == "roulette_ball")!;
            double least = 99.0;
            for (double time = ball.Phase + ball.Warn; time < ball.Phase + ball.Warn + ball.On; time += 0.05)
            {
                var c = ball.Pos(time);
                int i = t.RoadDist(c).I;
                Assert.That(i, Is.InRange(NeonTrack.CasinoIn, NeonTrack.CasinoOut - 1), "on the wheel's road at " + c);
                Vector2 a = t.Wp[i], d = (t.Wp[i + 1] - a).Normalized(), r = new Vector2(-d.Y, d.X), on = a + d * (float)(c - a).Dot(d);
                double run = 0.0, best = 0.0;
                for (double lat = -5.4; lat <= 5.4; lat += 0.2)
                {
                    run = ball.Hits(on + r * (float)lat, time) ? 0.0 : run + 0.2;
                    best = Math.Max(best, run);
                }
                least = Math.Min(least, best);
            }
            TestContext.WriteLine("the ball leaves " + least.ToString("0.0") + " m");
            Assert.GreaterOrEqual(least, 4.0);
        }

        [Test]
        public void ThePowerSurge()
        {
            var t = City();
            double end = NeonTrack.SurgePhase + NeonTrack.SurgeWarn + NeonTrack.SurgeOn;
            var ids = new HashSet<string>();
            var quarters = new HashSet<int>();
            foreach (var h in t.Hazards)
                if (h.Period == NeonTrack.SurgePeriod)
                {
                    ids.Add(h.Id);
                    Assert.GreaterOrEqual(h.Phase, NeonTrack.SurgePhase, h.Id);
                    Assert.LessOrEqual(h.Phase + h.Warn + h.On, end + 0.01, h.Id);
                    if (h.Shortcut < 0)
                        quarters.Add((int)(t.Cum[t.RoadDist(h.A).I] / t.LapLen * 4.0));
                }
            CollectionAssert.AreEquivalent(new[] { "shutters", "live_line", "falling_sign" }, ids);
            Assert.AreEqual(4, quarters.Count, "all round the lap");
        }
    }
}
