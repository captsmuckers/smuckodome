// P4-S-RM-03 pure part: the Server screen's list rules (menu.gd:620-806) -> port/core/Net/ServerList.cs.
using NUnit.Framework;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Core.Tests.Net
{
    public class ServerListTests
    {
        [TestCase("smucko.example", "smucko.example", 9960)]
        [TestCase("  10.0.0.5:7860 ", "10.0.0.5", 7860)]
        [TestCase("host:abc", "host", 9960)]
        [TestCase("[::1]:7861", "::1", 7861)]
        [TestCase("[fe80::1]", "fe80::1", 9960)]
        [TestCase("fe80::1", "fe80::1", 9960)]
        [TestCase("", "", 9960)]
        public void AddressBox(string box, string host, int port)
        {
            Assert.AreEqual(host, ServerList.HostText(box));
            Assert.AreEqual(port, ServerList.PortNum(box));
        }

        static RoomInfo R(int players, int max = 12, string mode = "THE YARD", string ver = "0.31.0", bool locked = false) =>
            new RoomInfo { Name = "Den", Port = 7861, Players = players, Max = max, Mode = mode, Version = ver, Locked = locked };

        [Test]
        public void CardText()
        {
            Assert.AreEqual("2/12 players  ·  hanging out in the yard", ServerList.SubLine(R(2), "0.31.0"));
            Assert.AreEqual("0/12 players  ·  hanging out in the yard", ServerList.SubLine(R(0, mode: "LOBBY"), "0.31.0"));
            Assert.AreEqual("3/12 players  ·  playing Sprinkler Jump", ServerList.SubLine(R(3, mode: "SPRINKLER JUMP"), "0.31.0"));
            Assert.AreEqual("1/12 players  ·  ", ServerList.SubLine(R(1, mode: ""), "0.31.0"));
            Assert.AreEqual("1/12 players  ·  older version, finishing up", ServerList.SubLine(R(1, ver: "0.30.0"), "0.31.0"));
            Assert.AreEqual("JOIN", ServerList.JoinLabel(R(11)));
            Assert.AreEqual("FULL", ServerList.JoinLabel(R(12)));
            Assert.IsTrue(ServerList.CanJoin(R(11), "0.31.0"));
            Assert.IsFalse(ServerList.CanJoin(R(12), "0.31.0"));
            Assert.IsFalse(ServerList.CanJoin(R(1, ver: "0.30.0"), "0.31.0"), "an older lobby can't be joined");
            Assert.IsTrue(ServerList.CanJoin(R(1, ver: "0.30.0"), "dev"), "dev joins anything");
            Assert.IsTrue(ServerList.CanJoin(R(1, ver: "dev"), "0.31.0"));
            Assert.IsTrue(ServerList.CanJoin(R(1, ver: ""), "0.31.0"));
        }

        [Test]
        public void JoinAndCreateChecks()
        {
            Assert.AreEqual("'Den' is locked. Type its password in the Password box, then Join.", ServerList.JoinRefusal(R(1, locked: true), ""));
            Assert.AreEqual("", ServerList.JoinRefusal(R(1, locked: true), "pw"));
            Assert.AreEqual("", ServerList.JoinRefusal(R(1), ""));
            Assert.AreEqual("Ann's server", ServerList.NewRoomName("  ", " Ann "));
            Assert.AreEqual("Den", ServerList.NewRoomName(" Den ", "Ann"));
            Assert.AreEqual("SERVERS", ServerList.Heading(0));
            Assert.AreEqual("SERVERS (2)", ServerList.Heading(2));
        }
    }
}
