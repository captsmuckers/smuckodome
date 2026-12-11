using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>THE BIG SPIN (P4-CAS-30): casino_games' Big Spin half (casino_lab.gd:1084-1103), casino_buttons' spin stage
    /// (:2176-2195), casino_fair_shared's Big Spin steps (fair_lab.gd:365-406) and casino_net's late joiner's wheel
    /// (pass_lab.gd:256-269). The odds (every segment lands as often as its share) are Core goldens (WheelRules.LabWeights).</summary>
    public partial class CasinoLabTests
    {
        static SpinTable SpinOf(Casino c) => (SpinTable)c.Tables[SpinTable.Tid];

        /// <summary>casino_games' Big Spin: the keypad starts at 25, seg0 puts 25 on 2x, SPIN (only me riding) spins at once at
        /// a random 12-15 rad/s; it settles right (2x pays 50 back) and stops where the 1D sim says.</summary>
        [UnityTest]
        public IEnumerator SpinGames() => Run("casino_games_spin", 10, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var T = SpinOf(c);
            if (lab.At(0.3))
            {
                var w = c.WalletOf(1)!;
                w.Chips = 1000;
                w.Earned = 10;
                y.Respawn(me, SpinTable.StandPos() + new Vec3(1.2f, 0.1f, 0));   // at the stand
            }
            else if (lab.At(0.52))
                m["spin_bet_press"] = Bpt(c, 1, "spin", "seg0");
            else if (lab.At(0.7))
                m["spin_bet"] = c.HeldOn("spin", 1);
            else if (lab.At(1.01))
                m["spin_press"] = Bpt(c, 1, "spin", "spin");
            else if (lab.At(1.7))
            {
                m["spinning"] = T.Phase;
                m["spin_speed"] = T.SpinSpeed;
                m["_x"] = (long)T.Result;
            }
            else if (lab.At(7.0))   // (Godot looks at 14.5; the spin is over by 6.4 at most)
            {
                long x = (long)m["_x"]!;
                m["spin_done"] = T.Phase != "spin";
                m["spin_paid_right"] = c.ChipsOf(1) == 1000 - 25 + (x == 0 ? 50 : 0);
                m["spin_matches_sim"] = WheelRules.SegAt(T.Layout, T.Angle) == x;
                lab.Ok = (string)m["spin_bet_press"]! == "" && (string)m["spin_press"]! == "" && (long)m["spin_bet"]! == 25 && (string)m["spinning"]! == "spin"
                    && (double)m["spin_speed"]! > 4.0 && (bool)m["spin_done"]! && (bool)m["spin_paid_right"]! && (bool)m["spin_matches_sim"]!;
                lab.Done = true;
            }
        }, "spin_bet_press \"\", spin_bet 25, spin_press \"\", spinning spin, spin_speed 12.28 (random 12-15), spin_done, spin_paid_right, spin_matches_sim, ok", prebuilt: true);

        /// <summary>casino_buttons' Big Spin stage: 50 on 4x and 50 on 2x by the keypad, SPIN; no bets while it turns; paid right.</summary>
        [UnityTest]
        public IEnumerator SpinButtons() => Run("casino_buttons_spin", 12, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var T = SpinOf(c);
            if (lab.At(0.2))
            {
                c.WalletOf(1)!.Chips = 1000;
                y.Respawn(me, SpinTable.StandPos() + new Vec3(1.2f, 0.1f, 0));
            }
            else if (lab.At(0.5))
            {
                var r = new List<object?>();
                foreach (var b in new[] { "kC", "k5", "k0", "seg1", "seg0", "spin" })   // 50 on 4x, 50 on 2x, SPIN
                    r.Add(Bpt(c, 1, "spin", b));
                m["spin_presses"] = r;
                m["spin_held"] = c.HeldOn("spin", 1);
                m["spin_late_bet"] = Bpt(c, 1, "spin", "seg2");   // betting's closed while it spins
            }
            else if (lab.T > 0.5 && T.Phase == "show" && !m.ContainsKey("spin_paid"))
            {
                int res = T.Result;
                long want = 900 + (res == 0 || res == 1 ? WheelRules.WinOf(res, 50) : 0);
                m["spin_result"] = WheelRules.SegNames[res];
                m["spin_paid"] = c.ChipsOf(1) == want;
                var pr = (List<object?>)m["spin_presses"]!;
                lab.Ok = pr.TrueForAll(x => (string)x! == "") && (long)m["spin_held"]! == 100 && (string)m["spin_late_bet"]! == "disabled" && (bool)m["spin_paid"]!;
                lab.Done = true;
            }
        }, "spin_presses [\"\",\"\",\"\",\"\",\"\",\"\"], spin_held 100, spin_late_bet disabled, spin_result 4x (random), spin_paid", prebuilt: true);

        /// <summary>casino_fair_shared's Big Spin: SPIN with nothing riding is refused; with someone else riding my SPIN starts
        /// last bets (they can still bet), theirs spins it; next round, last bets running out spin it by themselves.</summary>
        [UnityTest]
        public IEnumerator SpinFairShared() => Run("casino_fair_shared_spin", 25, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var T = SpinOf(c);
            if (lab.At(0.2))
            {
                c.WalletOf(1)!.Chips = 1000;
                y.Respawn(me, SpinTable.StandPos() + new Vec3(0.9f, 0.1f, 0));
                Dummy(gs, 971, SpinTable.StandPos() + new Vec3(0.9f, 0.1f, 0.5f));
                Dummy(gs, 972, SpinTable.StandPos() + new Vec3(0.9f, 0.1f, -0.5f));
            }
            else if (lab.At(0.6))
            {
                c.WalletOf(971)!.Chips = 1000;   // (a lab account; casino_lab's bots get theirs the same way)
                c.WalletOf(972)!.Chips = 1000;
                m["bystander_spin"] = Bpt(c, 972, "spin", "spin");
                foreach (var b in new[] { "kC", "k2", "k5", "seg0" })
                    Bpt(c, 1, "spin", b);
                foreach (var b in new[] { "kC", "k5", "k0", "seg1" })
                    Bpt(c, 971, "spin", b);
                m["me_spin"] = Bpt(c, 1, "spin", "spin");
                m["after_me"] = T.Phase;
                m["last_call"] = T.CallT > 0.0;
                m["other_bets_late"] = Bpt(c, 971, "spin", "seg2");   // (last bets: still open)
                m["other_spin"] = Bpt(c, 971, "spin", "spin");
                m["after_all"] = T.Phase;
            }
            else if (lab.T > 1.0 && T.Phase == "bets" && !m.ContainsKey("lc_waiting"))
            {
                foreach (var b in new[] { "kC", "k2", "k5", "seg0" })
                    Bpt(c, 1, "spin", b);
                Bpt(c, 971, "spin", "seg1");
                Bpt(c, 1, "spin", "spin");
                m["lc_waiting"] = T.Phase == "bets" && T.CallT > 0.0;
                T.CallT = 0.05;
                m["_t"] = lab.T;
            }
            else if (m.ContainsKey("_t") && lab.T > (double)m["_t"]! + 0.3)
            {
                m["lc_spun"] = T.Phase == "spin";
                lab.Ok = (string)m["bystander_spin"]! == "disabled" && (string)m["me_spin"]! == "" && (string)m["after_me"]! == "bets" && (bool)m["last_call"]!
                    && (string)m["other_bets_late"]! == "" && (string)m["other_spin"]! == "" && (string)m["after_all"]! == "spin" && (bool)m["lc_waiting"]! && (bool)m["lc_spun"]!;
                lab.Done = true;
            }
        }, "bystander_spin disabled, me_spin \"\", after_me bets, last_call, other_bets_late \"\", other_spin \"\", after_all spin, lc_waiting, lc_spun", prebuilt: true);

        /// <summary>casino_net's late joiner's wheel: the state alone puts the resting wheel where it stopped (2.0), and a joiner
        /// mid-spin plays the same spin that far along (1.5 s).</summary>
        [UnityTest]
        public IEnumerator SpinLateJoiner() => Run("casino_net_spin", 6, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var T = SpinOf(c);
            if (lab.At(0.3))
            {
                T.Angle = 2.0;
                T.SpinT = -1.0;
                T.ShownAngle = 0.0;
                T.OnMsg("_c_state", new List<object?> { T.State() });
                m["wheel_rest"] = Math.Round(T.ShownAngle, 3);   // 2.0
                m["_seen"] = (long)T.SpinsSeen;
                T.Spin(1);
                T.Timer -= 1.5;   // (1.5 s into the spin)
                T.OnJoin(1);
            }
            else if (m.ContainsKey("_seen") && !m.ContainsKey("wheel_join_t") && T.SpinsSeen >= (long)m["_seen"]! + 2)
            {
                m["wheel_join_t"] = Math.Round(T.SpinT, 2);   // the joiner's copy (the last _c_spin in): ~1.5
                lab.Ok = (double)m["wheel_rest"]! == 2.0 && Math.Abs((double)m["wheel_join_t"]! - 1.5) < 0.1;
                lab.Done = true;
            }
        }, "wheel_rest 2.0, wheel_join_t 1.5", prebuilt: true);
    }
}
