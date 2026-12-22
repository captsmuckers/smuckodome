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
    /// STAMPEDE VALLEY in the real physics (port-only, 2026-12-21): the way is clear between the trees, the redwood, the cave and
    /// the bridge are shut, the CPUs finish a race with few hits and rescues, a hazard spins a kart on the server and what's drawn is where it
    /// hits; every screen's hazard clock is the server's. (Core's own rules: port/tests/Kart.)
    /// </summary>
    public class ParkTests
    {
        static long L(GdDict<string, object?> m, string k) => m.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;

        static SessionPeer Host(string lab)
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = "park";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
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

        /// <summary>Nothing solid stands on the road or within CLEAR of its edge, or on the shortcut, up to 4 m over the ground (5 in
        /// the middle of the road, the chase camera's room), but the start gate's posts.</summary>
        [UnityTest]
        public IEnumerator TheWayIsClear()
        {
            try
            {
                using var srv = Host("kart_track_park");
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = m.T!;
                var ps = srv.Session.PhysicsScene;
                Physics.SyncTransforms();
                var bad = new List<string>();
                var cols = new Collider[32];
                void Look(Vec2 q, float y)
                {
                    int n = ps.OverlapSphere(m.transform.TransformPoint(new Vec3(q.X, (float)t.GroundH(q) + y, q.Y).ToUnity()), 0.35f, cols, 1, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                        if ((cols[i].attachedRigidbody == null || cols[i].transform.IsChildOf(m.View!.Root)) && !(cols[i] is MeshCollider)
                            && !System.Text.RegularExpressions.Regex.IsMatch(cols[i].name, "^E[0-9]+$"))   // (the view's own moving things too, not the item boxes)
                            bad.Add(cols[i].name + " at " + q + " y " + y + " (" + cols[i].bounds + ")");
                }
                for (double s = 0.0; s < t.LapLen; s += 1.5)
                {
                    var p = t.AtLap(s);
                    var d = Vec2.Normalize(t.AtLap(Math.Min(t.LapLen - 0.01, s + 0.2)) - p);
                    if (float.IsNaN(d.X))
                        continue;
                                        for (double lat = -7.6; lat <= 7.61; lat += 0.38)
                    {
                        if (Vec2.Distance(p, Vec2.Zero) < 2.5f && Math.Abs(lat) > 4.4)
                            continue;   // (the gate)
                        var q = p + new Vec2(-d.Y, d.X) * (float)lat;
                        foreach (float y in new[] { 0.7f, 2f, 4f })
                            Look(q, y);
                        if (Math.Abs(lat) < 3.0)
                            Look(q, 5f);
                    }
                }
                var sc = t.Shortcuts[0];
                for (int i = 0; i < sc.Pts.Count - 1; i++)
                {
                    var d = Vec2.Normalize(sc.Pts[i + 1] - sc.Pts[i]);
                    for (float s = 0f; s < Vec2.Distance(sc.Pts[i], sc.Pts[i + 1]); s += 1f)
                        for (double lat = -2.5; lat <= 2.51; lat += 0.5)
                            foreach (float y in new[] { 0.6f, 2f, 5f })
                                Look(sc.Pts[i] + d * s + new Vec2(-d.Y, d.X) * (float)lat, y);
                }
                Assert.IsEmpty(bad, bad.Count + " in the way:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        /// <summary>The floor under a kart is Core's ground all round the lap, and both ways off it; the redwood, the cave and the
        /// bridge have walls where Core has them (within a metre behind) and a ceiling at their height or over it.</summary>
        [UnityTest]
        public IEnumerator TheShellsAreShut()
        {
            try
            {
                using var srv = Host("kart_track_park");
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = (ParkTrack)m.T!;
                var ps = srv.Session.PhysicsScene;
                Physics.SyncTransforms();
                Vector3 W(Vec2 p, double y) => m.transform.TransformPoint(new Vec3(p.X, (float)y, p.Y).ToUnity());
                var bad = new List<string>();
                double worst = 0.0;
                for (double s = 0.0; s < t.LapLen; s += 0.5)
                {
                    var p = t.AtLap(s);
                    var d = t.AtLap(Math.Min(t.LapLen - 0.01, s + 0.2)) - p;
                    if (d.Length() < 0.01f)
                        continue;
                    d = Vec2.Normalize(d);
                    foreach (double lat in new[] { -7.0, -4.5, -2.0, 0.0, 2.0, 4.5, 7.0 })
                    {
                        var q = p + new Vec2(-d.Y, d.X) * (float)lat;
                        double want = t.GroundH(q);
                        if (!ps.Raycast(W(q, want + 1.2), Vector3.down, out var hit, 3f, 1, QueryTriggerInteraction.Ignore))
                            bad.Add("no floor at " + q);
                        else if (hit.collider is MeshCollider && hit.collider.name != "col_cyl")
                        {
                            double off = Math.Abs(hit.point.y - W(q, want).y);
                            worst = Math.Max(worst, off);
                            if (off > 0.2)   // (Core rounds a cell off; the land is two triangles)
                                bad.Add(GdFormat.F("floor %.2f m off at ", off) + q + " s " + s);
                        }
                    }
                }
                foreach (var sh in t.Shells)
                {
                    for (double s = sh.S0 + 1.0; s < sh.S1 - 1.0; s += 1.0)
                    {
                        var p = t.AtLap(s);
                        var d = Vec2.Normalize(t.AtLap(s + 0.2) - p);
                        for (double lat = -(sh.HalfW - 1.0); lat <= sh.HalfW - 0.9; lat += 2.0)
                        {
                            var q = p + new Vec2(-d.Y, d.X) * (float)lat;
                            if (!ps.Raycast(W(q, t.GroundH(p) + 1.0), Vector3.up, out var up, (float)sh.High + 6f, 1, QueryTriggerInteraction.Ignore))
                                bad.Add(sh.Id + " is open on top at " + q);
                            else if (up.distance + 1.0 < sh.High - 0.2)
                                bad.Add(GdFormat.F("%s's roof is only %.1f m up at ", sh.Id, up.distance + 1.0) + q + " " + up.collider.name);
                        }
                    }
                    var (left, right) = t.ShellWalls(sh);
                    foreach (var wall in new[] { left, right })
                        for (int i = 0; i < wall.Count - 1; i++)
                            for (float k = 0.05f; k < 1f; k += 0.1f)
                            {
                                var p = Vec2.Lerp(wall[i], wall[i + 1], k);
                                var road = t.AtLap(sh.S0);
                                for (double s = sh.S0; s < sh.S1; s += 0.5)
                                    if (Vec2.Distance(t.AtLap(s), p) < Vec2.Distance(road, p))
                                        road = t.AtLap(s);
                                var o = Vec2.Normalize(p - road);
                                foreach (double y in new[] { 0.7, sh.High * 0.5, sh.High - 1.0 })
                                    if (!ps.Raycast(W(p - o * 1.0f, t.GroundH(road) + y), (W(p + o, 0) - W(p, 0)).normalized, 2.1f, 1, QueryTriggerInteraction.Ignore))
                                        bad.Add(sh.Id + "'s wall is open at " + p + " y " + y);
                            }
                }
                Debug.Log(GdFormat.F("PCLAB park floor: worst %.3f m off", worst));
                Assert.IsEmpty(bad, bad.Count + " wrong:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        /// <summary>Eight CPUs, three laps, no items to blame: everyone home; under a hit in two laps, hardly a fall.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator CpusRaceTheValley()
        {
            try
            {
                KartRaceMode.ItemsOff = true;   // (the course alone; whole races with items: KartItemsTests)
                using var srv = Host("kart");
                var m = (KartRaceMode)srv.Session.Mode!;
                double deepest = 0.0;
                for (int tick = 0; !m.LabDone && tick < 330 * 60; tick++)
                {
                    srv.Session.Tick();
                    foreach (var r in m.Racers)
                    {
                        deepest = Math.Min(deepest, r.Kart.Position.Y);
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
                Debug.Log(GdFormat.F("PCLAB park: %d laps, avg %.1f s, %d hits (%.2f a lap), %d fell, %d off-track, %d unstuck, lowest %.1f m: ", laps, avg, hits, (double)hits / Math.Max(1, laps),
                    L(lm, "fell"), L(lm, "offtrack"), L(lm, "unstuck"), deepest) + GdJson.Stringify(lm));
                Assert.IsTrue(m.LabDone, "the race ended");
                Assert.AreEqual(L(lm, "racers"), L(lm, "finished"), "everyone home: " + GdJson.Stringify(lm));
                Assert.Greater(laps, 20L);
                Assert.Greater(hits, 0L, "the hazards hit on the server");
                Assert.LessOrEqual(hits, laps / 2, "under a hit in two laps: " + GdJson.Stringify(lm));
                Assert.LessOrEqual(L(lm, "fell"), laps / 8, "falls");
                Assert.LessOrEqual(L(lm, "unstuck"), 2L, "stuck");
            }
            finally { Done(); }
        }

        /// <summary>A kart held still by the bear: spun when it's up, not in its warning, not again right after.</summary>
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
                var h = m.T!.Hazards.Find(x => x.Id == "bear")!;
                var r = m.Racers[0];
                r.R.LastCp = 3;   // (as if it had driven there: on the course, so it isn't rescued)
                r.R.NextCp = 4;
                double first = -1.0;
                while (m.Race.RaceT < h.Phase + h.Warn + 1.0)
                {
                    r.Kart.Position = new Vec3(h.A.X, (float)m.T.GroundH(h.A) + 0.42f, h.A.Y);
                    r.Kart.Velocity = Vec3.Zero;
                    srv.Session.Tick();
                    if (first < 0.0 && r.R.SpinT > 0.0)
                        first = m.Race.RaceT;
                }
                Assert.AreEqual(h.Phase + h.Warn, first, 0.05, "hit as the bear swipes");
                Assert.AreEqual(1L, L(m.LabM, "haz_bear"));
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
            KartRaceMode.TrackArg = "park";
            KartRaceMode.CupState = null;
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(7), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,1", new GodotRng(341))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(7));
                srv.PumpEachTick(proxy);
                yield return NetHandshakeTests.Until(() => m.Race != null && m.HazClock > 1.5, 40, "the race is on before anyone joins");
                var cl = DeadlineLabTests.Join(LabPort.At(7), "Late", kids, relay);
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
                Debug.Log(GdFormat.F("PCLAB park clock: %d frames, worst %.3f s off, %.3f s back, %d messages", (long)n, worst, back, (long)c.Got["clock"]));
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

        /// <summary>What's drawn is what hits: everything is all there exactly while its hazard is active, on its shape, and nothing
        /// jumps.</summary>
        [Test]
        public void TheLooksAreTheHazards()
        {
            var t = KartTracks.Make("park")!;
            Assert.AreEqual(9, t.Hazards.FindAll(h => h.Id == "bison").Count);
            for (double x = 0.0; x < 80.0; x += 1.0 / 60.0)
            {
                foreach (var h in t.Hazards)
                {
                    bool on = h.At(x).S == KartHazardState.Active;
                    if (on)
                        Assert.AreEqual(1.0, ManorMotion.Out(h, x, 0.4, 0.5), 1e-9, h.Id + " at " + x);
                    switch (h.Id)
                    {
                        case "bison":
                        {
                            ParkMotion.Bison(h, x, out double along, out double run, out double there);
                            ParkMotion.Bison(h, x + 1.0 / 60.0, out double next, out _, out double then);
                            var at = h.A + Vec2.Normalize(h.B - h.A) * (float)along;
                            if (on)
                            {
                                Assert.Less(Vec2.Distance(at, h.Pos(x)), 0.02f, "a bison at " + x);
                                Assert.AreEqual(1.0, there, 1e-9, "all there " + x);
                                Assert.AreEqual(1.0, run, 1e-9, "running " + x);
                            }
                            else if (there > 0.02 && h.At(x).S == KartHazardState.Idle)
                                Assert.Greater(t.RoadDist(at).D, 6.2, "off the road " + x);
                            if (there > 0.02 && then > 0.02)
                                Assert.Less(Math.Abs(next - along), 0.2, "no jumps " + x);
                            break;
                        }
                        case "log":
                            if (on)
                                Assert.AreEqual(0.0, ParkMotion.LogOff(h, x), 1e-9, "the log " + x);
                            break;
                        case "pinecone":
                        {
                            double y = ParkMotion.ConeY(h, x, 15.0, out double there);
                            if (on)
                            {
                                Assert.AreEqual(0.0, y, 1e-9, "down " + x);
                                Assert.AreEqual(1.0, there, 1e-9, "all there " + x);
                            }
                            break;
                        }
                    }
                }
            }
            // the herd stays inside the trail's boxes all the way round
            for (double f = 0.0; f < 1.0; f += 0.01)
            {
                var (a, c, _) = ParkMotion.Ring(f);
                var (a1, c1, _) = ParkMotion.Ring(f + 0.01);
                Assert.LessOrEqual(Math.Abs(a), 0.9 + 1e-9);
                Assert.LessOrEqual(Math.Abs(c), 0.5 + 1e-9);
                Assert.Less(Math.Abs(a1 - a) + Math.Abs(c1 - c), 0.25, "round without a jump " + f);
            }
        }
    }
}
