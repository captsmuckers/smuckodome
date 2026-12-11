using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-S-RM-03: the Server screen against a room manager on 127.0.0.1 (a stand-in speaking directory.gd's protocol:
    /// the manager logic itself is not in the game build; port/tests/RoomManager/BrowserClientTests runs BrowserClient
    /// against the real one). The list shows 2 lobbies, JOIN picks the lobby's port (and a real FishNet server there
    /// accepts the player), a locked lobby needs the password, START A SERVER joins the port the manager answers.
    /// Ports: LabPort +5..+9.
    /// </summary>
    public class ServerScreenTests
    {
        /// <summary>Answers list with <see cref="Rooms"/>, create with "starting" twice and then "created" on <see cref="NewPort"/>.</summary>
        sealed class StandInManager : System.IDisposable
        {
            readonly UdpClient _udp;
            public List<GdDict<string, object?>> Rooms = new List<GdDict<string, object?>>();
            public int NewPort = LabPort.At(9);
            public readonly List<string> Got = new List<string>();
            int _creates;

            public StandInManager(int port) => _udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));

            public static GdDict<string, object?> Room(string name, int port, int players, bool locked, string mode = "THE YARD") =>
                new GdDict<string, object?> { ["name"] = name, ["port"] = (long)port, ["players"] = (long)players, ["max"] = 12L, ["mode"] = mode, ["locked"] = locked, ["version"] = "dev" };

            public void Poll()
            {
                while (_udp.Available > 0)
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    string text = Encoding.UTF8.GetString(_udp.Receive(ref from));
                    Got.Add(text);
                    var msg = (GdDict<string, object?>)GdJson.Parse(text)!;
                    GdDict<string, object?> reply;
                    if ((string)msg["op"]! == "list")
                    {
                        var l = new List<object?>();
                        foreach (var r in Rooms)
                            l.Add(r);
                        reply = new GdDict<string, object?> { ["op"] = "rooms", ["rooms"] = l, ["full"] = false, ["content"] = new GdDict<string, object?> { ["version"] = "dev" } };
                    }
                    else
                        reply = ++_creates < 3
                            ? new GdDict<string, object?> { ["op"] = "starting" }
                            : new GdDict<string, object?> { ["op"] = "created", ["port"] = (long)NewPort, ["name"] = msg["name"] };
                    reply["proto"] = 1L;
                    var b = Encoding.UTF8.GetBytes(GdJson.Stringify(reply));
                    _udp.Send(b, b.Length, from);
                }
            }

            public void Dispose() => _udp.Dispose();
        }

        static ServerScreen MakeScreen(string address)
        {
            var go = new GameObject("menu");
            var s = go.AddComponent<ServerScreen>();
            s.SaveSettings = false;
            s.PlayerName = "Ann";
            s.AddressBox = address;
            return s;
        }

        static IEnumerator Pump(StandInManager m, System.Func<bool> until, float secs, string what)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!until())
            {
                m.Poll();
                if (Time.realtimeSinceStartup - t0 > secs)
                    Assert.Fail("timed out waiting for " + what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ListShowsTwoRoomsAndJoinPicksThePort()
        {
            ushort gamePort = LabPort.At(6);
            using var mgr = new StandInManager(LabPort.At(5));
            using var srv = NetHandshakeTests.MakeServer(gamePort);
            mgr.Rooms.Add(StandInManager.Room("Den", gamePort, 0, false));
            mgr.Rooms.Add(StandInManager.Room("Vault", LabPort.At(7), 3, true, "SPRINKLER JUMP"));
            var scr = MakeScreen($"127.0.0.1:{LabPort.At(5)}");
            var joins = new List<(string Ip, int Port, string Name, string Pass)>();
            scr.JoinRequested += (ip, port, name, pass) => joins.Add((ip, port, name, pass));
            // (the screen refreshes by itself as soon as an address is in the box)
            yield return Pump(mgr, () => scr.Rooms.Count == 2, 5, "the list");
            Assert.AreEqual("Den", scr.Rooms[0].Name);
            Assert.AreEqual("Vault", scr.Rooms[1].Name);
            Assert.AreEqual("0/12 players  ·  hanging out in the yard", ServerList.SubLine(scr.Rooms[0], scr.Version));
            Assert.AreEqual("3/12 players  ·  playing Sprinkler Jump", ServerList.SubLine(scr.Rooms[1], scr.Version));
            Assert.AreEqual("SERVERS (2)", ServerList.Heading(scr.Rooms.Count));

            scr.JoinRoom(scr.Rooms[1]);
            Assert.AreEqual(0, joins.Count, "locked without a password");
            StringAssert.Contains("'Vault' is locked", scr.Status);
            scr.PassBox = "pw";
            scr.JoinRoom(scr.Rooms[1]);
            Assert.AreEqual(("127.0.0.1", (int)LabPort.At(7), "Ann", "pw"), joins[0]);

            scr.PassBox = "";
            scr.JoinRoom(scr.Rooms[0]);
            Assert.AreEqual(("127.0.0.1", (int)gamePort, "Ann", ""), joins[1]);
            // the picked port is a real game server: the player gets in under the screen's name
            using var c = NetHandshakeTests.MakeClient(joins[1].Name);
            c.Node.StartClient(joins[1].Ip, (ushort)joins[1].Port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1, 5, "joined the picked lobby");
            Assert.AreEqual("Ann", srv.Roster.Players[srv.Roster.Players.Keys()[0]].Name);
            Object.Destroy(scr.gameObject);
        }

        [UnityTest]
        public IEnumerator StartAServerJoinsTheNewPort()
        {
            using var mgr = new StandInManager(LabPort.At(8));
            var scr = MakeScreen($"127.0.0.1:{LabPort.At(8)}");
            scr.RoomBox = "";
            var joins = new List<int>();
            scr.JoinRequested += (ip, port, name, pass) => joins.Add(port);
            yield return Pump(mgr, () => mgr.Got.Count >= 1 && !scr.Browser.Busy, 5, "first list");
            scr.CreateRoom();
            Assert.IsTrue(scr.Creating);
            Assert.AreEqual("Starting server 'Ann's server'...", scr.Status);
            yield return Pump(mgr, () => joins.Count == 1, 5, "created");
            Assert.AreEqual(LabPort.At(9), joins[0]);
            Assert.IsFalse(scr.Creating);
            Assert.That(mgr.Got.FindAll(g => g.Contains("\"create\"")).Count, Is.GreaterThanOrEqualTo(3), "create repeats until answered");
            Assert.AreEqual(1, new HashSet<string>(mgr.Got.FindAll(g => g.Contains("\"create\""))).Count, "same nonce every time");
            Object.Destroy(scr.gameObject);
        }

        [UnityTest]
        public IEnumerator NoManagerSaysSo()
        {
            var scr = MakeScreen("");
            scr.Refresh();
            Assert.AreEqual("Type the address first.", scr.Status);
            scr.AddressBox = $"127.0.0.1:{LabPort.At(18)}";   // nobody there
            scr.Refresh();
            float t0 = Time.realtimeSinceStartup;
            while (!scr.Status.StartsWith("No answer") && Time.realtimeSinceStartup - t0 < 9)
                yield return null;
            Assert.AreEqual($"No answer from 127.0.0.1, port {LabPort.At(18)}. Is the address right, the server app running and UDP {LabPort.At(18)} open?", scr.Status);
            Object.Destroy(scr.gameObject);
        }
    }
}
