// The start lights (port-only, core/Kart/KartStart.cs): the colours against the grid's clock and the start boost's rules, and a
// screen's own estimate of that clock between late, jittery messages.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartStartTests
    {
        /// <summary>A screen that hitched runs ahead of the server by up to a second; then the server's messages, or my own reckoning, say it's earlier. The light waits
        /// for the time to catch up, it never goes back; and it's green when the server lets go, to a message's time.</summary>
        [Test]
        public void ALightNeverGoesBack([Values(0.1, 0.3, 0.6, 0.95)] double hitch, [Values(false, true)] bool driver)
        {
            for (double at = 3.2; at > 0.1; at -= 0.13)
            {
                var c = new KartStartClock();
                double server = 3.5;
                double? green = null;
                var lit = KartLight.Off;
                bool hitched = false;
                c.Hear(server);
                for (int i = 1; server > -0.5; i++)
                {
                    server -= 1.0 / 60.0;
                    double dt = 1.0 / 60.0;
                    if (!hitched && server < at)
                    {
                        hitched = true;
                        dt += hitch;
                    }
                    c.Run(dt);
                    Assert.GreaterOrEqual((int)c.Light, (int)lit);
                    lit = c.Light;   // (this frame's picture)
                    if (driver)
                        c.Mine(server);
                    else if (i % 12 == 0)
                        c.Hear(server);
                    Assert.GreaterOrEqual((int)c.Light, (int)lit, "hitch at " + at + ": back at " + server);
                    lit = c.Light;
                    if (lit == KartLight.Green && green == null)
                        green = server;
                }
                Assert.AreEqual(KartLight.Green, lit);
                if (at > hitch + 0.3)
                    Assert.AreEqual(0.0, green!.Value, 0.22, "hitch at " + at + ": green on time");
            }
            var again = new KartStartClock();
            again.Hear(0.4);
            again.Hear(3.5);
            Assert.AreEqual(KartLight.Off, again.Light, "a new grid starts over");
        }

        [Test]
        public void RedYellowGreenEachWithItsSound()
        {
            var seen = new List<KartLight>();
            var heard = new List<string>();
            var last = KartStart.At(3.5);
            seen.Add(last);
            for (double t = 3.5; t > -0.5; t -= 1.0 / 60.0)
            {
                var l = KartStart.At(t);
                if (l == last)
                    continue;
                heard.Add(KartStart.Sound(last, l));
                seen.Add(last = l);
            }
            CollectionAssert.AreEqual(new[] { KartLight.Off, KartLight.Red, KartLight.Yellow, KartLight.Green }, seen);
            CollectionAssert.AreEqual(new[] { "kart_beep", "kart_beep", "kart_go" }, heard);
            Assert.AreEqual("", KartStart.Sound(KartLight.Off, KartLight.Green), "joined in the middle of a race: no go tone");
            Assert.AreEqual(KartLight.Green, KartStart.At(0.0));
        }

        /// <summary>What the colours tell a driver about the start boost (the rules themselves are Godot's).</summary>
        [Test]
        public void TheStartBoostGoesByTheColours()
        {
            for (double press = 3.4; press > 0.0; press -= 0.01)
            {
                bool rocket = press > KartRace.Rocket[0] && press <= KartRace.Rocket[1], flood = press > KartRace.Flood;
                var l = KartStart.At(press);
                if (rocket)
                    Assert.IsTrue(l == KartLight.Yellow || KartStart.At(press - 0.15) == KartLight.Yellow, "a rocket at " + press);
                if (flood)
                    Assert.AreEqual(KartLight.Off, l, "a flood at " + press);
                if (l == KartLight.Yellow && press > 0.15 && press < 1.0)
                    Assert.IsTrue(rocket, "yellow, " + press + " s to go");
                if (l == KartLight.Red)
                    Assert.IsFalse(flood, "red, " + press + " s to go");
            }
        }

        /// <summary>Messages 5 a second, 60 ms late give or take 25 ms: the light never goes back and turns within 50 ms.</summary>
        [Test]
        public void AScreensLightsFollowTheServers()
        {
            var rnd = new Random(5);
            for (int run = 0; run < 200; run++)
            {
                var c = new KartStartClock();
                var mail = new List<(double At, double Says)>();
                for (double t = 0.05 * rnd.NextDouble(); t < 5.0; t += 0.2)
                    if (rnd.NextDouble() > 0.1)
                        mail.Add((t + 0.06 + (rnd.NextDouble() - 0.5) * 0.05, Math.Max(0.0, 3.5 - t)));
                mail.Sort((a, b) => a.At.CompareTo(b.At));
                var last = KartLight.Off;
                var turned = new Dictionary<KartLight, double>();
                for (double now = 0.0; now < 5.0; now += 1.0 / 60.0)
                {
                    c.Run(1.0 / 60.0);
                    while (mail.Count > 0 && mail[0].At <= now)
                    {
                        c.Hear(mail[0].Says - 0.06);
                        mail.RemoveAt(0);
                    }
                    Assert.GreaterOrEqual((int)c.Light, (int)last, "never back");
                    if (c.Light != last)
                        turned[last = c.Light] = now;
                }
                Assert.AreEqual(1.5, turned[KartLight.Red], 0.05);
                Assert.AreEqual(2.5, turned[KartLight.Yellow], 0.05);
                Assert.AreEqual(3.5, turned[KartLight.Green], 0.05);
                c.Hear(3.5);
                Assert.AreEqual(KartLight.Off, c.Light, "another grid");
            }
        }
    }
}
