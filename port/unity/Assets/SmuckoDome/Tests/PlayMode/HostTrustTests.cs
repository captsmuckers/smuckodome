using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Economy;
using SmuckoDome.Game.Feel;
using SmuckoDome.Game.Kick;
using SmuckoDome.Game.Modes;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>What a client says about itself and the host used to believe: its round trip, a new wallet as often as it likes, its name, that it's
    /// a bot, a lab's report, that it only watches the casino, and that it isn't the one who was just kicked.</summary>
    public class HostTrustTests
    {
        static IEnumerator Until(Func<bool> c, string what) => NetHandshakeTests.Until(c, 15, what);

        static SessionPeer Join(string name, ushort port, IModeRegistry? modes = null, Action<Roster>? set = null)
        {
            var node = NetNode.Client("cl_" + name, allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = name };
            set?.Invoke(r);
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            var p = new SessionPeer(node, r, modes);
            node.StartClient("127.0.0.1", port);
            return p;
        }

        static bool In(SessionPeer srv, SessionPeer cl) => cl.Net.MyId != 0 && srv.Roster.Players.ContainsKey(cl.Net.MyId);

        [UnityTest]
        public IEnumerator TheRoundTripIsMeasuredHere()
        {
            ushort port = LabPort.At(1);
            using var srv = SessionPeer.Server(port);
            var rtt = new RttTracker { Period = 0.1 };
            rtt.Attach(srv.Net);
            srv.AfterTick += rtt.ServerTick;
            using var cl = Join("Lag", port);
            cl.Net.Register<ShotPingMsg>(MessageIds.ShotPing);
            cl.Net.Register<ShotPongMsg>(MessageIds.ShotPong);
            int pings = 0;
            cl.Net.OnClient<ShotPingMsg>(m =>
            {
                pings++;
                for (int k = 0; k < 5; k++)   // "that was 2.9 seconds ago", about this ping, about none, and again and again
                {
                    cl.Net.ToServer(new ShotPongMsg { N = m.N, T = m.T - 2.9 }, Delivery.Reliable);
                    cl.Net.ToServer(new ShotPongMsg { N = m.N + 100 + k, T = m.T - 2.9 }, Delivery.Reliable);
                    cl.Net.ToServer(new ShotPongMsg { N = -k, T = m.T - 2.9 }, Delivery.Reliable);
                }
            });
            yield return Until(() => pings >= 15, "pings");
            double got = rtt.Of(cl.Net.MyId);
            Debug.Log("PCLAB forged round trip: " + got.ToString("F3") + " s, " + rtt.Pongs + " answers to " + pings + " pings");
            Assert.Less(got, 0.5, "the host's own clock decides");
            Assert.LessOrEqual(rtt.Pongs, pings + 1, "one answer to each");
            Assert.Greater(rtt.Pongs, 5, "and the real ones count");
            rtt.Dispose();
        }

        /// <summary>The host stood still for two seconds, and the answers to its last pings waited there: nobody's line got longer by it.</summary>
        [Test]
        public void AStallOfTheHostIsNobodysDelay()
        {
            using var srv = SessionPeer.Server(LabPort.At(8));
            double now = 100;
            using var rtt = new RttTracker { Clock = () => now };
            rtt.Attach(srv.Net);
            var pong = typeof(RttTracker).GetMethod("OnPong", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            int n = 0;
            void Ping(double wait)
            {
                now += 0.6;
                rtt.ServerTick();
                n++;
                for (double t = 0; wait < 1 && t + 1.0 / 60 < wait; t += 1.0 / 60) { now += 1.0 / 60; rtt.ServerTick(); wait -= 1.0 / 60; }
                now += wait;
                pong.Invoke(rtt, new object[] { 5, new ShotPongMsg { N = n } });
            }
            for (int i = 0; i < 5; i++) Ping(0.06);
            Assert.AreEqual(0.06, rtt.Of(5), 0.02);
            Ping(2.0);
            Assert.AreEqual(0.06, rtt.Of(5), 0.02, "after the stall");
            for (int i = 0; i < 20; i++) Ping(0.2);
            Assert.AreEqual(0.2, rtt.Of(5), 0.03, "a line that really gets longer counts");
        }

        static int Files(WalletNet w)
        {
            string d = Path.Combine(w.Platform.Root, "wallets" + w.Store.LabTag());
            return Directory.Exists(d) ? Directory.GetFiles(d, "*.json").Length : 0;
        }

        [UnityTest]
        public IEnumerator OneWalletForEachAndItIsOpenOnce()
        {
            ushort port = LabPort.At(2);
            using var srv = SessionPeer.Server(port);
            var W = srv.Session.Wallets;
            using var ann = Join("AnnW", port);
            yield return Until(() => In(srv, ann) && W.Wallets.ContainsKey(ann.Net.MyId) && ann.Session.Wallets.Mine != null, "Ann's wallet");
            int a = ann.Net.MyId;
            string key = W.Wallets[a].Key;
            int files = Files(W);
            for (int i = 0; i < 20; i++)
                ann.Net.ToServer(new WalletHelloMsg { Token = "another_token_of_hers_" + i }, Delivery.Reliable);
            ann.Session.Wallets.RequestBuy("ballcap");
            yield return Until(() => ann.Session.Wallets.Mine!.Owned.Contains("ballcap"), "a cap");
            Assert.AreEqual(key, W.Wallets[a].Key, "still the first");
            Assert.LessOrEqual(Files(W), files + 1, "twenty tokens are not twenty files");

            // the same player again while the old connection hangs: what either buys stays bought
            using var twin = Join("AnnX", port);
            string token = ann.Session.Wallets.LocalToken();
            twin.Session.Wallets.UseToken(token);
            yield return Until(() => In(srv, twin) && W.Wallets.ContainsKey(twin.Net.MyId) && twin.Session.Wallets.Mine != null, "the second one's wallet");
            Assert.AreEqual(key, W.Wallets[twin.Net.MyId].Key);
            W.Wallets[a].W.Coins = 100_000;
            W.ShopDo(twin.Net.MyId, "buy", "hardhat", "");
            Assert.IsTrue(W.Wallets[twin.Net.MyId].W.Owned.Contains("hardhat"), "bought by the second");
            W.ShopDo(a, "wear", "", "head");   // (saves the first one's)
            var disk = W.Store.Load(key);
            Assert.IsTrue(disk.Owned.Contains("ballcap") && disk.Owned.Contains("hardhat"), "both: " + string.Join(" ", disk.Owned));
        }

        /// <summary>The wallet is open on one connection, and the other brings a signed copy that is newer than ours (our file was lost, or put back from
        /// an old backup): the newer counts, for both, once. An older copy, or the same again, changes nothing.</summary>
        [UnityTest]
        public IEnumerator ANewerCopyCountsForBothAndCoinsStayOnce()
        {
            ushort port = LabPort.At(7);
            using var srv = SessionPeer.Server(port);
            var W = srv.Session.Wallets;
            using var one = Join("CopyA", port);
            using var two = Join("CopyB", port);
            yield return Until(() => In(srv, one) && In(srv, two) && W.Wallets.ContainsKey(one.Net.MyId) && W.Wallets.ContainsKey(two.Net.MyId) && one.Session.Wallets.Mine != null, "both in");
            int a = one.Net.MyId, b = two.Net.MyId;
            string token = one.Session.Wallets.LocalToken(), key = W.Wallets[a].Key, sid = W.Store.ServerId();
            GdDict<string, SignedCopy> With(SignedCopy c) => new GdDict<string, SignedCopy> { [sid] = c };
            var w = W.Wallets[a].W;
            w.Coins = 700;
            W.Store.Save(key, w);
            var older = W.Store.SignedCopy(key, w);
            w.Coins = 1000;
            for (int i = 0; i < 5; i++) W.Store.Save(key, w);
            var newest = W.Store.SignedCopy(key, w);

            // the usual way: the same copy as ours, and an older one
            foreach (var c in new[] { newest, older })
            {
                W.Wallets.Remove(b);
                W.Open(b, token, With(c));
                Assert.AreSame(W.Wallets[a].W, W.Wallets[b].W, "one wallet");
                Assert.AreEqual(1000, W.Wallets[b].W.Coins);
            }

            // our file is gone: the first comes back without a copy, the second has it
            W.Wallets.Remove(a);
            W.Wallets.Remove(b);
            File.Delete(Path.Combine(W.Platform.Root, "wallets" + W.Store.LabTag(), key + ".json"));
            W.Open(a, token);
            Assert.AreEqual(WalletRules.StartCoins, W.Wallets[a].W.Coins, "a new one, as far as we know");
            W.ShopDo(a, "buy", "ballcap", "");
            W.Open(b, token, With(newest));
            Assert.AreSame(W.Wallets[a].W, W.Wallets[b].W, "still one wallet");
            Assert.AreEqual(1000, W.Wallets[a].W.Coins, "with what the newer copy says, once");
            yield return Until(() => one.Session.Wallets.Mine!.Coins == 1000, "the first is told");
            W.ShopDo(a, "buy", "ballcap", "");
            W.ShopDo(b, "buy", "hardhat", "");
            var disk = W.Store.Load(key);
            Assert.AreEqual(1000 - 60 - 80, disk.Coins, "both paid out of it");
            Assert.IsTrue(disk.Owned.Contains("ballcap") && disk.Owned.Contains("hardhat"), string.Join(" ", disk.Owned));
        }

        /// <summary>Back after a crash, with the same wallet: the body from before goes at once, not after a minute; two that are both there stay.</summary>
        [UnityTest]
        public IEnumerator WhoeverIsBackAfterACrashIsThereOnce()
        {
            ushort port = LabPort.At(9);
            using var srv = SessionPeer.Server(port);
            var W = srv.Session.Wallets.Wallets;
            using var one = Join("Crash", port);
            yield return Until(() => In(srv, one) && W.ContainsKey(one.Net.MyId), "in");
            using var two = Join("Crash", port);   // (one computer: the same wallet)
            yield return Until(() => In(srv, two) && W.ContainsKey(two.Net.MyId), "in twice");
            yield return srv.WaitTicks(2.0);
            Assert.AreEqual(2, srv.Roster.Players.Count, "both are there");
            int a = one.Net.MyId, b = two.Net.MyId;
            srv.Roster.SilentFor = pid => pid == a ? 10 : 0;   // (now the first one's game is dead)
            using var three = Join("Crash", port);
            yield return Until(() => In(srv, three) && !srv.Roster.Players.ContainsKey(a), "the dead one goes");
            Assert.IsTrue(srv.Roster.Players.ContainsKey(b));
            Assert.AreEqual(0, srv.Session.Kick.Bans.Count);
        }

        [UnityTest]
        public IEnumerator ANameIsOneLineAndNoMarkup()
        {
            ushort port = LabPort.At(3);
            using var srv = SessionPeer.Server(port);
            var log = new List<string>();
            srv.Roster.Logged += log.Add;
            using var big = Join("<size=999>\nB‮ob", port);
            using var plain = Join("  Zoë & Co. ", port);
            yield return Until(() => In(srv, big) && In(srv, plain), "both in");
            string n = srv.Roster.Players[big.Net.MyId].Name;
            Assert.IsTrue(n.IndexOfAny(new[] { '<', '>', '\n', '‮' }) < 0, "its name: " + n);
            Assert.AreEqual("Zoë & Co.", srv.Roster.Players[plain.Net.MyId].Name, "an honest one stays as typed");
            using var emoji = Join("fifteen_letters😀", port);
            yield return Until(() => In(srv, emoji), "in");
            Assert.AreEqual("fifteen_letters", srv.Roster.Players[emoji.Net.MyId].Name, "no half of an emoji");
            srv.Roster.Version = "1.2.3";
            srv.Roster.RoomPass = "sesame";
            using var old = Join("old", port, null, r => { r.LocalName = new string('n', 900); r.Version = "9\n" + new string('v', 900); });
            yield return Until(() => old.Roster.Rejected != "", "the refusal");
            foreach (var l in log)
                Assert.IsTrue(l.Length < 300 && l.IndexOf('\n') < 0, "a line of the log: " + l.Length + " letters");
        }

        [UnityTest]
        public IEnumerator OnlyATestServerBelievesABot()
        {
            ushort port = LabPort.At(4);
            using var srv = SessionPeer.Server(port);
            using var one = Join("One", port, null, r => r.LocalBot = true);
            yield return Until(() => In(srv, one), "in");
            Assert.IsFalse(srv.Roster.Players[one.Net.MyId].Bot, "a player like any other");
            Assert.IsTrue(System.Net.IPAddress.TryParse(srv.Net.AddressOf(one.Net.MyId), out var from) && System.Net.IPAddress.IsLoopback(from),
                "(where a connection comes from can be told, as an address with nothing behind it: KickNet.Home)");
            srv.Roster.AllowBots = true;
            using var two = Join("Two", port, null, r => r.LocalBot = true);
            using var three = Join("Three", port);
            yield return Until(() => In(srv, two) && In(srv, three), "in");
            Assert.IsTrue(srv.Roster.Players[two.Net.MyId].Bot);
            Assert.IsFalse(srv.Roster.Players[three.Net.MyId].Bot);
        }

        [UnityTest]
        public IEnumerator TheCasinoShowsItselfToPlayersOnly()
        {
            ushort port = LabPort.At(5);
            using var srv = SessionPeer.Server(port, true, new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            var y = (LobbyMode)srv.Session.Mode!;
            using var cl = Join("Guest", port, new ModeRegistry());
            using var out_ = HostMessagesTests.Stranger("outside");
            CasinoMsgs.Register(out_.Facade);
            out_.StartClient("127.0.0.1", port);
            yield return Until(() => In(srv, cl) && out_.Facade.MyId != 0 && srv.Session.PlayersByPeer.ContainsKey(cl.Net.MyId) && cl.Session.Mode is LobbyMode, "one in, one only connected");
            Assert.AreEqual("", y.Area!.GoIn(srv.Session.PlayersByPeer[cl.Net.MyId]));
            yield return Until(() => y.Area.Loaded.ContainsKey(cl.Net.MyId), "the guest's casino");
            out_.Facade.ToServer(new CasinoReadyMsg(), Delivery.Reliable);
            var P = (PinballTable)y.Casino!.Tables[PinballTable.Tid];
            var rep = new GdDict<string, object?> { ["seen"] = 1L };
            cl.Net.ToServer(new PinballReq { Op = "s_lab", Args = new List<object?> { "Guest", rep } }, Delivery.Reliable);
            yield return srv.WaitTicks(1.0);
            Assert.IsFalse(y.Area.Loaded.ContainsKey(out_.Facade.MyId), "nobody watches from outside");
            Assert.AreEqual(0, P.LabReports.Count, "no lab, no reports");
            P.LabListen = true;
            cl.Net.ToServer(new PinballReq { Op = "s_lab", Args = new List<object?> { "Guest", rep } }, Delivery.Reliable);
            yield return Until(() => P.LabReports.Count == 1, "a lab's");
        }

        [Test]
        public void HomesOfAddresses()
        {
            Assert.AreEqual("203.0.113.7", KickNet.Home("203.0.113.7"));
            Assert.AreEqual("203.0.113.7", KickNet.Home("::ffff:203.0.113.7"));
            Assert.AreEqual(KickNet.Home("2001:db8:1:2:aaaa::1"), KickNet.Home("2001:db8:1:2:bbbb::9"), "one home, another day");
            Assert.AreNotEqual(KickNet.Home("2001:db8:1:2::1"), KickNet.Home("2001:db8:1:3::1"));
            Assert.AreEqual("172.32.0.1", KickNet.Home("172.32.0.1"));
            Assert.AreEqual("192.169.0.1", KickNet.Home("192.169.0.1"));
            foreach (var none in new[] { "127.0.0.1", "::1", "::ffff:127.0.0.1", "", "somewhere", "10.1.2.3", "172.17.0.1", "172.31.0.9", "192.168.1.20", "::ffff:192.168.1.20", "fd00::5", "fe80::1%3" })
                Assert.AreEqual("", KickNet.Home(none), none);
        }

        [UnityTest]
        public IEnumerator AKickOutlastsAReconnectAndHitsNobodyElse()
        {
            ushort port = LabPort.At(6);
            using var srv = SessionPeer.Server(port, dedicated: false);
            srv.Session.ServerLoadMode("netlab");
            var k = srv.Session.Kick;
            double now = 1000;
            k.Clock = () => now;
            var home = new Dictionary<int, string>();
            string next = "";
            k.HomeOf = pid => home.TryGetValue(pid, out var h) ? h : pid == 1 ? "" : home[pid] = next;   // (whoever comes now lives there)
            var W = srv.Session.Wallets.Wallets;
            var all = new List<SessionPeer>();
            // name: who they say they are; machine: whose computer (its wallet); from: their home. In, or refused?
            IEnumerator Try(string name, string machine, string from, bool ok, string what, string why = "You were removed from this server. You can rejoin in 5 minutes")
            {
                next = from;
                var c = Join(machine, port, null, r => r.LocalName = name);
                all.Add(c);
                int was = k.Refused.Count;
                yield return Until(() => c.Roster.Rejected != "" || (In(srv, c) && W.ContainsKey(c.Net.MyId)), what);
                if (In(srv, c)) home[c.Net.MyId] = from;
                Assert.AreEqual(ok, c.Roster.Rejected == "", what + ": " + c.Roster.Rejected);
                if (!ok)
                {
                    StringAssert.StartsWith(why, c.Roster.Rejected);
                    Assert.AreEqual(was + 1, k.Refused.Count);
                    yield return Until(() => !In(srv, c), what + ": gone");
                }
            }
            IEnumerator Kick(SessionPeer c)
            {
                int pid = c.Net.MyId;
                Assert.IsTrue(k.KickBy(1, pid));
                yield return Until(() => !srv.Roster.Players.ContainsKey(pid), "dropped");
            }
            try
            {
                yield return Try("Rude", "pc1", "198.51.100.1", true, "the first time");
                yield return Try("Ann", "pc2", "198.51.100.2", true, "somebody else");
                yield return Kick(all[0]);
                yield return Try("rude", "pc3", "198.51.100.3", false, "the name");
                yield return Try("Nice", "pc4", "198.51.100.1", false, "the home, another name and computer", "Somebody on your network was removed a moment ago. You can join in 90 seconds.");
                yield return Try("Nice", "pc1", "198.51.100.4", false, "the computer, another name and network");
                yield return Try("Cat", "pc5", "198.51.100.5", true, "a friend from elsewhere");

                // two in one home, one of them kicked: the other may come back when their connection drops
                yield return Try("Sis", "pc6", "198.51.100.6", true, "sister");
                yield return Try("Bro", "pc7", "198.51.100.6", true, "brother");
                yield return Kick(all[all.Count - 1]);
                all[all.Count - 2].Node.Stop();
                yield return Until(() => srv.Roster.Players.Count == 3, "the sister's connection drops");
                yield return Try("Sis", "pc6", "198.51.100.6", true, "the sister again");
                yield return Try("Broseph", "pc7", "198.51.100.6", false, "the brother, renamed");

                // through a tunnel everyone's home is the same nowhere
                yield return Try("Tun", "pc8", "", true, "by tunnel");
                yield return Kick(all[all.Count - 1]);
                yield return Try("Nel", "pc9", "", true, "another by tunnel");

                // the sister was here before and isn't now, and it's the brother who is kicked: she may come all the same
                now += KickNet.BanTime + 1;
                yield return Try("Bro", "pc7", "198.51.100.6", true, "the brother, five minutes later");
                var bro = all[all.Count - 1];
                var sis = all.FindLast(c => c != bro && In(srv, c) && home[c.Net.MyId] == "198.51.100.6")!;
                int sp = sis.Net.MyId;
                sis.Node.Stop();
                yield return Until(() => !srv.Roster.Players.ContainsKey(sp), "the sister goes");
                yield return Kick(bro);
                yield return Try("Sis", "pc6", "198.51.100.6", true, "the sister, a moment after her brother's kick");

                // somebody never seen from the kicked one's home waits a minute and a half, not five
                yield return Try("Rude", "pc1", "198.51.100.1", true, "five minutes later");
                yield return Kick(all[all.Count - 1]);
                now += KickNet.HomeBanTime + 1;
                yield return Try("Mum", "pc10", "198.51.100.1", true, "from the same home, later");
                yield return Try("Rude", "pc11", "198.51.100.9", false, "and the name is still shut", "You were removed from this server. You can rejoin in 4 minutes");
            }
            finally
            {
                foreach (var c in all) c.Dispose();
            }
        }
    }
}
