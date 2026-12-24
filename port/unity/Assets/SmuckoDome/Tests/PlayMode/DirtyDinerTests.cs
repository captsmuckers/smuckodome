using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Modes.CookoutLine;
using SmuckoDome.Game.Modes;
using SmuckoDome.Modes.CookoutLine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>DIRTY DINER (Cookout Line till 2026-12-23): its names and words; the rules keep Godot's (port/golden).</summary>
    public class DirtyDinerTests
    {
        static List<string> Words(ModeMeta m) => new List<string>(m.Card.How) { m.Name, m.Card.Goal, m.Card.Tip };

        [Test]
        public void NothingOfTheCookoutIsLeft()
        {
            var m = CookoutLineMode.MetaTable;
            Assert.AreEqual("cookout_line", m.Id, "(the id stays: votes, settings and saves know it)");
            Assert.AreEqual("DIRTY DINER", m.Name);
            var all = Words(m);
            foreach (var tier in CookRules.Tiers)
                foreach (var o in tier)
                    all.Add(DinerLooks.Say("RED: " + o.Name + ", perfect! (+2)"));
            foreach (var t in all)
                foreach (var w in new[] { "cookout", "yard", "hoa", "block party", "picnic", "salad days", "window", "order board" })
                    StringAssert.DoesNotContain(w, t.ToLowerInvariant());
        }

        [TestCase("RED: BACKYARD, perfect! (+2)  Mick", "RED +2  Mick")]
        [TestCase("BLUE: THE HOA, sloppy! (+1)  THE HOA", "BLUE +1, sloppy  THE HOA")]
        [TestCase("BLUE window: REJECTED, BURNT!", "BLUE hatch: REJECTED, BURNT!")]
        [TestCase("RED: PLAIN, perfect! (+2)", "RED +2")]
        [TestCase("RED: PLAIN, perfect! (+2)  Mick  STOLEN from BLUE!", "RED +2  Mick  STOLEN from BLUE!")]
        [TestCase("RED's tower went over! (BACKYARD)", "RED's tower went over! (BACKYARD)")]
        public void DinerCalls(string rules, string shown) => Assert.AreEqual(shown, DinerLooks.Say(rules));
    }
}
