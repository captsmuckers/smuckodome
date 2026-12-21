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
    /// LINE TOWER WARS labs (line_tower_wars.gd:3837-4135; P4-TW-40 / 44) on LtwMode + Core LtwRules, a host (pid 1)
    /// ticked by hand at 60 Hz. Godot 4.7.2 headless --fixed-fps 60 (LAB_PORT 7872) numbers are in each test's text.
    /// No simulation speed-up: the whole-match lab runs at 1x and is Slow.
    /// </summary>
    public class LtwLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<LtwMode> check, string godot)
        {
            TowerWarsModeBase.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(6), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("ltw");
                var m = (LtwMode)srv.Session.Mode!;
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

        static bool Ok(LtwMode m) => m.LabM.TryGetValue("ok", out var v) && v is bool b && b;

        [UnityTest]
        public IEnumerator LtwSend() => Run("ltw_send", 10, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "sent_ok, locked_refused, gold_after 76, income 14, queued_next 3, queued_self 0, payout 14, lane1_out, new_target 2, ok");

        [UnityTest]
        public IEnumerator LtwEcon() => Run("ltw_econ", 10, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "gnomes_sent 20, stock_left 0, refused out of stock (next in 1s), stock_refilled 2, victim_lives 18, sender_lives 22, catchup_gold 25, capped 40, ok");

        [UnityTest]
        public IEnumerator LtwPath() => Run("ltw_path", 150, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "row_built 10, row_refused 1, straight 17.0, maze_len 96.4, path_open, towers 80, gnome_walk_s 79.8, lives 19, ok");

        [UnityTest]
        public IEnumerator LtwKill() => Run("ltw_kill", 170, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "killed 29, lives 20, bounty 64, ok");

        [UnityTest]
        public IEnumerator LtwLoad() => Run("ltw_load", 45, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "lanes 16, ents 16, peak_creeps 72, peak_bytes 780, kbps_per_client 7.6, ok");

        [UnityTest, Category("Slow")]
        public IEnumerator LtwNet() => Run("ltw_net", 85, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "peak_pests 113, bytes_s 13301, ok");

        /// <summary>ltw_build, the server half (the HUD half: box select, group orders, double-click, is the PC handoff's).</summary>
        [UnityTest]
        public IEnumerator LtwSfx() => Run("ltw_sfx", 60, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "fired >= 3, a zap, a pop, a gold tick, a leak, the truck's horn, a payout and research done (ok)");

        [UnityTest]
        public IEnumerator LtwBuild() => Run("ltw_build", 12, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "site_busy, cancel_build_refund 45, cancel_build_gone, no_fire_while_building, built_then_fires, up_started, up_twice already upgrading, "
            + "cancel_up_refund 20, cancel_up_kept, up_level_during 1, up_level_after 2, up_spent 35, ok (+ HUD half: box_selected 6, group_paid 120, dbl_selected 2)");

        [UnityTest]
        public IEnumerator LtwBranch() => Run("ltw_branch", 10, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "before_research research it first, research '', again already researching, during research it first, researched [2,2,2], branch_req '', "
            + "levels [5,4,5], names [BUG ZAPPER, BOUNCE HOUSE, SNOW CONE MACHINE], maxed already maxed, sell_back 378, zapped 3, bounced 2, chilled, ok");

        /// <summary>One yard per race, all built, upgraded and branched, then a mixed tier I-III wave (up to 150 s).
        /// The specials are read off the pests (Core's OnHit has no lab hook); the client sfx tally is not checked.</summary>
        [UnityTest]
        public IEnumerator LtwRaces() => Run("ltw_races", 160, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "races [backyard/garden/garage/kitchen/pool built 44 branched 44, kills 51/54/51/70/51, lost 0], specials {amp [garage], aura [garage, pool], "
            + "chill [backyard, garden, kitchen], dot [garden, kitchen], gold [garden], slow [all 5], stun [kitchen, pool]}, sfx (not ported), ok");

        /// <summary>A whole bot match at 1x (Godot runs it at 6x): a winner by elimination in 8-35 minutes, no clock.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator LtwBots() => Run("ltw_bots", 36 * 60, m => Assert.IsTrue(Ok(m), GdJson.Stringify(m.LabM)),
            "winner Lab, last yard standing, sim_min 16.1 (6x), outs 3, out_min [-1,9.5,13.2,16.1], tier_sends [243,78,8], towers [80,56,76,80]");
    }
}
