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
    /// PIRATE COVE in the real physics (port-only, 2026-12-21): the way is clear up the street, round the fort, over the causeway and the
    /// warship's deck; the cave and the galleon are shut; the land has no steps; the CPUs finish a race with few hits and no falls; a hazard
    /// spins a kart on the server and what's drawn is where it hits; every screen's hazard clock is the server's. (Core's own rules: port/tests/Kart.)
    /// </summary>
    public class CoveTests
    {
        static long L(GdDict<string, object?> m, string k) => m.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;

        static SessionPeer Host(string lab)
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = "harbour";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("kart");
            return srv;
        }

        static void Done()
        {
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
                using var srv = Host("kart_track_harbour");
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

        /// <summary>The floor under a kart is Core's ground all round the lap, over the runoff and along the warship's deck; nowhere there does it
        /// step.</summary>
        [UnityTest]
        public IEnumerator TheLandHasNoSteps()
        {
            try
            {
                using var srv = Host("kart_track_harbour");
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = (HarbourTrack)m.T!;
                var ps = srv.Session.PhysicsScene;
                Physics.SyncTransforms();
                var bad = new List<string>();
                double steepest = 0.0;
                float Floor(Vec2 q)
                {
                    foreach (var hit in RayAll(ps, m.transform.TransformPoint(new Vec3(q.X, (float)t.GroundH(q) + 1.2f, q.Y).ToUnity())))
                        return hit;
                    bad.Add("no floor at " + q);
                    return 0f;
                }
                void Lane(Func<double, Vec2> at, double len, double wide)
                {
                    for (double lat = -wide; lat <= wide + 0.01; lat += wide / 4.0)
                    {
                        float? last = null;
                        for (double s = 0.0; s < len; s += 0.3)
                        {
                            Vec2 p = at(s), d = at(Math.Min(len, s + 0.6)) - at(Math.Max(0.0, s - 0.6));
                            if (d.Length() < 0.01f)
                                continue;
                            d = Vec2.Normalize(d);
                            var q = p + new Vec2(-d.Y, d.X) * (float)lat;
                            float y = Floor(q);
                            Assert.Less(Math.Abs(y - (float)t.GroundH(q)), 0.35f, "Core's ground at " + q);
                            if (last is float l)
                            {
                                steepest = Math.Max(steepest, Math.Abs(y - l));
                                if (Math.Abs(y - l) > 0.24f)   // (over 0.3 m or, across a bend, up to twice that)
                                    bad.Add(GdFormat.F("a step of %.2f m at ", (double)Math.Abs(y - l)) + q);
                            }
                            last = y;
                        }
                    }
                }
                Lane(s => t.AtLap(s), t.LapLen - 0.01, 6.8);
                var sc = t.Shortcuts[0];
                var cum = new List<double> { 0.0 };
                for (int i = 1; i < sc.Pts.Count; i++)
                    cum.Add(cum[i - 1] + Vec2.Distance(sc.Pts[i - 1], sc.Pts[i]));
                Lane(s =>
                {
                    int i = 0;
                    while (i < sc.Pts.Count - 2 && cum[i + 1] < s)
                        i++;
                    return Vec2.Lerp(sc.Pts[i], sc.Pts[i + 1], (float)((s - cum[i]) / (cum[i + 1] - cum[i])));
                }, cum[cum.Count - 1], 2.5);
                Debug.Log(GdFormat.F("PCLAB cove land: most %.3f m between two spots 0.3 m apart", steepest));
                Assert.IsEmpty(bad, bad.Count + " wrong:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>The land under p (the heightmap's own mesh), as Godot heights.</summary>
        static IEnumerable<float> RayAll(PhysicsScene ps, Vector3 from)
        {
            int n = ps.Raycast(from, Vector3.down, Hits, 6f, 1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Hits[i].collider is MeshCollider && Hits[i].collider.name != "col_cyl")
                    yield return Hits[i].point.y;
        }

        /// <summary>The cave and the galleon have walls where Core has them (within a metre behind) and a ceiling at their height or over it.</summary>
        [UnityTest]
        public IEnumerator TheShellsAreShut()
        {
            try
            {
                using var srv = Host("kart_track_harbour");
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = (HarbourTrack)m.T!;
                var ps = srv.Session.PhysicsScene;
                Physics.SyncTransforms();
                Vector3 W(Vec2 p, double y) => m.transform.TransformPoint(new Vec3(p.X, (float)y, p.Y).ToUnity());
                var bad = new List<string>();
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
                Assert.IsEmpty(bad, bad.Count + " wrong:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        /// <summary>Eight CPUs, three laps, no items to blame: everyone home; under a hit in two laps, no falls.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator CpusRaceTheCove()
        {
            try
            {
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
                Debug.Log(GdFormat.F("PCLAB cove: %d laps, avg %.1f s, %d hits (%.2f a lap), %d fell, %d off-track, %d unstuck, lowest %.1f m: ", laps, avg, hits, (double)hits / Math.Max(1, laps),
                    L(lm, "fell"), L(lm, "offtrack"), L(lm, "unstuck"), deepest) + GdJson.Stringify(lm));
                Assert.IsTrue(m.LabDone, "the race ended");
                Assert.AreEqual(L(lm, "racers"), L(lm, "finished"), "everyone home: " + GdJson.Stringify(lm));
                Assert.Greater(laps, 20L);
                Assert.Greater(hits, 0L, "the hazards hit on the server");
                Assert.LessOrEqual(hits, laps / 2, "under a hit in two laps: " + GdJson.Stringify(lm));
                Assert.AreEqual(0L, L(lm, "fell"), "falls: " + GdJson.Stringify(lm));
                Assert.LessOrEqual(L(lm, "unstuck"), 2L, "stuck");
            }
            finally { Done(); }
        }

        /// <summary>A kart held still where the kraken's first arm comes down: spun as it lands, not in its warning, not again right after.</summary>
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
                var h = m.T!.Hazards.Find(x => x.Id == "tentacle")!;
                var r = m.Racers[0];
                r.R.LastCp = 6;   // (as if it had driven there: on the course, so it isn't rescued)
                r.R.NextCp = 7;
                double first = -1.0;
                while (m.Race.RaceT < h.Phase + h.Warn + 1.0)
                {
                    r.Kart.Position = new Vec3(h.A.X, (float)m.T.GroundH(h.A) + 0.42f, h.A.Y);
                    r.Kart.Velocity = Vec3.Zero;
                    srv.Session.Tick();
                    if (first < 0.0 && r.R.SpinT > 0.0)
                        first = m.Race.RaceT;
                }
                Assert.AreEqual(h.Phase + h.Warn, first, 0.05, "hit as the arm lands");
                Assert.AreEqual(1L, L(m.LabM, "haz_tentacle"));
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
            KartRaceMode.TrackArg = "harbour";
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
                Debug.Log(GdFormat.F("PCLAB cove clock: %d frames, worst %.3f s off, %.3f s back, %d messages", (long)n, worst, back, (long)c.Got["clock"]));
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

        /// <summary>What's drawn is what hits: every one of them is all there exactly while its hazard is active, on its shape, and nothing
        /// jumps.</summary>
        [Test]
        public void TheLooksAreTheHazards()
        {
            var t = (HarbourTrack)KartTracks.Make("harbour")!;
            const double Dt = 1.0 / 60.0;
            Assert.AreEqual(4, t.Hazards.FindAll(h => h.Id == "tentacle").Count);
            int shots = 0;
            for (double x = 0.0; x < 80.0; x += Dt)
            {
                foreach (var h in t.Hazards)
                {
                    bool on = h.At(x).S == KartHazardState.Active;
                    if (on)
                        Assert.AreEqual(1.0, ManorMotion.Out(h, x, 0.4, 0.5), 1e-9, h.Id + " at " + x);
                    switch (h.Id)
                    {
                        case "tentacle":
                        {
                            var (up, sunk) = CoveMotion.Arm(h, x);
                            var (up1, sunk1) = CoveMotion.Arm(h, x + Dt);
                            if (on)
                            {
                                Assert.AreEqual(0.0, up, 1e-9, "flat on the road " + x);
                                Assert.AreEqual(0.0, sunk, 1e-9, "out of the water " + x);
                            }
                            if (h.At(x).S == KartHazardState.Warn && h.At(x).U > 0.6 && h.At(x).U < 0.8)
                                Assert.Greater(up * (1.0 - sunk), 0.9, "stands over its spot before it falls " + x);
                            if (sunk < 0.98 && sunk1 < 0.98)
                                Assert.Less(Math.Abs(up1 - up) + Math.Abs(sunk1 - sunk), 0.17, "no jumps " + x);
                            break;
                        }
                        case "cargo_net": case "gibbet":
                            if (on)
                                Assert.AreEqual(0.0, CoveMotion.Hauled(h, x), 1e-9, h.Id + " down " + x);
                            Assert.Less(Math.Abs(CoveMotion.Hauled(h, x + Dt) - CoveMotion.Hauled(h, x)), 0.06, h.Id + " no jumps " + x);
                            break;
                        case "powder_keg":
                        {
                            bool keg = CoveMotion.Keg(h, x, out double way, out _);
                            if (on)
                                Assert.IsFalse(keg, "it's gone up " + x);
                            if (h.At(x).S == KartHazardState.Warn && h.At(x).U > 0.6)
                                Assert.AreEqual(1.0, way, 1e-9, "on its spot before it goes up " + x);
                            break;
                        }
                        case "lamp_oil":
                            if (on)
                                Assert.AreEqual(0.0, CoveMotion.Lamp(h, x), 1e-9, "broken on the deck " + x);
                            break;
                        case "cannon_shot":
                        {
                            bool up = CoveMotion.Shot(h, x, 0.2, out var at, out double y, out _);
                            Assert.AreEqual(h.At(x).S == KartHazardState.Warn, up, "in the air through its warning " + x);
                            bool then = CoveMotion.Shot(h, x + Dt, 0.2, out var next, out double y1, out _);
                            if (up && !then)
                            {   // (the last of it in the air: on its spot)
                                shots++;
                                Assert.AreEqual(KartHazardState.Active, h.At(x + Dt).S);
                                Assert.Less(Vec2.Distance(at, h.Pos(x + Dt)), 2.2f, "it lands where it burns " + x);
                                Assert.Less(y, 1.4, "and on the ground " + x);
                            }
                            else if (up && then)
                                Assert.Less(Vec2.Distance(at, next) + Math.Abs(y1 - y), 5.0, "no jumps " + x);
                            break;
                        }
                    }
                }
            }
            Assert.GreaterOrEqual(shots, 14, "two broadsides of seven");
        }

        /// <summary>The ships only blaze away between the drums and the end; the shot that falls came out of a gun that's there.</summary>
        [Test]
        public void TheBroadsideIsOnTheClock()
        {
            var t = (HarbourTrack)KartTracks.Make("harbour")!;
            var e = t.Erupt!;
            foreach (bool enemy in new[] { false, true })
            {
                int during = 0, before = 0;
                for (double x = 0.0; x < 70.0; x += 0.1)
                    for (int k = 0; k < CoveMotion.Guns; k++)
                        if (CoveMotion.Fired(e, enemy, k, x) < 0.1)
                        {
                            var s = e.At(x).S;
                            if (s == KartHazardState.Active) during++;
                            else if (s == KartHazardState.Warn) before++;
                        }
                Assert.GreaterOrEqual(during, 28, "every gun, again and again");
                Assert.AreEqual(0, before, "not while the drums beat");
            }
            for (int k = 0; k < CoveMotion.Guns; k++)
            {
                Assert.Less(KartTrack.Seg(CoveMotion.Muzzle(false, k, false, out _), HarbourTrack.ShipA, HarbourTrack.ShipB).D, 8.5);
                Assert.Less(KartTrack.Seg(CoveMotion.Muzzle(true, k, false, out _), HarbourTrack.EnemyA, HarbourTrack.EnemyB).D, 11.0);
            }
            Assert.AreEqual(0.0, CoveMotion.Recoil(5.0), 1e-9);
            Assert.AreEqual(1.0, CoveMotion.Recoil(0.3), 1e-9);
        }
    }
}
