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
        static readonly (string Id, string Rows)[] Games = { ("sprinkler_jump", "rounds,bots"), ("patio_panic", "rounds,bots"), ("driveway_hockey", "rounds,bots"), ("driveway_avalanche", "it,rounds,bots"), ("bucket_brigade", "rounds,bots"), ("yard_sale", "rounds,bots"), ("fuse_box", "rounds,bots"), ("lawn_chairs", "rounds,bots") };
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
            using var srv = SessionPeer.Server(7814, dedicated: false, modes: new ModeRegistry());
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
    }
}
