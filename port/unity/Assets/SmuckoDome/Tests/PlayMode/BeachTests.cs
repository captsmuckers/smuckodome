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
    /// SUNNY BOARDWALK in the real physics (port-only, 2026-12-21): the way is clear, there's a rail on both sides all the way round (tall ones over the coaster's and the
    /// pier's drops), the funhouse, the ghost train and the staff's passage have walls and roofs, the CPUs finish a race with few hits and no falls, a hazard
    /// spins a kart on the server, what's drawn is where it hits, every screen's clock is the server's, and the big drop doesn't throw a kart half as fast again
    /// as today's. (Core's own rules: port/tests/Kart.)
    /// </summary>
    public class BeachTests
    {
        static long L(GdDict<string, object?> m, string k) => m.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;

        static SessionPeer Host(string lab)
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = "beach";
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
                using var srv = Host("kart_track_beach");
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
                            foreach (float y in new[] { 0.6f, 2f, 4.6f })
                                Look(sc.Pts[i] + d * s + new Vec2(-d.Y, d.X) * (float)lat, y);
                }
                Assert.IsEmpty(bad, bad.Count + " in the way:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        /// <summary>The floor under a kart is Core's ground all round the lap and both ways off it, with no steps in it; a rail on both sides all the way but where
        /// the staff's ramp leaves (it has its own); walls and roofs on everything the road goes through.</summary>
        [UnityTest]
        public IEnumerator TheRidesAreShut()
        {
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                using var srv = Host("kart_track_beach");
                Debug.Log(GdFormat.F("PCLAB beach build: %.0f ms to load the mode and build the track's solids", clock.Elapsed.TotalMilliseconds));   // (a slow one makes a late joiner's clock late)
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = (BeachTrack)m.T!;
                var ps = srv.Session.PhysicsScene;
                Physics.SyncTransforms();
                Vector3 W(Vec2 p, double y) => m.transform.TransformPoint(new Vec3(p.X, (float)y, p.Y).ToUnity());
                bool Hit(Vec2 a, Vec2 b, double y) => ps.Raycast(W(a, y), (W(b, y) - W(a, y)).normalized, Vec2.Distance(a, b), 1, QueryTriggerInteraction.Ignore);
                bool Roof(Vec2 p, double high) => ps.Raycast(W(p, t.GroundH(p) + 1.0), Vector3.up, (float)high, 1, QueryTriggerInteraction.Ignore);
                var bad = new List<string>();
                double worst = 0.0, step = 0.0;
                var last = new double[7];
                int lastI = -1;
                var room = t.Rooms[0];
                var ghost = t.Shells[0];
                for (double s = 0.0; s < t.LapLen; s += 0.5)
                {
                    var p = t.AtLap(s);
                    var d = t.AtLap(Math.Min(t.LapLen - 0.01, s + 0.2)) - p;
                    if (d.Length() < 0.01f)
                        continue;
                    d = Vec2.Normalize(d);
                    var r = new Vec2(-d.Y, d.X);
                    double[] lats = { -7.0, -4.5, -2.0, 0.0, 2.0, 4.5, 7.0 };
                    int seg = t.RoadDist(p).I;
                    for (int k = 0; k < 7; k++)
                    {
                        var q = p + r * (float)lats[k];
                        double want = t.GroundH(q);
                        if (!ps.Raycast(W(q, want + 1.2), Vector3.down, out var hit, 3f, 1, QueryTriggerInteraction.Ignore))
                        {
                            bad.Add("no floor at " + q);
                            continue;
                        }
                        if (!(hit.collider is MeshCollider) || hit.collider.name == "col_cyl")
                            continue;   // (a bin at the curb)
                        double y = hit.point.y - W(q, 0.0).y, off = Math.Abs(y - want);
                        worst = Math.Max(worst, off);
                        if (off > 0.2)
                            bad.Add(GdFormat.F("floor %.2f m off at ", off) + q + " s " + s);
                        if (seg == lastI)
                        {
                            step = Math.Max(step, Math.Abs(y - last[k]));
                            if (Math.Abs(y - last[k]) > (Math.Abs(lats[k]) < 5.0 ? 0.2 : 0.5))
                                bad.Add(GdFormat.F("a step of %.2f m at ", Math.Abs(y - last[k])) + q);
                        }
                        last[k] = y;
                    }
                    lastI = seg;
                    // a rail (or a wall) each side; at a bend, across the corner itself
                    float far = 10.6f;
                    Vec2 from = p, o = r;
                    for (int k = 0; k < t.Wp.Count; k++)
                        if (Vec2.Distance(p, t.Wp[k]) < 6f)
                        {
                            Vec2 d0 = Vec2.Normalize(t.Wp[k] - t.Wp[(k - 1 + t.Wp.Count) % t.Wp.Count]), d1 = Vec2.Normalize(t.Wp[(k + 1) % t.Wp.Count] - t.Wp[k]), mid = Vec2.Normalize(d0 + d1);
                            (from, o, far) = (t.Wp[k], new Vec2(-mid.Y, mid.X), 10.6f / Math.Max(0.5f, Vec2.Dot(mid, d0)));
                        }
                    double drop = s > t.Cum[1] + 6.0 && s < t.Cum[BeachTrack.Foot] || s > t.Cum[18] && s < t.Cum[23] ? 4.4 : 0.8;
                    foreach (float side in new[] { -1f, 1f })
                        foreach (double y in new[] { 0.5, drop })
                            if (!Hit(from, from + o * side * far, t.GroundH(from) + y) && t.ShortcutDist(from + o * side * 9.35f).D > 4.6)
                                bad.Add("nothing on the " + (side < 0 ? "left" : "right") + " at " + from + " s " + s + ", " + y + " m up");
                    if (room.Floor.Grow(-0.6f).HasPoint(p))
                        for (double lat = -8.0; lat <= 8.0; lat += 4.0)
                            if (room.Floor.Grow(-0.3f).HasPoint(p + r * (float)lat) && !Roof(p + r * (float)lat, room.High + 1.0))
                                bad.Add("the funhouse is open on top at " + p);
                    if (s > ghost.S0 + 0.3 && s < ghost.S1 - 0.3)
                        for (double lat = -8.0; lat <= 8.0; lat += 4.0)
                            if (!Roof(p + r * (float)lat, ghost.High + 0.6))
                                bad.Add("the ghost train is open on top at " + p);
                }
                foreach (var (a, b, _) in t.Walls())
                    for (float k = 0.02f; k < 1f; k += 0.03f)
                    {
                        var p = Vec2.Lerp(a, b, k);
                        var n = Vec2.Normalize(new Vec2(-(b - a).Y, (b - a).X)) * 1.5f;
                        foreach (double y in new[] { 0.7, 6.0, room.High - 1.0 })
                            if (!Hit(p + n, p - n, y) && !Hit(p - n, p + n, y))
                                bad.Add("the funhouse's wall is open at " + p + " y " + y);
                    }
                // the staff's passage: a wall each side and a ceiling, from their door to the mirrors
                var sc = t.Shortcuts[0];
                for (int i = 0; i < sc.Pts.Count - 1; i++)
                {
                    var d = Vec2.Normalize(sc.Pts[i + 1] - sc.Pts[i]);
                    var r = new Vec2(-d.Y, d.X);
                    for (float s = 1f; s < Vec2.Distance(sc.Pts[i], sc.Pts[i + 1]); s += 1f)
                    {
                        var p = sc.Pts[i] + d * s;
                        if (!room.Floor.Grow(-0.8f).HasPoint(p) || t.RoadDist(p).D < 14.0)
                            continue;
                        if (!Roof(p, 5.6)) bad.Add("the passage is open on top at " + p);
                        foreach (float side in new[] { -1f, 1f })
                            if (!Hit(p, p + r * side * 5.4f, 1.0)) bad.Add("the passage is open at the side at " + p);
                    }
                }
                Debug.Log(GdFormat.F("PCLAB beach floor: worst %.3f m off, highest step in half a metre %.3f m", worst, step));
                Assert.IsEmpty(bad, bad.Count + " wrong:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        /// <summary>Over the top and down the big drop at 25 m/s (today's karts do 13, the next ones 19): the road never falls away faster than they do.</summary>
        [Test]
        public void TheBigDropKeepsYouDown()
        {
            var t = (BeachTrack)KartTracks.Make("beach")!;
            double worst = 0.0, at = 0.0;
            for (double s = 0.0; s < t.LapLen; s += 1.0)
            {   // (over 6 m: a kart's own springs take what's shorter)
                double bend = -(t.Land.ProfAt(s + 6.0) - 2.0 * t.Land.ProfAt(s) + t.Land.ProfAt(s - 6.0)) / 36.0;
                if (bend > worst && s < t.Cum[BeachTrack.Foot + 1])
                    (worst, at) = (bend, s);
            }
            double lift = Math.Sqrt(9.8 / worst);
            Debug.Log(GdFormat.F("PCLAB beach drop: the coaster would throw a kart at %.1f m/s, at s %.0f", lift, at));
            Assert.Greater(lift, 25.0);
        }

        /// <summary>Eight CPUs, three laps, no items to blame: everyone home; under a hit in two laps, not one fall.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator CpusRaceTheBoardwalk()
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
                Debug.Log(GdFormat.F("PCLAB beach: %d laps, avg %.1f s, %d hits (%.2f a lap), %d fell, %d off-track, %d unstuck, lowest %.1f m: ", laps, avg, hits, (double)hits / Math.Max(1, laps),
                    L(lm, "fell"), L(lm, "offtrack"), L(lm, "unstuck"), deepest) + GdJson.Stringify(lm));
                Assert.IsTrue(m.LabDone, "the race ended");
                Assert.AreEqual(L(lm, "racers"), L(lm, "finished"), "everyone home: " + GdJson.Stringify(lm));
                Assert.Greater(laps, 20L);
                Assert.Greater(hits, 0L, "the hazards hit on the server");
                Assert.LessOrEqual(hits, laps / 2, "under a hit in two laps: " + GdJson.Stringify(lm));
                Assert.AreEqual(0L, L(lm, "fell"), "falls");
                Assert.LessOrEqual(L(lm, "unstuck"), 2L, "stuck");
            }
            finally { Done(); }
        }

        /// <summary>A kart held still over the shark's first hole: spun as it comes up, not in its warning.</summary>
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
                var h = m.T!.Hazards.Find(x => x.Id == "shark")!;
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
                Assert.AreEqual(h.Phase + h.Warn, first, 0.05, "hit as it breaks the boards");
                Assert.AreEqual(1L, L(m.LabM, "haz_shark"));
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
            KartRaceMode.TrackArg = "beach";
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
                Debug.Log(GdFormat.F("PCLAB beach clock: %d frames, worst %.3f s off, %.3f s back, %d messages", (long)n, worst, back, (long)c.Got["clock"]));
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

        /// <summary>What's drawn is what hits: everything is all there exactly while its hazard is active, on its shape, and nothing jumps.</summary>
        [Test]
        public void TheLooksAreTheHazards()
        {
            var t = (BeachTrack)KartTracks.Make("beach")!;
            const double Dt = 1.0 / 60.0;
            var e = t.Erupt!;
            var was = BeachMotion.Wheel(t, 0.0);
            for (double x = 0.0; x < 80.0; x += Dt)
            {
                var w = BeachMotion.Wheel(t, x);
                var roll = t.Hazards.Find(h => h.Id == "rolling_wheel" && h.At(x).S == KartHazardState.Active);
                if (roll != null)
                {
                    Assert.IsTrue(w.There && w.Loose, "rolling " + x);
                    Assert.Less(Vec2.Distance(w.P, roll.Pos(x)), 0.02f, "its rim is on Core's box " + x);
                    Assert.AreEqual(0.0, w.Y, 1e-9, "on the boards " + x);
                    Assert.AreEqual(0.0, w.Lean, 1e-9, "upright " + x);
                    Assert.Greater(Vec2.Dot(w.D, roll.Dir), 0.999f, "the way Core's goes " + x);
                }
                if (w.There && was.There)
                {
                    Assert.Less(Vec2.Distance(w.P, was.P), 30.0 * Dt + 0.7, "the wheel jumps " + x);   // (up to 1.5 m between two of Core's stretches)
                    Assert.Less(Math.Abs(w.Y - was.Y), 30.0 * Dt, "the wheel jumps up " + x);
                }
                was = w;
                double into = KaboomMotion.Into(e, x);
                if (into < 0.0 || into > BeachMotion.Rise + BeachMotion.RiseFor)
                    Assert.AreEqual((0.0, 0f), (w.Y - BeachMotion.StandY, Vec2.Distance(w.P, BeachTrack.BigWheel)), "on its stand " + x);
                foreach (var h in t.Hazards)
                {
                    bool on = h.At(x).S == KartHazardState.Active;
                    double c = KaboomMotion.Into(h, x);
                    if (on)
                        Assert.AreEqual(1.0, ManorMotion.Out(h, x, 0.4, 0.5), 1e-9, h.Id + " at " + x);
                    switch (h.Id)
                    {
                        case "shark":
                            if (on)
                                Assert.GreaterOrEqual(BeachMotion.Shark(h, x), 0.549, "out of its hole " + x);
                            else if (c >= 0.0 && c < h.Warn - BeachMotion.Burst || c > h.Warn + h.On + BeachMotion.Sink)
                                Assert.AreEqual(0.0, BeachMotion.Shark(h, x), 1e-9, "under the boards " + x);
                            if (on)
                                Assert.AreEqual(1.0, BeachMotion.Hole(h, x), 1e-9, "its hole's open " + x);
                            break;
                        case "coaster_car":
                        {
                            bool there = BeachMotion.Car(h, x, out double along, out double up);
                            Assert.AreEqual(there, on || c >= h.Warn - BeachMotion.CarHatch && c <= h.Warn + h.On + BeachMotion.CarHatch, "the car " + x);
                            if (there && up < -0.05)
                                Assert.Greater(BeachMotion.Hatch(h, x, along > 1.0), 0.9, "it goes through an open hatch " + x);
                            if (on)
                            {
                                Assert.AreEqual(0.0, up, 1e-9, "on the rails " + x);
                                Assert.Less(Vec2.Distance(h.A + Vec2.Normalize(h.B - h.A) * (float)along, h.Pos(x)), 0.02f, "the car at " + x);
                            }
                            break;
                        }
                        case "boxing_glove":
                            if (on)
                            {
                                Assert.AreEqual(0.0, BeachMotion.Glove(h, x), 1e-9, "the glove's where Core has it " + x);
                                Assert.AreEqual(1.0, BeachMotion.Mouth(h, x), 1e-9, "his mouth is open " + x);
                            }
                            else if (c > h.Warn + h.On + 0.71 || c >= 0.0 && c < h.Warn - BeachMotion.GlovePush - 0.02)
                                Assert.Greater(BeachMotion.Glove(h, x), BeachMotion.GloveBack - 0.01, "drawn back " + x);
                            break;
                        case "loose_cabin":
                        {
                            var from = BeachMotion.Wheel(t, h.Phase);
                            bool there = BeachMotion.Cabin(h, x, from.P, 30.0, new Vec2(1, 0), out var at, out double up, out _);
                            if (on)
                            {
                                Assert.IsTrue(there, "there " + x);
                                Assert.Less(Vec2.Distance(at, h.Pos(x)), 0.01f, "a cabin on its spot " + x);
                                Assert.LessOrEqual(up, 0.5, "never over a kart's head " + x);
                            }
                            else if (c > h.Warn - 0.05 && c < h.Warn)
                                Assert.Less(Vec2.Distance(at, h.Pos(x)), 5f, "nearly down " + x);
                            break;
                        }
                        case "crabs":
                        {
                            bool there = ManorMotion.Crossing(h, x, 1.5, 1.5, out var at, out _);
                            if (on)
                            {
                                Assert.IsTrue(there, "the crabs " + x);
                                Assert.Less(Vec2.Distance(at, h.Pos(x)), 0.02f, "the crabs at " + x);
                            }
                            break;
                        }
                    }
                }
            }
        }
    }
}
