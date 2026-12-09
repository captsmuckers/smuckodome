// scripts/fake_lag.gd:89-152 Proxy -> port/core/Net/FakeLagProxy.cs (FakeLagRelayQueue, UdpFakeLagProxy), and
// game.gd:675-684 -> HostInputLag. The spec's draws themselves are golden-tested in FakeLagSpecTests; here: the
// relay draws in the GDScript's order (lost, then one_way only if kept), flushes in queue order, and a real
// loopback relay delays and drops. Plus main.gd:285-291 _parse_args -> LaunchArgs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Net
{
    public class FakeLagProxyTests
    {
        [Test]
        public void RelayDrawOrderMatchesTheGdscript()
        {
            foreach (var spec in new[] { "120,25,2", "60,10,30", "0,40,0", "200,0,50" })
            {
                var q = new FakeLagRelayQueue(FakeLagSpec.Parse(spec, new GodotRng(77))!);
                var twin = FakeLagSpec.Parse(spec, new GodotRng(77))!;
                var expectUp = new List<double>();
                var expectDown = new List<double>();
                double now = 0;
                for (int i = 0; i < 300; i++)
                {
                    now += 0.004;
                    bool up = i % 3 != 0;
                    var pkt = new[] { (byte)i };
                    if (up) q.FromClient(pkt, now); else q.FromServer(pkt, now);
                    if (!twin.Lost())
                        (up ? expectUp : expectDown).Add(now + twin.OneWay());
                }
                Assert.AreEqual(expectUp.Count, q.Up.Count, spec);
                Assert.AreEqual(expectDown.Count, q.Down.Count, spec);
                for (int i = 0; i < expectUp.Count; i++)
                    Assert.AreEqual(expectUp[i], q.Up[i].Due, 1e-12);
                Assert.AreEqual(twin.Rng.State, q.Lag.Rng.State, "same number of draws");
            }
        }

        [Test]
        public void FlushSendsDueInQueueOrderAndKeepsTheRest()
        {
            var q = new List<(double Due, byte[] Pkt)> { (0.3, new byte[] { 1 }), (0.1, new byte[] { 2 }), (0.5, new byte[] { 3 }), (0.2, new byte[] { 4 }) };
            var sent = new List<byte>();
            FakeLagRelayQueue.Flush(q, 0.25, p => sent.Add(p[0]));
            CollectionAssert.AreEqual(new byte[] { 2, 4 }, sent, "a later packet with a shorter delay overtakes (jitter reorders)");
            Assert.AreEqual(2, q.Count);
            Assert.AreEqual(0.3, q[0].Due);
            Assert.AreEqual(0.5, q[1].Due);
        }

        [Test]
        public void HostInputLagIsARoundTrip()
        {
            var lag = FakeLagSpec.Parse("100,0,0", new GodotRng(1))!;
            var h = new HostInputLag(lag);
            Assert.AreEqual("Fake lag on (host: your input is delayed by the round trip): 100 ms, +-0 ms jitter, 0.0% loss", HostInputLag.LogLine(lag));
            var f = new InputFrame { Seq = 1, Move = new Vector2(1, 0) };
            Assert.IsFalse(h.Pass(f, 0.0, out _), "nothing has arrived yet");
            f.Seq = 2;
            Assert.IsFalse(h.Pass(f, 0.05, out _));
            f.Seq = 3;
            Assert.IsTrue(h.Pass(f, 0.1, out var got), "two legs of 50 ms: the first input arrives at 0.1 s");
            Assert.AreEqual(1u, got.Seq);
            f.Seq = 4;
            Assert.IsTrue(h.Pass(f, 0.2, out got));
            Assert.AreEqual(3u, got.Seq, "the newest arrived one wins (Line.pop)");
        }

        [Test]
        public void LoopbackRelayDelaysBothWays()
        {
            using var echo = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            int echoPort = ((IPEndPoint)echo.Client.LocalEndPoint!).Port;
            Assert.That(echoPort, Is.Not.InRange(9960, 9980));
            using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,0,0", new GodotRng(3))!);
            int pport = proxy.Start("127.0.0.1", echoPort);
            Assert.That(pport, Is.GreaterThan(0));
            using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            client.Client.ReceiveTimeout = 2000;
            echo.Client.ReceiveTimeout = 2000;
            var sw = Stopwatch.StartNew();
            client.Send(new byte[] { 42, 7 }, 2, new IPEndPoint(IPAddress.Loopback, pport));
            var from = new IPEndPoint(IPAddress.Any, 0);
            var got = echo.Receive(ref from);
            double up = sw.Elapsed.TotalMilliseconds;
            CollectionAssert.AreEqual(new byte[] { 42, 7 }, got);
            echo.Send(got, got.Length, from);
            var back = client.Receive(ref from);
            double rtt = sw.Elapsed.TotalMilliseconds;
            CollectionAssert.AreEqual(new byte[] { 42, 7 }, back);
            Assert.That(up, Is.GreaterThanOrEqualTo(29.0), "one way = half of 60 ms");
            Assert.That(rtt, Is.GreaterThanOrEqualTo(59.0));
            Assert.That(rtt, Is.LessThan(1500.0));
            proxy.Stop();
            Assert.AreEqual(pport, proxy.Port);
        }

        [Test]
        public void LoopbackRelayDropsEverythingAtFullLoss()
        {
            using var echo = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            int echoPort = ((IPEndPoint)echo.Client.LocalEndPoint!).Port;
            using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("1,0,100", new GodotRng(3))!);
            int pport = proxy.Start("127.0.0.1", echoPort);
            using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            for (int i = 0; i < 5; i++)
                client.Send(new byte[] { (byte)i }, 1, new IPEndPoint(IPAddress.Loopback, pport));
            echo.Client.ReceiveTimeout = 300;
            var from = new IPEndPoint(IPAddress.Any, 0);
            Assert.Throws<SocketException>(() => echo.Receive(ref from));
        }

        // ---- main.gd:285-291 _parse_args and the flags the server scripts pass

        [Test]
        public void ParsesTheRoomManagersCommandLine()
        {
            // directory.gd:290-296, as a Unity player would see it
            var argv = new[] { "SmuckoDome.x86_64", "--headless", "--", "--patch=run/c.pck", "--server", "--port=9963", "--room=Friday Night",
                "--idle-exit=300", "--dir-port=9960", "--pass=a=b" };
            var a = LaunchArgs.Parse(LaunchArgs.UserArgs(argv));
            Assert.IsTrue(a.Server);
            Assert.AreEqual(9963, a.Port);
            Assert.AreEqual("Friday Night", a.Room);
            Assert.AreEqual(300.0, a.IdleExit);
            Assert.AreEqual(9960, a.DirPort);
            Assert.AreEqual("a=b", a.Pass, "split at the first '=' only");
            Assert.IsTrue(a.PatchArg);
            Assert.IsFalse(a.Has("headless"), "engine arguments before -- are not user arguments");
            Assert.AreEqual("lobby", a.StartMode);
        }

        [Test]
        public void ParsesWithoutDoubleDashAndKeepsTheLastRepeat()
        {
            var a = LaunchArgs.Parse(LaunchArgs.UserArgs(new[] { "game", "-batchmode", "--host", "--name=Ann", "--name=Bo", "--fake-lag=120,25,2", "--x=" }));
            Assert.IsTrue(a.Host);
            Assert.AreEqual("Bo", a.Name);
            Assert.AreEqual("120,25,2", a.FakeLag);
            Assert.AreEqual("", a.Str("x"));
            Assert.AreEqual(LaunchArgs.DefaultPort, a.Port);
            Assert.AreEqual("true", a.Str("host"));
            Assert.AreEqual(1, a.Int("host", 0));
            Assert.IsFalse(a.Has("batchmode"), "single-dash Unity flags are ignored");
            Assert.AreEqual(12, LaunchArgs.Parse(new[] { "--port=12abc" }).Port);
        }
    }
}
