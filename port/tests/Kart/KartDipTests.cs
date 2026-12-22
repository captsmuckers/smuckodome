// Roads below the ground (port-only, port/core/Kart/KartDips.cs): Ghoul Manor's catacombs. The slopes, no steps, nobody on the
// road counts as fallen on any track, the walls' line, and the rescue from the grass on top.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartDipTests
    {
        /// <summary>Every dip of every track: (track, which one).</summary>
        static IEnumerable<TestCaseData> AllDips()
        {
            foreach (var id in KartTracks.Ids)
            {
                var t = KartTracks.Make(id)!;
                for (int k = 0; k < t.Dips.Count; k++)
                    yield return new TestCaseData(id, k).SetArgDisplayNames(id, t.Dips[k].Id);
            }
        }

        static HauntedTrack Manor() => (HauntedTrack)KartTracks.Make("haunted")!;

        /// <summary>Every spot of the main road out to lat metres either side: its place, lap distance, direction, side.</summary>
        static IEnumerable<(Vector2 P, double S, Vector2 D, double Lat)> Road(KartTrack t, double lat, double step = 0.5)
        {
            for (int i = 0; i < t.Wp.Count; i++)
            {
                Vector2 a = t.Wp[i], b = t.Wp[(i + 1) % t.Wp.Count];
                double len = Vector2.Distance(a, b);
                var d = (b - a) / (float)len;
                for (double u = 0.0; u < len; u += step)
                    for (double l = -lat; l <= lat + 1e-6; l += 0.5)
                        yield return (a + d * (float)u + new Vector2(-d.Y, d.X) * (float)l, t.Cum[i] + u, d, l);
            }
        }

        [Test]
        public void TheCatacombsRampsStartAtTheirWaypoints()
        {
            var t = Manor();
            Assert.AreEqual(t.Cum[HauntedTrack.GraveTop], t.Dips[0].S0, 0.01);
            Assert.AreEqual(t.Cum[HauntedTrack.ClimbTop] + 1.0, t.Dips[0].S1, 0.01);
        }

        [TestCaseSource(nameof(AllDips))]
        public void TheRampsAreEased(string id, int which)
        {
            var t = KartTracks.Make(id)!;
            var dip = t.Dips[which];
            double steep = 0.0, bend = 0.0, level = 0.0, roofed = 0.0;
            const double H = 0.05;
            for (double s = dip.S0 - 5.0; s < dip.S1 + 5.0; s += H)
            {
                double y0 = dip.DepthAt(s - H), y1 = dip.DepthAt(s), y2 = dip.DepthAt(s + H);
                steep = Math.Max(steep, Math.Abs(y2 - y0) / (2.0 * H));
                bend = Math.Max(bend, (y2 - 2.0 * y1 + y0) / (H * H));   // (over a crest: the road falls away)
                level += y1 >= dip.Depth - 1e-6 ? H : 0.0;
                roofed += dip.RoofedAt(s) ? H : 0.0;
            }
            Assert.AreEqual(8.0, dip.DepthAt((dip.S0 + dip.S1) * 0.5), 1e-6);
            Assert.LessOrEqual(Math.Atan(steep) * 180.0 / Math.PI, 17.0);
            // over the crest at full boost the kart's own gravity (KartTune.Gravity) holds it down
            foreach (var tune in KartTune.Sets)
                Assert.Less(tune.PadTop * tune.PadTop * bend, 9.8 * tune.Gravity, tune.Name + ": crest curve " + bend + " at " + tune.PadTop + " m/s");
            Assert.GreaterOrEqual(level, 50.0, "level floor");
            TestContext.WriteLine("steepest " + (Math.Atan(steep) * 180.0 / Math.PI).ToString("0.0") + " degrees, ramps " + dip.RampLen.ToString("0.0")
                + " m, level " + level.ToString("0") + " m, roofed " + roofed.ToString("0") + " m, underground in all " + (dip.S1 - dip.S0).ToString("0") + " m, lap " + t.LapLen.ToString("0"));
        }

        /// <summary>No steps or cliffs anywhere a kart can drive between the walls: half a metre any way changes the height by no more
        /// than a steep ramp would.</summary>
        [TestCaseSource(nameof(AllDips))]
        public void NoStepsAcrossTheFloor(string id, int which)
        {
            var t = KartTracks.Make(id)!;
            double worst = 0.0;
            string where = "";
            double wall = t.Dips[which].HalfW - 0.1;
            foreach (var (p, _, _, _) in Road(t, wall))
                foreach (var q in new[] { new Vector2(0.5f, 0f), new Vector2(0f, 0.5f) })
                {
                    if (t.RoadDist(p + q).D > wall)
                        continue;
                    double k = Math.Abs(t.GroundH(p + q) - t.GroundH(p)) / 0.5;
                    if (k > worst)
                    {
                        worst = k;
                        where = p + " " + t.GroundH(p) + " to " + t.GroundH(p + q);
                    }
                }
            TestContext.WriteLine("steepest between the walls: " + worst.ToString("0.00") + " at " + where);
            Assert.LessOrEqual(worst, 0.36, where);
        }

        [Test]
        public void NobodyOnTheRoadHasFallen()
        {
            foreach (var id in KartTracks.Ids)
            {
                var t = KartTracks.Make(id)!;
                foreach (var (p, _, _, _) in Road(t, t.W * 0.5, 1.0))
                    if (!t.IsWater(p))
                    {
                        Assert.IsFalse(t.Fallen(p, t.GroundH(p) + 0.3), id + " at " + p);
                        Assert.IsFalse(t.OnRoof(p, t.GroundH(p) + 0.42), id + " at " + p);
                        Assert.IsFalse(t.OnRoof(p, t.GroundH(p) + 2.5), id + " hopping at " + p);
                    }
                foreach (var b in t.BoxSpots())
                    Assert.IsFalse(t.Fallen(new Vector2(b.X, b.Z), b.Y), id + " a box");
                Assert.IsTrue(t.Fallen(new Vector2(900, 900), t.FallY - 0.01), id + ": off the world");
            }
            var m = Manor();
            Assert.IsTrue(m.Fallen(new Vector2(29, -18), -1.7), "the pond still works");
            var deep = m.AtLap((m.Dips[0].S0 + m.Dips[0].S1) * 0.5);
            Assert.IsFalse(m.Fallen(deep, -9.0));
            Assert.IsTrue(m.Fallen(deep, -9.7), "through the catacombs' floor");
        }

        [TestCaseSource(nameof(AllDips))]
        public void TheTunnelsWallsStandOffTheRoad(string id, int which)
        {
            var t = KartTracks.Make(id)!;
            var dip = t.Dips[which];
            double least = 99.0, bank = 99.0;
            string where = "";
            // (they start where the ramp is a step down, not at the bend at its top)
            var sides = new[] { t.Offset(dip.S0 + 4.0, dip.S1 - 4.0, -dip.HalfW), t.Offset(dip.S0 + 4.0, dip.S1 - 4.0, dip.HalfW) };
            foreach (var w in sides)
                for (int i = 0; i < w.Count - 1; i++)
                    for (double u = 0.0; u <= 1.0; u += 0.02)
                    {
                        var p = Vector2.Lerp(w[i], w[i + 1], (float)u);
                        double d = t.RoadDist(p).D - t.W * 0.5;
                        if (d < least)
                        {
                            least = d;
                            where = p.ToString();
                        }
                    }
            // the earth between one part of the tunnel and the next, and the pond
            for (int i = 0; i < sides[0].Count - 1; i++)
                for (int j = 0; j < sides[1].Count - 1; j++)
                    bank = Math.Min(bank, KartTrack.Seg(sides[0][i], sides[1][j], sides[1][j + 1]).D);
            TestContext.WriteLine("nearest wall " + least.ToString("0.00") + " m off the road's edge at " + where + "; walls at least " + bank.ToString("0.0") + " m apart");
            Assert.GreaterOrEqual(least, 2.95, where);
            Assert.GreaterOrEqual(bank, 2.0 * dip.HalfW - 0.1);
            foreach (var h in t.Hazards)
                if (Array.IndexOf(new[] { "skulls", "arms", "cart", "censer", "sparks", "express", "pipe", "gator" }, h.Id) >= 0)
                    Assert.AreEqual(-dip.Depth, t.GroundH((h.A + h.B) * 0.5f), 0.01, h.Id + " is on the level floor");
        }

        sealed class Body : IKartBody
        {
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public Vector3 BasisZ { get; set; } = Vector3.UnitZ;
        }

        sealed class Host : IKartRaceHost
        {
            public string Lab => "kart_dip";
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

        /// <summary>On the grass right over the catacombs: rescued quickly, and put back on the road below, not on the grass. On the
        /// road at the same spot: left alone.</summary>
        [Test]
        public void TheGrassOverTheCatacombsIsOffTheCourse()
        {
            var t = Manor();
            var p = t.AtLap(t.Cum[23] + 1.0);
            foreach (var (y, roof) in new[] { (0.42, true), (t.GroundH(p) + 0.42, false) })
            {
                var race = new KartRace(new Host(), t, "haunted");
                var r = race.Add(new KartRacer { Pid = 2, Cpu = true, Kart = new Body() });
                for (double s = 0.0; s < t.Cum[23]; s += 0.5)   // (round to there: through the gates)
                    race.Progress(r, t.AtLap(s));
                double time = 0.0;
                bool hit = false;
                for (; time < 2.0 && !hit; time += 1.0 / 60.0)
                {
                    race.Progress(r, p);
                    hit = race.OffTrack(r, p, 1.0 / 60.0, t.OnRoof(p, y));
                }
                Assert.AreEqual(roof, hit, "at height " + y);
                if (!roof)
                    continue;
                Assert.Less(time, KartRace.OffHardT + 0.1);
                int wp = race.BehindWp(r, race.RescueS(r));
                Assert.AreEqual(HauntedTrack.GraveFoot, wp, "the last waypoint through a gate");
                Assert.AreEqual(-8.0 + 0.9, t.G3(t.Wp[wp], 0.9).Y, 0.1, "down on the road");
            }
        }
    }
}
