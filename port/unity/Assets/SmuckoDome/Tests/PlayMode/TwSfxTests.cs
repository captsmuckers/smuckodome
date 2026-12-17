using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Modes.TowerWars;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-TW-29, ltw_sfx.gd fire / hit: the launch sound by damage type (size 0.35 + dmg / 220 in [0.35, 0.8],
    /// pitch 1.15 - dmg / 900 in [0.8, 1.15]) and the landing special: stun, then chain (over 1), back, splash (water:
    /// "splash"), chill, else a soft hit; Team's list values ([radius, share]) count by their first entry.</summary>
    public class TwSfxTests
    {
        static GdDict<string, object?> S(params (string, object?)[] kv)
        {
            var d = new GdDict<string, object?>();
            foreach (var (k, v) in kv) d[k] = v;
            return d;
        }

        [Test]
        public void FireAndHit()
        {
            Assert.AreEqual(("ltw_water", 0.35 + 50 / 220.0, 1.15 - 50 / 900.0), TwSfx.FireOf(S(("dt", "water"), ("dmg", 50.0))));
            Assert.AreEqual(("ltw_zap", 0.8, 0.8), TwSfx.FireOf(S(("dt", "zap"), ("dmg", 900.0))), "big: clamped");
            Assert.AreEqual(("ltw_impact", 0.35, 1.15), TwSfx.FireOf(S(("dt", "sonic"), ("dmg", 0.0))), "unknown type: impact; small: clamped");
            Assert.AreEqual("ltw_impact", TwSfx.FireOf(S()).Ev, "no type: impact");
            Assert.AreEqual("ltw_stun", TwSfx.HitOf(S(("stun", 0.5), ("chain", 3L), ("splash", 2.0))), "stun first");
            Assert.AreEqual("ltw_chain", TwSfx.HitOf(S(("chain", 3L), ("back", 2L))));
            Assert.AreEqual("ltw_hit", TwSfx.HitOf(S(("chain", 1L))), "a chain of 1 isn't one");
            Assert.AreEqual("ltw_boing", TwSfx.HitOf(S(("back", 4L), ("splash", 2.0))));
            Assert.AreEqual("splash", TwSfx.HitOf(S(("splash", 1.8), ("dt", "water"))), "a water balloon");
            Assert.AreEqual("ltw_splash", TwSfx.HitOf(S(("splash", new List<object?> { 2.4, 0.5 }), ("dt", "fire"))), "Team's [radius, share]");
            Assert.AreEqual("ltw_chill", TwSfx.HitOf(S(("chill", 0.3))));
            Assert.AreEqual("ltw_hit", TwSfx.HitOf(S(("dt", "impact"))));
        }
    }
}
