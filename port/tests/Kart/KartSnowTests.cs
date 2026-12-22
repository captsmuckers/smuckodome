// FROSTBITE PASS (port-only, port/core/Kart/TrackData.Snow.cs): the climb inside the glacier, the ridge, the piste and the bobsleigh run, the
// lake, the yeti, the avalanche. (Its hills: KartLandTests; its hazards and laps: KartHazardTests.)
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartSnowTests
    {
        static SnowTrack Pass() => (SnowTrack)KartTracks.Make("snow")!;

        /// <summary>Up all the way through the ice, over the top, down all the way to the lake: one climb and one drop.</summary>
        [Test]
        public void OneClimbAndOneDrop()
        {
            var t = Pass();
            double Y(double s) => t.GroundH(t.AtLap(s));
            double top = t.Cum[SnowTrack.StartGate];
            Assert.AreEqual(SnowTrack.VillageY, Y(0.0), 0.1);
            Assert.AreEqual(SnowTrack.TopY, Y(top), 0.6);
            for (double s = t.Cum[SnowTrack.Snout]; s < top - 25.0; s += 5.0)
                Assert.Greater(Y(s + 5.0), Y(s) - 0.02, "still climbing at " + s);
            for (double s = top + 10.0; s < t.Cum[SnowTrack.IceOn] - 5.0; s += 5.0)
                Assert.Less(Y(s + 5.0), Y(s), "still dropping at " + s);
            Assert.Greater(Y(top) - Y(t.Cum[SnowTrack.IceOn]), 30.0);
            // the ridge: a long way down both sides
            for (double s = t.Cum[12] + 8.0; s < t.Cum[13]; s += 2.0)
            {
                var p = t.AtLap(s);
                foreach (double side in new[] { -1.0, 1.0 })
                    Assert.Less(t.GroundH(p + new Vector2(0f, (float)(side * 28.0))), Y(s) - 7.0, "the ridge at " + p);
            }
        }

        /// <summary>The glacier's two caves run into each other and the cable-car station stands on top; all big, all clear of the road.</summary>
        [Test]
        public void InsideTheGlacier()
        {
            var t = Pass();
            CollectionAssert.AreEqual(new[] { "ice_tunnel", "ice_hall", "cable_station" }, t.Shells.ConvertAll(q => q.Id));
            foreach (var sh in t.Shells)
                KartCityTests.ShellIsClear(t, sh);
            Assert.AreEqual(t.Shells[0].S1, t.Shells[1].S0, 0.01);
            Assert.Greater(t.Shells[1].S1 - t.Shells[0].S0, 140.0, "a long way inside the ice");
            Assert.GreaterOrEqual(t.Shells[1].High, 30.0);
            Assert.Less(t.Shells[1].S1, t.Shells[2].S0, "daylight between them");
            foreach (var area in new[] { SnowTrack.Hotel, SnowTrack.Chalet })
                for (double u = 0.0; u <= 1.0; u += 0.05)
                    for (double w = 0.0; w <= 1.0; w += 0.05)
                        Assert.GreaterOrEqual(t.RoadDist(area.Position + new Vector2(area.Size.X * (float)u, area.Size.Y * (float)w)).D - t.W * 0.5, 3.0, area.ToString());
            foreach (var p in new[] { SnowTrack.YetiCave, SnowTrack.JumpTower })
                Assert.GreaterOrEqual(Math.Min(t.RoadDist(p).D - t.W * 0.5, t.ShortcutDist(p).D - 2.5), 5.0, "at " + p);
        }

        /// <summary>The road is on the lake from one shore to the other, dead level, and so is the ice round it.</summary>
        [Test]
        public void OverTheLake()
        {
            var t = Pass();
            double on = 0.0;
            for (double s = t.Cum[SnowTrack.IceOn] + 3.0; s < t.Cum[SnowTrack.IceOff] - 5.0; s += 1.0)
            {
                var p = t.AtLap(s);
                Assert.IsTrue(SnowTrack.OnLake(p), "on the ice at " + p);
                Assert.AreEqual(0.0, t.GroundH(p), 0.25);
                on += 1.0;
            }
            Assert.GreaterOrEqual(on, 70.0);
            Assert.AreEqual(0.0, t.GroundH(SnowTrack.Lake), 0.1);
            foreach (var h in t.Hazards)
                if (Array.IndexOf(new[] { "ice_crack", "lake_beast", "big_crack" }, h.Id) >= 0)
                    Assert.IsTrue(SnowTrack.OnLake(h.A), h.Id + " is on the lake at " + h.A);
        }

        [Test]
        public void EveryoneHasTheirPlace()
        {
            KartCityTests.SlotsMatch(Pass());
            KartCityTests.HazardsReach(Pass());
        }

        /// <summary>The avalanche: all of it between the sirens and the end, from the piste to the village, only ever over the uphill or the left
        /// half of the road; the bobsleigh run is shut from top to bottom.</summary>
        [Test]
        public void TheAvalanche()
        {
            var t = Pass();
            double end = SnowTrack.SlidePhase + SnowTrack.SlideWarn + SnowTrack.SlideOn, shut = 0.0;
            var ids = new HashSet<string>();
            foreach (var h in t.Hazards)
                if (h.Period == SnowTrack.SlidePeriod)
                {
                    ids.Add(h.Id);
                    Assert.GreaterOrEqual(h.Phase, SnowTrack.SlidePhase, h.Id);
                    Assert.LessOrEqual(h.Phase + h.Warn + h.On, end + 0.01, h.Id);
                    shut += h.Shortcut == 0 ? h.HalfL * 2.0 : 0.0;
                    if (h.Id == "snow_tongue")
                    {
                        Assert.IsTrue(h.Strike);
                        Assert.LessOrEqual(t.RoadDist(h.B + h.Dir * (float)h.HalfL).D, 1.0, "just over the middle");
                        Assert.GreaterOrEqual(t.RoadDist(h.A + h.Dir * (float)h.HalfL).D, t.W * 0.5 + 1.0, "waits off the road");
                    }
                }
            CollectionAssert.AreEquivalent(new[] { "white_wall", "snow_tongue", "big_crack" }, ids);
            Assert.GreaterOrEqual(shut, 100.0);
        }
    }
}
