// P4-S-RM-02: the game's room-manager client (scripts/browser.gd) -> port/core/Net/BrowserClient.cs, in process against
// the real RoomManager logic (fake processes, as RoomManagerScenarioTests): list, create, refused create, retries over a
// lossy link, the give-up messages; and once over real loopback UDP (an OS-picked port: no lab range needed).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NUnit.Framework;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Platform;
using SmuckoDome.Core.RoomManager;
using Manager = SmuckoDome.Core.RoomManager.RoomManager;

namespace SmuckoDome.Core.Tests.RoomManager
{
    public class BrowserClientTests
    {
        sealed class Clock : IClock
        {
            public long Ms = 123456;
            public double UnixNow() => 1_800_000_000;
            public long TicksMsec() => Ms;
            public int TimeZoneBiasMinutes() => 0;
        }

        /// <summary>A socket wired straight into the manager: each send is one packet from "10.0.0.5:40000"; the
        /// manager's answers land in the inbox. DropSends &gt; 0 loses that many requests first.</summary>
        sealed class Wire : IBrowserSocket
        {
            readonly Manager _m;
            public readonly Queue<string> Inbox = new Queue<string>();
            public readonly List<string> Sent = new List<string>();
            public int DropSends;
            public bool Dead;
            public bool Disposed;

            public Wire(Manager m) => _m = m;

            public void Send(string json)
            {
                Sent.Add(json);
                if (Dead)
                    return;
                if (DropSends > 0)
                {
                    DropSends--;
                    return;
                }
                var answers = new List<(string, string)>();
                _m.HandlePacket(new FakePeer("10.0.0.5:40000", answers), json);
                foreach (var a in answers)
                    Inbox.Enqueue(a.Item2);
            }

            public bool TryReceive(out string text)
            {
                if (Inbox.Count > 0)
                {
                    text = Inbox.Dequeue();
                    return true;
                }
                text = "";
                return false;
            }

            public void Dispose() => Disposed = true;
        }

        FakeProcesses _procs = null!;
        Manager _m = null!;
        Wire _wire = null!;
        BrowserClient _b = null!;
        List<List<RoomInfo>> _lists = null!;
        List<(int Port, string Name)> _created = null!;
        List<string> _errors = null!;

        [SetUp]
        public void Fresh()
        {
            _procs = new FakeProcesses();
            _m = new Manager(_procs, new FakeHost(), new FakeFiles())
            {
                Port = 7870, PortLo = 7871, PortHi = 7872, MaxRooms = 2, IdleExit = 300, RoomExe = "/srv/build/SmuckoDomeServer.x86_64",
                ContentVersion = "0.31.0",
            };
            _m.ContentInfo["version"] = "0.31.0";
            _wire = new Wire(_m);
            _b = new BrowserClient(new Clock(), a => a == "smucko.example" ? "10.0.0.9" : a == "nowhere" ? "" : a, (ip, port) => _wire, seed: 7);
            _lists = new List<List<RoomInfo>>();
            _created = new List<(int, string)>();
            _errors = new List<string>();
            _b.RoomsListed += _lists.Add;
            _b.Created += (p, n) => _created.Add((p, n));
            _b.Error += _errors.Add;
        }

        void Run(double secs, Action? each = null)
        {
            for (double t = 0; t < secs; t += 1.0 / 60)
            {
                _b.Tick(1.0 / 60);
                _m.Tick(1.0 / 60);
                each?.Invoke();
            }
        }

        /// <summary>The room process the manager started beats (what RoomBeatNode sends from the Unity room).</summary>
        void BeatAll(int players = 0, string mode = "")
        {
            foreach (var s in _procs.Started.Where(s => _procs.Running.Contains(s.Pid)))
            {
                var a = LaunchArgs.Parse(s.Args.Skip(s.Args.IndexOf("--") + 1));
                var names = Enumerable.Range(1, players).Select(i => "P" + i).ToList();
                _m.HandlePacket(new FakePeer("127.0.0.1:50001", new List<(string, string)>()), RoomBeat.Body(a.Port, a.Room, names, mode, a.Pass != "", "0.31.0"));
            }
        }

