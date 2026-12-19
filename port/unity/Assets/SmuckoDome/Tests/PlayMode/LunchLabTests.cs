using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.LunchWars;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-LW-41..46: the Lunch Wars labs (lunch_wars.gd 4735-6183) on Core LunchRules, as a host (pid 1) ticked by
    /// hand. Godot master 45798bdb baselines (headless, --fixed-fps 60, ports 7870-7884):
    /// lunch_siege wave1 [[5,5],[5,5]], broken_by_40s 14, tanks 4, supply [22,17,0];
    /// lunch_pick teammate_refused "disabled", enemy_same_ok "", hero kev, random_bonus 50, all_picked, gates_open;
    /// lunch_tower fortified 50 / open 100 / backdoor 25, shoots_toy_first, switched_to_kid, the lock order;
    /// lunch_heist grabbed, carry_speed 3.58, carry_time 24.3, winner 0; lunch_repair fell_dist 3.04, hp 0.5, snapped;
    /// lunch_sends queued 4, income_up 1, wallet 165, sent_spawned 4; lunch_steal grab_t 1.7, t 25.1, winner 0;
    /// lunch_ping answered 2, d0 134.6, d1 47.7, omw 1; lunch_walkie from_x -44, landed_x 6.4, landed_t 3.2;
    /// lunch_pot candy / bat / pads / sell_back 80 / brace cooldown / braced_dmg 44 / bot_builds ok;
    /// lunch (130 s, 3 v 3 bots) casts 23, attacks 151, levels 2-3, gold 264-341; lunch_lane avg_gold 611, lv_4min 4-5;
    /// lunch_endgame winner 0 at 794 s.</summary>
    public class LunchLabTests
    {
        static IEnumerator Run(string lab, ushort port, double maxSecs, Action<LunchWarsMode> check)
        {
            LunchWarsMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("lunch");
                var m = (LunchWarsMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM) + " relays=" + GdJson.Stringify(m.Relays) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(m.LabM));
                Assert.AreEqual(true, m.LabM["ok"], lab + ": " + GdJson.Stringify(m.LabM));
                check(m);
            }
            finally
            {
                LunchWarsMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator LunchSiege() => Run("lunch_siege", LabPort.At(0), 140, m =>
        {
            Assert.GreaterOrEqual((long)m.LabM["broken_by_40s"]!, 2L);
            Assert.Greater(m.Relays.Get("shot:brick", 0L), 0L, "lobbers threw bricks");
            Assert.Greater(m.Relays.Get("sfx:lw_toy_pop", 0L), 0L, "toys broke");
        });

        [UnityTest] public IEnumerator LunchPick() => Run("lunch_pick", LabPort.At(1), 60, m =>
        {
            Assert.AreEqual("disabled", m.LabM["teammate_refused"]);
            Assert.AreEqual(50L, m.LabM["random_bonus"]);
        });

        [UnityTest] public IEnumerator LunchTower() => Run("lunch_tower", LabPort.At(2), 20, m =>
        {
            Assert.AreEqual(25.0, (double)m.LabM["backdoor_dmg"]!, 1e-6);
        });

        [UnityTest] public IEnumerator LunchHeist() => Run("lunch_heist", LabPort.At(3), 90, m =>
        {
            Assert.AreEqual(1L, m.LabM["thief"]);
            Assert.Less((double)m.LabM["carry_time"]!, 60.0);
            CollectionAssert.AreEqual(new[] { m.R.TowersDown[0], m.R.TowersDown[1] }, m.TeamScore(), "the card's score is towers taken, not walls up");
        });

        [UnityTest] public IEnumerator LunchRepair() => Run("lunch_repair", LabPort.At(4), 30, m =>
        {
            Assert.AreEqual(0.5, (double)m.LabM["hp"]!, 1e-6);
        });

        [UnityTest] public IEnumerator LunchSends() => Run("lunch_sends", LabPort.At(5), 20, m =>
        {
            Assert.AreEqual(4L, m.LabM["sent_spawned"]);
            Assert.AreEqual(165L, m.LabM["wallet"]);
        });

        [UnityTest] public IEnumerator LunchSteal() => Run("lunch_steal", LabPort.At(6), 200, m =>
        {
            Assert.AreEqual(0L, m.LabM["winner"]);
        });

        [UnityTest] public IEnumerator LunchPing() => Run("lunch_ping", LabPort.At(7), 30, m =>
        {
            Assert.AreEqual(2L, m.LabM["answered"]);
            Assert.AreEqual(0L, m.LabM["enemy_answered"]);
        });

        [UnityTest] public IEnumerator LunchWalkie() => Run("lunch_walkie", LabPort.At(8), 30, m =>
        {
            Assert.AreEqual(1L, m.LabM["walkies"]);
        });

        [UnityTest] public IEnumerator LunchPot() => Run("lunch_pot", LabPort.At(12), 20, m =>
        {
            Assert.AreEqual(80L, m.LabM["sell_back"]);
            Assert.AreEqual("ok", m.LabM["bot_builds"]);
        });

        /// <summary>lunch: a 130 s 3 v 3 of bots (the host on autopilot): everyone picks, casts, attacks, toys break.</summary>
        [UnityTest, Category("Slow")] public IEnumerator LunchMatch() => Run("lunch", LabPort.At(9), 200, m =>
        {
            Assert.Greater((long)((GdDict<string, object?>)m.LabM["heroes"]!)["casts"]!, 0L);
        });

        /// <summary>lunch_6v6: 110 s of 6 v 6 bots (12 bodies, the supply cap's load).</summary>
        [UnityTest, Category("Slow")] public IEnumerator Lunch6v6() => Run("lunch_6v6", LabPort.At(13), 180, m =>
        {
            Assert.AreEqual(12, ((System.Collections.Generic.List<object?>)m.LabM["gold_per_kid"]!).Count);
        });

        /// <summary>lunch_lane: the pace at 4:00 (levels 2..7, average gold 250..700).</summary>
        [UnityTest, Category("Slow")] public IEnumerator LunchLane() => Run("lunch_lane", LabPort.At(10), 300, m => { });

        /// <summary>lunch_endgame: from 10:00 with level-10 bots and a broken lane, a team steals before the bell.</summary>
        [UnityTest, Category("Slow")] public IEnumerator LunchEndgame() => Run("lunch_endgame", LabPort.At(11), 660, m =>
        {
            Assert.GreaterOrEqual((long)m.LabM["winner"]!, 0L);
        });
    }
}
