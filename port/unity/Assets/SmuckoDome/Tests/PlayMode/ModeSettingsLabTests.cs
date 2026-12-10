using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using SmuckoDome.Game.Modes;
using SmuckoDome.Modes.SprinklerJump;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-SJ-02, PARTIAL: round_settings_lab.gd:95-123 _rounds (the ROUNDS row) for sprinkler_jump, through the real round
    /// flow instead of poking the machine's private state: the game's round_tick is off (round_mode.lab_quiet, as the
    /// labs run it), rounds are ended by hand, and the ROUNDS value comes in through ModeBase.SettingOverride (what
    /// mode.setting("rounds") reads until the pre-match settings store, P4-S-FW-07, exists). Not covered yet: the
    /// rows list from the schema, BOTS, and the level-reload rows (sprinkler_jump has none).
    /// </summary>
    public class ModeSettingsLabTests
    {
        static IEnumerator Run(string id, ushort port, Action<SessionPeer, RoundModeBase, Dictionary<string, object>> body)
        {
            using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode(id);
            var rm = (RoundModeBase)srv.Session.Mode!;
            rm.Rounds.LabQuiet = true;
            var m = new Dictionary<string, object>();
            body(srv, rm, m);
            yield return null;
        }

        static void Until(SessionPeer s, Func<bool> c, double maxS = 30)
        {
            for (int i = 0; i < maxS * 60 && !c(); i++)
                s.Session.Tick();
        }

        /// <summary>Play `wins` rounds won by the host, then report: the match over? the HUD round line.</summary>
        static (bool Over, string Line) Play(SessionPeer s, RoundModeBase rm, object? rounds, int wins)
        {
            rm.SettingOverride = rounds == null ? null : new GdDict<string, object?> { ["rounds"] = rounds };
            for (int w = 0; w < wins; w++)
            {
                Until(s, () => rm.Phase == RoundPhase.Play);
                rm.EndRound(new List<int> { 1 });
                Until(s, () => rm.Phase != RoundPhase.Post);
            }
            string line = "";
            foreach (var l in rm.Hud().Lines)
                if (l.StartsWith("ROUND ", StringComparison.Ordinal))
                    line = l;
            return (rm.Phase == RoundPhase.Done || rm.IsOver(), line);
        }

        [UnityTest]
        public IEnumerator SprinklerJumpRounds() => Run("sprinkler_jump", 7863, (srv, rm, m) =>
        {
            m["rounds_default"] = rm.RoundCount();
            var one = Play(srv, rm, 1L, 1);
            m["one_round_decided"] = one.Over;
            srv.Session.ServerLoadMode("sprinkler_jump");
            rm = (RoundModeBase)srv.Session.Mode!;
            rm.Rounds.LabQuiet = true;
            var five = Play(srv, rm, 5L, 2);
            m["best_of_5_goes_on"] = !five.Over;
            m["hud_of_5"] = five.Line;
            srv.Session.ServerLoadMode("sprinkler_jump");
            rm = (RoundModeBase)srv.Session.Mode!;
            rm.Rounds.LabQuiet = true;
            var three = Play(srv, rm, 3L, 2);
            m["best_of_3_decided"] = three.Over;
            var parts = new List<string>();
            foreach (var kv in m)
                parts.Add(kv.Key + "=" + kv.Value);
            Debug.Log("PCLAB sprinkler_jump_settings (rounds): " + string.Join(" ", parts));
            Assert.AreEqual(3, (int)m["rounds_default"], "ROUNDS default 3");
            Assert.IsTrue((bool)m["one_round_decided"], "ONE ROUND: a won round ends the match");
            Assert.IsTrue((bool)m["best_of_5_goes_on"], "BEST OF 5: 2 wins don't");
            StringAssert.Contains("of 5", (string)m["hud_of_5"], "the HUD round line says of 5");
            Assert.IsTrue((bool)m["best_of_3_decided"], "BEST OF 3: 2 wins do");
        });
    }
}
