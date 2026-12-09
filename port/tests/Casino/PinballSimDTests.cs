// scripts/lobby/casino/pinball_sim.gd part D (ball-position rules) -> port/core/Casino/PinballSim.D.cs, against
// golden/pinball/rules.json (the items whose op is a part D function). Card L1-24d. Needs parts A, B and C.
using NUnit.Framework;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PinballSimDTests
    {
        [Test]
        public void AfterMoveAndSensors() => PinballRules.Run(new[] { "_after_move", "_sensor" });

        [Test]
        public void Targets() => PinballRules.Run(new[] { "_lane", "_bumper", "_drop" });

        [Test]
        public void SaucerHeldRamp() => PinballRules.Run(new[] { "_saucer", "_held", "_on_ramp" });
    }
}