        [Test]
        public void ListEmptyThenTwoRoomsInNaturalOrder()
        {
            Assert.IsTrue(_b.Open("smucko.example", 7870));
            Assert.AreEqual("10.0.0.9", _b.Ip);
            _b.List();
            Assert.IsTrue(_b.Busy);
            Run(0.1);
            Assert.IsFalse(_b.Busy);
            Assert.AreEqual(1, _lists.Count);
            Assert.AreEqual(0, _lists[0].Count);
            Assert.AreEqual("0.31.0", _b.Info["version"]);
            Assert.IsFalse(_b.Full);

            _m.HandlePacket(new FakePeer("10.0.0.6:1", new List<(string, string)>()), "{\"op\":\"create\",\"name\":\"Room 10\",\"pass\":\"\",\"nonce\":\"a\"}");
            _m.HandlePacket(new FakePeer("10.0.0.6:1", new List<(string, string)>()), "{\"op\":\"create\",\"name\":\"room 9\",\"pass\":\"pw\",\"nonce\":\"b\"}");
            BeatAll(3, "SPRINKLER JUMP");
            _b.List();
            Run(0.1);
            var l = _lists.Last();
            CollectionAssert.AreEqual(new[] { "room 9", "Room 10" }, l.Select(r => r.Name).ToArray());
            Assert.AreEqual(7872, l[0].Port);
            Assert.AreEqual(7871, l[1].Port);
            Assert.IsTrue(l[0].Locked);
            Assert.IsFalse(l[1].Locked);
            Assert.AreEqual(3, l[0].Players);
            Assert.AreEqual(12, l[0].Max);
            Assert.AreEqual("SPRINKLER JUMP", l[0].Mode);
            Assert.AreEqual("0.31.0", l[0].Version);
            Assert.IsTrue(_b.Full, "max rooms 2");
            Assert.AreEqual(0, _errors.Count);
        }

        [Test]
        public void CreateRetriesUntilTheRoomBeatsThenJoinsItsPort()
        {
            Assert.IsTrue(_b.Open("127.0.0.1", 7870));
            _b.Create("Den", "pw");
            Run(1.0);
            Assert.AreEqual(1, _procs.Started.Count, "retries with the same nonce start one room");
            Assert.IsTrue(_b.Busy, "still starting");
            Assert.That(_wire.Sent.Count, Is.InRange(2, 3), "a retry every 0.5 s");
            Assert.AreEqual(1, _wire.Sent.Distinct().Count(), "the same request each time");
            var args = _procs.Started[0].Args;
            CollectionAssert.IsSubsetOf(new[] { "--server", "--port=7871", "--room=Den", "--dir-port=7870", "--pass=pw", "--idle-exit=300" }, args);
            BeatAll();
            Run(0.6);
            Assert.AreEqual(new[] { (7871, "Den") }, _created.ToArray());
            Assert.IsFalse(_b.Busy);
            Assert.AreEqual(0, _errors.Count);
        }

        [Test]
        public void RefusedCreates()
        {
            Assert.IsTrue(_b.Open("127.0.0.1", 7870));
            _b.Create("Den", "");
            Run(0.1);
            BeatAll();
            Run(0.6);
            _b.Create("den", "");
            Run(0.1);
            Assert.AreEqual("There's already a server called 'den'.", _errors.Last());
            _b.Create("Two", "");
            Run(0.1);
            BeatAll();
            Run(0.6);
            _b.Create("Three", "");
            Run(0.1);
            Assert.AreEqual("No room for another server right now (2 running). Join one instead.", _errors.Last());
            _procs.FailNext = true;
            _m.MaxRooms = 3;
            _m.PortHi = 7873;
            _b.Create("Four", "");
            Run(0.1);
            Assert.AreEqual("Could not start the server.", _errors.Last());
            Assert.AreEqual(2, _created.Count);
            Assert.IsFalse(_b.Busy);
        }

