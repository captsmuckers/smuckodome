// STAR STATION (port-only, port/core/Kart/TrackData.Star.cs): the spiral into the core and out again, the hangar, the ring and its tram, the hull,
// the dome, the breach. (Its heights: KartLandTests; its hazards and laps: KartHazardTests.)
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartStarTests
    {
        static SpaceTrack Station() => (SpaceTrack)KartTracks.Make("space")!;

        /// <summary>Degrees round a middle from one lap distance to another (+ = clockwise from above).</summary>
        static double Round(KartTrack t, Vector2 mid, double from, double to)
        {
            double o = 0.0;
            var a = t.AtLap(from) - mid;
            for (double s = from + 0.5; s <= to; s += 0.5)
            {
                var b = t.AtLap(s) - mid;
                o += Math.Atan2(a.X * b.Y - a.Y * b.X, a.Dot(b)) * 180.0 / Math.PI;
                a = b;
            }
            return o;
        }

        /// <summary>More than half way round the ring one way, then half way round the core the other way, and out between the two.</summary>
        [Test]
        public void InToTheCoreAndOutAgain()
        {
            var t = Station();
            Assert.AreEqual(225.0, Round(t, SpaceTrack.Ring, t.Cum[SpaceTrack.RingIn], t.Cum[SpaceTrack.RingOut]), 1.0);
            Assert.Less(Round(t, SpaceTrack.Core, t.Cum[SpaceTrack.CoreIn], t.Cum[SpaceTrack.CoreOut + 1]), -170.0);
            for (double s = t.Cum[SpaceTrack.RingIn]; s < t.Cum[SpaceTrack.RingOut]; s += 1.0)
                Assert.AreEqual(SpaceTrack.RingR, t.AtLap(s).DistanceTo(SpaceTrack.Ring), 1.1, "on the ring");
            for (double s = 0.0; s < t.LapLen; s += 1.0)
                Assert.GreaterOrEqual(t.AtLap(s).DistanceTo(SpaceTrack.Core), SpaceTrack.CoreR + t.W * 0.5 + 2.5, "the core at " + t.AtLap(s));
            // out of the hangar and in again
            var hangar = t.Rooms[0].Floor;
            var doors = new List<string>();
            bool was = hangar.HasPoint(t.AtLap(0.0));
            for (double s = 0.0; s < t.LapLen; s += 0.1)
            {
                var p = t.AtLap(s);
                if (hangar.HasPoint(p) != was)
                    doors.Add(t.Openings.Find(g => KartTrack.Seg(p, g.A, g.B).D < 0.2)?.Id ?? "a wall at " + p);
                was = hangar.HasPoint(p);
            }
            CollectionAssert.AreEqual(new[] { "out", "in" }, doors);
        }

        /// <summary>Up to the hub, up again onto the hull, down through the dome; the ring and the airlock are clear; the dome covers the road it's over.</summary>
        [Test]
        public void TheHullAndTheDome()
        {
            var t = Station();
            foreach (var sh in t.Shells)
                KartCityTests.ShellIsClear(t, sh);
            CollectionAssert.AreEqual(new[] { "ring", "airlock" }, t.Shells.ConvertAll(q => q.Id));
            Assert.Greater(t.Shells[0].S1 - t.Shells[0].S0, 180.0, "the ring");
            Assert.AreEqual(0.0, t.GroundH(t.Wp[SpaceTrack.RingOut - 1]), 0.05);
            Assert.AreEqual(SpaceTrack.HubY, t.GroundH(t.Wp[SpaceTrack.CoreIn + 3]), 0.2);
            Assert.AreEqual(SpaceTrack.HullY, t.GroundH(t.Wp[SpaceTrack.DomeIn - 1].Lerp(t.Wp[SpaceTrack.DomeIn], 0.5)), 0.5);
            double inDome = 0.0;
            for (double s = t.Cum[SpaceTrack.DomeIn]; s < t.Cum[SpaceTrack.DomeOut]; s += 1.0)
                if (t.AtLap(s).DistanceTo(SpaceTrack.Dome) < SpaceTrack.DomeR)
                    inDome += 1.0;
            Assert.GreaterOrEqual(inDome, 65.0);
            foreach (var p in t.Shortcuts[0].Pts)
                Assert.Greater(p.DistanceTo(SpaceTrack.Dome), SpaceTrack.DomeR + 3.5, "the chute is outside the dome");
            Assert.Greater(t.Rooms[0].Floor.Position.X + t.Rooms[0].Floor.Size.X, 0f);
        }

        /// <summary>The tram goes round the outer rail against the karts, only ever where the road is, and leaves the inner half of it.</summary>
        [Test]
        public void TheTramKeepsToItsRail()
        {
            var t = Station();
            KartCityTests.HazardsReach(t);
            var h = t.Hazards.Find(q => q.Id == "tram")!;
            double least = 99.0, first = -1.0, last = -1.0;
            for (double time = h.Phase + h.Warn; time < h.Phase + h.Warn + h.On; time += 0.05)
            {
                var c = h.Pos(time);
                var rd = t.RoadDist(c);
                Assert.That(rd.I, Is.InRange(SpaceTrack.RingIn, SpaceTrack.RingOut - 1), "on the ring's road at " + c);
                Vector2 a = t.Wp[rd.I], d = (t.Wp[rd.I + 1] - a).Normalized(), r = new Vector2(-d.Y, d.X);
                double s = t.Cum[rd.I] + (c - a).Dot(d);
                first = first < 0.0 ? s : first;
                last = s;
                double run = 0.0, best = 0.0;
                for (double lat = -4.6; lat <= 4.6; lat += 0.2)
                {
                    run = h.Hits(a + d * (float)(c - a).Dot(d) + r * (float)lat, time) ? 0.0 : run + 0.2;
                    best = Math.Max(best, run);
                }
                least = Math.Min(least, best);
            }
            TestContext.WriteLine("the tram leaves " + least.ToString("0.0") + " m; from " + first.ToString("0") + " to " + last.ToString("0") + " m round");
            Assert.GreaterOrEqual(least, 4.0);
            Assert.Greater(first - last, 150.0, "against the karts");
        }

        /// <summary>Anywhere on the ring, at any moment of ten minutes, there's a way past the tram and the lasers together.</summary>
        [Test]
        public void TheTramAndTheLasersNeverShutTheRing()
        {
            var t = Station();
            double least = 99.0;
            string where = "";
            for (double s = t.Cum[SpaceTrack.RingIn]; s < t.Cum[SpaceTrack.RingOut + 1]; s += 2.0)
            {
                var c = t.AtLap(s);
                int i = t.RoadDist(c).I;
                var d = (t.Wp[i + 1] - t.Wp[i]).Normalized();
                for (double time = 0.0; time < 600.0; time += 0.25)
                {
                    var on = t.Hazards.FindAll(h => h.Shortcut < 0 && h.At(time).S == KartHazardState.Active && h.Pos(time).DistanceTo(c) < 12.0);
                    if (on.Count == 0)
                        continue;
                    double run = 0.0, best = 0.0;
                    for (double lat = -4.6; lat <= 4.6; lat += 0.2)
                    {
                        var p = c + new Vector2(-d.Y, d.X) * (float)lat;
                        run = on.Exists(h => h.Hits(p, time)) ? 0.0 : run + 0.2;
                        best = Math.Max(best, run);
                    }
                    if (best < least)
                    {
                        least = best;
                        where = c + " at " + time;
                    }
                }
            }
            TestContext.WriteLine("tightest on the ring: " + least.ToString("0.0") + " m, " + where);
            Assert.GreaterOrEqual(least, 2.4, where);
        }

        [Test]
        public void EveryoneHasTheirPlace() => KartCityTests.SlotsMatch(Station());

        [Test]
        public void TheBreach()
        {
            var t = Station();
            double end = SpaceTrack.BreachPhase + SpaceTrack.BreachWarn + SpaceTrack.BreachOn;
            var ids = new HashSet<string>();
            var quarters = new HashSet<int>();
            foreach (var h in t.Hazards)
                if (h.Period == SpaceTrack.BreachPeriod)
                {
                    ids.Add(h.Id);
                    Assert.GreaterOrEqual(h.Phase, SpaceTrack.BreachPhase, h.Id);
                    Assert.LessOrEqual(h.Phase + h.Warn + h.On, end + 0.01, h.Id);
                    if (h.Shortcut < 0)
                        quarters.Add((int)(t.Cum[t.RoadDist(h.Spots != null ? h.Spots[0] : h.A).I] / t.LapLen * 4.0));
                }
            CollectionAssert.AreEquivalent(new[] { "vacuum", "rupture", "meteor" }, ids);
            Assert.AreEqual(4, quarters.Count, "all round the lap");
        }
    }
}
