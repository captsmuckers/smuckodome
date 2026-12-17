using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.TowerWars;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// LINE TOWER WARS labs (line_tower_wars.gd:3837-4135; P4-TW-40 / 44) on TltwMode + Core LtwRules, a host (pid 1)
    /// ticked by hand at 60 Hz. Godot 4.7.2 headless --fixed-fps 60 (LAB_PORT 7872) numbers are in each test's text.
    /// No simulation speed-up: the whole-match lab runs at 1x and is Slow.
    /// </summary>
    public class TltwLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<TltwMode> check, string godot)
        {
            TowerWarsModeBase.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(7), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("tltw");
                var m = (TltwMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 240 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                Debug.Log("PCLAB " + lab + " " + GdJson.Stringify(m.LabM) + " game_s=" + (ticks / 60.0).ToString("F1") + "   (Godot: " + godot + ")");
                Assert.IsTrue(m.LabDone, lab + " never reported: " + GdJson.Stringify(m.LabM));
                check(m);
            }
            finally
            {
                TowerWarsModeBase.LabOverride = "";
            }
        }

        static bool Ok(TltwMode m) => m.LabM.TryGetValue("ok", out var v) && v is bool b && b;

        [UnityTest]
        public IEnumerator TltwPath() => Run("tltw_path", 130, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "wall_built 6, wall_refused 1, maze_steps 57, towers 42, leaked 5, walk_s 53.1, trap_refused (the path line), ok");

        [UnityTest]
        public IEnumerator TltwBuild() => Run("tltw_build", 5, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "own \"\", mate \"\", enemy not your team's yard, mate_upgrades_mine \"\", mate_cant_sell, level 2, new_owner_sells, ok");

        [UnityTest]
        public IEnumerator TltwTowers() => Run("tltw_towers", 170, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "sent 18, killed 18, leaked 0, bounty 52, towers 35, drone_kills_hoses 4, drone_kills_grills 0, drones_leaked 4, ok");

        [UnityTest]
        public IEnumerator TltwEcon() => Run("tltw_econ", 5, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "gnome_sends 15, refused out of stock (next in 1s), stock_refilled 2, my_team 1, their_team -1, fire_vs_fur 160, fire_vs_ceramic 70, ok");

        /// <summary>Construction sites, cancel refunds, upgrades after UP_T, group orders (the many-request the HUD sends; the
        /// drag box / double-click halves are the PC handoff's).</summary>
        [UnityTest]
        public IEnumerator TltwWork() => Run("tltw_work", 20, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "site_busy, cancel_build_refund 30, cancel_build_gone, client_sees_busy, no_fire_while_building, built_then_fires, up_started, up_twice already upgrading, "
            + "cancel_up_refund 50, cancel_up_kept, up_level_during 1, up_level_after 2, up_spent 95, group_upgrading 6, group_paid 90, group_level2 6, "
            + "group_left_after_sell 0 (+ HUD: box_selected 6, box_kind 0, still_selected 6, dbl_selected 2), ok");

        [UnityTest]
        public IEnumerator TltwBranch() => Run("tltw_branch", 5, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "before_research research it first, research \"\", again already researching, researched [2,2,2], branch_req \"\", levels [5,4,5], "
            + "names [BUG ZAPPER, BOUNCE HOUSE, SOAKER CANNON], maxed, zapped 3, bounced 2, chilled, ok");

        [UnityTest]
        public IEnumerator TltwSend() => Run("tltw_send", 5, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "income_up 2, across 2, across_mate 3, log [Lab: 3 GARDEN GNOMES], chip \"\", party_chip 40, party_yards 3, host_income_party 1, "
            + "price_1 60, price_3 180, price_6 360, ok");

        /// <summary>Five RED yards, one per builder race: maze, level 3, research, both branches, a mixed wave; every special
        /// lands (Unity counts the on-hit keys from each tower's one forced shot: the Core's _on_hit has no lab block).</summary>
        /// <summary>tltw_sfx (P4-TW-29): the sounds on the host's client side.</summary>
        [UnityTest]
        public IEnumerator TltwSfx() => Run("tltw_sfx", 130, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "fired >= 3, pop, gold, leak alarm, flamingo, whistle, wave, payout, research, till (ok)");

        [UnityTest]
        public IEnumerator TltwRaces() => Run("tltw_races", 160, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "every race built 30 branched 30 kills 24, lost 0, specials dot [garden,kitchen], stun [kitchen], amp [garage], aura [garage,pool], "
            + "gold [garden], slow [all 5], chill [backyard,garden,kitchen], ok");

        [UnityTest, Category("Slow")]
        public IEnumerator TltwNet() => Run("tltw_net", 85, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "bytes_s 5460, pests 63, towers 39, state_max 680, snap_max 748 (Godot pace 2; here pace 1 from 5:00 with 1,500 gold a lot, the peak pests asserted), ok");

        /// <summary>16 bot yards for 90 s of game time (Godot: pace 4, 6 game minutes; here pace 1 from 5:00 with 1,500 gold a
        /// yard): the mode's server tick under 8 ms on average, over 50 pests, both packets under STATE_MAX.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator Tltw6v6() => Run("tltw_6v6", 95, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "yards 16, peak_pests 318, avg_ms 2.31, max_ms 72.79, ents 272, towers 256, state_max 880, snap_max 1024, snap_bytes 2050 (pace 4), ok");

        /// <summary>A whole 3v3 bot match at pace 1 (Godot runs pace 2): a winner by flamingos.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator Tltw3v3() => Run("tltw_3v3", 61 * 60, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "winner 0 by lives, game_min 21.6 (pace 2), towers [126,126], kills [1456,1529], leaks [90,87], lives [71,0], waves 37");
    }
}
