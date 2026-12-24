using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>
    /// P4-LW-34..37, scripts/modes/lunch_ui.gd 1-841 / 842-1177 / 1575-2111: the Lunch Wars HUD on the mode panel API
    /// (ModeBase.HudPanels; UiRoot mounts them). A League / Dota layout in SmuckoDome's cards: the bottom group (portrait,
    /// abilities, HP / energy, items, wallet), teammates on the left, towers / KOs / the wave line on top, the kill feed
    /// top right, the minimap bottom right, the nap card, the channel bar, the pick countdown and hero card, the SNACK
    /// SHACK, the Tab scoreboard. The model (LunchHudModel) is rebuilt 10 times a second (lunch_ui.gd _ui_t), the panels
    /// redraw when it changes. The raw keys (lunch_ui.gd _unhandled_input): F (hold to aim, release casts; Ctrl+F learns),
    /// 1-6 items, B recall / wake up, G or middle click ping, P the shop (Esc closes it), Alt frees the mouse.
    /// Diegetic first: the chest / locker / shack LEDs carry their own numbers; no instruction lines (the shop's key line,
    /// the hero card's and tooltips' body text are cut: owner rule).
    /// </summary>
    public sealed class LunchHud : MonoBehaviour
    {
        public LunchWarsMode M = null!;
        /// <summary>The model this frame (null until the client state arrives).</summary>
        public LunchHudModel? Model;
        /// <summary>(labs / shots) the Tab board without Tab (lunch_ui.gd --lunch-board).</summary>
        public bool ForceBoard = Array.IndexOf(Environment.GetCommandLineArgs(), "--lunch-board") >= 0;
        /// <summary>(shots) the SNACK SHACK open from the start (--lunch-shop).</summary>
        static readonly bool ShotShop = Array.IndexOf(Environment.GetCommandLineArgs(), "--lunch-shop") >= 0;
        public int Version;
        double _t;
        bool _fHeld, _alt;
        /// <summary>(labs) what the keys asked (kind, arg).</summary>
        public readonly List<(int Kind, int Arg)> Asked = new List<(int, int)>();

        static readonly Color PANEL_BG = new Color(0.1f, 0.08f, 0.16f, 0.88f);
        static Color C(Rgba c) => new Color(c.R, c.G, c.B, c.A);
        static Color C(Rgba c, float a) => new Color(c.R, c.G, c.B, a);
        static readonly Color Gold = C(LunchHudModel.GOLD), MoneyGreen = C(LunchHudModel.MONEY_GREEN), EnergyC = C(LunchHudModel.ENERGY_C);

        public static LunchHud Attach(LunchWarsMode m)
        {
            var h = m.gameObject.AddComponent<LunchHud>();
            h.M = m;
            return h;
        }

        // ------------------------------------------------------------------ the model

        /// <summary>What this window sees (bodies, toys, pings) for the model.</summary>
        public LunchHudModel.World See()
        {
            var w = new LunchHudModel.World();
            foreach (var kv in M.Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null || !p.Valid)
                    continue;
                var at = p is SmuckoDome.Game.Entities.EntityBase eb ? eb.DrawnPosition : p.Position;
                bool vis = !(p is Component pc) || pc.gameObject.activeInHierarchy;
                w.Kids.Add((kv.Key, at, p.Team, p.PName, vis));
            }
            foreach (int eid in M.ToyIds())
                if (M.Game.Entities.TryGetValue(eid, out var e) && e != null && e.Valid && e is SmuckoDome.Game.Entities.PropBody pb)
                    w.Toys.Add((pb.DrawnPosition, pb.PName, eid, M.ToyHpPct(eid)));
            if (M.WorldFx != null)
                foreach (var pg in M.WorldFx.PingList())
                    w.Pings.Add(pg);
            return w;
        }

        public LunchHudModel Rebuild()
        {
            string hover = M.Btns is SmuckoDome.Game.WorldButtons.WorldButtonsNode wb ? wb.LocalHover : "";
            var w = See();
            // the Tab board's names: the body's name first (a client has no bot slots, so PnameOf says "a bot" for a slot bot)
            string NameOf(int pid)
            {
                foreach (var k in w.Kids)
                    if (k.Pid == pid && k.Name != "")
                        return k.Name;
                return M.R != null ? M.R.PnameOf(pid) : "";
            }
            Model = LunchHudModel.Build(M.R?.Cs, M.Game.Net.MyId, w, SmuckoDome.Game.Input.InputDevices.UsingPad, hover,
                PadSlot, false, NameOf);
            if (M.Shop.Open && M.R?.Cs != null)
                M.Shop.Refresh(M.R.Cs, M.Game.Net.MyId, SmuckoDome.Game.Input.InputDevices.UsingPad);
            Version++;
            return Model;
        }

        bool Playing => Model != null && Model.Playing;

        void Update()
        {
            Tip = TipNow(M.CursorMode);   // (lunch_ui.gd _tip_tick: m.cursor_mode = the shop open or Alt)
            _t -= Time.unscaledDeltaTime;
            if (_t <= 0.0)
            {
                _t = 0.1;
                Rebuild();
            }
            Keys();
            if (ShotShop && Playing && !M.Shop.Open && M.R?.Cs != null && !M.R.Cs.Pick)
                M.Shop.Open = true;
            M.CursorMode = Playing && (M.Shop.Open || _alt);
            Looks ??= new LunchLooks(M);
            if (_t >= 0.099)
                Looks.LooksTick();   // (lunch_ui.gd _looks_tick, with the model: 10 a second)
            Looks.IndicatorTick(_fHeld, Playing);
        }

        /// <summary>The aim indicators and hero looks (LunchLooks.cs, lunch_ui.gd 1197-1390).</summary>
        public LunchLooks? Looks;

        // ------------------------------------------------------------------ keys (lunch_ui.gd 979-1030)

        void Act(int kind, int arg = 0)
        {
            Asked.Add((kind, arg));
            M.RequestAct(kind, arg);
        }

        void Keys()
        {
            var kb = Keyboard.current;
            if (kb == null || !Playing || !Application.isFocused)
            {
                _alt = false;
                return;
            }
            _alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
            if (kb.fKey.wasReleasedThisFrame && _fHeld)
            {
                _fHeld = false;   // (hold F = aim the ultimate, release = cast)
                Act(0, 3);
            }
            if (kb.fKey.wasPressedThisFrame)
            {
                if (kb.ctrlKey.isPressed)
                    Act(1, 3);
                else
                    _fHeld = true;
            }
            if (kb.bKey.wasPressedThisFrame)
                Act(3);
            if (kb.gKey.wasPressedThisFrame || (Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame && !M.CursorMode))
                M.WorldFx?.PingAtCrosshair();
            if (kb.pKey.wasPressedThisFrame)
                M.Shop.Open = !M.Shop.Open;
            var digits = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key };
            for (int i = 0; i < digits.Length; i++)
                if (digits[i].wasPressedThisFrame)
                    Act(2, i);
            var g = Gamepad.current;
            if (g != null)
            {
                bool lb = g.leftShoulder.isPressed;   // (Godot's "sprint" on a pad)
                if (g.dpad.left.wasPressedThisFrame) PadButton("left", lb);
                if (g.dpad.right.wasPressedThisFrame) PadButton("right", lb);
                if (g.dpad.up.wasPressedThisFrame) PadButton("up", lb);
                if (g.dpad.down.wasPressedThisFrame) PadButton("down", lb);
                if (g.rightStickButton.wasPressedThisFrame) PadButton("r3", lb);
                if (g.leftStickButton.wasPressedThisFrame) PadButton("l3", lb);
            }
        }

        // ------------------------------------------------------------------ the controller (lunch_ui.gd 1036-1148 _pad_button)

        /// <summary>The item slot the D-pad picked (R3 uses it).</summary>
        public int PadSlot;

        static int Posmod(int a, int n) => ((a % n) + n) % n;

        /// <summary>lunch_ui.gd:1036-1110 _pad_button for the shop and slots (the abilities and Y are the mode's input bits):
        /// D-pad left / right walk the shop's row, your slots in the shop, or the picked slot outside it (right only: left is
        /// push-to-talk); D-pad up / down change shop rows and drop from the last row onto your slots; R3 buys / sells the
        /// highlighted cell, else uses the picked slot (LB + R3 pings); L3 closes the shop, opens it at home, else recalls.</summary>
        public void PadButton(string b, bool lb)
        {
            int n = LunchItems.Order.Length, slots = LunchItems.Slots;
            var sh = M.Shop;
            switch (b)
            {
                case "left":
                case "right":
                {
                    int d = b == "left" ? -1 : 1;
                    if (sh.Open && sh.Pad >= n)
                    {
                        sh.Pad = n + Posmod(sh.Pad - n + d, slots);
                        PadHover();
                    }
                    else if (sh.Open)
                    {
                        sh.Pad = Posmod(sh.Pad + d, n);
                        PadHover();
                    }
                    else if (b == "right")
                        PadSlot = Posmod(PadSlot + 1, slots);
                    break;
                }
                case "up":
                case "down":
                {
                    if (!sh.Open)
                        return;   // (the camera zoom keeps these outside the shop)
                    bool up = b == "up";
                    int rows = LunchItems.ShopRows.Length;
                    if (sh.Pad >= n)
                    {
                        if (up)
                            sh.Pad = LunchShopModel.CellAt(rows - 1, sh.Pad - n);
                    }
                    else
                    {
                        var rc = LunchShopModel.Rc(sh.Pad);
                        if (up)
                            sh.Pad = LunchShopModel.CellAt(Math.Max(0, rc.Row - 1), rc.Col);
                        else if (rc.Row + 1 < rows)
                            sh.Pad = LunchShopModel.CellAt(rc.Row + 1, rc.Col);
                        else
                            sh.Pad = n + Math.Min(rc.Col, slots - 1);   // (below the last row: your slots)
                    }
                    PadHover();
                    break;
                }
                case "r3":
                    if (!sh.Open && lb)
                        M.WorldFx?.PingAtCrosshair();
                    else if (sh.Open && sh.Pad >= n)
                    {
                        Asked.Add(LunchShopModel.Sell(sh.Pad - n));
                        M.ShopSell(sh.Pad - n);
                    }
                    else if (sh.Open)
                    {
                        Asked.Add(LunchShopModel.Buy(LunchItems.Order[sh.Pad]));
                        M.ShopBuy(LunchItems.Order[sh.Pad]);
                    }
                    else
                        Act(2, PadSlot);
                    break;
                case "l3":
                {
                    var cs = M.R?.Cs;
                    int me = M.Game.Net.MyId;
                    if (sh.Open)
                        sh.Open = false;
                    else if (cs?.Me != null && cs.Me.Home == 1 && cs.Nap.Get(me, 0L) <= 0)
                    {
                        sh.Open = true;
                        PadHover();
                    }
                    else
                        Act(3);
                    break;
                }
            }
        }

        /// <summary>lunch_ui.gd:1141-1148 _pad_hover: the shop highlight -&gt; the tooltip (a cell, or your slot and its sell price).</summary>
        void PadHover()
        {
            int n = LunchItems.Order.Length;
            if (M.Shop.Pad >= n)
            {
                PadSlot = M.Shop.Pad - n;
                HoverTip = "it:" + PadSlot;
            }
            else
                HoverTip = "shop:" + LunchItems.Order[M.Shop.Pad];
        }

        /// <summary>(the aim indicator) F is held.</summary>
        public bool UltHeld => _fHeld;

        // ------------------------------------------------------------------ helpers (lunch_ui.gd _sb / _lbl / _box / _meter)

        static T Ig<T>(T e) where T : VisualElement
        {
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        static VisualElement Box(float w, float h, Color bg, Color border, float bw, float r, string name = "")
        {
            var e = Ig(new VisualElement { name = name });
            if (w > 0) e.style.width = w;
            if (h > 0) e.style.height = h;
            Paint(e, bg, border, bw, r);
            return e;
        }

        static void Paint(VisualElement e, Color bg, Color border, float bw, float r)
        {
            var s = e.style;
            s.backgroundColor = bg;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = bw;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = border;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = r;
        }

        static VisualElement Card(Color bg, Color border, float bw, float r, float ph, float pv, string name = "")
        {
            var e = Box(0, 0, bg, border, bw, r, name);
            e.style.paddingLeft = e.style.paddingRight = ph;
            e.style.paddingTop = e.style.paddingBottom = pv;
            return e;
        }

        static Label Lbl(int size, Color c, bool bold = true, float outline = 0f, string name = "")
        {
            var l = Ig(new Label("") { name = name });
            l.style.fontSize = size;
            l.style.color = c;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            if (outline > 0f)
            {
                l.style.unityTextOutlineWidth = Mathf.Min(1.5f, outline * 0.25f);
                l.style.unityTextOutlineColor = new Color(0, 0, 0, 0.9f);
            }
            return l;
        }

        static Label Centred(Label l)
        {
            l.style.position = Position.Absolute;
            l.style.left = l.style.right = l.style.top = l.style.bottom = 0;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            return l;
        }

        static void At(VisualElement e, float l, float t, float w, float h)
        {
            e.style.position = Position.Absolute;
            e.style.left = l;
            e.style.top = t;
            e.style.width = w;
            e.style.height = h;
        }

        static VisualElement Row(float gap = 0f, string name = "")
        {
            var e = Ig(new VisualElement { name = name });
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = Align.Center;
            if (gap > 0f) e.userData = gap;
            return e;
        }

        static VisualElement Col(string name = "")
        {
            var e = Ig(new VisualElement { name = name });
            e.style.flexDirection = FlexDirection.Column;
            return e;
        }

        static T Gap<T>(T e, float right, float bottom = 0f) where T : VisualElement
        {
            e.style.marginRight = right;
            e.style.marginBottom = bottom;
            return e;
        }

        /// <summary>lunch_ui.gd _meter: a bar with a fill and a centred number.</summary>
        sealed class Meter
        {
            public VisualElement Root = null!, Fill = null!, Extra = null!;
            public Label Text = null!;

            public void Set(double v, Color c, double from = 0.0)
            {
                Fill.style.left = Length.Percent((float)(Math.Clamp(from, 0.0, 1.0) * 100.0));
                Fill.style.width = Length.Percent((float)(Math.Clamp(v, 0.0, 1.0) * 100.0));
                Fill.style.backgroundColor = c;
            }
        }

        static Meter MakeMeter(float w, float h, Color bg, int font = 12, string name = "")
        {
            var m = new Meter { Root = Box(w, h, bg, new Color(0, 0, 0, 0.7f), 1, Mathf.Min(6, h * 0.5f), name) };
            m.Root.style.overflow = Overflow.Hidden;
            m.Fill = Ig(new VisualElement { name = "fill" });
            m.Fill.style.position = Position.Absolute;
            m.Fill.style.top = m.Fill.style.bottom = 0;
            m.Root.Add(m.Fill);
            m.Extra = Ig(new VisualElement { name = "extra" });
            m.Extra.style.position = Position.Absolute;
            m.Extra.style.top = m.Extra.style.bottom = 0;
            m.Extra.style.display = DisplayStyle.None;
            m.Root.Add(m.Extra);
            m.Text = Centred(Lbl(font, Color.white, true, 4, "text"));
            m.Root.Add(m.Text);
            return m;
        }

        /// <summary>The item / ability pictures (ui/lunch/&lt;key&gt;.png via AssetSync; null = the name instead).</summary>
        static readonly Dictionary<string, Texture2D?> _icons = new Dictionary<string, Texture2D?>();

        public static Texture2D? Icon(string key)
        {
            if (key == "")
                return null;
            if (!_icons.TryGetValue(key, out var t))
                _icons[key] = t = Resources.Load<Texture2D>("UI/lunch/" + key);
            return t;
        }

        static void SetIcon(VisualElement e, Label nameLbl, string key, string name)
        {
            var t = Icon(key);
            e.style.backgroundImage = t != null ? new StyleBackground(t) : new StyleBackground(StyleKeyword.None);
            nameLbl.text = t != null ? "" : name;
        }

        // ------------------------------------------------------------------ tooltips (lunch_ui.gd 391-392, 449-450, 722-741, 1966-2000)

        /// <summary>What the mouse is over: "ab:k", "it:k", "shop:key" or "".</summary>
        public string HoverTip = "";
        /// <summary>The tooltip card shown now (null: none). Only while the mouse is free (the cursor's out, Alt or the shop).</summary>
        public LunchHudModel.TipCard? Tip;
        VisualElement? _tipCard, _tipIcon;
        Label? _tipHead, _tipSub, _tipChips, _tipExtra;

        void HoverKey(VisualElement e, string key)
        {
            e.RegisterCallback<PointerEnterEvent>(_ => HoverTip = key);
            e.RegisterCallback<PointerLeaveEvent>(_ => { if (HoverTip == key) HoverTip = ""; });
        }

        /// <summary>lunch_ui.gd _tip_tick's gate + card: the mouse is free and over something with a tip.</summary>
        public LunchHudModel.TipCard? TipNow(bool mouseFree) =>
            mouseFree ? LunchHudModel.TipFor(M.R?.Cs, M.Game.Net.MyId, HoverTip, SmuckoDome.Game.Input.InputDevices.UsingPad, M.Shop.Open) : null;

        VisualElement MakeTip()
        {
            var root = Ig(new VisualElement());
            _tipCard = Card(new Color(0.06f, 0.05f, 0.1f, 0.95f), new Color(1, 0.85f, 0.3f, 0.85f), 2, 10, 12, 8, "tip");
            _tipCard.style.position = Position.Absolute;
            _tipCard.style.maxWidth = 380;
            var head = Row(8);
            head.style.alignItems = Align.Center;
            _tipIcon = Ig(new VisualElement { name = "icon" });
            _tipIcon.style.width = _tipIcon.style.height = 48;
            _tipIcon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            head.Add(_tipIcon);
            var hv = Col();
            _tipHead = Lbl(17, Gold, true, 5, "head");
            _tipSub = Lbl(12, new Color(1, 1, 1, 0.65f), true, 3, "sub");
            hv.Add(_tipHead);
            hv.Add(_tipSub);
            head.Add(hv);
            _tipCard.Add(head);
            _tipChips = Lbl(13, C(LunchHudModel.MONEY_GREEN), true, 4, "chips");
            _tipChips.style.whiteSpace = WhiteSpace.Normal;
            _tipCard.Add(_tipChips);
            _tipExtra = Lbl(12, new Color(1, 1, 1, 0.8f), true, 3, "extra");
            _tipCard.Add(_tipExtra);
            root.Add(_tipCard);
            return root;
        }

        void PaintTip(VisualElement root)
        {
            var t = Tip;
            if (t == null || _tipCard == null)
                return;
            var tex = Icon(t.Icon);
            _tipIcon!.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            _tipIcon.style.display = tex != null ? DisplayStyle.Flex : DisplayStyle.None;
            _tipHead!.text = t.Head;
            _tipSub!.text = t.Sub;
            _tipChips!.text = t.Chips;
            _tipExtra!.text = t.Extra;
            _tipExtra.style.display = t.Extra != "" ? DisplayStyle.Flex : DisplayStyle.None;
            // lunch_ui.gd:1998-2000: right of the mouse, its bottom 12 px over it, kept on screen
            var mouse = Mouse.current;
            if (mouse == null || root.panel == null)
                return;
            var sp = mouse.position.ReadValue();
            var mp = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(sp.x, Screen.height - sp.y)) - root.worldBound.position;
            var vs = root.worldBound.size;
            float w = _tipCard.resolvedStyle.width, h = _tipCard.resolvedStyle.height;
            if (float.IsNaN(w)) w = h = 0f;
            _tipCard.style.left = Mathf.Clamp(mp.x + 18f, 4f, Mathf.Max(4f, vs.x - w - 4f));
            _tipCard.style.top = Mathf.Clamp(mp.y - h - 12f, 4f, Mathf.Max(4f, vs.y - h - 4f));
        }

        static VisualElement IconBox(float inset)
        {
            var e = Ig(new VisualElement { name = "icon" });
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = inset;
            e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            return e;
        }

        // ------------------------------------------------------------------ the panels

        /// <summary>The panels, in lunch_ui.gd's places (anchors + offsets on the 1280 x 720 canvas).</summary>
        public IReadOnlyList<ModeHudPanel> Panels()
        {
            bool On() => Playing;
            return new List<ModeHudPanel>
            {
                new ModeHudPanel { Id = "lw.hurt", At = HudAnchor.Full, Make = MakeHurt, Paint = PaintHurt, Model = () => M.Feel != null ? M.Feel.Hurt + M.Feel.HurtLit : 0.0,
                    Shown = () => M.Feel != null && (M.Feel.Hurt > 0.01 || (SmuckoDome.Game.Feel.Flashing.Reduced && M.Feel.HurtLit > 0f)) },
                new ModeHudPanel { Id = "lw.bars", At = HudAnchor.Full, Make = MakeBars, Paint = PaintBars, Model = () => BarsShown,
                    Shown = () => Model != null },
                new ModeHudPanel { Id = "lw.banner", At = new HudAnchor(0.5f, 0, 0.5f, 0, -400, 150, 400, 250), Make = MakeBanner, Paint = PaintBanner,
                    Model = () => M.Feel?.BannerWord, Shown = () => M.Feel != null && M.Feel.BannerT >= 0.0 },
                new ModeHudPanel { Id = "lw.top", At = new HudAnchor(0.5f, 0, 0.5f, 0, -300, 90, 300, 132), Make = MakeTop, Paint = PaintTop, Model = () => Model,
                    Shown = () => Model != null },
                new ModeHudPanel { Id = "lw.feed", At = new HudAnchor(1, 0, 1, 0, -330, 64, -12, 300), Make = MakeFeed, Paint = PaintFeed, Model = () => M.FeedRows,
                    Shown = () => Model != null },
                new ModeHudPanel { Id = "lw.bottom", At = new HudAnchor(0, 1, 1, 1, 0, -172, 0, -6), Make = MakeBottom, Paint = PaintBottom, Model = () => Model, Shown = On },
                new ModeHudPanel { Id = "lw.mates", At = new HudAnchor(0, 0.5f, 0, 0.5f, 12, -150, 190, 150), Make = MakeMates, Paint = PaintMates, Model = () => Model?.Mates, Shown = On },
                new ModeHudPanel { Id = "lw.map", At = new HudAnchor(1, 1, 1, 1, -LunchHudModel.MAP_PX_W - 22, -LunchHudModel.MAP_PX_H - 22, -10, -10), Make = MakeMap,
                    Paint = PaintMap, Model = () => Model?.Map, Shown = () => Model != null },
                new ModeHudPanel { Id = "lw.chan", At = new HudAnchor(0.5f, 1, 0.5f, 1, -300, -210, 300, -176), Make = MakeChan, Paint = PaintChan, Model = () => Model?.Chan,
                    Shown = () => On() && Model!.Chan != "" },
                new ModeHudPanel { Id = "lw.nap", At = new HudAnchor(0.5f, 0.5f, 0.5f, 0.5f, -110, 30, 110, 110), Make = MakeNap, Paint = PaintNap, Model = () => Model?.Nap,
                    Shown = () => On() && Model!.Nap != "" },
                new ModeHudPanel { Id = "lw.pickchip", At = new HudAnchor(0.5f, 0, 0.5f, 0, -200, 130, 200, 160), Make = MakePickChip, Paint = PaintPickChip,
                    Model = () => Model?.PickChip, Shown = () => On() && Model!.PickChip != "" },
                new ModeHudPanel { Id = "lw.hero", At = new HudAnchor(1, 0.5f, 1, 0.5f, -400, -190, -16, 190), Make = MakeHero, Paint = PaintHero, Model = () => Model?.Card,
                    Shown = () => On() && Model!.Card != null },
                new ModeHudPanel { Id = "lw.shop", At = new HudAnchor(0.5f, 0.5f, 0.5f, 0.5f, -330, -230, 330, 120), Make = MakeShop, Paint = PaintShop, Model = () => M.Shop,
                    Shown = () => On() && M.Shop.Open, Close = () => M.Shop.Open = false },
                new ModeHudPanel { Id = "lw.tip", At = HudAnchor.Full, Make = MakeTip, Paint = PaintTip, Model = () => Tip, Shown = () => Tip != null },
                new ModeHudPanel { Id = "lw.board", At = HudAnchor.Full, Make = MakeBoard, Paint = PaintBoard, Model = () => Model?.Board, TakesTab = true,
                    Shown = () => Model != null && Model.BoardOk && (ForceBoard || (Keyboard.current != null && Keyboard.current.tabKey.isPressed && Application.isFocused)) },
            };
        }

        // ------------------------------------------------------------------ floating bars + the clutter rule (lunch_ui.gd 1399-1510, 2288-2355)

        VisualElement? _group, _mapCard, _heroCard, _napCard, _shopCard, _chanCard, _matesCol;
        sealed class BarView
        {
            public VisualElement Root = null!, Fill = null!, Shield = null!, Badge = null!;
            public Label Lv = null!;
            public readonly VisualElement[] Pips = new VisualElement[4];
            public SmuckoDome.Game.World.CalmShow Show;
            public float A = 0.8f;
        }
        readonly Dictionary<(bool, int), BarView> _bars = new Dictionary<(bool, int), BarView>();
        /// <summary>(labs / shots) the bars on screen now, and how many the HUD hid (the clutter rule).</summary>
        public int BarsShown, BarsCovered;
        List<(float X, float Y, float W, float H)> _rects = new List<(float, float, float, float)>();
        double _rectT;
        static readonly Color[] PipCol = { new Color(0.4f, 0.7f, 1.0f), new Color(1.0f, 0.9f, 0.3f), new Color(0.4f, 1.0f, 0.5f), new Color(0.75f, 0.5f, 1.0f) };
        // lunch_ui.gd BAR_W / BAR_H / TOY_W / TOY_H are fixed-size metres (Godot: a unit = the viewport height over
        // 2 tan(fov / 2) pixels); at the 62 degree rig and 720 px: about 600 px a unit
        const float PxUnit = 600f;

        VisualElement MakeBars()
        {
            var root = Ig(new VisualElement());
            root.style.overflow = Overflow.Hidden;
            return root;
        }

        BarView NewBar(VisualElement parent, bool kid)
        {
            float w = (kid ? 0.12f : 0.06f) * PxUnit, h = Mathf.Max(3f, (kid ? 0.016f : 0.007f) * PxUnit);
            var v = new BarView { Root = Ig(new VisualElement { name = kid ? "kidbar" : "toybar" }) };
            v.Root.style.position = Position.Absolute;
            v.Root.style.width = w + 2;
            v.Root.style.height = h + 2;
            Paint(v.Root, new Color(0.05f, 0.04f, 0.08f, 0.8f), new Color(0, 0, 0, 0), 0, 1);
            v.Fill = Ig(new VisualElement { name = "fill" });
            v.Fill.style.position = Position.Absolute;
            v.Fill.style.left = 1;
            v.Fill.style.top = 1;
            v.Fill.style.height = h;
            v.Root.Add(v.Fill);
            v.Shield = Ig(new VisualElement { name = "shield" });
            v.Shield.style.position = Position.Absolute;
            v.Shield.style.top = 1;
            v.Shield.style.height = h * 0.5f;
            v.Shield.style.width = w * 0.3f;
            v.Shield.style.backgroundColor = new Color(1, 1, 1, 0.95f);
            v.Shield.style.display = DisplayStyle.None;
            v.Root.Add(v.Shield);
            if (kid)
            {
                float bs = h + 6f;
                v.Badge = Box(bs, bs, Color.black, new Color(0, 0, 0, 0), 0, 2, "badge");
                At(v.Badge, -bs - 2f, (h + 2 - bs) * 0.5f, bs, bs);
                v.Lv = Centred(Lbl(11, new Color(1, 0.92f, 0.5f), true, 0, "lv"));
                v.Badge.Add(v.Lv);
                v.Root.Add(v.Badge);
                for (int k = 0; k < 4; k++)
                {
                    var pip = Box(h, h, PipCol[k], new Color(0, 0, 0, 0), 0, 1, "pip" + k);
                    At(pip, w + 4f + k * (h + 2f), 1, h, h);
                    pip.style.display = DisplayStyle.None;
                    v.Pips[k] = pip;
                    v.Root.Add(pip);
                }
            }
            parent.Add(v.Root);
            return v;
        }

        /// <summary>The HUD cards on screen now, in panel pixels (lunch_ui.gd _hud_rects' list).</summary>
        List<(float, float, float, float)> Rects(VisualElement root)
        {
            var cards = new List<(float, float, float, float)>();
            foreach (var c in new[] { _group, _shopCard, _mapCard, _heroCard, _napCard, _chanCard })
                if (c != null && c.panel != null && Visible(c))
                {
                    var r = c.worldBound;
                    cards.Add((r.x, r.y, r.width, r.height));
                }
            var rows = new List<(float, float, float, float)>();
            if (_matesCol != null && Visible(_matesCol))
                foreach (var row in _matesCol.Children())
                    if (row.resolvedStyle.display != DisplayStyle.None)
                    {
                        var r = row.worldBound;
                        rows.Add((r.x, r.y, r.width, r.height));
                    }
            return LunchHudModel.CoverRects(cards, rows, root.panel?.visualTree.layout.width ?? 1280f);
        }

        static bool Visible(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None)
                    return false;
            return !float.IsNaN(e.worldBound.width) && e.worldBound.width > 0f;
        }

        void PaintBars(VisualElement root)
        {
            var cam = Camera.main;
            if (root.panel == null || cam == null || Model == null)
                return;
            _rectT -= Time.unscaledDeltaTime;
            if (_rectT <= 0.0)
            {
                _rectT = 0.1;   // (lunch_ui.gd _lbl_t: the rects every 0.1 s)
                _rects = Rects(root);
            }
            var bars = LunchHudModel.Bars(M.R?.Cs, See(), M.Game.Net.MyId);
            var seen = new HashSet<(bool, int)>();
            BarsShown = BarsCovered = 0;
            foreach (var b in bars)
            {
                var key = (b.Kid, b.Id);
                seen.Add(key);
                if (!_bars.TryGetValue(key, out var v))
                    _bars[key] = v = NewBar(root, b.Kid);
                var wp = SmuckoDome.Game.Space.GdSpace.ToUnity(b.At);
                bool front = Vector3.Dot(wp - cam.transform.position, cam.transform.forward) > 0.1f;
                Vector2 sp = front ? RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, wp, cam) : Vector2.zero;
                bool covered = front && LunchHudModel.Covered(_rects, sp.x, sp.y);
                bool on = front && !b.Hidden && !covered;
                if (covered) BarsCovered++;
                if (on)
                    BarsShown++;
                // (it fades in and out and doesn't come back at once: walking past a card or a hiding kid doesn't make it blink)
                float vis = v.Show.Step(on, Time.unscaledDeltaTime);
                v.Root.style.display = front && vis > 0f ? DisplayStyle.Flex : DisplayStyle.None;
                if (!front || vis <= 0f)
                    continue;
                v.A = Mathf.MoveTowards(v.A, b.Alpha, Time.unscaledDeltaTime * 0.4f);
                v.Root.style.opacity = vis * v.A;
                float w = (b.Kid ? 0.12f : 0.06f) * PxUnit;
                v.Root.style.left = sp.x - w * 0.5f - 1f;
                v.Root.style.top = sp.y - (b.Kid ? 0.032f * PxUnit : 0f);
                v.Root.style.backgroundColor = new Color(0.05f, 0.04f, 0.08f, 0.8f);
                v.Fill.style.width = w * (float)Math.Clamp(b.Pct, 0.0, 1.0);
                v.Fill.style.backgroundColor = new Color(b.Fill.R, b.Fill.G, b.Fill.B, 1f);
                v.Shield.style.display = b.Shield ? DisplayStyle.Flex : DisplayStyle.None;
                if (b.Shield)
                    v.Shield.style.left = 1f + w * (float)Math.Clamp(b.Pct, 0.0, 1.0) - w * 0.3f;
                if (b.Kid)
                {
                    v.Lv.text = b.Lv;
                    v.Badge.style.backgroundColor = C(LunchRules.TEAM_COLORS[Math.Clamp(b.Team, 0, 1)].Darkened(0.55));
                    for (int k = 0; k < 4; k++)
                        v.Pips[k].style.display = b.Pips[k] ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }
            var gone = new List<(bool, int)>();
            foreach (var k in _bars.Keys)
                if (!seen.Contains(k))
                    gone.Add(k);
            foreach (var k in gone)
            {
                _bars[k].Root.RemoveFromHierarchy();
                _bars.Remove(k);
            }
        }

        // ------------------------------------------------------------------ the hurt edge and the KO banner (lunch_feel.gd 61-95, 368-400, 526-537)

        static Texture2D? _vig;

        /// <summary>lunch_feel.gd's vignette shader as a texture: red, alpha smoothstep(0.28, 0.75, |uv - 0.5| x (1.25, 1)).</summary>
        static Texture2D Vignette()
        {
            if (_vig != null)
                return _vig;
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "lunch_hurt" };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = ((x + 0.5f) / N - 0.5f) * 1.25f, dy = (y + 0.5f) / N - 0.5f;
                    px[y * N + x] = new Color(0.85f, 0.05f, 0.05f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.75f, Mathf.Sqrt(dx * dx + dy * dy))));
                }
            t.SetPixels(px);
            t.Apply();
            return _vig = t;
        }

        VisualElement MakeHurt()
        {
            var e = Ig(new VisualElement { name = "hurt" });
            e.style.backgroundImage = new StyleBackground(Vignette());
            e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            return e;
        }

        void PaintHurt(VisualElement e)
        {
            float a = (SmuckoDome.Game.Feel.Flashing.Reduced ? 0.55f * M.Feel!.HurtLit : (float)M.Feel!.Hurt) * (LunchFeel.FxScale > 0.0 ? 1f : 0.5f);
            e.style.unityBackgroundImageTintColor = new Color(1, 1, 1, Mathf.Clamp01(a));
        }

        string _bannerSig = "";

        VisualElement MakeBanner()
        {
            var root = Ig(new VisualElement());
            root.style.alignItems = Align.Center;
            var b = Card(new Color(0.08f, 0.05f, 0.12f, 0.88f), new Color(1, 0.85f, 0.3f, 0.9f), 3, 16, 16, 6, "banner");
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            root.Add(b);
            return root;
        }

        /// <summary>lunch_feel.gd _face: the hero's dot in the team's ring, the hero's id under it (TOYS: no one).</summary>
        static VisualElement Face(string nm, int hi, int team)
        {
            var box = Gap(Col(), 12);
            box.style.alignItems = Align.Center;
            var hero = hi >= 0 && hi < LunchHeroes.HEROES.Length ? LunchHeroes.HEROES[hi] : null;
            box.Add(Box(44, 44, hero != null ? C(hero.C) : new Color(0.5f, 0.5f, 0.5f), C(LunchRules.TEAM_COLORS[Math.Clamp(team, 0, 1)]), 3, 22, "dot"));
            var tag = Lbl(13, Color.white, true, 4, "tag");
            tag.text = hero != null ? hero.Id.ToUpperInvariant() : (nm == "" ? "TOYS" : "");
            box.Add(tag);
            return box;
        }

        void PaintBanner(VisualElement e)
        {
            var f = M.Feel!;
            var b = e.Q("banner");
            string sig = f.BannerWord + "|" + f.BannerA + "|" + f.BannerB + "|" + f.BannerAh + "|" + f.BannerBh;
            if (sig != _bannerSig)
            {
                _bannerSig = sig;
                b.Clear();
                b.Add(Face(f.BannerA, f.BannerAh, f.BannerTeam));
                var l = Gap(Lbl(f.BannerWord != "KO" ? 34 : 28, Color.white, true, 8, "word"), 12);
                l.text = f.BannerWord;
                var w = f.BannerWord;
                l.style.color = w == "FIRST BLOOD" || w == "SHUT DOWN" ? C(LunchFeel.C_KILL) : (w.Contains("KO") && w != "KO" ? C(LunchFeel.C_CRIT) : Color.white);
                b.Add(l);
                b.Add(Face(f.BannerB, f.BannerBh, 1 - f.BannerTeam));
            }
            double t = f.BannerT;
            float s2 = 1f + 0.35f * Mathf.Max(0f, 1f - (float)(t / 0.15));
            b.style.scale = new Scale(new Vector3(s2, s2, 1f));
            b.style.opacity = Mathf.Clamp01((float)((2.6 - t) / 0.4));
        }

        // ------------------------------------------------------------------ top: towers, KOs, the wave line (_draw_top)

        VisualElement MakeTop()
        {
            var root = Ig(new VisualElement());
            for (int t = 0; t < 2; t++)
            {
                float x0 = t == 0 ? 300f - 70f - 5 * 22f : 300f + 70f;
                for (int i = 0; i < 5; i++)
                {
                    var b = Box(0, 0, new Color(0, 0, 0, 0.55f), new Color(1, 1, 1, 0.35f), 1, 0, "tw" + t + i);
                    At(b, x0 + i * 22f, 4, 18, 22);
                    var f = Ig(new VisualElement { name = "fill" });
                    f.style.position = Position.Absolute;
                    f.style.left = f.style.right = 1;
                    f.style.bottom = 1;
                    f.style.backgroundColor = C(LunchRules.TEAM_COLORS[t].Lightened(0.25));
                    b.Add(f);
                    var x = Centred(Lbl(14, new Color(1, 1, 1, 0.7f), true, 0, "x"));
                    x.text = "×";
                    b.Add(x);
                    root.Add(b);
                }
            }
            var kos = Lbl(20, Color.white, true, 6, "kos");
            At(kos, 240, 2, 120, 26);
            kos.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(kos);
            var wave = Lbl(13, new Color(1, 0.95f, 0.8f), true, 5, "wave");
            At(wave, 140, 28, 320, 18);
            wave.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(wave);
            return root;
        }

        void PaintTop(VisualElement e)
        {
            var m = Model!;
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < 5; i++)
                {
                    var b = e.Q("tw" + t + i);
                    long hp = m.Towers[t][i];
                    var f = b.Q("fill");
                    f.style.display = hp >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    f.style.height = Length.Percent(Mathf.Clamp(hp, 0, 100) * 0.9f);
                    b.Q<Label>("x").style.display = hp >= 0 ? DisplayStyle.None : DisplayStyle.Flex;
                }
            e.Q<Label>("kos").text = m.Kos;
            e.Q<Label>("wave").text = m.Wave;
        }

        // ------------------------------------------------------------------ the kill feed (lunch_ui.gd 2068-2109)

        string _feedSig = "-";

        VisualElement MakeFeed()
        {
            var root = Col();
            root.style.alignItems = Align.FlexEnd;
            return root;
        }

        VisualElement FeedSide(LunchFeedModel.Side s, VisualElement row)
        {
            if (!s.Kid)
            {
                var tl = Lbl(13, C(s.Ring), true, 4);
                tl.text = s.Text;
                return Gap(tl, 6);
            }
            var dot = Gap(Box(20, 20, C(s.Dot), C(s.Ring), 2, 10, "dot"), 6);
            row.Add(dot);
            var l = Lbl(13, Color.white, true, 4, "who");
            l.text = s.Text;
            return Gap(l, 6);
        }

        void PaintFeed(VisualElement e)
        {
            var rows = M.FeedRows.Rows;
            string sig = rows.Count + "|" + (rows.Count > 0 ? rows[rows.Count - 1].Born.ToString("R") : "");
            if (sig != _feedSig)
            {
                _feedSig = sig;
                e.Clear();
                foreach (var r in rows)
                {
                    var card = Card(new Color(0.06f, 0.05f, 0.1f, 0.8f), C(r.Border), 2, 10, 8, 2, "row");
                    card.style.flexDirection = FlexDirection.Row;
                    card.style.alignItems = Align.Center;
                    card.style.marginBottom = 4;
                    card.Add(FeedSide(r.A, card));
                    var w = Gap(Lbl(13, Gold, true, 4, "word"), 6);
                    w.text = r.Word;
                    card.Add(w);
                    if (r.B != null)
                        card.Add(FeedSide(r.B, card));
                    e.Add(card);
                }
            }
            for (int i = 0; i < rows.Count && i < e.childCount; i++)
                e[i].style.opacity = (float)rows[i].Alpha;
        }

        // ------------------------------------------------------------------ the bottom group (lunch_ui.gd 294-477, _bottom)

        sealed class AbilityView
        {
            public VisualElement Col = null!, Sq = null!, Icon = null!, Ov = null!, Plus = null!, Lock = null!;
            public Label Name = null!, Key = null!, Cd = null!, Cost = null!, Pips = null!;
        }

        sealed class SlotView
        {
            public VisualElement Sq = null!, Icon = null!, Ov = null!;
            public Label Name = null!, Cd = null!, N = null!;
        }

        readonly AbilityView[] _ab = new AbilityView[4];
        readonly SlotView[] _sl = new SlotView[6];
        VisualElement _portrait = null!, _pts = null!, _pet = null!;
        Label _portLbl = null!, _lvLbl = null!, _ptsLbl = null!, _petN = null!, _petS = null!, _wal = null!, _inc = null!;
        Meter _xp = null!, _hp = null!, _en = null!, _petHp = null!;
        int _paintedV = -1;

        VisualElement MakeBottom()
        {
            var root = Ig(new VisualElement());
            root.style.flexDirection = FlexDirection.Row;
            root.style.justifyContent = Justify.Center;
            root.style.alignItems = Align.FlexEnd;
            var grp = _group = Card(PANEL_BG, new Color(1, 1, 1, 0.22f), 2, 18, 12, 8, "group");
            grp.style.flexDirection = FlexDirection.Row;
            grp.style.alignItems = Align.Center;
            root.Add(grp);
            // portrait | XP | pet
            var pv = Gap(Col("portrait_col"), 12);
            pv.style.alignItems = Align.Center;
            grp.Add(pv);
            _portrait = Gap(Box(92, 92, new Color(0.8f, 0.3f, 0.3f), Gold, 4, 46, "portrait"), 0, 6);
            pv.Add(_portrait);
            _portLbl = Centred(Lbl(22, Color.white, true, 8, "hero"));
            _portrait.Add(_portLbl);
            var lvb = Box(34, 34, new Color(0.12f, 0.1f, 0.2f), Gold, 3, 17, "lvbox");
            At(lvb, 92 - 30 - 4, 92 - 30 - 4, 34, 34);
            _lvLbl = Centred(Lbl(17, Gold, true, 3, "lv"));
            lvb.Add(_lvLbl);
            _portrait.Add(lvb);
            _pts = Box(36, 22, Gold, new Color(0.4f, 0.3f, 0.05f), 2, 8, "pts");
            At(_pts, -10, -10, 36, 22);
            _ptsLbl = Centred(Lbl(13, new Color(0.25f, 0.15f, 0f), true, 0, "ptsn"));
            _pts.Add(_ptsLbl);
            _portrait.Add(_pts);
            _xp = MakeMeter(92, 9, new Color(0, 0, 0, 0.5f), 9, "xp");
            _xp.Text.style.display = DisplayStyle.None;
            pv.Add(Gap(_xp.Root, 0, 4));
            _pet = Row(0, "pet");
            var pi = Gap(Ig(new VisualElement()), 3);
            pi.style.width = pi.style.height = 18;
            pi.style.backgroundImage = Icon("treat") is Texture2D tt ? new StyleBackground(tt) : new StyleBackground(StyleKeyword.None);
            _pet.Add(pi);
            _petHp = MakeMeter(50, 12, new Color(0, 0, 0, 0.5f), 10, "pethp");
            _pet.Add(Gap(_petHp.Root, 3));
            _petN = _petHp.Text;
            _petS = Lbl(11, Gold, true, 3, "petsum");
            _pet.Add(_petS);
            pv.Add(_pet);
            // abilities + HP + energy
            var mid = Gap(Col("mid"), 12);
            grp.Add(mid);
            var ar = Row(0, "abilities");
            ar.style.justifyContent = Justify.Center;
            ar.style.alignItems = Align.FlexEnd;
            mid.Add(Gap(ar, 0, 5));
            for (int k = 0; k < 4; k++)
            {
                int slot = k;
                var v = new AbilityView { Col = Gap(Col("ab" + k), k < 3 ? 8 : 0) };
                v.Col.style.alignItems = Align.Center;
                v.Plus = Box(66, 12, Gold, new Color(0.4f, 0.3f, 0.05f), 2, 6, "plus");
                var pl = Centred(Lbl(11, new Color(0.25f, 0.15f, 0f), true, 0));
                pl.text = "+";
                v.Plus.Add(pl);
                v.Col.Add(Gap(v.Plus, 0, 1));
                v.Sq = Box(62, 62, new Color(0.2f, 0.18f, 0.3f), new Color(1, 1, 1, 0.35f), 3, 12, "sq");
                v.Sq.pickingMode = PickingMode.Position;
                v.Sq.RegisterCallback<PointerDownEvent>(ev => { if (ev.button == 0) Act(1, slot); });   // (a click learns it when you can)
                HoverKey(v.Sq, "ab:" + slot);
                v.Icon = IconBox(3);
                v.Sq.Add(v.Icon);
                v.Name = Centred(Lbl(10, Color.white, true, 4, "name"));
                v.Name.style.whiteSpace = WhiteSpace.Normal;
                v.Sq.Add(v.Name);
                v.Ov = Box(0, 0, new Color(0.03f, 0.02f, 0.08f, 0.7f), new Color(0, 0, 0, 0), 0, 9, "ov");
                v.Ov.style.position = Position.Absolute;
                v.Ov.style.left = v.Ov.style.right = v.Ov.style.bottom = 0;
                v.Sq.Add(v.Ov);
                v.Cd = Centred(Lbl(24, Color.white, true, 8, "cd"));
                v.Sq.Add(v.Cd);
                var kc = Box(30, 17, new Color(0.95f, 0.93f, 0.85f), new Color(0.2f, 0.18f, 0.25f), 2, 5, "keycap");
                At(kc, 16 - 3, 62 - 9 - 3, 30, 17);
                v.Key = Centred(Lbl(11, new Color(0.15f, 0.12f, 0.22f), true, 0, "key"));
                kc.Add(v.Key);
                v.Sq.Add(kc);
                v.Cost = Lbl(10, C(LunchHudModel.ENERGY_C.Lightened(0.3)), true, 4, "cost");
                At(v.Cost, 62 - 26 - 3, 1 - 3, 23, 13);
                v.Cost.style.unityTextAlign = TextAnchor.UpperRight;
                v.Sq.Add(v.Cost);
                v.Lock = Box(22, 22, new Color(0.15f, 0.12f, 0.2f, 0.95f), Gold, 2, 11, "lock");
                At(v.Lock, -1, -1, 22, 22);
                var ll = Centred(Lbl(12, Gold, true, 0));
                ll.text = "3";
                v.Lock.Add(ll);
                v.Sq.Add(v.Lock);
                v.Col.Add(Gap(v.Sq, 0, 7));
                v.Pips = Lbl(10, Gold, true, 3, "pips");
                v.Col.Add(v.Pips);
                ar.Add(v.Col);
                _ab[k] = v;
            }
            _hp = MakeMeter(290, 20, new Color(0, 0, 0, 0.5f), 13, "hp");
            _hp.Extra.style.backgroundColor = new Color(1, 1, 1, 0.85f);
            mid.Add(Gap(_hp.Root, 0, 5));
            _en = MakeMeter(290, 14, new Color(0, 0, 0, 0.5f), 11, "en");
            mid.Add(_en.Root);
            // items + money
            var rv = Col("items_col");
            rv.style.alignItems = Align.Center;
            grp.Add(rv);
            var ig = Ig(new VisualElement { name = "items" });
            ig.style.flexDirection = FlexDirection.Row;
            ig.style.flexWrap = Wrap.Wrap;
            ig.style.width = 3 * 48;
            rv.Add(Gap(ig, 0, 5));
            for (int k = 0; k < LunchItems.Slots; k++)
            {
                int slot = k;
                var v = new SlotView { Sq = Box(44, 44, new Color(0, 0, 0, 0.35f), new Color(1, 1, 1, 0.18f), 2, 8, "slot" + k) };
                v.Sq.style.marginRight = v.Sq.style.marginBottom = 4;
                v.Sq.pickingMode = PickingMode.Position;
                v.Sq.RegisterCallback<PointerDownEvent>(ev =>
                {
                    if (ev.button == 1 && M.Shop.Open) M.ShopSell(slot);   // (right click on your slot in the shop: sell)
                    else if (ev.button == 0) Act(2, slot);
                });
                HoverKey(v.Sq, "it:" + slot);
                v.Icon = IconBox(2);
                v.Sq.Add(v.Icon);
                v.Name = Centred(Lbl(8, Color.white, true, 3, "name"));
                v.Name.style.whiteSpace = WhiteSpace.Normal;
                v.Sq.Add(v.Name);
                v.Ov = Box(0, 0, new Color(0.03f, 0.02f, 0.08f, 0.7f), new Color(0, 0, 0, 0), 0, 7, "ov");
                v.Ov.style.position = Position.Absolute;
                v.Ov.style.left = v.Ov.style.right = v.Ov.style.bottom = 0;
                v.Sq.Add(v.Ov);
                v.Cd = Centred(Lbl(16, Color.white, true, 6, "cd"));
                v.Sq.Add(v.Cd);
                var kl = Lbl(10, new Color(1, 1, 1, 0.75f), true, 3, "key");
                At(kl, 1, -2, 12, 12);
                kl.text = (k + 1).ToString();
                v.Sq.Add(kl);
                v.N = Lbl(11, Gold, true, 4, "n");
                At(v.N, 44 - 16 - 4, 44 - 15 - 4, 14, 14);
                v.N.style.unityTextAlign = TextAnchor.LowerRight;
                v.Sq.Add(v.N);
                ig.Add(v.Sq);
                _sl[k] = v;
            }
            var mp = Card(new Color(0, 0, 0, 0.35f), new Color(1, 0.85f, 0.3f, 0.7f), 2, 10, 8, 0, "money");
            mp.style.alignItems = Align.Center;
            _wal = Lbl(24, Gold, true, 6, "wallet");
            _inc = Lbl(12, MoneyGreen, false, 3, "income");
            mp.Add(_wal);
            mp.Add(_inc);
            rv.Add(mp);
            return root;
        }

        void PaintBottom(VisualElement e)
        {
            if (_paintedV == Version)
                return;
            _paintedV = Version;
            var m = Model!;
            Paint(_portrait, C(m.HeroC), C(m.Ring), 5, 46);
            _portLbl.text = m.Short;
            _lvLbl.text = m.Lv.ToString();
            _xp.Set(m.Xp, new Color(0.75f, 0.5f, 1.0f));
            _pts.style.display = m.Pts > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _ptsLbl.text = "+" + m.Pts;
            _pet.style.display = m.Pet ? DisplayStyle.Flex : DisplayStyle.None;
            if (m.Pet)
            {
                _petHp.Set(m.PetHp, new Color(0.85f, 0.6f, 0.3f));
                _petN.text = m.PetNap;
                _petS.text = m.PetSum;
            }
            _hp.Text.text = m.HpText;
            _hp.Set(m.HpFrac, C(m.HpFill));
            _hp.Extra.style.display = m.Shield ? DisplayStyle.Flex : DisplayStyle.None;
            if (m.Shield)
            {
                _hp.Extra.style.left = Length.Percent((float)(Math.Clamp(m.ShieldFrom, 0.0, 1.0) * 100.0));
                _hp.Extra.style.width = Length.Percent((float)(Math.Clamp(m.ShieldLen, 0.0, 1.0) * 100.0));
            }
            _en.Text.text = m.EnText;
            _en.Set(m.EnFrac, EnergyC);
            float pulse = SmuckoDome.Game.Feel.Flashing.Reduced ? 1f : 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 8f);
            for (int k = 0; k < 4; k++)
            {
                var a = m.Abilities[k];
                var v = _ab[k];
                v.Sq.style.visibility = a.Shown ? Visibility.Visible : Visibility.Hidden;
                v.Plus.style.opacity = a.Plus ? pulse : 0f;
                v.Pips.text = a.Shown ? a.Pips : "";
                if (!a.Shown)
                    continue;
                SetIcon(v.Icon, v.Name, a.Icon, a.Name);
                v.Key.text = a.Key;
                v.Ov.style.height = Length.Percent((float)(a.CdFrac * 100.0));
                v.Cd.text = a.CdText;
                v.Cost.text = a.Cost.ToString();
                var bc = C(a.Border);
                Paint(v.Sq, a.Low ? new Color(0.15f, 0.2f, 0.35f) : new Color(bc.r * 0.4f, bc.g * 0.4f, bc.b * 0.4f), a.Lit ? bc : new Color(1, 1, 1, 0.2f), 3, 12);
                v.Icon.style.unityBackgroundImageTintColor = a.Rank == 0 ? new Color(1, 1, 1, 0.35f) : (a.Low ? new Color(0.55f, 0.65f, 1.0f, 0.8f) : Color.white);
                v.Lock.style.display = a.Lock ? DisplayStyle.Flex : DisplayStyle.None;
            }
            for (int k = 0; k < _sl.Length; k++)
            {
                var s = m.Slots[k];
                var v = _sl[k];
                SetIcon(v.Icon, v.Name, s.Key, s.Name);
                v.Cd.text = s.CdText;
                v.N.text = s.Stack;
                v.Ov.style.height = Length.Percent((float)(s.CdFrac * 100.0));
                if (s.Key != "")
                    Paint(v.Sq, C(s.C.Darkened(0.55)), s.PadPick ? Gold : (s.Active ? C(s.C) : new Color(0, 0, 0, 0)), s.PadPick ? 4 : 2, 8);
                else
                    Paint(v.Sq, new Color(0, 0, 0, 0.35f), s.PadPick ? Gold : new Color(1, 1, 1, 0.18f), s.PadPick ? 4 : 2, 8);
            }
            _wal.text = m.Wallet;
            _inc.text = m.Income;
        }

        // ------------------------------------------------------------------ teammates (lunch_ui.gd 480-511, _mates_tick)

        VisualElement MakeMates()
        {
            var root = _matesCol = Col();
            root.style.justifyContent = Justify.Center;
            for (int k = 0; k < 5; k++)
            {
                var row = Gap(Row(0, "mate" + k), 0, 6);
                var cir = Gap(Box(40, 40, new Color(0.5f, 0.5f, 0.5f), new Color(0.1f, 0.1f, 0.1f, 0.8f), 3, 20, "cir"), 6);
                cir.Add(Centred(Lbl(11, Color.white, true, 4, "short")));
                var lb = Box(18, 18, new Color(0.12f, 0.1f, 0.2f), Gold, 2, 9, "lvb");
                At(lb, 40 - 14 - 3, 40 - 14 - 3, 18, 18);
                lb.Add(Centred(Lbl(11, Gold, true, 2, "lv")));
                cir.Add(lb);
                var dot = Box(12, 12, Gold, new Color(0.3f, 0.2f, 0f), 2, 6, "ult");
                At(dot, 40 - 10 - 3, -2 - 3, 12, 12);
                cir.Add(dot);
                cir.Add(Centred(Lbl(18, Color.white, true, 6, "nap")));
                row.Add(cir);
                var cv = Col();
                cv.Add(Gap(Lbl(12, new Color(1, 1, 1, 0.9f), true, 4, "name"), 0, 1));
                var hm = MakeMeter(96, 7, new Color(0, 0, 0, 0.6f), 7, "hp");
                hm.Text.style.display = DisplayStyle.None;
                cv.Add(hm.Root);
                row.Add(cv);
                root.Add(row);
            }
            return root;
        }

        void PaintMates(VisualElement e)
        {
            var mates = Model!.Mates;
            for (int k = 0; k < 5; k++)
            {
                var row = e.Q("mate" + k);
                bool on = k < mates.Count;
                row.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on)
                    continue;
                var q = mates[k];
                var cir = row.Q("cir");
                Paint(cir, C(q.C), C(q.Ring), 3, 20);
                cir.Q<Label>("short").text = q.Short;
                row.Q<Label>("lv").text = q.Lv.ToString();
                cir.Q<Label>("nap").text = q.Nap;
                row.Q("ult").style.display = q.Ult ? DisplayStyle.Flex : DisplayStyle.None;
                row.Q<Label>("name").text = q.Name;
                var f = row.Q("hp").Q("fill");
                f.style.width = Length.Percent((float)(Math.Clamp(q.Hp, 0.0, 1.0) * 100.0));
                f.style.backgroundColor = C(q.Fill);
            }
        }

        // ------------------------------------------------------------------ the minimap (lunch_ui.gd 1864-1919)

        VisualElement MakeMap()
        {
            var mp = _mapCard = Card(new Color(0.08f, 0.07f, 0.12f, 0.9f), new Color(1, 1, 1, 0.3f), 2, 10, 4, 4);
            var c = Ig(new VisualElement { name = "map" });
            c.style.width = LunchHudModel.MAP_PX_W;
            c.style.height = LunchHudModel.MAP_PX_H;
            c.generateVisualContent += DrawMap;
            mp.Add(c);
            return mp;
        }

        int _mapV = -1;

        void PaintMap(VisualElement e)
        {
            if (_mapV == Version)
                return;
            _mapV = Version;
            e.Q("map").MarkDirtyRepaint();
        }

        static void Rect(Painter2D p, Vector2 a, Vector2 b, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(new Vector2(b.x, a.y));
            p.LineTo(b);
            p.LineTo(new Vector2(a.x, b.y));
            p.ClosePath();
            p.Fill();
        }

        static Vector2 V(System.Numerics.Vector2 v) => new Vector2(v.X, v.Y);

        void DrawMap(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            Rect(p, Vector2.zero, new Vector2(LunchHudModel.MAP_PX_W, LunchHudModel.MAP_PX_H), new Color(0.22f, 0.36f, 0.2f));
            for (int t = 0; t < 2; t++)
            {
                float x0 = t == 0 ? -55f : 31f;
                var a = V(LunchHudModel.Mp(x0, -21));
                Rect(p, a, a + new Vector2(24f / 110f * LunchHudModel.MAP_PX_W, LunchHudModel.MAP_PX_H), C(LunchRules.TEAM_COLORS[t], 0.25f));
            }
            Rect(p, V(LunchHudModel.Mp(-31, -6)), V(LunchHudModel.Mp(31, 6)), new Color(0.3f, 0.3f, 0.33f));
            Rect(p, V(LunchHudModel.Mp(-31, -18.5)), V(LunchHudModel.Mp(31, -14)), new Color(0.5f, 0.45f, 0.38f));
            Rect(p, V(LunchHudModel.Mp(-4, -5)), V(LunchHudModel.Mp(4, 5)), new Color(0.75f, 0.66f, 0.45f));
            Circle(p, V(LunchHudModel.Mp(LunchRules.POOL.X, LunchRules.POOL.Y)), 3f, new Color(0.3f, 0.65f, 0.95f));
            var m = Model;
            if (m == null)
                return;
            foreach (var d in m.Map)
            {
                var at = new Vector2(d.X, d.Y);
                switch (d.Kind)
                {
                    case "home":
                    case "tower":
                        Rect(p, at - Vector2.one * d.R, at + Vector2.one * d.R, C(d.C));
                        if (d.Ring is Rgba hr)
                            Outline(p, at - Vector2.one * d.R, at + Vector2.one * d.R, C(hr), d.Kind == "home" ? 1.5f : 1f);
                        break;
                    case "broken":
                        Rect(p, at - new Vector2(2, 8), at + new Vector2(2, 8), C(d.C));
                        break;
                    case "toy":
                        Rect(p, at - Vector2.one * 1.5f, at + Vector2.one * 1.5f, C(d.C));
                        break;
                    case "scout":
                        Ring(p, at, d.R, C(d.C), 1f);
                        break;
                    case "ping":
                        Ring(p, at, d.R, C(d.C), 2f);
                        if (d.Ring is Rgba pc)
                            Circle(p, at, 2.5f, C(pc));
                        break;
                    default:   // kid / me: a ring and the team colour
                        Circle(p, at, d.R, d.Ring is Rgba kr ? C(kr) : Color.black);
                        Circle(p, at, d.Kind == "me" ? 3.2f : 2.6f, C(d.C));
                        break;
                }
            }
        }

        static void Circle(Painter2D p, Vector2 at, float r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.Arc(at, r, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();
        }

        static void Ring(Painter2D p, Vector2 at, float r, Color c, float w)
        {
            p.strokeColor = c;
            p.lineWidth = w;
            p.BeginPath();
            p.Arc(at, r, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
        }

        static void Outline(Painter2D p, Vector2 a, Vector2 b, Color c, float w)
        {
            p.strokeColor = c;
            p.lineWidth = w;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(new Vector2(b.x, a.y));
            p.LineTo(b);
            p.LineTo(new Vector2(a.x, b.y));
            p.ClosePath();
            p.Stroke();
        }

        // ------------------------------------------------------------------ the channel bar, the nap card, the pick (lunch_ui.gd 296-336, 527-553)

        VisualElement MakeChan()
        {
            var root = Ig(new VisualElement());
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.FlexEnd;
            var cp = _chanCard = Card(PANEL_BG, new Color(0.6f, 0.85f, 1.0f, 0.8f), 2, 10, 8, 3, "chan");
            cp.style.flexDirection = FlexDirection.Row;
            cp.style.alignItems = Align.Center;
            cp.Add(Gap(Lbl(13, new Color(0.85f, 0.95f, 1.0f), true, 3, "what"), 8));
            var cm = MakeMeter(160, 12, new Color(0, 0, 0, 0.5f), 9, "bar");
            cm.Text.style.display = DisplayStyle.None;
            cp.Add(cm.Root);
            root.Add(cp);
            return root;
        }

        void PaintChan(VisualElement e)
        {
            e.Q<Label>("what").text = Model!.Chan;
            var f = e.Q("bar").Q("fill");
            f.style.width = Length.Percent((float)(Math.Clamp(Model.ChanFrac, 0.0, 1.0) * 100.0));
            f.style.backgroundColor = EnergyC;
        }

        VisualElement MakeNap()
        {
            var c = _napCard = Card(new Color(0.06f, 0.06f, 0.14f, 0.85f), new Color(0.7f, 0.75f, 1.0f, 0.7f), 2, 14, 16, 6);
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            c.Add(Lbl(34, new Color(0.85f, 0.9f, 1.0f), true, 8, "nap"));
            c.Add(Lbl(15, Gold, true, 4, "wake"));
            return c;
        }

        void PaintNap(VisualElement e)
        {
            e.Q<Label>("nap").text = Model!.Nap;
            var w = e.Q<Label>("wake");
            w.text = Model.Wake;
            w.style.color = Model.WakeLit ? Gold : new Color(0.7f, 0.7f, 0.7f);
        }

        VisualElement MakePickChip()
        {
            var l = Lbl(22, Gold, true, 8, "chip");
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            return l;
        }

        void PaintPickChip(VisualElement e) => ((Label)e).text = Model!.PickChip;

        VisualElement MakeHero()
        {
            var root = Ig(new VisualElement());
            var c = _heroCard = Card(new Color(0.06f, 0.05f, 0.12f, 0.92f), Gold, 3, 14, 14, 10, "card");
            c.Add(Gap(Lbl(24, Gold, true, 6, "head"), 0, 5));
            c.Add(Gap(Lbl(13, new Color(1, 1, 1, 0.75f), true, 3, "sub"), 0, 5));
            for (int k = 0; k < 4; k++)
            {
                var r = Gap(Row(0, "row" + k), 0, 5);
                var ic = Gap(Ig(new VisualElement { name = "icon" }), 8);
                ic.style.width = ic.style.height = 40;
                ic.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                r.Add(ic);
                r.Add(Lbl(14, Color.white, true, 4, "line"));
                c.Add(r);
            }
            root.Add(c);
            return root;
        }

        void PaintHero(VisualElement e)
        {
            var card = Model!.Card!;
            var h = e.Q<Label>("head");
            h.text = card.Name;
            h.style.color = C(card.C);
            e.Q<Label>("sub").text = card.Sub;
            for (int k = 0; k < 4 && k < card.Rows.Count; k++)
            {
                var r = e.Q("row" + k);
                var t = Icon(card.Rows[k].Icon);
                r.Q("icon").style.backgroundImage = t != null ? new StyleBackground(t) : new StyleBackground(StyleKeyword.None);
                r.Q<Label>("line").text = card.Rows[k].Line;
            }
        }

        // ------------------------------------------------------------------ the SNACK SHACK (lunch_ui.gd 747-796, _shop_tick)

        VisualElement MakeShop()
        {
            var s = _shopCard = Card(new Color(0.08f, 0.06f, 0.13f, 0.95f), new Color(1.0f, 0.45f, 0.55f, 0.95f), 3, 16, 14, 10);
            s.pickingMode = PickingMode.Position;
            var hr = Gap(Row(0, "head_row"), 0, 6);
            var head = Lbl(24, new Color(1, 0.8f, 0.85f), true, 6, "head");
            head.text = "SNACK SHACK";
            head.style.flexGrow = 1;
            hr.Add(head);
            hr.Add(Gap(Lbl(22, Gold, true, 6, "wallet"), 10));
            var x = new Button(() => M.Shop.Open = false) { text = " X ", name = "close" };
            x.focusable = false;
            hr.Add(x);
            s.Add(hr);
            var row = Row();
            int lastRow = -1;
            foreach (var cell in M.Shop.Cells)
            {
                if (cell.Row != lastRow)
                {
                    row = Gap(Row(0, "shoprow" + cell.Row), 0, 6);
                    s.Add(row);
                    lastRow = cell.Row;
                }
                string key = cell.Key;
                var c = Gap(Box(70, 92, new Color(1, 1, 1, 0.06f), new Color(1, 1, 1, 0.15f), 2, 10, "cell_" + key), 6);
                c.pickingMode = PickingMode.Position;
                c.RegisterCallback<PointerDownEvent>(ev => { if (ev.button == 0) M.ShopBuy(key); });
                HoverKey(c, "shop:" + key);
                var ic = Ig(new VisualElement { name = "icon" });
                At(ic, 6, 4, 54, 54);
                ic.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                c.Add(ic);
                var nm = Lbl(9, Color.white, true, 3, "name");
                At(nm, 0, 6, 66, 50);
                nm.style.unityTextAlign = TextAnchor.MiddleCenter;
                nm.style.whiteSpace = WhiteSpace.Normal;
                c.Add(nm);
                var pr = Lbl(14, Gold, true, 4, "price");
                At(pr, 0, 92 - 28 - 4, 66, 22);
                pr.style.unityTextAlign = TextAnchor.MiddleCenter;
                c.Add(pr);
                var ok = Lbl(14, MoneyGreen, true, 4, "owned");
                At(ok, 66 - 18, 0, 14, 16);
                c.Add(ok);
                row.Add(c);
            }
            return s;
        }

        void PaintShop(VisualElement e)
        {
            var sh = M.Shop;
            e.Q<Label>("wallet").text = sh.Wallet;
            bool pad = SmuckoDome.Game.Input.InputDevices.UsingPad;
            foreach (var cell in sh.Cells)
            {
                var c = e.Q("cell_" + cell.Key);
                if (c == null)
                    continue;
                var t = Icon(cell.Key);
                c.Q("icon").style.backgroundImage = t != null ? new StyleBackground(t) : new StyleBackground(StyleKeyword.None);
                c.Q<Label>("name").text = t != null ? "" : cell.Name;
                var pr = c.Q<Label>("price");
                pr.text = "$" + cell.Price;
                pr.style.color = cell.Afford ? MoneyGreen : new Color(1, 0.4f, 0.35f);
                c.Q<Label>("owned").text = cell.Owned ? "✓" : "";
                bool hl = pad && sh.Pad < LunchItems.Order.Length && LunchItems.Order[sh.Pad] == cell.Key;
                Paint(c, C(cell.C.Darkened(0.7)), hl ? Gold : (cell.Afford ? C(cell.C) : new Color(1, 1, 1, 0.12f)), hl ? 4 : 2, 10);
            }
        }

        // ------------------------------------------------------------------ the Tab scoreboard (lunch_ui.gd 559-718)

        static readonly (string Head, float W)[] BoardCols = { ("", 44), ("", 150), ("LV", 34), ("K", 34), ("D", 34), ("A", 34), ("", 6 * 30 + 10), ("$", 70) };
        int _boardV = -1;

        VisualElement MakeBoard()
        {
            var root = Ig(new VisualElement());
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            var b = Card(new Color(0.08f, 0.06f, 0.14f, 0.94f), new Color(1, 1, 1, 0.3f), 2, 16, 16, 12, "board");
            root.Add(b);
            for (int t = 0; t < 2; t++)
            {
                var hb = Gap(Row(0, "head" + t), 0, 4);
                var bar = Gap(Box(200, 26, C(LunchRules.TEAM_COLORS[t]), new Color(0, 0, 0, 0.6f), 2, 6), 6);
                var bl = Centred(Lbl(15, Color.white, true, 5));
                bl.text = t == 0 ? "RED" : "BLUE";
                bar.Add(bl);
                hb.Add(bar);
                foreach (var (id, txt) in new[] { ("ko", "KO"), ("tower", "TW"), ("wall", "WL") })
                {
                    var chip = Gap(Box(76, 26, new Color(0, 0, 0, 0.45f), new Color(1, 1, 1, 0.2f), 1, 6, id), 6);
                    var tex = Icon(id);
                    var ic = Ig(new VisualElement());
                    At(ic, 3, 2, 20, 20);
                    ic.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    if (tex != null) ic.style.backgroundImage = new StyleBackground(tex);
                    chip.Add(ic);
                    var tl = Lbl(14, Color.white, true, 4, "v");
                    At(tl, tex != null ? 26 : 4, 0, tex != null ? 44 : 66, 24);
                    tl.style.unityTextAlign = TextAnchor.MiddleCenter;
                    chip.userData = tex != null ? "" : txt + " ";
                    chip.Add(tl);
                    hb.Add(chip);
                }
                b.Add(hb);
                var ch = Gap(Row(), 0, 4);
                foreach (var (head, w) in BoardCols)
                {
                    var l = Gap(Lbl(11, new Color(1, 1, 1, 0.55f), true, 0), 6);
                    l.style.width = w;
                    l.style.unityTextAlign = TextAnchor.MiddleCenter;
                    l.text = head;
                    ch.Add(l);
                }
                b.Add(ch);
                for (int k = 0; k < 6; k++)
                {
                    var row = Gap(Box(0, 30, new Color(1, 1, 1, 0.05f), new Color(0, 0, 0, 0), 0, 8, "row" + t + k), 0, 4);
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Center;
                    var pw = Gap(Ig(new VisualElement()), 6);
                    pw.style.width = BoardCols[0].W;
                    pw.style.height = 30;
                    var port = Box(28, 28, new Color(0.5f, 0.5f, 0.5f), C(LunchRules.TEAM_COLORS[t].Lightened(0.2)), 2, 14, "port");
                    At(port, 8, 1, 28, 28);
                    port.Add(Centred(Lbl(9, Color.white, true, 3, "short")));
                    pw.Add(port);
                    row.Add(pw);
                    string[] names = { "name", "lv", "k", "d", "a" };
                    for (int c = 1; c < 6; c++)
                    {
                        var l = Gap(Lbl(c > 1 ? 14 : 13, Color.white, true, 4, names[c - 1]), 6);
                        l.style.width = BoardCols[c].W;
                        l.style.overflow = Overflow.Hidden;
                        l.style.unityTextAlign = c > 1 ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                        row.Add(l);
                    }
                    var ib = Gap(Row(0, "items"), 6);
                    ib.style.width = BoardCols[6].W;
                    ib.style.justifyContent = Justify.Center;
                    for (int i = 0; i < 6; i++)
                    {
                        var sq = Gap(Box(26, 26, new Color(0, 0, 0, 0.45f), new Color(1, 1, 1, 0.12f), 1, 5, "it" + i), 2);
                        sq.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                        ib.Add(sq);
                    }
                    row.Add(ib);
                    var nw = Lbl(14, Gold, true, 4, "nw");
                    nw.style.width = BoardCols[7].W;
                    nw.style.unityTextAlign = TextAnchor.MiddleRight;
                    row.Add(nw);
                    b.Add(row);
                }
                if (t == 0)
                {
                    var gap = Ig(new VisualElement());
                    gap.style.height = 6;
                    b.Add(gap);
                }
            }
            var gr = Row();
            gr.style.justifyContent = Justify.Center;
            foreach (var g in new[] { "2 TOWERS", ">", "1 WALL", ">", "LUNCH", ">", "BLANKET" })
            {
                if (g == ">")
                {
                    var a = Gap(Lbl(16, new Color(1, 1, 1, 0.6f), true, 0), 8);
                    a.text = "▶";
                    gr.Add(a);
                    continue;
                }
                var chip = Gap(Box(110, 26, new Color(0.2f, 0.17f, 0.3f), new Color(0, 0, 0, 0), 0, 8), 8);
                var cl = Centred(Lbl(13, Gold, true, 0));
                cl.text = g;
                chip.Add(cl);
                gr.Add(chip);
            }
            b.Add(gr);
            return root;
        }

        void PaintBoard(VisualElement e)
        {
            if (_boardV == Version)
                return;
            _boardV = Version;
            var board = Model!.Board;
            for (int t = 0; t < 2; t++)
            {
                var hb = e.Q("head" + t);
                var bt = board[t];
                foreach (var (id, v) in new[] { ("ko", bt.Kos), ("tower", bt.Towers), ("wall", bt.Walls) })
                {
                    var chip = hb.Q(id);
                    chip.Q<Label>("v").text = (chip.userData as string ?? "") + v;
                }
                for (int k = 0; k < 6; k++)
                {
                    var row = e.Q("row" + t + k);
                    bool on = k < bt.Rows.Count;
                    row.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                    if (!on)
                        continue;
                    var r = bt.Rows[k];
                    Paint(row.Q("port"), C(r.C), C(LunchRules.TEAM_COLORS[t].Lightened(0.2)), 2, 14);
                    row.Q<Label>("short").text = r.Short;
                    row.Q<Label>("name").text = r.Name;
                    row.Q<Label>("lv").text = r.Lv.ToString();
                    row.Q<Label>("k").text = r.K.ToString();
                    row.Q<Label>("d").text = r.D.ToString();
                    row.Q<Label>("a").text = r.A.ToString();
                    for (int i = 0; i < 6; i++)
                    {
                        var tex = Icon(r.Items[i]);
                        row.Q("it" + i).style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
                    }
                    row.Q<Label>("nw").text = r.Nw;
                    Paint(row, r.Me ? new Color(1, 1, 1, 0.12f) : new Color(1, 1, 1, 0.04f), r.Me ? Gold : new Color(0, 0, 0, 0), r.Me ? 2 : 0, 8);
                }
            }
        }
    }
}
