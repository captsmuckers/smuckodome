using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.DrivewayHockey;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 2: the Driveway Hockey labs (games/driveway_hockey/game.gd:871-1068, :411-439) on RoundModeBase +
    /// Core HockeyRules, as a host (pid 1) ticked by hand. Godot 4180e4f7 baselines (headless, --fixed-fps 60):
    /// hockey_shot aims 0.0-0.1 deg / 4.1 m, behind 0.0, dribble carried 9.41 gap 0.77; hockey_goal RED 1-0, BLUE 1-1,
    /// RED 2-1, RED 3-1, team_wins [1,0], sniper 3; hockey_rules ok (grabs dropped 2, moved after 6.39);
    /// hockey_bots 3 rounds, RED 2-1, goals [5,3], 200 shots, 9 crossings, 8 players.</summary>
    public class DrivewayHockeyLabTests
    {
        static IEnumerator Run(string lab, ushort port, double maxSecs, Action<DrivewayHockeyMode> check)
        {
            DrivewayHockeyMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("driveway_hockey");
                var m = (DrivewayHockeyMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(m.LabM));
                Assert.IsFalse(m.LabM.Has("FAIL"), lab + ": " + GdJson.Stringify(m.LabM));
                check(m);
            }
            finally
            {
                DrivewayHockeyMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator HockeyShot() => Run("hockey_shot", LabPort.At(4), 40, m =>
        {
            for (int i = 0; i < 4; i++)
                Assert.GreaterOrEqual((double)m.LabM["aim" + i + "_m"]!, 2.5);
            Assert.GreaterOrEqual((double)m.LabM["dribble_carried_m"]!, 3.0);
        });

        [UnityTest] public IEnumerator HockeyGoal() => Run("hockey_goal", LabPort.At(5), 60, m =>
        {
            Assert.AreEqual("RED 1-0", m.LabM["step0"]);
            Assert.AreEqual("BLUE 1-1", m.LabM["step1"]);
            Assert.AreEqual("RED 3-1", m.LabM["step3"]);
            Assert.AreEqual(true, m.LabM["round_over"]);
            // section 7 #5: one score on the top-left: the goals right under ROUND, then the rounds won (game.gd:736-742)
            var h = m.Hud();
            Debug.Log("PCLAB hockey_hud: " + string.Join(" | ", h.Lines));
            StringAssert.StartsWith("ROUND", h.Lines[0]);
            StringAssert.IsMatch(@"^RED \d+  -  \d+ BLUE$", h.Lines[1], "the goals under ROUND");
            StringAssert.IsMatch(@"^Rounds: RED \d+  BLUE \d+$", h.Lines[2], "the rounds line says what it counts");
            foreach (var l in h.Lines)
                StringAssert.DoesNotMatch(@"^RED \d+   BLUE \d+$", l, "no bare second score");
        });

        [UnityTest] public IEnumerator HockeyRules() => Run("hockey_rules", LabPort.At(8), 40, m =>
        {
            Assert.AreEqual(true, m.LabM["assist_near_pulled"]);
            Assert.AreEqual(false, m.LabM["assist_far_pulled"]);
            Assert.AreEqual(1L, m.LabM["plan_team"]);
        });

        /// <summary>hockey_bots: the host and 7 filler bots (4 v 4) play a whole match; it finishes with goals.</summary>
        [UnityTest] public IEnumerator HockeyBots() => Run("hockey_bots", LabPort.At(9), 600, m =>
        {
            Assert.AreEqual(8L, m.LabM["players"]);
            Assert.GreaterOrEqual((long)m.LabM["shots"]!, 20L);
        });
    }
}
