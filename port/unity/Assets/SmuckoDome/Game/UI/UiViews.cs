using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// S-UI-01/02 (hud.gd set_hud, _set_corner, _set_bars, announce) in UI Toolkit: the mode's top bar (title, clock,
    /// chips, lines, center, two team bars) and the announcements. Set() rebuilds only what changed; every text sits in a
    /// named Label so a test can read it without a panel.
    /// </summary>
    public sealed class HudScreen
    {
        public readonly VisualElement Root = new VisualElement { name = "hud" };
        readonly Label _title, _clock, _lines, _center;
        /// <summary>hud.gd:103-106 _kick_l: a running vote kick, one red line under the clock.</summary>
        public readonly Label KickLine;
        readonly VisualElement _chips, _bars, _ann;
        readonly List<(Label L, float Until, bool Big)> _said = new List<(Label, float, bool)>();
        string _chipsSig = "-", _barsSig = "-";

        public HudScreen()
        {
            Root.pickingMode = PickingMode.Ignore;
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;
            // hud.gd:74-77 + 813-840: the title (30) at the top, the clock (42) under it at 44, each across the whole
            // width and centred on its own line (absolute, so a long title never runs into the clock); the two team bars
            // beside the clock (centre -330..-70 and +70..+330, 52..84).
            var top = new VisualElement { name = "top" };
            top.pickingMode = PickingMode.Ignore;
            top.style.position = Position.Absolute;
            top.style.left = top.style.right = top.style.top = 0;
            top.style.height = 100;
            Root.Add(top);
            top.Add(_title = TopLine(S.Text("", 30, S.Cream, true, "title"), 8));
            top.Add(_clock = TopLine(S.Text("", 42, S.Cream, true, "clock"), 44));
            Root.Add(KickLine = TopLine(S.Text("", 22, UiStyle.Hex("ff6b6b"), true, "kick"), 96));
            top.Add(_bars = new VisualElement { name = "bars" });
            _bars.pickingMode = PickingMode.Ignore;
            _bars.style.position = Position.Absolute;
            _bars.style.left = _bars.style.right = 0;
            _bars.style.top = 52;
            _bars.style.height = 32;
            _chips = new VisualElement { name = "chips" };
            _chips.style.position = Position.Absolute;
            _chips.style.left = 14;
            _chips.style.top = 12;
            _chips.style.flexDirection = FlexDirection.Row;
            Root.Add(_chips);
            Root.Add(_lines = S.Text("", 18, S.Cream, false, "lines"));
            _lines.style.position = Position.Absolute;
            _lines.style.left = 14;
            _lines.style.top = 12;
            Root.Add(_center = S.Text("", 34, S.Cream, true, "center"));
            _center.style.position = Position.Absolute;
            _center.style.left = _center.style.right = 0;
            _center.style.top = Length.Percent(30);
            _center.style.unityTextAlign = TextAnchor.MiddleCenter;
            Root.Add(_ann = new VisualElement { name = "announce" });
            _ann.style.position = Position.Absolute;
            _ann.style.left = _ann.style.right = 0;
            _ann.style.top = Length.Percent(18);
            _ann.style.alignItems = Align.Center;
        }

        /// <summary>hud.gd _label(size, CENTER, TOP) with offset_top: one centred line across the screen, a dark rim.</summary>
        static Label TopLine(Label l, float y)
        {
            l.pickingMode = PickingMode.Ignore;
            l.style.position = Position.Absolute;
            l.style.left = l.style.right = 0;
            l.style.top = y;
            l.style.unityTextAlign = TextAnchor.UpperCenter;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.textShadow = new TextShadow { offset = new Vector2(0, 2), blurRadius = 3, color = new Color(0, 0, 0, 0.9f) };
            return l;
        }

        /// <summary>hud.gd:762-768.</summary>
        public void Set(ModeHudView.Shown s, bool ownTop)
        {
            _title.text = ownTop ? "" : s.Title;
            _clock.text = ownTop ? "" : s.Clock;
            _lines.text = s.Lines;
            _lines.style.top = s.Chips != "" ? 52 : 12;
            _center.text = s.Center;
            if (s.Chips != _chipsSig)
            {
                _chipsSig = s.Chips;
                _chips.Clear();
                if (s.Chips != "")
                    _chips.Add(S.Chip(s.Chips, new Color(0.08f, 0.06f, 0.14f, 0.72f), S.Cream, 17, "chip"));
            }
            string bs = "";
            foreach (var b in ownTop ? new List<ModeHudView.Bar>() : s.Bars)
                bs += b.Text + b.V.ToString("0.000") + b.C + ";";
            if (bs != _barsSig)
            {
                _barsSig = bs;
                _bars.Clear();
                if (!ownTop)
                    for (int i = 0; i < s.Bars.Count && i < 2; i++)
                    {
                        var b = s.Bars[i];
                        var bg = new VisualElement { name = "bar" + i };
                        bg.style.position = Position.Absolute;
                        bg.style.left = Length.Percent(50);
                        bg.style.marginLeft = i == 0 ? -330 : 70;
                        bg.style.width = 260;
                        bg.style.top = 0;
                        bg.style.height = 32;
                        bg.style.backgroundColor = new Color(0, 0, 0, 0.5f);
                        var fill = new VisualElement { name = "fill" };
                        fill.style.position = Position.Absolute;
                        fill.style.top = fill.style.bottom = 0;
                        fill.style.width = Length.Percent((float)(b.V * 100.0));
                        if (i == 0) fill.style.right = 0; else fill.style.left = 0;   // (bar 0 fills from the right)
                        fill.style.backgroundColor = S.Of(b.C);
                        bg.Add(fill);
                        var l = S.Text(b.Text, 20, Color.white, true, "text");
                        l.style.position = Position.Absolute;
                        l.style.left = l.style.right = l.style.top = l.style.bottom = 0;
                        l.style.unityTextAlign = TextAnchor.MiddleCenter;
                        l.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2, color = new Color(0, 0, 0, 0.9f) };
                        bg.Add(l);
                        _bars.Add(bg);
                    }
            }
        }

        /// <summary>hud.gd:862-868 announce: 2.5 s (3.5 big). One at a time (until 2026-12-23 the last five, one under the other and into the count below): a big one
        /// takes the place of whatever is there; a small one waits for a big one to go, the newest only, and not for long.</summary>
        public void Announce(string text, bool big)
        {
            if (!big && _said.Count > 0 && _said[0].Big)
            {
                if (_said[0].L.text != text)
                    _next = (text, Time.unscaledTime + 4f);
                return;
            }
            if (big)
                _next = null;
            Clear();
            var l = S.Text(text, big ? 52 : 32, S.Cream, true, "said");
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            _ann.Add(l);
            _said.Add((l, Time.unscaledTime + (big ? 3.5f : 2.5f), big));
        }

        (string Text, float Until)? _next;

        void Clear()
        {
            foreach (var s in _said)
                s.L.RemoveFromHierarchy();
            _said.Clear();
        }

        public void Tick()
        {
            for (int i = _said.Count - 1; i >= 0; i--)
                if (_said[i].Until < Time.unscaledTime)
                {
                    _said[i].L.RemoveFromHierarchy();
                    _said.RemoveAt(i);
                }
            if (_said.Count == 0 && _next is { } n)
            {
                _next = null;
                if (Time.unscaledTime < n.Until)
                    Announce(n.Text, false);
            }
        }

        public IEnumerable<string> Said() { foreach (var s in _said) yield return s.L.text; }
    }

    /// <summary>
    /// S-UI-10..15: prematch_hud.gd's screen (title bar, HOW IT PLAYS card, the CONTROLS / SETTINGS / TEAMS tabs, the ready
    /// bar with faces, the practice vote, READY / START / PRACTICE / HOLD, MATCH IN / PRACTICE IN). Clicks go out as the
    /// same ask strings Godot sent (prematch.gd ask): <see cref="Ask"/>.
    /// TODO-L2: the clip / map / records panels, the blurred background (S-UI-12/13/16), pad focus (S-UI pad card).
    /// </summary>
    public sealed class PrematchScreen
    {
        public readonly VisualElement Root;
        public Action<string>? Ask;
        /// <summary>prematch_hud.gd:712-717 _fill (hud._fill: tokens as key names in words) and hud.fill_prompt (tokens as
        /// "[key]" caps: the CONTROLS chips, READY [V]). Unset (tests): the text as it comes.</summary>
        public Func<string, string>? Fill, FillCaps;
        public string Tab = "controls";
        readonly Label _title, _tags, _clock, _acting, _goal, _score, _how, _tip, _count, _soon, _pv, _big, _bigN;
        readonly VisualElement _controls, _mine, _settings, _teams, _faces, _tabs;
        bool? _helpShown;
        readonly Button _ready, _start, _practice, _hold, _pvYes, _pvNo, _take;
        PrematchModel? _m;
        string _ctlSig = "-", _rowSig = "-", _teamSig = "-", _faceSig = "-";

        public PrematchScreen()
        {
            Root = new VisualElement { name = "prematch" };
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;
            // prematch_hud.gd:169-170: an opaque base (the blurred vote picture and the shade go over it in Godot), so no
            // world sign reads through the title bar (section 7 item #18: a kart track's name behind the cup's title)
            Root.style.backgroundColor = new Color(0.1f, 0.08f, 0.18f, 1f);
            S.Pad(Root, 24, 18);
            // title bar
            var bar = new VisualElement { name = "titlebar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.Add(_title = S.Text("", 34, S.Cream, true, "title"));
            bar.Add(_tags = S.Text("", 16, S.Yellow, true, "tags"));
            _tags.style.marginLeft = 16;
            var grow = new VisualElement();
            grow.style.flexGrow = 1;
            bar.Add(grow);
            bar.Add(_acting = S.Text("", 16, S.Orange, true, "acting"));
            bar.Add(_clock = S.Text("", 20, S.Cream, true, "clock"));
            Root.Add(bar);
            // middle: left card, right tabs
            var mid = new VisualElement { name = "mid" };
            mid.style.flexDirection = FlexDirection.Row;
            mid.style.flexGrow = 1;
            mid.style.marginTop = 12;
            // prematch_hud.gd:225-240 / 327-329: left : right = 1.25 : 1 (stretch ratios), 14 px apart, whatever the text (a
            // long HOW IT PLAYS grew the left card's basis and squeezed the right one until its tabs wrapped, #18)
            var left = S.Card(S.Cream, 16, 3, "left");
            left.style.flexGrow = 1.25f;
            left.style.flexBasis = 0;
            left.style.flexShrink = 1;
            left.style.minWidth = 0;
            left.style.marginRight = 14;
            left.Add(S.Text("HOW IT PLAYS", 16, S.Muted));
            left.Add(_goal = S.Text("", 20, S.Ink, true, "goal"));
            left.Add(_score = S.Text("", 18, S.Ink, true, "score"));
            left.Add(_how = S.Text("", 16, S.Ink, false, "how"));
            left.Add(_tip = S.Text("", 16, S.Muted, false, "tip"));
            _how.style.whiteSpace = _goal.style.whiteSpace = _score.style.whiteSpace = _tip.style.whiteSpace = WhiteSpace.Normal;
            mid.Add(left);
            var right = S.Card(S.Cream, 16, 3, "right");
            right.style.flexGrow = 1f;
            right.style.flexBasis = 0;
            right.style.minWidth = 0;
            _tabs = new VisualElement { name = "tabs" };
            _tabs.style.flexDirection = FlexDirection.Row;
            foreach (var t in new[] { "controls", "settings", "teams" })
            {
                string tt = t;
                // prematch_hud.gd:334-343: natural-size buttons (size 14, 6 px apart) that never shrink, so SETTINGS can't
                // wrap to "SETTING / S" (section 7 item #18)
                var tb = S.Btn(t.ToUpperInvariant(), S.Paper, S.Ink, () => SetTab(tt), 14, "tab_" + t);
                tb.style.flexShrink = 0;
                tb.style.whiteSpace = WhiteSpace.NoWrap;
                tb.style.marginRight = 6;
                tb.style.marginLeft = 0;
                S.Pad(tb, 12, 6);
                _tabs.Add(tb);
            }
            right.Add(_tabs);
            right.Add(_controls = new VisualElement { name = "controls" });
            right.Add(_mine = new VisualElement { name = "mine" });   // (what each player sets for themselves)
            _mine.style.marginTop = 14;
            right.Add(_settings = new VisualElement { name = "settings" });
            right.Add(_teams = new VisualElement { name = "teams" });
            mid.Add(right);
            Root.Add(mid);
            // the ready bar
            var rb = S.Card(new Color(0.08f, 0.06f, 0.14f, 0.85f), 12, 3, "readybar");
            rb.style.flexDirection = FlexDirection.Row;
            rb.style.alignItems = Align.Center;
            rb.style.marginTop = 12;
            rb.Add(_faces = new VisualElement { name = "faces" });
            _faces.style.flexDirection = FlexDirection.Row;
            rb.Add(_count = S.Text("", 18, S.Cream, true, "count"));
            _count.style.marginLeft = 12;
            rb.Add(_soon = S.Text("", 18, S.Yellow, true, "soon"));
            _soon.style.marginLeft = 12;
            rb.Add(_pv = S.Text("", 16, S.Blue, true, "pv"));
            rb.Add(_pvYes = S.Btn("YES", S.Green, Color.white, () => Ask?.Invoke("practice_yes"), 15, "pv_yes"));
            rb.Add(_pvNo = S.Btn("NO", S.Red, Color.white, () => Ask?.Invoke("practice_no"), 15, "pv_no"));
            var g2 = new VisualElement();
            g2.style.flexGrow = 1;
            rb.Add(g2);
            rb.Add(_hold = S.Btn("HOLD", S.Orange, Color.white, () => Ask?.Invoke("hold"), 17, "hold"));
            rb.Add(_practice = S.Btn("PRACTICE", S.Blue, Color.white, () => Ask?.Invoke("practice"), 17, "practice"));
            rb.Add(_start = S.Btn("START", S.Orange, Color.white, () => Ask?.Invoke("start"), 17, "start"));
            rb.Add(_ready = S.Btn("READY", S.Green, Color.white, () => Ask?.Invoke("ready"), 19, "ready"));
            Root.Add(rb);
            // the take-over offer
            Root.Add(_take = S.Btn("TAKE OVER THE SETTINGS", S.Yellow, S.Ink, () => Ask?.Invoke("take_over"), 17, "take"));
            // MATCH IN / PRACTICE IN
            var big = new VisualElement { name = "big" };
            big.style.position = Position.Absolute;
            big.style.left = big.style.right = 0;
            big.style.top = Length.Percent(35);
            big.style.alignItems = Align.Center;
            big.pickingMode = PickingMode.Ignore;
            big.Add(_big = S.Text("", 28, S.Cream, true, "big_label"));
            big.Add(_bigN = S.Text("", 96, S.Yellow, true, "big_n"));
            Root.Add(big);
            SetTab("controls");
        }

        /// <summary>prematch_hud.gd:1296-1300 LB / RB: controls, settings (and teams when it shows), wrapping.</summary>
        public void StepTab(int d)
        {
            var order = new List<string> { "controls", "settings" };
            if (S.Shown(_tabs.Q("tab_teams")))
                order.Add("teams");
            int i = Math.Max(0, order.IndexOf(Tab));
            SetTab(order[((i + d) % order.Count + order.Count) % order.Count]);
        }

        public void SetTab(string t)
        {
            Tab = t;
            S.Show(_controls, t == "controls");
            S.Show(_mine, t == "controls" && _helpShown != null);
            S.Show(_settings, t == "settings");
            S.Show(_teams, t == "teams");
        }

        public void Set(PrematchModel m)
        {
            _m = m;
            S.Show(Root, m.Open);
            _title.text = m.Title;
            _tags.text = m.Tags;
            _clock.text = m.Clock;
            _acting.text = m.Acting;
            string F(string t) => Fill != null ? Fill(t) : t;
            _goal.text = F(m.Goal);
            _score.text = F(m.Score);
            _how.text = F(string.Join("\n", m.How));
            _tip.text = m.Tip != "" ? "HIJINKS: " + F(m.Tip) : "";
            string cs = string.Join("|", m.Controls);
            if (cs != _ctlSig)
            {
                _ctlSig = cs;
                _controls.Clear();
                foreach (var (k, t) in m.Controls)
                {
                    var row = new VisualElement { name = "ctl" };
                    row.style.flexDirection = FlexDirection.Row;
                    row.Add(S.Chip(FillCaps != null ? FillCaps(k).Replace("[", "").Replace("]", "") : k, S.Ink, S.Cream, 15, "key"));
                    var act = S.Text(t, 17, S.Ink, true, "action");
                    act.style.marginLeft = 8;
                    row.style.marginTop = 4;
                    row.style.alignItems = Align.Center;
                    row.Add(act);
                    _controls.Add(row);
                }
            }
            bool? help = m.SteerHelp ? UserSettings.SteerHelp : (bool?)null;
            if (help != _helpShown)
            {
                bool drawn = _helpShown != null && help != null && _mine.Q("chk_steer_help") is VisualElement had && had.Q<Button>("toggle").text == (help == true ? "ON" : "OFF");
                _helpShown = help;
                if (!drawn)   // (not under the finger that just pressed it)
                {
                    _mine.Clear();
                    if (help != null)
                        SettingsScreen.SteerHelpRow(_mine);
                }
                S.Show(_mine, Tab == "controls" && help != null);
            }
            string rs = m.Editor.ToString();
            foreach (var r in m.Settings) rs += r.Id + "=" + r.Value + ";";
            if (rs != _rowSig)
            {
                _rowSig = rs;
                _settings.Clear();
                foreach (var r in m.Settings)
                {
                    var rr = r;
                    var row = new VisualElement { name = "row_" + r.Id };
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Center;
                    row.Add(S.Text(r.Label, 16, S.Ink, true, "label"));
                    var gg = new VisualElement();
                    gg.style.flexGrow = 1;
                    row.Add(gg);
                    row.Add(S.Btn("◀", S.Paper, S.Ink, () => Ask?.Invoke(m.StepAsk(rr, -1)), 14, "prev"));
                    row.Add(S.Text(r.Value, 17, S.Ink, true, "value"));
                    row.Add(S.Btn("▶", S.Paper, S.Ink, () => Ask?.Invoke(m.StepAsk(rr, +1)), 14, "next"));
                    row.tooltip = r.Help;
                    _settings.Add(row);
                }
            }
            string ts = string.Join(",", m.Teams[0]) + "|" + string.Join(",", m.Teams[1]);
            if (ts != _teamSig)
            {
                _teamSig = ts;
                _teams.Clear();
                for (int t = 0; t < 2; t++)
                {
                    var col = new VisualElement { name = "team" + t };
                    col.Add(S.Text(t == 0 ? "RED" : "BLUE", 18, t == 0 ? S.Red : S.Blue));
                    foreach (var n in m.Teams[t])
                        col.Add(S.Text(n, 16, S.Ink, false, "member"));
                    _teams.Add(col);
                }
            }
            S.Show(_tabs.Q("tab_teams"), m.HasTeams);
            if (Tab == "teams" && !m.HasTeams)
                SetTab("controls");
            string fs = "";
            foreach (var f in m.Faces) fs += f.Pid + (f.Ready ? "r" : "") + (f.Bot ? "b" : "") + f.Name + ";";
            if (fs != _faceSig)
            {
                _faceSig = fs;
                _faces.Clear();
                foreach (var f in m.Faces)
                {
                    var face = S.Chip(f.Bot ? f.Name + " BOT" : f.Name, f.Ready ? S.Green : S.Muted, Color.white, 14, "face_" + f.Pid);
                    face.style.marginRight = 6;
                    _faces.Add(face);
                }
            }
            _count.text = m.Count;
            _soon.text = m.Soon;
            _pv.text = m.Pv;
            S.Show(_pvYes, m.Pv != "" && m.PvYes);
            S.Show(_pvNo, m.Pv != "" && m.PvNo);
            _ready.text = FillCaps != null ? FillCaps(m.ReadyButton) : m.ReadyButton;
            S.Show(_ready, m.ReadyButton != "");
            S.Show(_start, m.StartButton);
            S.Show(_practice, m.PracticeButton);
            _practice.text = m.PracticeLabel;
            S.Show(_hold, m.HoldButton);
            S.Show(_take, m.TakeOffer);
            _big.text = m.BigLabel;
            _bigN.text = m.BigNumber;
        }
    }

    /// <summary>S-UI-15: prematch_hud.gd:524-554 / 1321-1355 the practice badge row (under the game's clock), its keys, and
    /// BACK TO SETTINGS IN / MATCH IN.</summary>
    public sealed class PracticeBar
    {
        public readonly VisualElement Root = new VisualElement { name = "practice" };
        readonly VisualElement _row, _keys;
        readonly Label _big, _bigN;
        string _sig = "-";

        public PracticeBar()
        {
            Root.pickingMode = PickingMode.Ignore;
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = 0;
            Root.style.top = 70;
            Root.style.alignItems = Align.Center;
            Root.Add(_row = new VisualElement { name = "chips" });
            _row.style.flexDirection = FlexDirection.Row;
            Root.Add(_keys = new VisualElement { name = "keys" });
            _keys.style.flexDirection = FlexDirection.Row;
            Root.Add(_big = S.Text("", 28, S.Cream, true, "big_label"));
            Root.Add(_bigN = S.Text("", 96, S.Yellow, true, "big_n"));
        }

        public void Set(PracticeModel m)
        {
            S.Show(Root, m.Shown);
            string sig = string.Join("|", m.Chips) + "#" + string.Join("|", m.Keys);
            if (sig != _sig)
            {
                _sig = sig;
                _row.Clear();
                foreach (var (t, c) in m.Chips)
                    _row.Add(S.Chip(t, S.Named(c), c == "yellow" ? S.Ink : Color.white, 20, "chip"));
                _keys.Clear();
                foreach (var k in m.Keys)
                    _keys.Add(S.Chip(k, new Color(0.08f, 0.06f, 0.14f, 0.72f), S.Cream, 17, "key"));
            }
            _big.text = m.BigLabel;
            _bigN.text = m.BigNumber;
        }
    }

    /// <summary>S-UI-03, the UI half (hud.gd:212-276 set_prompt / fill_chips / _key_cap): the bottom prompt as chips: key
    /// caps "[E]" and the short words after them; above it, a world button's name while one is under the crosshair.</summary>
    public sealed class PromptBar
    {
        public readonly VisualElement Root = new VisualElement { name = "promptbar" };
        readonly Label _name;
        readonly VisualElement _row;
        string _sig = "-";
        public string Text { get; private set; } = "";

        public PromptBar()
        {
            Root.pickingMode = PickingMode.Ignore;
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = 0;
            Root.style.bottom = 12;
            Root.style.alignItems = Align.Center;
            Root.Add(_name = S.Text("", 22, S.Yellow, true, "name"));
            Root.Add(_row = new VisualElement { name = "chips" });
            _row.style.flexDirection = FlexDirection.Row;
        }

        /// <summary>text: already filled (PromptText.FillPrompt); name: the hovered button's ("" = none).</summary>
        public void Set(string text, string name = "")
        {
            _name.text = name;
            Text = text;
            if (text + "|" + name == _sig)
                return;
            _sig = text + "|" + name;
            _row.Clear();
            foreach (var chip in PromptText.Chips(text))
            {
                var c = S.Pad(S.Box(new VisualElement { name = "chip" }, new Color(0.08f, 0.06f, 0.14f, 0.72f), 12, 0, 0), 12, 5);
                c.style.flexDirection = FlexDirection.Row;
                c.style.marginLeft = c.style.marginRight = 9;
                foreach (var (cap, t) in chip)
                {
                    if (cap)
                    {
                        var k = S.Pad(S.Box(new VisualElement { name = "cap" }, S.Cream, 6, 2, 3), 7, 1);
                        k.Add(S.Text(t, 15, S.Ink, true, "key"));
                        c.Add(k);
                    }
                    else
                        c.Add(S.Text(t, 18, new Color(1f, 0.95f, 0.7f), true, "words"));
                }
                _row.Add(c);
            }
        }
    }
}
