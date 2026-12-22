// GRIDLOCK (port-only, port/core/Kart/TrackData.Gridlock.cs): under the city and through the hotel, nothing over anything else. (Its slopes
// and tunnel walls: KartDipTests; its hazards and laps: KartHazardTests.) And the checks the park shares with it.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartCityTests
    {
        static AlleyTrack City() => (AlleyTrack)KartTracks.Make("alley")!;

        [Test]
        public void DownTwiceAndUpAgain()
        {
            var t = City();
            foreach (var (k, top, foot, up) in new[] { (0, AlleyTrack.SubwayTop, AlleyTrack.SubwayFoot, AlleyTrack.SubwayUp), (1, AlleyTrack.SewerTop, AlleyTrack.SewerFoot, AlleyTrack.SewerUp) })
            {
                Assert.AreEqual(0.0, t.GroundH(t.Wp[top]), 0.05);
                Assert.AreEqual(-8.0, t.GroundH(t.Wp[foot]), 0.01);
                Assert.AreEqual(0.0, t.GroundH(t.Wp[up]), 0.05);
                Assert.GreaterOrEqual(t.Dips[k].RoofAt - 1.0, 6.0, "6 m clear under a metre of roof");
            }
            Assert.Greater(t.Dips[1].S0 - t.Dips[0].S1, 30.0, "daylight between them");
            // no stretch of road over another: nothing within a tunnel's width but its own road
            foreach (var dip in t.Dips)
                for (double s = dip.S0; s < dip.S1; s += 1.0)
                    for (double z = 0.0; z < t.LapLen; z += 1.0)
                        if (z < dip.S0 - 30.0 || z > dip.S1 + 30.0)
                            Assert.Greater(t.AtLap(s).DistanceTo(t.AtLap(z)), dip.HalfW + t.W * 0.5 + 3.0, dip.Id + " under the road at " + t.AtLap(z));
            foreach (var h in t.Hazards)
                if (Array.IndexOf(new[] { "cab", "steam", "hydrant", "garbage_truck", "wrecking_ball", "wet_cement", "cab_rank", "hot_dog_cart", "commuters" }, h.Id) >= 0)
                    foreach (var p in h.Spots ?? new[] { h.A, h.B })
                        Assert.AreEqual(0.0, t.GroundH(p), 0.35, h.Id + " is up in the street at " + p);
        }

        /// <summary>The shortcut goes in at the hotel's front and out at its side; the main road never does. The train is under the
        /// city.</summary>
        [Test]
        public void TheHotelAndTheTrain()
        {
            var t = City();
            var lobby = t.Rooms[0].Floor;
            for (double s = 0.0; s < t.LapLen; s += 0.5)
                Assert.IsFalse(lobby.HasPoint(t.AtLap(s)));
            var sc = t.Shortcuts[0];
            var pts = new List<Vector2>(sc.Pts) { t.Wp[sc.To] };
            pts.Insert(0, t.Wp[sc.From]);
            int doors = 0;
            bool was = false;
            for (int i = 0; i < pts.Count - 1; i++)
                for (double u = 0.0; u < 1.0; u += 0.002)
                {
                    var p = pts[i].Lerp(pts[i + 1], u);
                    bool inside = lobby.HasPoint(p);
                    if (inside != was)
                    {
                        doors++;
                        Assert.IsTrue(t.Openings.Exists(g => KartTrack.Seg(p, g.A, g.B).D < 0.2), "through a door at " + p);
                    }
                    was = inside;
                }
            Assert.AreEqual(2, doors);
            var train = t.Shells.Find(q => q.Id == "train")!;
            ShellIsClear(t, train);
            Assert.GreaterOrEqual(train.S1 - train.S0, 20.0);
            for (double s = train.S0; s <= train.S1; s += 1.0)
                Assert.AreEqual(-8.0, t.GroundH(t.AtLap(s)), 0.01);
            Assert.LessOrEqual(train.High, t.Dips[0].Depth - 1.0);
            for (double u = 0.0; u <= 1.0; u += 0.05)
                for (double w = 0.0; w <= 1.0; w += 0.05)
                {
                    var p = AlleyTrack.Site.Position + new Vector2(AlleyTrack.Site.Size.X * (float)u, AlleyTrack.Site.Size.Y * (float)w);
                    Assert.GreaterOrEqual(t.RoadDist(p).D - t.W * 0.5, 3.0, "the half-built tower at " + p);
                    Assert.IsNull(t.DipAt(p).Dip);
                }
        }

        [Test]
        public void EveryoneHasTheirPlace() => SlotsMatch(City());

        /// <summary>The express really takes one side of the road, on the level floor, and leaves the other.</summary>
        [Test]
        public void TheExpressTakesOneSide()
        {
            var t = City();
            HazardsReach(t);
            var h = t.Hazards.Find(q => q.Id == "express")!;
            Vector2 a = t.Wp[14], d = (t.Wp[15] - a).Normalized(), r = new Vector2(-d.Y, d.X);
            double shut = 0.0;
            for (double time = h.Phase + h.Warn; time < h.Phase + h.Warn + h.On; time += 0.05)
            {
                var nose = h.Pos(time) + h.Dir * (float)h.HalfL;
                Assert.Less(nose.Y, h.A.Y + 0.1);
                for (double u = 0.0; u < 20.0; u += 1.0)
                    for (double lat = -3.6; lat <= 3.6; lat += 0.2)
                        if (h.Hits(a + d * (float)u + r * (float)lat, time))
                        {
                            Assert.Greater(lat, 0.0, "only its own side");
                            shut = Math.Max(shut, 3.65 - lat + 0.2);
                        }
            }
            TestContext.WriteLine("the express takes " + shut.ToString("0.0") + " m of the 7.3 a kart's middle has");
            Assert.GreaterOrEqual(shut, 2.0);
        }

        // ------------------------------------------------------------------ shared with the park

        internal static void ShellIsClear(KartTrack t, KartShell sh)
        {
            var (l, r) = t.ShellWalls(sh);
            double least = 99.0, cut = 99.0;
            foreach (var w in new[] { l, r })
                for (int i = 0; i < w.Count - 1; i++)
                    for (double u = 0.0; u <= 1.0; u += 0.02)
                    {
                        var p = w[i].Lerp(w[i + 1], u);
                        least = Math.Min(least, t.RoadDist(p).D - t.W * 0.5);
                        foreach (var sc in t.Shortcuts)
                        {
                            var pts = new List<Vector2>(sc.Pts) { t.Wp[sc.To] };
                            pts.Insert(0, t.Wp[sc.From]);
                            for (int k = 0; k < pts.Count - 1; k++)
                                cut = Math.Min(cut, KartTrack.Seg(p, pts[k], pts[k + 1]).D - sc.W * 0.5);
                        }
                    }
            TestContext.WriteLine(sh.Id + ": " + (sh.S1 - sh.S0).ToString("0") + " m long, walls " + least.ToString("0.0") + " m off the road, " + cut.ToString("0.0") + " off a shortcut, " + sh.High + " m high");
            Assert.GreaterOrEqual(least, 2.95, sh.Id);
            Assert.GreaterOrEqual(cut, 1.0, sh.Id);
            Assert.GreaterOrEqual(sh.High, 6.0, sh.Id);
        }

        /// <summary>Every slot has a name of its own and a size, and the hazards they name are there.</summary>
        internal static void SlotsMatch(KartTrack t)
        {
            var seen = new HashSet<string>();
            foreach (var s in t.Slots)
            {
                Assert.IsTrue(seen.Add(s.Id), s.Id);
                Assert.IsTrue(s.Size.X > 0f && s.Size.Y > 0f && s.Size.Z > 0f && s.Count > 0 && s.Moves != "", s.Id);
                Assert.IsTrue(s.Hazard == "" || t.Hazards.Exists(h => h.Id == s.Hazard), s.Id + ": no hazard " + s.Hazard);
            }
        }

        /// <summary>Every hazard gets to where the karts are.</summary>
        internal static void HazardsReach(KartTrack t)
        {
            foreach (var h in t.Hazards)
            {
                var line = new List<Vector2>();
                if (h.Shortcut >= 0)
                    line.AddRange(t.Shortcuts[h.Shortcut].Pts);
                else
                {
                    line.AddRange(t.Wp);
                    line.Add(t.Wp[0]);
                }
                double grow = h.Shortcut >= 0 ? 0.0 : t.W * 0.5 - 1.0;
                bool hit = false;
                for (int i = 0; i < line.Count - 1 && !hit; i++)
                    for (double u = 0.0; u < 1.0 && !hit; u += 0.02)
                        for (double time = h.Phase + h.Warn; time < h.Phase + h.Period * (h.Spots?.Length ?? 1) && !hit; time += 0.1)
                            hit = h.At(time).S == KartHazardState.Active && h.Reaches(line[i].Lerp(line[i + 1], u), time, grow);
                Assert.IsTrue(hit, h.Id + " at " + h.A + " never reaches the road");
            }
        }
    }
}
