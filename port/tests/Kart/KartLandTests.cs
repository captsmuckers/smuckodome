// The heightmap a road lies in (port-only, port/core/Kart/KartLand.cs), on every track that has one.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartLandTests
    {
        static readonly string[] Ids = { "harbour", "snow", "factory", "space", "beach" };
        static KartLand Of(KartTrack t) => t switch { HarbourTrack h => h.Land, SnowTrack s => s.Land, FactoryTrack f => f.Land, SpaceTrack s => s.Land, BeachTrack b => b.Land, _ => throw new ArgumentException(t.Id) };
        static double Deg(double rise) => Math.Atan(rise) * 180.0 / Math.PI;

        /// <summary>The ground is where the plan puts the road, right across it: no steps, no tilt, no slope over 17 degrees; the grid is
        /// flat and the map covers the course.</summary>
        [TestCaseSource(nameof(Ids))]
        public void TheRoadLiesOnTheLand(string id)
        {
            var t = KartTracks.Make(id)!;
            var land = Of(t);
            double off = 0.0, along = 0.0, tilt = 0.0, line = 0.0, hi = -99.0, lo = 99.0;
            string where = "", offAt = "";
            for (int i = 0; i < t.Wp.Count; i++)
            {
                Vector2 a = t.Wp[i], b = t.Wp[(i + 1) % t.Wp.Count];
                var d = (b - a).Normalized();
                var r = new Vector2(-d.Y, d.X);
                for (double u = 0.0; u < a.DistanceTo(b); u += 0.5)
                {
                    var c = a + d * (float)u;
                    double e = t.W * 0.5, s = t.Cum[i] + u;
                    hi = Math.Max(hi, land.ProfAt(s));
                    lo = Math.Min(lo, land.ProfAt(s));
                    tilt = Math.Max(tilt, Math.Abs(t.GroundH(c + r * (float)e) - t.GroundH(c - r * (float)e)) / t.W);
                    line = Math.Max(line, Math.Abs(land.ProfAt(s + 0.5) - land.ProfAt(s - 0.5)));
                    for (double lat = -e; lat <= e; lat += 1.0)
                    {
                        var p = c + r * (float)lat;
                        double o = Math.Abs(t.GroundH(p) - land.ProfAt(s)), k = Math.Abs(t.GroundH(p + d) - t.GroundH(p));
                        if (o > off)
                        {
                            off = o;
                            offAt = p.ToString();
                        }
                        if (k > along)
                        {
                            along = k;
                            where = p + " (" + s.ToString("0") + " m round)";
                        }
                    }
                }
            }
            TestContext.WriteLine("lap " + t.LapLen.ToString("0") + " m, " + lo.ToString("0.0") + " to " + hi.ToString("0.0") + " m up; steepest " + Deg(line).ToString("0.0") + " degrees on the plan, "
                + Deg(along).ToString("0.0") + " on the ground at " + where + "; tilt " + Deg(tilt).ToString("0.0") + "; off the plan by at most " + off.ToString("0.00") + " m at " + offAt);
            Assert.LessOrEqual(Deg(line), 17.0);
            Assert.LessOrEqual(Deg(along), 17.0, where);
            Assert.LessOrEqual(Deg(tilt), 4.5);
            Assert.LessOrEqual(off, 0.6, offAt);
            foreach (int cols in new[] { 2, 4 })
            {
                t.GridCols = cols;
                for (int i = 0; i < t.GridSlots(); i++)
                    Assert.AreEqual(t.GridPos(0).Y, t.GridPos(i).Y, 0.08, "the grid is flat");
            }
            foreach (var p in t.Wp)
                Assert.IsTrue(p.X > land.Origin.X + 30.0 && p.Y > land.Origin.Y + 30.0 && p.X < land.Origin.X + (land.NX - 1) * land.Cell - 30.0
                    && p.Y < land.Origin.Y + (land.NZ - 1) * land.Cell - 30.0, "the map goes 30 m past the road at " + p);
        }

        /// <summary>Flat out round the whole lap at the strongest boost there is, on any lane: no crest throws a kart off the course.</summary>
        [TestCaseSource(nameof(Ids))]
        public void NoCrestThrowsAKartOff(string id)
        {
            var t = KartTracks.Make(id)!;
            double air = 0.0, high = 0.0;
            string where = "";
            foreach (var tune in KartTune.Sets)
            foreach (double lat in new[] { -3.5, 0.0, 3.5 })
                foreach (double pow in new[] { 1.0, 1.3, 1.45 })
                {
                    var f = KartHop.Run(tune, t, t.Offset(0.0, t.LapLen - 1.0, lat), tune.Top, tune.Top * 1.06, p => pow > 1.0 ? (0.2, pow) : (0.0, 1.0), p => double.NaN);
                    Assert.IsFalse(f.Fell, "fell at " + f.Down);
                    if (f.Air > air)
                    {
                        air = f.Air;
                        where = f.Off + " " + tune.Name + " x" + pow + " lane " + lat;
                    }
                    high = Math.Max(high, f.High);
                    if (f.Air > 0.0)
                    {
                        var rd = t.RoadDist(f.Off);
                        var d = (t.Wp[(rd.I + 1) % t.Wp.Count] - t.Wp[rd.I]).Normalized();
                        Assert.LessOrEqual(t.RoadDist(f.Off + d * (float)f.Far).D, t.W * 0.5, "comes down on the road");
                    }
                }
            TestContext.WriteLine(air <= 0.0 ? "never off the ground" : "at most " + air.ToString("0.00") + " s of air, " + high.ToString("0.00") + " m up, at " + where);
            Assert.LessOrEqual(air, 0.5);
            Assert.LessOrEqual(high, 0.8);
        }

        /// <summary>The shortcuts are pressed in too: no steps, no slope over 17 degrees.</summary>
        [TestCaseSource(nameof(Ids))]
        public void TheShortcutsLieOnTheLand(string id)
        {
            var t = KartTracks.Make(id)!;
            foreach (var sc in t.Shortcuts)
            {
                var pts = new List<Vector2>(sc.Pts) { t.Wp[sc.To] };
                pts.Insert(0, t.Wp[sc.From]);
                double worst = 0.0;
                string where = "";
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    var d = (pts[i + 1] - pts[i]).Normalized();
                    var r = new Vector2(-d.Y, d.X);
                    for (double u = 0.0; u < pts[i].DistanceTo(pts[i + 1]); u += 0.5)
                        foreach (double lat in new[] { -sc.W * 0.5, 0.0, sc.W * 0.5 })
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
                TestContext.WriteLine(sc.Name + ": steepest " + Deg(worst).ToString("0.0") + " degrees at " + where);
                Assert.LessOrEqual(Deg(worst), 17.0, where);
            }
        }
    }
}
