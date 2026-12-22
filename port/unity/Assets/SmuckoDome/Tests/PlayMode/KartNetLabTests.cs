using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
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
    /// P4-KART-21 + S-VEH-PRED: kart_net (scripts/modes/kart/net_lab.gd) with a real FishNet client through the fake-lag
    /// relay (120 ms round trip, +-5 ms jitter; Godot's lab also drops 1 %). The client holds the gas for 2.5 s of the
    /// race, then full right, and times (in its own ticks) how long until its own kart, predicted, turns 0.5 degrees
    /// (lat_ms) and 5 degrees (turn5_ms); then it weaves for 4 s and reads the predictor's error and snaps. Godot
    /// (0a3c9aea): lat_ms 55, turn5_ms 130, pred_err 0.03, pred_max 0.31, snaps 0, speed 13.5, seat_gap 0.57. Pass (the
    /// lab's): lat_ms &lt; 100, no snaps, the kart drives on (speed &gt; 8).
    /// </summary>
    public class KartNetLabTests
    {
        static double Yaw(System.Numerics.Quaternion q)
        {
            var f = -Vec3.Transform(GdVec.Back, q);
            return Math.Atan2(-f.X, -f.Z);
        }

        [UnityTest]
        public IEnumerator KartNet()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";   // (as KartLabTests.Run: always the same course, whatever ran before)
            var kids = new List<SessionPeer>();
            var res = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,0", new GodotRng(340))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode cm && cm.T != null, 30, "the client built the track");
                var c = (KartRaceMode)cl.Session.Mode!;
                string phase = "wait";
                long press = 0, t0 = 0;
                double yaw0 = 0.0, speed = 0.0;
                cl.Session.LocalBot = (me, t) =>
                {
                    var raw = Vec2.Zero;
                    if (phase == "gas" || phase == "steer" || phase == "drive")
                        raw.Y = -1f;
                    if (phase == "steer")
                        raw.X = 1f;
                    if (phase == "drive")
                    {
                        double dt = (cl.Ticks - t0) / 60.0;
                        raw.X = dt < 1.5 ? 0f : (GdMath.FMod(dt, 1.2) < 0.6 ? 1f : -1f);
                    }
                    var f = InputFrame.Of(Vec2.Zero, Buttons.None);
                    f.Raw = raw;
                    f.Human = true;
                    return f;
                };
                yield return NetHandshakeTests.Until(() => c.Me != null && c.Me.State == "race" && c.Own != null, 30, "racing in my own predicted kart");
                phase = "gas";
                t0 = cl.Ticks;
                yield return NetHandshakeTests.Until(() => cl.Ticks - t0 >= 150, 10, "2.5 s of gas");
                yaw0 = Yaw(c.Own!.Rotation);
                phase = "steer";
                press = cl.Ticks;
                yield return NetHandshakeTests.Until(() =>
                {
                    double d = Math.Abs(SmuckoDome.Core.Kart.KartHandling.AngleDifference(yaw0, Yaw(c.Own!.Rotation)));
                    if (d > GdMath.DegToRad(0.5) && !res.Has("lat_ms"))
                        res["lat_ms"] = (cl.Ticks - press) * 1000 / 60;
                    return d > GdMath.DegToRad(5.0) || cl.Ticks - press > 120;
                }, 10, "the kart turns");
                res["turn5_ms"] = (cl.Ticks - press) * 1000 / 60;
                phase = "drive";
                t0 = cl.Ticks;
                yield return NetHandshakeTests.Until(() =>
                {
                    speed = Math.Max(speed, c.Own!.Velocity.LengthGd());
                    return cl.Ticks - t0 >= 240;
                }, 15, "four seconds of weaving");
                foreach (var kv in c.LabPredStats())
                    res[kv.Key] = kv.Value;
                res["speed"] = GdMath.Snapped(speed, 0.1);
                var mine = cl.Session.PlayersByPeer.TryGetValue(cl.Net.MyId, out var pb) ? pb : null;
                res["seat_gap"] = mine != null ? GdMath.Snapped(mine.Position.DistanceTo(c.Own!.Position), 0.01) : -1.0;
                res["server_racers"] = (long)m.Racers.Count;
                Debug.Log("PCLAB kart_net: " + GdJson.Stringify(res));
                Assert.IsTrue(res.Has("lat_ms") && Convert.ToInt64(res["lat_ms"]) < 100, "lat_ms: " + GdJson.Stringify(res));
                Assert.AreEqual(0L, Convert.ToInt64(res["snaps"]), "snaps: " + GdJson.Stringify(res));
                Assert.Greater(Convert.ToInt64(res["acks"]), 100L, "acks: " + GdJson.Stringify(res));
                Assert.Greater(speed, 8.0, "speed: " + GdJson.Stringify(res));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
            }
        }
    }
}
