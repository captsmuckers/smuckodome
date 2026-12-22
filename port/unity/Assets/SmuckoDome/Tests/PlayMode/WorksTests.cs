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
    /// BOOM &amp; SONS in the real physics (port-only, 2026-12-21): the way is clear between the machines, the hall, the furnace's tunnel and the
    /// cooling tower are shut, the land has no steps, the CPUs finish a race with few hits and no falls, a hazard spins a kart on the server and what's
    /// drawn is where it hits; the belts speed a kart up and slow it down without a snap under lag; every screen's clock is the
    /// server's. (Core's own rules: port/tests/Kart.)
    /// </summary>
    public class WorksTests
    {
        static long L(GdDict<string, object?> m, string k) => m.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;

        static SessionPeer Host(string lab)
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = "factory";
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
                using var srv = Host("kart_track_factory");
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

        /// <summary>The floor under a kart is Core's ground all round the lap and both ways off it, with no steps in it; the hall has walls you
        /// can't pass and a roof, the furnace's tunnel a ceiling, the cooling tower a wall all round but for its two doorways; out of doors
        /// there's a barrier each side all the way, but where the tipper drives through.</summary>
        [UnityTest]
        public IEnumerator TheWorksAreShut()
        {
            try
            {
                using var srv = Host("kart_track_factory");
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = (FactoryTrack)m.T!;
                var ps = srv.Session.PhysicsScene;
                Physics.SyncTransforms();
                Vector3 W(Vec2 p, double y) => m.transform.TransformPoint(new Vec3(p.X, (float)y, p.Y).ToUnity());
                bool Hit(Vec2 a, Vec2 b, double y) => ps.Raycast(W(a, y), (W(b, y) - W(a, y)).normalized, Vec2.Distance(a, b), 1, QueryTriggerInteraction.Ignore);
                var bad = new List<string>();
                double worst = 0.0, step = 0.0, open = 0.0, gap = 0.0;
                var last = new double[7];
                int lastI = -1;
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
                            continue;   // (a drum at the curb)
                        double y = hit.point.y - W(q, 0.0).y, off = Math.Abs(y - want);
                        worst = Math.Max(worst, off);
                        if (off > 0.2)   // (Core rounds a cell off; the land is two triangles)
                            bad.Add(GdFormat.F("floor %.2f m off at ", off) + q + " s " + s);
                        if (seg == lastI)
                        {
                            step = Math.Max(step, Math.Abs(y - last[k]));
                            if (Math.Abs(y - last[k]) > (Math.Abs(lats[k]) < 5.0 ? 0.2 : 0.5))   // (inside a bend on the hill the runoff turns quicker than the road)
                                bad.Add(GdFormat.F("a step of %.2f m at ", Math.Abs(y - last[k])) + q);
                        }
                        last[k] = y;
                    }
                    lastI = seg;
                    bool hall = t.Rooms[0].Floor.HasPoint(p);
                    if (hall)
                        continue;
                    double g = t.GroundH(p) + 0.8;
                    // (at a bend, across the corner itself)
                    float far = 10.6f;
                    Vec2 from = p, o = r;
                    for (int k = 0; k < t.Wp.Count; k++)
                        if (Vec2.Distance(p, t.Wp[k]) < 6f)
                        {
                            Vec2 d0 = Vec2.Normalize(t.Wp[k] - t.Wp[(k - 1 + t.Wp.Count) % t.Wp.Count]), d1 = Vec2.Normalize(t.Wp[(k + 1) % t.Wp.Count] - t.Wp[k]), mid = Vec2.Normalize(d0 + d1);
                            (from, o, far) = (t.Wp[k], new Vec2(-mid.Y, mid.X), 10.6f / Math.Max(0.5f, Vec2.Dot(mid, d0)));
                        }
                    if (!Hit(from, from - o * far, g) && s > t.Cum[FactoryTrack.HallOut] + 9.0)   // (a doorway's jambs are up to 1 m further on)
                        bad.Add("nothing on the left at " + p);
                    if (!Hit(from, from + o * (far + 1.9f), g))   // (the tower's own wall is the barrier inside it)
                    {
                        gap += 0.5;
                        open += 0.5;
                    }
                    else
                    {
                        if (gap > 14.0)
                            bad.Add("a gap of " + gap + " m on the right before " + p);
                        gap = 0.0;
                    }
                }
                Assert.Less(open, 36.0, "open on the right for " + open + " m");
                var room = t.Rooms[0];
                for (float x = room.Floor.Position.X + 2f; x < room.Floor.End.X - 1f; x += 6f)
                    for (float z = room.Floor.Position.Y + 2f; z < room.Floor.End.Y - 1f; z += 6f)
                        if (!ps.Raycast(W(new Vec2(x, z), t.GroundH(new Vec2(x, z)) + 1.0), Vector3.up, (float)room.High + 2f, 1, QueryTriggerInteraction.Ignore) && !Inside(ps, W(new Vec2(x, z), t.GroundH(new Vec2(x, z)) + 1.0)))
                            bad.Add("the hall is open on top at " + x + ", " + z);
                foreach (var (a, b, _) in t.Walls())
                    for (float k = 0.02f; k < 1f; k += 0.03f)
                    {
                        var p = Vec2.Lerp(a, b, k);
                        var n = Vec2.Normalize(new Vec2(-(b - a).Y, (b - a).X)) * 1.5f;
                        foreach (double y in new[] { 0.7, 6.0, room.High - 1.0 })
                            if (!Hit(p + n, p - n, y) && !Hit(p - n, p + n, y))
                                bad.Add("the hall's wall is open at " + p + " y " + y);
                    }
                // through the furnace: a ceiling, and nothing but the way in and out
                for (float x = 37f; x < 47f; x += 1f)
                    foreach (float z in new[] { -12.5f, -10f, -7.5f })
                    {
                        var p = new Vec2(x, z);
                        if (!ps.Raycast(W(p, 1.0), Vector3.up, 8f, 1, QueryTriggerInteraction.Ignore))
                            bad.Add("the furnace is open on top at " + p);
                    }
                // the tower: a wall wherever the road doesn't go, high over its doorways too
                int ways = 0;
                bool was = true;
                for (int k = 0; k <= 360; k++)
                {
                    double a = k * Math.PI / 180.0;
                    var o = new Vec2((float)Math.Cos(a), (float)Math.Sin(a));
                    Vec2 p = FactoryTrack.Tower + o * 33.8f, q = FactoryTrack.Tower + o * 37.5f;
                    bool way = t.RoadDist(FactoryTrack.Tower + o * 35.6f).D < 9.0;
                    if (way && !was) ways++;
                    was = way;
                    double road = t.Land.RoadY(FactoryTrack.Tower + o * 35f);
                    foreach (double y in way ? new[] { road + 12.5, 28.0 } : new[] { 1.0, 6.0, 15.0, 28.0 })
                        if (!Hit(p, q, y))
                            bad.Add("the tower's wall is open at " + k + " degrees, y " + y);
                }
                Assert.AreEqual(2, ways, "two doorways");
                Debug.Log(GdFormat.F("PCLAB works floor: worst %.3f m off, highest step in half a metre %.3f m; open on the right %.1f m", worst, step, open));
                Assert.IsEmpty(bad, bad.Count + " wrong:\n" + string.Join("\n", bad.GetRange(0, Math.Min(12, bad.Count))));
            }
            finally { Done(); }
        }

        static readonly Collider[] _in = new Collider[8];
        /// <summary>Is the point inside something solid (a machine that reaches the roof)?</summary>
        static bool Inside(PhysicsScene ps, Vector3 p) => ps.OverlapSphere(p, 0.05f, _in, 1, QueryTriggerInteraction.Ignore) > 0;

        /// <summary>Eight CPUs, three laps, no items to blame: everyone home; under a hit in two laps, not one fall.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator CpusRaceTheWorks()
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
                Debug.Log(GdFormat.F("PCLAB works: %d laps, avg %.1f s, %d hits (%.2f a lap), %d fell, %d off-track, %d unstuck, lowest %.1f m: ", laps, avg, hits, (double)hits / Math.Max(1, laps),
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

        /// <summary>A kart held still under the first ladle: spun when it pours, not in its warning, not again right after.</summary>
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
                var h = m.T!.Hazards.Find(x => x.Id == "ladle")!;
                var r = m.Racers[0];
                r.R.LastCp = 1;   // (as if it had driven there: on the course, so it isn't rescued)
                r.R.NextCp = 2;
                double first = -1.0;
                while (m.Race.RaceT < h.Phase + h.Warn + 1.0)
                {
                    r.Kart.Position = new Vec3(h.A.X, (float)m.T.GroundH(h.A) + 0.42f, h.A.Y);
                    r.Kart.Velocity = Vec3.Zero;
                    srv.Session.Tick();
                    if (first < 0.0 && r.R.SpinT > 0.0)
                        first = m.Race.RaceT;
                }
                Assert.AreEqual(h.Phase + h.Warn, first, 0.05, "hit as the steel lands");
                Assert.AreEqual(1L, L(m.LabM, "haz_ladle"));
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
            KartRaceMode.TrackArg = "factory";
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
                Debug.Log(GdFormat.F("PCLAB works clock: %d frames, worst %.3f s off, %.3f s back, %d messages", (long)n, worst, back, (long)c.Got["clock"]));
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

        /// <summary>Down the belts with a real client through 120 ms of lag, each belt in turn as it turns round under the kart: the driver's own screen and
        /// the server agree (no snap, the error small), and a belt that runs your way is faster than one that doesn't.</summary>
        [UnityTest]
        public IEnumerator TheBeltsUnderLag()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "factory";
            KartRaceMode.CupState = null;
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(9), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,0", new GodotRng(342))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(9));
                srv.PumpEachTick(proxy);
                var cl = DeadlineLabTests.Join(LabPort.At(9), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                bool gas = false;
                float line = 0f;
                cl.Session.LocalBot = (me, _) =>
                {
                    var f = InputFrame.Of(Vec2.Zero, Buttons.None);
                    var raw = new Vec2(0f, gas ? -1f : 0f);
                    if (gas && c.Own != null)
                    {   // (south, down the middle of its belt)
                        var fw = -Vec3.Transform(GdVec.Back, c.Own.Rotation);
                        raw.X = Math.Clamp((c.Own.Position.X - line) * 0.4f + fw.X * 2.4f, -1f, 1f);
                    }
                    f.Raw = raw;
                    f.Human = true;
                    return f;
                };
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null, 30, "racing in my own predicted kart");
                var r = m.Racers.Find(x => !x.R.Cpu)!;
                var speeds = new List<(int Runs, double V, double Err)>();
                foreach (var (lat, at) in new[] { (2.7f, 3.5), (-2.7f, 3.5), (2.7f, 6.4), (-2.7f, 14.4) })   // (steady with it, steady against it, and through a turn-round of each)
                {
                    gas = false;
                    line = 28f + lat;
                    double from = Math.Ceiling((m.Race!.RaceT + 1.6 - at) / 16.0) * 16.0 + at;   // (a whole period on: the same moment of the belts' round)
                    yield return NetHandshakeTests.Until(() =>
                    {
                        r.R.LastCp = 1;   // (as if it had just driven there: nobody rescues it)
                        r.R.NextCp = 2;
                        r.R.OffT = 0.0;
                        r.StuckT = 0.0;
                        r.R.HazT = 9.0;   // (not the presses' day)
                        r.Kart.Position = new Vec3(line, 0.42f, -40f);
                        r.Kart.Rotation = System.Numerics.Quaternion.CreateFromAxisAngle(GdVec.Up, (float)Math.PI);
                        r.Kart.Velocity = Vec3.Zero;
                        return m.Race.RaceT >= from;
                    }, 40, "its moment");
                    gas = true;
                    yield return NetHandshakeTests.Until(() => m.Race.RaceT >= from + 1.0, 15, "off");   // (the put-back itself is a jump: count from here)
                    int snaps = c.Pred.Snaps;
                    double err = 0.0, v = 0.0;
                    c.Pred.Max = 0.0;
                    yield return NetHandshakeTests.Until(() =>
                    {
                        r.R.HazT = 9.0;
                        r.StuckT = 0.0;
                        v = Math.Max(v, r.Kart.Velocity.LengthGd());
                        return m.Race.RaceT >= from + 3.1;
                    }, 15, "down the belt");
                    err = c.Pred.Max;
                    Assert.Less(Math.Abs(r.Kart.Position.X - line), 1.8, "still on its belt, lat " + lat + " from " + at + ": " + r.Kart.Position + " " + r.Kart.Velocity + ", its own " + c.Own!.Position);
                    Assert.AreEqual(snaps, c.Pred.Snaps, "no snaps at lat " + lat + " from " + at);
                    speeds.Add((m.T!.Belts[lat > 0 ? 0 : 1].Runs(from + 1.0), v, err));
                }
                Debug.Log("PCLAB works belts: " + string.Join("; ", speeds.ConvertAll(x => GdFormat.F("runs %d, %.1f m/s, worst error %.2f m", (long)x.Runs, x.V, x.Err))));
                Assert.AreEqual(1, speeds[0].Runs);
                Assert.AreEqual(-1, speeds[1].Runs);
                Assert.Greater(speeds[0].V, speeds[1].V * 1.3, "with it, against it");
                foreach (var x in speeds)
                    Assert.Less(x.Err, 0.8, "the driver's screen is where the server has the kart");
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
            var t = (FactoryTrack)KartTracks.Make("factory")!;
            const double Dt = 1.0 / 60.0;
            var gun = new Vec2(-66, 86);
            for (double x = 0.0; x < 80.0; x += Dt)
            {
                foreach (var b in t.Belts)
                {   // the plates move the way Core says, at a kart's-eye speed, and stand still when it does
                    double v = (WorksMotion.Belt(b, x + Dt) - WorksMotion.Belt(b, x)) / Dt;
                    if (b.Runs(x) == 0 && b.Runs(x + Dt) == 0)
                        Assert.AreEqual(0.0, v, 1e-6, b.Id + " still " + x);
                    else if (b.Runs(x) != 0)
                        Assert.GreaterOrEqual(v * b.Runs(x), -1e-6, b.Id + " its way " + x);
                    Assert.Less(Math.Abs(v), WorksMotion.BeltV + 0.01, b.Id + " no jumps " + x);
                }
                foreach (var h in t.Hazards)
                {
                    bool on = h.At(x).S == KartHazardState.Active;
                    if (on)
                        Assert.AreEqual(1.0, ManorMotion.Out(h, x, 0.4, 0.5), 1e-9, h.Id + " at " + x);
                    switch (h.Id)
                    {
                        case "press":
                            if (on)
                                Assert.AreEqual(0.0, WorksMotion.Ram(h, x), 1e-9, "down " + x);
                            else if (KaboomMotion.ToHit(h, x) > WorksMotion.RamFall + 0.01 && KaboomMotion.Since(h, x) > WorksMotion.RamRise)
                                Assert.Greater(WorksMotion.Ram(h, x), 0.9, "up " + x);
                            break;
                        case "robot_arm":
                            if (on)
                                Assert.AreEqual(0.0, WorksMotion.Folded(h, x), 1e-9, "down " + x);
                            else if (h.At(x).S == KartHazardState.Idle && KaboomMotion.Since(h, x) > 0.85)
                                Assert.AreEqual(1.0, WorksMotion.Folded(h, x), 1e-9, "out of the way " + x);
                            break;
                        case "ladle":
                            if (on)
                                Assert.AreEqual((1.0, 0.0), KaboomMotion.Curtain(h, x), "pouring " + x);
                            break;
                        case "test_shell":
                        {
                            bool up = WorksMotion.Shell(h, x, gun, 5.5, out var at, out double y, out double u);
                            Assert.IsFalse(on && up, "it's down when it hits " + x);
                            if (up && u > 0.985)
                            {
                                Assert.Less(Vec2.Distance(at, h.Pos(x)), 2.2f, "on its spot " + x);
                                Assert.Less(y, 2.2, "nearly down " + x);
                            }
                            break;
                        }
                        case "rocket":
                        {
                            bool there = WorksMotion.Rocket(h, x, out double along, out double off, out double up);
                            if (on)
                            {
                                Assert.IsTrue(there, "there " + x);
                                Assert.AreEqual(0.0, off, 1e-9, "on the road " + x);
                                Assert.AreEqual(0.0, up, 1e-9, "on the road " + x);
                                Assert.Less(Vec2.Distance(h.A + Vec2.Normalize(h.B - h.A) * (float)along, h.Pos(x)), 0.02f, "a rocket at " + x);
                            }
                            break;
                        }
                        case "tipper":
                        {
                            bool there = WorksMotion.Tipper(h, x, out double along);
                            if (on)
                            {
                                Assert.IsTrue(there, "there " + x);
                                Assert.Less(Vec2.Distance(h.A + Vec2.Normalize(h.B - h.A) * (float)along, h.Pos(x)), 0.02f, "the tipper at " + x);
                            }
                            break;
                        }
                    }
                }
double into = KaboomMotion.Into(t.Erupt!, x), all = t.Erupt!.Warn + t.Erupt.On;
                if (into > 0.36 && into < all)
                    Assert.AreEqual(1.0, WorksMotion.Alarm(t.Erupt, x), 1e-9, "the alarm " + x);
                else if (into < 0.0 || into > all + 2.01)
                    Assert.AreEqual(0.0, WorksMotion.Alarm(t.Erupt, x), 1e-9, "quiet " + x);
            }
        }
    }
}
