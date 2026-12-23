using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Modes.Bumper;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>WRECKING BALL SUMO (Yoga Ball Sumo till 2026-12-23): its words; the rules' own stay as Godot had them (port/golden).</summary>
    public class WreckingBallTests
    {
        [Test]
        public void NothingOfTheGymIsLeft()
        {
            var m = BumperMode.MetaTable;
            Assert.AreEqual("bumper", m.Id, "(the id stays: votes, settings and saves know it)");
            Assert.AreEqual("WRECKING BALL SUMO", m.Name);
            foreach (var t in new List<string>(m.Card.How) { m.Card.Goal, m.Card.Tip })
                foreach (var w in new[] { "yoga", "sprinkler", "pie", "lawn", "patio", "pool", "arena" })
                    StringAssert.DoesNotContain(w, t.ToLowerInvariant().Replace("a new arena every round", ""));
            foreach (var n in BumperMode.BotNames)
                CollectionAssert.DoesNotContain(new[] { "Pilates", "Zumba", "Lunge", "Stretch", "Doughnut" }, n);
        }

        [TestCase("ROUND 2  ·  POOL COVER", "ROUND 2  ·  CRANE PLATE")]
        [TestCase("ROUND 1  ·  PATIO DECK", "ROUND 1  ·  LOADING DECK")]
        [TestCase("Arenas: TRAMPOLINE, POOL COVER, PATIO DECK", "Arenas: SPRING BED, CRANE PLATE, LOADING DECK")]
        [TestCase("SPRINKLER!", "SWEEPER!")]
        [TestCase("NET DOWN!", "FENCE DOWN!")]
        [TestCase("TRAMPOLINE: OFF  ·  2 LEFT", "TRAMPOLINE: OFF  ·  2 LEFT")]
        [TestCase("THE EDGE IS GOING!", "THE EDGE IS GOING!")]
        public void CallsUseTheNewWords(string rules, string shown) => Assert.AreEqual(shown, SumoLooks.Say(rules));
    }
}
