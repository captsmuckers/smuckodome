using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Chat;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// scripts/ui/chat_box.gd: the chat box, bottom left above the player list. The chat key (Enter) opens it, the
    /// team-chat key (Y) opens it in Team; Tab switches All / Team while typing (team matches only); Enter sends, Esc
    /// closes. New lines stay up SHOW_T s and fade over FADE_T (the last SHOWN only); the whole history shows while typing.
    /// While it's open the HUD counts as a menu (ClientUi's UiBlocking), so nothing moves your player.
    /// </summary>
    public sealed class ChatBox
    {
        public const double ShowT = 10.0, FadeT = 2.0;
        public const int KeepLines = 60, Shown = 7;

        public readonly VisualElement Root;
        readonly ScrollView _scroll;
        readonly VisualElement _row;
        readonly Label _chan;
        public readonly TextField Edit;
        readonly List<(Label L, double T)> _lines = new List<(Label, double)>();
        public bool Typing { get; private set; }
        public bool Team { get; private set; }
        /// <summary>The frame it last closed (ClientUi ignores that frame's Enter / Esc).</summary>
        public int ClosedFrame = -10;
        /// <summary>Am I on a team (chat.gd my_team &gt;= 0)?</summary>
        public Func<bool> OnTeam = () => false;
        /// <summary>chat.send(text, team).</summary>
        public Action<string, bool> Send = (_, __) => { };
        int _justOpened;

        public ChatBox()
        {
            Root = new VisualElement { name = "chat_box", pickingMode = PickingMode.Ignore };
            Root.style.position = Position.Absolute;
            Root.style.left = 12;
            Root.style.width = 500;
            Root.style.bottom = 40;
            Root.style.height = 250;
            Root.style.flexDirection = FlexDirection.Column;
            Root.style.justifyContent = Justify.FlexEnd;
            Root.style.paddingLeft = Root.style.paddingRight = Root.style.paddingTop = Root.style.paddingBottom = 8;
            Root.style.borderTopLeftRadius = Root.style.borderTopRightRadius = Root.style.borderBottomLeftRadius = Root.style.borderBottomRightRadius = 10;
            _scroll = new ScrollView(ScrollViewMode.Vertical) { name = "chat_scroll", pickingMode = PickingMode.Ignore };
            _scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _scroll.style.flexGrow = 1;
            _scroll.contentContainer.style.justifyContent = Justify.FlexEnd;
            _scroll.contentContainer.style.minHeight = Length.Percent(100);
            Root.Add(_scroll);
            _row = new VisualElement { name = "chat_row" };
            _row.style.flexDirection = FlexDirection.Row;
            _row.style.alignItems = Align.Center;
            _row.style.marginTop = 6;
            _chan = S.Text("ALL:", 17, Color.white, true, "chat_chan");
            _chan.style.minWidth = 62;
            _row.Add(_chan);
            Edit = new TextField { name = "chat_edit", maxLength = ChatNet.MaxLen };
            Edit.style.flexGrow = 1;
            Edit.style.fontSize = 17;
            Edit.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            _row.Add(Edit);
            Root.Add(_row);
            Close();
        }

        /// <summary>chat_box.gd:98 open.</summary>
        public void Open(bool asTeam)
        {
            Typing = true;
            Team = asTeam;
            S.Show(_row, true);
            Root.style.backgroundColor = new Color(0.05f, 0.04f, 0.1f, 0.55f);
            _scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _scroll.pickingMode = PickingMode.Position;
            Edit.value = "";
            ShowChan();
            _justOpened = 2;   // (the Enter that opened it must not also submit it)
            Edit.schedule.Execute(() => Edit.Focus());
            ScrollDown();
        }

        /// <summary>chat_box.gd:111 close.</summary>
        public void Close()
        {
            if (Typing)
                ClosedFrame = Time.frameCount;
            Typing = false;
            S.Show(_row, false);
            Root.style.backgroundColor = new Color(0.05f, 0.04f, 0.1f, 0f);
            _scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _scroll.pickingMode = PickingMode.Ignore;
            Edit.Blur();
            ScrollDown();
        }

        void ShowChan()
        {
            _chan.text = Team ? "TEAM:" : "ALL:";
            _chan.style.color = Team ? new Color(0.55f, 1f, 0.55f) : Color.white;
        }

        void OnKey(KeyDownEvent e)
        {
            if (!Typing)
                return;
            if (e.keyCode == KeyCode.Escape)
            {
                e.StopImmediatePropagation();
                Close();
            }
            else if (e.keyCode == KeyCode.Tab || e.character == '\t')
            {
                e.StopImmediatePropagation();
                if (e.keyCode == KeyCode.Tab && OnTeam())
                {
                    Team = !Team;
                    ShowChan();
                }
            }
            else if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && _justOpened <= 0)
            {
                e.StopImmediatePropagation();
                Submit(Edit.value);
            }
            else if (e.character == '\n' || e.character == '\r')
                e.StopImmediatePropagation();
        }

        /// <summary>chat_box.gd:139 _submit.</summary>
        public void Submit(string text)
        {
            if (text.Trim() != "")
                Send(text, Team && OnTeam());
            Close();
        }

        /// <summary>A rich-text-safe run of text (UI Toolkit tags are &lt;...&gt;; Godot escaped "[").</summary>
        public static string Esc(string s) => "<noparse>" + s.Replace("</noparse>", "</ noparse>") + "</noparse>";

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>chat_box.gd:151-176 the line's markup: system lines grey italic; "[TEAM] " in green, the name in the
        /// sender's colour lightened 25 %, bold.</summary>
        public static string Markup(ChatLine l)
        {
            if (l.Kind == ChatNet.System)
                return "<i><color=#D8D0B8>" + Esc(l.Text) + "</color></i>";
            var c = Color.Lerp(new Color(l.Color.R, l.Color.G, l.Color.B), Color.white, 0.25f);
            string tag = l.Kind == ChatNet.Team ? "<color=#7DFF7D>[TEAM]</color> " : "";
            return tag + "<b><color=#" + Hex(c) + ">" + Esc(l.Name) + "</color></b>: " + Esc(l.Text);
        }

        /// <summary>chat_box.gd add_line.</summary>
        public void AddLine(ChatLine l, double now)
        {
            var lb = new Label(Markup(l)) { name = "chat_line", enableRichText = true, pickingMode = PickingMode.Ignore };
            lb.style.fontSize = 17;
            lb.style.whiteSpace = WhiteSpace.Normal;
            lb.style.color = Color.white;
            lb.style.unityTextOutlineColor = Color.black;
            lb.style.unityTextOutlineWidth = 0.25f;
            lb.style.marginBottom = 2;
            _scroll.Add(lb);
            _lines.Add((lb, now));
            while (_lines.Count > KeepLines)
            {
                _lines[0].L.RemoveFromHierarchy();
                _lines.RemoveAt(0);
            }
            ScrollDown();
        }

        public int LineCount => _lines.Count;
        public Label LineAt(int i) => _lines[i].L;

        void ScrollDown() => _scroll.schedule.Execute(() => _scroll.scrollOffset = new Vector2(0, float.MaxValue));

        /// <summary>chat_box.gd _process: fade the recent lines; all of them while typing.</summary>
        public void Tick(double now)
        {
            if (_justOpened > 0)
                _justOpened--;
            int n = _lines.Count;
            for (int k = 0; k < n; k++)
            {
                var lb = _lines[k].L;
                if (Typing)
                {
                    lb.style.display = DisplayStyle.Flex;
                    lb.style.opacity = 1f;
                    continue;
                }
                double age = now - _lines[k].T;
                float a = k >= n - Shown ? Mathf.Clamp01((float)((ShowT - age) / FadeT)) : 0f;
                lb.style.display = a > 0f ? DisplayStyle.Flex : DisplayStyle.None;
                lb.style.opacity = a;
            }
        }
    }
}
