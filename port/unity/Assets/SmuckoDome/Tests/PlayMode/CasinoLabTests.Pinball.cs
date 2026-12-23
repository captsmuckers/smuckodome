using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Input;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using PS = SmuckoDome.Core.Casino.PinballSim;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// COSMIC COOKOUT (P4-CAS-41 / 42): the engine-side half of casino_pinball (pinball_lab.gd:379-505: controls, a whole
    /// game through the server path, fair play, leaving mid-game), the bot the labs and screenshots play with (the Core sim's
    /// own maths has goldens; the bot is App code, and a seeded bot over the bit-exact sim must play Godot's very games:
    /// pinball_lab.gd:205-240 features and :344-376's weak-player RTP, every count equal), and casino_pinball_net
    /// (pinball_lab.gd:520-584: two real clients, one plays predicted with 100 ms of extra lag each way, one watches).
    /// Godot numbers: LAB_PORT=7878 ./lab.sh casino_pinball / casino_pinball_net, headless --fixed-fps 60.
    /// </summary>
    public partial class CasinoLabTests
    {
        static PinballTable Pb(Casino c) => (PinballTable)c.Tables[PinballTable.Tid];

        /// <summary>pinball_lab.gd:205-240 (features, bot 0.92 over 20 games until every feature scored) and :345-364 rtp_of(0.3,
        /// 120, 12): pure, no engine. A seeded bot on the bit-exact sim plays the same games as Godot, so every count is equal.</summary>
        [Test]
        public void PinballBot()
        {
            var seen = new GdDict<string, long>();
            long lanes = 0;
            int games = 0;
            string[] feats = { "bumps", "slings", "drops", "bbq", "orbits", "ramps", "saucer", "kickbacks", "missions", "multiball", "jackpots", "extra", "skill" };
            while (games < 200)
            {
                var sm = new PS();
                var bot = new PinballTable.Bot(0.92, 500 + games);
                sm.NewGame(900 + games * 7);
                int n = 0;
                while (sm.Phase != PS.P_OVER && n < 60 * 60 * 15)
                {
                    sm.Step(bot.Bits(sm));
                    foreach (var e in sm.Ev)
                        if (e.Kind == PS.E_LANE)
                            lanes++;
                    sm.Ev.Clear();
                    n++;
                }
                foreach (var kv in sm.Stats)
                    seen[kv.Key] = seen.Get(kv.Key, 0) + kv.Value;
                games++;
                bool all = true;
                foreach (var f in feats)
                    if (seen.Get(f, 0) <= 0)
                        all = false;
                if (all && games >= 20)
                    break;
            }
            seen["lanes"] = lanes;
            var weak = RtpOf(0.3, 120, 12);
            var m = new GdDict<string, object?> { ["feature_games"] = (long)games, ["rtp_weak"] = weak };
            var fd = new GdDict<string, object?>();
            foreach (var kv in seen)
                fd[kv.Key] = kv.Value;
            m["features"] = fd;
            var godot = new GdDict<string, long>
            {
                ["bbq"] = 2, ["bumps"] = 622, ["drops"] = 213, ["extra"] = 8, ["jackpots"] = 21, ["kickbacks"] = 19, ["lanes"] = 56, ["missions"] = 27,
                ["multiball"] = 11, ["orbits"] = 33, ["outlanes"] = 68, ["ramps"] = 96, ["saucer"] = 50, ["saves"] = 45, ["skill"] = 7, ["slings"] = 489,
            };
            bool same = seen.Count == godot.Count;
            foreach (var kv in godot)
                same = same && seen.Get(kv.Key, -1) == kv.Value;
            bool ok = games == 20 && same && (long)weak["median"]! == 111160 && Math.Abs((double)weak["rtp"]! - 0.525) < 1e-9
                && Math.Abs((double)weak["secs"]! - 53.5) < 1e-9;
            m["ok"] = ok;
            Debug.Log("PCLAB casino_pinball (bot) " + GdJson.Stringify(m) + "   (Godot: feature_games 20, features {bbq 2, bumps 622, drops 213, "
                + "extra 8, jackpots 21, kickbacks 19, lanes 56, missions 27, multiball 11, orbits 33, outlanes 68, ramps 96, saucer 50, saves 45, "
                + "skill 7, slings 489}, rtp_weak {games 120, median 111160, rtp 0.525, secs 53.5})");
            Assert.IsTrue(ok, "casino_pinball bot: " + GdJson.Stringify(m));
        }

        /// <summary>pinball_lab.gd:345-364 rtp_of: the paytable's return over bot games (price 10).</summary>
        static GdDict<string, object?> RtpOf(double skill, int games, int seed0)
        {
            long paid = 0, tot = 0;
            double secs = 0.0;
            var scores = new List<long>();
            for (int g = 0; g < games; g++)
            {
                var sm = new PS();
                var bot = new PinballTable.Bot(skill, seed0 + g);
                sm.NewGame(seed0 * 31 + g * 7919);
                int n = 0;
                while (sm.Phase != PS.P_OVER && n < 60 * 60 * 20)
                {
                    sm.Step(bot.Bits(sm));
                    sm.Ev.Clear();
                    n++;
                }
                secs += n / 60.0;
                paid += PinballTable.Payout(10, sm.Score);
                tot += 10;
                scores.Add(sm.Score);
            }
            scores.Sort();
            return new GdDict<string, object?>
            {
                ["rtp"] = GdMath.Snapped((double)paid / tot, 0.001), ["games"] = (long)games, ["median"] = scores[games / 2], ["secs"] = GdMath.Snapped(secs / games, 0.1),
            };
        }

        /// <summary>pinball_lab.gd:379-416 controls: keyboard, mouse and pad (virtual devices, through the action map) -&gt; the
        /// flipper / plunger / nudge bits. (Godot's "lt" presses the brake action; brake is the pad's LT here.)</summary>
        [UnityTest]
        public IEnumerator PinballControls()
        {
            var bg = InputSystem.settings.backgroundBehavior;
            var ed = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var kb = InputSystem.AddDevice<Keyboard>("pbkb");
            var ms = InputSystem.AddDevice<Mouse>("pbmouse");
            var pad = InputSystem.AddDevice<Gamepad>("pbpad");
            var c = new GameControls();
            c.Enable();
            var outp = new GdDict<string, object?>();
            try
            {
                PinballTable.BitsFrom(c);   // (makes the extra actions before anything is held)
                yield return null;
                int KeyB(params Key[] k)
                {
                    InputSystem.QueueStateEvent(kb, new KeyboardState(k));
                    InputSystem.Update();
                    int b = PinballTable.BitsFrom(c);
                    InputSystem.QueueStateEvent(kb, new KeyboardState());
                    InputSystem.Update();
                    return b;
                }
                int MouseB(MouseButton mb)
                {
                    InputSystem.QueueStateEvent(ms, new MouseState().WithButton(mb, true));
                    InputSystem.Update();
                    int b = PinballTable.BitsFrom(c);
                    InputSystem.QueueStateEvent(ms, new MouseState());
                    InputSystem.Update();
                    return b;
                }
                int PadB(GamepadState st)
                {
                    InputSystem.QueueStateEvent(pad, st);
                    InputSystem.Update();
                    int b = PinballTable.BitsFrom(c);
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    InputSystem.Update();
                    return b;
                }
                outp["kb_left"] = KeyB(Key.A) == 1;
                outp["kb_right"] = KeyB(Key.D) == 2;
                outp["shift_lb"] = KeyB(Key.LeftShift) == 1;
                outp["rmb_rb"] = MouseB(MouseButton.Right) == 2;
                outp["lt"] = PadB(new GamepadState { leftTrigger = 1f }) == 1;
                outp["plunger"] = KeyB(Key.S) == 4;
                outp["pad_b"] = KeyB(Key.C) == 4;
                outp["nudge"] = KeyB(Key.W) == 8;
                outp["pad_lb"] = PadB(new GamepadState().WithButton(GamepadButton.LeftShoulder, true)) == 1;
                outp["pad_rb"] = PadB(new GamepadState().WithButton(GamepadButton.RightShoulder, true)) == 2;
                outp["pad_b_btn"] = PadB(new GamepadState().WithButton(GamepadButton.East, true)) == 4;
                outp["pad_rt"] = PadB(new GamepadState { rightTrigger = 1f }) == 2;
                outp["pad_lt"] = PadB(new GamepadState { leftTrigger = 1f }) == 1;
                outp["pad_stick_down"] = PadB(new GamepadState { leftStick = new Vector2(0, -1f) }) == 4;
                // (beyond Godot's list: the other keys of the card)
                outp["lmb"] = MouseB(MouseButton.Left) == 1;
                outp["z"] = KeyB(Key.Z) == 1;
                outp["slash"] = KeyB(Key.Slash) == 2;
                outp["rshift"] = KeyB(Key.RightShift) == 2;
                bool ok = true;
                foreach (var kv in outp)
                    ok = ok && kv.Value is bool b && b;
                Debug.Log("PCLAB casino_pinball (controls) " + GdJson.Stringify(outp) + "   (Godot: controls all 14 true, controls_ok)");
                Assert.IsTrue(ok, "casino_pinball controls: " + GdJson.Stringify(outp));
            }
            finally
            {
                c.Disable();
                foreach (InputDevice d in new InputDevice[] { kb, ms, pad })
                    if (d.added)
                        InputSystem.RemoveDevice(d);
                InputSystem.settings.backgroundBehavior = bg;
                InputSystem.settings.editorInputBehaviorInPlayMode = ed;
            }
        }

        /// <summary>casino_pinball's server path (pinball_lab.gd:427-505): round (PLAY 25 by buttons: 975 left, 25 in escrow,
        /// seated, the camera fixed on the playfield with my body hidden; a bot plays the whole game; it pays the paytable,
        /// the escrow empties, still seated, the high scores), fair (another player can't take the machine: "taken"; his
        /// inputs are dropped; the player is guarded; his chips untouched), leave ({jump} mid-game: up, paid the score so far,
        /// nothing held, the machine free).</summary>
        [UnityTest]
        public IEnumerator Pinball() => Run("casino_pinball", 600, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var P = Pb(c);
            var m = lab.M;
            if (!m.ContainsKey("_s"))
            {
                if (!lab.At(0.4))
                    return;
                m["_s"] = new Steps { T0 = lab.T };
                P.LabBits = () => 0;
                return;
            }
            var s = (Steps)m["_s"]!;
            switch (s.I)
            {
                case 0:   // round_start
                    c.WalletOf(1)!.Chips = 1000;
                    y.Respawn(me, PinballTable.StandPos());
                    P.LabBot = new PinballTable.Bot(0.8, 3);
                    m["play"] = Bpt(c, 1, PinballTable.Tid, "g25");
                    m["chips_in"] = c.ChipsOf(1);
                    m["escrow"] = c.HeldOn(PinballTable.Tid, 1);
                    m["seated"] = c.Seats.ContainsKey(1);
                    s.Done(lab);
                    break;
                case 1:   // round_wait
                    if (!m.ContainsKey("cam_in_game") && s.Since(lab) > 0.2)
                    {
                        c.ClientTick(0.0);
                        c.CamTick(false);
                        m["cam_in_game"] = c.CamBy;
                        m["cam_fixed"] = c.Focus is CasinoFocus f && !f.Look && f.HideMe;
                        m["self_hidden"] = c.SelfHidden;
                    }
                    if (P.Playing)
                        return;
                    long score = P.Sim.Score;
                    m["score"] = score;
                    m["paid_expect"] = PinballTable.Payout(25, score);
                    m["chips_out"] = c.ChipsOf(1);
                    m["escrow_after"] = c.HeldOn(PinballTable.Tid, 1);
                    m["still_seated"] = c.Seats.ContainsKey(1);
                    m["hs_top"] = P.Hs.Count > 0 ? P.Hs[0].Name + " " + P.Hs[0].Score : "";
                    m["round_ok"] = (string)m["play"]! == "" && (long)m["chips_in"]! == 975 && (long)m["escrow"]! == 25 && (bool)m["seated"]!
                        && (long)m["chips_out"]! == 975 + (long)m["paid_expect"]! && (long)m["escrow_after"]! == 0 && m["cam_in_game"] as string == PinballTable.Tid
                        && (bool)m["cam_fixed"]!;
                    P.LabBot = null;
                    s.Done(lab);
                    break;
                case 2:   // fair
                {
                    c.WalletOf(1)!.Chips = 1000;
                    string r1 = Bpt(c, 1, PinballTable.Tid, "g10");
                    var other = Dummy(gs, 931, PinballTable.W(new Vec3(0.6f, 1.0f, 0.9f)))!;
                    y.Respawn(other, PinballTable.W(new Vec3(0.6f, 1.0f, 0.9f)));
                    c.WalletOf(931)!.Chips = 1000;
                    string r2 = Bpt(c, 931, PinballTable.Tid, "g25");
                    int before = P.Ins.Count;
                    P.SIn(931, P.Gid, P.Sim.Tick + 5, new[] { 3, 3, 3, 3 });   // (inputs from someone else: dropped)
                    m["fair_play"] = r1;
                    m["fair_other"] = r2;
                    m["fair_inputs"] = (long)(P.Ins.Count - before);
                    m["fair_guarded"] = c.Fair.IsGuarded(1);
                    m["fair_other_chips"] = c.ChipsOf(931);
                    m["fair_ok"] = r1 == "" && r2 != "" && P.Ins.Count == before && c.Fair.IsGuarded(1) && c.ChipsOf(931) == 1000;
                    s.Done(lab);
                    break;
                }
                case 3:   // (pinball_lab.gd: the fair step waits 1 s)
                    if (s.Since(lab) >= 1.0)
                    {
                        m["_sc"] = P.Sim.Score;
                        m["_chips"] = c.ChipsOf(1);
                        Press(gs, me, Buttons.Jump);   // ({jump} at the machine, this tick)
                        s.Done(lab);
                    }
                    break;
                case 4:   // leave
                {
                    long sc = (long)m["_sc"]!;
                    long chips = (long)m["_chips"]!;
                    m["leave_playing"] = P.Playing;
                    m["leave_seated"] = c.Seats.ContainsKey(1);
                    m["leave_paid"] = c.ChipsOf(1) - chips;
                    m["leave_expect"] = PinballTable.Payout(10, P.Sim.Score);
                    m["leave_escrow"] = c.HeldOn(PinballTable.Tid, 1);
                    m["leave_ok"] = !P.Playing && !c.Seats.ContainsKey(1) && c.ChipsOf(1) - chips == PinballTable.Payout(10, sc)
                        && c.HeldOn(PinballTable.Tid, 1) == 0 && P.Player == 0;
                    lab.Ok = (bool)m["round_ok"]! && (bool)m["fair_ok"]! && (bool)m["leave_ok"]!;
                    lab.Done = true;
                    break;
                }
            }
        }, "play \"\", chips_in 975, escrow 25, seated, cam_in_game pinball, cam_fixed, score 70380 (seed-random), paid_expect 0, chips_out 975, "
            + "escrow_after 0, still_seated, hs_top [DAD, 400000], round_ok; fair_play \"\", fair_other taken, fair_inputs 0, fair_guarded, "
            + "fair_other_chips 1000, fair_ok; leave_playing false, leave_seated false, leave_paid 0, leave_expect 0, leave_escrow 0, leave_ok", prebuilt: true);

        /// <summary>casino_pinball_net (pinball_lab.gd:520-584): Flipper plays through a real client (its own predicted game, a
        /// bot 0.85 seed 5, 6 ticks of extra lag on every input and every sync), Watcher watches from beside the cabinet. The
        /// server, Flipper's prediction and Watcher's view agree on the final score; the server barely had to step on without
        /// Flipper's inputs (forced &lt; ticks / 20). Needs PinballReq registered and routed (the lead's hook).</summary>
        [UnityTest]
        public IEnumerator PinballNet()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            var kids = new List<SessionPeer>();
            var m = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var fc = DeadlineLabTests.Join(Port, "Flipper", kids);
                var wc = DeadlineLabTests.Join(Port, "Watcher", kids);
                int fl = 0, wa = 0;
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                    {
                        if (kv.Value.Name == "Flipper") fl = kv.Key;
                        if (kv.Value.Name == "Watcher") wa = kv.Key;
                    }
                    return fl != 0 && wa != 0 && gs.PlayersByPeer.ContainsKey(fl) && gs.PlayersByPeer.ContainsKey(wa)
                        && fc.Session.Mode is LobbyMode && wc.Session.Mode is LobbyMode;
                }, 30, "both clients in the yard");
                m["kids"] = (long)kids.Count;
                // both go down through the doors (what their clicks run on the server)
                foreach (int pid in new[] { fl, wa })
                {
                    y.Respawn(gs.PlayersByPeer[pid], CasinoArea.DoorSpot());
                    yield return srv.WaitTicks(0.3);
                    y.WorldBtns.Press(pid, CasinoArea.HandlerId, "enter");
                }
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(fl) && A.Loaded.ContainsKey(wa), 20, "both clients' casinos built");
                var fa = ((LobbyMode)fc.Session.Mode!).Area;
                var wca = ((LobbyMode)wc.Session.Mode!).Area;
                yield return srv.UntilTicks(() => fa.Casino != null && wca.Casino != null, 10, "the copies");
                Pb(fa.Casino!).LabNetClient = true;
                Pb(wca.Casino!).LabWatch = true;
                var c = y.Casino!;
                var P = Pb(c);
                P.LabListen = true;
                y.Respawn(gs.PlayersByPeer[fl], PinballTable.StandPos());
                y.Respawn(gs.PlayersByPeer[wa], PinballTable.W(new Vec3(1.2f, 1.0f, 1.2f)));
                if (gs.PlayersByPeer.TryGetValue(1, out var host))
                    y.Respawn(host, L.At(new Vec3(8.8f, 1.0f, 22.0f)));
                yield return srv.WaitTicks(0.5);
                c.WalletOf(fl)!.Chips = 1000;
                m["net_play"] = Bpt(c, fl, PinballTable.Tid, "g25");
                float t0 = Time.realtimeSinceStartup;
                long tk0 = srv.Ticks;
                yield return srv.UntilTicks(() => !P.Playing || (srv.Ticks - tk0 > 20 * 60 && P.Sim.Score == 0), 150, "the game over", 220f);
                m["net_server_score"] = P.Sim.Score;
                m["net_server_ticks"] = P.Sim.Tick;
                m["net_forced"] = (long)P.Forced;
                m["net_late"] = (long)P.Late;
                m["net_syncs"] = (long)P.Syncs;
                m["net_secs"] = Math.Round(Time.realtimeSinceStartup - t0, 1);
                yield return srv.WaitTicks(1.5);
                yield return srv.UntilTicks(() => P.LabReports.Count >= 2, 15, "both clients' reports", 30f);
                var rep = new GdDict<string, object?>();
                foreach (var kv in P.LabReports)
                    rep[kv.Key] = kv.Value;
                m["net_reports"] = rep;
                var f = P.LabReports.Get("Flipper", new GdDict<string, object?>());
                var w = P.LabReports.Get("Watcher", new GdDict<string, object?>());
                long sc = (long)m["net_server_score"]!;
                bool ok = (string)m["net_play"]! == "" && sc > 0 && GdVar.Int(f.Get("pred", -1L)) == sc && GdVar.Int(w.Get("seen", -1L)) == sc
                    && GdVar.Int(w.Get("views", 0L)) > 100 && (long)m["net_forced"]! < (long)m["net_server_ticks"]! / 20 && GdVar.Int(f.Get("bits", 0L)) > 0;
                m["ok"] = ok;
                Debug.Log("PCLAB casino_pinball_net " + GdJson.Stringify(m) + "   (Godot: net_play \"\", net_server_score 212020 = Flipper pred 212020 = "
                    + "Watcher seen 212020 (seed-random), views 1356, net_forced 61 of 4037 ticks, net_late 42, net_syncs 678, Flipper corrections 6, "
                    + "resims 70, held 0, bits 430, net_secs 67.8, ok)");
                Assert.IsTrue(ok, "casino_pinball_net: " + GdJson.Stringify(m));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }
    }
}
