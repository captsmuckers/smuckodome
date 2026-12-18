using System;
using System.Collections.Generic;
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
