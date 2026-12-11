using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Casino;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// casino_enter (casino_lab.gd:3165-3297; the owner, 2026-11-29: "Looking at a game the only prompt should be 'Play' ...
    /// and only then should I be able to look closer at the buttons"), host-only as in Godot: the host's own client half
    /// (LabDrive: LocalTick with a camera ray from the head, ClientStep / ClientTick / CamTick every tick).
    ///   outside   aiming at a roulette console's button picks its PLAY zone: "[LMB] Play  ROULETTE", no button name, no
    ///             outline, no camera, the prompt line empty ("="); the Big Spin's wheel is its PLAY zone too
    ///   refused   a press on a table I haven't entered is refused ("outside")
    ///   enter     PLAY (AskEnter, the client path) puts me in console c1: the camera takes it, my body is off my own
    ///             screen; now its buttons hover (name + "[LMB] press") and press; console c0's and another table's are
    ///             still refused
    ///   leave     LeaveMachine ({jump}), walking away 6 m and UNSTUCK each take me out (client and server), back to Play
    ///   full      a console someone else is in: PLAY there puts me in the next free place in reach; a strict enter (bots,
    ///             labs) is refused ("taken").
    /// Godot's my_labels_hidden / my_labels_back count my floating Label3Ds on the self layer; Unity has no 3D labels
    /// (TODO-L2), so the same check runs on my body's drawn parts (Casino.SelfHidden: every collider-less renderer on render
    /// layer 20 while the camera is at my head, none after). Godot's out_label / in_label are the crosshair labels; Unity's
    /// are CasinoButtons.HoverCard (the prompt under the crosshair). Wheel aim: the Hooks lab's pose (the stand, high on the
    /// wheel). LabPort +17 (as the other casino labs).
    /// </summary>
    public partial class CasinoLabTests
    {
        static (int All, int Hid) EnSelf(PlayerBody me)
        {
            int all = 0, hid = 0;
            foreach (var r in me.GetComponentsInChildren<Renderer>(true))
                if (r.gameObject.GetComponent<Collider>() == null)
                {
                    all++;
                    if (r.gameObject.layer == Casino.SelfLayer)
                        hid++;
                }
            return (all, hid);
        }

        static string EnAt(CasinoButtons b) => b.At == null ? "" : b.At.Value.Tid + "|" + b.At.Value.Place;

        [UnityTest]
        public IEnumerator EnterToPlay() => Run("casino_enter", 30, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var B = c.Btn;
            B.LabDrive = true;
            const double dt = 1.0 / 60.0;
            B.ClientStep(dt);
            c.ClientTick(dt);
            c.CamTick(false);
            var con = RouletteTable.ConSpot(1) + new Vec3(0, 1.0f, 0);
            if (lab.At(0.3))
            {
                B.BuildZones();
                c.WalletOf(1)!.Chips = 5000;
                y.Respawn(me, con);
                me.Facing = new Vec3(0, 0, -1);
                m["_st"] = 0;
                m["_t"] = 0.0;
                return;
            }
            if (lab.T < 0.5 || !m.ContainsKey("_st"))
                return;
            m["_t"] = (double)m["_t"]! + dt;
            double t = (double)m["_t"]!;
            int st = (int)m["_st"]!;
            void Next()
            {
                m["_st"] = st + 1;
                m["_t"] = 0.0;
            }
            void AimAt(Vec3 at)
            {
                var eye = me.Position + new Vec3(0, (float)CasinoButtons.Eye, 0);
                B.LocalTick(me, eye, at - eye, false, false, false);
            }
            var red = B.PosOf("roulette|c1.red");
            switch (st)
            {
                case 0:   // outside, aiming right at a button: only PLAY
                    AimAt(red);
                    if (t > 0.6)
                    {
                        var hc = B.HoverCard(false);
                        m["out_hover"] = B.Hover;
                        m["out_label"] = hc?.Chip ?? "";
                        m["out_name_hidden"] = hc != null && hc.Value.Name == "";
                        m["out_outlines"] = B.HlKey == "" ? 0L : 1L;
                        m["out_cam"] = c.CamBy;
                        m["out_prompt"] = c.Prompt(me);
                        B.LabResetRate(1);
                        m["out_press"] = B.Press(1, "roulette", "c1.red");
                        Next();
                    }
                    break;
                case 1:   // the Big Spin's wheel is part of its PLAY zone
                    if (t < 0.02)
                        y.Respawn(me, SpinTable.StandPos() + new Vec3(1.2f, 0.1f, 0));
                    AimAt(L.At(CasinoRoom.Spin) + new Vec3(0, 0.9f, 0));
                    if (t > 0.6)
                    {
                        m["wheel_hover"] = B.Hover;
                        m["wheel_label"] = B.HoverCard(false)?.Chip ?? "";
                        y.Respawn(me, con);
                        Next();
                    }
                    break;
                case 2:   // PLAY: enter (the client path)
                    AimAt(red);
                    if (t > 0.5 && !m.ContainsKey("_asked"))
                    {
                        m["_asked"] = true;
                        m["enter_hover"] = B.Hover;
                        B.AskEnter(B.Hover);
                    }
                    if (t > 1.2)
                    {
                        m["in_at"] = EnAt(B);
                        var si = B.InOf(1);
                        m["in_server"] = si == null ? "" : si.Value.Tid + "|" + si.Value.Place;
                        m["in_cam"] = c.CamBy;
                        var (all, hid) = EnSelf(me);
                        m["my_body_hidden"] = new List<object?> { c.SelfHidden, (long)all, (long)hid };
                        Next();
                    }
                    break;
                case 3:   // inside: the buttons hover with their names, and press
                    AimAt(red);
                    if (t > 0.5)
                    {
                        var hcIn = B.HoverCard(false);
                        m["in_hover"] = B.Hover;
                        m["in_label"] = new List<object?> { hcIn?.Name ?? "", hcIn?.Chip ?? "" };
                        B.LabResetRate(1);
                        m["in_press"] = B.Press(1, "roulette", "c1.k5");
                        m["other_console"] = B.Press(1, "roulette", "c0.k5");
                        m["other_table"] = B.Press(1, "spin", "seg0");
                        Next();
                    }
                    break;
                case 4:   // {jump}: LeaveMachine (what the jump does)
                    if (t < 0.02)
                        c.LeaveMachine();
                    AimAt(red);
                    if (t > 0.5)
                    {
                        m["jump_out"] = new List<object?> { B.At == null, B.InOf(1) == null, c.CamBy, B.Hover.StartsWith("@roulette|", StringComparison.Ordinal) };
                        var (_, hidBack) = EnSelf(me);
                        m["my_body_back"] = new List<object?> { c.SelfHidden, (long)hidBack };
                        B.LabResetRate(1);
                        m["jump_press"] = B.Press(1, "roulette", "c1.k5");
                        B.AskEnter("@roulette|c1");
                        Next();
                    }
                    break;
                case 5:   // walk away (6 m): out again, client and server
                    if (t < 0.02)
                    {
                        m["walk_in"] = B.At?.Tid ?? "";
                        y.Respawn(me, con + new Vec3(0, 0, 6.0f));
                    }
                    AimAt(red);
                    if (t > 1.0)
                    {
                        m["walk_out"] = new List<object?> { B.At == null, B.InOf(1) == null, c.CamBy };
                        y.Respawn(me, con);
                        Next();
                    }
                    break;
                case 6:   // UNSTUCK: out
                    AimAt(red);
                    if (t > 0.3 && !m.ContainsKey("_in3"))
                    {
                        m["_in3"] = true;
                        B.AskEnter("@roulette|c1");
                    }
                    if (t > 0.8 && !m.ContainsKey("_stuck"))
                    {
                        m["_stuck"] = true;
                        m["unstuck_in"] = B.At?.Tid ?? "";
                        y.Unstuck(me, L.At(Casino.ArriveRoom));
                    }
                    if (t > 1.4)
                    {
                        m["unstuck_out"] = new List<object?> { B.At == null, B.InOf(1) == null, c.CamBy };
                        Next();
                    }
                    break;
                case 7:   // full: a cousin is in blackjack place 0; PLAY there gets the next free place; strict is refused
                    if (t < 0.02)
                    {
                        Dummy(gs, 905, BjSeats.SeatPos(0) + new Vec3(0, 1.0f, 0));
                        y.Respawn(me, BjSeats.SeatPos(0) + new Vec3(0.25f, 1.0f, 0.1f));
                    }
                    if (t > 0.3 && !m.ContainsKey("_cousin"))
                    {
                        m["_cousin"] = true;
                        m["cousin_in"] = B.Enter(905, "blackjack", "s0", true);
                        B.LabResetRate(1);
                        m["strict_taken"] = B.Use(1, "blackjack", "s0.play");
                        B.AskEnter("@blackjack|s0");
                    }
                    if (t > 1.0)
                    {
                        m["full_at"] = EnAt(B);
                        m["full_cam"] = c.CamBy;
                        Next();
                    }
                    break;
                default:
                {
                    var hidden = (List<object?>)m["my_body_hidden"]!;
                    var back = (List<object?>)m["my_body_back"]!;
                    var inl = (List<object?>)m["in_label"]!;
                    var jo = (List<object?>)m["jump_out"]!;
                    var wo = (List<object?>)m["walk_out"]!;
                    var uo = (List<object?>)m["unstuck_out"]!;
                    string fa = (string)m["full_at"]!;
                    lab.Ok = (string)m["out_hover"]! == "@roulette|c1" && ((string)m["out_label"]!).Contains("Play") && ((string)m["out_label"]!).Contains("ROULETTE")
                        && (bool)m["out_name_hidden"]! && (long)m["out_outlines"]! == 0 && (string)m["out_cam"]! == "" && (string)m["out_prompt"]! == "=" && (string)m["out_press"]! == "outside"
                        && (string)m["wheel_hover"]! == "@spin|" && ((string)m["wheel_label"]!).Contains("Play")
                        && (string)m["enter_hover"]! == "@roulette|c1" && (string)m["in_at"]! == "roulette|c1" && (string)m["in_server"]! == "roulette|c1" && (string)m["in_cam"]! == "roulette"
                        && (bool)hidden[0]! && (long)hidden[1]! == (long)hidden[2]! && !(bool)back[0]! && (long)back[1]! == 0
                        && (string)m["in_hover"]! == "roulette|c1.red" && (string)inl[0]! == "BET ON RED" && ((string)inl[1]!).Contains("press") && !((string)inl[1]!).Contains("Play")
                        && (string)m["in_press"]! == "" && (string)m["other_console"]! == "outside" && (string)m["other_table"]! == "outside"
                        && (bool)jo[0]! && (bool)jo[1]! && (string)jo[2]! == "" && (bool)jo[3]! && (string)m["jump_press"]! == "outside"
                        && (string)m["walk_in"]! == "roulette" && (bool)wo[0]! && (bool)wo[1]! && (string)wo[2]! == ""
                        && (string)m["unstuck_in"]! == "roulette" && (bool)uo[0]! && (bool)uo[1]! && (string)uo[2]! == ""
                        && (string)m["cousin_in"]! == "" && (string)m["strict_taken"]! == "taken" && fa.StartsWith("blackjack|", StringComparison.Ordinal)
                        && fa != "blackjack|" && fa != "blackjack|s0" && (string)m["full_cam"]! == "blackjack";
                    lab.Done = true;
                    break;
                }
            }
        }, "out_hover @roulette|c1, out_label [LMB] Play  ROULETTE, out_name_hidden, out_outlines 0, out_cam \"\", out_prompt =, out_press outside, wheel_hover @spin|, "
            + "wheel_label [LMB] Play  THE BIG SPIN, enter_hover @roulette|c1, in_at roulette c1, in_server c1, in_cam roulette, my_labels_hidden [1, 1], my_labels_back 0, "
            + "in_hover roulette|c1.red, in_label [BET ON RED, [LMB] press, \"\"], in_press \"\", other_console outside, other_table outside, jump_out [true, true, \"\", true], "
            + "jump_press outside, walk_in roulette, walk_out [true, true, \"\"], unstuck_in roulette, unstuck_out [true, true, \"\"], cousin_in \"\", strict_taken taken, "
            + "full_at blackjack s1, full_cam blackjack, ok", prebuilt: true);
    }
}
