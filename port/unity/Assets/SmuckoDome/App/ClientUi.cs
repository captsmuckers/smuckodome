using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Modes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SmuckoDome.App
{
    /// <summary>
    /// Placeholder screens for a human player (owner playtest of the slice), drawn with IMGUI so there are no UI assets:
    /// announcements, the yard's VOTE board (a vote per game, the host's START NOW), the pre-match READY screen, the
    /// results card, and the Esc menu (mouse back, Resume / Quit). The mouse is captured while playing (click the game
    /// to capture it again).
    /// TODO-L2: the real UI Toolkit screens (vote_menu.gd, prematch_hud.gd, results_card.gd, the HUD, the pause menu).
    /// </summary>
    public sealed class ClientUi : MonoBehaviour
    {
        public GameSession Session = null!;
        public AppEntry Entry = null!;
        readonly List<(string Text, bool Big, float Until)> _said = new List<(string, bool, float)>();
        bool _menu;
        string _myVote = "";
        string _lastMode = "";
        GUIStyle? _big, _mid, _box;

        /// <summary>S-UI-00: the UI Toolkit screens (HUD, practice bar, vote board, pre-match screen).</summary>
        public SmuckoDome.Game.UI.UiRoot? Ui;
        readonly SmuckoDome.Game.Input.PadWatch _padWatch = new SmuckoDome.Game.Input.PadWatch();

        public void Hook()
        {
            Ui = SmuckoDome.Game.UI.UiRoot.Create(transform);
            Ui.Prematch.Ask = what => Session.AskPrematch(what);
            Ui.Vote.Cast = id => { _myVote = id; SendVote(id, false); };
            Ui.Vote.StartNow = id => SendVote(id, true);
            Ui.Vote.Close = () => Ui.Vote.Hide();
            Ui.Vote.ColorOf = VoterColor;
            Ui.Vote.Fill = s => SmuckoDome.Game.UI.PromptText.Fill(s, SmuckoDome.Game.Input.InputDevices.UsingPad);
            Ui.Prematch.Fill = s => SmuckoDome.Game.UI.PromptText.Fill(s, SmuckoDome.Game.Input.InputDevices.UsingPad);
            Ui.Prematch.FillCaps = s => SmuckoDome.Game.UI.PromptText.FillPrompt(s, SmuckoDome.Game.Input.InputDevices.UsingPad);
            // hud.gd:437-438 blocking(): the pause menu, Settings, the how-to-play card opened from it, the mirror, the vote menu
            Session.UiBlocking = () => Ui != null && (Ui.Vote.IsOpen || Ui.Shop.IsOpen || _menu || Ui.Settings.IsOpen || _howTo || Ui.Report.IsOpen || Ui.Chat.Typing);
            // bugs.gd / bug_report.gd: the report window sends through the session's BugsNet; its answers and toasts come back
            Ui.Report.Send = (cat, text, ctx, re) => Session.Bugs.SendReport(cat, text, ctx, re);
            // chat.gd / chat_box.gd: the box sends through the session's ChatNet and shows what arrives (Text chat on)
            Ui.Chat.Send = (t, team) => Session.Chat.Send(t, team);
            Ui.Chat.OnTeam = () => Session.Chat.MyTeam() >= 0;
            Session.Chat.LineAdded += l =>
            {
                if (SmuckoDome.Game.Voice.VoiceNet.PrefB("chat_on"))
                    Ui.Chat.AddLine(l, Time.unscaledTimeAsDouble);
            };
            Session.Bugs.ReportResult += (ok, n, msg) => Ui.Report.OnResult(ok, n, msg, Time.unscaledTimeAsDouble);
            Session.Bugs.Toast = (t, note) =>
            {
                Ui.Toast(t, note, SmuckoDome.Game.UI.PromptText.KeyOf("bug_report", SmuckoDome.Game.Input.InputDevices.UsingPad));
                SmuckoDome.Game.Audio.AudioSystem.Ui("announce", 0.7);
            };
            Ui.Settings.FocusTo = e => Ui.Nav.Set(e);
            // voice: Settings > Voice applies at once (voice.gd set_pref), its meter reads the mic, the pause menu mutes
            Ui.Settings.VoiceChanged = () => Session.Voice.ApplyPrefs();
            Ui.Settings.MicLevel = () => Session.Voice.LastMicRms;
            Ui.Settings.MicDevices = SmuckoDome.Game.Voice.MicCapture.Devices;
            Ui.Pause.Mute = (nm, on) => SmuckoDome.Game.Voice.VoiceNet.SetMuted(nm, on);
            Ui.Pause.Kick = pid => Session.Kick.RequestKick(pid);
            Ui.Pause.Votekick = pid => Session.Kick.RequestVotekick(pid);
            Ui.Pause.Vote = yes => Session.Kick.RequestVote(yes);
            Session.LocalButtonPress += (tid, bid) =>
            {
                if (tid == SmuckoDome.App.Yard.Mirror.Id && Session.ModeId == "lobby")
                    OpenMirror();
            };
            Ui.Shop.Asked = ShopAsk;
            ShopRequest = a =>
            {
                if (a.Kind == "buy") Session.Wallets.RequestBuy(a.Id);
                else Session.Wallets.RequestWear(a.Slot, a.Id);
            };
            Session.Wallets.Changed += (earned, msg) =>
            {
                if (Ui.Shop.OnWallet(ShopWallet(), msg))
                    SmuckoDome.Game.Audio.AudioSystem.Ui("jingle");
            };
            Ui.Shop.Done = CloseMirror;
            Ui.Pause.Ask = PauseAsk;
            Ui.Settings.Rig = () => Session.RigImpl;
            Ui.Settings.Token = () => Session.Wallets.LocalToken();
            Ui.Settings.Modes = Session.Modes;
            Ui.Settings.UseToken = t => Session.Wallets.UseToken(t);
            Session.Announced += (t, big) => Ui.Hud.Announce(t, big);
            Session.Announced += (t, big) =>
            {
                _said.Add((t, big, Time.unscaledTime + (big ? 2.5f : 4f)));
                if (_said.Count > 5)
                    _said.RemoveAt(0);
            };
        }

        bool Panel => _menu || Session.ModeId == "lobby" || Session.State == "intro" || Session.State == "results";

        /// <summary>--chat-demo: seconds until chat.gd _demo's lines and the open box (-1 = never).</summary>
        public float ChatDemoAt = -1f;

        void ChatDemo()
        {
            var t = SmuckoDome.Core.Modes.TeamRules.TeamColors;
            var g = SmuckoDome.Game.Chat.ChatNet.System;
            foreach (var l in new[]
            {
                new SmuckoDome.Game.Chat.ChatLine(g, 0, "", SmuckoDome.Core.Gd.Rgba.White, "Bob joined"),
                new SmuckoDome.Game.Chat.ChatLine(SmuckoDome.Game.Chat.ChatNet.All, 2, "Ann", t[0], "who put the couch on the roof"),
                new SmuckoDome.Game.Chat.ChatLine(SmuckoDome.Game.Chat.ChatNet.Team, 3, "Bob", t[0], "go left, I'll grab the fridge"),
                new SmuckoDome.Game.Chat.ChatLine(SmuckoDome.Game.Chat.ChatNet.All, 4, "Cat", t[1], "[gg] already <b>"),
            })
                Ui!.Chat.AddLine(l, Time.unscaledTimeAsDouble);
            Ui!.Chat.Open(true);
            Ui.Chat.Edit.value = "on my way";
        }

        void Update()
        {
            if (Session == null)
                return;
            if (ChatDemoAt >= 0f && Ui != null && Time.realtimeSinceStartup >= ChatDemoAt)
            {
                ChatDemoAt = -1f;
                ChatDemo();
            }
            if (Session.ModeId != _lastMode)
            {
                _lastMode = Session.ModeId;
                _myVote = "";
                _musicFor = "";
            }
            MusicTick();
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            var ctl = Session.Sampler?.Controls;   // (the bound keys: Settings > Controls; raw keys only without a sampler)
            bool esc = ctl != null ? ctl.Menu.WasPressedThisFrame() : (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasPressedThisFrame);
            bool vote = ctl != null ? ctl.Vote.WasPressedThisFrame() : kb != null && kb.vKey.wasPressedThisFrame;
            // voice.gd _process: capture / send / play (push-to-talk is the bound voice_ptt; typing in a box sends nothing)
            Session.Voice.ClientTick(Time.unscaledDeltaTime, ctl != null && ctl.VoicePtt.IsPressed(),
                Ui != null && (Ui.Report.IsOpen || Ui.Settings.Listen != null || Ui.Chat.Typing));
            if (NavTick())
                return;   // (B backed out of a menu this frame)
            if (Ui != null)
            {
                Ui.ToastTick(Time.unscaledDeltaTime);
                double nowU = Time.unscaledTimeAsDouble;
                Ui.PadHint.Set(_padWatch.Tick(nowU) && (Menus || Grid), nowU);
                Ui.Report.Tick(Time.unscaledTimeAsDouble);
                Ui.Chat.Tick(Time.unscaledTimeAsDouble);
                Ui.Hud.KickLine.text = Session.Kick.HudLine();   // (hud.gd:923)
            }
            if (Ui != null && (Ui.Chat.Typing || Ui.Chat.ClosedFrame >= Time.frameCount - 1))
            {
                UiTick();   // (typing: the box has the keys; the Enter / Esc that closed it doesn't also reopen it or open the menu)
                return;
            }
            if (Ui != null && Ui.Report.IsOpen)
            {
                // bug_report.gd:235-238: menu / cancel close it (the category list first)
                if (esc || (gp != null && gp.buttonEast.wasPressedThisFrame))
                {
                    if (Ui.Report.ListOpen) Ui.Report.Pick(Ui.Report.Selected);
                    else Ui.Report.Close();
                }
                UiTick();
                return;
            }
            if (Ui != null && ctl != null && SmuckoDome.Game.Voice.VoiceNet.PrefB("chat_on") && !(Session.UiBlocking?.Invoke() ?? false))
            {
                // chat_box.gd:85-95: the chat key opens it, the team-chat key in Team (team matches only)
                bool t = ctl.ChatTeam.WasPressedThisFrame();
                if (t || ctl.Chat.WasPressedThisFrame())
                {
                    Ui.Chat.Open(t && Session.Chat.MyTeam() >= 0);
                    UiTick();
                    return;
                }
            }
            if (Ui != null && !Ui.Settings.IsOpen && ctl != null && ctl.BugReport.WasPressedThisFrame()
                && !(SmuckoDome.Modes.Kart.KartRaceMode.TuneKeys && Session.Mode is SmuckoDome.Modes.Kart.KartRaceMode))
            {
                OpenReport();   // (hud.gd:1032-1035 F8)
                return;
            }
            if (Ui != null && Ui.Settings.IsOpen)
            {
                // settings.gd:101-105: Esc / Start / B closes Settings (back to the pause menu), unless a binding is listening
                bool was = Ui.Settings.Listen != null;
                bool listening = Ui.Settings.Tick();
                if (!was && !listening && (esc || (gp != null && gp.buttonEast.wasPressedThisFrame)))
                    Ui.Settings.Close();
                UiTick();
                return;
            }
            if (_howTo && (esc || (ctl != null ? ctl.Scores.WasPressedThisFrame() : kb != null && kb.tabKey.wasPressedThisFrame)))
            {
                _howTo = false;   // (the How to play card from the pause menu: Esc / Tab put it away)
                return;
            }
            if (Ui != null && Ui.Shop.IsOpen && (esc || (ctl != null && ctl.Use.WasPressedThisFrame())))   // (hud.gd:1013 use / menu / cancel)
            {
                CloseMirror();   // (Esc closes the mirror; the pause menu waits for the next press)
                return;
            }
            if (Ui != null && !_menu && esc && Ui.Modes.TryClose())
                return;   // (Esc closes a mode panel that closes, the SNACK SHACK; the pause menu waits for the next press)
            bool voteOpen = Ui != null && Ui.Vote.IsOpen;
            if (voteOpen && (vote || esc))
                Ui!.Vote.Hide();   // hud.gd:983-987: vote / menu / cancel close the vote menu
            else if (esc)
                _menu = !_menu;
            else if (vote && Session.ModeId == "lobby" && Session.State != "intro" && Ui != null)
                OpenVote();   // hud.gd:996-998
            else if (vote && Session.State == "intro")
                Session.AskPrematch("ready");
            else if (vote && Session.State == "play" && SmuckoDome.Game.UI.EndVoteModel.From(Session.LastHud).On
                && !(Session.PrematchN?.Clock.Practicing ?? false))
                Session.AskEndMatch();   // game.gd:481: in a match, Vote agrees to the BACK TO THE YARD vote
            if (kb != null && kb.tabKey.wasPressedThisFrame)
                _free = !_free;
            bool wantFree = _menu || _free || (Ui != null && (Ui.Vote.IsOpen || Ui.Shop.IsOpen)) || (Panel && Session.State != "play") || (Session.ModeId == "lobby" && _free)
                || (Session.Mode != null && Session.Mode.CursorMode && Session.State == "play");
            if (!wantFree && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Application.isFocused)
                Cursor.lockState = CursorLockMode.Locked;
            if (wantFree && Cursor.lockState == CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.None;
            Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            UiTick();
        }

        /// <summary>A menu or the pre-match screen is up.</summary>
        bool Menus => Ui != null && (_menu || Ui.Vote.IsOpen || Ui.Shop.IsOpen || Ui.Settings.IsOpen || Ui.Report.IsOpen || SmuckoDome.Game.UI.UiStyle.Shown(Ui.Prematch.Root));
        /// <summary>On a kart grid, before the green light.</summary>
        bool Grid => Session.Mode is SmuckoDome.Modes.Kart.KartRaceMode k && k.Start.ToGreen > 0.0;

        /// <summary>The screens from what this peer knows (hud.gd set_hud / prematch_hud.gd show_hud).</summary>
        void UiTick()
        {
            if (Ui == null)
                return;
            var mode = Session.Mode;
            Ui.SetFade(mode is LobbyMode fl && fl.Area != null ? (float)fl.Area.FadeAlpha   // (casino_area.gd _fade)
                : mode is SmuckoDome.Modes.Kart.KartRaceMode kf ? (float)kf.FadeAlpha : 0f);   // (a kart rescued off track)
            if ((mode as LobbyMode)?.Casino is SmuckoDome.App.Lobby.Casino vs)
                vs.Vision.Setting = SmuckoDome.Game.UI.UserSettings.ScreenFx;   // (Settings > Video > Screen effects, video.gd screen_fx)
            var vis = (mode as LobbyMode)?.Casino is SmuckoDome.App.Lobby.Casino vc && vc.Vision.Drawn ? vc.Vision : null;
            Ui.SetDrunk(vis != null ? (float)vis.Tint : 0f, vis != null ? (float)vis.Vignette : 0f, vis != null ? (float)vis.Black : 0f);   // (vision.gd)
            bool playing = Session.State == "play" && Session.ModeId != "lobby";
            Ui.Hud.Tick();
            WalletTick(mode);
            Ui.Standings.Set(mode is SmuckoDome.Modes.Kart.KartRaceMode km && Session.State == "play" && !_menu ? km.Board : null);   // (P4-KART-25)
            SmuckoDome.Game.UI.UiStyle.Show(Ui.Hud.Root, playing && !_menu);
            if (playing)
                Ui.Hud.Set(SmuckoDome.Game.UI.ModeHudView.Describe(Session.LastHud), mode?.OwnTopBar ?? false);
            // the mode's own panels (ModeBase.HudPanels): mounted for the active mode, gone with it
            Ui.Modes.Mount(mode);
            Ui.Modes.Tick(playing && !_menu);
            Ui.Prompt.Root.style.bottom = 12 + (playing && mode != null ? mode.PromptLift : 0f);
            // the bottom prompt (S-UI-03): a world button under the crosshair, else the mode's prompt_for
            bool pad = SmuckoDome.Game.Input.InputDevices.UsingPad;
            string pName = "", pText = "";
            var mine = Session.PlayersByPeer.TryGetValue(Session.Net.MyId, out var myp) ? myp as SmuckoDome.Game.Entities.PlayerBody : null;
            string hover = "";
            if (Session.State == "play" && mode != null && mine != null && !_menu)
            {
                var rig = Session.Rig;   // (world_buttons.gd _pick_now: the client's own pick down the camera ray)
                string hk = hover = rig != null && Session.Buttons != null ? Session.Buttons.Pick(rig.CamPosition, rig.Aim(), mine.Position) : "";
                if (hk != "" && Session.Buttons!.HoverCard(hk, mine.Team, pad, mode.ButtonActions()) is var hc && hc != null)
                {
                    pName = hc.Value.Name;
                    pText = hc.Value.Chip;
                }
                else if (mode is LobbyMode lmc && lmc.Casino?.Btn.HoverCard(pad) is var cc && cc != null)
                {
                    pName = cc.Value.Name;   // (buttons.gd _ui_tick: a casino machine button or PLAY zone under the crosshair)
                    pText = cc.Value.Chip;
                }
                else
                {
                    string pf = mode.PromptFor(mine);
                    pText = SmuckoDome.Game.UI.PromptText.FillPrompt(pf.StartsWith("=", StringComparison.Ordinal) ? pf.Substring(1) : pf, pad);
                }
            }
            Ui.Prompt.Set(pText, pName);
            if (SmuckoDome.Game.World.Build.Draws)
                Session.Buttons?.ClientDraw(hover, mine != null ? mine.Team : -1, Time.deltaTime);   // (world_buttons.gd: caps, outline, LEDs)
            var pv = Session.PrematchView;
            var h = pv?.H ?? new SmuckoDome.Core.Gd.GdDict<string, object?>();
            int me = Session.Net.MyId;
            string NameOf(int pid) => Session.Roster.Players.TryGetValue(pid, out var e) ? e.Name
                : Session.PlayersByPeer.TryGetValue(pid, out var p) && p is SmuckoDome.Game.Entities.PlayerBody pb ? pb.PName : "?";
            bool screen = Session.State == "intro" && pv != null && pv.Open && h.Count > 0;
            SmuckoDome.Game.UI.UiStyle.Show(Ui.Prematch.Root, screen && !_menu);
            if (screen)
                Ui.Prematch.Set(SmuckoDome.Game.UI.PrematchModel.From(h, true, Session.ModeId, Session.Modes, mode, me, Session.Roster.IAmHost, false, NameOf));
            Ui.Practice.Set(SmuckoDome.Game.UI.PracticeModel.From(Session.State == "play" ? h : new SmuckoDome.Core.Gd.GdDict<string, object?>(), me));
            ResultsTick(me);
            Ui.Pause.Set(_menu && !Ui.Settings.IsOpen, PauseNow());
            VoiceUiTick();
            VoteTick();
            MirrorTick();
            if (HudHidden)
                foreach (var el in Ui.Doc.rootVisualElement.Children())
                    if (el != Ui.Fade && el != Ui.Drunk)
                        el.style.display = UnityEngine.UIElements.DisplayStyle.None;
        }

        /// <summary>A recorded demo's clean picture (--lilith-demo; <c>--lilith-demo-hud</c> keeps the HUD): no prompts, wallet,
        /// chat or voice HUD on screen, only the screen fade and the drunk vision.</summary>
        public static readonly bool HudHidden = SmuckoDome.App.Lobby.LilithDemo.On && Array.IndexOf(Environment.GetCommandLineArgs(), "--lilith-demo-hud") < 0;

        bool _free;
        string _musicFor = "";
        bool _howTo;
        UnityEngine.UIElements.VisualElement? _navScope;

        /// <summary>The menu a controller's focus is in, and where its focus starts (Godot's grab_focus calls): Settings
        /// (its page's tab, settings.gd:93), the pause menu (Resume, hud.gd:428 / :371), the mirror (shop.gd:217), the vote
        /// menu (vote_menu.gd:586-589), the pre-match screen (READY, prematch_hud.gd:604); none otherwise.</summary>
        (UnityEngine.UIElements.VisualElement? Scope, UnityEngine.UIElements.VisualElement? Start) NavScope()
        {
            if (Ui == null)
                return (null, null);
            if (Ui.Report.IsOpen)
                return (Ui.Report.Root, UnityEngine.UIElements.UQueryExtensions.Q(Ui.Report.Root, "category"));
            if (Ui.Settings.IsOpen)
                return (Ui.Settings.Root, Ui.Settings.TabButton(Ui.Settings.Page));
            if (_menu)
                return (Ui.Pause.Root, UnityEngine.UIElements.UQueryExtensions.Q(Ui.Pause.Root, "btn_resume"));
            if (Ui.Shop.IsOpen)
                return (Ui.Shop.Root, Ui.Shop.StartFocus());
            if (Ui.Vote.IsOpen)
                return (Ui.Vote.Root, Ui.Vote.StartFocus());
            if (SmuckoDome.Game.UI.UiStyle.Shown(Ui.Prematch.Root))
                return (Ui.Prematch.Root, UnityEngine.UIElements.UQueryExtensions.Q(Ui.Prematch.Root, "ready"));
            return (null, null);
        }

        /// <summary>controls.gd _menu_pad: the D-pad / stick move the focus, A presses, B backs out (the pause menu
        /// hud.gd:1024-1027, the mirror :1013, the vote menu :984; Settings closes itself), LB / RB step the pre-match tabs,
        /// the vote filters, the mirror's tabs. True when B closed something this frame.</summary>
        bool NavTick()
        {
            if (Ui == null)
                return false;
            var nav = Ui.Nav;
            var pin = nav.Read(Gamepad.current);
            nav.ShowRing = SmuckoDome.Game.Input.InputDevices.UsingPad;
            var (scope, start) = NavScope();
            if (scope != _navScope)
            {
                _navScope = scope;
                if (scope == null) nav.Drop();
                else nav.Use(scope, start);
            }
            else if (scope != null && (nav.Focus == null || !SmuckoDome.Game.UI.PadNav.Shows(nav.Focus, scope)))
                nav.Use(scope, start);   // (the menu rebuilt its buttons: back to its start)
            nav.Paint();
            if (scope == null || !pin.Any || (Ui.Settings.IsOpen && Ui.Settings.Listen != null))
                return false;   // (a binding being listened for takes the pad's presses)
            if (pin.Dir != Vector2Int.zero)
                nav.Move(pin.Dir);
            if (pin.Accept)
                nav.Submit();
            if (pin.Lb || pin.Rb)
            {
                int d = pin.Rb ? 1 : -1;
                bool did = true;
                if (scope == Ui.Prematch.Root) Ui.Prematch.StepTab(d);
                else if (scope == Ui.Vote.Root) { Ui.Vote.StepFilter(d); nav.Use(scope, Ui.Vote.StartFocus()); }
                else if (scope == Ui.Shop.Root) { Ui.Shop.StepTab(d); nav.Use(scope, Ui.Shop.StartFocus()); }
                else did = false;
                if (did)
                    SmuckoDome.Game.Audio.AudioSystem.Ui("click", 1.0);
            }
            if (pin.Cancel && !Ui.Settings.IsOpen)
            {
                if (scope == Ui.Pause.Root) { _menu = false; return true; }
                if (scope == Ui.Shop.Root) { CloseMirror(); return true; }
                if (scope == Ui.Vote.Root) { Ui.Vote.Hide(); return true; }
            }
            return false;
        }

        /// <summary>hud.gd:363-390 the pause menu's buttons.</summary>
        void PauseAsk(string id)
        {
            SmuckoDome.Game.Audio.AudioSystem.Ui("click", 1.0);
            switch (id)
            {
                case "resume":
                    _menu = false;
                    break;
                case "howto":
                    _menu = false;
                    _howTo = true;   // (hud.gd show_how_to_play: the card until Esc / Tab)
                    break;
                case "settings":
                    Ui?.Settings.Open();
                    break;
                case "start":
                    _menu = false;
                    Session.AskPrematch(Session.Roster.IAmHost ? "start" : "practice_end");
                    break;
                case "back":
                    _menu = false;
                    Session.AskPrematch("back");
                    break;
                case "yard":
                    _menu = false;
                    Session.AskEndMatch();
                    break;
                case "leave":
                    _menu = false;
                    Entry?.Leave();
                    break;
                case "unstuck":
                    _menu = false;
                    Session.Bugs.RequestUnstuck();   // (hud.gd:1047-1051)
                    break;
                case "report":
                    OpenReport();
                    break;
            }
        }

        /// <summary>voice_hud.gd / voice_players.gd / voice_settings.gd's meter, from the session's voice.</summary>
        void VoiceUiTick()
        {
            if (Ui == null)
                return;
            var v = Session.Voice;
            var ro = (Roster)Session.Roster;
            int me = Session.Net.MyId;
            int myTeam = v.TeamOf(me);
            var talking = new List<SmuckoDome.Game.UI.VoiceHud.Talker>();
            foreach (var pid in ro.Players.Keys())
                if (pid != me && v.IsTalking(pid))
                {
                    var e = ro.Players[pid];
                    int t = v.TeamOf(pid);
                    var cols = SmuckoDome.Core.Teams.TeamPlanner.TeamColors;
                    var c = t >= 0 && t < cols.Length ? SmuckoDome.Game.UI.UiStyle.Of(cols[t]) : SmuckoDome.Game.UI.UiStyle.Of(e.Color);
                    talking.Add(new SmuckoDome.Game.UI.VoiceHud.Talker { Pid = pid, Name = e.Name, Color = c, Muted = v.IsMuted(pid) });
                }
            Ui.VoiceHud.Set(v.Transmitting, v.VoiceMode(), myTeam, talking);
            if (_menu)
            {
                var ids = ro.Players.Keys();
                ids.Sort((a, b) => ro.SeqOf(a).CompareTo(ro.SeqOf(b)));
                var muted = SmuckoDome.Game.Voice.VoiceNet.Muted();
                var rows = new List<SmuckoDome.Game.UI.PauseMenu.PlayerRow>();
                foreach (var pid in ids)
                {
                    var e = ro.Players[pid];
                    // voice_players.gd: the host gets Kick, everyone else Vote kick; never on the listen-server host
                    bool listenHost = ro.IsHost(pid) && !ro.Dedicated;
                    bool iHost = ro.IAmHost;
                    rows.Add(new SmuckoDome.Game.UI.PauseMenu.PlayerRow { Pid = pid, Name = e.Name, You = pid == me, Bot = e.Bot, Host = ro.IsHost(pid), Muted = muted.Contains(e.Name),
                        CanKick = iHost && !listenHost, CanVotekick = !iHost && !listenHost, VoteRunning = Session.Kick.Running });
                }
                Ui.Pause.SetPlayers(rows);
                var k = Session.Kick;
                Ui.Pause.SetVote(k.Running ? GdFormat.F("KICK %s?  %d/%d yes, need %d  ·  %d s", (string)k.State["name"]!, GdVar.Int(k.State["yes"]),
                    (long)((System.Collections.IList)k.State["voters"]!).Count, GdVar.Int(k.State["need"]), GdVar.Int(k.State["t"])) : "", k.CanVote(), k.MyVote());
            }
            if (Ui.Settings.IsOpen && Ui.Settings.Page == "Voice")
                Ui.Settings.DrawMeter();
        }

        /// <summary>hud.gd:1073-1080 open_bug_report: the window (right after an unstuck, the note on its report).</summary>
        void OpenReport()
        {
            if (Ui == null || Ui.Report.IsOpen)
                return;
            _menu = false;
            Ui.Report.Open(Session.Bugs.Categories(), Session.Bugs.ClientContext(), Session.Bugs.PendingFollowUp());
        }

        /// <summary>The pause menu's entries now (hud.gd _set_paused's rules).</summary>
        public SmuckoDome.Game.UI.PauseModel PauseNow()
        {
            var h = Session.PrematchView?.H ?? new SmuckoDome.Core.Gd.GdDict<string, object?>();
            bool practice = Session.State == "play" && SmuckoDome.Game.UI.UiData.B(h.Get("practice", false));
            bool pvote = practice && h.Get("ep", null) is SmuckoDome.Core.Gd.GdDict<string, object?> ep && ep.Count > 0;
            return SmuckoDome.Game.UI.PauseModel.From(Session.ModeId == "lobby", Session.Roster.IAmHost, practice, pvote,
                SmuckoDome.Game.UI.EndVoteModel.From(Session.LastHud).On,
                SmuckoDome.Game.UI.PromptText.KeyOf("bug_report", SmuckoDome.Game.Input.InputDevices.UsingPad));
        }
        SmuckoDome.Game.CardMsg? _cardShown;

        /// <summary>results_card.gd on the UI root (section 7 #12): shown from the card message while the session is on
        /// its results, Tab for the details, gone after.</summary>
        void ResultsTick(int me)
        {
            var c = Session.State == "results" ? Session.LastCard : null;
            if (c == null)
            {
                if (_cardShown != null)
                {
                    Ui!.Results.Clear();
                    _cardShown = null;
                }
                return;
            }
            if (!ReferenceEquals(c, _cardShown))
            {
                _cardShown = c;
                Ui!.Results.TabKey = () => SmuckoDome.Game.UI.PromptText.KeyOf("scores", SmuckoDome.Game.Input.InputDevices.UsingPad);
                Ui.Results.Sound = (ev, vol) => SmuckoDome.Game.Audio.AudioSystem.Ui(ev, vol);
                Ui.Results.Show(c.ToCard(), me);
            }
            bool tab = TabHeld || (Session.Sampler == null && Gamepad.current != null && Gamepad.current.selectButton.isPressed);
            Ui!.Results.Tick(Time.deltaTime, tab && Application.isFocused);
        }

        /// <summary>scripts/music.gd: the yard's set (the casino's own, "Arroz Con Pollo", while I'm downstairs: casino.gd
        /// _process's <c>Audio.music("casino" if inside else "lobby")</c>), a game's own set (or its type's), the results sting.</summary>
        void MusicTick()
        {
            bool inCasino = MusicInCasino(Session);
            bool inLounge = inCasino && MusicInLounge(Session);
            string key = Session.ModeId + "|" + (Session.State == "results" ? "results" : "") + (inCasino ? "|casino" : "") + (inLounge ? "|lounge" : "");
            if (key == _musicFor || Session.ModeId == "")
                return;
            _musicFor = key;
            string set;
            if (Session.State == "results")
                set = "results";
            else if (Session.ModeId == "lobby")
                set = inLounge ? SmuckoDome.App.Lobby.LoungeTable.LoungeMusic : SmuckoDome.Core.Audio.MusicPlan.Place(inCasino);   // (LILITH'S lounge: its own set, crossfaded at the doorway)
            else
            {
                var meta = Session.Modes.MetaOf(Session.ModeId);
                set = SmuckoDome.Core.Audio.MusicPlan.SetFor(Session.ModeId, null, SmuckoDome.Game.Audio.AudioSystem.MusicTracks(),
                    meta != null && meta.Music != "" ? meta.Music : null, meta != null && meta.Length == "LONG", meta?.Type ?? "");
            }
            SmuckoDome.Game.Audio.AudioSystem.Music(set);
        }

        /// <summary>Is the viewer (me, or whom I'm spectating) inside the casino? (CasinoArea's zones: the same test as its fade.)</summary>
        public static bool MusicInCasino(GameSession s) => s.ModeId == "lobby" && s.Mode is LobbyMode lm && lm.Area != null && lm.Area.ViewerIn();

        /// <summary>Is the viewer in THE LOUNGE (LILITH'S room: its own music set)? Its walls are the zone: the set changes, with
        /// the music system's crossfade, as you pass the doorway.</summary>
        public static bool MusicInLounge(GameSession s)
            => s.Mode is LobbyMode lm && lm.Area != null && s.PlayersByPeer.TryGetValue(lm.Area.Viewer(), out var p) && p != null && p.Valid
               && SmuckoDome.App.Lobby.CasinoRoom.InLounge(p.Position);

        void Styles()
        {
            if (_big != null)
                return;
            _big = new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _big.normal.textColor = Color.white;
            _mid = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.UpperLeft };
            _mid.normal.textColor = Color.white;
            _box = new GUIStyle(GUI.skin.box) { fontSize = 18 };
        }

        void OnGUI()
        {
            if (Session == null)
                return;
            Styles();
            float w = Screen.width, h = Screen.height;
            // announcements
            float y = h * 0.18f;
            _said.RemoveAll(s => s.Until < Time.unscaledTime);
            foreach (var s in Ui != null ? new List<(string Text, bool Big, float Until)>() : _said)
            {
                GUI.Label(new Rect(0, y, w, s.Big ? 56 : 30), s.Text, s.Big ? _big : _mid);
                y += s.Big ? 56 : 30;
            }
            // (no on-screen instruction line: the owner hates screen text lines; key hints live on the machines and the
            // pre-match card, as in Godot)
            if (_menu)
            {
                if (Ui == null)
                    Menu(w, h);   // (the IMGUI one only without the UI root: the real one is Ui.Pause)
                return;
            }
            if (Session.State == "results" && Ui == null)
                Card(w, h);   // (the IMGUI list only without the UI root: the real card is Ui.Results)
            else if ((TabHeld || _howTo) && Session.State == "play" && !(Ui != null && Ui.Modes.TabTaken))
                TabCardView(w, h);
            else if (Session.State == "intro" && Ui == null)
                Ready(w, h);
            else if (Session.ModeId == "lobby" && Ui == null)
                Vote(w, h);

        }

        /// <summary>Hold Tab: the how-to-play card (hud.gd:945-961; not on the results card or the pre-round intro).</summary>
        bool TabHeld => Session.Sampler?.Controls is { } c ? c.Scores.IsPressed() : Keyboard.current != null && Keyboard.current.tabKey.isPressed;   // (the bound "scores")

        /// <summary>The Tab card (IMGUI placeholder for hud.gd's intro panel): title, team chip, goal, how lines, tip.</summary>
        void TabCardView(float w, float h)
        {
            var c = TabCardData.For(Session.Mode, Session.Modes, Session.ModeId);
            if (c == null)
                return;
            GUILayout.BeginArea(new Rect(w / 2 - 360, h * 0.15f, 720, h * 0.7f), _box);
            GUILayout.Label(c.Title + (c.Team != "" ? "      [" + c.Team + "]" : ""), _mid);
            GUILayout.Label(c.Goal, _mid);
            foreach (var line in c.How)
                GUILayout.Label("- " + line, _mid);
            if (c.Tip != "")
                GUILayout.Label("HIJINKS: " + c.Tip, _mid);
            GUILayout.Label("(release Tab to close)", _mid);
            GUILayout.EndArea();
        }

        void Menu(float w, float h)
        {
            GUILayout.BeginArea(new Rect(w / 2 - 160, h / 2 - 90, 320, 180), _box);
            GUILayout.Label("SMUCKODOME (Unity slice)", _mid);
            if (GUILayout.Button("Resume", GUILayout.Height(40)))
                _menu = false;
            if (Session.Mode != null && Session.ModeId != "lobby" && GUILayout.Button(Session.Roster.IAmHost ? "Back to the yard (host)" : "Back to the yard (vote)", GUILayout.Height(30)))
            {
                Session.AskEndMatch();
                _menu = false;
            }
            if (GUILayout.Button("Quit", GUILayout.Height(40)))
                Entry.QuitNow();
            GUILayout.EndArea();
        }

        void Vote(float w, float h)
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                GUI.Label(new Rect(w - 330, 10, 320, 30), "Tab: the VOTE board", _mid);
                return;
            }
            var games = new List<string>();
            foreach (var id in Session.Modes.Ids)
                if (id != "lobby" && id != "template")
                    games.Add(id);
            games.Add("random");
            GUILayout.BeginArea(new Rect(w - 340, 10, 330, 90 + games.Count * 46), _box);
            GUILayout.Label("VOTE: the next game", _mid);
            foreach (var id in games)
            {
                string name = Session.Modes.MetaOf(id)?.Name ?? id.ToUpperInvariant();
                if (GUILayout.Button((_myVote == id ? "> " : "") + name, GUILayout.Height(40)))
                {
                    _myVote = id;
                    SendVote(id, false);
                }
            }
            if (Session.Roster.IAmHost && GUILayout.Button("START NOW (host)", GUILayout.Height(36)))
                SendVote(_myVote, true);
            GUILayout.EndArea();
        }

        // ------------------------------------------------------------------ P4-YARD-17 the mirror (hud.gd:459-530)

        float _mirrorGone;

        string MyLook()
        {
            int me = Session.Net.MyId;
            var e = Session.Roster.Players.TryGetValue(me, out var r) ? r : null;
            return e != null ? SmuckoDome.Core.Players.Looks.Resolve(e.Look, e.Name) : "";
        }

        void OpenMirror()
        {
            if (Ui == null || Ui.Shop.IsOpen || !Session.PlayersByPeer.ContainsKey(Session.Net.MyId))
                return;
            if (Ui.Vote.IsOpen) Ui.Vote.Hide();
            _mirrorGone = 0f;
            Ui.Shop.M.MyLook = MyLook();
            Ui.Shop.M.Pad = SmuckoDome.Game.Input.InputDevices.UsingPad;
            Ui.Shop.M.Wallet = ShopWallet();
            Ui.Shop.Open();
        }

        void CloseMirror()
        {
            if (Ui == null) return;
            Ui.Shop.Close();
            if (Session.RigImpl != null) Session.RigImpl.Override = null;
            // hud.gd:478-482: your character back to facing where the body faces
            if (Session.PlayersByPeer.TryGetValue(Session.Net.MyId, out var p) && p is SmuckoDome.Game.Entities.PlayerBody pb && pb.Rig != null)
                pb.Rig.Holder.localRotation = Quaternion.identity;
        }

        /// <summary>hud.gd:505-527 _picker_tick: the booth's close-up while open; closes when you've really left (a
        /// look change respawns your body: keep it open through that, up to 2 s), or the yard's gone.</summary>
        void MirrorTick()
        {
            if (Ui == null || !Ui.Shop.IsOpen)
                return;
            if (!Session.PlayersByPeer.TryGetValue(Session.Net.MyId, out var p) || p == null)
            {
                _mirrorGone += Time.unscaledDeltaTime;
                if (Session.ModeId != "lobby" || _mirrorGone > 2f)
                    CloseMirror();
                return;
            }
            if (Session.ModeId != "lobby")
            {
                CloseMirror();
                return;
            }
            _mirrorGone = 0f;
            Ui.Shop.M.MyLook = MyLook();
            if (Session.RigImpl != null && Session.RigImpl.Cam != null && p is SmuckoDome.Game.Entities.PlayerBody pb)
            {
                var (pos, rot) = SmuckoDome.App.Yard.Mirror.CloseUp(pb.DrawnPosition);
                Session.RigImpl.Override = (pos, rot, Session.RigImpl.Cam.fieldOfView, Session.RigImpl.Cam.farClipPlane);
            }
            if (p is SmuckoDome.Game.Entities.PlayerBody me && me.Rig != null)
                me.Rig.Holder.rotation = SmuckoDome.App.Yard.Mirror.FaceCamera(me.DrawnPosition);   // (hud.gd:524-527)
        }

        /// <summary>What the shop asks for: a look goes to the server (set_look); buy / wear are YARD-17b's wallet
        /// messages; a try-on re-dresses my own body (with the rig).</summary>
        void ShopAsk(SmuckoDome.Game.UI.ShopModel.Ask a)
        {
            if (a.Kind == "look")
            {
                SmuckoDome.Game.UI.UserSettings.Look = a.Id;   // (hud.gd:492-495: kept in settings for next time)
                ((Roster)Session.Roster).LocalLook = a.Id;
                if (Session.IsServer) ((Roster)Session.Roster).ChangeLook(Session.Net.MyId, a.Id);
                else Session.Net.ToServer(new SetLookMsg { Look = a.Id }, Delivery.Reliable);
            }
            else if (a.Kind == "buy" || a.Kind == "wear")
                ShopRequest?.Invoke(a);
        }

        /// <summary>My wallet as the shop shows it (net.gd my_wallet; empty until the server's arrives).</summary>
        SmuckoDome.Game.UI.ClientWallet ShopWallet()
        {
            var w = new SmuckoDome.Game.UI.ClientWallet();
            var m = Session.Wallets.Mine;
            if (m == null) return w;
            w.Coins = m.Coins;
            w.Chips = m.Chips;
            w.Owned.AddRange(m.Owned);
            foreach (var kv in m.Outfit) w.Outfit[kv.Key] = kv.Value;
            return w;
        }

        /// <summary>P4-CAS-24, hud.gd:911-913 + casino.gd _hud_tick: the wallet card in the yard (not over the vote, the shop or a
        /// menu); down in SMUCKO'S it adds my chips, and my wins flash it.</summary>
        public readonly SmuckoDome.Game.UI.WalletCard Wallet = new SmuckoDome.Game.UI.WalletCard();
        SmuckoDome.App.Lobby.Casino? _walletCasino;
        double _walletRes = -1.0;

        void WalletTick(SmuckoDome.Game.Modes.ModeBase? mode)
        {
            if (Ui == null)
                return;
            var mine = Session.Wallets.Mine;
            var c = (mode as LobbyMode)?.Casino;
            Wallet.Coins = mine != null ? mine.Coins : -1;
            Wallet.Casino = c != null && c.HudInside;
            Wallet.Chips = c != null ? c.HudChips : -1;
            if (c != _walletCasino)
            {
                _walletCasino = c;
                _walletRes = c?.LastResultAt ?? -1.0;
            }
            if (c != null && c.LastResultAt != _walletRes && c.LastResult != null)
            {
                _walletRes = c.LastResultAt;
                long net = c.LastResult.Pay - c.LastResult.Stake;
                Wallet.Result(net, SmuckoDome.App.Lobby.WinFx.Big(c.LastResult.Stake, net));
            }
            Wallet.Tick(Time.deltaTime);
            bool on = Session.ModeId == "lobby" && mine != null && !Ui.Vote.IsOpen && !Ui.Shop.IsOpen && !_menu;
            SmuckoDome.Game.UI.UiStyle.Show(Ui.Wallet.Root, on);
            if (on)
                Ui.Wallet.Set(Wallet, Time.time);
        }

        /// <summary>YARD-17b: buy / wear to the server's wallet (Net.shop_request_buy / shop_request_wear).</summary>
        public Action<SmuckoDome.Game.UI.ShopModel.Ask>? ShopRequest;

        /// <summary>P4-YARD-07: the vote menu's model, made from the yard's vote list when it first opens.</summary>
        void OpenVote()
        {
            if (Ui == null || !(Session.Mode is LobbyMode lm))
                return;
            if (Ui.Vote.M == null || _voteFor != lm)
            {
                _voteFor = lm;
                Ui.Vote.Bind(new SmuckoDome.Game.UI.VoteMenuModel(lm.Vote, MetaCard));
            }
            VoteTick();
            Ui.Vote.Open();
        }

        LobbyMode? _voteFor;

        SmuckoDome.Core.Modes.IntroCard? MetaCard(string id)
        {
            var m = Session.Modes.MetaOf(id);
            if (m == null)
                return null;
            return new SmuckoDome.Core.Modes.IntroCard { Goal = m.Card.Goal, How = m.Card.How, Tip = m.Card.Tip, Team = m.Card.Team };
        }

        /// <summary>hud.gd:737-743 set_hud: the server's "votes" feed the menu; a HUD without them closes it.</summary>
        void VoteTick()
        {
            if (Ui == null)
                return;
            var h = Session.LastHud;
            var m = Ui.Vote.M;
            bool inYard = Session.ModeId == "lobby" && Session.Mode is LobbyMode lm && lm == _voteFor;
            if (!inYard)
            {
                if (Ui.Vote.IsOpen)
                    Ui.Vote.Hide();
                return;
            }
            if (m == null)
                return;
            m.Humans = Math.Max(1, Session.Roster.Players.Count);
            m.Host = Session.Roster.IAmHost;
            if (h != null && h.Extra.TryGetValue("votes", out var vo) && vo is SmuckoDome.Core.Gd.GdDict<string, object?> vd)
            {
                var by = new SmuckoDome.Core.Gd.GdDict<string, List<string>>();
                foreach (var kv in vd)
                {
                    var names = new List<string>();
                    if (kv.Value is System.Collections.IList l)
                        foreach (var n in l) names.Add(n?.ToString() ?? "");
                    by[kv.Key] = names;
                }
                string voted = h.Extra.TryGetValue("voted", out var v) ? v?.ToString() ?? "" : (h.Lines.Count > 1 ? h.Lines[1] : "");
                string center = h.Center ?? "";
                string me = Session.Roster.Players.TryGetValue(Session.Net.MyId, out var e) ? e.Name : "";
                m.ShowVotes(by, voted + (center != "" ? "   " + center : ""), me);
            }
            if (Ui.Vote.IsOpen)
                Ui.Vote.Paint();
        }

        Color VoterColor(string name)
        {
            foreach (var kv in Session.Roster.Players)
                if (kv.Value.Name == name)
                    return SmuckoDome.Game.UI.UiStyle.Of(kv.Value.Color);
            return SmuckoDome.Game.UI.UiStyle.Blue;
        }

        void SendVote(string id, bool start)
        {
            if (Session.IsServer && Session.Mode is LobbyMode lm)
            {
                if (start) lm.StartNowBy(Session.Net.MyId, id);
                else lm.Cast(Session.Net.MyId, id);
            }
            else
                Session.Net.ToServer(new VoteMsg { Id = id, Start = start }, Delivery.Reliable);
        }

        void Ready(float w, float h)
        {
            double clock;
            int readyN, humans;
            bool me;
            double goT;
            if (Session.IsServer && Session.PrematchN != null)
            {
                var c = Session.PrematchN.Clock;
                clock = c.ClockLeft();
                readyN = c.ReadyPeople();
                humans = c.Humans().Count;
                me = c.Ready.Has(1);
                goT = c.GoT;
            }
            else if (Session.LastPrematch != null)
            {
                var p = Session.LastPrematch;
                clock = p.Clock;
                readyN = p.ReadyN;
                humans = p.Humans;
                me = p.MeReady;
                goT = p.GoT;
            }
            else
                return;
            GUILayout.BeginArea(new Rect(w / 2 - 220, h * 0.55f, 440, 200), _box);
            GUILayout.Label((Session.Mode != null ? Session.Mode.Title : "") + "   starts in " + Math.Ceiling(clock) + " s", _mid);
            GUILayout.Label(readyN + " / " + humans + " READY" + (goT > 0 ? "   ·   MATCH IN " + Math.Ceiling(goT) : ""), _mid);
            if (GUILayout.Button(me ? "READY ✓ (V to cancel)" : "READY (V)", GUILayout.Height(50)))
                Session.AskPrematch("ready");
            if (Session.Roster.IAmHost && GUILayout.Button("START (host)", GUILayout.Height(36)))
                Session.AskPrematch("start");
            GUILayout.EndArea();
        }

        void Card(float w, float h)
        {
            var c = Session.LastCard;
            if (c == null)
                return;
            GUILayout.BeginArea(new Rect(w / 2 - 260, h * 0.2f, 520, 140 + c.Rows.Count * 30), _box);
            GUILayout.Label(c.Head + (c.Sub != "" ? "  ·  " + c.Sub : ""), _big);
            foreach (var r in c.Rows)
                GUILayout.Label(r.Rank + ".  " + r.Name + "   " + ValText(r.Val, c.Unit) + (r.Win ? "   WIN" : "") + (r.Mvp ? "   MVP" : ""), _mid);
            GUILayout.Label("Back to the yard in a moment...", _mid);
            GUILayout.EndArea();
        }

        /// <summary>results_card.gd:393-397 val_text: nothing for a row with no number (-1: team modes) or no unit.</summary>
        static string ValText(double v, string unit)
        {
            if (v < 0.0 || unit == "")
                return "";
            string n = Math.Abs(v - Math.Round(v)) < 1e-6 ? ((long)Math.Round(v)).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            return unit == "$" ? "$" + n : n + " " + unit;
        }
    }
}
