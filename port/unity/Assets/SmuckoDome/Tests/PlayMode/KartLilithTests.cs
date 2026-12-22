using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>THE BAT PHONE on the real tracks and over the wire (the rules alone: port/tests/Kart/KartLilithTests.cs).</summary>
    public class KartLilithTests
    {
        static readonly string[] Reworked = { "court", "volcano", "alley", "haunted", "park", "jungle", "harbour", "factory", "snow", "neon", "beach", "space" };

        static void Done()
        {
            KartRaceMode.LabOverride = "";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupState = null;
            KartRaceMode.BotSkillArg = false;
        }

        /// <summary>Nothing solid between two points a kart's width apart, knee and shoulder high.</summary>
        static bool Clear(KartRaceMode m, Vec3 a, Vec3 b)
        {
            var d = b - a;
            if (d.Length() < 0.01f)
                return true;
            var side = Vec3.Normalize(new Vec3(-d.Z, 0, d.X)) * 0.85f;
            foreach (float s in new[] { -1f, 0f, 1f })
                foreach (float y in new[] { 0.7f, 1.6f })
                    if (m.Ray(a + side * s + Vec3.UnitY * y, b + side * s + Vec3.UnitY * y) < 0.999)
                        return false;
            return true;
        }

        [UnityTest]
        public IEnumerator SheComesInAndWinsWithoutTouchingAWall([ValueSource(nameof(Reworked))] string track)
        {
            KartRaceMode.LabOverride = "kart16";
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            KartRaceMode.BotSkillArg = true;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                for (int i = 0; i < 60 * 8 && m.Race!.State != "race"; i++)
                    srv.Session.Tick();
                var R = m.Race!;
                R.Hooks.Clear();
                Physics.SyncTransforms();
                var bad = new List<string>();
                foreach (var d in R.T.LilithDoors())
                    for (int i = 0; i + 1 < d.Pts.Count; i++)
                        if (!Clear(m, R.T.G3(d.Pts[i]), R.T.G3(d.Pts[i + 1])))
                            bad.Add(d.Name + " " + i);
                CollectionAssert.IsEmpty(bad, "her ways in");
                var log = new List<string>();
                int calls = 0, won = 0, walls = 0;
                double at = 0.0;
                Vec3? was = null;
                KartRacer? caller = null;
                string from = "";
                for (int tick = 0; tick < 60 * 170 && R.State == "race" && !m.LabDone; tick++)
                {
                    srv.Session.Tick();
                    if (tick % 240 == 0)
                        yield return null;
                    if (R.LilithCar is { } car)
                    {
                        if (was is not Vec3 w)
                        {
                            var door = R.T.LilithDoors().FirstOrDefault(x => Vec2.Distance(x.Pts[0], car.Xz) < 2f);
                            from = door?.Name ?? (R.T.RoadDist(car.Xz).D > R.T.W * 0.5 + 2.0 ? "beside the road" : "the road's edge");
                            was = car.Pos;
                        }
                        else if (Vec3.Distance(w, car.Pos) > 1.5f)
                        {
                            if (!Clear(m, w, car.Pos))
                            {
                                walls++;
                                log.Add(string.Format("WALL at {0}, {1:0.0} s in, {2:0.0} m off the road's middle", car.Pos, car.Age, R.T.RoadDist(car.Xz).D));
                            }
                            was = car.Pos;
                        }
                        continue;
                    }
                    if (caller != null && !R.LilithOnTrack)
                    {
                        long n = L(R, "lilith_first");
                        log.Add(string.Format("from {0}, {1:0} s, {2}", from, R.RaceT - at, n > won ? "first place" : "home before her"));
                        won = (int)n;
                        caller = null;
                        was = null;
                    }
                    if (caller != null || R.RaceT < 25.0 || R.RaceT < at + 30.0 || m.Racers.All(r => r.R.Fin))
                        continue;
                    var last = m.Racers.Where(r => !r.R.Fin).OrderBy(r => r.R.Rank).Last().R;
                    KartRace.Disarm(last);
                    last.GapT = last.SpinT = 0.0;
                    R.Give(last, KartRace.Phone);
                    if (!R.UseFront(last, false))
                        continue;
                    caller = last;
                    at = R.RaceT;
                    calls++;
                }
                Debug.Log(string.Format("PCLAB lilith {0}: {1} calls, {2} times first, {3} hits of {4} shots, {5} walls; ", track, calls, L(R, "lilith_first"), L(R, "hit_lilith"), L(R, "lilith_shots"), walls) + string.Join("; ", log));
                Assert.GreaterOrEqual(calls, 2);
                Assert.GreaterOrEqual(L(R, "lilith_first"), calls - 1, "she gets there");
                Assert.AreEqual(0, walls, "through a wall");
                Assert.Greater(L(R, "hit_lilith"), 0L);
                StringAssert.IsMatch("^(answer|hit|first)_[0-9][0-9]$", m.LilithSaid.Line);
            }
            finally { Done(); }
        }

        static long L(KartRace r, string k) => r.LabM.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;

        /// <summary>One who joins while she's out sees her where she is, hears of her shots and her words, and sees her go.</summary>
        [UnityTest]
        public IEnumerator ALateJoinerSeesHer()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,1", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                srv.Node.MaxFrameTicks = 1;
                var one = DeadlineLabTests.Join(LabPort.At(1), "First", kids, LabPort.At(1));
                one.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => m.Race != null && m.Race.State == "race" && m.Racers.Count == 1, 40, "one is racing");
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Late", kids, relay);
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode x && x.T != null && x.Own != null && m.Racers.Count == 2, 40, "the late joiner is in");
                var R = m.Race!;
                R.Hooks.Clear();
                var c = (KartRaceMode)cl.Session.Mode!;
                var me = m.ByPid[cl.Net.MyId];
                var other = m.Racers.First(r => r != me);
                (me.R.Prog, other.R.Prog) = (200.0, 100.0);
                Assert.IsTrue(R.Give(other.R, KartRace.Phone) && R.UseFront(other.R, false), "it rings");
                yield return NetHandshakeTests.Until(() => c.SeenThings.Values.Any(t => t.Kind == "lilith"), 6, "she's on my screen");
                var her = c.SeenThings.Values.First(t => t.Kind == "lilith");
                double worst = 0.0;
                float t0 = Time.realtimeSinceStartup;
                while (R.LilithCar != null && c.SeenThings.ContainsKey(her.Id) && Time.realtimeSinceStartup - t0 < 60f)
                {
                    worst = Math.Max(worst, Vec3.Distance(R.LilithCar.Pos, her.Pos));
                    yield return null;
                }
                yield return NetHandshakeTests.Until(() => !c.SeenThings.Values.Any(t => t.Kind == "lilith"), 5, "gone in her bats");
                Debug.Log(string.Format("PCLAB lilith_net: {0:0.0} m apart at most, {1} messages, last said {2}", worst, c.Got["lilith"], c.LilithSaid));
                Assert.Less(worst, 7.0, "the same place on both screens (120 ms at her speed: 5 m)");
                Assert.AreEqual((true, cl.Net.MyId), (c.LilithSaid.Line.StartsWith("first_"), c.LilithSaid.Pid), "her last word was for me");
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Done();
            }
        }

        /// <summary>A picture for every weapon there is, by its id, something in it and nothing at its edges. (KART_ICONS=/dir: saved there.)</summary>
        [Test]
        public void EveryWeaponHasAnIcon()
        {
            string dir = Environment.GetEnvironmentVariable("KART_ICONS") ?? "";
            double ms = 0.0;
            foreach (var d in KartRace.ItemTable)
            {
                var w = System.Diagnostics.Stopwatch.StartNew();
                Assert.IsTrue(Resources.Load<Texture2D>("KartIcons/" + d.Id) != null, d.Id + ": Resources/KartIcons");
                Assert.IsNotNull(Modes.Kart.Items.KartWeaponIcons.Of(d.Id), d.Id);
                var t = Modes.Kart.Items.KartWeaponIcons.Draw(d.Id);
                ms = Math.Max(ms, w.Elapsed.TotalMilliseconds);
                var px = t!.GetPixels32();
                int n = t.width;
                Assert.Greater(px.Count(c => c.a > 200), n * n / 20, d.Id + " is there");
                Assert.IsTrue(Enumerable.Range(0, n).All(i => px[i].a == 0 && px[(n - 1) * n + i].a == 0 && px[i * n].a == 0 && px[i * n + n - 1].a == 0), d.Id + " isn't cut off");
                if (dir != "")
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, d.Id + ".png"), t.EncodeToPNG());
            }
            Debug.Log("PCLAB kart_icons: at most " + ms.ToString("0") + " ms to draw one");
            Assert.IsNull(Modes.Kart.Items.KartWeaponIcons.Of("nothing"));
        }

        /// <summary>Her lines, where they're installed: one file each, short, none of them clipped or silent.</summary>
        [Test]
        public void HerRecordings()
        {
            if (!System.IO.Directory.Exists(KartLilithVoice.Dir))
                Assert.Ignore("not installed (tools/bartender/kart_lines.py)");
            var n = new[] { KartLilithLines.Answer.Length, KartLilithLines.Hit.Length, KartLilithLines.First.Length };
            for (int g = 0; g < 3; g++)
                for (int i = 0; i < n[g]; i++)
                {
                    var c = KartLilithVoice.Clip(KartLilithVoice.Name(g, i));
                    Assert.IsNotNull(c, KartLilithVoice.Name(g, i));
                    Assert.That(c!.length, Is.InRange(0.6f, 9f), c.name);
                }
        }
    }
}
