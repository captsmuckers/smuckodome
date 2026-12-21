using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.UI;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// casino_leave (casino_lab.gd:3082-3164; the owner's roulette playtest, 2026-11-29), host-only as in Godot: the host
    /// is both the server and the client whose machine camera (CAS-23) is checked, driven by hand every tick (LabDrive,
    /// ClientStep / ClientTick / CamTick).
    ///   mask      aiming at a button masks the body's grab (ButtonMask ~2), and it comes back after (-1)
    ///   leave     LeaveMachine gives the camera back and it stays given back at that table (even while it spins, a bet
    ///             of mine riding, me right there) until I press one of its buttons again
    ///   teleport  UNSTUCK (LobbyMode.Unstuck: LetGo + a jump in position) lets go; coming back near doesn't re-take it,
    ///             not even while it spins (bystander)
    ///   result    a roulette result reaches me (LastResult, ResultsSeen) and the wallet card pops (fed as ClientUi does:
    ///             my chips and LastResultAt)
    ///   help      the Tab card down here is the casino's (on the floor) and the table's (in it).
    /// Godot's title_in ("SMUCKO'S" as the HUD title) has no Unity counterpart (no HUD title override): not checked.
    /// LabPort +17 (as the other casino labs).
    /// </summary>
    public partial class CasinoLabTests
    {
        [UnityTest]
        public IEnumerator LeaveRelease() => Run("casino_leave", 45, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var R = c.Roulette;
            var B = c.Btn;
            B.LabDrive = true;
            const double dt = 1.0 / 60.0;
            B.ClientStep(dt);
            c.ClientTick(dt);
            c.CamTick(false);
            // the wallet card, as ClientUi.WalletTick feeds it
            if (!(m.TryGetValue("_wc", out var wco) && wco is WalletCard wc))
                m["_wc"] = wc = new WalletCard { Coins = -1, Casino = true };
            wc.Chips = c.Me.Chips;
            double seenRes = m.TryGetValue("_res", out var ro) && ro is double rd ? rd : -1.0;
            if (c.LastResult != null && c.LastResultAt != seenRes)
            {
                m["_res"] = c.LastResultAt;
                long net = c.LastResult.Pay - c.LastResult.Stake;
                wc.Result(net, WinFx.Big(c.LastResult.Stake, net));
            }
            wc.Tick(dt);
            var con = RouletteTable.ConSpot(1) + new Vec3(0, 1.0f, 0);
            if (lab.At(0.3))
            {
                var w = c.WalletOf(1)!;
                w.Chips = 5000;
                w.Earned = 10;
                y.Respawn(me, con);
            }
            else if (lab.At(0.6))
            {
                m["help_floor"] = c.TabCard()?.Id ?? "";
                B.SetHover(1, "roulette|c1.red");
            }
            else if (lab.At(0.75))
            {
                m["mask_on"] = me.ButtonMask == ~2;
                B.SetHover(1, "");
            }
            else if (lab.At(0.9))
            {
                m["mask_off"] = me.ButtonMask == -1;
                m["press1"] = Bpt(c, 1, "roulette", "c1.red");
            }
            else if (lab.At(1.3))
            {
                m["cam_after_press"] = c.CamBy;
                m["help_table"] = c.TabCard()?.Id ?? "";
                c.LeaveMachine();
            }
            else if (lab.At(1.5))
            {
                m["cam_after_leave"] = c.CamBy;
                m["out_server"] = B.InOf(1) == null;
                R.Timer = 0.01;   // the whistle: it spins with my bet riding, and I'm right there
            }
            else if (lab.At(2.4))
            {
                m["spinning"] = R.Phase;
                m["cam_while_spin_left"] = c.CamBy;
            }
            else if (lab.T > 2.4 && R.Phase == "bets" && !m.ContainsKey("resolved"))
            {
                m["resolved"] = true;
                m["results_seen"] = (long)c.ResultsSeen;
                var lr = c.LastResult;
                m["last_result"] = lr == null ? "" : lr.Tid + " stake " + lr.Stake + " pay " + lr.Pay;
                m["_lr_ok"] = lr != null && lr.Tid == "roulette" && lr.Stake > 0;
                // round two: press again (the camera comes back), then UNSTUCK and walk back
                m["press2"] = Bpt(c, 1, "roulette", "c1.red");
                m["t2"] = lab.T;
            }
            else if (m.ContainsKey("t2") && lab.T > (double)m["t2"]! + 0.4 && !m.ContainsKey("cam_again"))
            {
                m["cam_again"] = c.CamBy;
                y.Unstuck(me, L.At(Casino.ArriveRoom));   // (the real UNSTUCK: the foot of the stairs, by the roulette rail)
            }
            else if (m.ContainsKey("cam_again") && !m.ContainsKey("back") && lab.T > (double)m["t2"]! + 0.8)
            {
                m["back"] = true;
                m["cam_after_teleport"] = c.CamBy;
                m["out_after_teleport"] = B.At == null && B.InOf(1) == null;
                y.Respawn(me, con);
                R.Timer = 0.01;
            }
            else if (m.ContainsKey("back") && !m.ContainsKey("cam_back_spin") && R.Phase == "spin")
                m["cam_back_spin"] = c.CamBy;
            else if (m.ContainsKey("cam_back_spin") && R.Phase == "bets" && !m.ContainsKey("done"))
            {
                m["done"] = true;
                m["pops"] = new List<object?>(wc.ShownPops);
                lab.Ok = ((string)m["help_floor"]!).StartsWith("casino", StringComparison.Ordinal) && (bool)m["mask_on"]! && (bool)m["mask_off"]!
                    && (string)m["press1"]! == "" && (string)m["cam_after_press"]! == "roulette" && (string)m["help_table"]! == "casino:roulette"
                    && (string)m["cam_after_leave"]! == "" && (bool)m["out_server"]! && (string)m["spinning"]! == "spin" && (string)m["cam_while_spin_left"]! == ""
                    && (long)m["results_seen"]! >= 1 && (bool)m["_lr_ok"]! && (string)m["press2"]! == "" && (string)m["cam_again"]! == "roulette"
                    && (string)m["cam_after_teleport"]! == "" && (bool)m["out_after_teleport"]! && (string)m["cam_back_spin"]! == "" && wc.ShownPops.Count > 0;
                lab.Done = true;
            }
        }, "help_floor casino:roulette, mask_on, mask_off, press1 \"\", cam_after_press roulette, help_table casino:roulette, cam_after_leave \"\", spinning spin, "
            + "cam_while_spin_left \"\", results_seen 1, last_result roulette stake 25 pay 50, cam_again roulette, cam_after_teleport \"\", cam_back_spin \"\", "
            + "pops [+5,000, -25, +50, -25, +50], title_in SMUCKO'S (no Unity HUD title), ok", prebuilt: true);
    }
}
