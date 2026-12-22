// SUNNY BOARDWALK (port-only, port/core/Kart/TrackData.Beach.cs): the M, the coaster, the funhouse, the pier over the sea, the big wheel coming up it.
// The gentle one: few hits, nothing steep. (Its heights: KartLandTests; its hazards and laps: KartHazardTests.)
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartBoardwalkTests
    {
        static BeachTrack Pier() => (BeachTrack)KartTracks.Make("beach")!;

        /// <summary>North, south, north, south, then back along the bottom; it turns both ways.</summary>
        [Test]
        public void AnMFromAbove()
        {
            var t = Pier();
            var legs = new List<int>();
            for (int i = 0; i < t.Wp.Count; i++)
            {
                var d = t.Wp[(i + 1) % t.Wp.Count] - t.Wp[i];
                if (d.LengthGd() < 18.0 || Math.Abs(d.Y) < Math.Abs(d.X))
                    continue;
                int way = d.Y < 0f ? 1 : -1;
                if (legs.Count == 0 || legs[^1] != way)
                    legs.Add(way);
            }
            CollectionAssert.AreEqual(new[] { 1, -1, 1, -1, 1 }, legs, "up, down, up, down, and up home");
        }

        /// <summary>Over the top of the coaster and down to the promenade's level; the ghost train and the funhouse's doors are where the road is.</summary>
        [Test]
        public void TheCoasterAndTheRides()
        {
            var t = Pier();
            Assert.GreaterOrEqual(t.GroundH(t.Wp[BeachTrack.Top]), 9.5);
            Assert.AreEqual(0.0, t.GroundH(t.Wp[BeachTrack.Foot + 1]), 0.15);
            var room = t.Rooms[0].Floor;
            var doors = new List<string>();
            bool was = false;
            for (double s = 0.0; s < t.LapLen; s += 0.1)
            {
                var p = t.AtLap(s);
                if (room.HasPoint(p) != was)
                    doors.Add(t.Openings.Find(g => KartTrack.Seg(p, g.A, g.B).D < 0.2)?.Id ?? "a wall at " + p);
                was = room.HasPoint(p);
            }
            CollectionAssert.AreEqual(new[] { "mouth", "ear" }, doors);
            KartCityTests.ShellIsClear(t, t.Shells[0]);
            Assert.GreaterOrEqual(t.Shells[0].S1 - t.Shells[0].S0, 40.0);
            foreach (var p in new[] { BeachTrack.HelterSkelter, BeachTrack.Bandstand, BeachTrack.Bar.Position, BeachTrack.Bar.Position + BeachTrack.Bar.Size })
                Assert.GreaterOrEqual(Math.Min(t.RoadDist(p).D - t.W * 0.5, t.ShortcutDist(p).D - 2.5), 4.0, "at " + p);
        }

        /// <summary>The sea is under both sides of the pier and never under the road.</summary>
        [Test]
        public void ThePierIsOverTheSea()
        {
            var t = Pier();
            for (double s = t.Cum[BeachTrack.PierOn] + 4.0; s < t.Cum[BeachTrack.PierEnd] - 4.0; s += 2.0)
                foreach (double x in new[] { t.W * 0.5 + 8.0, -(t.W * 0.5 + 6.5) })
                    Assert.IsTrue(t.IsWater(t.AtLap(s) + new Vector2((float)x, 0f)), "sea beside the pier at " + t.AtLap(s) + " " + x);
            Assert.IsTrue(t.IsWater(BeachTrack.BigWheel), "the wheel stands on its own legs in the sea");
        }

        [Test]
        public void EveryoneHasTheirPlace()
        {
            KartCityTests.SlotsMatch(Pier());
            KartCityTests.HazardsReach(Pier());
        }

        /// <summary>The wheel comes up the pier without stopping, against the karts, on the seaward side, from its stand to the shore; the shark keeps to that side while
        /// it does. All of it's over when the event is.</summary>
        [Test]
        public void TheWheelComesUpThePier()
        {
            var t = Pier();
            var wheel = t.Hazards.FindAll(h => h.Id == "rolling_wheel");
            Assert.AreEqual(3, wheel.Count);
            for (int k = 0; k < 2; k++)
            {
                Assert.AreEqual(wheel[k].Phase + wheel[k].On, wheel[k + 1].Phase, 0.01, "one stretch after the other");
                Assert.Less(wheel[k].B.DistanceTo(wheel[k + 1].A), 1.5, "without a jump");
            }
            Assert.Less(wheel[2].B.Y, wheel[0].A.Y - 80f, "towards the shore");
            var shark = t.Hazards.Find(h => h.Id == "shark")!;
            for (double time = 0.0; time < 200.0; time += 0.05)
                foreach (var h in wheel)
                    if (h.At(time).S == KartHazardState.Active && shark.At(time).S == KartHazardState.Active)
                    {
                        var p = shark.Pos(time);
                        int i = t.RoadDist(p).I;
                        var d = (t.Wp[i + 1] - t.Wp[i]).Normalized();
                        Assert.Less((p - t.Wp[i]).Dot(new Vector2(-d.Y, d.X)), 0.0, "the shark is on the wheel's side at " + time);
                    }
            double end = BeachTrack.WheelPhase + BeachTrack.WheelWarn + BeachTrack.WheelOn;
            var ids = new HashSet<string>();
            foreach (var h in t.Hazards)
                if (h.Period == BeachTrack.WheelPeriod)
                {
                    ids.Add(h.Id);
                    Assert.LessOrEqual(h.Phase + h.Warn + h.On, end + 0.01, h.Id);
                }
            CollectionAssert.AreEquivalent(new[] { "jammed_door", "rolling_wheel", "loose_cabin" }, ids);
        }
    }
}
