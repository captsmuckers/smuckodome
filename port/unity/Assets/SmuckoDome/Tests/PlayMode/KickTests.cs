using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Game;
using SmuckoDome.Game.Kick;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>scripts/kick.gd (Game/Kick/KickNet) as kick_lab.gd's two labs, over the net with a listen-server host:
    /// kick: a non-host can't kick; the host kicks Bob, who is told "kicked by the host" and dropped; Bob rejoining is
    /// refused (the ban) and told so; after BAN_TIME he may. votekick: Ann's vote on Cat fails on the no votes; Ann
    /// can't start another (cooldown); Bob's vote on Cat passes with 2 of 3 and Cat is told "vote kicked". Plus need_of
    /// and the pause menu's Kick confirm.</summary>
    public class KickTests
    {
        sealed class Peer : System.IDisposable
        {
            public SessionPeer S = null!;
            public Roster R = null!;
            public void Dispose() => S.Dispose();
        }

        static Peer Join(string name, ushort port)
        {
            var node = SmuckoDome.Net.NetNode.Client("cl_" + name, allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = name };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", port);
            return new Peer { S = cl, R = r };
        }

        static int PidOf(SessionPeer srv, string name)
        {
            foreach (var kv in srv.Roster.Players)
                if (kv.Value.Name == name)
                    return kv.Key;
            return 0;
        }

        [Test]
        public void NeedOfAndConfirm()
        {
            Assert.AreEqual(2, KickNet.NeedOf(2));
            Assert.AreEqual(2, KickNet.NeedOf(3));
            Assert.AreEqual(3, KickNet.NeedOf(4));
            var pm = new SmuckoDome.Game.UI.PauseMenu();
            double now = 10.0;
            pm.Clock = () => now;
            var kicked = new List<int>();
            pm.Kick = pid => kicked.Add(pid);
            pm.KickPressed(5);
            Assert.AreEqual(0, kicked.Count, "the first press only asks \"Sure?\"");
            Assert.IsTrue(pm.Armed(5));
            now += 3.5;
            pm.KickPressed(5);
            Assert.AreEqual(0, kicked.Count, "after 3 s it asks again");
            now += 1.0;
            pm.KickPressed(5);
            Assert.AreEqual(new List<int> { 5 }, kicked, "the second press within 3 s kicks");
        }

        [UnityTest]
        public IEnumerator HostKickAndBan()
        {
            ushort port = LabPort.At(1);
            using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            var k = srv.Session.Kick;
            double now = 1000.0;
            k.Clock = () => now;
            using var ann = Join("Ann", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "Ann registered");
            var bob = Join("Bob", port);
            Peer? bob2 = null, bob3 = null;
            try
            {
                yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 3, 10, "Bob registered");
                int a = PidOf(srv, "Ann"), b = PidOf(srv, "Bob");
                Assert.IsFalse(srv.Roster.IsHost(a), "the listen-server host is the host");
                ann.S.Session.Kick.RequestKick(b);
                for (int i = 0; i < 30; i++) yield return null;
                Assert.IsTrue(srv.Roster.Players.ContainsKey(b), "a non-host can't kick");
                Assert.IsFalse(k.KickBy(b, 1), "nobody kicks the listen-server host");
                srv.Session.Kick.RequestKick(b);   // (the host, from the pause menu)
                int heard = srv.Session.Chat.Relayed;
                for (int i = 0; i < 3; i++) bob.S.Session.Chat.Send("last words " + i);
                yield return NetHandshakeTests.Until(() => !srv.Roster.Players.ContainsKey(b), 10, "Bob is dropped");
                StringAssert.Contains("kicked by the host", bob.R.Rejected, "Bob is told why");
                Assert.AreEqual(heard, srv.Session.Chat.Relayed, "and isn't heard in the second until he's gone");
                bob.Dispose();
                bob2 = Join("bob", port);   // (the ban is by name, any case)
                yield return NetHandshakeTests.Until(() => bob2.R.Rejected != "", 10, "rejoining is refused");
                Assert.AreEqual("You were removed from this server. You can rejoin in 5 minutes.", bob2.R.Rejected);
                Assert.Contains("bob", k.Refused);
                Assert.AreEqual(2, srv.Roster.Players.Count);
                bob2.Dispose();
                bob2 = null;
                now += KickNet.BanTime + 1.0;
                bob3 = Join("Bob", port);
                yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 3, 10, "after the ban Bob may come back");
                Assert.AreEqual("", bob3.R.Rejected);
            }
            finally
            {
                bob.Dispose();
                bob2?.Dispose();
                bob3?.Dispose();
            }
        }

        /// <summary>Bob's game crashed and his body stands about; the host clears it away. That's no ban: he's back at once.</summary>
        [UnityTest]
        public IEnumerator ACrashedPlayersBodyIsClearedAwayWithoutABan()
        {
            ushort port = LabPort.At(3);
            using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            var k = srv.Session.Kick;
            k.HomeOf = pid => pid == 1 ? "" : "198.51.100.7";
            using var bob = Join("Bob", port);
            yield return NetHandshakeTests.Until(() => PidOf(srv, "Bob") != 0 && srv.Session.Wallets.Wallets.Count == 2, 10, "Bob");
            int b = PidOf(srv, "Bob");
            yield return srv.WaitTicks(4.0);
            Assert.Less(srv.Roster.SilentFor(b), 2.5, "he does nothing, but his game is there");
            bob.S.Node.Root.SetActive(false);   // (nothing leaves it any more, and nobody hangs up)
            yield return srv.WaitTicks(4.0);
            Assert.IsTrue(srv.Roster.Players.ContainsKey(b), "his body still stands here");
            Assert.IsTrue(k.KickBy(1, b));
            Assert.AreEqual(0, k.Bans.Count, "nothing is held against him: " + string.Join(" ", k.Bans.Keys));
            yield return NetHandshakeTests.Until(() => !srv.Roster.Players.ContainsKey(b), 10, "cleared away");
            using var again = Join("Bob", port);
            yield return NetHandshakeTests.Until(() => again.R.Rejected != "" || PidOf(srv, "Bob") != 0, 10, "an answer");
            Assert.AreEqual("", again.R.Rejected);
            // awake, he's kicked like anybody
            yield return srv.WaitTicks(0.5);
            Assert.IsTrue(k.KickBy(1, PidOf(srv, "Bob")));
            Assert.IsTrue(k.Bans.ContainsKey("name:bob"));
        }

        [UnityTest]
        public IEnumerator VoteKick()
        {
            ushort port = LabPort.At(2);
            using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            var k = srv.Session.Kick;
            double now = 1000.0;
            k.Clock = () => now;
            using var ann = Join("Ann", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "Ann");
            using var bob = Join("Bob", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 3, 10, "Bob");
            using var cat = Join("Cat", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 4, 10, "Cat");
            int a = PidOf(srv, "Ann"), b = PidOf(srv, "Bob"), c = PidOf(srv, "Cat");
            Assert.AreEqual("Pick someone else to kick.", k.VotekickBy(a, a));
            Assert.AreEqual("The host of this game can't be vote kicked (they're running it).", k.VotekickBy(a, 1));

            // Ann's vote on Cat: Bob and the host say no -> it can't pass any more
            ann.S.Session.Kick.RequestVotekick(c);
            yield return NetHandshakeTests.Until(() => cat.S.Session.Kick.Running && bob.S.Session.Kick.Running && ann.S.Session.Kick.MyVote() == 1, 10, "everyone sees the vote");   // (Ann's own copy too: it raced the others, 2026-12-19)
            Assert.IsFalse(cat.S.Session.Kick.CanVote(), "the target doesn't vote");
            Assert.IsTrue(bob.S.Session.Kick.CanVote());
            Assert.AreEqual(1, ann.S.Session.Kick.MyVote(), "the starter voted yes");
            StringAssert.StartsWith("KICK Cat?  1 / 3 yes (need 2)", bob.S.Session.Kick.HudLine());
            StringAssert.EndsWith("vote in the pause menu", bob.S.Session.Kick.HudLine());
            Assert.AreEqual("A vote kick is already running.", k.VotekickBy(b, a));
            bob.S.Session.Kick.RequestVote(false);
            yield return NetHandshakeTests.Until(() => bob.S.Session.Kick.MyVote() == -1, 10, "Bob's no counted");
            Assert.IsTrue(k.State.Count > 0, "2 of 3 can still say yes");
            srv.Session.Kick.RequestVote(false);
            yield return NetHandshakeTests.Until(() => !ann.S.Session.Kick.Running, 10, "the vote failed");
            Assert.IsTrue(srv.Roster.Players.ContainsKey(c), "Cat stays");
            StringAssert.StartsWith("Wait 90 s", k.VotekickBy(a, c), "Ann's cooldown");

            // Bob's vote on Cat: the host says yes -> 2 of 3, Cat is out
            bob.S.Session.Kick.RequestVotekick(c);
            yield return NetHandshakeTests.Until(() => k.State.Count > 0, 10, "Bob's vote runs");
            srv.Session.Kick.RequestVote(true);
            yield return NetHandshakeTests.Until(() => !srv.Roster.Players.ContainsKey(c), 10, "Cat is vote kicked");
            Assert.AreEqual("You were vote kicked from the server.", cat.R.Rejected);
            Assert.IsTrue(k.Bans.ContainsKey("name:cat"));

            // a vote that runs out of time
            now += KickNet.Cooldown + 1.0;
            k.VoteTime = 0.5;
            Assert.AreEqual("", k.VotekickBy(a, b), "the host and Ann are 2 voters: enough");
            yield return NetHandshakeTests.Until(() => k.State.Count == 0, 10, "it fails when VOTE_TIME runs out (or can't pass)");
            Assert.IsTrue(srv.Roster.Players.ContainsKey(b), "Bob stays");
        }
    }
}
