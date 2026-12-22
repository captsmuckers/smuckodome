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
        public IEnumerator DriftsPadsAndTricksArePredicted([Values("park", "factory")] string track)
        {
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
                cl.Session.LocalBot = (me, t) => Drive(c, ref drifting, ref held);
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null, 30, "racing in my own predicted kart");
                m.Race!.T.Hazards.Clear();   // (the driver doesn't look out for bears)
                long t0 = cl.Ticks;
                double worstV = 0.0;
                int with = 0, against = 0, apart = 0;
                var sv = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                yield return NetHandshakeTests.Until(() =>
                {
                    var b = c.Pc!.B;
                    if (b.Drift && !wasD) drifts++;
                    if (b.Trick != 0 && wasT == 0) tricks++;
                    (wasD, wasT) = (b.Drift, b.Trick);
                    with += c.Pc.BeltK > 1.0 ? 1 : 0;
                    against += c.Pc.BeltK < 1.0 ? 1 : 0;
                    apart += c.Pc.BeltK != sv.D.BeltK ? 1 : 0;
                    worstV = Math.Max(worstV, c.Own!.Velocity.LengthGd());
                    return cl.Ticks - t0 >= 60 * secs;
                }, 300, "a lap of it, or two");
                var st = c.LabPredStats();
                var sr = m.Racers.Find(r => r.R.Pid != 1 && !r.R.Cpu)!;
                Debug.Log("PCLAB kart_feel_net: " + GdJson.Stringify(st) + GdFormat.F(" drifts %d tricks %d, corrected: boosts %d drifts %d; top speed %.1f, server: ", (long)drifts, (long)tricks, (long)c.BoostFixes, (long)c.DriftFixes, worstV)
                    + GdJson.Stringify(m.LabM) + " rescues " + sr.R.Rescues + GdFormat.F("; on belts with it %d ticks, against it %d, the two sides apart for %d", (long)with, (long)against, (long)apart));
                if (track == "factory")
                {
                    Assert.Greater(with, 30, "a belt that carried it");
                    Assert.Greater(against, 30, "a belt that held it back");
                    Assert.Less(apart, (with + against) / 3 + 60, "both sides know which way it runs (within the lag at its ends)");
                }
                Assert.Greater(drifts, 8);
                Assert.AreEqual(0L, Convert.ToInt64(st["snaps"]), "snaps: " + GdJson.Stringify(st));
                Assert.Less(Convert.ToDouble(st["pred_err"]), 0.12, GdJson.Stringify(st));
                Assert.Less(Convert.ToDouble(st["pred_max"]), 1.2, GdJson.Stringify(st));
                Assert.LessOrEqual(c.DriftFixes, 2, "told that it was (not) drifting");
                Assert.LessOrEqual(c.BoostFixes, 4, "told that it was (not) boosting");
                Assert.AreEqual(0, sr.R.Rescues);
                // the playtest's keys
                foreach (var set in new[] { KartTune.Wild, KartTune.Quick, KartTune.Fast })
                {
                    m.PickTune(set);
                    yield return NetHandshakeTests.Until(() => c.Tune == set, 5, "the client has it: " + set.Name);
                    Assert.AreEqual(set, c.Pc!.B.Tune);
                    Assert.AreEqual(set, sr.R.C.Tune);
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
    }
}
