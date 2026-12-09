// scripts/modes/round_mode.gd -> port/core/Modes/RoundMachine.cs, against golden/rounds (tools/port_export/rounds.gd:
// the REAL round_mode.gd / mode.gd functions run in a flat script with a fake game). Each item is a scenario: a list of
// ops (joins, leaves, ticks, end_round calls, settings...) and the machine's full state after every op.
using NUnit.Framework;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes
{
    public class RoundMachineGoldenTests
    {
        /// <summary>Every phase, timer, roster, IT pick, benching, overtime, sudden death, practice and leave case.</summary>
        [Test]
        public void Scenarios() => Golden.Run("rounds", "round_scenarios", RoundScenario.Run);

        /// <summary>results_text and the awards it notes. Needs GdStrings.Capitalize (card L1-00a: title.capitalize()).</summary>
        [Test]
        public void Results() => Golden.Run("rounds", "round_results", RoundScenario.Run);
    }
}
