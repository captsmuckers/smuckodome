using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using SmuckoDome.Game.Economy;
using SmuckoDome.Game.Platform;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Every test's wallets, tokens and server secrets go to a temp folder, one per peer (never the real
    /// persistent data, never a key in the repo).</summary>
    [SetUpFixture]
    public class WalletTempFolder
    {
        public static string Root = "";

        [OneTimeSetUp]
        public void Make()
        {
            Root = Path.Combine(Path.GetTempPath(), "sd_wallets_" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            SmuckoDome.Game.Entities.Lilith.Strict = true;   // (an unknown action throws in every test: Lilith.CheckAction)
            WalletNet.PlatformFactory = name => new UnityPlatform(Path.Combine(Root, name), new string[0]);
        }

        [OneTimeTearDown]
        public void Clean()
        {
            try { Directory.Delete(Root, true); } catch (IOException) { }
        }
    }

    /// <summary>
    /// P4-YARD-17b, Smuckbucks over the network (net.gd:602-730). ShopLab is lobby.gd:557-624 --lab=shop, step for step
    /// with Godot's asserts (buy, a refusal, take off, re-wear, a game's pay 90 + 30 win + 10 shame + 10 played = 140,
    /// the file reloaded, the wallet restored from the player's signed copy, an edited copy refused for a fresh
    /// wallet). Reconnect: a real client gets its wallet, leaves and joins again with the same token; then the
    /// server loses the file and the client's backup brings it back over the wire.
    /// </summary>
    public class WalletNetTests
    {
        [UnityTest]
        public IEnumerator ShopLab()
        {
            using var srv = SessionPeer.Server(LabPort.At(10), dedicated: false, modes: new LobbyLabModes());
            srv.Manual = true;
            var W = srv.Session.Wallets;
            yield return null;
            Assert.IsTrue(W.Wallets.ContainsKey(1), "the host has a wallet");
            var e = W.Wallets[1];
            var ro = srv.Roster;
            string Head() => ro.Players[1].Outfit.TryGetValue("head", out var h) ? h : "";
            var m = new Dictionary<string, object>();

            e.W.Coins = 150;
            e.W.Owned.Clear();
            e.W.Outfit = new GdDict<string, string>();
            W.ShopDo(1, "buy", "ballcap", "");
            m["after_buy"] = e.W.Coins;
            m["wearing"] = Head();
            m["client_coins"] = W.Mine!.Coins;
            W.ShopDo(1, "buy", "jetpack", "");
            m["after_refused"] = e.W.Coins;
            m["refused_msg"] = W.Mine.Msg;
            W.ShopDo(1, "wear", "", "head");
            m["after_takeoff"] = Head();
            W.ShopDo(1, "wear", "tophat", "head");
            W.ShopDo(1, "wear", "ballcap", "head");
            m["rewear"] = Head();
            W.PayRound(new List<Award> { new Award(1, "Winner", "win"), new Award(1, "Most damage", "shame") });
            m["after_round"] = e.W.Coins;
            m["last_pay"] = W.LastPay[1];
            var back = W.Store.Load(e.Key);
            m["reloaded"] = back.Coins;
            m["reloaded_owned"] = string.Join(",", back.Owned);

            // the server loses the wallet: the player's signed copy brings it back
            string file = Path.Combine(W.Platform.Root, "wallets" + W.Store.LabTag(), e.Key + ".json");
            Assert.IsTrue(File.Exists(file), file);
            File.Delete(file);
            W.Wallets.Remove(1);
            W.Open(1, W.LocalToken(), W.MyCopies());
            m["restored_coins"] = W.Wallets[1].W.Coins;
            m["restored_owned"] = string.Join(",", W.Wallets[1].W.Owned);

            // a copy someone edited (coins bumped) is refused: a fresh wallet instead
            var copies = W.MyCopies();
            var sid = W.Store.ServerId();
            var c = copies[sid];
            copies[sid] = new SignedCopy { Server = c.Server, Sig = c.Sig, Data = c.Data.Replace("\"coins\":140", "\"coins\":9999") };
            Assert.AreNotEqual(c.Data, copies[sid].Data, "the forged copy differs");
            File.Delete(file);
            W.Wallets.Remove(1);
            W.Open(1, W.LocalToken(), copies);
            m["tampered_coins"] = W.Wallets[1].W.Coins;
            m["tampered_owned"] = string.Join(",", W.Wallets[1].W.Owned);
            var parts = new List<string>();
            foreach (var kv in m) parts.Add(kv.Key + "=" + kv.Value);
            Debug.Log("PCLAB shop " + string.Join(" ", parts));

            Assert.AreEqual(90L, m["after_buy"]);
            Assert.AreEqual("ballcap", m["wearing"], "a bought item is worn");
            Assert.AreEqual(90L, m["client_coins"], "my own copy (the host's client side)");
            Assert.AreEqual(90L, m["after_refused"]);
            Assert.AreNotEqual("", m["refused_msg"], "the refusal says why");
            Assert.AreEqual("", m["after_takeoff"]);
            Assert.AreEqual("ballcap", m["rewear"], "a hat you don't own is refused; yours goes back on");
            Assert.AreEqual(140L, m["after_round"], "90 + 10 played + 30 win + 10 shame");
            Assert.AreEqual(50L, m["last_pay"]);
            Assert.AreEqual(140L, m["reloaded"]);
            Assert.AreEqual("ballcap", m["reloaded_owned"]);
            Assert.AreEqual(140L, m["restored_coins"]);
            Assert.AreEqual("ballcap", m["restored_owned"]);
            Assert.AreEqual(WalletRules.StartCoins, m["tampered_coins"]);
            Assert.AreEqual("", m["tampered_owned"]);
        }

        static int ClientPid(SessionPeer srv)
        {
            foreach (var kv in srv.Roster.Players)
                if (kv.Key != 1) return kv.Key;
            return 0;
        }

        [UnityTest]
        public IEnumerator ReconnectKeepsTheWallet()
        {
            var port = LabPort.At(11);
            using var srv = SessionPeer.Server(port, dedicated: true);
            var W = srv.Session.Wallets;
            long coins;
            {
                using var cl = SessionPeer.Client("Ann");
                cl.Node.StartClient("127.0.0.1", port);
                yield return cl.UntilTicks(() => cl.Session.Wallets.Mine != null, 5, "the wallet arrives");
                Assert.AreEqual(WalletRules.StartCoins, cl.Session.Wallets.Mine!.Coins, "a new player's wallet");
                int pid = ClientPid(srv);
                Assert.IsTrue(W.Wallets.ContainsKey(pid));
                cl.Session.Wallets.RequestBuy("ballcap");
                yield return cl.UntilTicks(() => cl.Session.Wallets.Mine!.Owned.Contains("ballcap"), 3, "the cap bought over the wire");
                coins = cl.Session.Wallets.Mine.Coins;
                Assert.AreEqual(90L, coins);
                Assert.AreEqual("ballcap", srv.Roster.Players[pid].Outfit["head"]);
                Assert.AreEqual(1, cl.Session.Wallets.MyCopies().Count, "the client kept the signed copy");
            }
            yield return srv.UntilTicks(() => srv.Roster.Players.Count == 0, 5, "Ann left");
            Assert.AreEqual(0, W.Wallets.Count, "the wallet left with her (it's on disk)");
            {
                using var cl = SessionPeer.Client("Ann");   // (same folder: the same token)
                cl.Node.StartClient("127.0.0.1", port);
                yield return cl.UntilTicks(() => cl.Session.Wallets.Mine != null, 5, "the wallet again");
                Assert.AreEqual(coins, cl.Session.Wallets.Mine!.Coins, "rejoining keeps the coins");
                CollectionAssert.AreEqual(new[] { "ballcap" }, cl.Session.Wallets.Mine.Owned);
                // the server loses every wallet file: the next join restores from Ann's backup
                foreach (var f in Directory.GetFiles(Path.Combine(W.Platform.Root, "wallets" + W.Store.LabTag())))
                    File.Delete(f);
            }
            yield return srv.UntilTicks(() => srv.Roster.Players.Count == 0, 5, "Ann left again");
            {
                using var cl = SessionPeer.Client("Ann");
                cl.Node.StartClient("127.0.0.1", port);
                yield return cl.UntilTicks(() => cl.Session.Wallets.Mine != null, 5, "the restored wallet");
                Debug.Log("PCLAB wallet_reconnect coins " + cl.Session.Wallets.Mine!.Coins + " owned " + string.Join(",", cl.Session.Wallets.Mine.Owned));
                Assert.AreEqual(coins, cl.Session.Wallets.Mine.Coins, "restored from the client's signed copy");
                CollectionAssert.AreEqual(new[] { "ballcap" }, cl.Session.Wallets.Mine.Owned);
            }
        }
    }
}
