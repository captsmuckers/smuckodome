using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// P4-YARD-07, the vote menu drawn (scripts/ui/vote_menu.gd _ready:64-186, _tile:208-265, _details:293-383,
    /// _paint:840-879) over <see cref="VoteMenuModel"/>. Full screen over a dark dim:
    /// - the head: WHAT ARE WE PLAYING?, the status line (countdown), the host's Start now, Back to the yard;
    /// - the filter chips, the search box and the Random button;
    /// - the tally line;
    /// - the VOTED row (most votes first) and the ALL GAMES grid of tiles (picture, count badge, name, tag, YOUR VOTE,
    ///   voter chips), beside the details panel (name, tag, TOWER WARS type pick, goal, how to play, who voted, VOTE).
    /// Tiles are greyed outside their player range; your vote is yellow; the shown card has a thick outline.
    /// Pictures: Resources/UI/Games/&lt;game id&gt;.jpg, cut from real screenshots (tools/vote_pictures); a game without one shows Godot's own
    /// fallback, a blue block (yellow for Random).
    /// </summary>
    public sealed class VoteMenu
    {
        public readonly VisualElement Root;
        public VoteMenuModel? M;
        /// <summary>Send a vote (the id to cast), start now (the pick), or close the menu.</summary>
        public Action<string>? Cast, StartNow;
        public Action? Close;
        /// <summary>The colour of a voter's chip, by name.</summary>
        public Func<string, Color>? ColorOf;
        public Func<string, string>? Fill;
        public bool IsOpen => S.Shown(Root);

        readonly Label _status, _tally, _allHead, _dName, _dTag, _dGoal, _dHow, _dVotes;
        readonly Button _start, _random, _dVote;
        readonly VisualElement _chips, _votedBox, _votedGrid, _grid, _dTypes;
        readonly TextField _search;
        readonly Dictionary<string, Tile> _tiles = new Dictionary<string, Tile>();
        readonly Dictionary<string, Button> _chipBtns = new Dictionary<string, Button>();
        string _gridSig = "-";

        sealed class Tile
        {
            public Button B = null!;
            public Label Count = null!, Tag = null!, Mine = null!;
            public VisualElement Voters = null!, Pic = null!;
            public string Sig = "-";
        }

        public VoteMenu()
        {
            Root = new VisualElement { name = "vote_menu" };
            Root.style.position = Position.Absolute;
            Root.style.left = 0; Root.style.right = 0; Root.style.top = 0; Root.style.bottom = 0;
            Root.style.backgroundColor = new Color(S.Ink.r, S.Ink.g, S.Ink.b, 0.72f);
            Root.style.paddingLeft = 32; Root.style.paddingRight = 32; Root.style.paddingTop = 22; Root.style.paddingBottom = 22;
            S.Show(Root, false);

            var head = Row(14);
            Root.Add(head);
            head.Add(S.Text("WHAT ARE WE PLAYING?", 32, S.Yellow));
            _status = S.Text("", 18, S.Cream, true, "status");
            _status.style.flexGrow = 1;
            _status.style.unityTextAlign = TextAnchor.MiddleRight;
            head.Add(_status);
            head.Add(_start = S.Btn("Start now", S.Green, S.Cream, () =>
            {
                if (M == null) return;
                StartNow?.Invoke(M.StartNowPick());
                Paint();
            }, 16, "start_now"));
            head.Add(S.Btn("Back to the yard", S.Paper, S.Ink, () => Close?.Invoke(), 16, "close"));

            var bar = Row(8);
            bar.style.marginTop = 10;
            Root.Add(bar);
            bar.Add(_chips = Row(8));
            _search = new TextField { name = "search" };
            _search.style.flexGrow = 1;
            _search.style.minWidth = 170;
            _search.RegisterValueChangedCallback(e => { if (M != null) { M.SetSearch(e.newValue ?? ""); Paint(); } });
            bar.Add(_search);
            bar.Add(_random = S.Btn("?  Random", S.Orange, S.Ink, () => Press("random", false), 17, "random"));
            _random.style.minWidth = 220;

            _tally = S.Text("", 15, S.Cream, true, "tally");
            _tally.style.marginTop = 10;
            Root.Add(_tally);

            var body = Row(16);
            body.style.flexGrow = 1;
            body.style.marginTop = 10;
            body.style.alignItems = Align.Stretch;
            Root.Add(body);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "grid_scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1;
            _scroll = scroll;
            scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => FitTiles());
            body.Add(scroll);
            _votedBox = new VisualElement { name = "voted_box" };
            _votedBox.Add(S.Text("VOTED  ·  most votes first", 16, S.Yellow));
            _votedBox.Add(_votedGrid = Flow("voted_grid"));
            scroll.Add(_votedBox);
            scroll.Add(_allHead = S.Text("ALL GAMES", 16, S.Cream, true, "all_head"));
            _allHead.style.height = HeadH;
            _allHead.style.flexShrink = 0;
            scroll.Add(_grid = Flow("grid"));

            var det = S.Card(S.Cream, 14, 4, "details");
            det.style.width = 356;
            det.style.flexShrink = 0;   // (the cards share what is left)
            body.Add(det);
            var dpic = new VisualElement();
            dpic.style.height = 150;
            _dPic = dpic;
            Show(dpic, "");
            det.Add(dpic);
            det.Add(_dName = S.Text("", 26, S.Ink, true, "d_name"));
            det.Add(_dTag = S.Text("", 13, S.Blue, true, "d_tag"));
            det.Add(_dTypes = Row(8));
            foreach (var t in SmuckoDome.Core.Yard.YardVote.TowerTypes)
            {
                string tid = t[0];
                var tb = S.Btn(t[2], S.Paper, S.Ink, () => { if (M != null) { var c = M.PickTower(tid); if (c != null) Cast?.Invoke(c); Paint(); } }, 15, "type_" + t[1]);
                tb.style.flexGrow = 1;
                _dTypes.Add(tb);
            }
            det.Add(_dGoal = S.Text("", 16, S.Ink, true, "d_goal"));
            // (in a short, wide window the how-to is longer than its place: it scrolls)
            var how = new ScrollView(ScrollViewMode.Vertical) { name = "how_scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            how.Add(_dHow = S.Text("", 13, S.Muted, false, "d_how"));
            det.Add(how);
            det.Add(_dVotes = S.Text("", 14, S.Green, true, "d_votes"));
            foreach (var l in new[] { _dName, _dGoal, _dHow, _dVotes })
                l.style.whiteSpace = WhiteSpace.Normal;
            _dName.style.marginTop = 10;
            _dTag.style.marginTop = 2;
            _dGoal.style.marginTop = 8;
            _dHow.style.marginTop = 6;
            _dVotes.style.marginBottom = 6;
            det.Add(_dVote = S.Btn("VOTE", S.Green, S.Cream, () =>
            {
                if (M == null || M.Shown == "") return;
                var c = M.Vote(M.Shown == "random" ? M.RandomId() : M.Shown);
                if (c != null) Cast?.Invoke(c);
                Paint();
            }, 20, "d_vote"));
            _dVote.style.height = 46;
            var hint = S.Text("Click a game to look, VOTE (or double-click) to vote. Change your mind any time.", 12, S.Muted, false, "vote_hint");
            hint.style.whiteSpace = WhiteSpace.Normal;
            det.Add(hint);
            // what doesn't fit comes off the picture, then the how-to's end: never a name over the text under it
            foreach (var e in det.Children())
                e.style.flexShrink = 0;
            dpic.style.flexShrink = 100;
            dpic.style.minHeight = 72;
            how.style.flexShrink = 1;
        }

        static VisualElement Row(float gap)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                foreach (var c in r.Children())   // (no flex gap here: a right margin on each child but the last)
                    c.style.marginRight = c == r[r.childCount - 1] ? 0 : gap;
            });
            return r;
        }

        static VisualElement Flow(string name)
        {
            var g = new VisualElement { name = name };
            g.style.flexDirection = FlexDirection.Row;
            g.style.flexWrap = Wrap.Wrap;
            return g;
        }

        VisualElement _dPic = null!;
        ScrollView _scroll = null!;
        const float HeadH = 26f, Gap = 10f, TileW = 186f, TileH = 172f, TextH = 88f;
        float _tileW = TileW, _tileH = TileH;

        /// <summary>The tiles share the room there is: as many columns and whole rows as fit at about their usual size, stretched to fill it,
        /// so no row is cut off at the bottom whatever the window's shape.</summary>
        void FitTiles()
        {
            var v = _scroll.contentViewport.layout;
            if (!(v.width > 50f && v.height > 50f))
                return;
            int cols = Mathf.Max(1, Mathf.FloorToInt(v.width / (TileW + Gap))), rows = Mathf.Max(1, Mathf.RoundToInt((v.height - HeadH) / (TileH + Gap)));
            _tileW = Mathf.Floor(v.width / cols) - Gap;
            _tileH = Mathf.Clamp(Mathf.Floor((v.height - HeadH) / rows) - Gap, 150f, 260f);
            foreach (var t in _tiles.Values)
                Size(t);
        }

        void Size(Tile t)
        {
            t.B.style.width = _tileW;
            t.B.style.height = _tileH;
        }

        /// <summary>The game's picture in this frame, filling it (the sides or the top and bottom fall away).</summary>
        static void Show(VisualElement e, string id)
        {
            e.style.backgroundColor = Pic(id);
            var tex = Picture(id);
            e.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            e.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            e.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            e.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        }

        /// <summary>The picture for a game, or null.</summary>
        public static Texture2D? Picture(string id) => id == "" ? null : Resources.Load<Texture2D>("UI/Games/" + id);

        static Color Pic(string id) => id.StartsWith("random", StringComparison.Ordinal) ? S.Yellow : S.Blue * 0.7f + new Color(0, 0, 0, 0.3f);

        /// <summary>A model to show (built from the yard's YardVote when the menu first opens).</summary>
        public void Bind(VoteMenuModel m)
        {
            M = m;
            _chips.Clear();
            _chipBtns.Clear();
            foreach (var (f, text) in m.Chips())
            {
                string ff = f;
                var c = S.Btn(text, S.Paper, S.Ink, () => { M!.SetFilter(ff); Paint(); }, 15, "chip_" + f);
                c.style.whiteSpace = WhiteSpace.NoWrap;
                c.focusable = false;   // (vote_menu.gd:126 FOCUS_NONE: LB / RB switch filters, the focus stays in the grid)
                _chips.Add(c);
                _chipBtns[f] = c;
            }
            _tiles.Clear();
            _gridSig = "-";
            m.SetFilter(m.Filter);
            Paint();
        }

        public void Open()
        {
            S.Show(Root, true);
            Paint();
        }

        public void Hide() => S.Show(Root, false);

        /// <summary>vote_menu.gd:536-544 LB / RB: the next / previous filter chip (wrapping).</summary>
        public void StepFilter(int d)
        {
            if (M == null)
                return;
            var keys = new List<string>();
            foreach (var (f, _) in M.Chips())
                keys.Add(f);
            if (keys.Count == 0)
                return;
            int i = Math.Max(0, keys.IndexOf(M.Filter));
            M.SetFilter(keys[((i + d) % keys.Count + keys.Count) % keys.Count]);
            Paint();
        }

        /// <summary>vote_menu.gd:586-589 / 548-555: the controller starts on my vote's tile, else the first tile showing
        /// (the voted row first).</summary>
        public VisualElement? StartFocus()
        {
            if (M != null && M.MyVote != "" && _tiles.TryGetValue(M.MyVote, out var t) && PadNav.Shows(t.B, Root))
                return t.B;
            foreach (var g in new[] { _votedGrid, _grid })
                foreach (var e in g.Children())
                    if (e is Button b && PadNav.Shows(b, Root))
                        return b;
            return null;
        }

        /// <summary>A press on a tile: select it (a second press on the shown card votes; :413-419).</summary>
        public void Press(string id, bool mouse)
        {
            if (M == null) return;
            var c = M.Select(id, mouse);
            if (c != null) Cast?.Invoke(c);
            Paint();
        }

        Tile MakeTile(VoteMenuModel.Card card)
        {
            var t = new Tile();
            string id = card.Id;
            t.B = new Button { name = "tile_" + id };
            S.Box(t.B, S.Cream, 14, 3, 4);
            Size(t);
            t.B.style.overflow = Overflow.Hidden;   // (the picture keeps to the card's round corners)
            t.B.style.marginRight = 10;
            t.B.style.marginBottom = 10;
            t.B.style.flexDirection = FlexDirection.Column;
            t.B.style.alignItems = Align.Stretch;
            t.B.RegisterCallback<ClickEvent>(e =>
            {
                if (M == null) return;
                if (e.clickCount == 2)
                {
                    var c = M.DoubleClick(id);
                    if (c != null) Cast?.Invoke(c);
                    Paint();
                }
                else
                    Press(id, true);
            });
            t.Pic = new VisualElement();
            t.Pic.style.flexGrow = 1;   // (what the text leaves)
            Show(t.Pic, id);
            t.Pic.pickingMode = PickingMode.Ignore;
            t.B.Add(t.Pic);
            t.Count = S.Text("", 18, Color.white, true, "count");
            S.Box(t.Count, S.Green, 7, 2, 0);
            t.Count.style.position = Position.Absolute;
            t.Count.style.left = 4; t.Count.style.top = 4;
            t.Pic.Add(t.Count);
            var text = new VisualElement();
            text.style.height = TextH;
            text.style.flexShrink = 0;
            S.Pad(text, 9, 6);
            t.B.Add(text);
            var n = S.Text(card.Title, 14, S.Ink, true, "title");
            n.style.overflow = Overflow.Hidden;
            n.style.whiteSpace = WhiteSpace.Normal;
            n.style.flexShrink = 0;
            text.Add(n);
            var row = Row(4);
            row.style.marginTop = 2;
            row.style.marginBottom = 4;
            text.Add(row);
            t.Tag = S.Text("", 11, S.Blue, true, "tag");
            t.Tag.style.flexGrow = 1;
            t.Tag.style.overflow = Overflow.Hidden;
            t.Tag.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(t.Tag);
            t.Mine = S.Text("YOUR VOTE", 10, S.Cream, true, "mine");
            S.Box(t.Mine, S.Ink, 7, 2, 0);
            row.Add(t.Mine);
            t.Voters = Row(3);
            t.Voters.style.flexWrap = Wrap.Wrap;
            t.Voters.style.minHeight = 18;
            text.Add(t.Voters);
            foreach (var e in new VisualElement[] { text, n, row, t.Tag, t.Mine, t.Voters, t.Count })
                e.pickingMode = PickingMode.Ignore;
            return t;
        }

        /// <summary>Repaint from the model (only while open, like vote_menu.gd's _paint).</summary>
        public void Paint()
        {
            if (M == null)
                return;
            var m = M;
            // tiles: every card, in the VOTED row or the grid (home order)
            string sig = string.Join(",", m.VotedIds) + "|";
            foreach (var c in m.Cards) sig += c.Id + ";";
            if (sig != _gridSig)
            {
                _gridSig = sig;
                _votedGrid.Clear();
                _grid.Clear();
                foreach (var c in m.Cards)
                    if (!_tiles.ContainsKey(c.Id))
                        _tiles[c.Id] = MakeTile(c);
                foreach (var c in m.Voted())
                    _votedGrid.Add(_tiles[c.Id].B);
                foreach (var c in m.Grid())
                    _grid.Add(_tiles[c.Id].B);
            }
            S.Show(_votedBox, m.VotedIds.Count > 0);
            foreach (var c in m.Cards)
            {
                var t = _tiles[c.Id];
                S.Show(t.B, m.Visible(c));
                t.Count.text = c.Count.ToString();
                S.Show(t.Count, c.Count > 0);
                t.Tag.text = m.TagText(c.Id, c.Kind);
                t.Tag.style.color = c.Kind == "Teams" ? S.Red : c.Id.StartsWith("random", StringComparison.Ordinal) ? S.Orange : S.Blue;
                bool mine = c.Id == m.MyVote;
                S.Show(t.Mine, mine);
                t.B.style.opacity = m.Out(c.Id) ? 0.45f : 1f;
                t.B.style.backgroundColor = mine ? S.Yellow : m.VotedIds.Contains(c.Id) ? S.Paper : S.Cream;
                Border(t.B, c.Id == m.Shown, mine);
                string vs = string.Join(",", c.Voters);
                if (vs != t.Sig)
                {
                    t.Sig = vs;
                    t.Voters.Clear();
                    var (names, more) = VoteMenuModel.ChipNames(c.Voters);
                    foreach (var nm in names)
                    {
                        var col = ColorOf != null ? ColorOf(nm) : S.Blue;
                        float lum = 0.299f * col.r + 0.587f * col.g + 0.114f * col.b;
                        t.Voters.Add(S.Chip(nm, col, lum < 0.6f ? Color.white : S.Ink, 11, "voter"));
                    }
                    if (more != "")
                        t.Voters.Add(S.Text(more, 11, S.Ink, true, "more"));
                }
            }
            foreach (var kv in _chipBtns)
                kv.Value.style.backgroundColor = kv.Key == m.Filter ? S.Yellow : S.Paper;
            _random.text = m.RandomButton;
            bool rmine = m.MyVote.StartsWith("random", StringComparison.Ordinal);
            _random.style.backgroundColor = rmine ? S.Yellow : S.Orange;
            Border(_random, m.Shown.StartsWith("random", StringComparison.Ordinal), rmine);
            _allHead.text = m.AllHead();
            _tally.text = m.Tally;
            _status.text = m.Status;
            S.Show(_start, m.Host);
            _start.SetEnabled(!m.StartDisabled);
            var d = m.Detail(Fill);
            Show(_dPic, m.Shown);
            _dName.text = d.Name;
            _dTag.text = d.Tag;
            _dTag.style.color = d.RandomCard ? S.Orange : d.Teams ? S.Red : S.Blue;
            _dGoal.text = d.Goal;
            _dHow.text = d.How;
            _dVotes.text = d.Votes;
            S.Show(_dTypes, d.TowerTypes);
            foreach (var b in _dTypes.Children())
                b.style.backgroundColor = "type_" + d.TowerOn.Replace("towers:", "") == b.name ? S.Yellow : S.Paper;
            _dVote.text = d.VoteButton;
            _dVote.style.backgroundColor = d.VoteButton == "YOUR VOTE" ? S.Yellow : S.Green;
            _dVote.style.color = d.VoteButton == "YOUR VOTE" ? S.Ink : S.Cream;
            _dVote.SetEnabled(!d.VoteBlocked);
        }

        /// <summary>:898-916 the outline: the shown card thick (orange on your own yellow card), else plain ink.</summary>
        static void Border(VisualElement b, bool selected, bool mine)
        {
            var col = selected ? (mine ? S.Orange : S.Yellow) : S.Ink;
            float w = selected ? 6 : 3;
            b.style.borderLeftColor = col; b.style.borderRightColor = col; b.style.borderTopColor = col; b.style.borderBottomColor = col;
            b.style.borderLeftWidth = w; b.style.borderRightWidth = w; b.style.borderTopWidth = w; b.style.borderBottomWidth = w;
        }

        /// <summary>Tests: the ids in the VOTED row / the grid, in order, and the visible grid ids.</summary>
        public List<string> Ids(bool voted, bool visibleOnly = false)
        {
            var o = new List<string>();
            foreach (var e in (voted ? _votedGrid : _grid).Children())
                if (!visibleOnly || S.Shown(e))
                    o.Add(e.name.Substring(5));
            return o;
        }

        public List<string> VoterChips(string id)
        {
            var o = new List<string>();
            if (_tiles.TryGetValue(id, out var t))
                foreach (var e in t.Voters.Children())
                    if (e is Label l) o.Add(l.text);
                    else if (e.Q<Label>() is Label ll) o.Add(ll.text);
            return o;
        }

        public string CountText(string id) => _tiles.TryGetValue(id, out var t) ? t.Count.text : "";
        public bool MineShown(string id) => _tiles.TryGetValue(id, out var t) && S.Shown(t.Mine);
        public bool VotedRowShown => S.Shown(_votedBox);
    }
}
