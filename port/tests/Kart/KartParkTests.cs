// The national park (port-only, port/core/Kart/TrackData.Park.cs): the hills in its heightmap, the lake jump, the shells standing on
// the road, the stampede.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartParkTests
    {
        static ParkTrack Park() => (ParkTrack)KartTracks.Make("park")!;
        static double Deg(double rise) => Math.Atan(rise) * 180.0 / Math.PI;

        /// <summary>The ground is where the plan puts the road, right across it: no steps, no tilt, no slope over 17 degrees; the lookout
        /// is 24 m up, the grid flat, the bridge level.</summary>
        [Test]
        public void TheRoadLiesOnTheLand()
        {
            var t = Park();
            double off = 0.0, along = 0.0, tilt = 0.0, line = 0.0;
            string where = "";
            for (int i = 0; i < t.Wp.Count; i++)
            {
                Vector2 a = t.Wp[i], b = t.Wp[(i + 1) % t.Wp.Count];
                var d = (b - a).Normalized();
                var r = new Vector2(-d.Y, d.X);
                double len = a.DistanceTo(b);
                for (double u = 0.0; u < len; u += 0.5)
                {
                    var c = a + d * (float)u;
                    double e = t.W * 0.5;
                    tilt = Math.Max(tilt, Math.Abs(t.GroundH(c + r * (float)e) - t.GroundH(c - r * (float)e)) / t.W);
                    line = Math.Max(line, Math.Abs(t.ProfAt(t.Cum[i] + u + 0.5) - t.ProfAt(t.Cum[i] + u - 0.5)));
                    for (double lat = -e; lat <= e; lat += 1.0)
                    {
                        var p = c + r * (float)lat;
                        off = Math.Max(off, Math.Abs(t.GroundH(p) - t.ProfAt(t.Cum[i] + u)));
                        double k = Math.Abs(t.GroundH(p + d) - t.GroundH(p));
                        if (k > along)
                        {
                            along = k;
                            where = p + " (" + (t.Cum[i] + u).ToString("0") + " m round)";
                        }
                    }
                }
            }
            double hi = 0.0, lo = 99.0;
            foreach (double y in t.ProfTab)
            {
                hi = Math.Max(hi, y);
                lo = Math.Min(lo, y);
            }
            TestContext.WriteLine("lap " + t.LapLen.ToString("0") + " m, " + lo.ToString("0.0") + " to " + hi.ToString("0.0") + " m up; steepest " + Deg(line).ToString("0.0") + " degrees on the plan, "
                + Deg(along).ToString("0.0") + " on the ground at " + where + "; tilt " + Deg(tilt).ToString("0.0") + "; ground off the plan by at most " + off.ToString("0.00") + " m");
            Assert.LessOrEqual(Deg(line), 13.0);
            Assert.LessOrEqual(Deg(along), 17.0, where);
            Assert.LessOrEqual(Deg(tilt), 4.0);
            Assert.LessOrEqual(off, 0.6);
            Assert.AreEqual(24.0, hi, 0.3, "the lookout");
            Assert.AreEqual(ParkTrack.Shore, lo, 0.05, "the valley floor");
            foreach (int cols in new[] { 2, 4 })
            {
                t.GridCols = cols;
                for (int i = 0; i < t.GridSlots(); i++)
                    Assert.AreEqual(8.75, t.GridPos(i).Y, 0.05, "the grid is flat");
            }
            var br = t.Shells.Find(q => q.Id == "bridge")!;
            for (double s = br.S0; s < br.S1; s += 1.0)
                Assert.AreEqual(ParkTrack.Shore, t.GroundH(t.AtLap(s)), 0.05, "the bridge is level");
        }

        /// <summary>The hikers' trail is an even climb between the two roads, right across it.</summary>
        [Test]
        public void TheTrailClimbsEvenly()
        {
            var t = Park();
            var sc = t.Shortcuts[0];
            var pts = new List<Vector2>(sc.Pts) { t.Wp[sc.To] };
            pts.Insert(0, t.Wp[sc.From]);
            double worst = 0.0;
            string where = "";
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var d = (pts[i + 1] - pts[i]).Normalized();
                var r = new Vector2(-d.Y, d.X);
                for (double u = 0.0; u < pts[i].DistanceTo(pts[i + 1]); u += 0.5)
                    foreach (double lat in new[] { -2.4, 0.0, 2.4 })
                    {
                        var p = pts[i] + d * (float)u + r * (float)lat;
                        double k = Math.Abs(t.GroundH(p + d) - t.GroundH(p));
                        if (k > worst)
                        {
                            worst = k;
                            where = p.ToString();
                        }
                    }
            }
            TestContext.WriteLine("steepest on the trail: " + Deg(worst).ToString("0.0") + " degrees at " + where);
            Assert.LessOrEqual(Deg(worst), 17.0, where);
        }

        /// <summary>The main road's centre line (from..to m round), moved lat to the right.</summary>
        static List<Vector2> Lane(KartTrack t, double from, double to, double lat) => t.Offset(from, to, lat);

        /// <summary>Flat out down the big downhill at the strongest boost there is, on any lane: the whoops give a kart a moment's air at
        /// most, never enough to carry it off a road that bends meanwhile.</summary>
        [Test]
        public void TheWhoopsDontThrowAKartOffTheCourse()
        {
            var t = Park();
            double air = 0.0, far = 0.0, high = 0.0, out_ = 0.0;
            foreach (double lat in new[] { -3.5, 0.0, 3.5 })
                foreach (double pow in new[] { 1.0, 1.3, 1.45 })
                {
                    var f = KartHop.Run(t, Lane(t, 225.0, t.LapLen - 1.0, lat), 13.5, 14.3, p => pow > 1.0 ? (0.2, pow) : (0.0, 1.0), p => double.NaN);
                    Assert.IsFalse(f.Fell);
                    air = Math.Max(air, f.Air);
                    far = Math.Max(far, f.Far);
                    high = Math.Max(high, f.High);
                    if (f.Air <= 0.0)
                        continue;
                    // straight on from where it took off: still on the road where it comes down
                    var d = (Next(t, f.Off) - f.Off).Normalized();
                    out_ = Math.Max(out_, t.RoadDist(f.Off + d * (float)f.Far).D - t.W * 0.5);
                }
            TestContext.WriteLine(air <= 0.0 ? "never off the ground" : "at most " + air.ToString("0.00") + " s and " + far.ToString("0.0") + " m of air, " + high.ToString("0.00") + " m up; lands " + (-out_).ToString("0.0") + " m inside the road's edge or better");
            Assert.LessOrEqual(air, 0.5);
            Assert.LessOrEqual(high, 0.8);
            Assert.LessOrEqual(out_, 0.0, "comes down on the road");
        }

        static Vector2 Next(KartTrack t, Vector2 p)
        {
            var rd = t.RoadDist(p);
            Vector2 a = t.Wp[rd.I], b = t.Wp[(rd.I + 1) % t.Wp.Count];
            return p + (b - a).Normalized();
        }

        /// <summary>A jump's ramp as the view builds it: up RampLen m from its foot to its lip, W m wide.</summary>
        static Func<Vector2, double> Ramp(Vector2 top, Vector2 dir, double len, double foot, double lip)
            => p =>
            {
                double u = (p - top).Dot(dir) + len;
                return u < 0.0 || u > len ? double.NaN : foot + (lip - foot) * u / len;
            };

        static KartHop.Flight Jump(KartTrack t, Vector2 rampTop, Vector2 dir, double foot, double lip, Vector2 from, Vector2 to, double top, double secs, double pow, double before = 14.0)
        {
            bool given = false;
            (double, double) Boost(Vector2 p)
            {
                if (given || pow <= 1.0 || p.DistanceTo(rampTop) > before)
                    return (0.0, 1.0);
                given = true;   // (the lab kart_jump gives it 14 m before the lip)
                return (secs, pow);
            }
            var line = new List<Vector2> { from, rampTop, to };
            return KartHop.Run(t, line, top, top, Boost, Ramp(rampTop, dir, 6.0, foot, lip));
        }

        /// <summary>The sums agree with the real physics where that's known: the old pond jump, which the lab kart_jump clears with a coupon
        /// and falls in without.</summary>
        [Test]
        public void TheSumsAgreeWithTheOldPondJump()
        {
            var t = (PineconeParkTrack)GoldenTracks.Make("park");
            Vector2 top = PineconeParkTrack.RampTop, dir = PineconeParkTrack.JumpDir;
            double y = t.GroundH(top - dir * 2.0f), lip = Math.Max(y, PineconeParkTrack.WaterY + 0.4) + 1.6, foot = t.GroundH(top - dir * 6.0f) - 0.08;
            var a = Jump(t, top, dir, foot, lip, t.Shortcuts[1].Pts[0], top + dir * 26.0f, 13.5, 1.6, 1.45);
            var b = Jump(t, top, dir, foot, lip, t.Shortcuts[1].Pts[0], top + dir * 26.0f, 13.5, 0.0, 1.0);
            TestContext.WriteLine("coupon: " + (a.Fell ? "fell" : "landed") + " " + a.Down.DistanceTo(top).ToString("0.0") + " m out; none: " + (b.Fell ? "fell" : "landed") + " " + b.Down.DistanceTo(top).ToString("0.0"));
            Assert.IsFalse(a.Fell);
            Assert.IsTrue(b.Fell);
        }

        /// <summary>The lake jump: over with any boost, even the smallest mini-turbo let go before the ramp; in the water without one, at any
        /// speed the race gives. And it's worth it.</summary>
        [Test]
        public void TheLakeJumpNeedsABoostAndIsWorthIt()
        {
            var t = Park();
            var sc = t.Shortcuts[1];
            Vector2 top = ParkTrack.RampTop, dir = ParkTrack.JumpDir;
            Assert.AreEqual("jump", sc.Name);
            Assert.AreEqual(top, sc.Pts[1]);
            var said = new List<string>();
            foreach (var (what, secs, pow, over) in new[] { ("no boost", 0.0, 1.0, false), ("blue mini-turbo", 0.55, 1.3, true), ("orange mini-turbo", 1.0, 1.3, true), ("coupon", 1.6, 1.45, true) })
                foreach (double v in new[] { 13.5, 14.4 })   // (first place's top speed; the most anyone has without a boost: last place, a pushed CPU)
                {
                    var f = Jump(t, top, dir, t.RampFootY, t.RampLipY, t.Wp[sc.From], sc.Pts[3], v, secs, pow, Math.Min(14.0, 16.0 * secs));   // (still on at the lip)
                    said.Add(what + " at " + v + ": " + (f.Fell ? "in the lake " : "lands ") + f.Down.DistanceTo(top).ToString("0.0") + " m out");
                    Assert.AreEqual(over, !f.Fell, said[^1]);
                }
            double main = t.Cum[sc.To] - t.Cum[sc.From], cut = t.Wp[sc.From].DistanceTo(sc.Pts[0]) + sc.Pts[^1].DistanceTo(t.Wp[sc.To]);
            for (int i = 0; i < sc.Pts.Count - 1; i++)
                cut += sc.Pts[i].DistanceTo(sc.Pts[i + 1]);
            TestContext.WriteLine(string.Join("; ", said) + "; " + cut.ToString("0") + " m against " + main.ToString("0"));
            Assert.GreaterOrEqual(main - cut, 30.0, "worth the risk");
            Assert.AreEqual(0.0, sc.Bot, "CPUs go round");
        }

        /// <summary>The redwood, the cave, the bridge: walls 3 m or more off the road and 1 m off the shortcuts, high enough, the road through
        /// them; the river goes under the bridge and nowhere else.</summary>
        [Test]
        public void TheShellsStandClearOfTheRoad()
        {
            var t = Park();
            CollectionAssert.AreEqual(new[] { "redwood", "cave", "bridge" }, t.Shells.ConvertAll(q => q.Id));
            foreach (var sh in t.Shells)
                KartCityTests.ShellIsClear(t, sh);
            var br = t.Shells[2];
            int over = 0;
            for (double s = 0.0; s < t.LapLen; s += 0.5)
                for (int k = 0; k < ParkTrack.River.Length - 1; k++)
                    if (KartTrack.Seg(t.AtLap(s), ParkTrack.River[k], ParkTrack.River[k + 1]).D < 2.0)
                    {
                        Assert.IsTrue(s > br.S0 && s < br.S1, "the river meets the road at " + t.AtLap(s));
                        over++;
                    }
            Assert.Greater(over, 0);
            foreach (var p in new[] { ParkTrack.River[1], ParkTrack.River[3] })
                Assert.Less(t.GroundH(p), ParkTrack.WaterY, "the river's bed at " + p);
            foreach (var r in t.NoScenery)
                for (double u = 0.0; u <= 1.0; u += 0.05)
                    for (double w = 0.0; w <= 1.0; w += 0.1)
                        Assert.GreaterOrEqual(t.RoadDist(r.Position + new Vector2(r.Size.X * (float)u, r.Size.Y * (float)w)).D - t.W * 0.5, 2.9);
        }

        [Test]
        public void EveryAnimalHasItsPlace() => KartCityTests.SlotsMatch(Park());

        /// <summary>The herd: every bison crosses the road, and none of them all at once.</summary>
        [Test]
        public void TheHerdCrosses()
        {
            var t = Park();
            var herd = t.Hazards.FindAll(h => h.Id == "bison");
            Assert.AreEqual(9, herd.Count);
            KartCityTests.HazardsReach(t);
            int most = 0;
            for (double time = 0.0; time < 60.0; time += 0.05)
                most = Math.Max(most, herd.FindAll(h => h.At(time).S == KartHazardState.Active && t.RoadDist(h.Pos(time)).D < t.W * 0.5).Count);
            TestContext.WriteLine("at most " + most + " on the road at once");
            Assert.That(most, Is.InRange(2, 5));
            double end = 0.0;
            foreach (var h in herd)
                end = Math.Max(end, h.Phase + h.Warn + h.On);
            Assert.LessOrEqual(end, ParkTrack.HerdPhase + ParkTrack.HerdWarn + ParkTrack.HerdOn + 0.01, "over when the event is");
        }
    }
}