        [Test]
        public void LossyLinkStillLists()
        {
            Assert.IsTrue(_b.Open("127.0.0.1", 7870));
            _wire.DropSends = 3;
            _b.List();
            Run(1.4);
            Assert.AreEqual(0, _lists.Count, "three lost requests: 0, 0.5, 1.0 s");
            Run(0.2);
            Assert.AreEqual(1, _lists.Count, "the fourth (1.5 s) gets through");
        }

        [Test]
        public void GiveUpMessages()
        {
            Assert.IsFalse(_b.Open("nowhere", 7870));
            Assert.AreEqual("Can't find the address 'nowhere'.", _errors.Last());
            Assert.IsTrue(_b.Open(" smucko.example ", 7870));
            _wire.Dead = true;
            _b.List();
            Run(5.9);
            Assert.AreEqual(1, _errors.Count);
            Run(0.2);
            Assert.AreEqual("No answer from smucko.example (10.0.0.9), port 7870. Is the address right, the server app running and UDP 7870 open?", _errors.Last());
            _b.Create("Late", "");
            Run(34.9);
            Assert.AreEqual(2, _errors.Count);
            Run(0.2);
            Assert.AreEqual("The server didn't start in time.", _errors.Last());
            var b2 = new BrowserClient(new Clock(), a => a, (ip, p) => null);
            string err = "";
            b2.Error += e => err = e;
            Assert.IsFalse(b2.Open("10.1.1.1", 7870));
            Assert.AreEqual("Can't reach 10.1.1.1:7870.", err);
        }

        [Test]
        public void IgnoresJunkAndUnaskedReplies()
        {
            Assert.IsTrue(_b.Open("127.0.0.1", 7870));
            _wire.Inbox.Enqueue("not json");
            _wire.Inbox.Enqueue("{\"op\":\"created\",\"port\":7871,\"name\":\"x\"}");   // (no create in flight)
            _b.List();
            Run(0.1);
            Assert.AreEqual(1, _lists.Count);
            Assert.AreEqual(0, _created.Count);
            Assert.AreEqual(0, _errors.Count);
        }

        /// <summary>Over real loopback UDP: the manager logic behind a socket on a port the OS picks, the client's
        /// UdpBrowserSocket, a list and a create answered.</summary>
        [Test]
        public void RealUdpLoopback()
        {
            using var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            int port = ((IPEndPoint)server.Client.LocalEndPoint!).Port;
            var b = BrowserClient.Udp(new Clock());
            var lists = new List<List<RoomInfo>>();
            var created = new List<int>();
            var errors = new List<string>();
            b.RoomsListed += lists.Add;
            b.Created += (p, n) => created.Add(p);
            b.Error += errors.Add;
            Assert.IsTrue(b.Open("127.0.0.1", port));
            void Pump(double secs)
            {
                var until = DateTime.UtcNow.AddSeconds(secs);
                while (DateTime.UtcNow < until)
                {
                    b.Tick(0.01);
                    _m.Tick(0.01);
                    while (server.Available > 0)
                    {
                        var from = new IPEndPoint(IPAddress.Any, 0);
                        var data = server.Receive(ref from);
                        _m.HandlePacket(new UdpReply(server, from), Encoding.UTF8.GetString(data));
                    }
                    System.Threading.Thread.Sleep(10);
                }
            }
            b.List();
            Pump(0.5);
            Assert.AreEqual(1, lists.Count, string.Join("; ", errors));
            b.Create("Loop", "");
            Pump(0.3);
            BeatAll();
            Pump(0.8);
            CollectionAssert.AreEqual(new[] { 7871 }, created);
            b.Dispose();
        }

        sealed class UdpReply : IUdpPeer
        {
            readonly UdpClient _s;
            readonly IPEndPoint _to;
            public UdpReply(UdpClient s, IPEndPoint to) { _s = s; _to = to; }
            public string Ip => _to.Address.ToString();
            public void Send(string json)
            {
                var d = Encoding.UTF8.GetBytes(json);
                _s.Send(d, d.Length, _to);
            }
        }
    }
}
