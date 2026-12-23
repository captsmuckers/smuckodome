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
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The new handling over the wire (2026-12-21): a real client through 120 ms of lag drives the park's hills by its own prediction, drifting
    /// every bend, over the pads, a trick whenever it's in the air. It never snaps, stays with the server and hardly ever has to be told
    /// that it was drifting or boosting. And the playtest's F6-F8: the server picks a set, everyone has it.
    /// </summary>
    public class KartFeelNetTests
    {
        /// <summary>A driver on the client's side: along the road, drifting the bends, a hop in the air.</summary>
        internal static InputFrame Drive(KartRaceMode c, ref bool drifting, ref int held)
        {
            var f = InputFrame.Of(Vec2.Zero, Buttons.None);
            f.Human = true;
            if (c.Own == null || c.T == null || c.Me == null || c.Me.State != "race")
                return f;
            var t = c.T;
            var p = new Vec2(c.Own.Position.X, c.Own.Position.Z);
            int i = t.RoadDist(p).I;
            double s = GdMath.Lerp(t.Cum[i], t.Cum[i + 1], KartTrack.Seg(p, t.Wp[i], t.Wp[(i + 1) % t.Wp.Count]).T);
            Vec2 On(double d) => t.AtLap(GdMath.FPosMod(s + d, t.LapLen));
            var v = new Vec2(c.Own.Velocity.X, c.Own.Velocity.Z);
            var to = (On(5.0 + v.LengthGd() * 0.42) - p).Normalized();
            var nose3 = -Vec3.Transform(GdVec.Back, c.Own.Rotation);
            var nose = new Vec2(nose3.X, nose3.Z).Normalized();
            var way = v.LengthGd() > 3f ? v.Normalized() : nose;
            double soon = KartRace.RouteTurn(t.Wp, i, p, 0.0, 11.0), ahead = KartRace.RouteTurn(t.Wp, i, p, 0.0, 22.0);
            var b = c.Pc!.B;
            double steer = GdMath.Clamp(nose.AngleTo(to) * 3.0, -1.0, 1.0);
            bool btn = false;
            if (b.Drift)
            {
                double into = way.AngleTo(to) * b.Dir;
                steer = b.Dir * Math.Max(-0.7, KartHandling.DriftStickFor(b.Tune, into * 4.0 + soon * b.Dir * 0.5));
                btn = soon * b.Dir > 0.15 || into > 0.12;
            }
            else if (!drifting && b.Gnd && Math.Abs(ahead) > 0.6 && Math.Abs(soon) > 0.25)
            {
                btn = true;
                steer = Math.Sign(ahead);
            }
            else if (!b.Gnd && !b.Hop && b.AirT > 0.1 && b.Trick == 0)
                btn = true;
            held = btn ? held + 1 : 0;
            drifting = btn;
            f.Raw = new Vec2((float)steer, 0f);
            f.Held = Buttons.Grab | (btn ? Buttons.Sprint : Buttons.None);   // (gas on the trigger: the stick only steers)
            return f;
        }

        /// <summary>A joined player's results page goes when the yard comes: their own state stayed on "results", and the page with it, over the yard (2026-12-22).</summary>
        [UnityTest]
        public IEnumerator ResultsGoWhenTheYardComes()
        {
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: false, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.ModeId == "kart", 10, "the mode loaded");
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Guest", kids);
                yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "kart", 30, "the guest is in it");
                long t1 = cl.Ticks;
                yield return NetHandshakeTests.Until(() => cl.Ticks - t1 >= 60, 10, "a second");
                srv.Session.EndRequest(1);
                yield return NetHandshakeTests.Until(() => cl.Session.State == "results", 10, "the guest sees the results");
                yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "lobby", 40, "the yard");
                long t2 = cl.Ticks;
                yield return NetHandshakeTests.Until(() => cl.Ticks - t2 >= 60, 10, "a second");
                Assert.AreNotEqual("results", cl.Session.State, "the page goes with the game it was about");
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }

        /// <summary>track; seconds of it. BOOM &amp; SONS: over its moving belts, with them and against them.</summary>
        [UnityTest]
        public IEnumerator DriftsPadsAndTricksArePredicted([Values("park", "factory", "park helped")] string track)
        {
            // (helped: somebody who veers off now and then, the steering help switched on and off as they go)
            bool helped = track.EndsWith(" helped");
            bool helpOn = helped;
            track = track.Replace(" helped", "");
            double secs = track == "park" ? 32.0 : 75.0;
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,0", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                bool drifting = false;
                int held = 0, drifts = 0, tricks = 0;
                bool wasD = false;
                int wasT = 0;
                int step = 0, helpT = 0, handT = 0;
                cl.Session.LocalBot = (me, t) =>
                {
                    var f = Drive(c, ref drifting, ref held);
                    if (!helped)
                        return f;
                    step++;
                    if (step % 900 < 650 && step % 180 < 30)
                        f.Raw = new Vec2(step % 360 < 180 ? 1f : -1f, 0f);
                    if (helpOn && step % 900 < 700)
                    {
                        f.Held |= Buttons.SteerHelp;
                        helpT++;
                        handT += c.Pc != null && c.Pc.Hand > 0.5 ? 1 : 0;
                    }
                    return f;
                };
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null, 30, "racing in my own predicted kart");
                m.Race!.T.Hazards.Clear();   // (the driver doesn't look out for bears)
                c.T!.Hazards.Clear();   // (on both sides: a joined driver's machine works its near misses out by itself)
                long t0 = cl.Ticks, snapsWas = 0;
                var told = new List<string>();
                var upset = new Queue<int>();
                double over = 0.0;
                int boostFixes = 0, driftFixes = 0, wasBoosts = 0, wasDrifts = 0;
                double worstV = 0.0;
                int with = 0, against = 0, apart = 0, same = 0, wasDone = -1;
                var mine = new Dictionary<int, double>();
                var sv = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                yield return NetHandshakeTests.Until(() =>
                {
                    var b = c.Pc!.B;
                    if (b.Drift && !wasD) drifts++;
                    if (b.Trick != 0 && wasT == 0) tricks++;
                    (wasD, wasT) = (b.Drift, b.Trick);
                    // (an input that comes late has been guessed by the server and counts as itself: that costs nothing worth mentioning, however many. Only
                    // where the count had to jump (KinSkip: the driver's own machine stood still, or sent too much for a second) is the kart really so many ticks' travel
                    // elsewhere, so an error counts for what's more than those of the last second. Until 2026-12-22 every late one cost a tick's travel and
                    // so did every one left out for it: 0.8 to 1.9 m on a busy machine.)
                    upset.Enqueue(sv.KinSkip);
                    int lately = upset.Count > 60 ? sv.KinSkip - upset.Dequeue() : sv.KinSkip;
                    over = Math.Max(over, c.Pred.Last - lately * worstV / 60.0);
                    boostFixes += lately == 0 ? c.Boosts.Wrong - wasBoosts : 0;
                    driftFixes += lately == 0 ? c.DriftFixes - wasDrifts : 0;
                    (wasBoosts, wasDrifts) = (c.Boosts.Wrong, c.DriftFixes);
                    long snaps = Convert.ToInt64(c.LabPredStats()["snaps"]);
                    if (snaps != snapsWas && told.Count < 12)
                        told.Add(((cl.Ticks - t0) / 60.0).ToString("0.0") + " s " + c.Own!.Position + " server " + m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!.Kart.Position + " " + m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!.R.Rescues);
                    snapsWas = snaps;
                    with += c.Pc.BeltK > 1.0 ? 1 : 0;
                    against += c.Pc.BeltK < 1.0 ? 1 : 0;
                    // (the same input on both sides: the client plays it a lag before the server does)
                    mine[c.PredSeq] = c.Pc.BeltK;
                    if (sv.KinDone != wasDone && mine.TryGetValue(sv.KinDone, out double k))
                    {
                        same++;
                        apart += k != sv.D.BeltK ? 1 : 0;
                    }
                    wasDone = sv.KinDone;
                    worstV = Math.Max(worstV, c.Own!.Velocity.LengthGd());
                    return cl.Ticks - t0 >= 60 * secs;
                }, 300, "a lap of it, or two");
                var st = c.LabPredStats();
                var sr = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                Debug.Log("PCLAB kart_feel_net: " + GdJson.Stringify(st) + GdFormat.F(" drifts %d tricks %d, corrected: boosts %d drifts %d; top speed %.1f, server: ", (long)drifts, (long)tricks, (long)c.BoostFixes, (long)c.DriftFixes, worstV)
                    + GdJson.Stringify(m.LabM) + " late " + sr.KinLate + " skipped " + sr.KinSkip + " (unexplained: " + over.ToString("0.00") + " m, boosts " + boostFixes + ", drifts " + driftFixes + ", a boost's last moment " + (c.BoostFixes - c.Boosts.Wrong) + ") rescues " + sr.R.Rescues + GdFormat.F("; on belts with it %d ticks, against it %d, the two sides apart for %d", (long)with, (long)against, (long)apart));
                if (told.Count > 0)
                    Debug.Log("PCLAB kart_feel_net snaps: " + string.Join("; ", told));
                if (track == "factory")
                {
                    Assert.Greater(with, 30, "a belt that carried it");
                    Assert.Greater(against, 30, "a belt that held it back");
                    Assert.Greater(same, 2000);
                    Assert.Less(apart, (with + against) / 50, "both sides have it on the same belt, running the same way, for the same input");
                }
                if (helpOn)
                {
                    Debug.Log("PCLAB kart_help_net: on for " + helpT + " ticks, a hand on the wheel for " + handT);
                    Assert.Greater(handT, 60, "it had something to do");
                }
                Assert.Greater(drifts, helped ? 3 : 8);
                Assert.AreEqual(0L, Convert.ToInt64(st["snaps"]), "snaps: " + GdJson.Stringify(st));
                Assert.Less(Convert.ToDouble(st["pred_err"]), 0.12, GdJson.Stringify(st));
                Assert.Less(over, 0.8, "an error nothing explains; " + GdJson.Stringify(st) + " late " + sr.KinLate + " skipped " + sr.KinSkip);
                Assert.LessOrEqual(driftFixes, 2, "told that it was (not) drifting, " + c.DriftFixes + " in all");
                Assert.LessOrEqual(boostFixes, 2, "told that it was (not) boosting, " + c.BoostFixes + " in all");
                Assert.AreEqual(0, sr.R.Rescues);
                // the playtest's keys
                foreach (var set in new[] { KartTune.Wild, KartTune.Quick, KartTune.Fast })
                {
                    m.PickTune(set);
                    yield return NetHandshakeTests.Until(() => c.Tune == set, 5, "the client has it: " + set.Name);
                    Assert.IsTrue(c.Pc!.B.Tune == set || helpOn && c.Pc.B.Tune == set.Helped);
                    Assert.IsTrue(sr.R.C.Tune == set || helpOn && sr.R.C.Tune == set.Helped);
                    Assert.Greater(c.TuneShown, 0.0);
                }
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
                KartRaceMode.TuneNow = KartTune.Fast;
            }
        }

        /// <summary>One shove of 13 m that only the server knows of, to a kart going at up to 39 m/s, with the answers up to 15 ticks old: one snap, then the two agree. (It
        /// went on for good: each snap put the kart a lag behind, which at that speed was worth the next one.) And one that's been put back on the road
        /// is put there.</summary>
        [Test]
        public void OneSnapIsEnough()
        {
            using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("lobby");
            foreach (float speed in new[] { 14f, 26f, 39f })
                foreach (int lag in new[] { 6, 10, 15 })
                    OneShove(srv, speed, lag);
        }

        static void OneShove(SessionPeer srv, float speed, int lag)
        {
            string at = speed + " m/s, " + lag + " ticks: ";
            var v = (EntityBase)srv.Session.SpawnAt("prop", new Vec3(0, 50, 0), System.Numerics.Quaternion.Identity, new GdDict<string, object?> { ["size"] = new List<object?> { 0.4, 0.4, 0.4 }, ["mass"] = 2.0 });
            var pred = new VehiclePredictor();
            var go = new Vec3(0, 0, -speed);
            v.Velocity = go;
            var server = new List<(Vec3 P, Vec3 V)> { (v.Position, go) };
            for (int i = 1; i <= 400; i++)
            {
                int a = i - lag;
                if (a > 0)
                    pred.Ack(a, server[a].P, System.Numerics.Quaternion.Identity, server[a].V);
                pred.BeforeStep(v);
                Assert.AreEqual(i, pred.NextSeq());
                v.Position += v.Velocity / 60f;
                var (p, sv) = server[i - 1];
                server.Add((p + sv / 60f + (i == 100 ? new Vec3(13, 0, 0) : Vec3.Zero), sv));
                if (i == 300)   // (rescued)
                    server[i] = (new Vec3(30, 50, 40), Vec3.Zero);
                if (i == 300 + lag + 1)
                    Assert.Less(Vec3.Distance(v.Position, new Vec3(30, 50, 40)), 0.1f, at + "put back");
                if (i == 299)
                {
                    Assert.AreEqual(1, pred.Snaps, at + "one snap for one shove");
                    Assert.Less(Vec3.Distance(v.Position, server[i].P), 0.05f, at + "and there they are together");
                }
            }
            Assert.AreEqual(2, pred.Snaps, at);
        }

        /// <summary>My kart went past a wall's end on one side, the server's on the other, two metres apart, and on they drive along it: mine comes over to the server's side. (Its own way there is
        /// blocked, the server's isn't.)</summary>
        [Test]
        public void OnTheWrongSideOfAWall()
        {
            // the wall: x = 0, all along
            static Vec3 Clear(Vec3 a, Vec3 b) => a.X * b.X >= 0f ? b : new Vec3(0.01f * Math.Sign(a.X), b.Y, a.Z + (b.Z - a.Z) * Math.Abs(a.X) / Math.Abs(b.X - a.X));
            const int lag = 9;
            using var srv = SessionPeer.Server(LabPort.At(3), dedicated: true, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("lobby");
            var v = (EntityBase)srv.Session.SpawnAt("prop", new Vec3(1, 50, 0), System.Numerics.Quaternion.Identity, new GdDict<string, object?> { ["size"] = new List<object?> { 0.4, 0.4, 0.4 }, ["mass"] = 1.0 });
            v.Velocity = new Vec3(0f, 0f, 25f);
            var pred = new VehiclePredictor { Clear = Clear };
            var server = new List<Vec3> { new Vec3(-1f, 50f, 0f) };
            int over = -1;
            for (int i = 1; i <= 90; i++)
            {
                if (i > lag)
                    pred.Ack(i - lag, server[i - lag], System.Numerics.Quaternion.Identity, v.Velocity);
                pred.BeforeStep(v);
                pred.NextSeq();
                v.Position += v.Velocity / 60f;
                server.Add(server[i - 1] + v.Velocity / 60f);
                if (over < 0 && v.Position.X < 0f)
                    over = i;
            }
            Assert.Less(Vec3.Distance(v.Position, server[90]), 0.1f, "together; over the wall at " + over);
        }

        /// <summary>A correction of 9 m that would end behind a wall, on every finished course, at every wall by the road: the kart stays on this side of it. And one along the
        /// road takes it there, over crests and dips, never into the ground.</summary>
        [UnityTest]
        public IEnumerator ACorrectionGoesThroughNothing([Values("court", "park", "volcano", "snow", "factory", "harbour", "alley", "haunted", "jungle", "neon", "space", "beach")] string track)
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("kart");
                for (int i = 0; i < 30; i++)
                    srv.Session.Tick();
                yield return null;
                var m = (KartRaceMode)srv.Session.Mode!;
                var t = m.T!;
                var kart = m.Racers[0].Kart;
                var scene = kart.gameObject.scene.GetPhysicsScene();
                int walls = 0, along = 0;
                var bad = new List<string>();
                for (double s = 0.0; s < t.LapLen; s += 4.0)
                {
                    Vec2 a = t.AtLap(s), d = (t.AtLap(GdMath.FPosMod(s + 1.0, t.LapLen)) - a).Normalized();
                    var from = t.G3(a, 0.42);
                    if (!scene.Raycast(from.ToUnity() + Vector3.up * 0.5f, Vector3.down, out var under, 3f, PhysicsLayers.UnityMaskOf(1), QueryTriggerInteraction.Ignore))
                        continue;
                    from.Y = under.point.y + 0.42f;
                    foreach (int side in new[] { -1, 1 })
                    {
                        var to = from + new Vec3(-d.Y * side, 0f, d.X * side) * 9f;
                        bool wall = scene.Raycast(from.ToUnity() + Vector3.up * 0.25f, (to - from).ToUnity().normalized, out var h, 9f, PhysicsLayers.UnityMaskOf(1), QueryTriggerInteraction.Ignore)
                            && Mathf.Abs(h.normal.y) < 0.4f && h.rigidbody == null;
                        if (!wall)
                            continue;
                        walls++;
                        kart.Position = from;
                        kart.Velocity = Vec3.Zero;
                        var pred = new VehiclePredictor { Clear = (x, y) => KartDrive.Clear(kart, x, y) };
                        pred.NextSeq();
                        pred.BeforeStep(kart);
                        pred.NextSeq();
                        // (I'm 9 m further on than it was; the server had it a wall's width this way)
                        pred.Ack(1, to, kart.Rotation, new Vec3(0f, 0f, 20f));
                        pred.Clear = (x, y) => KartDrive.Clear(kart, from, y);
                        pred.BeforeStep(kart);
                        float got = Vec3.Distance(new Vec3(kart.Position.X, 0f, kart.Position.Z), new Vec3(from.X, 0f, from.Z));
                        if (got > h.distance)
                            bad.Add("s " + s.ToString("0") + " side " + side + ": " + got.ToString("0.0") + " m, the wall at " + h.distance.ToString("0.0"));
                    }
                    var end = t.G3(t.AtLap(GdMath.FPosMod(s + 9.0, t.LapLen)), 0.42);
                    var at = KartDrive.Clear(kart, from, end);
                    if (scene.Raycast(at.ToUnity() + Vector3.up * 0.8f, Vector3.down, out var g, 4f, PhysicsLayers.UnityMaskOf(1), QueryTriggerInteraction.Ignore) && at.Y < g.point.y + 0.2f)
                        bad.Add("s " + s.ToString("0") + ": in the ground");
                    along++;
                }
                // Bends with walls: my kart is 8 m further on than the answer is about (a lag of a quarter of a second at 30 m/s), and that one was 1.5 m to the side of what I had. Whatever's in the way,
                // a correction of a metre and a half never puts me further back along the road than that.
                int bends = 0, cut = 0;
                double worst = 0.0;
                for (double s = 0.0; s < t.LapLen; s += 2.0)
                    foreach (double lane in new[] { -0.65, -0.55, -0.45, 0.0, 0.45, 0.55, 0.65 })
                      foreach (double lag in new[] { 8.0, 14.0 })
                        foreach (int side in new[] { -1, 1 })
                        {
                            Vec3 At(double q, double off, out Vec2 way)
                            {
                                var m0 = t.AtLap(GdMath.FPosMod(q, t.LapLen));
                                way = (t.AtLap(GdMath.FPosMod(q + 1.0, t.LapLen)) - m0).Normalized();
                                return t.G3(m0 + new Vec2(-way.Y, way.X) * (float)off, 0.42);
                            }
                            Vec3 then = At(s, lane * t.W, out var w0), now = At(s + lag, lane * t.W, out var w1);
                            if (Math.Abs(w0.AngleTo(w1)) < 0.15)
                                continue;
                            bends++;
                            cut += Vec3.Distance(KartDrive.Clear(kart, then, now), now) > 0.3f ? 1 : 0;
                            kart.Position = then;
                            kart.Velocity = new Vec3(w0.X, 0f, w0.Y) * 30f;
                            var pred = new VehiclePredictor { Clear = (x, y) => KartDrive.Clear(kart, x, y) };
                            pred.NextSeq();
                            pred.BeforeStep(kart);
                            pred.NextSeq();
                            kart.Position = now;
                            kart.Velocity = new Vec3(w1.X, 0f, w1.Y) * 30f;
                            pred.Ack(1, then + new Vec3(-w0.Y, 0f, w0.X) * (1.5f * side), kart.Rotation, new Vec3(w0.X, 0f, w0.Y) * 30f);
                            pred.BeforeStep(kart);
                            var d = kart.Position - now;
                            double back = -(d.X * w1.X + d.Z * w1.Y);
                            worst = Math.Max(worst, back);
                            if (back > 1.6)
                                bad.Add("s " + s.ToString("0") + " lane " + lane + " lag " + lag + " side " + side + ": put back " + back.ToString("0.0") + " m by a correction of 1.5");
                        }
                Debug.Log("PCLAB kart_correct_bends " + track + ": " + bends + " places in bends, a wall across the line from a lag ago in " + cut + "; put back at most " + worst.ToString("0.00") + " m");
                Debug.Log("PCLAB kart_correct " + track + ": " + walls + " walls, " + along + " places along the road, " + bad.Count + " bad: " + string.Join("; ", bad.GetRange(0, Math.Min(6, bad.Count))));
                Assert.Greater(along, 60);
                Assert.IsEmpty(bad);
            }
            finally
            {
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }

        /// <summary>The connection stutters on purpose, every four seconds of a lap over BOOM &amp; SONS: nothing reaches the server for 5, 10, then 15 ticks, then all of it in a
        /// heap; without and with the steering help. The server guesses them and each counts as itself, so what's to put right is what it guessed wrong, not the way
        /// driven in that time; a second and a half later the two are together, never a snap, and what's drawn never leaps. And just one or two late: next to
        /// nothing, and no boost or drift goes wrong for it. (Until 2026-12-22 each late one was a tick's travel out, and each left out for it another.)</summary>
        [UnityTest]
        public IEnumerator AStutterHeals([Values("stutter", "stutter helped", "just late")] string how)
        {
            bool justLate = how == "just late", helped = how == "stutter helped";
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "factory";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,0", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                bool drifting = false;
                int held = 0;
                cl.Session.TickClock = () => 1.0;   // (looked at once a tick, at the tick: not wherever between two this frame falls)
                cl.Session.LocalBot = (me, t) =>
                {
                    var f = Drive(c, ref drifting, ref held);
                    f.Held |= helped ? Buttons.SteerHelp : Buttons.None;
                    return f;
                };
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null, 30, "racing");
                c.Own!.Between = true;   // (as KartLook has it where there's a picture)
                m.Race!.T.Hazards.Clear();
                c.T!.Hazards.Clear();   // (on both sides: a joined driver's machine works its near misses out by itself)
                var sv = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                long t0 = cl.Ticks, was = t0;
                int stalls = 0;
                double peak = 0.0, leap = 0.0, calm = 99.0;
                var bad = new List<string>();
                var said = new List<string>();
                Vector3 d1 = default, d2 = default;
                int[] howLong = justLate ? new[] { 1, 2, 1 } : new[] { 5, 10, 15 };
                double worst = 0.0, atV = 0.0;
                int jumpsBefore = 0;
                var costly = new List<string>();
                double dearest = 0.0;
                yield return NetHandshakeTests.Until(() =>
                {
                    if (cl.Ticks == was)
                        return false;
                    was = cl.Ticks;
                    long k = cl.Ticks - t0, u = k % 240;
                    var d = c.Own!.DrawnPose.position;
                    float l = (d - 2f * d1 + d2).magnitude;
                    if (k > 5 && l > 0.2f)
                        said.Add("LEAP " + l.ToString("0.00") + " at tick " + u + ", err " + c.Pred.Last.ToString("0.0") + " v " + c.Own.Velocity.Length().ToString("0"));
                    if (k > 5)
                        leap = Math.Max(leap, l);
                    (d2, d1) = (d1, d);
                    peak = Math.Max(peak, c.Pred.Last);
                    worst = Math.Max(worst, c.Pred.Last);
                    if (u == 0 && k > 0)
                    {
                        sv.LabStall = howLong[stalls++ % 3];
                        atV = c.Own.Velocity.Length();
                        jumpsBefore = sv.KinSkip;
                        peak = 0.0;
                    }
                    calm = u <= 90 ? 99.0 : Math.Min(calm, c.Pred.Last);
                    if (u == 110 && stalls > 0)
                    {
                        said.Add(howLong[(stalls - 1) % 3] + " ticks at " + c.Own.Velocity.Length().ToString("0") + " m/s: " + peak.ToString("0.0") + " m off, then " + calm.ToString("0.00"));
                        dearest = Math.Max(dearest, peak);
                        double cost = howLong[(stalls - 1) % 3] * Math.Max(atV, c.Own.Velocity.Length()) / 60.0;
                        if (sv.KinSkip == jumpsBefore && peak > (justLate ? 0.4 : Math.Max(0.5, cost * 0.4)))   // (0.3 m comes up here with none late at all. And a jump of the count: the machine itself stood still)
                            costly.Add("cost " + peak.ToString("0.00") + " m, the way driven in that time is " + cost.ToString("0.00"));
                        if (calm > 0.3)
                            bad.Add(said[said.Count - 1]);
                    }
                    return stalls == 12 && u == 120;
                }, 200, "twelve stutters");
                Debug.Log("PCLAB kart_stutter" + (" (" + how + ")") + ": " + string.Join("; ", said) + ". snaps " + c.Pred.Snaps + " boosts put right " + c.BoostFixes + " (wrong ones " + c.Boosts.Wrong + ") drifts " + c.DriftFixes + " late " + sv.KinLate + " skipped " + sv.KinSkip + ", the drawn kart's worst leap " + leap.ToString("0.00") + " m");
                Assert.Greater(sv.KinLate, justLate ? 14 : 100, "it stuttered");
                Assert.Less(sv.KinSkip, 12, "the count jumped: that's for a machine that stood still, not for late inputs");
                if (justLate)
                    Assert.LessOrEqual(c.Boosts.Wrong + c.DriftFixes, 1, "a boost or a drift one side hadn't got");
                Assert.IsEmpty(bad, string.Join("; ", bad));
                // (one of the twelve may cost more: the drift button pressed or let go within the gap, which nobody can guess. Measured in Core, 240 runs of twelve each: one over this limit in
                // 3 to 5 of 100 runs, as with the code before 2026-12-23, never two, and 1.33 m at most)
                Assert.LessOrEqual(costly.Count, 1, string.Join("; ", costly));
                Assert.Less(dearest, 1.5, string.Join("; ", costly));
                Assert.AreEqual(0, c.Pred.Snaps, "snaps");
                Assert.Less(leap, Math.Max(0.2, worst * 0.05), "a leap in the picture, for " + worst.ToString("0.0") + " m to put right");
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }

        /// <summary>Hit in the middle of a boosted drift, through 120 ms: my kart comes to at the same input as the server's (it used to go on spinning for a lag longer, while
        /// the server's drove off), the boost and the drift are gone at once and no boost has to be put right; and put back on the road, it
        /// starts over there as the server's does, with neither. (2026-12-22, a real race: every boost the server "corrected" was one of these two.)</summary>
        [UnityTest]
        public IEnumerator HitOrRescuedItIsTheSameKart()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,0,0", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                bool drifting = false;
                int held = 0;
                cl.Session.LocalBot = (me, t) => Drive(c, ref drifting, ref held);
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null, 30, "racing");
                m.Race!.T.Hazards.Clear();
                c.T!.Hazards.Clear();   // (on both sides: a joined driver's machine works its near misses out by itself)
                var sv = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                // both sides after the same input
                var mine = new Dictionary<int, (bool Spin, bool Drift, double Boost, Vec3 P)>();
                var theirs = new Dictionary<int, (bool Spin, bool Drift, double Boost, Vec3 P)>();
                srv.AfterTick += () => theirs[sv.KinDone] = (sv.D.SpinT > 0.0, sv.D.B.Drift, sv.D.B.BoostT, sv.Kart.Position);
                cl.AfterTick += () => mine[c.PredSeq] = (c.Pc!.SpinT > 0.0, c.Pc.B.Drift, c.Pc.B.BoostT, c.Own!.Position);
                var respawn = typeof(KartRaceMode).GetMethod("Respawn", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                for (int go = 0; go < 6; go++)
                {
                    bool hit = go % 2 == 0;
                    long t1 = cl.Ticks;
                    yield return NetHandshakeTests.Until(() => cl.Ticks - t1 > 90 && sv.D.B.Drift && sv.D.B.Charge > 0.3 && sv.R.HazT <= 0.0, 60, "a drift");
                    sv.D.B.Give(1.5, 1.3);   // (as a pad would: on both sides, so that it's the same boost)
                    c.Pc!.B.Give(1.5, 1.3);
                    t1 = cl.Ticks;
                    yield return NetHandshakeTests.Until(() => cl.Ticks - t1 > 6, 10, "a moment");
                    int from = sv.KinDone, fixes = c.BoostFixes;
                    if (hit)
                        Assert.IsTrue(m.Race.Spin(sv.R, 1.0, null, "test"));
                    else
                        respawn.Invoke(m, new object?[] { sv, false, null });
                    if (go == 2)   // (three inputs late, in the middle of it: it still ends at the same one. Each used to put the server's end one further back)
                    {
                        yield return NetHandshakeTests.Until(() => c.Pc!.SpinT > 0.0, 5, "it to be heard of");
                        sv.LabStall = 3;
                    }
                    t1 = cl.Ticks;
                    yield return NetHandshakeTests.Until(() => cl.Ticks - t1 > 110, 20, "it to be over");
                    int heard = 0, svEnd = 0, myEnd = 0;
                    double off = 0.0, kept = 0.0;
                    for (int q = from; q < from + 95; q++)
                        if (mine.TryGetValue(q, out var a) && theirs.TryGetValue(q, out var b))
                        {
                            if (b.Spin) svEnd = q;
                            if (a.Spin) myEnd = q;
                            if (heard == 0 && (a.Spin || !hit && mine.TryGetValue(q - 1, out var w) && q > from + 3 && Vec3.Distance(a.P, w.P) > 1.2f))
                                heard = q;
                            if (heard == 0 || q < heard)
                                continue;
                            // (put back, it sets off a lag behind the server's: more than a second on, one of the two may just catch a pad the other missed, 3 times in 48
                            // before the inputs were counted and 1 in 48 since. What it had before has to be gone at once.)
                            if (hit || q < heard + 40)
                                kept = Math.Max(kept, a.Boost - b.Boost);
                            if (q > heard + 25)
                                off = Math.Max(off, Vec3.Distance(a.P, b.P));
                        }
                    string what = (hit ? "hit" : "put back") + " after input " + from + ", heard of it at " + heard + ": spins till " + myEnd + ", the server's till " + svEnd + "; a boost it hasn't got: " + kept.ToString("0.00") + " s; then at most "
                        + off.ToString("0.00") + " m off; put right " + (c.BoostFixes - fixes);
                    Debug.Log("PCLAB kart_hit: " + what);
                    Assert.Greater(heard, from);
                    if (hit)
                        Assert.LessOrEqual(Math.Abs(myEnd - svEnd), 2, what);
                    Assert.Less(kept, 0.05, what);
                    if (hit)   // (put back, it sets off a lag behind the server's: the next pad may really come later)
                        Assert.AreEqual(0, c.BoostFixes - fixes, what);
                    // (put back, it sets off as many ticks behind the server's as it heard of it late: 14 of them, and it's 0.8 to 0.9 m)
                    Assert.Less(off, hit ? 1.2 : 0.1 * (heard - from), what);
                }
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }

        /// <summary>The race is over at full speed: a joined player's kart rolls out where the server's does. (It shot ahead and snapped back, at the end of every race.)</summary>
        [UnityTest]
        public IEnumerator TheRaceEndsWithoutAJerk()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,0,0", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                bool drifting = false;
                int held = 0;
                cl.Session.LocalBot = (me, t) => Drive(c, ref drifting, ref held);
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null, 30, "racing");
                yield return NetHandshakeTests.Until(() => c.Own!.Velocity.Length() > 20f, 30, "at full speed");
                var sv = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                m.Race!.State = "done";
                double off = 0.0;
                long t0 = cl.Ticks;
                yield return NetHandshakeTests.Until(() =>
                {
                    if (cl.Ticks - t0 > 20 && c.Own != null)
                        off = Math.Max(off, Vec3.Distance(c.Own.Position, sv.Kart.Position));   // (what one sees: it's ahead by the lag, less and less as it slows)
                    return cl.Ticks - t0 > 75 || cl.Session.Mode != c || c.Own == null;
                }, 20, "it to roll out");
                Debug.Log("PCLAB kart_race_over: over " + (cl.Ticks - t0) + " ticks my kart at most " + off.ToString("0.0") + " m from the server's, snaps " + c.Pred.Snaps);
                Assert.Greater(cl.Ticks - t0, 40, "a second of it at least");
                Assert.AreEqual(0, c.Pred.Snaps);
                Assert.Less(off, 4.0);
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }

        /// <summary>The steering help on, through 120 ms, and shoved to the side every two seconds, as another kart does (only the server knows of it at first): the hand on the
        /// wheel is the same hand on both sides, input for input, so nobody lets go of a drift the other still has. (Both sides used to work the
        /// help out for themselves: it looks 18 m ahead, and after a shove they disagreed for the next second.) Nor does a boost come out
        /// wrong later because one side counted a drift more, or a hazard just missed it.</summary>
        [UnityTest]
        public IEnumerator TheHelpIsOneHand()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,0,0", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                bool drifting = false;
                int held = 0, tick = 0;
                cl.Session.LocalBot = (me, t) =>
                {
                    var f = Drive(c, ref drifting, ref held);
                    // (drifting all the time, on a clock: 1.45 s with the button down, 0.37 s without)
                    bool down = tick++ % 109 < 87 && c.Me != null && c.Me.State == "race";
                    f.Held = f.Held & ~Buttons.Sprint | Buttons.SteerHelp | (down ? Buttons.Sprint : Buttons.None);
                    if (down && c.Pc != null && !c.Pc.B.Drift && Math.Abs(f.Raw.X) < 0.5f)
                        f.Raw = new Vec2(f.Raw.X < 0f ? -0.5f : 0.5f, 0f);
                    return f;
                };
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null, 30, "racing");
                m.Race!.T.Hazards.Clear();
                c.T!.Hazards.Clear();   // (on both sides: a joined driver's machine works its near misses out by itself)
                var sv = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                var mine = new Dictionary<int, (bool Drift, double Hand)>();
                int same = 0, apart = 0, hands = 0, handsApart = 0, seen = -1, shoves = 0, guesses = sv.KinLate, guessed = 0, guessApart = 0;
                cl.AfterTick += () => mine[c.PredSeq] = (c.Pc!.B.Drift, c.Pc.Hand);
                srv.AfterTick += () =>
                {
                    if (sv.KinDone == seen || !mine.TryGetValue(sv.KinDone, out var a))
                        return;
                    if (seen / 400 != sv.KinDone / 400)
                        sv.LabStall = 1;   // (one late now and then, as on a busy machine)
                    seen = sv.KinDone;
                    // (one that hadn't come in time: the server's is the hand of the one before, a guess, and the next has the driver's again. 2026-12-23, 91 late on purpose: the hand
                    // differed after 21 of those, and after none of the 3502 that came)
                    bool guess = sv.KinLate != guesses;
                    guesses = sv.KinLate;
                    if (guess)
                    {
                        guessed++;
                        guessApart += Math.Abs(a.Hand - sv.D.Hand) > 0.01 ? 1 : 0;
                        return;
                    }
                    same++;
                    apart += a.Drift != sv.D.B.Drift ? 1 : 0;
                    hands += a.Hand > 0.3 ? 1 : 0;
                    handsApart += Math.Abs(a.Hand - sv.D.Hand) > 0.01 ? 1 : 0;
                };
                long t0 = cl.Ticks, last = t0;
                yield return NetHandshakeTests.Until(() =>
                {
                    if (srv.Ticks - last >= 120)
                    {
                        last = srv.Ticks;
                        var side = Vec3.Transform(GdVec.Right, sv.Kart.Rotation) * (shoves % 2 == 0 ? 3.5f : -3.5f);
                        sv.Kart.Velocity += new Vec3(side.X, 0f, side.Z);
                        if (shoves++ % 6 == 3)
                            sv.D.Chain++;
                    }
                    return cl.Ticks - t0 > 60 * 60;
                }, 200, "a minute of it");
                string what = shoves + " shoves; of " + same + " inputs the drift differed after " + apart + ", the hand (on the wheel for " + hands + ") after " + handsApart + " (and of " + guessed + " guessed after " + guessApart + "); boosts put right " + c.BoostFixes + ", drifts " + c.DriftFixes + " of " + sv.R.Drifts;
                Debug.Log("PCLAB kart_help_hand: " + what);
                Assert.Greater(shoves, 25);
                Assert.Greater(hands, 200, "the help had something to do");
                Assert.AreEqual(0, handsApart, what);
                Assert.Greater(guessed, 4, "some were late: " + what);
                Assert.Less(guessed, same / 20, "and nearly all came: " + what);
                Assert.Less(apart, same / 100, what);
                Assert.LessOrEqual(c.BoostFixes, 2, what);
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }

        /// <summary>
        /// A joined driver through 60 ms, and the host stands still for a moment: its ticks are gone (it makes up for three), their inputs all come. Half a second later the
        /// host plays them again as they come, and another moment later the two karts are together. (0.25 s, on the PC, 2026-12-23: the host's kart went on with a stick frozen for good.)
        /// And "one late": their inputs come exactly one tick too late, from now on: the count goes back once and that's it. (The host took two for that tick then, and
        /// guessed for the rest of the race.)
        /// </summary>
        [UnityTest]
        public IEnumerator TheHostStandsStill([Values("0.1", "0.25", "0.6", "one late")] string how)
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,0,0", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids, relay);
                cl.PumpEachTick(proxy);   // (on the driver's clock: it goes on while the host stands still)
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                bool drifting = false;
                int held = 0;
                cl.Session.LocalBot = (me, t) => Drive(c, ref drifting, ref held);
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null && c.PredSeq > 400, 40, "racing");
                m.Race!.T.Hazards.Clear();
                c.T!.Hazards.Clear();
                var sv = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                for (int go = 0; go < 3; go++)
                {
                    long at = cl.Ticks;
                    if (how == "one late")
                    {
                        for (int n = sv.Kin.Waiting + 1; n > 0; n--)
                            sv.Kin.Next();
                    }
                    else
                    {
                        int lost = (int)Math.Round(double.Parse(how, System.Globalization.CultureInfo.InvariantCulture) * 60.0) - 3;
                        srv.Manual = true;
                        yield return NetHandshakeTests.Until(() => cl.Ticks - at >= lost, 10, "it to stand still");
                        srv.Manual = false;
                    }
                    at = srv.Ticks;
                    int late = sv.KinLate, jumps = sv.KinSkip;
                    yield return NetHandshakeTests.Until(() => srv.Ticks - at >= 30, 10, "half a second");
                    string what = how + ", " + go + ": in half a second " + (sv.KinLate - late) + " guessed, the count moved by " + (sv.KinSkip - jumps) + ", " + sv.Kin.Waiting + " waiting";
                    Assert.Less(sv.Kin.Waiting, 6, what);
                    (late, jumps) = (sv.KinLate, sv.KinSkip);
                    yield return NetHandshakeTests.Until(() => srv.Ticks - at >= 60, 10, "a second");
                    double off = 0.0;
                    yield return NetHandshakeTests.Until(() => { off = Math.Max(off, c.Pred.Last); return srv.Ticks - at >= 240; }, 10, "three more");
                    what += "; then " + (sv.KinLate - late) + " guessed, moved by " + (sv.KinSkip - jumps) + ", at most " + off.ToString("0.00") + " m off";
                    Debug.Log("PCLAB kart_host_stops " + what);
                    Assert.LessOrEqual(sv.KinLate - late, 15, what);   // (three seconds with 5 late in each, one short of what makes the count go back: KartInputLine.Lates. It was 237)
                    Assert.LessOrEqual(sv.KinSkip - jumps, 3, what);
                    Assert.Less(off, 1.2, what);
                }
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }

        /// <summary>
        /// A cup, four races, with a joined driver through 60 ms and a few losses: they drive in every one of them, and the two pictures agree. The third takes 3 s longer to get to
        /// them: they drive on in the second for that long, all of it comes to the host in the third. (From the second race on their kart stood on the start line:
        /// an input of the old race was the newest in the new one, and those from 1 on were all old. The PC, 2026-12-23.)
        /// </summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator AJoinedDriverDrivesInEveryRaceOfACup()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupArg = "cup_picnic";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,6,1", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                bool hold = false;
                srv.AfterTick += () =>
                {
                    if (!hold)
                        proxy.Pump(srv.Ticks / (double)SmuckoDome.Net.NetNode.TickRate);
                };
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                bool drifting = false;
                int held = 0;
                KartRaceMode? c = null;
                cl.Session.LocalBot = (me, t) => cl.Session.Mode is KartRaceMode k && k.T != null ? Drive(k, ref drifting, ref held) : default;
                var seen = new HashSet<string>();
                for (int race = 0; race < 4; race++)
                {
                    var before = c;
                    yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode k && k != before && k.T != null, 60, "race " + (race + 1) + " on the driver's machine");
                    c = (KartRaceMode)cl.Session.Mode!;
                    var m = (KartRaceMode)srv.Session.Mode!;
                    seen.Add(m.TrackId);
                    yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null, 40, "race " + (race + 1) + " under way");
                    m.Race!.T.Hazards.Clear();
                    c.T!.Hazards.Clear();
                    var sv = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                    long t0 = cl.Ticks;
                    double off = 0.0, mine = 0.0, theirs = 0.0;
                    Vec3 a = c.Own!.Position, b = sv.Kart.Position;
                    yield return NetHandshakeTests.Until(() =>
                    {
                        if (cl.Ticks - t0 > 90)
                            off = Math.Max(off, c.Pred.Last);
                        mine += Vec3.Distance(c.Own!.Position, a);
                        theirs += Vec3.Distance(sv.Kart.Position, b);
                        (a, b) = (c.Own.Position, sv.Kart.Position);
                        return cl.Ticks - t0 > 60 * 9;
                    }, 60, "nine seconds of it");
                    string what = "race " + (race + 1) + " (" + m.TrackId + "): the driver's kart went " + mine.ToString("0") + " m, the host's " + theirs.ToString("0") + "; at most " + off.ToString("0.00") + " m off; input "
                        + sv.KinDone + " of " + c.PredSeq + ", guessed " + sv.KinLate + ", jumps " + sv.KinSkip + ", put back " + sv.R.Respawns;
                    Debug.Log("PCLAB kart_cup_joined " + what);
                    Assert.Greater(mine, 90.0, what);
                    Assert.Greater(theirs, 90.0, what);
                    Assert.Less(Math.Abs(mine - theirs), 25.0, what);
                    Assert.Less(Math.Abs(c.PredSeq - sv.KinDone), 25, what);
                    Assert.Less(off, 2.5, what);
                    Assert.Less(sv.KinLate, 60, what);
                    if (race == 3)
                        break;
                    m.Race.State = "done";
                    yield return NetHandshakeTests.Until(() => m.Race.State == "standings", 10, "the standings");
                    m.Race.StandT = 0.05;
                    yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode k && k != m, 60, "the host's next race");
                    if (race == 1)
                    {
                        hold = true;
                        t0 = srv.Ticks;
                        yield return NetHandshakeTests.Until(() => srv.Ticks - t0 > 180, 20, "three seconds");
                        hold = false;
                    }
                }
                Assert.AreEqual(4, seen.Count, "four different tracks: " + string.Join(" ", seen));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.CupArg = "";
                KartRaceMode.CupState = null;
                KartRaceMode.TrackArg = "";
            }
        }

        /// <summary>Spoilt messages from a joined player's machine, in the middle of a race: a stick that isn't a number, one that's endless, and a number out of the blue. The
        /// server goes on, and so does that player's kart, by their own inputs. (One NaN threw in the server's tick; one wild number and none of theirs counted any more.)</summary>
        [UnityTest]
        public IEnumerator ASpoiltMessageChangesNothing()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                bool drifting = false;
                int held = 0;
                cl.Session.LocalBot = (me, t) => Drive(c, ref drifting, ref held);
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null && c.PredSeq > 200, 30, "racing");
                var sv = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                foreach (var (what, raw, ahead) in new[] { ("no number", new Vec2(float.NaN, 0f), 1), ("endless", new Vec2(0f, float.PositiveInfinity), 1), ("out of the blue", Vec2.Zero, 100000000), ("for another kart", Vec2.Zero, 500) })
                {
                    var bad = new KartKinMsg { Kart = c.Own!.Eid - (ahead == 500 ? 1 : 0), Seq = c.PredSeq + ahead };
                    bad.Ins.Add(new KartInputLine.One { Raw = raw, B = 2 });
                    cl.Session.Net.ToServer(bad, SmuckoDome.Core.Net.Delivery.Reliable);
                    var ordinary = new InputMsg { Count = 1 };   // (the way everybody's input goes, which the kart falls back to)
                    ordinary.Frames[0] = new InputFrame { Seq = cl.Session.LastLocal!.Value.Seq + 1, Raw = raw, Move = raw, Held = (Buttons)2 };
                    cl.Session.Net.ToServer(ordinary, SmuckoDome.Core.Net.Delivery.Reliable);
                    long t0 = srv.Ticks, c0 = cl.Ticks;
                    yield return NetHandshakeTests.Until(() => cl.Ticks - c0 > 90 && srv.Ticks - t0 > 90, 20, what + ": a second and a half later");
                    Assert.IsTrue(GdVec.IsFinite(sv.Kart.Position) && GdVec.IsFinite(sv.Kart.Velocity), what);
                    Assert.Less(Math.Abs(c.PredSeq - sv.KinDone), 20, what + ": the server plays their inputs, " + sv.KinDone + " of " + c.PredSeq);
                    Assert.Less(sv.Kin.Newest, c.PredSeq + 2, what);
                    Assert.Less(c.Pred.Last, 0.5, what);
                }
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }

        /// <summary>The start as somebody who joined sees it, through 120 ms: on the grid, the green light, up the straight. The PC once saw the picture leap as the race
        /// began. The real rig on the client, a frame a tick: no frame is off the line between its neighbours, from the
        /// grid to two seconds up the road.</summary>
        [UnityTest]
        public IEnumerator AJoinedClientSeesASmoothStart()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var kids = new List<SessionPeer>();
            GameObject? rigGo = null;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,0", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                bool drifting = false;
                int held = 0;
                cl.Session.LocalBot = (me, t) =>
                {
                    var f = Drive(c, ref drifting, ref held);
                    drifting = true;   // (never a drift)
                    f.Held = Buttons.Grab;
                    return f;
                };
                yield return NetHandshakeTests.Until(() => c.Own != null && c.Me != null, 30, "my own kart");
                var rig = SmuckoDome.Game.Camera.CameraRig.Create(cl.Session, null);
                rigGo = rig.gameObject;
                rig.enabled = false;
                cl.Session.RigImpl = rig;
                rig.ResetFor(c);
                rig.Cam.aspect = 16f / 9f;
                cl.Session.TickClock = () => 1.0;   // (a frame a tick, at the tick)
                c.Own!.Between = true;   // (as KartLook has it where there's a picture)
                var sv = ((KartRaceMode)srv.Session.Mode!).Racers.Find(r => !r.R.Cpu && r.R.Pid != 1)!;
                double Err() => Convert.ToDouble(c.LabPredStats()["pred_max"]);
                double errMax = 0.0;
                float went = -1f;
                var wentLight = KartLight.Off;
                var px = new List<(Vector2 P, bool Race, float V)>();
                long tick = cl.Ticks, green = -1;
                yield return NetHandshakeTests.Until(() =>
                {
                    if (cl.Ticks == tick)
                        return false;
                    tick = cl.Ticks;
                    rig.Frame(1.0 / 60.0, false);
                    var v = rig.Cam.WorldToViewportPoint(c.Own!.DrawnPose.position);
                    bool race = c.Me!.State == "race";
                    if (race && green < 0) green = tick;
                    errMax = Err();
                    if (went < 0f && !c.Pc!.Locked)
                        (went, wentLight) = ((float)tick, c.Light);
                    px.Add((new Vector2(v.x * 1920f, v.y * 1080f), race, c.Own.Velocity.Length()));
                    return green >= 0 && tick - green > 60 * 3;
                }, 60, "three seconds of racing");
                int at = px.FindIndex(x => x.Race);
                Assert.Greater(at, 60, "a second on the grid at least");
                double worst = 0.0;
                int where = 0;
                for (int i = Math.Max(1, at - 60); i < at + 120; i++)   // (a boost pad's kick comes after that)
                {
                    double d = (px[i].P - (px[i - 1].P + px[i + 1].P) * 0.5f).magnitude;
                    if (d > worst) (worst, where) = (d, i - at);
                }
                Debug.Log(GdFormat.F("PCLAB kart_start_joined: the worst frame %.2f px off, %d ticks after the green; the server's kart at most %.2f m from mine; %.1f m/s in the end", worst, (long)where, errMax, (double)px[px.Count - 1].V));
                Assert.Greater(px[px.Count - 1].V, 12f, "it drove off");
                Assert.AreEqual(KartLight.Green, wentLight, "off as my light turns green");
                Assert.Less(worst, 1.5, "no leap at the green");
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.Destroy(rigGo);
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }
    }
}
