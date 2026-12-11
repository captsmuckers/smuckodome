// scripts/modes/team_line_tower_wars.gd:530-614 server_start / _new_bot_slot / _plan, :648-712 the race pick, :2136-2206
// _server_tick / is_over, :3953-3971 _final_winner / _tiebreak -> TltwSetup.cs, TltwRules.Pick.cs, TltwRules.Match.cs.
// Cards P4-TW-TLTW-SETUP, P4-TW-19 / 20 (no golden: scenario checks).
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwSetupTests
    {
        const double Dt = 1.0 / 60.0;

        [Test]
        public void ThreeASideBotSlots()
        {
            var m = TltwSetup.NewMatch(3, new GodotGlobalRandom(1), picking: true);
            Assert.That(m.Tlives, Is.EqualTo(new long[] { 65, 65 }));
            Assert.That(m.MaxLives, Is.EqualTo(new long[] { 65, 65 }));
            int n = 0;
            for (int L = 0; L < TltwMatch.Lanes; L++)
            {
                var s = m.Slots[L];
                if (L % TltwGrid.MaxLanes >= 3)
                {
                    Assert.That(s, Is.Null);
                    continue;
                }
                n++;
                Assert.That(s!.Pid, Is.EqualTo(-n));
                Assert.That(s.Name, Is.EqualTo(TltwSetup.BotNames[n - 1]));
                Assert.That(s.L, Is.EqualTo(L));
                Assert.That(s.Gold, Is.EqualTo(80.0));
                Assert.That(s.Inc, Is.EqualTo(10));
                Assert.That(s.Race, Is.EqualTo(-1));
                Assert.That(s.Plan.Count, Is.EqualTo(42));   // 7 walls of 6
            }
            Assert.That(n, Is.EqualTo(6));
            Assert.That(TltwSetup.TeamSize(3, 9), Is.EqualTo(5));
            Assert.That(TltwSetup.TeamSize(3, 1, botsOn: false), Is.EqualTo(1));
        }

        [Test]
        public void ThePickEndsWithEveryYardRaced()
        {
            var m = TltwSetup.NewMatch(3, new GodotGlobalRandom(4), picking: true);
            int steps = 0;
            while (m.Picking && steps < 60 * 30)
            {
                TltwRules.Step(m, Dt);
                steps++;
            }
            Assert.That(m.Picking, Is.False);
            Assert.That(m.Clock, Is.EqualTo(0.0), "the clock waits for the pick");
            Assert.That(steps * Dt, Is.LessThanOrEqualTo(4.1), "only bots: the pick ends when the last one has picked");
            foreach (var s in m.Slots)
                if (s != null)
                    Assert.That(s.Race, Is.InRange(0, Races.N - 1));
        }

        [Test]
        public void AHumanHoldsThePickUp()
        {
            var m = TltwSetup.NewMatch(2, new GodotGlobalRandom(4), picking: true);
            m.Slots[0]!.Pid = 1;
            m.Slots[0]!.Bot = false;
            for (int i = 0; i < 60 * 10; i++)
                TltwRules.Step(m, Dt);
            Assert.That(m.Picking, Is.True);
            Assert.That(TltwRules.RaceShown(m, m.Slots[0]!), Is.EqualTo(-1));
            Assert.That(TltwRules.SrvPick(m, 1, Races.Random), Is.EqualTo(""));
            Assert.That(TltwRules.SrvPick(m, 1, 2), Is.EqualTo("already picked"));
            TltwRules.Step(m, Dt);
            Assert.That(m.Picking, Is.False);
            Assert.That(TltwRules.SrvPick(m, 1, 2), Is.EqualTo("no pick"));
        }

        [Test]
        public void NobodyDefendsItsADraw()
        {
            // No bots: the neighborhood waves walk into every yard alike, both teams run out on the same tick, nobody
            // earned more or stopped more: a true draw (winner 2, final winner -1).
            var m = TltwSetup.NewMatch(1, new GodotGlobalRandom(2), picking: false);
            for (int i = 0; i < 60 * 60 * 30 && !TltwRules.IsOver(m); i++)
                TltwRules.Step(m, Dt);
            Assert.That(m.Winner, Is.EqualTo(2));
            Assert.That(TltwRules.FinalWinner(m), Is.EqualTo(-1));
            Assert.That(m.Said, Has.Some.StartsWith("NEIGHBORHOOD WAVE 1:"));
        }

        [Test]
        public void TiebreakIsIncomeThenKills()
        {
            var m = TltwSetup.NewMatch(1, new GodotGlobalRandom(2), picking: false);
            Assert.That(TltwRules.Tiebreak(m), Is.EqualTo(-1));
            m.TeamKills[1] = 3;
            Assert.That(TltwRules.Tiebreak(m), Is.EqualTo(1));
            m.Slots[0]!.Inc += 1;
            Assert.That(TltwRules.Tiebreak(m), Is.EqualTo(0));
            m.Tlives[1] = 4;
            Assert.That(TltwRules.FinalWinner(m), Is.EqualTo(0));
        }
    }
}
