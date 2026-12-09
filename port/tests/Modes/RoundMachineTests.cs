// scripts/modes/round_mode.gd -> port/core/Modes/RoundMachine.cs: the checks of the round labs (scripts/modes/round_lab.gd
// round_tie / round_share / round_teams / round_leave / round_points / round_freeze / round_join, and
// scripts/modes/round_settings_lab.gd ROUNDS + IT), plus the cases from docs/port/core_round_mode.md that hold up against
// the code, written as readable scenarios on a fake game. The golden scenarios (RoundMachineGoldenTests) cover the same
// ground state-for-state; these say WHAT each lab asserts.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Tests.Modes
{
    public class RoundMachineTests
    {
        /// <summary>The labs' setup: the host (1, "Lab") and 3 bots (900-902), round_time 20, lab_quiet.</summary>
        static RoundRig LabRig(string format, int bots = 3, long seed = 1)
        {
            var rig = new RoundRig(format, seed: seed, roundTime: 20.0);
            rig.Join(1, "Lab");
            for (int k = 0; k < bots; k++)
                rig.Join(900 + k, "Bot" + k, "bot");
            rig.M.LabQuiet = true;
            return rig;
        }

        static void UntilPhase(RoundRig rig, RoundPhase ph, int max = 60 * 60)
        {
            for (int i = 0; i < max && rig.M.Phase != ph; i++)
                rig.M.Tick(1.0 / 60.0);
            Assert.That(rig.M.Phase, Is.EqualTo(ph), "never reached " + ph);
        }

        static void PlayRound(RoundRig rig, params int[] winners)
        {
            UntilPhase(rig, RoundPhase.Play);
            rig.M.EndRound(winners.ToList());
        }

        static List<int> Sorted(IEnumerable<int> a) => a.OrderBy(x => x).ToList();

        // ------------------------------------------------------------------ round_lab.gd

        [Test]
        public void RoundTie_SuddenDeathForTheTied_ClockOutGoesToNearestCentre()
        {
            var rig = LabRig(MatchFormat.FreeForAll);
            var m = rig.M;
            m.Start();
            PlayRound(rig, 1);
            PlayRound(rig, 900);
            PlayRound(rig);
            UntilPhase(rig, RoundPhase.Countdown);
            Assert.That(m.SuddenDeath, Is.True, "sudden_death_round");
            Assert.That(m.RoundN, Is.EqualTo(4), "round_n_4");
            Assert.That(Sorted(m.Everyone()), Is.EqualTo(new[] { 1, 900 }), "only_tied_play");
            var b = rig.Host.Bodies;
            Assert.That(b[901].Eliminated && b[901].Benched && b[902].Benched, Is.True, "others_benched");
            Assert.That(m.RoundLeft, Is.EqualTo(m.RoundTime * RoundMachine.SuddenDeathTime).Within(0.1), "sd_clock_60pc");
            UntilPhase(rig, RoundPhase.Play);
            rig.Host.TimeoutOverride = new List<int> { 1, 900 };
            b[900].X = 0; b[900].Z = 0;
            b[1].X = 6; b[1].Z = 0;
            UntilPhase(rig, RoundPhase.Post);
            Assert.That(m.LastWinners, Is.EqualTo(new[] { 900 }), "timeout_tiebreak_centre");
            UntilPhase(rig, RoundPhase.Done);
            Assert.That(m.MatchWinners(), Is.EqualTo(new[] { 900 }), "match_winner");
        }

        [Test]
        public void RoundShare_NobodyWinsTheSuddenDeathRound_TheTiedShare()
        {
            var rig = LabRig(MatchFormat.FreeForAll);
            rig.M.Start();
            PlayRound(rig, 1);
            PlayRound(rig, 900);
            PlayRound(rig);
            UntilPhase(rig, RoundPhase.Countdown);
            PlayRound(rig);
            UntilPhase(rig, RoundPhase.Done);
            Assert.That(Sorted(rig.M.MatchWinners()), Is.EqualTo(new[] { 1, 900 }), "tied_share");
        }

        [Test]
        public void RoundTeams_LevelSeriesPlaysSuddenDeathWithEveryone()
        {
            var rig = LabRig(MatchFormat.Teams);
            var m = rig.M;
            var t0 = rig.Host.TeamIds(0);
            var t1 = rig.Host.TeamIds(1);
            Assert.That(t0.Count > 0 && t1.Count > 0, "two_teams");
            m.Start();
            PlayRound(rig, t0.ToArray());
            PlayRound(rig, t1.ToArray());
            PlayRound(rig);
            UntilPhase(rig, RoundPhase.Countdown);
            Assert.That(m.SuddenDeath && m.Phase != RoundPhase.Done, "sudden_death_not_draw");
            Assert.That(m.Everyone().Count, Is.EqualTo(t0.Count + t1.Count), "everyone_plays");
            Assert.That(m.RoundLeft, Is.EqualTo(m.RoundTime * RoundMachine.SuddenDeathTime).Within(0.1), "sd_clock_60pc");
            PlayRound(rig, rig.Host.TeamIds(1).ToArray());
            UntilPhase(rig, RoundPhase.Done);
            Assert.That(m.TeamWins, Is.EqualTo(new[] { 1, 2 }), "team_wins");
            Assert.That(Sorted(m.MatchWinners()), Is.EqualTo(Sorted(rig.Host.TeamIds(1))), "blue_wins");
        }

        [Test]
        public void RoundLeave_LeaverPurged_RecomputeRuns_StaleWinnersDropped()
        {
            var rig = LabRig(MatchFormat.OneVsAll, seed: 9);
            var m = rig.M;
            m.Start();
            UntilPhase(rig, RoundPhase.Play);
            var crowd = m.CrowdIds();
            int leaver = crowd.Where(p => p >= 900).Last();
            m.EndRound(crowd);
            UntilPhase(rig, RoundPhase.Play);
            m.AddPoints(leaver, 3.0);
            rig.Leave(leaver);
            m.Tick(1.0 / 60.0);
            Assert.That(m.RoundPoints.Has(leaver), Is.False, "purged_round_points");
            Assert.That(m.RoundWins.Has(leaver), Is.False, "purged_round_wins");
            Assert.That(rig.Host.Recomputes, Is.EqualTo(1), "target_recomputed");
            m.EndRound(crowd);   // a stale list with the leaver in it
            Assert.That(m.LastWinners.Contains(leaver), Is.False, "winners_connected");
            UntilPhase(rig, RoundPhase.Done);
            Assert.That(!m.MatchWinners().Contains(leaver) && m.MatchWinners().Count > 0, "match_winners_connected");
        }

        [Test]
        public void RoundPoints_TwoItsFrom8_ItWin2_Helper1_CrowdWin1_SessionTurns()
        {
            var rig = new RoundRig(MatchFormat.OneVsAll, seed: 77, roundTime: 20.0);
            var m = rig.M;
            RoundMachine.ItTurns["Lab"] = 5;   // the host has been IT a lot this session: never picked here
            m.Start();                         // round 1 is picked before anyone spawned (as in a real game): a warm-up
            rig.Join(1, "Lab");
            for (int k = 0; k < 7; k++)
                rig.Join(900 + k, "Bot" + k, "bot");
            m.LabQuiet = true;
            UntilPhase(rig, RoundPhase.Play);
            var its0 = new List<int>(m.ItIds());
            m.EndRound(new List<int>());
            UntilPhase(rig, RoundPhase.Play);
            var its1 = new List<int>(m.ItIds());
            Assert.That(its1.Count == 2 && m.Everyone().Count == 8, "two_its_from_8");
            Assert.That(its1.Contains(1), Is.False, "host_skipped");
            int helper = m.CrowdIds().First(p => p != 1);
            m.CreditHelper(helper);
            m.EndRound(its1);   // the IT wins: 2 each, the helper 1
            UntilPhase(rig, RoundPhase.Play);
            var its2 = new List<int>(m.ItIds());
            var crowd2 = m.CrowdIds();
            Assert.That(its2.Count == 2 && !its2.Contains(1) && its2.All(p => !its1.Contains(p) && !its0.Contains(p)),
                "its_rotate_by_session_turns");
            m.EndRound(crowd2);   // the crowd wins: 1 each
            UntilPhase(rig, RoundPhase.Done);
            var want = new Dictionary<int, long>();
            foreach (int p in its1) want[p] = want.GetValueOrDefault(p) + 2;
            want[helper] = want.GetValueOrDefault(helper) + 1;
            foreach (int p in crowd2) want[p] = want.GetValueOrDefault(p) + 1;
            Assert.That(m.RoundWins.ToDictionary(kv => kv.Key, kv => kv.Value), Is.EquivalentTo(want), "points");
            var bots = RoundMachine.ItTurns.Where(kv => kv.Key != "Lab").ToList();
            Assert.That(RoundMachine.ItTurns["Lab"], Is.EqualTo(5));
            Assert.That(bots.Max(kv => kv.Value), Is.EqualTo(1));
            Assert.That(bots.Sum(kv => kv.Value), Is.EqualTo(its0.Count + 4), "session_turns");
            rig.Leave(906);
            m.PickIts();
            Assert.That(m.Everyone().Count == 7 && m.ItIds().Count == 1, "one_it_from_7");
        }

        [Test]
        public void RoundFreeze_FrozenInCountdownOnly()
        {
            var rig = LabRig(MatchFormat.FreeForAll, bots: 1);
            rig.M.Start();
            rig.M.Tick(1.0 / 60.0);
            Assert.That(rig.Host.Bodies[1].Frozen && rig.Host.Bodies[900].Frozen, "frozen_in_countdown");
            UntilPhase(rig, RoundPhase.Play);
            Assert.That(!rig.Host.Bodies[1].Frozen && !rig.Host.Bodies[900].Frozen, "unfrozen_after_go");
            var off = new RoundRig(MatchFormat.FreeForAll);
            off.M.CountdownFreeze = false;
            off.Join(1, "A");
            off.M.Start();
            Assert.That(off.Host.Bodies[1].Frozen, Is.False, "countdown_freeze = false");
        }

        [Test]
        public void HideAndSeekFreezesOnlyTheIt()
        {
            var rig = new RoundRig(MatchFormat.OneVsAll, seed: 3);
            rig.Host.FreezeItOnly = true;
            for (int p = 1; p <= 4; p++) rig.Join(p, "P" + p);
            rig.M.Start();
            foreach (var kv in rig.Host.Bodies)
                Assert.That(kv.Value.Frozen, Is.EqualTo(rig.M.IsIt(kv.Key)));
        }

        [Test]
        public void RoundJoin_MidRoundJoinerBenchedUntilNextRound_CountdownJoinerPlays()
        {
            var rig = LabRig(MatchFormat.FreeForAll);
            var m = rig.M;
            m.Start();
            UntilPhase(rig, RoundPhase.Play);
            rig.Ticks(30);
            rig.Join(950, "Late");   // a person joining mid-round
            rig.Ticks(2);
            var j = rig.Host.Bodies[950];
            Assert.That(j.Benched && j.Eliminated, "joiner_benched");
            Assert.That(!m.Everyone().Contains(950) && !rig.Host.AliveIds().Contains(950), "joiner_not_counted");
            Assert.That(m.BenchedIds(), Is.EqualTo(new[] { 950 }));
            m.EndRound(new List<int> { 950, 900 });
            Assert.That(m.LastWinners, Is.EqualTo(new[] { 900 }), "joiner_cant_win");
            UntilPhase(rig, RoundPhase.Countdown);
            m.Tick(1.0 / 60.0);
            Assert.That(!j.Benched && !j.Eliminated && m.Everyone().Contains(950), "joiner_plays_next_round");
            rig.Join(951, "Late2");
            m.Tick(1.0 / 60.0);
            Assert.That(m.Everyone().Contains(951) && !rig.Host.Bodies[951].Benched, "countdown_joiner_plays");
            UntilPhase(rig, RoundPhase.Play);
            m.Tick(1.0 / 60.0);
            Assert.That(m.Everyone().Contains(951) && !rig.Host.Bodies[951].Benched, "countdown_joiner_still_in");
            rig.Join(960, "Filler", "bot");   // a bot the game spawns itself mid-round plays at once
            m.Tick(1.0 / 60.0);
            Assert.That(m.Everyone().Contains(960) && !rig.Host.Bodies[960].Benched, "filler bot plays");
        }

        // ------------------------------------------------------------------ round_settings_lab.gd

        static RoundRig After(string format, int roundN, long wins, int team0)
        {
            // The state after round N: player 1 (team RED) has won `wins` rounds; we let the post phase decide.
            var rig = new RoundRig(format, roundTime: 5.0);
            rig.Join(1, "A");
            rig.Join(2, "B");
            rig.M.Start();
            for (int r = 1; r <= roundN; r++)
            {
                UntilPhase(rig, RoundPhase.Play);
                bool win = r <= wins;
                rig.M.EndRound(win ? new List<int> { format == MatchFormat.OneVsAll ? rig.M.CrowdIds()[0] : 1 } : new List<int>());
                if (r < roundN)
                    UntilPhase(rig, RoundPhase.Countdown);
            }
            return rig;
        }

        [Test]
        public void Settings_Rounds()
        {
            var rig = new RoundRig(MatchFormat.FreeForAll);
            Assert.That(rig.M.RoundCount(), Is.EqualTo(3), "rounds_default");
            Assert.That(rig.M.WinsNeeded(), Is.EqualTo(2));
            foreach (var (v, want, need) in new (object, int, int)[] { (1L, 1, 1), (3L, 3, 2), (5L, 5, 3), (4L, 4, 3), (0L, 1, 1), (-2L, 1, 1), (4.0, 4, 3), ("7", 7, 4) })
            {
                rig.Host.Settings["rounds"] = v;
                Assert.That(rig.M.RoundCount(), Is.EqualTo(want), "rounds " + v);
                Assert.That(rig.M.WinsNeeded(), Is.EqualTo(need), "wins_needed " + v);
            }
            foreach (var fmt in new[] { MatchFormat.FreeForAll, MatchFormat.Teams })
            {
                var three = After(fmt, 2, 2, 0);
                UntilPhase(three, RoundPhase.Done);   // best_of_3_decided
                var five = After(fmt, 2, 2, 0);
                five.Host.Settings["rounds"] = 5L;
                UntilPhase(five, RoundPhase.Countdown);   // best_of_5_goes_on
                Assert.That(five.M.RoundN, Is.EqualTo(3));
                Assert.That(five.M.Hud(new List<string>()).Lines[0], Is.EqualTo("ROUND 3 of 5"), "hud_of_5");
                var one = After(fmt, 1, 1, 0);
                one.Host.Settings["rounds"] = 1L;
                UntilPhase(one, RoundPhase.Done);   // one_round_decided
                var goesOn = After(fmt, 1, 1, 0);
                UntilPhase(goesOn, RoundPhase.Countdown);   // best_of_3_goes_on_after_1
                Assert.That(goesOn.M.RoundN, Is.EqualTo(2));
            }
            var ova = After(MatchFormat.OneVsAll, 2, 2, 0);   // 1 vs All plays every round
            UntilPhase(ova, RoundPhase.Countdown);
            Assert.That(ova.M.RoundN, Is.EqualTo(3));
        }

        [Test]
        public void Settings_It_FairTurnsFirst_RandomMixes()
        {
            var rig = new RoundRig(MatchFormat.OneVsAll, seed: 2024);
            var ids = new List<int> { 7001, 7002, 7003, 7004 };
            RoundMachine.ItTurns["#7001"] = 0;
            foreach (int p in new[] { 7002, 7003, 7004 })
                RoundMachine.ItTurns["#" + p] = 50;
            rig.Host.Settings["it"] = "fair";
            Assert.That(Enumerable.Range(0, 30).Count(_ => rig.M.ItOrder(ids)[0] == 7001), Is.EqualTo(30), "it_fair_fewest_first");
            rig.Host.Settings["it"] = "random";
            int others = Enumerable.Range(0, 40).Count(_ => rig.M.ItOrder(ids)[0] != 7001);
            Assert.That(others > 0 && others < 40, "it_random_others_first: " + others);
            rig.Host.Settings.Remove("it");   // no IT row: fair
            Assert.That(rig.M.ItOrder(ids)[0], Is.EqualTo(7001));
            rig.Host.Away.Add(7001);          // AWAY people last, even with the fewest turns
            Assert.That(rig.M.ItOrder(ids).Last(), Is.EqualTo(7001));
            Assert.That(ids, Is.EqualTo(new[] { 7001, 7002, 7003, 7004 }), "ItOrder copies its input");
        }

        // ------------------------------------------------------------------ docs/port/core_round_mode.md cases

        [Test]
        public void StartBeforeBodies_RosterFilledAtGo()
        {
            // game.gd calls server_start before spawning bodies: round 1's setup_round sees nobody; they play from GO.
            var rig = new RoundRig(MatchFormat.FreeForAll);
            rig.M.Start();
            Assert.That(rig.Host.Setups, Is.EqualTo(new[] { 1 }));
            rig.Join(1, "A");
            rig.Join(2, "B");
            Assert.That(rig.M.Everyone(), Is.EqualTo(new[] { 1, 2 }), "joiners during the countdown are in the round");
            rig.Phase();
            Assert.That(rig.M.Phase, Is.EqualTo(RoundPhase.Play));
            Assert.That(rig.M.Everyone(), Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void ShortRoundsClampTo12()
        {
            var rig = new RoundRig(MatchFormat.FreeForAll, roundTime: 45.0);
            rig.Host.ShortRoundsFlag = true;
            rig.Join(1, "A");
            rig.M.Start();
            Assert.That(rig.M.RoundTime, Is.EqualTo(12.0));
            Assert.That(rig.M.RoundLeft, Is.EqualTo(12.0));
        }

        [Test]
        public void HudCountdownCenterTimerAndQuietGo()
        {
            var rig = new RoundRig(MatchFormat.FreeForAll, "LAWN CHAIRS", roundTime: 30.0);
            rig.M.QuietGo = true;
            rig.Join(1, "A");
            rig.Join(2, "B");
            rig.M.Start();
            var h = rig.M.Hud(new List<string> { "extra" });
            Assert.That(h.Title, Is.EqualTo("LAWN CHAIRS"));
            Assert.That(h.Lines, Is.EqualTo(new[] { "ROUND 1 of 3", "extra" }));
            Assert.That(h.Center, Is.EqualTo("ROUND 1  ·  3"));
            Assert.That(h.Timer, Is.EqualTo(-1.0));
            rig.Phase();
            Assert.That(rig.Host.Said.Select(s => s.Item1), Is.EqualTo(new[] { "ROUND 1" }), "quiet_go: no GO!");
            h = rig.M.Hud(new List<string>());
            Assert.That(h.Center, Is.EqualTo(""));
            Assert.That(h.Timer, Is.EqualTo(rig.M.RoundLeft));
            rig.M.EndRound(new List<int> { 2 });
            Assert.That(rig.M.Hud(new List<string>()).Lines, Is.EqualTo(new[] { "ROUND 1 of 3", "Rounds: B 1" }));
            Assert.That(rig.M.Hud(new List<string>()).Timer, Is.EqualTo(-1.0));
        }

        [Test]
        public void EndRoundOnlyInPlay_AndVoiceGhostForTheOut()
        {
            var rig = new RoundRig(MatchFormat.FreeForAll);
            rig.Join(1, "A");
            rig.Join(2, "B");
            rig.M.Start();
            rig.M.EndRound(new List<int> { 1 });   // countdown: ignored
            Assert.That(rig.M.RoundWins.IsEmpty && rig.M.Phase == RoundPhase.Countdown);
            rig.Phase();
            rig.Host.Alive = new List<int> { 1 };
            Assert.That(rig.M.VoiceFx(2), Is.EqualTo("ghost"));
            Assert.That(rig.M.VoiceFx(1), Is.Null);
        }

        [Test]
        public void ItTurnsAreKeyedByNameAndOutliveTheMachine()
        {
            var a = new RoundRig(MatchFormat.OneVsAll, seed: 5);
            a.Join(1, "Ann");
            a.Join(800, "Filler", "bot");
            a.M.Start();
            int it = a.M.ItIds()[0];
            string key = it == 1 ? "Ann" : "#800";
            Assert.That(RoundMachine.ItTurns[key], Is.EqualTo(1));
            // A new game in the same session (no reset): Ann rejoins with another peer id and keeps her turns.
            var turns = RoundMachine.ItTurns;
            var host = new FakeRoundHost();
            var m = new RoundMachine(host, host, new ModeScoring(host), MatchFormat.OneVsAll, "T", new SmuckoDome.Core.Rng.GodotGlobalRandom(1));
            host.M = m;
            host.Join(9, "Ann", "human");
            Assert.That(RoundMachine.ItTurns, Is.SameAs(turns));
            Assert.That(RoundMachine.ItTurns.Get("Ann", 0L), Is.EqualTo(it == 1 ? 1 : 0));
        }

        [Test]
        public void PracticeStartsOverAtRoundOne()
        {
            var rig = new RoundRig(MatchFormat.FreeForAll, roundTime: 5.0);
            rig.Join(1, "A");
            rig.Join(2, "B");
            rig.M.Practicing = true;
            rig.M.Start();
            PlayRound(rig, 1);
            rig.M.AddPoints(1, 2.0);
            PlayRound(rig, 1);
            UntilPhase(rig, RoundPhase.Countdown);
            Assert.That(rig.M.RoundN, Is.EqualTo(1));
            Assert.That(rig.M.RoundWins.IsEmpty && rig.M.MatchPoints.IsEmpty && !rig.M.SuddenDeath);
            Assert.That(rig.M.IsOver, Is.False);
        }

        [Test]
        public void OvertimeEndsWhenOneTiedIsLeftAlive()
        {
            var rig = new RoundRig(MatchFormat.FreeForAll, roundTime: 2.0);
            for (int p = 1; p <= 3; p++) rig.Join(p, "P" + p);
            rig.Host.OvertimeBeginResult = true;
            rig.M.Start();
            rig.Phase();
            rig.M.AddPoints(1, 1.0);
            rig.M.AddPoints(2, 1.0);
            rig.Ticks(125);
            Assert.That(rig.M.Overtime && rig.M.Phase == RoundPhase.Play, "overtime phase running");
            Assert.That(rig.Host.OvertimeCalls.Single(), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(rig.Host.Said.Last().Item1, Is.EqualTo("OVERTIME"));
            Assert.That(rig.M.Hud(new List<string>()).Center, Is.EqualTo("OVERTIME"));
            double left = rig.M.RoundLeft;
            rig.Ticks(10);
            Assert.That(rig.M.RoundLeft, Is.EqualTo(left), "no clock in overtime");
            rig.Host.Alive = new List<int> { 2, 3 };
            rig.M.Tick(1.0 / 60.0);
            Assert.That(rig.M.Phase, Is.EqualTo(RoundPhase.Post));
            Assert.That(rig.M.LastWinners, Is.EqualTo(new[] { 2 }));
            Assert.That(rig.M.Overtime, Is.False);
        }
    }
}
