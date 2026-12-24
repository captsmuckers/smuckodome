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
    /// NEON CITY in the real physics (port-only, 2026-12-21): the way is clear between the towers, the halls, the arcade machine, the
    /// lounge and the tunnel are shut, the CPUs finish a race with few hits and rescues, a hazard spins a kart on the server; every
    /// screen's hazard clock is the server's. (Core's own rules: port/tests/Kart.)
    /// </summary>
    public class NeonTests
    {
        [TearDown]
        public void AsTheSettingSays() => Calm.Force = null;

        static long L(GdDict<string, object?> m, string k) => m.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;

        static SessionPeer Host(string lab)
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = "neon";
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
                using var srv = Host("kart_track_neon");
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
                    bool deep = t.DipAt(p).Dip != null;
                    for (double lat = -7.6; lat <= 7.61; lat += 0.38)
                    {
                        if (Vec2.Distance(p, Vec2.Zero) < 2.5f && Math.Abs(lat) > 4.4)
                            continue;   // (the gate)
                        var q = p + new Vec2(-d.Y, d.X) * (float)lat;
                        if (deep && t.RoadDist(q).D > 7.05)
                            continue;   // (outside a bend: past the tunnel's wall)
                        if (Math.Abs(lat) > 7.0 && t.Rooms.Exists(r => r.Floor.Grow(3f).HasPoint(q)))
                            continue;   // (the halls' walls come closer than the street's runoff)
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
                        for (double lat = -3.0; lat <= 3.01; lat += 0.75)
                            foreach (float y in new[] { 0.6f, 2f, 5f })
                                Look(sc.Pts[i] + d * s + new Vec2(-d.Y, d.X) * (float)lat, y);
                }
                Assert.IsEmpty(bad, bad.Count + " in the way:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        /// <summary>The floor under a kart is Core's ground everywhere on the course (no steps, no holes: the ramps, the bends
        /// underground); every room has walls you can't pass and a ceiling at its height; the tunnel has both too.</summary>
        [UnityTest]
        public IEnumerator TheTownIsShut()
        {
            try
            {
                using var srv = Host("kart_track_neon");
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = (NeonTrack)m.T!;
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
                        if (t.DipAt(p).Dip != null && t.RoadDist(q).D > 7.2)
                            continue;
                        double want = t.GroundH(q);
                        if (!ps.Raycast(W(q, want + 1.2), Vector3.down, out var hit, 3f, 1, QueryTriggerInteraction.Ignore))
                            bad.Add("no floor at " + q);
                        else if (hit.collider.name != "col_cyl")   // (a drum at the curb)
                        {
                            double off = Math.Abs(hit.point.y - W(q, want).y);
                            worst = Math.Max(worst, off);
                            if (off > 0.12)
                                bad.Add(GdFormat.F("floor %.2f m off at ", off) + q + " s " + s + " " + hit.collider.name);
                        }
                    }
                    var (dip, at) = t.DipAt(p);
                    if (dip != null && dip.RoofedAt(at) && !ps.Raycast(W(p, t.GroundH(p) + 1.0), Vector3.up, 8f, 1, QueryTriggerInteraction.Ignore))
                        bad.Add("no roof underground at " + p);
                }
                foreach (var r in t.Rooms)
                    for (float x = r.Floor.Position.X + 2f; x < r.Floor.End.X - 1f; x += 6f)
                        for (float z = r.Floor.Position.Y + 2f; z < r.Floor.End.Y - 1f; z += 6f)
                        {
                            var p = new Vec2(x, z);
                            if (!ps.Raycast(W(p, 1.0), Vector3.up, (float)r.High + 2f, 1, QueryTriggerInteraction.Ignore))
                                bad.Add(r.Id + " is open on top at " + p);
                        }
                foreach (var (a, b, room) in t.Walls())
                    for (float k = 0.02f; k < 1f; k += 0.04f)
                    {
                        var p = Vec2.Lerp(a, b, k);
                        var n = Vec2.Normalize(new Vec2(-(b - a).Y, (b - a).X)) * 1.5f;
                        foreach (double y in new[] { 0.7, 6.0, t.Rooms[room].High - 1.0 })
                            if (!ps.Raycast(W(p + n, y), W(p - n, y) - W(p + n, y), 3f, 1, QueryTriggerInteraction.Ignore))
                                bad.Add(t.Rooms[room].Id + "'s wall is open at " + p + " y " + y);
                    }
                var sh = t.Shells[0];
                for (double s = sh.S0 + 1.0; s < sh.S1 - 1.0; s += 1.5)
                {
                    var p = t.AtLap(s);
                    var d = Vec2.Normalize(t.AtLap(s + 0.5) - p);
                    var n = new Vec2(-d.Y, d.X);
                    foreach (double lat in new[] { -9.0, -4.0, 0.0, 4.0, 9.0 })
                        if (!ps.Raycast(W(p + n * (float)lat, 1.0), Vector3.up, (float)sh.High + 1f, 1, QueryTriggerInteraction.Ignore))
                            bad.Add("the arcade machine is open on top at " + (p + n * (float)lat));
                    foreach (float side in new[] { -1f, 1f })
                        foreach (double y in new[] { 0.7, 6.0, sh.High - 1.0 })
                            if (!ps.Raycast(W(p, y), W(p + n * side, y) - W(p, y), (float)sh.HalfW + 1f, 1, QueryTriggerInteraction.Ignore))
                                bad.Add("the arcade machine's side is open at " + p + " y " + y);
                }
                var sc = t.Shortcuts[0].Pts;
                int inside = 0;
                for (int i = 0; i < sc.Count - 1; i++)
                    for (float k = 0f; k < 1f; k += 0.05f)
                    {
                        var p = Vec2.Lerp(sc[i], sc[i + 1], k);
                        if (t.RoadDist(p).D < t.W * 0.5 + 5.0)
                            continue;
                        inside++;
                        if (!ps.Raycast(W(p, 1.0), Vector3.up, 8f, 1, QueryTriggerInteraction.Ignore))
                            bad.Add("the lounge is open on top at " + p);
                        var n = Vec2.Normalize(new Vec2(-(sc[i + 1] - sc[i]).Y, (sc[i + 1] - sc[i]).X));
                        foreach (float side in new[] { -1f, 1f })
                            if (!ps.Raycast(W(p, 0.7), W(p + n * side, 0.7) - W(p, 0.7), 5f, 1, QueryTriggerInteraction.Ignore))
                                bad.Add("the lounge's side is open at " + p);
                    }
                Assert.Greater(inside, 15, "the lounge was looked at");
                Debug.Log(GdFormat.F("PCLAB neon floor: worst %.3f m off", worst));
                Assert.IsEmpty(bad, bad.Count + " wrong:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        /// <summary>Eight CPUs, three laps, no items to blame: everyone home; under a hit in two laps, hardly a fall.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator CpusRaceTheTown()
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
                Debug.Log(GdFormat.F("PCLAB neon: %d laps, avg %.1f s, %d hits (%.2f a lap), %d fell, %d off-track, %d unstuck, lowest %.1f m: ", laps, avg, hits, (double)hits / Math.Max(1, laps),
                    L(lm, "fell"), L(lm, "offtrack"), L(lm, "unstuck"), deepest) + GdJson.Stringify(lm));
                Assert.IsTrue(m.LabDone, "the race ended");
                Assert.AreEqual(L(lm, "racers"), L(lm, "finished"), "everyone home: " + GdJson.Stringify(lm));
                Assert.Greater(laps, 20L);
                Assert.Less(deepest, -7.0, "they went underground");
                Assert.Greater(hits, 0L, "the hazards hit on the server");
                Assert.LessOrEqual(hits, laps / 2, "under a hit in two laps: " + GdJson.Stringify(lm));
                Assert.LessOrEqual(L(lm, "fell"), laps / 8, "falls");
                Assert.LessOrEqual(L(lm, "unstuck"), 2L, "stuck");
            }
            finally { Done(); }
        }

        /// <summary>A kart held still where the firewall comes up: spun when it does, not in its warning, not again right after.</summary>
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
                var h = m.T!.Hazards.Find(x => x.Id == "firewall")!;
                var r = m.Racers[0];
                r.R.LastCp = 5;   // (as if it had driven there: on the course, so it isn't rescued)
                r.R.NextCp = 6;
                double first = -1.0;
                while (m.Race.RaceT < h.Phase + h.Warn + 1.0)
                {
                    r.Kart.Position = new Vec3(h.A.X, (float)m.T.GroundH(h.A) + 0.42f, h.A.Y);
                    r.Kart.Velocity = Vec3.Zero;
                    srv.Session.Tick();
                    if (first < 0.0 && r.R.SpinT > 0.0)
                        first = m.Race.RaceT;
                }
                Assert.AreEqual(h.Phase + h.Warn, first, 0.05, "hit as the wall goes up");
                Assert.AreEqual(1L, L(m.LabM, "haz_firewall"));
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
            KartRaceMode.TrackArg = "neon";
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
                srv.Node.MaxFrameTicks = 1;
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
                    worst = Math.Max(worst, Math.Abs(c.HazClock - m.HazClock));
                    back = Math.Max(back, last - c.HazClock);
                    last = c.HazClock;
                }
                Debug.Log(GdFormat.F("PCLAB neon clock: %d frames, worst %.3f s off, %.3f s back, %d messages", (long)n, worst, back, (long)c.Got["clock"]));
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

        /// <summary>What's drawn is where it hits, for as long as it hits, and nothing jumps: the ball, the dragon's head, the dancer's feet, the
        /// pixel bats, the signs; and the surge's dark is a second long and over with it.</summary>
        [Test]
        public void TheLooksAreTheHazards()
        {
            var t = KartTracks.Make("neon")!;
            const double Dt = 1.0 / 60.0;
            for (double x = 0.0; x < 80.0; x += Dt)
                foreach (var h in t.Hazards)
                {
                    bool on = h.At(x).S == KartHazardState.Active;
                    (Vec2 P, double Y) at, next;
                    double fast;   // (m/s: faster than this is a jump)
                    switch (h.Id)
                    {
                        case "roulette_ball": (at, next, fast) = (NeonMotion.Ball(h, x), NeonMotion.Ball(h, x + Dt), 45.0); break;
                        case "neon_dragon": (at, next, fast) = (NeonMotion.Dragon(h, x), NeonMotion.Dragon(h, x + Dt), 25.0); break;
                        case "pixel_bug": (at, next, fast) = (NeonMotion.Hopper(h, x), NeonMotion.Hopper(h, x + Dt), 40.0); break;
                        case "falling_sign":
                            if (on)
                                Assert.AreEqual(0.0, NeonMotion.SignY(h, x), 1e-9, "down at " + x);
                            continue;
                        case "hologram":
                            int foot = h.Cycle(x) % 2;
                            if (on)
                            {
                                var f = NeonMotion.Foot(h, x, foot);
                                Assert.Less(Vec2.Distance(f.P, h.Pos(x)), 0.02f, "her foot at " + x);
                                Assert.AreEqual(0.0, f.Y, 1e-9, "down at " + x);
                                Assert.Greater(NeonMotion.Foot(h, x, 1 - foot).Y, 3.0, "the other's up at " + x);
                            }
                            for (int k = 0; k < 2; k++)
                            {
                                var (a, b) = (NeonMotion.Foot(h, x, k), NeonMotion.Foot(h, x + Dt, k));
                                Assert.Less(Vec2.Distance(a.P, b.P) + Math.Abs(a.Y - b.Y), 30.0 * Dt, "foot " + k + " jumps at " + x);
                            }
                            continue;
                        default: continue;
                    }
                    if (on)
                    {
                        Assert.Less(Vec2.Distance(at.P, h.Pos(x)), 0.02f, h.Id + " at " + x);
                        Assert.LessOrEqual(at.Y, h.R + 0.01, h.Id + " is low at " + x);
                    }
                    Assert.Less(Vec2.Distance(at.P, next.P) + Math.Abs(at.Y - next.Y), fast * Dt, h.Id + " jumps at " + x);
                }
            var e = t.Erupt!;
            double hit = e.Phase + e.Warn;
            // (as it was made: it stutters, is too bright, goes nearly dark, and is back)
            Calm.Force = false;
            Assert.AreEqual(1.0, NeonMotion.Power(e, e.Phase - 0.1), 1e-9);
            Assert.Greater(NeonMotion.Power(e, hit + 2.0), 1.3, "too bright");
            Assert.Less(NeonMotion.Power(e, hit + e.On - 0.5), 0.1, "a second of dark");
            Assert.AreEqual(1.0, NeonMotion.Power(e, hit + e.On + 0.6), 1e-9, "back on");
            // (with "Reduce flashing" on: it swells, sinks to half and comes back, each over a second, two seconds apart)
            Calm.Force = true;
            Assert.AreEqual(1.0, NeonMotion.Power(e, e.Phase - 0.1), 1e-9);
            Assert.Greater(NeonMotion.Power(e, hit + 2.0), 1.2, "brighter");
            Assert.AreEqual(0.5, NeonMotion.Power(e, hit + e.On - 0.5), 1e-9, "a second at half (never dark: nothing blinks)");
            Assert.AreEqual(1.0, NeonMotion.Power(e, hit + e.On + 1.1), 1e-9, "back on");
            for (double x = e.Phase; x < hit + e.On + 3.0; x += 0.02)
                Assert.Less(Math.Abs(NeonMotion.Power(e, x + 0.02) - NeonMotion.Power(e, x)), 0.03, "it swells, it doesn't switch: at " + x);
        }
    }
}
