using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    /// <summary>The wrong-way sign: never on a kart that drives the race as it should (either side of the road, any shortcut), soon on one
    /// that goes back, and gone once it has turned.</summary>
    public class KartWayTests
    {
        static IEnumerable<string> Tracks()
        {
            foreach (var id in KartRace.TrackIds)
                if (KartTracks.Make(id) != null)
                    yield return id;
        }

        const double Dt = 1.0 / 60.0, V = 14.0;

        [TestCaseSource(nameof(Tracks))]
        public void OnlyWhenIGoBack(string id)
        {
            var t = KartTracks.Make(id)!;
            foreach (double lat in new[] { -0.35, 0.0, 0.35 })
            {
                var w = new KartWay();
                int back = 0, all = 0;
                for (double s = 0.0; s < t.LapLen; s += V * Dt)
                {
                    var d = Vector2.Normalize(t.AtLap((s + 1.0) % t.LapLen) - t.AtLap(s));
                    var p = t.AtLap(s) + new Vector2(-d.Y, d.X) * (float)(lat * t.W);
                    w.Step(t, p, d, true, Dt);
                    Assert.IsFalse(w.Wrong, id + ": the sign on a good lap, " + s.ToString("0") + " m, side " + lat);
                }
                w.Clear();
                for (double s = t.LapLen; s > 0.0; s -= V * Dt)
                {
                    double q = s % t.LapLen;
                    var d = Vector2.Normalize(t.AtLap(q) - t.AtLap((q + 1.0) % t.LapLen));
                    w.Step(t, t.AtLap(q) + new Vector2(-d.Y, d.X) * (float)(lat * t.W), d, true, Dt);
                    all++;
                    back += w.Wrong ? 1 : 0;
                }
                Assert.Greater(back / (double)all, 0.85, id + ": going back, side " + lat);
            }
            foreach (var c in t.Shortcuts)
            {
                var w = new KartWay();
                for (int i = 0; i + 1 < c.Pts.Count; i++)
                {
                    var ab = c.Pts[i + 1] - c.Pts[i];
                    for (double q = 0.0; q < ab.Length(); q += V * Dt)
                    {
                        w.Step(t, c.Pts[i] + Vector2.Normalize(ab) * (float)q, Vector2.Normalize(ab), true, Dt);
                        Assert.IsFalse(w.Wrong, id + ": the sign in the shortcut " + c.Name + ", leg " + i);
                    }
                }
            }
        }

        [Test]
        public void ItSaysTheShorterWayRoundAndGoes()
        {
            var t = KartTracks.Make("court")!;   // (its first straight goes up, -y)
            foreach (int side in new[] { -1, 1 })
            {
                var w = new KartWay();
                var face = Vector2.Normalize(new Vector2(-0.5f * side, 1f));   // (down and a bit left: right is shorter)
                for (int i = 0; i < 50; i++)
                    w.Step(t, new Vector2(0, -40), face, true, Dt);
                Assert.IsFalse(w.Wrong, "not at once: a spin isn't a wrong turn");
                for (int i = 0; i < 10; i++)
                    w.Step(t, new Vector2(0, -40), face, true, Dt);
                Assert.AreEqual((true, side), (w.Wrong, w.Turn));
                for (int i = 0; i < 12; i++)
                    w.Step(t, new Vector2(0, -40), new Vector2(0, -1), true, Dt);
                Assert.IsFalse(w.Wrong);
            }
            var s = new KartWay();
            for (int i = 0; i < 200; i++)
                s.Step(t, new Vector2(0, -40), new Vector2(0, 1), false, Dt);
            Assert.IsFalse(s.Wrong, "never while it isn't mine to steer");
        }
    }
}
