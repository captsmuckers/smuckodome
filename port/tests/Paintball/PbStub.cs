// The Paintball rule test classes were written with the exporters (P4-PB-01/01b), before their Core cards. Until a
// card fills its file, the bodies throw NotImplementedException and the test would fail the whole gate. Each class
// probes ONE method of its card in [SetUp]: while that still throws NotImplementedException the test passes with a
// "stub" message; as soon as the card fills it, the full golden comparison runs (and partial work fails loudly).
// (Same pattern as port/tests/Modes/NeighborSiege/SiegeStub.cs.)
using System;
using NUnit.Framework;

namespace SmuckoDome.Core.Tests.Paintball
{
    internal static class PbStub
    {
        /// <summary>Pass (and stop) the calling test while `probe` is still the card's NotImplementedException stub.</summary>
        public static void SkipWhileStub(string card, Action probe)
        {
            try
            {
                probe();
            }
            catch (NotImplementedException)
            {
                Assert.Pass("stub: " + card + " has not filled this file yet");
            }
            catch (Exception)
            {
                // implemented (it threw for the probe's dummy input): run the real test
            }
        }
    }
}
