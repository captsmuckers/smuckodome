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
        static InputFrame Drive(KartRaceMode c, ref bool drifting, ref int held)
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
                long t0 = cl.Ticks, snapsWas = 0;
                var told = new List<string>();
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
                    + GdJson.Stringify(m.LabM) + " late " + sr.KinLate + " skipped " + sr.KinSkip + " rescues " + sr.R.Rescues + GdFormat.F("; on belts with it %d ticks, against it %d, the two sides apart for %d", (long)with, (long)against, (long)apart));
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
                // (a machine that stalls sends its inputs late in a heap, and the server leaves some out to catch up (KinSkip): then the kart really is that many
                // ticks' travel elsewhere. 2026-12-22: every peak over 0.5 m in 16 runs was one of those, none of them on a belt.)
                double most = 0.8 + (sr.KinSkip > 0 ? (sr.KinSkip + sr.KinLate) * worstV / 60.0 : 0.0);
                Assert.Less(Convert.ToDouble(st["pred_max"]), most, GdJson.Stringify(st) + " late " + sr.KinLate + " skipped " + sr.KinSkip);
                Assert.LessOrEqual(c.DriftFixes, 2, "told that it was (not) drifting");
                Assert.LessOrEqual(c.BoostFixes, 4, "told that it was (not) boosting");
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
