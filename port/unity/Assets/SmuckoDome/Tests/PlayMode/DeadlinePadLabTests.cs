using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Input;
using SmuckoDome.Game.UI;
using SmuckoDome.Modes.Deadline;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-DL-60 deadline_pad (games/deadline/game.gd:9269-9513 _lab_pad / _lab_pad3) on the S-UI pad layout: a virtual
    /// gamepad, keyboard and mouse (Input System devices with queued state, Godot's parse_input_event) drive the host's
    /// real input path (InputSampler -> InputDevices -> DeadlineMode.LocalInputBits -> the server). RT fires, RB melees
    /// (no shot), X reloads / buys / revives (a button or a downed friend eats the reload), Y swaps (not while a vote
    /// runs), LT aims down sights, LB throws a TONER, B grabs, the stick click sprints; then RMB aims, G / V throw, F grabs,
    /// LMB fires, and LMB on a wall gun buys it with no shot. The card and the prompts name the device's buttons.
    /// </summary>
    public class DeadlinePadLabTests
    {
        Gamepad? _pad;
        Keyboard? _kb;
        Mouse? _ms;
        GamepadState _ps;
        readonly HashSet<Key> _keys = new HashSet<Key>();
        MouseState _mst;

        InputSettings.BackgroundBehavior _bg;
        InputSettings.EditorInputBehaviorInPlayMode _ed;

        [TearDown]
        public void Clean()
        {
            InputSystem.settings.backgroundBehavior = _bg;
            InputSystem.settings.editorInputBehaviorInPlayMode = _ed;
            foreach (InputDevice? d in new InputDevice?[] { _pad, _kb, _ms })
                if (d != null && d.added)
                    InputSystem.RemoveDevice(d);
            InputDevices.UsingPad = false;
            DeadlineMode.LabOverride = "";
            DeadlineMode.LabStartHook = null;
        }

        void PadBtn(GamepadButton b, bool down)
        {
            _ps = _ps.WithButton(b, down);
            InputSystem.QueueStateEvent(_pad!, _ps);
            InputSystem.Update();
        }

        void PadAxis(string which, float v)
        {
            if (which == "rt") _ps.rightTrigger = v; else _ps.leftTrigger = v;
            InputSystem.QueueStateEvent(_pad!, _ps);
            InputSystem.Update();
        }

        void KeyIn(Key k, bool down)
        {
            if (down) _keys.Add(k); else _keys.Remove(k);
            InputSystem.QueueStateEvent(_kb!, new KeyboardState(new List<Key>(_keys).ToArray()));
            InputSystem.Update();
        }

        void MouseIn(MouseButton b, bool down)
        {
            _mst = _mst.WithButton(b, down);
            InputSystem.QueueStateEvent(_ms!, _mst);
            InputSystem.Update();
        }

        /// <summary>Godot 4 on this PC printed the same values for every key (hip_spread 0.02 there, 0.018 here unrounded;
        /// lt_cam, the camera's zoom, is not checked here).</summary>
        [UnityTest]
        public IEnumerator Pad()
        {
            // (a batch test runner never has focus: the Input System would drop the devices' events)
            _bg = InputSystem.settings.backgroundBehavior;
            _ed = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _pad = InputSystem.AddDevice<Gamepad>("labpad");
            _kb = InputSystem.AddDevice<Keyboard>("labkb");
            _ms = InputSystem.AddDevice<Mouse>("labmouse");
            _ps = new GamepadState();
            _mst = new MouseState();
            double t = 0;
            var L = new GdDict<string, object?>();
            const double T = 8.6 + DeadlineTables.ReviveT + 0.6;
            int zid = -1;
            bool wall = false;
            yield return DeadlineFlowLabTests.Run("deadline_pad", 60, LabPort.At(3), m =>
            {
                m.S.Stage = "lab";
                var gs = (GameSession)m.Game;
                gs.Sampler = new InputSampler { IgnoreFocus = true };
                m.LabBot(900, "Kevin", Floor.Start + new Vec3(4, 0.5f, 0), false);
            }, (m, dt) =>
            {
                double t0 = t;
                t += dt;
                bool At(double x) => t0 < x && t >= x;
                var gs = (GameSession)m.Game;
                var host = m.PlayerOf(1);
                if (host == null)
                    return;
                var s = m.R.PState(1);
                var B = (SmuckoDome.Game.WorldButtons.WorldButtonsNode)m.WorldBtns;
                string wk = "m|wall.0";
                long Shots() => m.S.StatShots;
                bool HasGun(string w) { foreach (var x in s.Slots) if (x.W == w) return true; return false; }
                int LabBits()
                {
                    var c = gs.Sampler!.Controls;
                    int b = 0;
                    var acts = new[] { c.Jump, c.Grab, c.Slap, c.Use, c.Sprint, c.Brake, c.Rotate, c.Reload, c.Crouch };
                    for (int i = 0; i < acts.Length; i++)
                        if (acts[i].IsPressed()) b |= 1 << i;
                    return (int)m.LocalInputBits((Buttons)b);
                }
                if (At(0.5))
                {
                    s.Money = 20000;
                    s.Slots = new List<DlWeapon> { DeadlineRules.Weapon("P9 PISTOL") };
                    s.Cur = 0;
                    s.Reloads = 0;
                    m.Respawn(host, Floor.Start + new Vec3(0, 0.5f, 0));
                    L["_shots0"] = Shots();
                }
                // fire: RT
                if (At(1.0)) PadAxis("rt", 1f);
                if (At(1.3)) PadAxis("rt", 0f);
                if (At(1.6))
                {
                    L["pad_mode"] = InputDevices.UsingPad;
                    L["rt_shots"] = Shots() - (long)L["_shots0"]!;
                    L["_shots1"] = Shots();
                    var f = new Vec2(host.AimFlat.X, host.AimFlat.Z);
                    f = f.Length() > 0.01f ? Vec2.Normalize(f) : new Vec2(0, -1);
                    zid = m.Crowd.Spawn((int)ZKind.Intern, new DlEntry { Kind = "stairs", Pos = new Vec2(host.Position.X, host.Position.Z) + f * 1.0f }, 9999.0, 0.0);
                }
                // melee: RB (a hit on the one in front, no shot)
                if (At(1.8)) PadBtn(GamepadButton.RightShoulder, true);
                if (At(1.9)) PadBtn(GamepadButton.RightShoulder, false);
                if (At(2.2))
                {
                    L["rb_hit"] = m.Crowd.Z.ContainsKey(zid) && m.Crowd.Z[zid].Hp < 9999.0;
                    L["rb_shots"] = Shots() - (long)L["_shots1"]!;
                    if (m.Crowd.Z.ContainsKey(zid))
                        m.Crowd.Kill(zid, Vec2.Zero, 0, "", true);
                    s.Hp = s.Max;
                    L["_reloads0"] = (long)s.Reloads;
                }
                // reload: tap X
                if (At(2.6)) PadBtn(GamepadButton.West, true);
                if (At(2.7)) PadBtn(GamepadButton.West, false);
                if (At(2.9)) L["x_reloads"] = s.Reloads - (long)L["_reloads0"]!;
                // swap: Y (not while an end-match vote runs)
                if (At(4.4))
                {
                    s.Rl = 0.0;
                    m.R.GiveWeapon(s, "12G PUMP");
                    L["_cur0"] = (long)s.Cur;
                }
                if (At(4.6)) PadBtn(GamepadButton.North, true);
                if (At(4.65))
                {
                    L["y_bit"] = ((int)m.LocalInputBits(0) & 64) != 0;
                    m.LabVoting = true;
                    L["y_bit_endvote"] = ((int)m.LocalInputBits(0) & 64) != 0;
                    m.LabVoting = false;
                }
                if (At(4.7)) PadBtn(GamepadButton.North, false);
                if (At(5.0))
                {
                    L["y_swapped"] = s.Cur != (long)L["_cur0"]!;
                    s.Cur = 0;
                }
                // buy a wall gun: aim at it, RT doesn't buy (it fires), X does (and doesn't reload)
                if (t >= 5.5 && t < 8.2)
                {
                    var bp = B.PosOf(wk);
                    if (At(5.5))
                        m.Respawn(host, B.SpotFor(wk, 1.0) + new Vec3(0, 0.1f, 0));
                    wall = true;
                    m.LabCam = () =>
                    {
                        var hp = m.PlayerOf(1)!.Position;
                        var away = hp - bp;
                        away.Y = 0;
                        var o = bp + Vec3.Normalize(away) * 2.4f + new Vec3(0.5f, 1.1f, 0);
                        return (o, Vec3.Normalize(bp - o));
                    };
                }
                if (At(6.8))
                {
                    L["hover"] = m.LabHover() == wk;
                    L["chip"] = B.HoverCard(wk, host.Team, InputDevices.UsingPad, m.ButtonActions())?.Chip ?? "";
                    L["_money0"] = s.Money;
                    L["_shots2"] = Shots();
                    PadAxis("rt", 1f);
                }
                if (At(7.0)) PadAxis("rt", 0f);
                if (At(7.3))
                {
                    L["rt_no_buy"] = s.Money == (long)L["_money0"]! && !HasGun("KR-45 SMG");
                    L["rt_fired_on_button"] = Shots() - (long)L["_shots2"]!;
                    L["_reloads1"] = (long)s.Reloads;
                    s.Rl = 0.0;
                    DeadlineRules.CurWeapon(s).Ammo = 1;
                }
                if (At(7.5)) PadBtn(GamepadButton.West, true);
                if (At(7.6)) PadBtn(GamepadButton.West, false);
                if (At(8.0))
                {
                    L["x_bought"] = HasGun("KR-45 SMG") && s.Money < (long)L["_money0"]!;
                    L["x_button_reloads"] = s.Reloads - (long)L["_reloads1"]!;
                }
                // revive: hold X by a downed friend
                if (At(8.2))
                {
                    wall = false;
                    m.LabCam = null;
                    m.Respawn(host, Floor.Start + new Vec3(0, 0.5f, 0));
                    var bot = m.PlayerOf(900);
                    if (bot != null)
                        m.Respawn(bot, Floor.Start + new Vec3(1.0f, 0.5f, 0));
                    m.R.PState(900);
                    m.R.GoDown(900);
                }
                if (At(8.6))
                {
                    s.Rl = 0.0;
                    DeadlineRules.CurWeapon(s).Ammo = 1;
                    L["_reloads2"] = (long)s.Reloads;
                    PadBtn(GamepadButton.West, true);
                }
                if (At(9.3))
                    L["revive_prompt"] = PromptText.FillPrompt(m.PromptFor(host), true);
                if (At(T))
                {
                    PadBtn(GamepadButton.West, false);
                    L["revived"] = m.R.PState(900).St == DlSt.Up;
                    L["revive_reloads"] = s.Reloads - (long)L["_reloads2"]!;
                    var how = DeadlineMode.MetaTable.Card.How;
                    string Cut(string x, char c) { int i = x.IndexOf(c); return i >= 0 ? x.Substring(0, i) : x; }
                    L["card_pad"] = Cut(PromptText.Fill(how[0], true), '.');
                    L["buy_pad"] = Cut(PromptText.Fill(how[1], true), ':');
                    L["card_kb"] = Cut(PromptText.Fill(how[0], false), '.');
                    L["buy_kb"] = Cut(PromptText.Fill(how[1], false), ':');
                    string cp = (string)L["card_pad"]!, ck = (string)L["card_kb"]!, rp = (string)L["revive_prompt"]!;
                    bool ok = (bool)L["pad_mode"]! && (long)L["rt_shots"]! > 0 && (bool)L["rb_hit"]! && (long)L["rb_shots"]! == 0
                        && (long)L["x_reloads"]! == 1 && (bool)L["y_bit"]! && !(bool)L["y_bit_endvote"]! && (bool)L["y_swapped"]!
                        && (bool)L["hover"]! && ((string)L["chip"]!).Contains("[X]") && (bool)L["rt_no_buy"]! && (bool)L["x_bought"]! && (long)L["x_button_reloads"]! == 0
                        && (bool)L["revived"]! && (long)L["revive_reloads"]! == 0 && rp.Contains("[X] revive") && rp.Contains("[B] drag")
                        && cp.StartsWith("RT fires", StringComparison.Ordinal) && cp.Contains("Y swaps") && cp.Contains("RB melees")
                        && ck.StartsWith("Left click fires", StringComparison.Ordinal) && ck.Contains("Q swaps") && ck.Contains("Right click aims") && cp.Contains("LT aims")
                        && cp.Contains("LB throws a frag") && ck.Contains("V throws a frag") && ((string)L["buy_pad"]!).EndsWith("press X", StringComparison.Ordinal)
                        && ((string)L["buy_kb"]!).EndsWith("press E", StringComparison.Ordinal) && ((string)L["chip"]!).Contains("buy $500");
                    L["base_ok"] = ok;
                }
                // round 3: LT / LB / B / the stick click, then the keyboard and mouse
                if (t < T + 0.2)
                    goto report;
                if (At(T + 0.3))
                {
                    m.Respawn(host, Floor.Start + new Vec3(0, 0.5f, 0));
                    s.Nades = 2;
                    s.Thrown = 0;
                    PadAxis("lt", 1f);
                }
                if (At(T + 0.7))
                {
                    L["lt_ads"] = s.Ads && host.Mods.TryGetValue("speed", out var sp) && sp == DeadlineRules.AdsSpeed && host.FaceAim;
                    L["lt_spread"] = m.R.Spread(m.LabBody(1)!, s, "line");
                    PadAxis("lt", 0f);
                }
                if (At(T + 1.0))
                {
                    L["lt_off"] = !s.Ads && !host.Mods.Has("speed") && !host.FaceAim;
                    host.HasCam = true;
                    L["hip_spread"] = m.R.Spread(m.LabBody(1)!, s, "line");
                    PadBtn(GamepadButton.LeftShoulder, true);
                }
                if (At(T + 1.1))
                {
                    L["lb_sprint"] = (LabBits() & 16) != 0;
                    PadBtn(GamepadButton.LeftShoulder, false);
                }
                if (At(T + 1.4))
                {
                    L["lb_nades"] = GdFormat.F("[%d, %d]", (long)s.Nades, (long)s.Thrown);
                    PadBtn(GamepadButton.East, true);
                    PadBtn(GamepadButton.LeftStick, true);
                }
                if (At(T + 1.5))
                {
                    int bb = LabBits();
                    L["b_grab"] = (bb & 2) != 0 && (bb & 256) == 0;
                    L["l3_sprint"] = (bb & 16) != 0 && (bb & DeadlineTables.NadeBit) == 0;
                    PadBtn(GamepadButton.East, false);
                    PadBtn(GamepadButton.LeftStick, false);
                }
                // the keyboard and mouse
                if (At(T + 1.8))
                {
                    if (host.GrabTarget != null)
                        host.Release();   // (B picked up the junk beside you)
                    InputDevices.UsingPad = false;
                    MouseIn(MouseButton.Right, true);
                }
                if (At(T + 2.2))
                {
                    L["rmb_ads"] = s.Ads;
                    L["rmb_bits"] = (long)(LabBits() & (DeadlineTables.AdsBit | 4));
                    MouseIn(MouseButton.Right, false);
                }
                if (At(T + 2.3)) KeyIn(Key.G, true);
                if (At(T + 2.4)) KeyIn(Key.G, false);
                if (At(T + 3.6))
                {
                    L["g_nades"] = (long)s.Nades;
                    KeyIn(Key.V, true);
                }
                if (At(T + 3.7)) KeyIn(Key.V, false);
                if (At(T + 4.0))
                {
                    L["v_empty"] = GdFormat.F("[%d, %d]", (long)s.Nades, (long)s.Thrown);
                    KeyIn(Key.F, true);
                    L["_shots3"] = Shots();
                }
                if (At(T + 4.1))
                {
                    L["f_grab"] = (LabBits() & 2) != 0;
                    KeyIn(Key.F, false);
                }
                if (At(T + 4.25))
                {
                    if (host.GrabTarget != null)
                        host.Release();
                    s.Rl = 0.0;
                    s.Cd = 0.0;
                    DeadlineRules.CurWeapon(s).Ammo = 5;
                    MouseIn(MouseButton.Left, true);
                }
                if (At(T + 4.45))
                {
                    MouseIn(MouseButton.Left, false);
                    L["lmb_shots"] = Shots() - (long)L["_shots3"]!;
                }
                // LMB on a wall gun's button: a refill, no shot
                if (t >= T + 4.5 && t < T + 7.0)
                {
                    var bp = B.PosOf(wk);
                    if (At(T + 4.5))
                        m.Respawn(host, B.SpotFor(wk, 1.0) + new Vec3(0, 0.1f, 0));
                    wall = true;
                    m.LabCam = () =>
                    {
                        var hp = m.PlayerOf(1)!.Position;
                        var away = hp - bp;
                        away.Y = 0;
                        var o = bp + Vec3.Normalize(away) * 2.4f + new Vec3(0.5f, 1.1f, 0);
                        return (o, Vec3.Normalize(bp - o));
                    };
                }
                if (At(T + 5.8))
                {
                    foreach (var w in s.Slots)
                        if (w.W == "KR-45 SMG")
                        {
                            w.Ammo = 0;
                            w.Res = 0;
                        }
                    s.Cd = 0.0;
                    L["kb_hover"] = m.LabHover() == wk;
                    L["_money3"] = s.Money;
                    L["_shots4"] = Shots();
                    MouseIn(MouseButton.Left, true);
                }
                if (At(T + 6.2)) MouseIn(MouseButton.Left, false);
                if (At(T + 6.6))
                {
                    L["lmb_bought"] = s.Money < (long)L["_money3"]!;
                    L["lmb_button_shots"] = Shots() - (long)L["_shots4"]!;
                    wall = false;
                    m.LabCam = null;
                    InputDevices.UsingPad = true;
                    bool ok = (L.TryGetValue("base_ok", out var bo) && bo is bool bb2 && bb2) && (bool)L["lt_ads"]! && Convert.ToDouble(L["lt_spread"]) == 0.0
                        && (bool)L["lt_off"]! && Convert.ToDouble(L["hip_spread"]) > 0.0 && !(bool)L["lb_sprint"]! && (string)L["lb_nades"]! == "[1, 1]"
                        && (bool)L["b_grab"]! && (bool)L["l3_sprint"]! && (bool)L["rmb_ads"]! && (long)L["rmb_bits"]! == DeadlineTables.AdsBit
                        && (long)L["g_nades"]! == 0 && (string)L["v_empty"]! == "[0, 2]" && (bool)L["f_grab"]! && (long)L["lmb_shots"]! > 0
                        && (bool)L["kb_hover"]! && (bool)L["lmb_bought"]! && (long)L["lmb_button_shots"]! == 0;
                    foreach (var kv in L)
                        if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                            m.LabM[kv.Key] = kv.Value;
                    m.LabM["result"] = ok ? "ok" : "FAIL";
                }
            report:;
            });
        }
    }
}
