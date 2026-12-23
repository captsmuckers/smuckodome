using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Modes.NeighborSiege;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>GANG SIEGE (Neighbor Siege till 2026-12-23): its names; the rules' own stay as Godot had them (port/golden).</summary>
    public class GangSiegeTests
    {
        [Test]
        public void NothingOfTheNeighboursIsLeft()
        {
            var m = NeighborSiegeMode.MetaTable;
            Assert.AreEqual("siege", m.Id, "(the id stays: votes, settings and saves know it)");
            Assert.AreEqual("GANG SIEGE", m.Name);
            var all = new List<string>(m.Card.How) { m.Card.Goal, m.Card.Tip, SiegeLooks.Say("NEIGHBOR SIEGE\n\nRED WINS") };
            foreach (var it in R.Shop)
                all.Add(SiegeLooks.Say(it.Name));
            foreach (var it in R.Upgrades)
                all.Add(SiegeLooks.Say(it.Name));
            foreach (var t in all)
                foreach (var w in new[] { "neighbor", "yard", "fence", " hut", "watermelon", "bowling", "wind-up", "brick", "junk", "trash" })
                    StringAssert.DoesNotContain(w, t.ToLowerInvariant());
        }

        [TestCase("BRICK PATCH 2/3\n$25", "STEEL PATCH 2/3\n$25")]
        [TestCase("BOWLING BALL\n$20", "WRECKER\n$20")]
        [TestCase("THE TOILET\n$50", "THE TOILET\n$50")]
        [TestCase("NEED $12", "NEED $12")]
        public void SignsUseTheNewNames(string rules, string shown) => Assert.AreEqual(shown, SiegeLooks.Say(rules));
    }
}
