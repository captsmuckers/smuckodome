using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-S-RM-01 engine side: a dedicated room (FishNet server + Roster) with RoomBeatNode, against a stand-in manager
    /// socket on 127.0.0.1 (the real manager logic is checked against these exact bodies in port/tests/Net/RoomBeatTests).
    /// The room beats with its players, forwards log lines, quits on {"op":"close"} and after --idle-exit alone.
    /// Ports: LabPort +0..+9.
    /// </summary>
    public class RoomBeatTests
    {
        sealed class FakeManager : System.IDisposable
        {
            public readonly UdpClient Udp;
            public IPEndPoint? Room;
            public readonly List<string> Got = new List<string>();

            public FakeManager(int port) => Udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));

            public void Poll()
            {
                while (Udp.Available > 0)
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    var b = Udp.Receive(ref from);
                    Room = from;
                    Got.Add(Encoding.UTF8.GetString(b));
                }
            }

            public void Reply(string json)
            {
                var b = Encoding.UTF8.GetBytes(json);
                Udp.Send(b, b.Length, Room);
            }

            public List<string> Beats()
            {
                var o = new List<string>();
                foreach (var g in Got)
                    if (g.Contains("\"op\":\"beat\""))
                        o.Add(g);
                return o;
            }

            public void Dispose() => Udp.Dispose();
        }

        static LaunchArgs Args(int port, int dirPort, int idle, string pass = "") =>
            LaunchArgs.Parse(new[] { "--no-patch", "--server", "--port=" + port, "--room=Den", "--idle-exit=" + idle, "--dir-port=" + dirPort, "--pass=" + pass });

        [UnityTest]
        public IEnumerator BeatsWithPlayersAndClosesOnRequest()
        {
            ushort port = LabPort.At(1);
            using var mgr = new FakeManager(LabPort.At(0));
            using var srv = NetHandshakeTests.MakeServer(port);
            var a = Args(port, LabPort.At(0), 0, "pw");
            srv.Roster.RoomName = a.Room;
            srv.Roster.RoomPass = a.Pass;
            string quit = "";
            string mode = "";
            using var room = new RoomBeatNode(a, port, srv.Roster, "0.31.0", () => mode, why => quit = why);
            Assert.IsTrue(room.Active);
            using var c = NetHandshakeTests.MakeClient("Ann");
            c.Roster.LocalPass = "pw";
            float t0 = Time.realtimeSinceStartup;
            bool joined = false;
            while (Time.realtimeSinceStartup - t0 < 8 && mgr.Beats().Count < 4)
            {
                room.Tick(Time.unscaledDeltaTime);
                mgr.Poll();
                if (!joined && mgr.Beats().Count >= 1)
                {
                    joined = true;
                    c.Node.StartClient("127.0.0.1", port);
                }
                if (srv.Roster.Players.Count == 1)
                    mode = "SPRINKLER JUMP";
                yield return null;
            }
            var beats = mgr.Beats();
            Assert.GreaterOrEqual(beats.Count, 4, "a beat right away, then every 2 s");
            Assert.IsTrue(RoomBeat.TryParse(beats[0], out int p0, out string n0, out var names0, out string m0, out bool l0, out string v0, out int max0));
            Assert.AreEqual(LabPort.At(1), p0);
            Assert.AreEqual("Den", n0);
            Assert.AreEqual(0, names0.Count);
            Assert.AreEqual("THE YARD", m0);
            Assert.IsTrue(l0, "a password makes it locked");
            Assert.AreEqual("0.31.0", v0);
            Assert.AreEqual(12, max0);
            Assert.IsTrue(RoomBeat.TryParse(beats[beats.Count - 1], out _, out _, out var names, out string m, out _, out _, out _));
            CollectionAssert.AreEqual(new[] { "Ann" }, names);
            Assert.AreEqual("SPRINKLER JUMP", m);
            Assert.IsTrue(mgr.Got.Exists(g => g.Contains("\"op\":\"log\"") && g.Contains("Ann joined (peer")), "log lines reach the manager");
            Assert.AreEqual("", quit);

            mgr.Reply("{\"op\":\"close\",\"proto\":1}");
            t0 = Time.realtimeSinceStartup;
            while (quit == "" && Time.realtimeSinceStartup - t0 < 3)
            {
                room.Tick(Time.unscaledDeltaTime);
                yield return null;
            }
            Assert.AreEqual(RoomBeat.ClosedLine, quit);
            Assert.IsFalse(room.Active);
        }

        [UnityTest]
        public IEnumerator IdleExitWhenNobodyComes()
        {
            ushort port = LabPort.At(3);
            using var mgr = new FakeManager(LabPort.At(2));
            using var srv = NetHandshakeTests.MakeServer(port);
            var a = Args(port, LabPort.At(2), 1);
            srv.Roster.RoomName = a.Room;
            string quit = "";
            using var room = new RoomBeatNode(a, port, srv.Roster, "dev", () => "", why => quit = why);
            float t0 = Time.realtimeSinceStartup;
            while (quit == "" && Time.realtimeSinceStartup - t0 < 4)
            {
                room.Tick(Time.unscaledDeltaTime);
                mgr.Poll();
                yield return null;
            }
            float took = Time.realtimeSinceStartup - t0;
            Assert.AreEqual("Nobody here for 1 s. Closing room 'Den'.", quit);
            Assert.That(took, Is.InRange(0.9f, 2f));
            Assert.IsFalse(RoomBeat.TryParse(mgr.Beats()[0], out _, out _, out _, out _, out bool locked, out _, out _) && locked, "no password: unlocked");
        }

        [UnityTest]
        public IEnumerator NoManagerNoIdleIsInactive()
        {
            using var srv = NetHandshakeTests.MakeServer(LabPort.At(4));
            using var room = new RoomBeatNode(LaunchArgs.Parse(new[] { "--server", $"--port={LabPort.At(4)}" }), LabPort.At(4), srv.Roster, "dev", () => "", _ => Assert.Fail("quit"));
            Assert.IsFalse(room.Active);
            for (int i = 0; i < 30; i++)
            {
                room.Tick(0.5);
                yield return null;
            }
            Assert.AreEqual(0, room.Sent);
        }

        [Test]
        public void BuildInfoReadsVersionTxt()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "smucko_bi_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                Assert.AreEqual("dev", BuildInfo.Read(dir));
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "version.txt"), " 0.31.0 \nmore\n");
                Assert.AreEqual("0.31.0", BuildInfo.Read(dir));
                Assert.AreEqual("dev", BuildInfo.Read(""));
                Assert.AreEqual("dev", BuildInfo.Version, "the editor is dev");
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }
    }
}
