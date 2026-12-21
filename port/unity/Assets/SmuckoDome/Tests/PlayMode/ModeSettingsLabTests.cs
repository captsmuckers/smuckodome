using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using SmuckoDome.Game.Modes;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-S-LAB-02 (+ P4-SJ-02): round_settings_lab.gd's &lt;id&gt;_settings lab per round game. The values go into the
    /// server's settings store (PrematchNode.Store, Core SettingsStore over the META rows; round_settings_lab.gd:47-48
    /// _put), which mode.Setting() reads. _first (:63-94): the rows list from the schema; _rounds (:95-123) through the
    /// real round flow (lab_quiet, rounds ended by hand) instead of poking the machine's private state; _it (:124-146)
    /// and the level-reload rows (:147-167) run for games that declare them (none of the ported ones yet: skipped there).
    /// </summary>
    public class ModeSettingsLabTests
    {
        /// <summary>Round games ported so far, with the rows Godot's lab printed for them ("rows").</summary>
        static readonly (string Id, string Rows)[] Games = { ("sprinkler_jump", "rounds,bots"), ("patio_panic", "rounds,bots"), ("driveway_hockey", "rounds,bots"), ("driveway_avalanche", "it,rounds,bots"), ("bucket_brigade", "rounds,bots"), ("yard_sale", "rounds,bots"), ("fuse_box", "rounds,bots"), ("lawn_chairs", "rounds,bots"), ("mow_your_stripes", "level,rounds,bots"), ("grandmas_nap", "level,it,rounds,bots"), ("cookout_line", "rounds,bots"), ("prop_hunt", "level,it,rounds,round_time,bots"), ("critter_court", "level,rounds,bots") };
        static IEnumerable<string> GameIds() { foreach (var g in Games) yield return g.Id; }

        static void Until(SessionPeer s, Func<bool> c, double maxS = 30)
        {
            for (int i = 0; i < maxS * 60 && !c(); i++)
                s.Session.Tick();
        }

        static RoundModeBase Load(SessionPeer s, string id)
        {
            s.Session.ServerLoadMode(id);
            var rm = (RoundModeBase)s.Session.Mode!;
            rm.Rounds.LabQuiet = true;
            return rm;
        }

        static void Put(SessionPeer s, string id, object? v) => s.Session.PrematchN!.Store.Values[id] = v;

        /// <summary>Play `wins` rounds won by the host; then: the match over? the HUD's ROUND line.</summary>
        static (bool Over, string Line) Play(SessionPeer s, RoundModeBase rm, int wins)
        {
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
        public IEnumerator RoundSettings([ValueSource(nameof(GameIds))] string id)
        {
            MemorySettings.Process.Clear();
            using var srv = SessionPeer.Server(LabPort.At(14), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var m = new Dictionary<string, object>();
            var fails = new List<string>();
            void Check(string what, bool ok, object? got = null)
            {
                m[what] = got ?? ok;
                if (!ok) fails.Add(what + " (got " + (got ?? ok) + ")");
            }
            var rm = Load(srv, id);
            var store = srv.Session.PrematchN!.Store;
            var rows = new List<string>();
            foreach (var r in store.Rows())
                rows.Add(r.Id);
            string want = Array.Find(Games, g => g.Id == id).Rows;
            Check("rows", string.Join(",", rows) == want, string.Join(",", rows));
            if (rows.Contains("rounds"))
            {
                Check("rounds_default", rm.RoundCount() == 3, rm.RoundCount());
                Put(srv, "rounds", 1L);
                Check("one_round_decided", Play(srv, rm, 1).Over);
                rm = Load(srv, id);
                Put(srv, "rounds", 5L);
                var five = Play(srv, rm, 2);
                Check("best_of_5_goes_on", !five.Over);
                if (five.Line != "")
                    Check("hud_of_5", five.Line.Contains("of 5"), five.Line);
                rm = Load(srv, id);
                Put(srv, "rounds", 3L);
                Check("best_of_3_goes_on_after_1", !Play(srv, rm, 1).Over);
                // (round_settings_lab.gd:101: a 1 vs All match plays every round; it's decided after round 3, not 2)
                Check("best_of_3_decided", Play(srv, rm, rm.Format() == Core.Modes.MatchFormat.OneVsAll ? 2 : 1).Over);
            }
            if (rows.Contains("bots"))
                Check("bots_default", Convert.ToString(srv.Session.Mode!.Setting("bots")) is string b && b != "", srv.Session.Mode!.Setting("bots"));
            var parts = new List<string>();
            foreach (var kv in m)
                parts.Add(kv.Key + "=" + kv.Value);
            Debug.Log("PCLAB " + id + "_settings: " + (fails.Count == 0 ? "ok " : "FAIL ") + string.Join(" ", parts));
            Assert.IsEmpty(fails, string.Join("; ", fails));
            yield return null;
        }

        /// <summary>mode_settings_lab.gd tug_settings (:16, probe :104-105): tug is a mode.gd game (no round machine);
        /// the defaults give wins_needed 2 / round_time 50; ROUNDS 5 and ROUND TIME 90 in the store, then the reload a
        /// level setting's change does (prematch.gd _go: switching, the same store), give 3 / 90.
        /// Godot 88febb82: before {round_time 50, wins_needed 2}, after {round_time 90, wins_needed 3}, ok.</summary>
        [UnityTest]
        public IEnumerator TugSettings()
        {
            MemorySettings.Process.Clear();
            using var srv = SessionPeer.Server(LabPort.At(1), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("tug");
            var store = srv.Session.PrematchN!.Store;
            var rows = new List<string>();
            foreach (var r in store.Rows())
                rows.Add(r.Id);
            var m0 = (SmuckoDome.Modes.TugOfWar.TugOfWarMode)srv.Session.Mode!;
            string before = GdFormat.F("wins_needed=%d round_time=%d", (long)m0.WinsNeeded, (long)m0.RoundTimeSetting);
            Put(srv, "rounds", 5L);
            Put(srv, "round_time", 90L);
            srv.Session.PrematchN!.Clock.Switching = true;
            srv.Session.ServerLoadMode("tug");
            var m1 = (SmuckoDome.Modes.TugOfWar.TugOfWarMode)srv.Session.Mode!;
            string after = GdFormat.F("wins_needed=%d round_time=%d", (long)m1.WinsNeeded, (long)m1.RoundTimeSetting);
            Debug.Log("PCLAB tug_settings: rows=" + string.Join(",", rows) + " before " + before + " after " + after);
            Assert.AreEqual("rounds,round_time,bots", string.Join(",", rows));
            Assert.AreEqual("wins_needed=2 round_time=50", before);
            Assert.AreEqual("wins_needed=3 round_time=90", after);
            yield return null;
        }

        /// <summary>mode_settings_lab.gd bridge_settings (:15, probe :102-103 Bots.on()): the bridge's only row is BOTS; the
        /// default is on, "off" in the store and the reload give bots off (no filler spawns).
        /// Godot 4.7.2: before {bots_on true}, after {bots_on false}, ok.</summary>
        [UnityTest]
        public IEnumerator BridgeSettings()
        {
            MemorySettings.Process.Clear();
            using var srv = SessionPeer.Server(LabPort.At(5), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("bridge");
            var store = srv.Session.PrematchN!.Store;
            var rows = new List<string>();
            foreach (var r in store.Rows())
                rows.Add(r.Id);
            var m0 = (SmuckoDome.Modes.TapeBridge.TapeBridgeMode)srv.Session.Mode!;
            bool before = m0.BotsOn();
            Put(srv, "bots", "off");
            srv.Session.PrematchN!.Clock.Switching = true;
            srv.Session.ServerLoadMode("bridge");
            var m1 = (SmuckoDome.Modes.TapeBridge.TapeBridgeMode)srv.Session.Mode!;
            bool after = m1.BotsOn();
            for (int i = 0; i < 60; i++)
                srv.Session.Tick();
            Debug.Log("PCLAB bridge_settings: rows=" + string.Join(",", rows) + " before bots_on=" + before + " after bots_on=" + after + " fillers=" + m1.Fillers.Count);
            Assert.AreEqual("bots", string.Join(",", rows));
            Assert.IsTrue(before, "bots on by default");
            Assert.IsFalse(after, "BOTS off in the store");
            Assert.AreEqual(0, m1.Fillers.Count, "no filler spawns");
            yield return null;
        }

        /// <summary>mode_settings_lab.gd fire_settings (:14, probe :100-101 the clock rounded up to 10 s): ROUND TIME 1:30 by
        /// default; 1:00 in the store and the reload a level setting's change does give a 60 s clock.
        /// Godot 4.7.2 (this worktree): rows round_time,bots; before {clock 90}, after {clock 60}, ok.</summary>
        [UnityTest]
        public IEnumerator FireSettings()
        {
            MemorySettings.Process.Clear();
            using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("fire");
            var store = srv.Session.PrematchN!.Store;
            var rows = new List<string>();
            foreach (var r in store.Rows())
                rows.Add(r.Id);
            for (int i = 0; i < 60; i++)
                srv.Session.Tick();
            long before = (long)Math.Ceiling(srv.Session.Mode!.TimeLeft / 10.0) * 10;
            Put(srv, "round_time", 60L);
            srv.Session.PrematchN!.Clock.Switching = true;
            srv.Session.ServerLoadMode("fire");
            for (int i = 0; i < 60; i++)
                srv.Session.Tick();
            long after = (long)Math.Ceiling(srv.Session.Mode!.TimeLeft / 10.0) * 10;
            Debug.Log("PCLAB fire_settings: rows=" + string.Join(",", rows) + " before clock=" + before + " after clock=" + after);
            Assert.AreEqual("round_time,bots", string.Join(",", rows));
            Assert.AreEqual(90L, before);
            Assert.AreEqual(60L, after);
            yield return null;
        }
    }
}
