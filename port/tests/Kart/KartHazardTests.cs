// The timed hazards (port-only, port/core/Kart/KartHazards.cs, KartBot.Hazards.cs) and Mount Kaboom's rework: the clock,
// the shapes, what a hit does; the course is fair (the road is never shut), its laps count both ways round the lake, and the
// CPUs get round it.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartHazardTests
    {
        sealed class Body : IKartBody
        {
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public Vector3 BasisZ { get; set; } = Vector3.UnitZ;
        }

        sealed class Host : IKartRaceHost
        {
            public string Lab => "kart_track_hazards";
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

        const double Dt = 1.0 / 60.0;
        static Vector2 V(double x, double y) => new Vector2((float)x, (float)y);
        static KartTrack Volcano() => KartTracks.Make("volcano")!;
        /// <summary>A jump over lava / water on the road itself (Mount Kaboom's channel) or on a shortcut (the park's lake).</summary>
        static bool Jump(KartTrack t, Vector2 p) => (t is VolcanoTrack && Math.Abs(p.X - VolcanoTrack.RampX) < 10.0
            && p.Y > VolcanoTrack.RampZ1 && p.Y < VolcanoTrack.RampZ1 + 1.0 + VolcanoTrack.Channel)
            || (t is ParkTrack && Math.Abs(p.X - ParkTrack.RampTop.X) < 3.1 && p.Y > ParkTrack.RampTop.Y && t.RoadDist(p).D > 15.0);

        static (KartRace Race, KartRacer R) Fresh(KartTrack t)
        {
            var race = new KartRace(new Host(), t, t.Id);
            return (race, race.Add(new KartRacer { Pid = 2, Cpu = true, Kart = new Body() }));
        }

        static KartHazard Vent() => new KartHazard { Id = "vent", A = V(0, 0), B = V(0, 0), R = 2.0, Period = 6.0, Phase = 3.0, Warn = 1.0, On = 2.0 };

        [Test]
        public void TheClock()
        {
            var h = Vent();
            foreach (var (t, s, u) in new[] { (0.0, KartHazardState.Idle, 0.0), (2.9, KartHazardState.Idle, 0.0), (3.5, KartHazardState.Warn, 0.5),
                (4.5, KartHazardState.Active, 0.25), (6.5, KartHazardState.Idle, 0.0), (9.5, KartHazardState.Warn, 0.5), (11.0, KartHazardState.Active, 0.5) })
            {
                Assert.AreEqual(s, h.At(t).S, "at " + t);
                Assert.AreEqual(u, h.At(t).U, 1e-6, "at " + t);
            }
            Assert.AreEqual(0, h.Cycle(0.0));
            Assert.AreEqual(0, h.Cycle(8.9));
            Assert.AreEqual(1, h.Cycle(9.1));
        }

        [TestCaseSource(typeof(KartTrackTests), nameof(KartTrackTests.HazardIds))]
        public void ActiveDuringAgreesWithTheClock(string id)
        {
            foreach (var h in KartTracks.Make(id)!.Hazards)
                for (double t0 = 0.0; t0 < 70.0; t0 += 0.37)
                    foreach (double len in new[] { 0.1, 0.8, 3.1 })
                    {
                        bool any = false;
                        for (double t = t0; t <= t0 + len; t += 0.01)
                            any |= h.At(t).S == KartHazardState.Active;
                        if (any)   // (a hair wider: a stretch ending exactly on a sample is a rounding tie)
                            Assert.IsTrue(h.ActiveDuring(t0 - 1e-6, t0 + len + 1e-6), h.Id + " " + t0 + " + " + len);
                        else   // (the samples can miss under a hundredth at an end)
                            Assert.IsFalse(h.ActiveDuring(t0 + 0.011, t0 + len - 0.011), h.Id + " " + t0 + " + " + len);
                    }
        }

        [Test]
        public void ShapesAndMoving()
        {
            var h = Vent();
            Assert.IsTrue(h.Hits(V(2.5, 0), 4.5), "the kart's own size counts");
            Assert.IsFalse(h.Hits(V(2.7, 0), 4.5));
            Assert.IsFalse(h.Hits(V(0, 0), 3.5), "a warning hurts nobody");
            var box = new KartHazard { HalfL = 5.0, HalfW = 1.0, Dir = V(1, 0), Period = 4.0, Warn = 1.0, On = 2.0 };
            Assert.IsTrue(box.Hits(V(5.5, 1.5), 2.0));
            Assert.IsFalse(box.Hits(V(1.5, 5.5), 2.0));
            var roll = new KartHazard { A = V(-10, 0), B = V(10, 0), R = 1.0, Period = 8.0, Warn = 1.0, On = 4.0 };
            Assert.AreEqual(-10f, roll.Pos(0.5).X, 1e-4f);
            Assert.AreEqual(0f, roll.Pos(3.0).X, 1e-4f);
            var hop = new KartHazard { Spots = new[] { V(1, 0), V(2, 0) }, R = 1.0, Period = 5.0, Warn = 1.0, On = 1.0 };
            Assert.AreEqual(1f, hop.Pos(1.0).X);
            Assert.AreEqual(2f, hop.Pos(6.0).X);
            Assert.AreEqual(1f, hop.Pos(11.0).X);
        }

        [Test]
        public void ADoorSwingsAcrossAndBack()
        {
            // hinged 10 m east of the middle of a road going north; it stands open along the road
            var d = new KartHazard { A = V(10, 0), B = V(10, 0), Dir = V(0, -1), HalfL = 4.75, HalfW = 0.3, Swing = -90.0, Period = 8.0, Warn = 1.0, On = 2.0 };
            foreach (var (t, x, z) in new[] { (0.5, 10.0, -4.75), (1.0, 10.0, -4.75), (2.0, 5.25, 0.0), (5.0, 10.0, -4.75) })
            {
                Assert.AreEqual(x, d.Pos(t).X, 1e-4, "at " + t);
                Assert.AreEqual(z, d.Pos(t).Y, 1e-4, "at " + t);
            }
            Assert.AreEqual(d.Pos(1.5).X, d.Pos(2.5).X, 1e-4, "back the way it came");
            Assert.IsTrue(d.Hits(V(1, 0), 2.0), "its end, right across");
            Assert.IsFalse(d.Hits(V(-0.5, 0), 2.0), "the other half is open");
            for (double t = 0.0; t < 8.0; t += 0.05)
                for (double z = -12.0; z <= 3.0; z += 0.25)
                    Assert.IsFalse(d.Hits(V(-0.5, z), t), "never past the middle: z " + z + " t " + t);
        }

        [Test]
        public void ACenserSwingsAcrossAndBack()
        {
            var h = new KartHazard { A = V(-5, 0), B = V(5, 0), R = 1.0, Sway = true, Period = 6.0, Warn = 1.0, On = 4.0 };
            foreach (var (t, x) in new[] { (0.5, -5.0), (1.0, -5.0), (2.0, 0.0), (3.0, 5.0), (4.0, 0.0), (5.5, -5.0) })
                Assert.AreEqual(x, h.Pos(t).X, 1e-4, "at " + t);
        }

        [Test]
        public void ASnakeStrikesFastAndDrawsBackSlowly()
        {
            var h = new KartHazard { A = V(10, 0), B = V(2, 0), Dir = V(-1, 0), HalfL = 4.0, HalfW = 1.0, Strike = true, Period = 8.0, Warn = 1.0, On = 2.0 };
            double held = (1.0 + KartHazard.StrikeHold) * 0.5;
            foreach (var (t, x) in new[] { (0.5, 10.0), (1.0, 10.0), (1.0 + KartHazard.StrikeOut, 6.0), (1.0 + 2.0 * KartHazard.StrikeOut, 2.0),
                (1.0 + 2.0 * KartHazard.StrikeHold - 0.01, 2.0), (1.0 + 2.0 * held, 6.0), (3.0, 10.0), (7.0, 10.0) })
                Assert.AreEqual(x, h.Pos(t).X, 1e-4, "at " + t);
            Assert.IsTrue(h.Hits(V(4, 0), 1.5), "the neck behind the head too");
            Assert.IsFalse(h.Hits(V(-2.7, 0), 1.5), "past its nose");
            for (double t = 0.0; t < 8.0; t += 0.05)
                Assert.AreEqual(h.Pos(t), h.Pos(t + 8.0 * 3), "the clock alone says where it is");
        }

        [Test]
        public void ASweeperGoesRoundItsHub()
        {
            var h = new KartHazard { Hub = V(5, 5), A = V(5, -5), B = V(5, -5), Dir = V(0, -1), HalfL = 3.0, HalfW = 0.5, Turn = 360.0, Period = 10.0, Warn = 2.0, On = 8.0 };
            foreach (var (t, x, z) in new[] { (1.0, 5.0, -5.0), (2.0, 5.0, -5.0), (4.0, 15.0, 5.0), (6.0, 5.0, 15.0), (8.0, -5.0, 5.0), (11.0, 5.0, -5.0) })
            {
                Assert.AreEqual(x, h.Pos(t).X, 1e-4, "at " + t);
                Assert.AreEqual(z, h.Pos(t).Y, 1e-4, "at " + t);
            }
            Assert.IsTrue(h.Hits(V(18, 5), 4.0), "its arm still points out from the hub");
            Assert.IsFalse(h.Hits(V(15, 8), 4.0));
        }

        /// <summary>A course with a building: the rooms are big, every doorway is in a wall, and no wall is within 3 m of the road's
        /// edge or 1 m of a shortcut's.</summary>
        [TestCaseSource(typeof(KartTrackTests), nameof(KartTrackTests.HazardIds))]
        public void WallsStandOffTheRoad(string id)
        {
            var t = KartTracks.Make(id)!;
            var walls = t.Walls();
            double road = 99.0, cut = 99.0;
            string where = "";
            void Along(Vector2 a, Vector2 b, double w, ref double least)
            {
                for (double u = 0.0; u <= 1.0; u += 0.02)
                    foreach (var (wa, wb, k) in walls)
                    {
                        var p = Vector2.Lerp(a, b, (float)u);
                        double d = KartTrack.Seg(p, wa, wb).D - w * 0.5;
                        if (d < least)
                        {
                            least = d;
                            where = p + " and the " + t.Rooms[k].Id + "'s wall";
                        }
                    }
            }
            for (int i = 0; i < t.Wp.Count; i++)
                Along(t.Wp[i], t.Wp[(i + 1) % t.Wp.Count], t.W, ref road);
            Assert.GreaterOrEqual(road, 3.0, where);
            foreach (var sc in t.Shortcuts)
            {
                var pts = new List<Vector2>(sc.Pts);
                pts.Insert(0, t.Wp[sc.From]);
                pts.Add(t.Wp[sc.To]);
                for (int i = 0; i < pts.Count - 1; i++)
                    Along(pts[i], pts[i + 1], sc.W, ref cut);
            }
            Assert.GreaterOrEqual(cut, 1.0, where);
            foreach (var room in t.Rooms)
            {
                Assert.GreaterOrEqual(Math.Min(room.Floor.Size.X, room.Floor.Size.Y), 55f, room.Id + ": rooms on a giant's scale");
                Assert.GreaterOrEqual(room.High, 20.0, room.Id + "'s ceiling");
            }
            foreach (var g in t.Openings)
            {
                var mid = (g.A + g.B) * 0.5f;
                Assert.IsTrue(t.Rooms.Exists(r => mid.X >= r.Floor.Position.X - 0.01f && mid.X <= r.Floor.Position.X + r.Floor.Size.X + 0.01f
                    && mid.Y >= r.Floor.Position.Y - 0.01f && mid.Y <= r.Floor.Position.Y + r.Floor.Size.Y + 0.01f), g.Id + " is in a wall");
                foreach (var (a, b, k) in walls)
                    Assert.Greater(KartTrack.Seg(mid, a, b).D, 1.0, g.Id + " is open on both sides");
            }
            TestContext.WriteLine("nearest wall: " + road.ToString("0.0") + " m off the road's edge, " + cut.ToString("0.0") + " m off a shortcut's");
        }

        /// <summary>Ghoul Manor's main road: in at the front, through the three big rooms in order, out of the back, and never through the
        /// library (the shortcut does that). Every hazard reaches what it's there for.</summary>
        [Test]
        public void TheManorIsDrivenThrough()
        {
            var t = KartTracks.Make("haunted")!;
            string RoomAt(Vector2 p)
            {
                var r = t.Rooms.Find(q => q.Floor.HasPoint(p));
                return r == null ? "outside" : r.Id;
            }
            List<string> Seen(List<Vector2> pts)
            {
                var o = new List<string>();
                for (int i = 0; i < pts.Count - 1; i++)
                    for (double u = 0.0; u < 1.0; u += 0.01)
                    {
                        string r = RoomAt(Vector2.Lerp(pts[i], pts[i + 1], (float)u));
                        if (o.Count == 0 || o[^1] != r)
                            o.Add(r);
                    }
                return o;
            }
            var main = new List<Vector2>(t.Wp) { t.Wp[0] };
            CollectionAssert.AreEqual(new[] { "outside", "hall", "ballroom", "conservatory", "outside" }, Seen(main));
            var sc = t.Shortcuts[0];
            var cut = new List<Vector2>(sc.Pts);
            cut.Insert(0, t.Wp[sc.From]);
            cut.Add(t.Wp[sc.To]);
            CollectionAssert.AreEqual(new[] { "hall", "library", "conservatory" }, Seen(cut));
            foreach (var h in t.Hazards)
            {
                var line = h.Shortcut >= 0 ? cut : main;
                bool hit = false;
                for (int i = 0; i < line.Count - 1 && !hit; i++)
                    for (double u = 0.0; u < 1.0 && !hit; u += 0.05)
                    {
                        var p = Vector2.Lerp(line[i], line[i + 1], (float)u);
                        for (double time = h.Phase; time < h.Phase + h.Period * (h.Spots?.Length ?? 1) && !hit; time += 0.1)
                            hit = h.At(time).S == KartHazardState.Active && h.Reaches(p, time, h.Shortcut >= 0 ? 0.0 : t.W * 0.5 - 1.0);
                    }
                Assert.IsTrue(hit, h.Id + " at " + h.A + " never reaches the road");
            }
        }

        /// <summary>The speedway is only a race circuit (so the hazard, event, shortcut and wall checks skip it): a long straight, a
        /// hairpin, bends both ways, and the scenery's spots clear of the road.</summary>
        [Test]
        public void TheSpeedwayIsOnlyARoad()
        {
            var t = (CourtTrack)KartTracks.Make("court")!;
            Assert.IsEmpty(t.Hazards);
            Assert.IsNull(t.Erupt);
            Assert.IsEmpty(t.Shortcuts);
            Assert.IsEmpty(t.Rooms);
            Assert.IsEmpty(t.Water);
            Assert.IsEmpty(t.Crossers);
            int n = t.Wp.Count;
            double Turn(int i)
            {
                Vector2 d = t.Wp[i % n] - t.Wp[(i - 1 + n) % n], e = t.Wp[(i + 1) % n] - t.Wp[i % n];
                return Math.Atan2(d.X * e.Y - d.Y * e.X, Vector2.Dot(d, e)) * 180.0 / Math.PI;
            }
            double left = 0.0, right = 0.0, hairpin = 0.0;
            for (int i = 0; i < n; i++)
            {
                left += Math.Max(0.0, -Turn(i));
                right += Math.Max(0.0, Turn(i));
                double u = 0.0;
                for (int k = i; t.Cum[k % n] >= t.Cum[i] && t.Cum[k % n] - t.Cum[i] < 45.0; k++)
                    u += Turn(k);
                hairpin = Math.Max(hairpin, u);
            }
            Assert.AreEqual(360.0, right - left, 0.1, "once round, clockwise");
            Assert.Greater(left, 200.0, "it turns left too: not an oval");
            Assert.Greater(hairpin, 150.0, "a hairpin");
            Assert.Greater(t.Cum[2] + t.LapLen - t.Cum[n - 1], 120.0, "the grandstand straight");
            foreach (var (what, at) in CourtTrack.ScenerySpots)
                for (double u = 0.0; u <= 1.0; u += 0.02)
                    for (double w = 0.0; w <= 1.0; w += 0.1)
                    {
                        var p = at.Position + V(at.Size.X * u, at.Size.Y * w);
                        Assert.GreaterOrEqual(t.RoadDist(p).D - t.W * 0.5, what == "gravel" ? 0.0 : 3.0, what + " at " + p);
                    }
            foreach (var p in CourtTrack.MarshalPosts)
                Assert.GreaterOrEqual(t.RoadDist(p).D - t.W * 0.5, 3.0, "marshals at " + p);
        }

        /// <summary>The course's own shape: its length, its bends, and the room between stretches that aren't neighbours (over 40 m
        /// apart along the lap).</summary>
        [TestCaseSource(typeof(KartTrackTests), nameof(KartTrackTests.ReworkedIds))]
        public void TheShapeOfTheLap(string id)
        {
            var t = KartTracks.Make(id)!;
            int n = t.Wp.Count;
            double turn = 0.0, apart = 1e9;
            string where = "";
            for (int i = 0; i < n; i++)
            {
                Vector2 a = t.Wp[(i - 1 + n) % n], b = t.Wp[i], c = t.Wp[(i + 1) % n];
                Vector2 d = Vector2.Normalize(b - a), e = Vector2.Normalize(c - b);
                turn = Math.Max(turn, Math.Acos(Math.Max(-1.0, Math.Min(1.0, Vector2.Dot(d, e)))) * 180.0 / Math.PI);
            }
            var at = new List<(Vector2 P, double S)>();
            for (int i = 0; i < n; i++)
                for (double u = 0.0; u < t.Cum[i + 1] - t.Cum[i]; u += 2.0)
                    at.Add((Vector2.Lerp(t.Wp[i], t.Wp[(i + 1) % n], (float)(u / (t.Cum[i + 1] - t.Cum[i]))), t.Cum[i] + u));
            foreach (var (p, s) in at)
                foreach (var (q, z) in at)
                {
                    double along = Math.Abs(s - z);
                    if (Math.Min(along, t.LapLen - along) > 40.0 && Vector2.Distance(p, q) < apart)
                    {
                        apart = Vector2.Distance(p, q);
                        where = p + " and " + q;
                    }
                }
            TestContext.WriteLine("lap " + t.LapLen.ToString("0") + " m, sharpest bend " + turn.ToString("0") + " degrees, nearest stretches "
                + apart.ToString("0.0") + " m (" + where + ")");
            Assert.That(t.LapLen, Is.InRange(550.0, 750.0));
            Assert.LessOrEqual(turn, 66.0);
            Assert.GreaterOrEqual(apart, 25.0, where);
        }

        [Test]
        public void AHitSpinsOnceThenLeavesYouAlone()
        {
            var t = GoldenTracks.Make("factory");   // (the old one: no hazards of its own)
            t.Hazards.Add(new KartHazard { Id = "vent", R = 3.0, Period = 100.0, Warn = 0.0, On = 90.0 });
            var (race, r) = Fresh(t);
            int hits = 0;
            double first = -1.0, second = -1.0;
            for (race.RaceT = 1.0; race.RaceT < 6.0; race.RaceT += Dt)
            {
                r.SpinT = Math.Max(0.0, r.SpinT - Dt);
                if (race.HazardTick(r, V(0, 0), Dt))
                {
                    hits++;
                    if (first < 0.0) first = race.RaceT;
                    else if (second < 0.0) second = race.RaceT;
                }
            }
            Assert.AreEqual(1.0, first, 0.05);
            Assert.AreEqual(1.0 + KartRace.HazAfter, second - first, 0.05, "the spin, then a moment to get out");
            Assert.AreEqual((long)hits, Convert.ToInt64(race.LabM["haz_vent"]));

            var (race2, r2) = Fresh(t);
            race2.RaceT = 2.0;
            r2.ShieldT = 5.0;
            Assert.IsFalse(race2.HazardTick(r2, V(0, 0), Dt), "the floatie takes it");
            Assert.AreEqual(0.0, r2.ShieldT);
            Assert.IsFalse(race2.HazardTick(r2, V(0, 0), Dt), "and the next tick isn't a second hit");
            var (race3, r3) = Fresh(t);
            race3.RaceT = 2.0;
            race3.HazardGrace(r3);
            Assert.IsFalse(race3.HazardTick(r3, V(0, 0), Dt), "just put back on the road");
            r3.HazT = 0.0;
            r3.Fin = true;
            Assert.IsFalse(race3.HazardTick(r3, V(0, 0), Dt), "finished");
        }

        /// <summary>At every moment of five minutes there's a way past everywhere on the main road: a gap of at least 2.4 m (a
        /// kart is about 1.4 wide), counting what's active together.</summary>
        [TestCaseSource(typeof(KartTrackTests), nameof(KartTrackTests.HazardIds))]
        public void NeverShutsTheRoad(string id)
        {
            var t = KartTracks.Make(id)!;
            double tightest = 99.0;
            string where = "";
            for (int i = 0; i < t.Wp.Count; i++)
            {
                Vector2 a = t.Wp[i], b = t.Wp[(i + 1) % t.Wp.Count];
                var d = (b - a) / (b - a).Length();
                var right = new Vector2(-d.Y, d.X);
                double len = (b - a).Length();
                for (double u = 0.0; u < len; u += 1.0)
                {
                    var c = a + d * (float)u;
                    var here = t.Hazards.FindAll(h => h.Shortcut < 0 && (KartTrack.Seg(c, h.A, h.B).D < 16.0
                        || (h.Spots != null && Array.Exists(h.Spots, q => Vector2.Distance(q, c) < 16f))));
                    if (here.Count == 0)
                        continue;
                    for (double time = 0.0; time < 300.0; time += 0.25)
                    {
                        double run = 0.0, best = 0.0;
                        for (double lat = -t.W * 0.5 + 0.6; lat <= t.W * 0.5 - 0.6; lat += 0.2)
                        {
                            var p = a + d * (float)u + right * (float)lat;
                            bool hit = false;
                            foreach (var h in here)
                                hit |= h.Hits(p, time);
                            run = hit ? 0.0 : run + 0.2;
                            best = Math.Max(best, run);
                        }
                        if (best < tightest)
                        {
                            tightest = best;
                            where = "segment " + i + " at " + u + " m, t " + time;
                        }
                    }
                }
            }
            TestContext.WriteLine("tightest gap for a kart's middle: " + tightest.ToString("0.0") + " m, " + where);
            Assert.GreaterOrEqual(tightest, 2.4, where);
        }

        [TestCaseSource(typeof(KartTrackTests), nameof(KartTrackTests.ReworkedIds))]
        public void WaterIsOffTheRoadAndTheShortcuts(string id)
        {
            var t = KartTracks.Make(id)!;
            var rt = new List<(Vector2 A, Vector2 B, double W, bool Main)>();
            for (int i = 0; i < t.Wp.Count; i++)
                rt.Add((t.Wp[i], t.Wp[(i + 1) % t.Wp.Count], t.W, true));
            foreach (var sc in t.Shortcuts)
                for (int i = 0; i < sc.Pts.Count - 1; i++)
                    rt.Add((sc.Pts[i], sc.Pts[i + 1], sc.W, false));
            foreach (var (a, b, w, main) in rt)
            {
                var d = (b - a) / (b - a).Length();
                var right = new Vector2(-d.Y, d.X);
                for (double u = 0.0; u < (b - a).Length(); u += 0.5)
                    foreach (double lat in new[] { -w * 0.5 + 0.1, 0.0, w * 0.5 - 0.1 })
                    {
                        var p = a + d * (float)u + right * (float)lat;
                        if (!Jump(t, p))
                            Assert.IsFalse(t.IsWater(p), "water on the road at " + p);
                    }
            }
            if (t is VolcanoTrack)
                Assert.IsTrue(t.IsWater(V(-90, -34)) && t.IsWater(V(-70, -34)), "lava both sides of the causeway");
            foreach (int c in t.Cps)
                Assert.IsFalse(t.IsWater(t.Wp[c]));
            Assert.AreEqual("", t.CheckPadArrows());
        }

        [TestCaseSource(typeof(KartTrackTests), nameof(KartTrackTests.ReworkedIds))]
        public void BoxRowsFit(string id)
        {
            var t = KartTracks.Make(id)!;
            foreach (var row in t.BoxRows)
                Assert.AreEqual("", t.RowOk(new BoxRow(row.A, row.B, row.T, "full")), "the classic row " + row.A);
            int falls = 0;
            string why = "";
            for (int s = 1; s <= 200; s++)
            {
                var g = t.GenRows(s);
                if (g.Fallback) { falls++; why = g.Why; }
                else Assert.AreEqual("", t.CheckRows(g.Rows, g.Flip));
            }
            Assert.LessOrEqual(falls, 2, "seeds with no layout of their own: " + why);
        }

        [TestCaseSource(typeof(KartTrackTests), nameof(KartTrackTests.HazardIds))]
        public void TheShortcutIsQuickerAndShutInTheBigEvent(string id)
        {
            var t = KartTracks.Make(id)!;
            var ev = t.Erupt!;
            var sc = t.Shortcuts[0];
            double ring = t.Cum[sc.To] - t.Cum[sc.From];
            double cut = Vector2.Distance(t.Wp[sc.From], sc.Pts[0]) + Vector2.Distance(sc.Pts[^1], t.Wp[sc.To]);
            for (int i = 0; i < sc.Pts.Count - 1; i++)
                cut += Vector2.Distance(sc.Pts[i], sc.Pts[i + 1]);
            Assert.Less(cut / sc.Speed, ring - 20.0);
            var (race, _) = Fresh(t);
            double on = ev.Phase + ev.Warn;
            Assert.IsFalse(race.ShortcutShut(0, 0.0, on - 0.1));
            Assert.IsTrue(race.ShortcutShut(0, on - 1.0, on + 1.0));
            Assert.IsFalse(race.ShortcutShut(0, on + ev.On + 0.1, on + ev.Period - 0.1));
        }

        /// <summary>The hazards still bite at the new speed: somebody who never looks out for them, down either side of the road and the middle, is hit
        /// again and again, and every single hazard on the main road gets somebody, sooner or later (their clocks don't happen to
        /// miss a kart going at this pace).</summary>
        [TestCaseSource(typeof(KartTrackTests), nameof(KartTrackTests.HazardIds))]
        public void NotLookingOutHurts(string id)
        {
            var t = KartTracks.Make(id)!;
            var got = new SortedDictionary<string, int>();
            var never = new List<string>();
            int passes = 0, hits = 0;
            foreach (var h in t.Hazards)
            {
                if (h.Shortcut >= 0)
                    continue;
                int n = 0;
                double period = h.Period * (h.Spots?.Length ?? 1);
                foreach (double lat in new[] { -2.8, 0.0, 2.8 })
                    for (double at = 0.0; at < period; at += 0.5)   // (a kart passing its spot at every moment of its clock)
                    {
                        passes++;
                        bool hit = false;
                        for (double u = -1.5; u <= 1.5 && !hit; u += KartSim.Dt)
                        {
                            double time = h.Phase + period + at + u;
                            var mid = h.Spots != null ? h.Pos(time) : h.Swing != 0.0 ? h.A + h.Turned(1.0) * (float)h.HalfL : (h.A + h.B) * 0.5f;
                            int i = t.RoadDist(mid).I;
                            double s = GdMath.Lerp(t.Cum[i], t.Cum[i + 1], KartTrack.Seg(mid, t.Wp[i], t.Wp[(i + 1) % t.Wp.Count]).T) + KartRace.BaseSpeed * u;
                            s = GdMath.FPosMod(s, t.LapLen);
                            var p = t.AtLap(s);
                            var d = (t.AtLap(Math.Min(s + 0.5, t.LapLen - 0.01)) - p).Normalized();
                            hit = h.Hits(p + new Vector2(-d.Y, d.X) * (float)lat, time);
                        }
                        n += hit ? 1 : 0;
                    }
                hits += n;
                got[h.Id] = (got.TryGetValue(h.Id, out int o) ? o : 0) + n;
                if (n == 0)
                    never.Add(h.Id + " at " + h.A);
            }
            TestContext.WriteLine(id + ": " + (100.0 * hits / passes).ToString("0") + " % of blind passes are hit: " + string.Join(", ", got));
            Assert.IsEmpty(never, "never gets anyone: " + string.Join("; ", never));
            Assert.Greater(hits, passes / 30);
        }

        /// <summary>The CPU driver itself round the course in the real handling (KartSim: the game's own step, ground, walls and rules,
        /// only no engine): five laps from each of several starting moments. Every lap counts, nobody falls in or is rescued, few hits.</summary>
        [TestCaseSource(typeof(KartTrackTests), nameof(KartTrackTests.ReworkedIds))]
        public void CpusGetRound(string id)
        {
            int hits = 0, laps = 0;
            var by = new SortedDictionary<string, long>();
            var worst = new List<string>();
            for (int run = 0; run < 12; run++)
            {
                var sim = new KartSim(id, (uint)(run + 1)) { };
                var k = sim.Karts[0];
                k.R.Lane = new[] { -4.0, 0.0, 4.0 }[run % 3];
                sim.Race.RaceT = run * 2.7;
                for (int tick = 0; tick < 330 * 60 && k.R.Laps < 5; tick++)
                    sim.Tick();
                hits += sim.Hits;
                laps += k.R.Laps;
                Assert.AreEqual(5, k.R.Laps, "run " + run + ": five laps (at " + k.At + ")");
                foreach (var l in sim.Log)
                    worst.Add("run " + run + " " + l);
                foreach (var kv in sim.Race.LabM)
                    if (kv.Key.StartsWith("haz_") || kv.Key == "sc_shut")
                        by[kv.Key] = (by.TryGetValue(kv.Key, out var o) ? o : 0) + Convert.ToInt64(kv.Value);
            }
            TestContext.WriteLine(laps + " laps, " + hits + " hits: " + string.Join(", ", by));
            Assert.IsEmpty(worst, string.Join("\n", worst.GetRange(0, Math.Min(5, worst.Count))));
            Assert.LessOrEqual(hits, laps / 2, "CPUs read the hazards: under one hit in two laps");
        }
    }
}
