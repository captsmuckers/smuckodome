// games/artillery/game.gd:566-985 -> port/core/Artillery/Match.Turn.cs (card P4-ART-03), against
// golden/artillery_match/sessions.json: scripted human turns (every weapon, walking, jumps, the jump pack, plates,
// hazards, sudden death), every event, lab event and a state digest every 90 ticks.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class MatchBTests
    {
        [Test]
        public void Sessions() => Golden.Run("artillery_match", "sessions", item =>
        {
            var host = new FakeMatchHost();
            host.Rand.Seed(500 + item.Index);
            var m = MatchFakes.Make(item.In.Get("cfg"), item.In.IntList("pids"), new List<int>(), "", true, host);
            var plans = item.In.List("plans");
            int k = 0;
            var digests = new List<object>();
            int ticks = 0;
            int max = item.In.Int("ticks");
            for (int t = 0; t < max; t++)
            {
                MatchFakes.Drive(m, plans, ref k);
                m.RoundTick(1.0 / 60.0);
                ticks += 1;
                if (t % 90 == 0)
                    digests.Add(MatchFakes.State(m));
                if (m.TPhase == "over")
                    break;
            }
            return new
            {
                ticks, events = host.Events, lab = ((FakeMatchLab)m.Lab!).Log, say = host.Says, log = host.Logs, end = host.Ends,
                final = MatchFakes.State(m, true), digests,
            };
        });
    }
}
