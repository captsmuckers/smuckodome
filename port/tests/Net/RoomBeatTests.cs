// P4-S-RM-01: a room's side of the room manager protocol (net.gd:165-194, :590-600) -> port/core/Net/RoomBeat.cs.
// Golden: every well-formed heartbeat the real directory.gd saw in golden/roommanager/protocol.json is rebuilt
// byte-for-byte by RoomBeat.Body, and every manager reply is read correctly by RoomBeat.IsClose. Scenarios: the beats
// drive the real (in-process) RoomManager: the room is listed with its players, "Close lobby" reaches the room, and the
// idle exit fires after --idle-exit seconds alone.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.RoomManager;
using Manager = SmuckoDome.Core.RoomManager.RoomManager;

namespace SmuckoDome.Core.Tests.Net
{
    public class RoomBeatTests
    {
        static IEnumerable<string> GoldenBeats()
        {
            foreach (var item in Golden.Items("roommanager", "protocol"))
                foreach (var op in item.In.List("ops"))
                    if (op.Str(0) == "pkt" && GdJson.Parse(op.Str(2)) is GdDict<string, object?> d && GdVar.Str(d.Get("op", "")) == "beat"
                        && d.Count == 9)
                        yield return op.Str(2);
        }

        [Test]
        public void GoldenBeatsRebuildExactly()
        {
            var beats = GoldenBeats().Distinct().ToList();
            Assert.That(beats.Count, Is.GreaterThan(100), "golden heartbeats");
            foreach (var b in beats)
            {
                Assert.IsTrue(RoomBeat.TryParse(b, out int port, out string name, out var names, out string mode, out bool locked, out string ver, out int max), b);
                Assert.AreEqual(b, RoomBeat.Body(port, name, names, mode, locked, ver, max));
            }
        }

        [Test]
        public void GoldenRepliesCloseOnlyOnClose()
        {
            int closes = 0, others = 0;
            foreach (var item in Golden.Items("roommanager", "protocol"))
                foreach (var snap in item.Out.List("snaps"))
                    foreach (var s in snap.List("sent"))
                    {
                        string json = s.Str(1);
                        bool want = ((GdDict<string, object?>)GdJson.Parse(json)!)["op"] as string == "close";
                        Assert.AreEqual(want, RoomBeat.IsClose(json), json);
                        if (want) closes++; else others++;
                    }
            Assert.That(closes, Is.GreaterThan(0));
            Assert.That(others, Is.GreaterThan(0));
            Assert.IsFalse(RoomBeat.IsClose("close"));
            Assert.IsFalse(RoomBeat.IsClose("[\"close\"]"));
            Assert.IsFalse(RoomBeat.IsClose("{\"op\":5}"));
        }

        [Test]
        public void BodyMatchesGodotForTheYard()
        {
            Assert.AreEqual("{\"locked\":false,\"max\":12,\"mode\":\"THE YARD\",\"name\":\"Delta\",\"names\":[\"P1\",\"P2\"],\"op\":\"beat\",\"players\":2,\"port\":7886,\"version\":\"1.2.3\"}",
                RoomBeat.Body(7886, "Delta", new[] { "P1", "P2" }, "", false, "1.2.3"));
            Assert.AreEqual("{\"line\":\"hi \\\"x\\\"\",\"op\":\"log\",\"port\":7861}", RoomBeat.LogBody(7861, "hi \"x\""));
        }

        [Test]
        public void BeatsEveryTwoSecondsFirstOneRightAway()
        {
            var b = new RoomBeat(0, 7860);
            var at = new List<int>();
            for (int i = 0; i < 60 * 7; i++)
                if (b.Tick(1.0 / 60, 1) == RoomBeat.Step.Beat)
                    at.Add(i);
            Assert.AreEqual(4, at.Count, string.Join(",", at));
            Assert.AreEqual(0, at[0]);
            for (int k = 1; k < at.Count; k++)
                Assert.That(at[k] - at[k - 1], Is.InRange(119, 121));
            var none = new RoomBeat(0, 0);
            for (int i = 0; i < 600; i++)
                Assert.AreEqual(RoomBeat.Step.None, none.Tick(1.0 / 60, 0));
        }

