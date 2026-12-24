using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Modes.PatioPanic;
using SmuckoDome.Modes.PatioPanic;
using SmuckoDome.Modes.SprinklerJump;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>HOT TILES (Patio Panic till 2026-12-23) and MEAT GRINDER (Sprinkler Jump till then): their words, and a tile that goes shows it evenly.</summary>
    public class HotTilesTests
    {
        static readonly string[] Old = { "patio", "pool", "flag", "board", "colour", "dry", "splash", "sprinkler", "puddle", "soak", "lawn", "garden", "yard", "hiss", "blue boards" };

        [Test]
        public void NothingOfTheGardenIsLeft()
        {
            foreach (var (m, id, name) in new[] { (PatioPanicMode.MetaTable, "patio_panic", "HOT TILES"), (SprinklerJumpMode.MetaTable, "sprinkler_jump", "MEAT GRINDER") })
            {
                Assert.AreEqual(id, m.Id, "(the id stays: votes, settings and saves know it)");
                Assert.AreEqual(name, m.Name);
                foreach (var t in new List<string>(m.Card.How) { m.Card.Goal, m.Card.Tip })
                    foreach (var w in Old)
                        StringAssert.DoesNotContain(w, t.ToLowerInvariant());
            }
        }

        [TestCase("RED!", "")]
        [TestCase("WHITE!", "")]
        [TestCase("FASTER!", "FASTER!")]
        [TestCase("BO: SPLASH  ·  3 LEFT", "BO: DROPPED  ·  3 LEFT")]
        [TestCase("SPLASH: SPLASH", "SPLASH: DROPPED")]
        public void TilesCalls(string rules, string shown) => Assert.AreEqual(shown, HotTilesLooks.Say(rules));

        [TestCase("HSSSSS...", "")]
        [TestCase("FASTER!", "")]
        [TestCase("REVERSE!", "REVERSE!")]
        [TestCase("FULL BLAST!", "FULL THROTTLE!")]
        [TestCase("BO: SOAKED  ·  2 LEFT", "BO: SWEPT OFF  ·  2 LEFT")]
        public void GrinderCalls(string rules, string shown) => Assert.AreEqual(shown, GrinderLooks.Say(rules));

        /// <summary>From full to an ember over the warning, never back up and never in a jump (no blinking), at every length of the rules'.</summary>
        [Test]
        public void ATileThatGoesLosesItsLightEvenly()
        {
            for (int calls = 0; calls < 14; calls++)
            {
                float secs = (float)PatioRules.WarnTime(calls), was = 1f;
                Assert.AreEqual(1f, HotTilesLooks.Going(0f, secs));
                for (float t = 0f; t <= secs; t += 1f / 120f)
                {
                    float p = HotTilesLooks.Going(t, secs);
                    Assert.LessOrEqual(p, was);
                    Assert.Less(was - p, 0.03f, "a jump at " + t);
                    was = p;
                }
                Assert.AreEqual(HotTilesLooks.Ember, HotTilesLooks.Going(secs, secs), 1e-4f, "an ember as it drops: still there");
            }
        }

        /// <summary>Reduce flashing (the host's): a tile that warns sinks and leans, it doesn't rattle.</summary>
        [Test]
        public void ReducedATileThatGoesDoesNotRattle()
        {
            SmuckoDome.Game.Feel.Flashing.Force = true;
            try { Sinks(); }
            finally { SmuckoDome.Game.Feel.Flashing.Force = null; }
        }

        static void Sinks()
        {
            var s = new PpState { Grid = 5 };
            s.TState.Add(1);
            s.TT.Add(0.0);
            float y = 9f;
            var was = System.Numerics.Quaternion.Identity;
            var at = PatioRules.TilePos(5, 0);
            for (double t = 0; t < 3.0; t += 1.0 / 60.0)
            {
                s.TT[0] = t;
                var (pos, rot) = PatioPanicMode.BoardPose(s, 0, t)!.Value;
                Assert.AreEqual(at.X, pos.X);
                Assert.AreEqual(at.Z, pos.Z);
                Assert.Less(System.Math.Abs(rot.X - was.X) + System.Math.Abs(rot.Z - was.Z), 0.002f, "no jump in its lean");
                was = rot;
                Assert.LessOrEqual(pos.Y, y);
                Assert.Greater(pos.Y, at.Y - 0.081f);
                y = pos.Y;
            }
        }
    }
}
