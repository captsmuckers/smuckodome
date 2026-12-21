// The timed hazards (port-only, port/core/Kart/KartHazards.cs, KartBot.Hazards.cs) and Mount Kaboom's rework: the clock,
// the shapes, what a hit does; the course is fair (the road is never shut), its laps count both ways round the lake, and the
// CPUs get round it.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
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
            public string Lab => "kart_track_volcano";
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

        static (KartRace Race, KartRacer R) Fresh(KartTrack t)
        {
            var race = new KartRace(new Host(), t, "volcano");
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

        [Test]
        public void ActiveDuringAgreesWithTheClock()
        {
            foreach (var h in Volcano().Hazards)
                for (double t0 = 0.0; t0 < 70.0; t0 += 0.37)
                    foreach (double len in new[] { 0.1, 0.8, 3.1 })
                    {
                        bool any = false;
                        for (double t = t0; t <= t0 + len; t += 0.01)
                            any |= h.At(t).S == KartHazardState.Active;
                        if (any)
                            Assert.IsTrue(h.ActiveDuring(t0, t0 + len), h.Id + " " + t0 + " + " + len);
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
        public void AHitSpinsOnceThenLeavesYouAlone()
        {
            var t = KartTracks.Make("court")!;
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
        [Test]
        public void KaboomNeverShutsTheRoad()
        {
            var t = Volcano();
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

        [Test]
        public void KaboomsLavaIsOffTheRoadAndTheCauseway()
        {
            var t = Volcano();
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
                        bool channel = Math.Abs(p.X - VolcanoTrack.RampX) < 10.0 && p.Y > VolcanoTrack.RampZ1 && p.Y < VolcanoTrack.RampZ1 + 1.0 + VolcanoTrack.Channel;
                        if (!channel)
                            Assert.IsFalse(t.IsWater(p), "lava on the road at " + p);
                    }
            }
            Assert.IsTrue(t.IsWater(V(-90, -34)) && t.IsWater(V(-70, -34)), "lava both sides of the causeway");
            foreach (int c in t.Cps)
                Assert.IsFalse(t.IsWater(t.Wp[c]));
            Assert.AreEqual("", t.CheckPadArrows());
        }

        [Test]
        public void KaboomsBoxRowsFit()
        {
            var t = Volcano();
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

        [Test]
        public void TheCausewayIsQuickerWhenDryAndShutInAnEruption()
        {
            var t = Volcano();
            var sc = t.Shortcuts[0];
            double ring = t.Cum[sc.To] - t.Cum[sc.From];
            double cut = Vector2.Distance(t.Wp[sc.From], sc.Pts[0]) + Vector2.Distance(sc.Pts[^1], t.Wp[sc.To]);
            for (int i = 0; i < sc.Pts.Count - 1; i++)
                cut += Vector2.Distance(sc.Pts[i], sc.Pts[i + 1]);
            Assert.Less(cut / sc.Speed, ring - 20.0);
            var (race, _) = Fresh(t);
            double on = VolcanoTrack.EruptPhase + VolcanoTrack.EruptWarn;
            Assert.IsFalse(race.ShortcutShut(0, 0.0, on - 0.1));
            Assert.IsTrue(race.ShortcutShut(0, on - 1.0, on + 1.0));
            Assert.IsFalse(race.ShortcutShut(0, on + VolcanoTrack.EruptOn + 0.1, on + VolcanoTrack.EruptPeriod - 0.1));
        }

        /// <summary>The CPU driver itself round Mount Kaboom, on a simple kart (turns and accelerates like one, no physics): five
        /// laps from each of several starting moments. Every lap counts, nobody is rescued, few hits.</summary>
        [Test]
        public void CpusGetRoundKaboom()
        {
            int hits = 0, laps = 0;
            var by = new SortedDictionary<string, long>();
            var worst = new List<string>();
            for (int run = 0; run < 12; run++)
            {
                var (race, r) = Fresh(Volcano());
                var g = new GodotGlobalRandom((uint)(run + 1));
                var body = (Body)r.Kart!;
                var p = V(0, 8);
                double yaw = 0.0, spd = 0.0;   // (yaw: right of north)
                r.Lane = new[] { -4.0, 0.0, 4.0 }[run % 3];
                race.Laps = 9;
                race.Reroll(r, g);
                race.RaceT = run * 2.7;
                double end = race.RaceT + 330.0;
                while (race.RaceT < end && r.Laps < 5)
                {
                    race.RaceT += Dt;
                    race.Clock += Dt;
                    var fw = V(Math.Sin(yaw), -Math.Cos(yaw));
                    body.Position = new Vector3(p.X, 0.4f, p.Y);
                    body.BasisZ = new Vector3(-fw.X, 0f, -fw.Y);
                    body.Velocity = new Vector3(fw.X, 0f, fw.Y) * (float)spd;
                    race.Progress(r, p);
                    if (race.OffTrack(r, p, Dt))
                        worst.Add("run " + run + " rescued at " + p);
                    if (race.HazardTick(r, p, Dt))
                    {
                        hits++;
                        spd *= 0.5;
                    }
                    r.SpinT = Math.Max(0.0, r.SpinT - Dt);
                    if (race.T.IsWater(p) && !(p.X < -120f))
                        worst.Add("run " + run + " in the lava at " + p + " t " + race.RaceT.ToString("0.0"));
                    r.C.Gnd = true;
                    race.BotDrive(r, Dt, g);
                    spd = Math.Max(0.0, Math.Min(KartRace.BaseSpeed, spd + (r.Inp.Thr > 0.0 ? 9.0 * r.Inp.Thr : -14.0) * Dt));
                    double w = r.Inp.Steer * Math.Min(1.0, spd / 5.0) * 1.9;
                    yaw += w * Dt;
                    r.C.YawW = -w;
                    p += V(Math.Sin(yaw), -Math.Cos(yaw)) * (float)(spd * Dt);
                }
                laps += r.Laps;
                Assert.AreEqual(5, r.Laps, "run " + run + ": five laps (at " + p + ")");
                foreach (var kv in race.LabM)
                    if (kv.Key.StartsWith("haz_") || kv.Key == "sc_shut")
                        by[kv.Key] = (by.TryGetValue(kv.Key, out var o) ? o : 0) + Convert.ToInt64(kv.Value);
            }
            TestContext.WriteLine(laps + " laps, " + hits + " hits: " + string.Join(", ", by));
            Assert.IsEmpty(worst, string.Join("\n", worst.GetRange(0, Math.Min(5, worst.Count))));
            Assert.LessOrEqual(hits, laps / 2, "CPUs read the hazards: under one hit in two laps");
        }
    }
}
