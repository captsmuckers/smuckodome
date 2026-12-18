using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bugs;
using SmuckoDome.Core.Gd;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// scripts/ui/bug_report.gd: the bug report window (pause menu &gt; Report a bug, or F8). REPORT A BUG (or ADD A NOTE TO
    /// REPORT #n right after an unstuck), the category (preselected: "Where I am: ..."; a list to pick from, Godot's
    /// OptionButton), the details box (2000 characters, a counter), the attached info (collapsed; exactly what gets
    /// sent) and Cancel / Send. Esc / Start / B close it (ClientUi). The categories and the sending are BugsNet's.
    /// </summary>
    public sealed class BugReportWindow
    {
        public const int Max = BugRules.MaxText;
        public readonly VisualElement Root = new VisualElement { name = "bug_report" };
        readonly Label _title, _sub, _count, _status;
        readonly Button _cat, _info, _send, _cancel;
        readonly TextField _text;
        readonly Label _infoText;
        readonly ScrollView _infoBox, _list;
        readonly VisualElement _listCard;
        public GdDict<string, object?> Ctx = new GdDict<string, object?>();
        public GdDict<string, object?> Follow = new GdDict<string, object?>();
        /// <summary>(category, label) in list order; the first is "Where I am: ..." when known.</summary>
        public readonly List<(string Cat, string Label)> Items = new List<(string, string)>();
        public int Selected;
        bool _sent;
        double _closeAt = -1;
        /// <summary>Send(category, text, ctx, follow n).</summary>
        public Action<string, string, GdDict<string, object?>, long> Send = (_, __, ___, ____) => { };
        public Action Closed = () => { };

        public bool IsOpen => S.Shown(Root);
        public string Category => Items.Count > 0 ? Items[Selected].Cat : "";
        public string Status => _status.text;
        public string Text
        {
            get => _text.value;
            set
            {
                _text.value = value.Length > Max ? value.Substring(0, Max) : value;
                Count();
            }
        }

        public BugReportWindow()
        {
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;
            Root.style.display = DisplayStyle.None;
            var dim = new VisualElement();
            dim.style.position = Position.Absolute;
            dim.style.left = dim.style.right = dim.style.top = dim.style.bottom = 0;
            dim.style.backgroundColor = new Color(S.Ink.r, S.Ink.g, S.Ink.b, 0.55f);
            Root.Add(dim);
            var center = new VisualElement();
            center.style.position = Position.Absolute;
            center.style.left = center.style.right = center.style.top = center.style.bottom = 0;
            center.style.alignItems = Align.Center;
            center.style.justifyContent = Justify.Center;
            Root.Add(center);
            var card = S.Pad(S.Box(new VisualElement { name = "card" }, S.Cream, 22, 4, 8), 22, 22);
            card.style.width = 640;
            center.Add(card);
            card.Add(_title = S.Text("REPORT A BUG", 28, S.Ink, true, "title"));
            card.Add(_sub = S.Text("", 14, S.Muted, false, "sub"));
            _sub.style.whiteSpace = WhiteSpace.Normal;
            _sub.style.marginBottom = 8;
            card.Add(Caption("What is it about?"));
            _cat = S.Btn("", S.Paper, S.Ink, ToggleList, 16, "category");
            _cat.style.unityTextAlign = TextAnchor.MiddleLeft;
            card.Add(_cat);
            card.Add(Caption("What happened? (and what did you expect?)"));
            _text = new TextField { name = "details", multiline = true, maxLength = Max };
            _text.style.height = 170;
            _text.style.whiteSpace = WhiteSpace.Normal;
            Paper(_text);
            _text.RegisterValueChangedCallback(_ => Count());
            card.Add(_text);
            card.Add(_count = S.Text("", 13, S.Muted, false, "count"));
            _count.style.unityTextAlign = TextAnchor.MiddleRight;
            _info = S.Btn("", S.Cream, S.Ink, ToggleInfo, 15, "info");
            _info.style.borderTopWidth = _info.style.borderBottomWidth = _info.style.borderLeftWidth = _info.style.borderRightWidth = 0;
            _info.style.unityTextAlign = TextAnchor.MiddleLeft;
            card.Add(_info);
            _infoBox = new ScrollView(ScrollViewMode.Vertical) { name = "info_box" };
            _infoBox.style.height = 160;
            _infoBox.style.display = DisplayStyle.None;
            _infoBox.contentViewport.style.overflow = Overflow.Hidden;
            _infoBox.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _infoBox.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Paper(_infoBox);
            _infoBox.Add(_infoText = S.Text("", 12, S.Ink, false, "info_text"));
            _infoText.style.whiteSpace = WhiteSpace.Normal;
            card.Add(_infoBox);
            card.Add(_status = S.Text("", 16, S.Ink, true, "status"));
            _status.style.whiteSpace = WhiteSpace.Normal;
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.FlexEnd;
            row.style.marginTop = 6;
            card.Add(row);
            row.Add(_cancel = S.Btn("Cancel", S.Paper, S.Ink, Close, 17, "cancel"));
            _cancel.style.width = 130;
            _cancel.style.marginRight = 10;
            row.Add(_send = S.Btn("Send report", S.Green, Color.white, OnSend, 17, "send"));
            _send.style.width = 170;
            // the category list (over the card)
            _listCard = S.Pad(S.Box(new VisualElement { name = "cat_list" }, S.Paper, 14, 3, 5), 8, 8);
            _listCard.style.position = Position.Absolute;
            _listCard.style.width = 600;
            _listCard.style.height = 420;
            _listCard.style.display = DisplayStyle.None;
            _list = new ScrollView(ScrollViewMode.Vertical);
            _list.style.flexGrow = 1;
            _list.contentViewport.style.overflow = Overflow.Hidden;
            _list.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _list.mouseWheelScrollSize = 40;
            _listCard.Add(_list);
            center.Add(_listCard);
        }

        static Label Caption(string s)
        {
            var l = S.Text(s, 16, S.Ink, true, "caption");
            l.style.marginTop = 6;
            return l;
        }

        static void Paper(VisualElement t)
        {
            t.style.backgroundColor = S.Paper;
            t.style.color = S.Ink;
            t.style.borderTopWidth = t.style.borderBottomWidth = t.style.borderLeftWidth = t.style.borderRightWidth = 3;
            t.style.borderTopColor = t.style.borderBottomColor = t.style.borderLeftColor = t.style.borderRightColor = S.Ink;
            t.style.borderTopLeftRadius = t.style.borderTopRightRadius = t.style.borderBottomLeftRadius = t.style.borderBottomRightRadius = 10;
            t.style.paddingLeft = t.style.paddingRight = t.style.paddingTop = t.style.paddingBottom = 6;
        }

        /// <summary>bug_report.gd:37-143 _ready: a fresh report (follow empty) or a note on the last unstuck's.</summary>
        public void Open(List<string> cats, GdDict<string, object?> ctx, GdDict<string, object?> follow)
        {
            Follow = follow;
            bool note = follow.Count > 0;
            Ctx = note && follow.Get("ctx", null) is GdDict<string, object?> fc ? fc : ctx;
            _title.text = note ? GdFormat.F("ADD A NOTE TO REPORT #%d", GdVar.Int(follow.Get("n", 0L))) : "REPORT A BUG";
            _sub.text = note ? "You were unstuck and the report was sent. Tell us what happened (optional)."
                : "It goes to whoever runs this server, with the info below. Nothing leaves the server.";
            string here = note ? GdVar.Str(follow.Get("cat", "")) : GdVar.Str(Ctx.Get("where", ""));
            Items.Clear();
            if (here != "" && cats.Contains(here))
                Items.Add((here, "Where I am: " + here));
            foreach (var c in cats)
                Items.Add((c, c));
            _list.Clear();
            for (int i = 0; i < Items.Count; i++)
            {
                int ii = i;
                var b = S.Btn(Items[i].Label, S.Paper, S.Ink, () => Pick(ii), 15, "cat_" + i);
                b.style.unityTextAlign = TextAnchor.MiddleLeft;
                b.style.marginBottom = 4;
                b.style.flexShrink = 0;
                _list.Add(b);
            }
            Pick(0);
            _text.value = "";
            _cancel.text = note ? "No thanks" : "Cancel";
            _send.text = note ? "Send note" : "Send report";
            _send.SetEnabled(true);
            _sent = false;
            _closeAt = -1;
            _status.text = "";
            _infoText.text = InfoText(Ctx);
            S.Show(_infoBox, false);
            SetInfoLabel();
            Count();
            S.Show(_listCard, false);
            S.Show(Root, true);
        }

        public void Pick(int i)
        {
            Selected = Mathf.Clamp(i, 0, Math.Max(0, Items.Count - 1));
            _cat.text = (Items.Count > 0 ? Items[Selected].Label : "") + "   ▾";
            S.Show(_listCard, false);
        }

        public bool ListOpen => S.Shown(_listCard);
        void ToggleList() => S.Show(_listCard, !S.Shown(_listCard));

        void Count()
        {
            if (_text.value.Length > Max)
                _text.value = _text.value.Substring(0, Max);
            _count.text = GdFormat.F("%d / %d", (long)_text.value.Length, (long)Max);
        }

        public bool InfoShown => S.Shown(_infoBox);
        void SetInfoLabel() => _info.text = GdFormat.F("Attached info %s  (where you are, camera, ping, your last log lines)", InfoShown ? "▾" : "▸");

        void ToggleInfo()
        {
            S.Show(_infoBox, !InfoShown);
            SetInfoLabel();
        }

        /// <summary>bug_report.gd:187-191 _info_text: the context as JSON (without the log), then the log lines.</summary>
        public static string InfoText(GdDict<string, object?> ctx)
        {
            var shown = new GdDict<string, object?>();
            foreach (var k in ctx.Keys())
                if (k != "log")
                    shown[k] = ctx[k];
            var lines = new List<string>();
            if (ctx.Get("log", null) is List<object?> l)
                foreach (var x in l)
                    lines.Add(GdVar.Str(x));
            return GdJson.Stringify(shown, "  ") + "\n\nLast log lines:\n" + string.Join("\n", lines)
                + "\n\n(The server adds its own view of you and its last log lines.)";
        }

        /// <summary>bug_report.gd:198-213 _on_send.</summary>
        public void OnSend()
        {
            if (_sent)
                return;
            bool note = Follow.Count > 0;
            if (_text.value.Trim() == "")
            {
                if (note)
                {
                    Close();
                    return;
                }
                _status.style.color = S.Red;
                _status.text = "Tell us what happened first (a sentence is plenty).";
                return;
            }
            _sent = true;
            _send.SetEnabled(false);
            _status.style.color = S.Muted;
            _status.text = "Sending...";
            SmuckoDome.Game.Audio.AudioSystem.Ui("click", 1.0);
            Send(Category, _text.value, Ctx, GdVar.Int(Follow.Get("n", 0L)));
        }

        /// <summary>bug_report.gd:216-225 _on_result (now: seconds, for the close 1.4 s after a thanks).</summary>
        public void OnResult(bool ok, long n, string msg, double now)
        {
            if (!IsOpen)
                return;
            if (ok)
            {
                _status.style.color = S.Green;
                _status.text = GdFormat.F("Thanks! Report #%d sent.", n);
                _closeAt = now + 1.4;
            }
            else
            {
                _sent = false;
                _send.SetEnabled(true);
                _status.style.color = S.Red;
                _status.text = msg;
            }
        }

        public void Tick(double now)
        {
            if (_closeAt >= 0 && now >= _closeAt)
                Close();
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            _closeAt = -1;
            S.Show(_listCard, false);
            S.Show(Root, false);
            Closed();
        }
    }
}
