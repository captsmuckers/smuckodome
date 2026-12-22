// PIRATE COVE (port-only, port/core/Kart/TrackData.Harbour.cs): the sea, the cave, the galleon, the warship's deck, the kraken, the
// broadside. (Its hills: KartLandTests; its hazards and laps: KartHazardTests.)
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartHarbourTests
    {
        static HarbourTrack Cove() => (HarbourTrack)KartTracks.Make("harbour")!;

        /// <summary>The fort's on the clifftop, the cave and the causeway at sea level, the gun deck a storey up.</summary>
        [Test]
        public void UpToTheFortAndDownToTheSea()
        {
            var t = Cove();
            Assert.AreEqual(0.2, t.GroundH(t.Wp[0]), 0.1);
            Assert.GreaterOrEqual(t.GroundH(t.Wp[HarbourTrack.Fort + 1]), 12.0);
            foreach (var sh in t.Shells)
                KartCityTests.ShellIsClear(t, sh);
            var cave = t.Shells.Find(q => q.Id == "cave")!;
            var hull = t.Shells.Find(q => q.Id == "galleon")!;
            Assert.GreaterOrEqual(cave.S1 - cave.S0, 45.0);
            Assert.GreaterOrEqual(hull.S1 - hull.S0, 75.0, "a colossal ship");
            for (double s = cave.S0 + 15.0; s < cave.S1; s += 1.0)
                Assert.Less(t.GroundH(t.AtLap(s)), 0.6, "the cave is at sea level");
            double mid = (hull.S0 + hull.S1) * 0.5;
            Assert.AreEqual(HarbourTrack.GunDeckY, t.GroundH(t.AtLap(mid)), 0.2);
            Assert.Less(t.GroundH(t.AtLap(hull.S0)), 1.5, "in at her side");
            Assert.Less(t.GroundH(t.AtLap(hull.S1)), 1.5, "out of her stern");
            // water in the cave, on the side of the dock
            Assert.IsTrue(t.IsWater(t.AtLap((cave.S0 + cave.S1) * 0.5 + 8.0) + new Vector2(24f, 0f)), "the cave opens on the bay");
        }

        /// <summary>Deep water close by both sides of the causeway and of the warship's deck, and beside the quay; the deck is a ship's length
        /// and clear of the main road.</summary>
        [Test]
        public void TheCausewayAndTheWarship()
        {
            var t = Cove();
            for (double s = t.Cum[20]; s < t.Cum[21]; s += 2.0)
                foreach (double side in new[] { -1.0, 1.0 })
                    Assert.IsTrue(t.IsWater(t.AtLap(s) + new Vector2(0f, (float)(side * (t.W * 0.5 + 10.0)))), "water beside the causeway at " + t.AtLap(s));
            Vector2 a = HarbourTrack.ShipA, b = HarbourTrack.ShipB, d = (b - a).Normalized(), r = new Vector2(-d.Y, d.X);
            Assert.GreaterOrEqual(a.DistanceTo(b), 65.0);
            for (double u = 6.0; u < a.DistanceTo(b) - 6.0; u += 2.0)
                foreach (double side in new[] { -1.0, 1.0 })
                    Assert.IsTrue(t.IsWater(a + d * (float)u + r * (float)(side * 14.0)), "water beside the warship");
            double least = 99.0;
            for (double u = -3.0; u <= a.DistanceTo(b) + 3.0; u += 1.0)
                foreach (double side in new[] { -1.0, 0.0, 1.0 })
                    least = Math.Min(least, t.RoadDist(a + d * (float)u + r * (float)(side * HarbourTrack.ShipHalfW)).D - t.W * 0.5);
            Assert.GreaterOrEqual(least, 6.0, "the warship is off the main road");
            Assert.IsTrue(t.IsWater(new Vector2(-16f, -20f)), "the quay's edge");
            Assert.IsTrue(t.IsWater(HarbourTrack.Kraken) && t.IsWater(HarbourTrack.EnemyA) && t.IsWater(HarbourTrack.EnemyB));
            foreach (var area in new[] { HarbourTrack.FortYard, HarbourTrack.Tavern })
                for (double u = 0.0; u <= 1.0; u += 0.05)
                    for (double w = 0.0; w <= 1.0; w += 0.05)
                        Assert.GreaterOrEqual(t.RoadDist(area.Position + new Vector2(area.Size.X * (float)u, area.Size.Y * (float)w)).D - t.W * 0.5, 3.0, area.ToString());
            foreach (var p in new[] { HarbourTrack.Gallows, HarbourTrack.Lighthouse })
                Assert.GreaterOrEqual(t.RoadDist(p).D - t.W * 0.5, 4.0, "at " + p);
        }

        [Test]
        public void EveryoneHasTheirPlace() => KartCityTests.SlotsMatch(Cove());

        /// <summary>The kraken's arms take the causeway's sides in turn, never two at a time.</summary>
        [Test]
        public void TheKrakenTakesTurns()
        {
            var t = Cove();
            KartCityTests.HazardsReach(t);
            var arms = t.Hazards.FindAll(h => h.Id == "tentacle");
            Assert.AreEqual(4, arms.Count);
            for (double time = 0.0; time < 40.0; time += 0.05)
                Assert.LessOrEqual(arms.FindAll(h => h.At(time).S == KartHazardState.Active).Count, 1);
        }

        /// <summary>The broadside: all of it between the drums and the last gun, shot all round the lap, the warship's deck shut throughout.</summary>
        [Test]
        public void TheBroadside()
        {
            var t = Cove();
            double end = HarbourTrack.GunsPhase + HarbourTrack.GunsWarn + HarbourTrack.GunsOn;
            var thirds = new HashSet<int>();
            var ids = new HashSet<string>();
            foreach (var h in t.Hazards)
                if (h.Period == HarbourTrack.GunsPeriod)
                {
                    ids.Add(h.Id);
                    Assert.GreaterOrEqual(h.Phase, HarbourTrack.GunsPhase, h.Id);
                    Assert.LessOrEqual(h.Phase + h.Warn + h.On, end + 0.01, h.Id);
                    if (h.Spots != null)
                        thirds.Add((int)(t.Cum[t.RoadDist(h.Spots[0]).I] / t.LapLen * 3.0));
                }
            CollectionAssert.AreEquivalent(new[] { "recoil", "cannon_shot" }, ids);
            Assert.AreEqual(3, thirds.Count, "all round the lap");
        }
    }
}
