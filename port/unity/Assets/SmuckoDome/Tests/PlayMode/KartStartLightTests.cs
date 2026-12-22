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
using SmuckoDome.Game.Audio;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The start lights (port-only, 2026-12-21) through a real, laggy connection: a driver's lights turn red, yellow and green
    /// when the server's do and the green comes as the server lets the karts go; each has its sound, once; no 3 / 2 / 1 / GO!
    /// is written on anyone's screen; and whoever joins in the middle of a race sees green, without the sounds. (The colours'
    /// times and the start boost: port/tests/Kart/KartStartTests.cs.)
    /// </summary>
    public class KartStartLightTests
    {
        static int Heard(string ev) => AudioSystem.Tally.TryGetValue(ev, out int n) ? n : 0;

        [UnityTest]
        public IEnumerator EveryScreensLightsTurnAsTheServerLetsGo()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "beach";   // (a track without timed hazards: only the lights need the clock)
            KartRaceMode.CupState = null;
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(2), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("lobby");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode != null, 10, "the yard");
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,1", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(2));
                srv.PumpEachTick(proxy);
                var cl = DeadlineLabTests.Join(LabPort.At(2), "Driver", kids, relay);
                srv.Node.MaxFrameTicks = 1;
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode != null, 30, "the driver is in");
                var said = new List<string>();
                cl.Session.Announced += (t, big) => said.Add(t);
                int beeps = Heard("kart_beep"), gos = Heard("kart_go");
                srv.Session.RequestMode("kart");
                var at = new Dictionary<string, double>();
                KartLight sl = KartLight.Off, lit = KartLight.Off;
                bool locked = true;
                float wall = Time.realtimeSinceStartup;
                long tick0 = srv.Ticks;
                yield return NetHandshakeTests.Until(() =>
                {
                    if (!(srv.Session.Mode is KartRaceMode m) || m.Race == null)
                        return false;
                    double now = srv.Ticks / 60.0;
                    if (m.Light != sl)
                        at["server " + (sl = m.Light)] = now;
                    if (locked && m.Race.State == "race")
                    {
                        locked = false;
                        at["let go"] = now;
                    }
                    if (cl.Session.Mode is KartRaceMode c && c.Light != lit)
                    {
                        Assert.Greater((int)c.Light, (int)lit, "the driver's lights only go forward");
                        at["driver " + (lit = c.Light)] = now;
                    }
                    return at.ContainsKey("let go") && now > at["let go"] + 1.0;
                }, 60, "the start");
                // (a frame that hitches costs this server time, held as it is to a tick a frame, while the driver's clock runs on: that
                // much later is the test's own doing)
                double lost = Math.Max(0.0, Time.realtimeSinceStartup - wall - (srv.Ticks - tick0) / 60.0);
                Debug.Log("PCLAB kart start lights: " + string.Join(", ", at) + GdFormat.F("; the server lost %.2f s", lost));
                Assert.Less(lost, 0.5, "too slow a machine to tell");
                Assert.AreEqual(at["let go"], at["server Green"], 0.02, "the server's green is the release");
                foreach (var l in new[] { "Red", "Yellow", "Green" })
                    // (a driver's lights are ahead by what an input takes to get there, 60 ms of lag and a tick or two: gas on my yellow is gas on the
                    // server's, and my kart leaves on my green: KartRaceMode.StartMyself)
                    Assert.AreEqual(at["server " + l] - 0.1, at["driver " + l], 0.1 + lost, l + ": the driver's and the server's");
                Assert.AreEqual(1.0, at["driver Yellow"] - at["driver Red"], 0.1 + lost);
                Assert.AreEqual(1.0, at["driver Green"] - at["driver Yellow"], 0.1 + lost);
                Assert.AreEqual(2, Heard("kart_beep") - beeps, "two beeps, on the driver's own screen");
                Assert.AreEqual(1, Heard("kart_go") - gos, "one go tone");
                foreach (var t in new[] { "3", "2", "1", "GO!" })
                    CollectionAssert.DoesNotContain(said, t, "no countdown on screen");
                // someone joins in the middle
                var late = DeadlineLabTests.Join(LabPort.At(2), "Late", kids);   // (the relay carries one)
                late.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => late.Session.Mode is KartRaceMode k && k.T != null && k.Start.ToGreen != null, 30, "the late joiner has the race");
                for (int i = 0; i < 30; i++)
                {
                    Assert.AreEqual(KartLight.Green, ((KartRaceMode)late.Session.Mode!).Light, "green for a late joiner");
                    yield return null;
                }
                Assert.AreEqual(2, Heard("kart_beep") - beeps, "no beeps again");
                Assert.AreEqual(1, Heard("kart_go") - gos, "nor the go");
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                KartRaceMode.LabOverride = "";
                KartRaceMode.TrackArg = "";
            }
        }
    }
}
