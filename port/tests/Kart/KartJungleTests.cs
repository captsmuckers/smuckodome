// JUNGLE RUINS (port-only, port/core/Kart/TrackData.Jungle.cs): the river in its bed, the ford, the waterfall, the temple's chamber and what's
// under it, the snakes, the flood. (Its slopes and tunnel walls: KartDipTests; its hazards and laps: KartHazardTests.)
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartJungleTests
    {
        static JungleTrack Ruins() => (JungleTrack)KartTracks.Make("jungle")!;

        /// <summary>The shortcut with the road's own waypoints at its ends.</summary>
        static List<Vector2> Cut(KartTrack t)
        {
            var o = new List<Vector2>(t.Shortcuts[0].Pts) { t.Wp[t.Shortcuts[0].To] };
            o.Insert(0, t.Wp[t.Shortcuts[0].From]);
            return o;
        }

        /// <summary>The road and the shortcut go through the river's shallows, never its deep water; the banks are too gentle to throw a kart.</summary>
        [Test]
        public void TheRiverIsForded()
        {
            var t = Ruins();
            double wet = 0.0, deepest = 0.0, cutWet = 0.0, bend = 0.0, steep = 0.0;
            for (double s = 0.0; s < t.LapLen; s += 0.5)
            {
                if (t.Dips[0].DepthAt(s) > 0.0)
                    continue;
                var p = t.AtLap(s);
                double y = t.GroundH(p);
                deepest = Math.Min(deepest, y);
                if (y < JungleTrack.WaterY)
                {
                    wet += 0.5;
                    Assert.Less(KartTrack.Seg(p, t.Wp[JungleTrack.FordIn], t.Wp[JungleTrack.FordIn + 1]).D, 3.0, "wet only in the ford, not at " + p);
                }
            }
            Vector2 a = t.Wp[JungleTrack.FordIn - 1], b = t.Wp[JungleTrack.FordIn + 1];
            double L = a.DistanceTo(b);
            double Y(double u) => t.GroundH(a.Lerp(b, u / L));
            for (double u = 1.0; u < L - 1.0; u += 0.1)
            {
                steep = Math.Max(steep, Math.Abs(Y(u + 0.1) - Y(u - 0.1)) / 0.2);
                bend = Math.Max(bend, (2.0 * Y(u) - Y(u - 0.5) - Y(u + 0.5)) / 0.25);
            }
            var cut = Cut(t);
            for (int i = 0; i < cut.Count - 1; i++)
                for (double u = 0.0; u < 1.0; u += 0.5 / cut[i].DistanceTo(cut[i + 1]))
                    cutWet += t.GroundH(cut[i].Lerp(cut[i + 1], u)) < JungleTrack.WaterY ? 0.5 : 0.0;
            TestContext.WriteLine("ford: " + wet.ToString("0") + " m of water on the road, at most " + (JungleTrack.WaterY - deepest).ToString("0.00") + " m deep, banks "
                + (Math.Atan(steep) * 180.0 / Math.PI).ToString("0.0") + " degrees; " + cutWet.ToString("0") + " m of the shortcut in it");
            Assert.GreaterOrEqual(wet, 25.0);
            Assert.GreaterOrEqual(cutWet, 30.0);
            Assert.AreEqual(JungleTrack.BedY, deepest, 0.01);
            Assert.Greater(deepest, t.FallY + 0.5, "shallow");
            foreach (var tune in KartTune.Sets)
                Assert.Less(tune.PadTop * tune.PadTop * bend, 9.8 * tune.Gravity, tune.Name + ": the bank's top holds a kart at full boost");
            foreach (var r in new[] { JungleTrack.Pool, JungleTrack.Deep })
                Assert.IsTrue(t.IsWater(r.GetCenter()), "deep water at " + r.GetCenter());
        }

        /// <summary>The road goes along behind the curtain, the shortcut through it once; the rock and the snake's coils are off the road.</summary>
        [Test]
        public void TheWaterfallAndTheSnakesArches()
        {
            var t = Ruins();
            CollectionAssert.AreEqual(new[] { "great_snake", "waterfall", "flooded_tunnel" }, t.Shells.ConvertAll(q => q.Id));
            foreach (var sh in t.Shells)
            {
                Assert.GreaterOrEqual(sh.High, 6.0, sh.Id);
                Assert.GreaterOrEqual(sh.S1 - sh.S0, 20.0, sh.Id);
                var (l, r) = t.ShellWalls(sh);
                foreach (var w in new[] { l, r })
                    for (int i = 0; i < w.Count - 1; i++)
                        for (double u = 0.0; u <= 1.0; u += 0.02)
                            Assert.GreaterOrEqual(t.RoadDist(w[i].Lerp(w[i + 1], u)).D - t.W * 0.5, 2.95, sh.Id);
            }
            KartCityTests.ShellIsClear(t, t.Shells[0]);
            KartCityTests.ShellIsClear(t, t.Shells[2]);
            // the curtain is the fall's left wall
            var (left, _) = t.ShellWalls(t.Shells[1]);
            foreach (var p in left)
                Assert.Less(KartTrack.Seg(p, JungleTrack.FallsA, JungleTrack.FallsB).D, 1.0, "the curtain at " + p);
            int through = 0;
            bool Behind(Vector2 p) => p.Y < JungleTrack.FallsA.Y;
            var cut = Cut(t);
            for (int i = 0; i < cut.Count - 1; i++)
                if (Behind(cut[i]) != Behind(cut[i + 1]))
                {
                    through++;
                    var p = cut[i].Lerp(cut[i + 1], (JungleTrack.FallsA.Y - cut[i].Y) / (cut[i + 1].Y - cut[i].Y));
                    Assert.That(p.X, Is.InRange(JungleTrack.FallsA.X + t.Shortcuts[0].W * 0.5, JungleTrack.FallsB.X), "out through the water");
                }
            Assert.AreEqual(1, through);
            for (double s = 0.0; s < t.LapLen; s += 0.5)
                Assert.Greater(KartTrack.Seg(t.AtLap(s), JungleTrack.FallsA, JungleTrack.FallsB).D, t.W * 0.5 + 2.9, "the main road is never in the fall");
        }

        /// <summary>In at the door, round the idol, down the stair under the far wall; the pyramid touches no other road; no stretch of the lap is
        /// over the vault or the tunnel.</summary>
        [Test]
        public void ThroughTheTempleAndUnderIt()
        {
            var t = Ruins();
            var room = t.Rooms[0].Floor;
            var ins = new List<string>();
            bool was = false;
            double inside = 0.0;
            for (double s = 0.0; s < t.LapLen; s += 0.1)
            {
                var p = t.AtLap(s);
                bool now = room.HasPoint(p);
                inside += now ? 0.1 : 0.0;
                if (now != was)
                    ins.Add(t.Openings.Find(g => KartTrack.Seg(p, g.A, g.B).D < 0.2)?.Id ?? "a wall at " + p);
                was = now;
                if (JungleTrack.Pyramid.HasPoint(p))
                    Assert.IsTrue(s > t.Cum[JungleTrack.FallsOut] && s < t.Cum[JungleTrack.StairFoot + 1], "the pyramid is on the road at " + p);
                Assert.Greater(p.DistanceTo(JungleTrack.Idol), JungleTrack.IdolR + t.W * 0.5 + 3.0, "the idol");
            }
            CollectionAssert.AreEqual(new[] { "door", "stair" }, ins);
            Assert.GreaterOrEqual(inside, 70.0, "a long way through it");
            foreach (var p in Cut(t))
                Assert.IsFalse(JungleTrack.Pyramid.HasPoint(p));
            Vector2 q = JungleTrack.Pyramid.Position, z = q + JungleTrack.Pyramid.Size;
            Assert.IsTrue(room.Position.X - q.X >= 19.9 && room.Position.Y - q.Y >= 19.9 && z.X - room.Position.X - room.Size.X >= 19.9 && z.Y - room.Position.Y - room.Size.Y >= 19.9);
            var dip = t.Dips[0];
            Assert.AreEqual(-dip.Depth, t.GroundH(t.Wp[JungleTrack.StairFoot]), 0.01);
            Assert.AreEqual(-dip.Depth, t.GroundH(t.Wp[JungleTrack.SinkFoot - 1]), 0.01);
            Assert.AreEqual(0.0, t.GroundH(t.Wp[JungleTrack.StairTop]), 0.05);
            Assert.AreEqual(0.0, t.GroundH(t.Wp[JungleTrack.SinkTop]), 0.05);
            Assert.GreaterOrEqual(dip.RoofAt - 1.0, 6.0, "6 m clear under a metre of roof");
            for (double s = dip.S0; s < dip.S1; s += 1.0)
                for (double o = 0.0; o < t.LapLen; o += 1.0)
                    if (o < dip.S0 - 40.0 || o > dip.S1 + 40.0)
                        Assert.Greater(t.AtLap(s).DistanceTo(t.AtLap(o)), dip.HalfW + t.W * 0.5 + 3.0, "under the road at " + t.AtLap(o));
            var tunnel = t.Shells.Find(k => k.Id == "flooded_tunnel")!;
            for (double s = tunnel.S0; s <= tunnel.S1; s += 1.0)
                Assert.IsTrue(dip.RoofedAt(s), "the tunnel is all underground");
            Assert.Less(tunnel.HalfW, dip.HalfW);
            Assert.LessOrEqual(tunnel.High, dip.Depth - 1.0);
            foreach (var h in t.Hazards)
                if (Array.IndexOf(new[] { "darts", "stone_wheel", "falling_block", "electric_eel" }, h.Id) >= 0)
                    foreach (var p in new[] { h.A, h.B })
                        Assert.AreEqual(-dip.Depth, t.GroundH(p), 0.01, h.Id + " is on the vault's floor");
            foreach (var at in new[] { JungleTrack.Camp })
                for (double u = 0.0; u <= 1.0; u += 0.05)
                    for (double w = 0.0; w <= 1.0; w += 0.05)
                    {
                        var p = at.Position + new Vector2(at.Size.X * (float)u, at.Size.Y * (float)w);
                        Assert.IsTrue(t.RoadDist(p).D - t.W * 0.5 >= 3.0 && t.DipAt(p).Dip == null, "the camp at " + p);
                    }
            foreach (double z0 in JungleTrack.Heads)
                foreach (double side in new[] { -1.0, 1.0 })
                    Assert.GreaterOrEqual(t.RoadDist(new Vector2((float)(side * JungleTrack.HeadOff), (float)-z0)).D - t.W * 0.5, 5.0, "a stone head");
        }

        [Test]
        public void EveryoneHasTheirPlace() => KartCityTests.SlotsMatch(Ruins());

        /// <summary>Every hazard reaches the road. A snake starts off it, gets its nose just over the middle and leaves the other side open.</summary>
        [Test]
        public void TheSnakesStrikeAcross()
        {
            var t = Ruins();
            KartCityTests.HazardsReach(t);
            var snakes = t.Hazards.FindAll(h => h.Strike);
            CollectionAssert.AreEqual(new[] { "great_snake", "temple_snake" }, snakes.ConvertAll(h => h.Id));
            foreach (var h in snakes)
            {
                Assert.GreaterOrEqual(t.RoadDist(h.A + h.Dir * (float)h.HalfL).D - t.W * 0.5, 1.0, h.Id + " waits off the road");
                Assert.LessOrEqual(t.RoadDist(h.B + h.Dir * (float)h.HalfL).D, 1.0, h.Id + " reaches the middle");
                Assert.GreaterOrEqual(h.Warn, 1.5);
            }
        }

        /// <summary>The flood: it's all round the lap, everything in it starts after the gong and is over when it is, the shortcut is shut for the whole
        /// of it and the trees leave a way through the ford.</summary>
        [Test]
        public void TheFlood()
        {
            var t = Ruins();
            double end = JungleTrack.FloodPhase + JungleTrack.FloodWarn + JungleTrack.FloodOn;
            var quarters = new HashSet<int>();
            var ids = new HashSet<string>();
            foreach (var h in t.Hazards)
                if (h.Period == JungleTrack.FloodPeriod)
                {
                    ids.Add(h.Id);
                    Assert.GreaterOrEqual(h.Phase, JungleTrack.FloodPhase, h.Id);
                    Assert.LessOrEqual(h.Phase + h.Warn + h.On, end + 0.01, h.Id);
                    if (h.Shortcut < 0)
                        quarters.Add((int)(t.Cum[t.RoadDist((h.A + h.B) * 0.5f).I] / t.LapLen * 4.0));
                }
            CollectionAssert.AreEquivalent(new[] { "torrent", "drift_tree", "surge", "stray_crocodile" }, ids);
            Assert.AreEqual(4, quarters.Count, "all round the lap");
            var trees = t.Hazards.FindAll(h => h.Id == "drift_tree");
            int most = 0;
            for (double time = 0.0; time < 60.0; time += 0.05)
                most = Math.Max(most, trees.FindAll(h => h.At(time).S == KartHazardState.Active && t.RoadDist(h.Pos(time)).D < t.W * 0.5).Count);
            TestContext.WriteLine("at most " + most + " trees on the ford at once");
            Assert.That(most, Is.InRange(1, 3));
        }
    }
}
