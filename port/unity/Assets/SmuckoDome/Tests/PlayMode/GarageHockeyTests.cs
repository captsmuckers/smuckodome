using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Modes.DrivewayHockey;
using SmuckoDome.Modes.DrivewayHockey;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>GARAGE HOCKEY (Driveway Hockey till 2026-12-23): its words; the rules' own stay as Godot had them (port/golden).</summary>
    public class GarageHockeyTests
    {
        [Test]
        public void NothingOfTheDrivewayIsLeft()
        {
            var m = DrivewayHockeyMode.MetaTable;
            Assert.AreEqual("driveway_hockey", m.Id, "(the id stays: votes, settings and saves know it)");
            Assert.AreEqual("GARAGE HOCKEY", m.Name);
            foreach (var t in new List<string>(m.Card.How) { m.Card.Goal, m.Card.Tip })
                foreach (var w in new[] { "driveway", "soup", " can ", " can:", "gary", " bin ", "coloured garage", "beep" })
                    StringAssert.DoesNotContain(w, t.ToLowerInvariant());
        }

        [TestCase("BEEP BEEP!", "")]
        [TestCase("HONK!", "")]
        [TestCase("Gary backed into Mick", "Mick got run over")]
        [TestCase("Gary ran over Gary ran over", "Gary ran over got run over")]
        [TestCase("GOAL for RED! (Gary)   1 - 0", "GOAL for RED! (Gary)   1 - 0")]
        [TestCase("OUT!", "OUT!")]
        public void CallsUseTheNewWords(string rules, string shown) => Assert.AreEqual(shown, HockeyLooks.Say(rules));

        /// <summary>The engine starts well before the rules' warning, the full beams come with it; none of them is the bit that tints a body, nor in what a body starts with.</summary>
        [Test]
        public void TheCarSaysSoEarly()
        {
            Assert.AreEqual(HockeyLooks.CarParked, HockeyLooks.CarStage("park_n", HockeyRules.CarFirst));
            Assert.AreEqual(HockeyLooks.CarWakes, HockeyLooks.CarStage("park_s", HockeyLooks.WakesAt - 0.1));
            Assert.AreEqual(HockeyLooks.CarWarns, HockeyLooks.CarStage("warn", HockeyRules.CarWarn));
            Assert.AreEqual(HockeyLooks.CarGoes, HockeyLooks.CarStage("go", -1.0));
            Assert.Greater(HockeyLooks.WakesAt, HockeyRules.CarWarn + 2.0);
            Assert.AreEqual(0, (HockeyLooks.CarWakes | HockeyLooks.CarWarns | HockeyLooks.CarGoes) & (100 | 1));
        }
    }
}
