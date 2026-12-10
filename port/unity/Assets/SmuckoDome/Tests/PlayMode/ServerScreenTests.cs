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
    /// Ports: the VM's LAB range 7865-7869.
    /// </summary>
    public class ServerScreenTests
    {
        /// <summary>Answers list with <see cref="Rooms"/>, create with "starting" twice and then "created" on <see cref="NewPort"/>.</summary>
        sealed class StandInManager : System.IDisposable
        {
            readonly UdpClient _udp;
            public List<GdDict<string, object?>> Rooms = new List<GdDict<string, object?>>();
            public int NewPort = 7869;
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
            const ushort gamePort = 7866;
            using var mgr = new StandInManager(7865);
            using var srv = NetHandshakeTests.MakeServer(gamePort);
            mgr.Rooms.Add(StandInManager.Room("Den", gamePort, 0, false));
            mgr.Rooms.Add(StandInManager.Room("Vault", 7867, 3, true, "SPRINKLER JUMP"));
            var scr = MakeScreen("127.0.0.1:7865");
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
            Assert.AreEqual(("127.0.0.1", 7867, "Ann", "pw"), joins[0]);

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
            using var mgr = new StandInManager(7868);
            var scr = MakeScreen("127.0.0.1:7868");
            scr.RoomBox = "";
            var joins = new List<int>();
            scr.JoinRequested += (ip, port, name, pass) => joins.Add(port);
            yield return Pump(mgr, () => mgr.Got.Count >= 1 && !scr.Browser.Busy, 5, "first list");
            scr.CreateRoom();
            Assert.IsTrue(scr.Creating);
            Assert.AreEqual("Starting server 'Ann's server'...", scr.Status);
            yield return Pump(mgr, () => joins.Count == 1, 5, "created");
            Assert.AreEqual(7869, joins[0]);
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
            scr.AddressBox = "127.0.0.1:7858";   // nobody there
            scr.Refresh();
            float t0 = Time.realtimeSinceStartup;
            while (!scr.Status.StartsWith("No answer") && Time.realtimeSinceStartup - t0 < 9)
                yield return null;
            Assert.AreEqual("No answer from 127.0.0.1, port 7858. Is the address right, the server app running and UDP 7858 open?", scr.Status);
            Object.Destroy(scr.gameObject);
        }
    }
}
