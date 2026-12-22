// GIZMO WORKS (port-only, port/core/Kart/TrackData.Factory.cs, KartBelts.cs): the hall it doubles back in, the belts, the press line's beat,
// the cooling tower and its sweeper, the meltdown. (Its hills: KartLandTests; its hazards and laps: KartHazardTests.)
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartFactoryTests
    {
        static FactoryTrack Works() => (FactoryTrack)KartTracks.Make("factory")!;

        /// <summary>In at the dispatch bay, up, down and up again through one hall, out of its north side; then once round inside the tower.</summary>
        [Test]
        public void ThroughTheHallAndUpTheTower()
        {
            var t = Works();
            var hall = t.Rooms[0].Floor;
            var doors = new List<string>();
            bool was = hall.HasPoint(t.AtLap(0.0));
            Assert.IsTrue(was, "the line is inside");
            double inside = 0.0, inTower = 0.0, round = 0.0;
            var last = t.AtLap(0.0) - FactoryTrack.Tower;
            for (double s = 0.0; s < t.LapLen; s += 0.1)
            {
                var p = t.AtLap(s);
                bool now = hall.HasPoint(p);
                inside += now ? 0.1 : 0.0;
                if (now != was)
                    doors.Add(t.Openings.Find(g => KartTrack.Seg(p, g.A, g.B).D < 0.2)?.Id ?? "a wall at " + p);
                was = now;
                var c = p - FactoryTrack.Tower;
                if (c.LengthGd() < FactoryTrack.TowerR)
                {
                    inTower += 0.1;
                    round += Math.Atan2(last.X * c.Y - last.Y * c.X, last.Dot(c)) * 180.0 / Math.PI;
                }
                last = c;
            }
            CollectionAssert.AreEqual(new[] { "north", "dispatch" }, doors);
            Assert.GreaterOrEqual(inside, 270.0);
            Assert.GreaterOrEqual(inTower, 130.0);
            Assert.That(-round, Is.InRange(220.0, 330.0), "most of the way round the tower, turning left");
            Assert.Greater(t.GroundH(t.Wp[FactoryTrack.TowerOut]) - t.GroundH(t.Wp[FactoryTrack.TowerIn]), 7.5, "climbing all the way");
            // the tower's wall is clear of the road round the inside, and the hall is clear of the tower
            for (int i = FactoryTrack.TowerIn + 1; i < FactoryTrack.TowerOut - 1; i++)
                Assert.LessOrEqual(t.Wp[i].DistanceTo(FactoryTrack.Tower) + t.W * 0.5 + 3.0, FactoryTrack.TowerR, "waypoint " + i);
            Assert.Greater(hall.Position.Y - FactoryTrack.Tower.Y, FactoryTrack.TowerR + 2.0);
            var cut = t.Shortcuts[0].Pts;
            Assert.IsTrue(FactoryTrack.Furnace.HasPoint(cut[1].Lerp(cut[2], 0.1)) && FactoryTrack.Furnace.HasPoint(cut[1].Lerp(cut[2], 0.9)), "the shortcut goes through the furnace");
            foreach (var r in new[] { FactoryTrack.Furnace, FactoryTrack.Crusher, FactoryTrack.Targets })
                for (double u = 0.0; u <= 1.0; u += 0.05)
                    for (double w = 0.0; w <= 1.0; w += 0.05)
                    {
                        var p = r.Position + new Vector2(r.Size.X * (float)u, r.Size.Y * (float)w);
                        Assert.GreaterOrEqual(t.RoadDist(p).D - t.W * 0.5, 1.4, "off the road at " + p);
                    }
        }

        /// <summary>Two belts side by side, always opposite ways, both still for a moment before they turn round; nothing off them; the CPUs change over.</summary>
        [Test]
        public void TheBeltsTurnRound()
        {
            var t = Works();
            Assert.AreEqual(2, t.Belts.Count);
            var p = t.AtLap((t.Belts[0].S0 + t.Belts[0].S1) * 0.5);   // (heading south: right is west)
            Vector2 left = p + new Vector2(2.7f, 0f), right = p - new Vector2(2.7f, 0f);
            Assert.AreEqual(1.0, t.BeltK(left, 0.5));
            Assert.AreEqual(1.2, t.BeltK(left, 3.0), 1e-9);
            Assert.AreEqual(0.8, t.BeltK(right, 3.0), 1e-9);
            Assert.AreEqual(1.0, t.BeltK(left, 8.5), "still, before it turns round");
            Assert.AreEqual(0.8, t.BeltK(left, 11.0), 1e-9);
            Assert.AreEqual(1.2, t.BeltK(right, 11.0), 1e-9);
            Assert.AreEqual(t.BeltK(left, 3.0), t.BeltK(left, 3.0 + 16.0 * 4), "the clock alone");
            for (double s = 0.0; s < t.LapLen; s += 1.0)
                if (s < t.Belts[0].S0 - 1.0 || s > t.Belts[0].S1 + 1.0)
                    Assert.AreEqual(1.0, t.BeltK(t.AtLap(s) + new Vector2(2f, 0f), 3.0), "no belt at " + t.AtLap(s));
            var race = new KartRace(new NoHost(), t, "factory") { RaceT = 3.0 };
            Assert.Greater(race.BotBeltAim(right).X, p.X, "over to the one that runs its way");
            Assert.AreEqual(left, race.BotBeltAim(left));
        }

        sealed class NoHost : IKartRaceHost
        {
            public string Lab => "kart_belts";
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

        /// <summary>The rams bite one at a time, left, right, left.</summary>
        [Test]
        public void ThePressesKeepTime()
        {
            var t = Works();
            KartCityTests.HazardsReach(t);
            var rams = t.Hazards.FindAll(h => h.Id == "press");
            Assert.AreEqual(3, rams.Count);
            for (double time = 0.0; time < 20.0; time += 0.02)
                Assert.LessOrEqual(rams.FindAll(h => h.At(time).S == KartHazardState.Active).Count, 1);
        }

        /// <summary>Wherever the sweeper is, the outside of the road is open beside it: 4 m or more of the 9.8 a kart's middle has.</summary>
        [Test]
        public void TheSweeperLeavesTheOutside()
        {
            var t = Works();
            var h = t.Hazards.Find(q => q.Id == "sweeper")!;
            double least = 99.0;
            int met = 0;
            for (double s = t.Cum[FactoryTrack.TowerIn]; s < t.Cum[FactoryTrack.TowerOut]; s += 1.0)
            {
                var c = t.AtLap(s);
                int i = t.RoadDist(c).I;
                var d = (t.Wp[i + 1] - t.Wp[i]).Normalized();
                for (double time = 0.0; time < h.Period; time += 0.1)
                {
                    double run = 0.0, best = 0.0;
                    bool any = false;
                    for (double lat = -4.9; lat <= 4.9; lat += 0.2)
                    {
                        bool hit = h.Hits(c + new Vector2(-d.Y, d.X) * (float)lat, time);
                        any |= hit;
                        run = hit ? 0.0 : run + 0.2;
                        best = Math.Max(best, run);
                    }
                    met += any ? 1 : 0;
                    least = Math.Min(least, best);
                }
            }
            TestContext.WriteLine("the sweeper leaves " + least.ToString("0.0") + " m");
            Assert.Greater(met, 0);
            Assert.GreaterOrEqual(least, 4.0);
        }

        [Test]
        public void EveryoneHasTheirPlace() => KartCityTests.SlotsMatch(Works());

        [Test]
        public void TheMeltdown()
        {
            var t = Works();
            double end = FactoryTrack.MeltPhase + FactoryTrack.MeltWarn + FactoryTrack.MeltOn;
            var ids = new HashSet<string>();
            var quarters = new HashSet<int>();
            foreach (var h in t.Hazards)
                if (h.Period == FactoryTrack.MeltPeriod)
                {
                    ids.Add(h.Id);
                    Assert.GreaterOrEqual(h.Phase, FactoryTrack.MeltPhase, h.Id);
                    Assert.LessOrEqual(h.Phase + h.Warn + h.On, end + 0.01, h.Id);
                    if (h.Shortcut < 0)
                        quarters.Add((int)(t.Cum[t.RoadDist((h.A + h.B) * 0.5f).I] / t.LapLen * 4.0));
                }
            CollectionAssert.AreEquivalent(new[] { "molten_steel", "spill", "rocket" }, ids);
            Assert.GreaterOrEqual(quarters.Count, 3, "all round the lap");
        }
    }
}
