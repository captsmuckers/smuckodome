// scripts/lobby/casino/pinball_sim.gd part C (game flow) -> port/core/Casino/PinballSim.C.cs, against
// golden/pinball/rules.json (the items whose op is a part C function). Card L1-24c. Needs parts A and B.
using NUnit.Framework;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PinballSimCTests
    {
        [Test]
        public void FlowAndScoring() => PinballRules.Run(new[] { "new_game", "add", "_put_ball", "_serve", "_say" });

        [Test]
        public void TimersLaunchNudge() => PinballRules.Run(new[] { "_timers", "_lower_flippers", "_launch", "_nudge", "_lane_change" });

        [Test]
        public void ProgressDrainEnd() => PinballRules.Run(new[] { "_progress", "_drain", "_end_check", "_next_ball" });
    }
}
