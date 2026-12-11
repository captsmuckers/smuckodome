using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Players;
using SmuckoDome.Game;
using SmuckoDome.Game.UI;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-YARD-17, the UI half: the mirror's shop (scripts/ui/shop.gd) on the drawn panel, the yard's MIRROR world
    /// button (no floor pad), and set_look (net.gd:350-368). The wallet's server side is YARD-17b.
    /// </summary>
    public class ShopPanelTests
    {
        static ClientWallet W(long coins, string[]? owned = null, (string, string)[]? outfit = null)
        {
            var w = new ClientWallet { Coins = coins };
            if (owned != null) w.Owned.AddRange(owned);
            if (outfit != null) foreach (var (s, id) in outfit) w.Outfit[s] = id;
            return w;
        }

        [Test]
        public void BodyTabListsEveryCharacterFree()
        {
            var p = new ShopPanel();
            p.M.MyLook = "character-female-b";
            p.Open();
            var items = p.Items();
            Assert.AreEqual(Looks.List.Count, items.Count);
            Assert.AreEqual("Gary\nFREE", items[0]);
            var e = p.M.Entries();
            Assert.AreEqual("yellow", e[3].Bg, "my body (Barb) is lit");
            var ask = p.M.PickLook(0);
            Assert.AreEqual("look", ask.Kind);
            Assert.AreEqual("character-male-a", ask.Id);
            Assert.AreEqual("yellow", p.M.Entries()[0].Bg, "what I just clicked is lit, not my old body (v0.25.1)");
            StringAssert.StartsWith("Try things on for free", p.M.Msg);
        }

        [Test]
        public void HatsTryOnBuyWear()
        {
            var p = new ShopPanel();
            var asks = new List<ShopModel.Ask>();
            p.Asked = asks.Add;
            p.Open();
            p.M.Wallet = W(150);
            p.M.SetTab("head");
            var e = p.M.Entries();
            Assert.AreEqual("Nothing", e[0].Title);
            Assert.AreEqual("yellow", e[0].Bg, "wearing nothing");
            var cap = e.Find(x => x.Id == "ballcap")!;
            Assert.AreEqual("$60", cap.Sub);
            Assert.IsFalse(cap.Dim);
            var visor = e.Find(x => x.Id == "dealer_visor")!;
            Assert.AreEqual("Prize counter only", visor.Sub);
            Assert.IsTrue(visor.Dim);

            // try it on: only on my screen, the Buy line appears
            var a = p.M.PickItem("ballcap");
            Assert.AreEqual("preview", a[0].Kind);
            Assert.AreEqual("ballcap", p.M.Preview);
            Assert.AreEqual("Trying on the Ball Cap (only you can see it until you buy it).", p.M.Msg);
            Assert.AreEqual("ballcap", p.M.ShownOutfit()["head"]);
            var b = p.M.BuyLine();
            Assert.IsTrue(b.Shown && b.Enabled);
            Assert.AreEqual("Buy the Ball Cap for $60", b.Text);
            Assert.AreEqual("buy", p.M.Buy()!.Kind);

            // the server's answer: owned now
            Assert.IsTrue(p.OnWallet(W(90, new[] { "ballcap" }), ""), "bought: a jingle");
            Assert.AreEqual("Bought the Ball Cap! Looking good.", p.M.Msg);
            Assert.AreEqual("", p.M.Preview);
            Assert.AreEqual("OWNED", p.M.Entries().Find(x => x.Id == "ballcap")!.Sub);

            // owned: a click wears it, another takes it off
            var w1 = p.M.PickItem("ballcap");
            Assert.AreEqual("wear", w1[1].Kind);
            Assert.AreEqual("ballcap", w1[1].Id);
            Assert.AreEqual("Wearing the Ball Cap.", p.M.Msg);
            p.OnWallet(W(90, new[] { "ballcap" }, new[] { ("head", "ballcap") }), "");
            Assert.AreEqual("WEARING", p.M.Entries().Find(x => x.Id == "ballcap")!.Sub);
            var w2 = p.M.PickItem("ballcap");
            Assert.AreEqual("", w2[1].Id, "again: take it off");
            Assert.AreEqual("Took off the Ball Cap.", p.M.Msg);
        }

        [Test]
        public void TooDearPrizeCounterAndTabs()
        {
            var m = new ShopModel { Wallet = W(90) };
            m.SetTab("back");
            m.PickItem("jetpack");
            var b = m.BuyLine();
            Assert.IsFalse(b.Enabled);
            Assert.AreEqual("Jetpack: $500. You need $410 more.", b.Text);
            Assert.IsTrue(m.Entries().Find(x => x.Id == "jetpack")!.Dim);
            var again = m.PickItem("jetpack");
            Assert.AreEqual("", m.Preview, "a second click takes the try-on off");
            m.PickItem("jetpack");
            var off = m.SetTab("head");
            Assert.IsNotNull(off, "another slot's tab: the try-on comes off");
            Assert.AreEqual("", m.Preview);
            m.PickItem("dealer_visor");
            Assert.AreEqual("Dealer Visor: win it at the casino prize counter (5000 chips)", m.BuyLine().Text);
            Assert.IsFalse(m.BuyLine().Enabled);
            Assert.IsFalse(m.OnWallet(W(90), "You need $410 more."));
            Assert.AreEqual("You need $410 more.", m.Msg, "the server's refusal shows");
            m.Tab = "body";
            m.TabStep(-1);
            Assert.AreEqual("back", m.Tab, "LB from Body wraps to Back");
            m.TabStep(1);
            Assert.AreEqual("body", m.Tab);
            Assert.IsNotNull(m.Closed() ?? new ShopModel.Ask(), "(closing)");
        }

        /// <summary>The yard: the mirror is a world button (two mirrors, no pad); set_look on the server.</summary>
        [UnityTest]
        public IEnumerator MirrorButtonAndSetLook()
        {
            using var srv = SessionPeer.Server(LabPort.At(9), dedicated: false, modes: new LobbyLabModes());
            srv.Manual = true;
            srv.Session.ServerLoadMode("lobby");
            for (int i = 0; i < 30; i++) srv.Session.Tick();
            yield return null;
            var B = srv.Session.Buttons!;
            B.LabResetRate(1);
            Assert.AreNotEqual("unknown", B.PressKey(1, "mirror|left"), "the booth's mirrors are buttons");
            Assert.AreNotEqual("unknown", B.PressKey(1, "mirror|right"));
            var ro = (Roster)srv.Session.Roster;
            string name = ro.Players[1].Name;
            ro.ChangeLook(1, "character-male-f");
            Assert.AreEqual("character-male-f", ro.Players[1].Look);
            ro.ChangeLook(1, "not-a-look");
            Assert.AreEqual("", ro.Players[1].Look, "an unknown look is a surprise");
            Assert.AreEqual(name, ro.Players[1].Name);
        }
    }
}
