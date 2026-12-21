using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Modes;
using SmuckoDome.Modes.SprinklerJump;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>port/PHASE2.md 4.3 step 9: the Sprinkler Jump labs (games/sprinkler_jump/game.gd:676-760, :763-795) on
    /// RoundModeBase + Core RoundMachine, as a host (pid 1) ticked by hand.</summary>
    public class SprinklerJumpLabTests
    {
        static IEnumerator Run(string lab, ushort port, double maxSecs, Action<SprinklerJumpMode> check)
        {
            SprinklerJumpMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("sprinkler_jump");
                var m = (SprinklerJumpMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                    {
                        srv.Session.Tick();
                        if (srv.Session.Mode == m && (lab == "sj_match" || lab == "sj_big"))
                            m.IsOver();
                    }
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (kv.Key != "_done")
                        d[kv.Key] = kv.Value;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported");
                Assert.IsFalse(m.LabM.Has("FAIL"), lab + ": " + (m.LabM.Has("FAIL") ? m.LabM["FAIL"] : ""));
                check(m);
            }
            finally
            {
                SprinklerJumpMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator SjJump() => Run("sj_jump", LabPort.At(0), 60, m => Assert.GreaterOrEqual((long)m.LabM["cleared"]!, 7L));
        [UnityTest] public IEnumerator SjHit() => Run("sj_hit", LabPort.At(1), 30, m => Assert.IsTrue((bool)m.LabM["on_porch"]!));
        [UnityTest] public IEnumerator SjGrace() => Run("sj_grace", LabPort.At(2), 30, m => Assert.GreaterOrEqual((double)m.LabM["travel_at_hit"]!, Math.Round(Math.PI * 0.5, 2)));
        [UnityTest] public IEnumerator SjDuck() => Run("sj_duck", LabPort.At(3), 60, m => Assert.AreEqual("hit", (string)m.LabM["jump_into_high"]!));
        [UnityTest] public IEnumerator SjOvertime() => Run("sj_overtime", LabPort.At(4), 120, m => Assert.AreEqual(1L, (long)m.LabM["winners"]!));
        [UnityTest] public IEnumerator SjMatch() => Run("sj_match", LabPort.At(5), 400, m => Assert.AreEqual(1L, (long)m.LabM["winners"]!));

        /// <summary>P4-SJ-01, game.gd:186-187 + :762-767 sj_big: the host and 15 bots (16, the lobby cap) play the whole
        /// match; one winner; the results card lists all 16.</summary>
        [UnityTest]
        public IEnumerator SjBig()
        {
            GameSession? gs = null;
            yield return Run("sj_big", LabPort.At(6), 600, m =>
            {
                Assert.AreEqual(1L, (long)m.LabM["winners"]!, "one winner");
                Assert.AreEqual(16L, (long)m.LabM["players"]!, "16 players");
                gs = (GameSession)m.Game;
                var c = gs.LastCard;
                Assert.IsNotNull(c, "the results card");
                Debug.Log("PCLAB sj_big card: " + c!.Line());
                Assert.AreEqual(16, c.Rows.Count, "the card lists all 16");
                var names = new HashSet<string>();
                foreach (var r in c.Rows)
                    names.Add(r.Name);
                Assert.AreEqual(16, names.Count, "16 different people on it");
            });
        }
    }
}
