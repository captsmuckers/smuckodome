using NUnit.Framework;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Modes.LunchWars;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-LW-36 (model), lunch_ui.gd 747-812 / 2038-2066: the SNACK SHACK's cells, prices, what you can buy,
    /// the wallet and key lines, the pad's rows and columns, and buy / sell as _s_act.</summary>
    public class LunchShopTests
    {
        [Test]
        public void Layout()
        {
            var m = new LunchShopModel();
            Assert.AreEqual(LunchItems.Order.Length, m.Cells.Count, "every item (7 + 6 + 6)");
            Assert.AreEqual((0, 0), LunchShopModel.Rc(0));
            Assert.AreEqual((0, 6), LunchShopModel.Rc(6));
            Assert.AreEqual((1, 0), LunchShopModel.Rc(7));
            Assert.AreEqual((2, 5), LunchShopModel.Rc(18));
            Assert.AreEqual((2, 0), LunchShopModel.Rc(99), "past the end: the last row's first");
            Assert.AreEqual(7, LunchShopModel.CellAt(1, 0));
            Assert.AreEqual(12, LunchShopModel.CellAt(1, 9), "the column clamps to the row (6 long)");
            Assert.AreEqual(6, LunchShopModel.CellAt(0, 6));
            for (int i = 0; i < m.Cells.Count; i++)
                Assert.AreEqual(i, LunchShopModel.CellAt(LunchShopModel.Rc(i).Row, LunchShopModel.Rc(i).Col));
            Assert.AreEqual((4, LunchItems.Idx("helmet")), LunchShopModel.Buy("helmet"));
            Assert.AreEqual((5, 2), LunchShopModel.Sell(2));
        }

        [Test]
        public void Prices()
        {
            // a recipe: an item made of parts; holding a part takes it off the price
            string recipe = "", part = "";
            foreach (var key in LunchItems.Order)
                if (LunchItems.Items[key].Parts.Length > 0) { recipe = key; part = LunchItems.Items[key].Parts[0]; break; }
            Assume.That(recipe != "", "a recipe item");
            var cs = new LunchCs { Me = new LunchCsMe { W = 120, Home = 1 } };
            var kid = new LunchCsKid { H = 0 };
            kid.It[0] = LunchItems.Idx(part) + 1;
            cs.Kids[5] = kid;
            var m = new LunchShopModel();
            m.Refresh(cs, 5, false);
            LunchShopModel.Cell C(string k) => m.Cells.Find(c => c.Key == k)!;
            Assert.AreEqual("$120", m.Wallet);
            Assert.IsTrue(C(part).Owned, "a tick on what you hold");
            Assert.IsFalse(C(recipe).Owned);
            Assert.Less(C(recipe).Price, (long)LunchItems.Total(recipe), "holding " + part + " takes it off " + recipe + "'s price");
            foreach (var c in m.Cells)
                Assert.AreEqual(c.Price <= 120, c.Afford, c.Key + ": affordable = enough money, at home");
            Assert.AreEqual("[LMB] BUY   ·   [RMB] ON YOUR SLOT: SELL   ·   [Esc] / [P] CLOSE", m.Foot);
            // away from your yard: nothing to buy, and the wallet says so
            cs.Me.Home = 0;
            m.Refresh(cs, 5, true);
            Assert.AreEqual("$120   ·   HOME ONLY", m.Wallet);
            Assert.IsTrue(m.Cells.TrueForAll(c => !c.Afford));
            StringAssert.StartsWith("[D-PAD] PICK   ·   [R3] BUY", m.Foot);
            m.Pad = LunchItems.Order.Length + 1;
            m.Refresh(cs, 5, true);
            StringAssert.Contains("[R3] SELL", m.Foot, "on your own slots the pad sells");
        }
    }
}
