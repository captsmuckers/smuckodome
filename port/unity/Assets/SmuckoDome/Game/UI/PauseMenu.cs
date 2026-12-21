using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// hud.gd:327-428 the pause menu (Esc / Start): PAUSED "(it's online: the game keeps going)", then Resume, How to play,
    /// Settings, Start match (practice only: the host starts it, anyone else votes / agrees), Back to settings (practice,
    /// the host only), Back to the yard (not in the yard: the host ends the match, anyone else votes / agrees), Leave server
    /// (back to the server list). The entries and their words are PauseModel (pure); the screen fires Ask(id).
    /// Godot's extras under them (Unstuck, Report a bug, the voice mutes) wait for those systems in Unity.
    /// </summary>
    public sealed class PauseModel
    {
        public readonly List<(string Id, string Text, string Color, string Tip)> Entries = new List<(string, string, string, string)>();

        /// <summary>hud.gd:404-428 _set_paused's rules. inYard: the mode is the yard (lobby); host: I'm the host; practice: a
        /// practice warm-up runs; practiceVote: someone asked to start; endVote: a back-to-the-yard vote runs.</summary>
        public static PauseModel From(bool inYard, bool host, bool practice, bool practiceVote, bool endVote, string reportKey = "F8")
        {
            var m = new PauseModel();
            m.Entries.Add(("resume", "Resume", "green", ""));
            m.Entries.Add(("howto", "How to play", "yellow", ""));
            m.Entries.Add(("settings", "Settings", "blue", ""));
            if (practice && !inYard)
                m.Entries.Add(("start", host ? "Start match" : (practiceVote ? "Agree: start the match" : "Vote: start the match"), "green",
                    host ? "Ends practice: MATCH IN 5, then the real match" : "Ends practice if more than half agree"));
            if (practice && host && !inYard)
                m.Entries.Add(("back", "Back to settings", "blue", "Ends practice: everyone goes back to the pre-match screen"));
            if (!inYard)
                m.Entries.Add(("yard", host ? "Back to the yard" : (endVote ? "Agree: back to the yard" : "Vote: back to the yard"), "orange",
                    (host ? "Ends {0} for everyone (you're the host)" : "Ends {0} if more than half agree").Replace("{0}", practice ? "practice" : "the match")));
            m.Entries.Add(("leave", "Leave server", "red", ""));
            // hud.gd:1046-1065 _add_bug_buttons: the extras, a little apart from Leave server
            m.Entries.Add(("unstuck", "Unstuck", "orange", ""));
            m.Entries.Add(("report", "Report a bug", "paper", "Tell us what went wrong (" + reportKey + ")"));
            return m;
        }

        public bool Has(string id) => Entries.Exists(e => e.Id == id);
        public string TextOf(string id) => Entries.Find(e => e.Id == id).Text ?? "";
    }

    public sealed class PauseMenu
    {
        public readonly VisualElement Root = new VisualElement { name = "pause" };
        readonly VisualElement _list;
        string _sig = "";
        /// <summary>An entry was pressed (its id).</summary>
        public Action<string> Ask = _ => { };
        public PauseModel Model = new PauseModel();

        public PauseMenu()
        {
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;
            Root.style.display = DisplayStyle.None;
            var dim = new VisualElement { name = "dim" };
            dim.style.position = Position.Absolute;
            dim.style.left = dim.style.right = dim.style.top = dim.style.bottom = 0;
            dim.style.backgroundColor = new Color(S.Ink.r, S.Ink.g, S.Ink.b, 0.45f);
            Root.Add(dim);
            var center = new VisualElement();
            center.style.position = Position.Absolute;
            center.style.left = center.style.right = center.style.top = center.style.bottom = 0;
            center.style.alignItems = Align.Center;
            center.style.justifyContent = Justify.Center;
            center.style.flexDirection = FlexDirection.Row;
            Root.Add(center);
            var card = S.Pad(S.Box(new VisualElement { name = "card" }, S.Cream, 22, 4, 8), 26, 26);
            card.style.width = 372;
            center.Add(card);
            var t = S.Text("PAUSED", 32, S.Ink, true, "title");
            t.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(t);
            var sub = S.Text("(it's online: the game keeps going)", 13, S.Muted, false, "sub");
            sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            sub.style.marginBottom = 12;
            card.Add(sub);
            _list = new VisualElement { name = "entries" };
            card.Add(_list);
            // voice_players.gd: PLAYERS, each with its tags and a Mute toggle (beside the card: 720 px has no room under it)
            _players = S.Pad(S.Box(new VisualElement { name = "players" }, S.Cream, 22, 4, 8), 18, 18);
            _players.style.width = 300;
            _players.style.maxHeight = 560;
            _players.style.marginLeft = 16;
            _players.style.alignSelf = Align.Center;
            // voice_players.gd _kickrow: the running vote kick ("KICK Bob?  1/3 yes, need 2  ·  25 s  [Yes] [No]")
            _kickRow = new VisualElement { name = "kick_row" };
            _kickRow.style.flexDirection = FlexDirection.Row;
            _kickRow.style.alignItems = Align.Center;
            _kickRow.style.flexWrap = Wrap.Wrap;
            _kickRow.style.marginBottom = 8;
            S.Show(_kickRow, false);
            _players.Add(_kickRow);
            var pt = S.Text("PLAYERS", 14, S.Muted, true, "players_title");
            pt.style.marginBottom = 6;
            _players.Add(pt);
            _pscroll = new ScrollView(ScrollViewMode.Vertical) { name = "players_scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            _pscroll.style.flexShrink = 1;
            _pscroll.style.minHeight = 0;
            _players.Add(_pscroll);
            center.Add(_players);
        }

        readonly VisualElement _players;
        readonly ScrollView _pscroll;
        string _psig = "";
        /// <summary>The Mute toggle (name, muted now).</summary>
        public Action<string, bool> Mute = (_, __) => { };
        /// <summary>kick.gd request_kick / request_votekick / request_vote.</summary>
        public Action<int> Kick = _ => { }, Votekick = _ => { };
        public Action<bool> Vote = _ => { };
        readonly VisualElement _kickRow;
        string _ksig = "";
        int _armed;          // (the peer whose Kick waits for its confirm press)
        double _armedUntil;
        /// <summary>Seconds (the 3 s "Sure?"; tests move it).</summary>
        public Func<double> Clock = () => Time.unscaledTimeAsDouble;

        public struct PlayerRow
        {
            public int Pid;
            public string Name;
            public bool You, Bot, Host, Muted;
            /// <summary>voice_players.gd: I'm the host and they aren't the listen-server host: Kick.</summary>
            public bool CanKick;
            /// <summary>Not the host: Vote kick (disabled while a vote runs).</summary>
            public bool CanVotekick, VoteRunning;
        }

        /// <summary>voice_players.gd _refresh_vote: the running vote's line, and Yes / No for a voter (mine lit).
        /// text "" = no vote.</summary>
        public void SetVote(string text, bool canVote, int myVote)
        {
            string sig = text + "|" + canVote + "|" + myVote;
            if (sig == _ksig)
                return;
            _ksig = sig;
            _kickRow.Clear();
            S.Show(_kickRow, text != "");
            if (text == "")
                return;
            var l = S.Text(text, 15, S.Red, true, "kick_line");
            l.style.flexGrow = 1;
            l.style.whiteSpace = WhiteSpace.Normal;
            _kickRow.Add(l);
            if (!canVote)
                return;
            foreach (bool yes in new[] { true, false })
            {
                bool on = myVote == (yes ? 1 : -1);
                bool y = yes;
                var b = S.Btn(yes ? "Yes" : "No", on ? (yes ? S.Red : S.Green) : S.Paper, on ? Color.white : S.Ink, () => Vote(y), 14, yes ? "vote_yes" : "vote_no");
                S.Pad(b, 10, 2);
                b.style.marginLeft = 4;
                _kickRow.Add(b);
            }
        }

        /// <summary>voice_players.gd _kick_pressed: Kick needs a second press within 3 s ("Sure?").</summary>
        public void KickPressed(int pid)
        {
            if (_armed == pid && Clock() < _armedUntil)
            {
                _armed = 0;
                _psig = "";
                Kick(pid);
                return;
            }
            _armed = pid;
            _armedUntil = Clock() + 3.0;
            _psig = "";   // (redraw: "Sure?")
        }

        public bool Armed(int pid) => _armed == pid && Clock() < _armedUntil;

        /// <summary>voice_players.gd refresh: in join order; "(you)", "[bot]", a HOST tag; Mute / Muted for the others.
        /// (Kick / Vote kick: the kick system isn't ported.)</summary>
        public void SetPlayers(List<PlayerRow> rows)
        {
            var sig = new System.Text.StringBuilder();
            foreach (var r in rows)
                sig.Append(r.Pid).Append(r.Name).Append(r.You).Append(r.Bot).Append(r.Host).Append(r.Muted).Append(r.CanKick).Append(r.CanVotekick).Append(r.VoteRunning).Append(Armed(r.Pid)).Append('|');
            if (sig.ToString() == _psig)
                return;
            _psig = sig.ToString();
            _pscroll.Clear();
            int others = 0;
            foreach (var r in rows)
            {
                var row = new VisualElement { name = "player_" + r.Pid };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 4;
                row.style.flexShrink = 0;
                if (r.Host)
                {
                    var tag = S.Text("HOST", 12, S.Ink, true, "host");
                    S.Box(tag, S.Yellow, 6, 2, 0);
                    S.Pad(tag, 5, 1);
                    tag.style.marginRight = 6;
                    tag.tooltip = "The server host: can start the next game and kick players";
                    row.Add(tag);
                }
                var l = S.Text(r.Name + (r.You ? "  (you)" : "") + (r.Bot ? "  [bot]" : ""), 16, S.Ink, false, "name");
                l.style.flexGrow = 1;
                l.style.overflow = Overflow.Hidden;
                row.Add(l);
                if (!r.You)
                {
                    others++;
                    string nm = r.Name;
                    bool m = r.Muted;
                    int pid = r.Pid;
                    if (r.CanKick)
                    {
                        bool sure = Armed(pid);
                        var k = S.Btn(sure ? "Sure?" : "Kick", sure ? S.Red : S.Paper, sure ? Color.white : S.Red, () => KickPressed(pid), 14, "kick");
                        k.tooltip = GdFormat.F("Disconnect %s (they can't rejoin for 5 minutes)", nm);
                        S.Pad(k, 10, 2);
                        k.style.marginRight = 4;
                        row.Add(k);
                    }
                    else if (r.CanVotekick)
                    {
                        var vk = S.Btn("Vote kick", S.Paper, S.Red, () => Votekick(pid), 14, "votekick");
                        vk.tooltip = GdFormat.F("Start a vote to kick %s (more than half of the others must agree in 30 s)", nm);
                        vk.SetEnabled(!r.VoteRunning);
                        S.Pad(vk, 10, 2);
                        vk.style.marginRight = 4;
                        row.Add(vk);
                    }
                    var b = S.Btn(m ? "Muted" : "Mute", m ? S.Red : S.Paper, m ? Color.white : S.Ink, () => Mute(nm, !m), 14, "mute");
                    S.Pad(b, 10, 2);
                    row.Add(b);
                }
                _pscroll.Add(row);
            }
            _players.Q<Label>("players_title").text = others > 0 ? "PLAYERS" : "Nobody else here yet.";
        }

        public bool IsOpen => Root.style.display != DisplayStyle.None;

        /// <summary>Shown or not, with these entries (rebuilt only when they change).</summary>
        public void Set(bool open, PauseModel m)
        {
            S.Show(Root, open);
            Model = m;
            string sig = string.Join("|", m.Entries.ConvertAll(e => e.Id + ":" + e.Text));
            if (sig == _sig)
                return;
            _sig = sig;
            _list.Clear();
            foreach (var e in m.Entries)
            {
                string id = e.Id;
                var col = S.Named(e.Color);
                var b = S.Btn(e.Text, col, e.Color == "yellow" || e.Color == "paper" ? S.Ink : Color.white, () => Ask(id), 19, "btn_" + id);
                b.style.height = 46;
                b.style.marginBottom = 12;
                if (id == "unstuck")
                    b.style.marginTop = 6;   // (hud.gd:396-398 the gap before the extras)
                if (e.Tip != "")
                    b.tooltip = e.Tip;
                _list.Add(b);
            }
        }
    }
}
