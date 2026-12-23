using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Modes.DrivewayAvalanche;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>JUNKYARD HILL (Driveway Avalanche till 2026-12-23): its things by their new names, nothing of the driveway left in what's read.</summary>
    public class JunkyardHillTests
    {
        [TestCase("STRIKE! Mick bowled over 3 climbers with one BIN", "STRIKE! Mick bowled over 3 climbers with one OIL DRUM")]
        [TestCase("STRIKE! Mick bowled over 2 climbers with one BEACH BALL", "STRIKE! Mick bowled over 2 climbers with one BUOY")]
        [TestCase("STRIKE! BIN bowled over 2 climbers with one GRILL", "STRIKE! BIN bowled over 2 climbers with one ENGINE BLOCK")]
        [TestCase("STRIKE! Mick bowled over 2 climbers with one TYRE", "STRIKE! Mick bowled over 2 climbers with one TYRE")]
        [TestCase("TAG! Dolly got BIN at the top!", "TAG! Dolly got BIN at the top!")]
        [TestCase("Mick SHOVED BIN back down!", "Mick SHOVED BIN back down!")]
        public void CallsUseTheNewNames(string rules, string shown) => Assert.AreEqual(shown, JunkLooks.Say(rules));

        [Test]
        public void NothingSuburbanIsLeft()
        {
            var m = DrivewayAvalancheMode.MetaTable;
            Assert.AreEqual("driveway_avalanche", m.Id, "(the id stays: votes, settings and saves know it)");
            Assert.AreEqual("JUNKYARD HILL", m.Name);
            var all = new List<string>(m.Card.How) { m.Card.Goal, m.Card.Tip };
            foreach (var t in all)
                foreach (var w in new[] { "driveway", "beach", "grill", "garage", "hedge", "fence", " bin" })
                    StringAssert.DoesNotContain(w, t.ToLowerInvariant());
        }
    }
}
