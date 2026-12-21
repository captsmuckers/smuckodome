using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using UnityEngine.TestTools;
using static SmuckoDome.Tests.PlayMode.PrematchRequestsLabTests;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-S-FW-07 practice: PrematchNode's practice running (prematch.gd practice_tick, start_now, end_practice,
    /// back_to_screen, abort_practice, the end-practice vote) and the practice vote's settle (_pv_settle), ported from
    /// prematch_lab.gd _pv_settle_lab (:681-697) and _practice_return_lab, plus the prematch_sentai_4 race: a practice
    /// vote running when the screen's countdown runs out is settled first.</summary>
    public class PrematchPracticeLabTests
    {
        static bool Same(GdDict<int, int> a, GdDict<int, int> b)
        {
            if (a.Count != b.Count) return false;
            foreach (var kv in a)
                if (!b.TryGetValue(kv.Key, out int t) || t != kv.Value) return false;
            return true;
        }

        /// <summary>_pv_settle_lab: a practice vote is running (2 yes of 4, 2 not voted) when the soft clock's countdown
        /// starts: it's settled on the votes cast (passed: PRACTICE IN, no MATCH IN); practice runs; Back to the yard from
        /// practice puts 1 vs All IT turns back.</summary>
        [UnityTest]
        public IEnumerator PrematchPvSettle()
        {
            using var lab = Open(LabPort.At(19), 3);
            var pg = lab.Pg;
            var log = new Dictionary<string, object?>();
            lab.Tick(0.5);
            pg.Ask(901, "practice");
            pg.Ask(902, "practice_yes");   // 2 yes of 4, 2 not voted: still open
            log["vote_open"] = pg.Clock.PvT > 0.0 && pg.Clock.PracInT < 0.0;
            pg.Clock.T = 0.2;   // the clock runs out with the vote open
            lab.Tick(0.5);
            log["settled"] = pg.Clock.PvLast == "passed" && (pg.Clock.PracInT > 0.0 || pg.Clock.Practicing) && pg.Clock.GoT < 0.0;
            lab.Until(() => pg.Clock.Practicing && lab.Gs.State == "play");
            lab.Tick(0.5);
            log["practicing"] = pg.Clock.Practicing && lab.Gs.Mode!.Practicing && !pg.Events.Contains("go");
            RoundMachine.ItTurns["4242"] = 3;   // (an IT turn counted during practice)
            lab.Gs.EndRequest(1);   // the host: back to the yard (game.gd _end_early -> abort_practice)
            log["it_restored"] = !RoundMachine.ItTurns.Has("4242");
            log["aborted"] = !pg.Clock.Practicing && lab.Gs.State == "results" && pg.Events.Contains("yard") && !lab.Gs.Mode!.Practicing;
            yield return null;
            bool ok = true;
            foreach (var k in new[] { "vote_open", "settled", "practicing", "it_restored", "aborted" })
                ok = ok && (bool)log[k]!;
            Report("prematch_pv_settle", log, ok);
        }

        /// <summary>The prematch_sentai_4 race (countdown vs practice vote): everyone READY starts MATCH IN 5, then a
        /// practice vote is called during it (2 yes of 4, the rest not voted: it stays open 15 s). When MATCH IN runs out
        /// the vote must settle first: it passes, so PRACTICE IN, practice, and no match start.</summary>
        [UnityTest]
        public IEnumerator PrematchPvRacePass()
        {
            using var lab = Open(LabPort.At(1), 3);
            var pg = lab.Pg;
            var log = new Dictionary<string, object?>();
            lab.Tick(0.5);
            foreach (int pid in new[] { 1, 901, 902, 903 })
                pg.Ask(pid, "ready");
            lab.Tick(0.1);
            log["countdown"] = pg.Clock.GoT > 0.0 && pg.Clock.GoWhy == "ready";
            pg.Ask(901, "practice");
            pg.Ask(902, "practice_yes");
            log["vote_open"] = pg.Clock.PvT > 0.0 && pg.Clock.GoT > 0.0;
            lab.Until(() => pg.Clock.GoT < 0.0, 8);
            log["race"] = pg.Events.Contains("pv_race");
            log["passed"] = pg.Clock.PvLast == "passed" && pg.Clock.PracInT > 0.0 && lab.Gs.State == "intro";
            lab.Until(() => lab.Gs.State == "play", 8);
            log["practice"] = pg.Clock.Practicing && pg.Events.Contains("practice") && !pg.Events.Contains("go");
            yield return null;
            bool ok = true;
            foreach (var k in new[] { "countdown", "vote_open", "race", "passed", "practice" })
                ok = ok && (bool)log[k]!;
            Report("prematch_pv_race_pass", log, ok);
        }

        /// <summary>The same race with a vote that can't win when it settles (1 yes, 1 no, 2 not voted): it fails at the
        /// countdown's end and the match starts ("ready"), nobody practicing.</summary>
        [UnityTest]
        public IEnumerator PrematchPvRaceFail()
        {
            using var lab = Open(LabPort.At(2), 3);
            var pg = lab.Pg;
            var log = new Dictionary<string, object?>();
            lab.Tick(0.5);
            foreach (int pid in new[] { 1, 901, 902, 903 })
                pg.Ask(pid, "ready");
            lab.Tick(0.1);
            pg.Ask(901, "practice");
            pg.Ask(902, "practice_no");
            log["vote_open"] = pg.Clock.PvT > 0.0 && pg.Clock.GoT > 0.0;
            lab.Until(() => lab.Gs.State == "play", 8);
            log["race"] = pg.Events.Contains("pv_race");
            log["failed"] = pg.Clock.PvLast == "failed" && pg.Clock.PvT < 0.0;
            log["match"] = !pg.Clock.Practicing && pg.Events.Contains("go") && pg.Clock.How == "ready";
            yield return null;
            bool ok = true;
            foreach (var k in new[] { "vote_open", "race", "failed", "match" })
                ok = ok && (bool)log[k]!;
            Report("prematch_pv_race_fail", log, ok);
        }

        /// <summary>_practice_return_lab: the host's PRACTICE (PRACTICE IN 3, every READY cleared); practice runs; the
        /// host's Back to settings: BACK IN 3, the screen (nobody ready, the same teams); practice again; the
        /// start-the-match vote (1 of 3 doesn't, 2 of 3 does): MATCH IN 5 and the match straight away, same teams.</summary>
        [UnityTest]
        public IEnumerator PrematchPracticeReturn()
        {
            using var lab = Open(LabPort.At(3), 2);
            var pg = lab.Pg;
            var log = new Dictionary<string, object?>();
            var plan0 = lab.Gs.Mode!.TeamPlan.Duplicate();
            lab.Tick(0.5);
            pg.Ask(901, "ready");
            pg.Ask(1, "practice");
            log["prac_in"] = pg.Clock.PracInT > 0.0 && !pg.Clock.Ready.Has(901);
            lab.Until(() => lab.Gs.State == "play" && pg.Clock.Practicing, 5);
            log["practice1"] = pg.Clock.Practicing && lab.Gs.Mode!.Practicing && pg.Practices == 1;
            lab.Tick(1.0);
            pg.Ask(901, "back");   // a guest's Back: nothing
            log["guest_back"] = pg.Clock.BackT < 0.0;
            pg.Ask(1, "back");
            log["back_in"] = pg.Clock.BackT > 0.0;
            lab.Until(() => lab.Gs.State == "intro" && !pg.Clock.Practicing, 6);
            log["screen"] = lab.Gs.State == "intro" && pg.Clock.PostPractice && pg.Clock.Ready.Count == 0 && pg.Events.Contains("back")
                && Same(plan0, lab.Gs.Mode!.TeamPlan) && pg.Clock.T > 59.0;
            lab.Tick(0.5);
            pg.Ask(1, "practice");
            lab.Until(() => lab.Gs.State == "play" && pg.Clock.Practicing, 5);
            lab.Tick(0.5);
            pg.Ask(901, "practice_end");   // 1 of 3: not enough
            log["ep_one"] = pg.Clock.EpT > 0.0 && pg.Clock.GoT < 0.0;
            pg.Ask(902, "practice_end");   // 2 of 3: MATCH IN 5
            log["ep_two"] = pg.Clock.GoT > 0.0 && pg.Clock.GoWhy == "vote";
            double mark = lab.Clock;
            int goes = pg.Events.FindAll(e => e == "go").Count;
            lab.Until(() => !pg.Clock.Practicing && lab.Gs.State == "play" && pg.Events.FindAll(e => e == "go").Count > goes, 10);
            log["after"] = Math.Round(lab.Clock - mark, 1);
            log["match"] = lab.Gs.State == "play" && !pg.Clock.Practicing && !lab.Gs.Mode!.Practicing && pg.Clock.How == "vote"
                && Same(plan0, lab.Gs.Mode!.TeamPlan) && pg.Clock.Away.IsEmpty;
            yield return null;
            bool ok = (double)log["after"]! >= 4.5 && (double)log["after"]! <= 5.6;
            foreach (var k in new[] { "prac_in", "practice1", "guest_back", "back_in", "screen", "ep_one", "ep_two", "match" })
                ok = ok && (bool)log[k]!;
            Report("prematch_practice_return", log, ok);
        }
    }
}
