using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>A test-only message (MessageIds.TestPing = 99) carrying a counter.</summary>
    public sealed class PingMsg : INetMessage
    {
        public int N;
        public void Write(NetWriter w) => w.Int(N);
        public void Read(NetReader r) => N = r.Int();
    }

    /// <summary>A server or client process in a test: its FishNet node, facade and roster.</summary>
    public sealed class TestPeer : IDisposable
    {
        public NetNode Node;
        public FishNetFacade Net => Node.Facade;
        public Roster Roster;

        public TestPeer(NetNode node, Roster roster)
        {
            Node = node;
            Roster = roster;
        }

        public void Dispose()
        {
            Roster.Stop();
            Node.Dispose();
        }
    }

    /// <summary>port/PHASE2.md 4.3 step 2: FishNetFacade + Register / Players / Rejected (net.gd:244-301, :478-485).</summary>
    public class NetHandshakeTests
    {
        public const ushort PingId = MessageIds.TestPing;
        public static ushort Port(int offset) => LabPort.At(10 + offset);

        public static void RegisterAll(INetFacade f)
        {
            Roster.RegisterMessages(f);
            f.Register<PingMsg>(PingId);
        }

        public static TestPeer MakeServer(ushort port, string version = "dev", bool dedicated = true)
        {
            var node = NetNode.Server("srv", port, dedicated, allowMultiple: true);
            RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { Version = version };
            r.StartServer(dedicated, src => node.Facade.AudienceSource = src);
            node.OnTick += () => r.ServerTick(1.0 / NetNode.TickRate);
            Assert.IsTrue(node.StartServer(port), "server start");
            return new TestPeer(node, r);
        }

        public static TestPeer MakeClient(string name, string version = "dev")
        {
            var node = NetNode.Client("cl_" + name, allowMultiple: true);
            RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = name, Version = version };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            return new TestPeer(node, r);
        }

        public static IEnumerator Until(Func<bool> cond, float seconds, string what)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!cond())
            {
                if (Time.realtimeSinceStartup - t0 > seconds)
                    Assert.Fail("timed out waiting for " + what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator RosterArrivesInJoinOrderWithPaletteColours()
        {
            var port = Port(0);
            using var srv = MakeServer(port);
            using var a = MakeClient("Alice");
            using var b = MakeClient("Bob");
            using var b2 = MakeClient("  alice  ");   // a duplicate name, in another case, with spaces
            Assert.AreEqual(60, srv.Node.ConfiguredTickRate);
            a.Node.StartClient("127.0.0.1", port);
            yield return Until(() => srv.Roster.Players.Count == 1, 5, "Alice registered");
            b.Node.StartClient("127.0.0.1", port);
            yield return Until(() => srv.Roster.Players.Count == 2, 5, "Bob registered");
            b2.Node.StartClient("127.0.0.1", port);
            yield return Until(() => srv.Roster.Players.Count == 3, 5, "third registered");
            foreach (var c in new[] { a, b, b2 })
                yield return Until(() => c.Roster.Players.Count == 3, 5, c.Roster.LocalName + " got the roster");

            int pa = a.Net.MyId, pb = b.Net.MyId, pc = b2.Net.MyId;
            Assert.AreNotEqual(0, pa);
            Assert.AreNotEqual(pa, pb);
            CollectionAssert.AreEqual(new List<int> { pa, pb, pc }, srv.Roster.Players.Keys(), "server order");
            foreach (var c in new[] { a, b, b2 })
            {
                var keys = c.Roster.Players.Keys();
                CollectionAssert.AreEqual(new List<int> { pa, pb, pc }, keys, "join order on " + c.Roster.LocalName);
                Assert.AreEqual("Alice", c.Roster.Players[pa].Name);
                Assert.AreEqual("Bob", c.Roster.Players[pb].Name);
                Assert.AreEqual("alice 2", c.Roster.Players[pc].Name, "net.gd:276-280 duplicate rule");
                Assert.AreEqual(Roster.Palette[0], c.Roster.Players[pa].Color);
                Assert.AreEqual(Roster.Palette[1], c.Roster.Players[pb].Color);
                Assert.AreEqual(Roster.Palette[2], c.Roster.Players[pc].Color);
                Assert.IsTrue(c.Roster.IsHost(pa), "first in is the host");
            }
            Assert.IsTrue(a.Roster.IAmHost);
            Assert.IsFalse(b.Roster.IAmHost);

            // The host leaves: Bob (longest here) takes over, and both remaining clients hear it.
            a.Node.Stop();
            yield return Until(() => srv.Roster.Players.Count == 2, 5, "Alice left");
            yield return Until(() => b.Roster.Players.Count == 2 && b2.Roster.Players.Count == 2, 5, "roster after leave");
            Assert.IsTrue(b.Roster.IAmHost, "host moves to the longest-present player");
            Assert.AreEqual(Roster.Palette[1], b.Roster.Players[pb].Color, "colours stay with the player");
        }

        [UnityTest]
        public IEnumerator VersionMismatchIsRejectedAndDisconnected()
        {
            var port = Port(1);
            using var srv = MakeServer(port, version: "0.30.0");
            using var bad = MakeClient("Old", version: "0.29.0");
            using var good = MakeClient("New", version: "0.30.0");
            bool badDropped = false;
            bad.Net.PeerDisconnected += pid => badDropped |= pid == 1;
            bad.Node.StartClient("127.0.0.1", port);
            good.Node.StartClient("127.0.0.1", port);
            yield return Until(() => bad.Roster.Rejected != "", 5, "the refusal");
            StringAssert.Contains("version 0.29.0 but this server runs 0.30.0", bad.Roster.Rejected);
            float t0 = Time.realtimeSinceStartup;
            yield return Until(() => badDropped, 5, "the disconnect");
            float waited = Time.realtimeSinceStartup - t0;
            Assert.Less(waited, 2f);
            yield return Until(() => good.Roster.Players.Count == 1, 5, "the good client registered");
            Assert.AreEqual(1, srv.Roster.Players.Count, "the refused peer never joined");
            Assert.AreEqual(0, bad.Roster.Players.Count, "a refused peer gets no roster");
            Assert.AreEqual("", good.Roster.Rejected);
        }

        [UnityTest]
        public IEnumerator StaleUnreliableOrderedIsDroppedUnderReordering()
        {
            var port = Port(2);
            using var srv = MakeServer(port);
            using var c = MakeClient("Jit");
            // A reordering link: the fake-lag relay with 0 ms base and +-40 ms jitter (0..40 ms each way, per packet).
            var spec = FakeLagSpec.Parse("0,80,0", new GodotRng(12345))!;
            using var proxy = new UdpFakeLagProxy(spec);
            int relay = proxy.Start("127.0.0.1", port);
            Assert.Greater(relay, 0, "relay started");
            var got = new List<int>();
            c.Net.OnClient<PingMsg>(m => got.Add(m.N));
            c.Node.StartClient("127.0.0.1", (ushort)relay);
            yield return Until(() => srv.Roster.Players.Count == 1, 10, "registered through the relay");
            int pid = srv.Roster.Players.Keys()[0];
            int sent = 0;
            Action send = () =>
            {
                if (sent < 240)
                    srv.Net.ToPeer(pid, new PingMsg { N = ++sent }, Delivery.UnreliableOrdered, stream: 3);
            };
            srv.Node.OnTick += send;
            yield return Until(() => sent >= 240, 10, "sending");
            yield return new WaitForSecondsRealtime(0.5f);
            srv.Node.OnTick -= send;
            Debug.Log("PCLAB stale: sent=" + sent + " delivered=" + got.Count + " dropped=" + c.Net.DroppedStale);
            Assert.Greater(c.Net.DroppedStale, 0, "some packets arrived after a newer one and were dropped");
            for (int i = 1; i < got.Count; i++)
                Assert.Greater(got[i], got[i - 1], "never delivered out of order");
            Assert.AreEqual(sent, got.Count + (int)c.Net.DroppedStale, "every packet was delivered or dropped as stale (0 % loss)");
            proxy.Stop();
        }
    }
}
