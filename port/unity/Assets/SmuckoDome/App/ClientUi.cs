using System;
using System.Collections.Generic;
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

        public void Hook()
        {
            Ui = SmuckoDome.Game.UI.UiRoot.Create(transform);
            Ui.Prematch.Ask = what => Session.AskPrematch(what);
            Ui.Vote.Vote = (id, start) =>
            {
                if (!start)
                    _myVote = id;
                SendVote(id, start);
            };
            Session.Announced += (t, big) => Ui.Hud.Announce(t, big);
            Session.Announced += (t, big) =>
            {
                _said.Add((t, big, Time.unscaledTime + (big ? 2.5f : 4f)));
                if (_said.Count > 5)
                    _said.RemoveAt(0);
            };
        }

        bool Panel => _menu || Session.ModeId == "lobby" || Session.State == "intro" || Session.State == "results";

        void Update()
        {
            if (Session == null)
                return;
            if (Session.ModeId != _lastMode)
            {
                _lastMode = Session.ModeId;
                _myVote = "";
                _musicFor = "";
            }
            MusicTick();
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                _menu = !_menu;
            if (kb != null && kb.vKey.wasPressedThisFrame && Session.State == "intro")
                Session.AskPrematch("ready");
            else if (kb != null && kb.vKey.wasPressedThisFrame && Session.State == "play" && SmuckoDome.Game.UI.EndVoteModel.From(Session.LastHud).On
                && !(Session.PrematchN?.Clock.Practicing ?? false))
                Session.AskEndMatch();   // game.gd:481: in a match, Vote agrees to the BACK TO THE YARD vote
            if (kb != null && kb.tabKey.wasPressedThisFrame)
                _free = !_free;
            bool wantFree = _menu || _free || (Panel && Session.State != "play") || (Session.ModeId == "lobby" && _free)
                || (Session.Mode != null && Session.Mode.CursorMode && Session.State == "play");
            if (!wantFree && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Application.isFocused)
                Cursor.lockState = CursorLockMode.Locked;
            if (wantFree && Cursor.lockState == CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.None;
            Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            UiTick();
        }

        /// <summary>The screens from what this peer knows (hud.gd set_hud / prematch_hud.gd show_hud).</summary>
        void UiTick()
        {
            if (Ui == null)
                return;
            var mode = Session.Mode;
            bool playing = Session.State == "play" && Session.ModeId != "lobby";
            Ui.Hud.Tick();
            SmuckoDome.Game.UI.UiStyle.Show(Ui.Hud.Root, playing && !_menu);
            if (playing)
                Ui.Hud.Set(SmuckoDome.Game.UI.ModeHudView.Describe(Session.LastHud), mode?.OwnTopBar ?? false);
            // the bottom prompt (S-UI-03): a world button under the crosshair, else the mode's prompt_for
            bool pad = SmuckoDome.Game.Input.InputDevices.UsingPad;
            string pName = "", pText = "";
            var mine = Session.PlayersByPeer.TryGetValue(Session.Net.MyId, out var myp) ? myp as SmuckoDome.Game.Entities.PlayerBody : null;
            if (Session.State == "play" && mode != null && mine != null && !_menu)
            {
                var rig = Session.Rig;   // (world_buttons.gd _pick_now: the client's own pick down the camera ray)
                string hk = rig != null && Session.Buttons != null ? Session.Buttons.Pick(rig.CamPosition, rig.Aim(), mine.Position) : "";
                if (hk != "" && Session.Buttons!.HoverCard(hk, mine.Team, pad, mode.ButtonActions()) is var hc && hc != null)
                {
                    pName = hc.Value.Name;
                    pText = hc.Value.Chip;
                }
                else
                {
                    string pf = mode.PromptFor(mine);
                    pText = SmuckoDome.Game.UI.PromptText.FillPrompt(pf.StartsWith("=", StringComparison.Ordinal) ? pf.Substring(1) : pf, pad);
                }
            }
            Ui.Prompt.Set(pText, pName);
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
            bool vote = Session.ModeId == "lobby" && !_menu && Cursor.lockState != CursorLockMode.Locked;
            SmuckoDome.Game.UI.UiStyle.Show(Ui.Vote.Root, vote);
            if (vote)
                Ui.Vote.Set(SmuckoDome.Game.UI.VoteBoardModel.From(Session.Modes, _myVote, Session.Roster.IAmHost));
        }

        bool _free;
        string _musicFor = "";

        /// <summary>scripts/music.gd: the yard's set, a game's own set (or its type's), the results sting.</summary>
        void MusicTick()
        {
            string key = Session.ModeId + "|" + (Session.State == "results" ? "results" : "");
            if (key == _musicFor || Session.ModeId == "")
                return;
            _musicFor = key;
            string set;
            if (Session.State == "results")
                set = "results";
            else if (Session.ModeId == "lobby")
                set = SmuckoDome.Core.Audio.MusicPlan.Place(false);
            else
            {
                var meta = Session.Modes.MetaOf(Session.ModeId);
                set = SmuckoDome.Core.Audio.MusicPlan.SetFor(Session.ModeId, null, SmuckoDome.Game.Audio.AudioSystem.MusicTracks(),
                    meta != null && meta.Music != "" ? meta.Music : null, meta != null && meta.Length == "LONG", meta?.Type ?? "");
            }
            SmuckoDome.Game.Audio.AudioSystem.Music(set);
        }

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
            GUI.Label(new Rect(10, h - 30, w, 26), GdLine(), _mid);
            if (_menu)
            {
                Menu(w, h);
                return;
            }
            if (Session.State == "results")
                Card(w, h);
            else if (TabHeld && Session.State == "play")
                TabCardView(w, h);
            else if (Session.State == "intro" && Ui == null)
                Ready(w, h);
            else if (Session.ModeId == "lobby" && Ui == null)
                Vote(w, h);
            else if (Session.ModeId == "lobby" && Cursor.lockState == CursorLockMode.Locked)
                GUI.Label(new Rect(w - 330, 10, 320, 30), "Tab: the VOTE board", _mid);
        }

        /// <summary>Hold Tab: the how-to-play card (hud.gd:945-961; not on the results card or the pre-round intro).</summary>
        static bool TabHeld => Keyboard.current != null && Keyboard.current.tabKey.isPressed;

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

        string GdLine()
        {
            string m = Session.Mode != null ? Session.Mode.Title : "(connecting)";
            return m + "   ·   WASD move · mouse look · Space jump · Shift sprint · LMB grab/throw · RMB slap · Tab mouse · Esc menu";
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

        void SendVote(string id, bool start)
        {
            if (Session.IsServer && Session.Mode is LobbyMode lm)
            {
                if (start) lm.StartNowBy(1, id);
                else lm.Cast(1, id);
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
                GUILayout.Label(r.Rank + ".  " + r.Name + "   " + r.Val + " " + c.Unit + (r.Win ? "   WIN" : "") + (r.Mvp ? "   MVP" : ""), _mid);
            GUILayout.Label("Back to the yard in a moment...", _mid);
            GUILayout.EndArea();
        }
    }
}