        [Test]
        public void IdleExitAfterSecondsAloneOnly()
        {
            var b = new RoomBeat(3, 0);
            // a player keeps it alive; leaving starts the clock; coming back resets it
            for (int i = 0; i < 600; i++)
                Assert.AreEqual(RoomBeat.Step.None, b.Tick(0.1, 1));
            for (int i = 0; i < 25; i++)
                Assert.AreEqual(RoomBeat.Step.None, b.Tick(0.1, 0));
            Assert.AreEqual(RoomBeat.Step.None, b.Tick(0.1, 2));
            Assert.AreEqual(0.0, b.Idle);
            int n = 0;
            while (b.Tick(0.1, 0) != RoomBeat.Step.Quit)
                Assert.That(++n, Is.LessThan(100));
            Assert.AreEqual(29, n);   // the 30th empty 0.1 s step: 30 x 0.1 sums to 3.0000000000000004 > 3 (net.gd:168 uses '>')
            Assert.AreEqual("Nobody here for 3 s. Closing room 'Den'.", RoomBeat.IdleLine(3, "Den"));
            var never = new RoomBeat(0, 0);
            for (int i = 0; i < 10000; i++)
                Assert.AreEqual(RoomBeat.Step.None, never.Tick(1, 0));
        }

        /// <summary>The room's beats against the real manager logic: started by a create, listed with its players and
        /// mode once beating, "Close lobby" answered on the next beat, gone after the room stops.</summary>
        [Test]
        public void AgainstTheManager()
        {
            var procs = new FakeProcesses();
            var m = new Manager(procs, new FakeHost(), new FakeFiles()) { Port = 7860, PortLo = 7861, PortHi = 7862, MaxRooms = 2, IdleExit = 30, RoomExe = "/x/SmuckoDomeServer.x86_64" };
            var sent = new List<(string To, string Json)>();
            m.HandlePacket(new FakePeer("10.0.0.5:40000", sent), "{\"op\":\"create\",\"name\":\"Den\",\"pass\":\"pw\",\"nonce\":\"n1\"}");
            var args = procs.Started.Single().Args;
            int dd = args.IndexOf("--");
            var la = LaunchArgs.Parse(args.Skip(dd + 1));
            Assert.AreEqual(7861, la.Port);
            Assert.AreEqual(7860, la.DirPort);
            Assert.AreEqual(30.0, la.IdleExit);
            var room = new RoomBeat(la.IdleExit, la.DirPort);
            var peer = new FakePeer("127.0.0.1:50001", sent);
            string mode = "";
            var names = new List<string>();
            bool closed = false;
            for (int f = 0; f < 60 * 10 && !closed; f++)
            {
                if (f == 60 * 3) names.AddRange(new[] { "Ann", "Bob" });
                if (f == 60 * 5) mode = "SPRINKLER JUMP";
                if (f == 60 * 7) m.CloseRoom(la.Port);
                if (room.Tick(1.0 / 60, names.Count) == RoomBeat.Step.Beat)
                {
                    int before = sent.Count;
                    m.HandlePacket(peer, RoomBeat.Body(la.Port, la.Room, names, mode, la.Pass != "", "0.30.0"));
                    foreach (var r in sent.Skip(before))
                        closed |= RoomBeat.IsClose(r.Json);
                }
                m.Tick(1.0 / 60);
                if (f == 60 * 6 + 30)
                {
                    var list = m.RoomList().Cast<GdDict<string, object?>>().ToList();
                    Assert.AreEqual(1, list.Count);
                    Assert.AreEqual("Den", list[0]["name"]);
                    Assert.AreEqual(2L, list[0]["players"]);
                    Assert.AreEqual("SPRINKLER JUMP", list[0]["mode"]);
                    Assert.AreEqual(true, list[0]["locked"]);
                    Assert.AreEqual("0.30.0", list[0]["version"]);
                }
            }
            Assert.IsTrue(closed, "the close request rode on a heartbeat reply");
        }
    }
}
