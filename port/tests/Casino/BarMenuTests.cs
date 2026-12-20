// Ordering at LILITH'S by talking (2026-12-20): Core Casino.BarMenu.
using NUnit.Framework;
using SmuckoDome.Core.Casino;

namespace SmuckoDome.Core.Tests.Casino
{
    public class BarMenuTests
    {
        static int Ix(string id) => BarMenu.ById(id);

        [TestCase("A SUDS, please", "suds")]
        [TestCase("can i get a beer", "suds")]
        [TestCase("Pacifico!", "pacifico")]
        [TestCase("bottle of beer for my friend", "pacifico")]
        [TestCase("something bubbly?", "bubbly")]
        [TestCase("Swamp juice. Don't ask.", "swamp")]
        [TestCase("hot sauce shot", "hot")]
        [TestCase("just a shot", "hot")]
        [TestCase("MOON MILK", "moon")]
        [TestCase("I'll have The Grandma", "grandma")]
        [TestCase("grandma's punch", "grandma")]
        [TestCase("water", "water")]
        [TestCase("coffee, black", "coffee")]
        [TestCase("pickle juice", "pickle")]
        [TestCase("a scratch card", "scratch")]
        [TestCase("Coffee... no wait, a beer", "coffee")]   // (the first one named)
        public void Names(string text, string id) => Assert.AreEqual(Ix(id), BarMenu.Match(text), text);

        [TestCase("hello gorgeous")]
        [TestCase("I'm at the hotel")]
        [TestCase("a mojito please")]
        [TestCase("I'll punch you")]
        [TestCase("")]
        public void NamesNothing(string text) => Assert.AreEqual(-1, BarMenu.Match(text), text);

        [Test]
        public void EveryDrinkByItsOwnName()
        {
            Assert.AreEqual(BarRules.Drinks.Length, BarMenu.Aliases.Length);
            for (int i = 0; i < BarRules.Drinks.Length; i++)
            {
                Assert.AreEqual(i, BarMenu.Match(BarRules.Drinks[i].Name), BarRules.Drinks[i].Name);
                Assert.AreEqual(i, BarMenu.ById(BarRules.Drinks[i].Id));
                Assert.AreEqual(i, BarMenu.ById(BarRules.Drinks[i].Name.ToLowerInvariant()));
            }
            Assert.AreEqual(-1, BarMenu.ById(""));
            Assert.AreEqual(-1, BarMenu.ById("mojito"));
        }

        [Test]
        public void Resolve()
        {
            // the brain's drink first, then the words; refuse / none order nothing; "another" re-orders the last one
            Assert.AreEqual(Ix("grandma"), BarMenu.Resolve("the strongest thing", "pour", "grandma", ""));
            Assert.AreEqual(Ix("suds"), BarMenu.Resolve("a suds", "pour", "", ""));
            Assert.AreEqual(Ix("suds"), BarMenu.Resolve("a suds", "wipe_glass", "", ""));
            Assert.AreEqual(Ix("suds"), BarMenu.Resolve("a suds", "pour", "mojito", ""));
            Assert.AreEqual(-1, BarMenu.Resolve("a suds", "refuse", "suds", ""));
            Assert.AreEqual(-1, BarMenu.Resolve("a suds", "none", "", ""));
            Assert.AreEqual(Ix("moon"), BarMenu.Resolve("another one", "slide_drink", "", "moon milk"));
            Assert.AreEqual(Ix("moon"), BarMenu.Resolve("same again", "pour", "", "moon milk"));
            Assert.AreEqual(-1, BarMenu.Resolve("same again", "pour", "", ""));
            Assert.AreEqual(-1, BarMenu.Resolve("nice night", "wipe_glass", "", "suds"));
        }

        [Test]
        public void MenuText()
        {
            StringAssert.Contains("suds (SUDS, 10 chips)", BarMenu.Text());
            StringAssert.Contains("water (WATER, free)", BarMenu.Text());
            var b = BarMenu.BoardLines();
            Assert.AreEqual(BarRules.Drinks.Length, b.Count);
            Assert.AreEqual("SUDS  10", b[0]);
            Assert.AreEqual("WATER  FREE", b[7]);
        }
    }
}
