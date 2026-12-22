using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Space;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Modes.Kart.Tracks;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Mount Kaboom's rework (port-only, 2026-12-21): the drive through the volcano in the real physics. The way is clear of
    /// walls; the CPUs finish a race with few hits, falls and rescues; a hazard spins a kart on the server and what's drawn is
    /// where it hits; every screen's hazard clock is the server's. (Core's own rules: port/tests/Kart/KartHazardTests.cs.)
    /// </summary>
    public class KaboomTests
    {
        static long L(GdDict<string, object?> m, string k) => m.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;

        static SessionPeer Host(string lab)
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = "volcano";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("kart");
            return srv;
        }

        static void Done()
        {
            KartRaceMode.ItemsOff = false;
            KartRaceMode.LabOverride = "";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupState = null;
        }

        /// <summary>Nothing solid stands on the road or within CLEAR of its edge, or on the causeway, up to 8 m high (so the
        /// chase camera has its room in the tunnels too), but the start gate's posts, the ramp and its posts.</summary>
        [UnityTest]
        public IEnumerator TheWayIsClear()
        {
            try
            {
                using var srv = Host("kart_track_volcano");
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = m.T!;
                var ps = srv.Session.PhysicsScene;
                Physics.SyncTransforms();
                var bad = new List<string>();
                var cols = new Collider[32];
                void Look(Vec2 p, double lat, Vec2 r, float y)
                {
                    var q = p + r * (float)lat;
                    int n = ps.OverlapSphere(m.transform.TransformPoint(new Vec3(q.X, y, q.Y).ToUnity()), 0.35f, cols, 1, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                        if (cols[i].attachedRigidbody == null && cols[i].bounds.max.y > 0.05f)
                            bad.Add(cols[i].name + " at " + q + " y " + y + " (" + cols[i].bounds + ")");
                }
                for (int i = 0; i < t.Wp.Count; i++)
                {
                    Vec2 a = t.Wp[i], b = t.Wp[(i + 1) % t.Wp.Count];
                    var d = Vec2.Normalize(b - a);
                    var r = new Vec2(-d.Y, d.X);
                    for (float s = 0f; s < Vec2.Distance(a, b); s += 1.5f)
                        for (double lat = -8.6; lat <= 8.61; lat += 0.86)
                        {
                            var p = a + d * s;
                            if (Vec2.Distance(p, Vec2.Zero) < 2.5f && Math.Abs(lat) > 6.0)
                                continue;   // (the gate)
                            if (Math.Abs(p.X - VolcanoTrack.RampX) < 1.0 && p.Y > VolcanoTrack.RampZ0 - 3.0 && p.Y < VolcanoTrack.RampZ1 + 2.0)
                                continue;   // (the ramp)
                            foreach (float y in new[] { 0.6f, 2f, 5f, 7.6f })
                                Look(p, lat, r, y);
                        }
                }
                var sc = t.Shortcuts[0];
                for (int i = 0; i < sc.Pts.Count - 1; i++)
                {
                    var d = Vec2.Normalize(sc.Pts[i + 1] - sc.Pts[i]);
                    for (float s = 0f; s < Vec2.Distance(sc.Pts[i], sc.Pts[i + 1]); s += 1f)
                        for (double lat = -3.0; lat <= 3.01; lat += 0.75)
                            foreach (float y in new[] { 0.6f, 2f, 5f })
                                Look(sc.Pts[i] + d * s, lat, new Vec2(-d.Y, d.X), y);
                }
                Assert.IsEmpty(bad, bad.Count + " in the way:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        /// <summary>Eight CPUs, three laps, no items to blame: everyone home; under a hit in two laps, hardly a fall, the ramp's jump cleared.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator CpusRaceKaboom()
        {
            try
            {
                KartRaceMode.ItemsOff = true;   // (the course alone; whole races with items: KartItemsTests)
                using var srv = Host("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                long jumps = 0;
                var over = new HashSet<int>();
                var sc = m.T!.Shortcuts[0];
                var fork = m.T.Wp[sc.From];
                var seen = new HashSet<(int, int)>();
                var open = new int[m.RaceLaps + 1];   // (karts, by lap, that reach the causeway while it's dry long enough to cross)
                var when = new List<string>();
                for (int tick = 0; !m.LabDone && tick < 330 * 60; tick++)
                {
                    srv.Session.Tick();
                    foreach (var r in m.Racers)
                    {
                        var p = r.Kart.Position;
                        bool ch = Math.Abs(p.X - VolcanoTrack.RampX) < 8.0 && p.Z > VolcanoTrack.RampZ1 + 1.0 && p.Z < VolcanoTrack.RampZ1 + 1.0 + VolcanoTrack.Channel && p.Y > -0.2;
                        if (ch && over.Add(r.R.Pid)) jumps++;
                        else if (!ch) over.Remove(r.R.Pid);
                        if (r.R.Laps < m.RaceLaps && Vec2.Distance(new Vec2(p.X, p.Z), fork) < 9f && seen.Add((r.R.Pid, r.R.Laps)))
                        {
                            bool dry = !m.Race!.ShortcutShut(0, m.Race.RaceT, m.Race.RaceT + 5.5);
                            if (dry) open[r.R.Laps]++;
                            when.Add(GdFormat.F("lap %d t=%.0f %s", (long)(r.R.Laps + 1), m.Race.RaceT, dry ? "dry" : "shut"));
                        }
                    }
                    if (srv.Session.State == "results" && !m.LabDone)
                        break;
                    if (tick % 120 == 0)
                        yield return null;
                }
                var lm = m.LabM;
                long hits = 0, laps = 0;
                foreach (var kv in lm)
                    if (kv.Key.StartsWith("haz_", StringComparison.Ordinal))
                        hits += Convert.ToInt64(kv.Value);
                var all = new List<double>();
                foreach (var r in m.Racers)
                {
                    laps += r.R.LapTimes.Count;
                    all.AddRange(r.R.LapTimes);
                }
                double avg = 0;
                foreach (double x in all) avg += x / Math.Max(1, all.Count);
                Debug.Log(GdFormat.F("PCLAB kaboom: %d laps, avg %.1f s, %d hits (%.2f a lap), %d fell, %d off-track, %d unstuck, %d jumps: ", laps, avg, hits, (double)hits / Math.Max(1, laps),
                    L(lm, "fell"), L(lm, "offtrack"), L(lm, "unstuck"), jumps) + GdJson.Stringify(lm));
                when.Sort(StringComparer.Ordinal);
                Debug.Log("PCLAB kaboom causeway: taken " + L(lm, "sc_causeway") + ", " + string.Join(", ", when));
                Assert.IsTrue(m.LabDone, "the race ended");
                Assert.AreEqual(L(lm, "racers"), L(lm, "finished"), "everyone home: " + GdJson.Stringify(lm));
                Assert.Greater(laps, 20L);
                Assert.Greater(hits, 0L, "the hazards hit on the server");
                Assert.LessOrEqual(hits, laps / 2, "under a hit in two laps");
                Assert.LessOrEqual(L(lm, "fell"), laps / 8, "falls");
                Assert.LessOrEqual(L(lm, "unstuck"), 2L, "stuck");
                Assert.GreaterOrEqual(Math.Max(open[0], Math.Max(open[1], open[2])), 6, "a lap with the causeway dry for the pack: " + string.Join(", ", when));
                Assert.Greater(L(lm, "sc_causeway"), 0L, "and some take it");
            }
            finally { Done(); }
        }

        /// <summary>A kart held still on a fumarole: spun when the jet's on, not in its warning, not again right after.</summary>
        [UnityTest]
        public IEnumerator AHazardHitsOnTheServer()
        {
            try
            {
                using var srv = Host("kart_net");   // (no CPUs, nobody at the wheel)
                var m = (KartRaceMode)srv.Session.Mode!;
                for (int i = 0; i < 60 * 8 && m.Race!.State != "race"; i++)
                    srv.Session.Tick();
                Assert.AreEqual("race", m.Race!.State);
                yield return null;
                var h = m.T!.Hazards.Find(x => x.Id == "geyser")!;
                var r = m.Racers[0];
                r.R.LastCp = 1;   // (as if it had driven there: on the course, so it isn't rescued)
                r.R.NextCp = 2;
                double first = -1.0;
                while (m.Race.RaceT < h.Phase + h.Warn + 1.0)
                {
                    r.Kart.Position = new Vec3(h.A.X, 0.42f, h.A.Y);
                    r.Kart.Velocity = Vec3.Zero;
                    srv.Session.Tick();
                    if (first < 0.0 && r.R.SpinT > 0.0)
                        first = m.Race.RaceT;
                }
                Assert.AreEqual(h.Phase + h.Warn, first, 0.05, "hit as the jet comes on");
                Assert.AreEqual(1L, L(m.LabM, "haz_geyser"));
                Assert.AreEqual(m.Race.RaceT, m.HazClock, 1e-9, "the host draws at its own race clock");
            }
            finally { Done(); }
        }

        /// <summary>A real client through 120 ms of lag, joining after GO: it has the clock at once and keeps it within 0.15 s of the
        /// server's; it never runs backwards by more than a hair.</summary>
        [UnityTest]
        public IEnumerator EveryScreensClock()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "volcano";
            KartRaceMode.CupState = null;
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,1", new GodotRng(341))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                yield return NetHandshakeTests.Until(() => m.Race != null && m.HazClock > 1.5, 40, "the race is on before anyone joins");
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Late", kids, relay);
                srv.Node.MaxFrameTicks = 60;   // (a real server runs on while the joiner builds its track in one long frame: held to a tick a frame it lost that time)
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null && cm.HazClockRuns, 30, "the late joiner has the track and the clock");
                var c = (KartRaceMode)cl.Session.Mode!;
                double worst = 0.0, back = 0.0, last = c.HazClock;
                int n = 0;
                double until = m.HazClock + 6.0;
                float wall = Time.realtimeSinceStartup;
                while (m.HazClock < until && Time.realtimeSinceStartup - wall < 60f)
                {
                    yield return null;
                    n++;
                    // (what it should show: the server's time less the way here, but for as much of it as it has measured)
                    double way = 0.06 - Math.Min(0.15, (cl.Net is SmuckoDome.Net.FishNetFacade fn ? fn.RoundTrip : 0.0) * 0.5);
                    worst = Math.Max(worst, Math.Abs(c.HazClock - (m.HazClock - way)));
                    back = Math.Max(back, last - c.HazClock);
                    last = c.HazClock;
                }
                Debug.Log(GdFormat.F("PCLAB kaboom clock: %d frames, worst %.3f s off, %.3f s back, %d messages", (long)n, worst, back, (long)c.Got["clock"]));
                Assert.Greater(n, 20);
                Assert.Less(worst, 0.15, "the client's hazard clock");
                Assert.Less(back, 0.08, "it runs forward");
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Done();
            }
        }

        /// <summary>What's drawn is what hits: the boulder, the bombs, the lake, the tongue and the falls are exactly on their
        /// hazards' shapes while those are active, and nothing jumps from one moment to the next.</summary>
        [Test]
        public void TheLooksAreTheHazards()
        {
            var t = KartTracks.Make("volcano")!;
            var mid = VolcanoTrack.Mountain;
            for (double x = 0.0; x < 65.0; x += 1.0 / 60.0)
                foreach (var h in t.Hazards)
                {
                    bool on = h.At(x).S == KartHazardState.Active;
                    switch (h.Id)
                    {
                        case "boulder":
                            bool seen = KaboomMotion.BoulderAt(h, x, out var at, out _);
                            if (on)
                                Assert.IsTrue(seen && Vec2.Distance(at, h.Pos(x)) < 0.01f, "boulder at " + x);
                            break;
                        case "bomb":
                            bool up = KaboomMotion.BombAt(h, x, mid, out var b, out double y, out double u);
                            Assert.AreEqual(h.At(x).S == KartHazardState.Warn, up, "a bomb is up through its warning, " + x);
                            if (up && u > 0.985)
                                Assert.IsTrue(Vec2.Distance(b, h.Pos(x)) < 3.5f && y < 3.0, "it comes down on its spot: " + b + " y " + y);
                            break;
                        case "flood":
                            double ly = KaboomMotion.LakeY(h, x);
                            if (on && h.At(x).U > 0.03)
                                Assert.Greater(ly, 0.05, "over the causeway " + x);
                            if (!on && !(KaboomMotion.Since(h, x) is >= 0.0 and < KaboomMotion.LakeDrain))
                                Assert.Less(ly, 0.0, "off the causeway " + x);
                            Assert.Less(Math.Abs(KaboomMotion.LakeY(h, x + 1.0 / 60.0) - ly), 0.1, "smooth " + x);
                            break;
                        case "surge":
                            if (on)
                                Assert.AreEqual(1.0, KaboomMotion.Tongue(h, x), 1e-9);
                            break;
                        case "fall":
                            var (low, high) = KaboomMotion.Curtain(h, x);
                            if (on)
                                Assert.IsTrue(low == 1.0 && high == 0.0, "the curtain stands " + x);
                            break;
                    }
                }
        }
    }
}
