using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using S = SmuckoDome.Game.UI.UiStyle;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// P4-YARD-17, the mirror's shop panel drawn (scripts/ui/shop.gd _ready:29-104, _fill:168-210, _button:213-219,
    /// _update_buy:244-259) over <see cref="ShopModel"/>: a cream panel on the right of the screen (so your character
    /// stands clear of it on the left): THE MIRROR and your coins, the Body / Hats / Face / Back tabs, the message line,
    /// a 3-column grid of items, the Buy line, the earn hint and Done.
    /// </summary>
    public sealed class ShopPanel
    {
        public readonly VisualElement Root;
        public readonly ShopModel M = new ShopModel();
        /// <summary>What the panel asks for (the client sends it on; ClientUi).</summary>
        public Action<ShopModel.Ask>? Asked;
        public Action? Done;
        public bool IsOpen => S.Shown(Root);

        readonly Label _coins, _msg;
        readonly VisualElement _grid;
        readonly Button _buy;
        readonly Dictionary<string, Button> _tabs = new Dictionary<string, Button>();

        public ShopPanel()
        {
            Root = new VisualElement { name = "mirror" };
            Root.style.position = Position.Absolute;
            Root.style.left = 0; Root.style.right = 0; Root.style.top = 0; Root.style.bottom = 0;
            Root.pickingMode = PickingMode.Ignore;
            S.Show(Root, false);
            var panel = S.Card(S.Cream, 16, 4, "shop");
            panel.style.position = Position.Absolute;
            panel.style.right = 24; panel.style.top = 24; panel.style.bottom = 24;
            panel.style.width = 536;
            Root.Add(panel);

            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            var t = S.Text("THE MIRROR", 30, S.Ink);
            t.style.flexGrow = 1;
            head.Add(t);
            head.Add(_coins = S.Text("", 26, S.Green * 0.75f + new Color(0, 0, 0, 0.25f), true, "coins"));
            panel.Add(head);

            var tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.marginTop = 10;
            foreach (var tb in ShopModel.Tabs)
            {
                string id = tb[0];
                var b = S.Btn(tb[1], S.Paper, S.Ink, () => Do(M.SetTab(id)), 17, "tab_" + id);
                b.style.flexGrow = 1;
                tabs.Add(b);
                b.focusable = false;   // (shop.gd:66 FOCUS_NONE: LB / RB switch the tabs; the focus stays in the grid)
                _tabs[id] = b;
            }
            panel.Add(tabs);
            panel.Add(_msg = S.Text("", 15, S.Muted, false, "msg"));
            _msg.style.whiteSpace = WhiteSpace.Normal;
            _msg.style.marginTop = 10;

            var sc = new ScrollView(ScrollViewMode.Vertical) { name = "grid_scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            sc.style.flexGrow = 1;
            sc.style.marginTop = 10;
            panel.Add(sc);
            _grid = new VisualElement { name = "grid" };
            _grid.style.flexDirection = FlexDirection.Row;
            _grid.style.flexWrap = Wrap.Wrap;
            sc.Add(_grid);

            panel.Add(_buy = S.Btn("", S.Green, S.Cream, () => Do(M.Buy()), 18, "buy"));
            _buy.style.height = 52;
            var foot = new VisualElement();
            foot.style.flexDirection = FlexDirection.Row;
            foot.style.marginTop = 10;
            var hint = S.Text(ShopModel.EarnHint, 12, S.Muted, false, "earn_hint");
            hint.style.flexGrow = 1;
            hint.style.whiteSpace = WhiteSpace.Normal;
            foot.Add(hint);
            foot.Add(S.Btn("Done", S.Ink, S.Cream, () => Done?.Invoke(), 18, "done"));
            panel.Add(foot);
        }

        void Do(ShopModel.Ask? a)
        {
            if (a != null) Asked?.Invoke(a);
            Paint();
        }

        void Do(List<ShopModel.Ask> asks)
        {
            foreach (var a in asks) Asked?.Invoke(a);
            Paint();
        }

        /// <summary>LB / RB (hud.gd:1011-1012 tab_step).</summary>
        public void StepTab(int d) => Do(M.TabStep(d));

        /// <summary>shop.gd:203-217 the controller's start: the item worn or tried on, else "Nothing", else the first.</summary>
        public VisualElement? StartFocus()
        {
            Button? none = null, lit = null, first = null;
            int i = 0;
            var es = new List<ShopModel.Entry>(M.Entries());
            foreach (var e in _grid.Children())
            {
                if (e is not Button b)
                    continue;
                first ??= b;
                if (i < es.Count)
                {
                    if (es[i].Look < 0 && es[i].Id == "") none = b;
                    if (es[i].Bg == "yellow" || es[i].Bg == "orange_light") lit = b;
                }
                i++;
            }
            return lit ?? none ?? first;
        }

        public void Open()
        {
            M.Open();
            S.Show(Root, true);
            Paint();
        }

        public void Close()
        {
            Do(M.Closed());
            S.Show(Root, false);
        }

        static Color Bg(string k) => k switch
        {
            "yellow" => S.Yellow,
            "orange_light" => Color.Lerp(S.Orange, Color.white, 0.4f),
            "green_light" => Color.Lerp(S.Green, Color.white, 0.55f),
            _ => S.Paper,
        };

        public void Paint()
        {
            _coins.text = M.CoinsText;
            _msg.text = M.Msg;
            foreach (var kv in _tabs)
                kv.Value.style.backgroundColor = kv.Key == M.Tab ? S.Yellow : S.Paper;
            _grid.Clear();
            foreach (var e in M.Entries())
            {
                var ee = e;
                var b = S.Btn(e.Title + "\n" + e.Sub, Bg(e.Bg), S.Ink, () =>
                {
                    if (ee.Look >= 0) Do(M.PickLook(ee.Look));
                    else if (ee.Id == "") Do(M.PickNothing());
                    else Do(M.PickItem(ee.Id));
                }, 15, "item_" + (e.Look >= 0 ? "look" + e.Look : e.Id == "" ? "none" : e.Id));
                b.style.width = 160;
                b.style.minHeight = 64;
                b.style.marginRight = 8;
                b.style.marginBottom = 8;
                b.style.whiteSpace = WhiteSpace.Normal;
                if (e.Dim) b.style.opacity = 0.7f;
                _grid.Add(b);
            }
            var (shown, text, enabled, green) = M.BuyLine();
            S.Show(_buy, shown);
            _buy.text = text;
            _buy.SetEnabled(enabled);
            _buy.style.backgroundColor = green ? S.Green : S.Paper;
            _buy.style.color = green ? S.Cream : S.Muted;
        }

        /// <summary>The server's wallet arrived (net.gd wallet_changed). Returns true when Buy succeeded (a jingle).</summary>
        public bool OnWallet(ClientWallet w, string msg)
        {
            bool bought = M.OnWallet(w, msg);
            if (IsOpen) Paint();
            return bought;
        }

        /// <summary>Tests: the grid's button texts in order.</summary>
        public List<string> Items()
        {
            var o = new List<string>();
            foreach (var e in _grid.Children())
                if (e is Button b) o.Add(b.text);
            return o;
        }
    }
}
