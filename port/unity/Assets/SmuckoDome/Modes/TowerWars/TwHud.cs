using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// P4-TW-25 / 26 (section 7 items #10 / #11, the HUD half), scripts/ui/ltw_hud.gd 1-729 + 1059-1264 + 1334-1433: the
    /// Warcraft 3 style Tower Wars HUD both modes use, painted from the mode's view dictionary (LtwRules.View /
    /// TltwRules.View: the same keys as show_view): the top strip (lives / flamingo bars either side of the clock
    /// medallion, the next pest kind under it, gold / income / pests and the status pill, the help keys and the send feed),
    /// "Next income" and the YARDS board (B folds it), the selected-thing panel (portrait glyph, title, level pips, sub,
    /// stats, a bar), the command card (12 slots on 1-9 0 - =, the send-tier tabs on `, key caps, costs, stock, cooldown
    /// sweeps, locked notes, "SELL?" when a slot wants a second press) and the flash line (the one place on-screen words
    /// are allowed). Mounted through ModeBase.HudPanels. Press(i) follows ltw_hud.gd press: locked slots flash why; a
    /// build slot arms placing (cursor modes); confirm slots arm first; else Command(a).
    /// The slots' and the portrait's pictures: RatIcons. Not here yet: the grid-hotkey layout.
    /// </summary>
    public sealed class TwHud
    {
        // ltw_hud.gd 52-83
        public static readonly Color Ink = Hex(0x2b2340), Panel = new Color(0.13f, 0.11f, 0.2f, 0.9f), Edge = Hex(0x5b4b80), Cream = Hex(0xfff6e0),
            Gold = Hex(0xffd23f), Green = Hex(0x7ee081), Red = Hex(0xff6b6b), Muted = Hex(0xa99fc0), Plum = Hex(0x3d2f5e);
        public const float CELL = 54f, CON_H = 170f, MID_W = 500f;
        public const int CARD_COLS = 6;
        public const int A_BUILD = 16, A_UPGRADE = 32, A_SELL = 33, A_SEND = 48, A_HOA = 64, A_DESELECT = 34, A_ALL = 36, A_PAGE = 80, A_TIER = 112;
        public static readonly string[] KEY_NAMES = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
        static readonly Key[] KEYS = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0, Key.Minus, Key.Equals };
        static readonly Key[] KP = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9, Key.Numpad0 };

        static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f, 1f);

        /// <summary>The view to draw (null / empty: nothing).</summary>
        public Func<GdDict<string, object?>?> View = () => null;
        /// <summary>A card action pressed (ltw_hud.gd command signal: the mode's _cmd_local).</summary>
        public Action<int> Command = _ => { };
        /// <summary>Cursor mode (the mouse is free): build slots arm placing on the lawn instead of acting.</summary>
        public Func<bool> CursorOn = () => false;
        /// <summary>Whether the HUD's keys are live now (not typing, no menu up).</summary>
        public Func<bool> KeysLive = () => true;

        public int Placing = -1, Armed = -1, Focus = -1, Tier = -1;
        double _armedT, _focusT, _flashT;
        public string FlashText = "";
        public bool BoardOpen = true;
        /// <summary>(labs) every flash, every command sent.</summary>
        public readonly List<string> Flashed = new List<string>();
        public readonly List<int> Commands = new List<int>();
        public double FlashAlpha => Math.Clamp(_flashT, 0.0, 1.0);

        static GdDict<string, object?> D(object? o) => o as GdDict<string, object?> ?? new GdDict<string, object?>();
        static IList L(object? o) => o as IList ?? Array.Empty<object>();
        static string Str(object? o) => o switch { null => "", string s => s, double d => GdFormat.Str(d), float f => GdFormat.Str(f), _ => o.ToString() ?? "" };
        static long Num(object? o) => o switch { long l => l, int i => i, double d => (long)d, bool b => b ? 1 : 0, _ => 0 };
        static double Dbl(object? o) => o switch { double d => d, float f => f, long l => l, int i => i, _ => 0.0 };
        static Color Col(object? o, Color dflt) => o is Rgba r ? new Color(r.R, r.G, r.B, r.A) : dflt;

        GdDict<string, object?> V => View() ?? new GdDict<string, object?>();
        GdDict<string, object?> Card => D(V.Get("card", null));
        IList Items => L(Card.Get("items", null));

        /// <summary>ltw_hud.gd 1059-1063 flash: a short "can't" (2.5 s).</summary>
        public void Flash(string text)
        {
            if (text == "")
                return;
            FlashText = text;
            _flashT = 2.5;
            Flashed.Add(text);
        }

        /// <summary>ltw_hud.gd 1377-1412 press: a card slot (a hotkey, a click, a lab).</summary>
        public void Press(int i)
        {
            var items = Items;
            var it = i >= 0 && i < items.Count ? items[i] as GdDict<string, object?> : null;
            Focus = i;
            _focusT = 3.0;
            if (it == null)
                return;
            long stt = Num(it.Get("state", 0L));
            if (stt == 2 || stt == 3)
            {
                Flash(Str(it.Get("why", "")));   // locked / not now: the tooltip says why
                return;
            }
            int a = (int)Num(it.Get("a", 0L));
            if (CursorOn() && a >= A_BUILD && a < A_BUILD + 16)
            {
                if (stt == 1)
                {
                    Flash(Str(it.Get("why", "")));
                    Ui("clunk", 0.6);
                    return;
                }
                if (Placing == a)
                {
                    Placing = -1;
                    return;
                }
                Placing = a;
                if (UsingPad())
                    PadCursor = new Vector2(Screen.width * 0.5f, Screen.height * (1f - 0.42f));
                Ui("click", 0.6);
                return;
            }
            if (Num(it.Get("confirm", false)) != 0 && Armed != i)
            {
                Armed = i;
                _armedT = 2.0;
                return;
            }
            Armed = -1;
            Ui("click", 0.6);
            Commands.Add(a);
            Command(a);
        }

        /// <summary>ltw_hud.gd 781-794 cycle_tier: the next unlocked send tier (A_TIER + t).</summary>
        public void CycleTier()
        {
            var tiers = L(Card.Get("tiers", null));
            if (tiers.Count == 0)
                return;
            int cur = (int)Num(Card.Get("tier", 0L));
            for (int k = 1; k <= tiers.Count; k++)
            {
                int t = (cur + k) % tiers.Count;
                if (Num(D(tiers[t]).Get("state", 0L)) != 2)
                {
                    Commands.Add(A_TIER + t);
                    Command(A_TIER + t);
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ the RTS cursor (ltw_hud.gd 823-949)

        /// <summary>The mode's halves (line_tower_wars.gd _ui_ghost / _ui_place / _ui_pick / _ui_pick_all / unpick): the
        /// ghost's verdict for placing a at a ground point (and its look), the placing order, a pick, a pick-all, a deselect.</summary>
        public Func<int, System.Numerics.Vector3?, (bool Ok, string Why)> Ghost = (a, at) => (false, "");
        public Action<int, System.Numerics.Vector3> Place = (a, at) => { };
        public Action<System.Numerics.Vector3> Pick = at => { }, PickAll = at => { };
        public Action Unpick = () => { };
        public Func<bool> Selected = () => false;
        /// <summary>The last ghost verdict (labs).</summary>
        public (bool Ok, string Why) LastGhost;
        readonly List<VisualElement> _made = new List<VisualElement>();
        double _lastClickT = -9.0;

        /// <summary>ltw_hud.gd 752-757 over_ui: is a screen point (pixels, origin bottom left) over one of our panels?</summary>
        public bool OverUi(Vector2 screen)
        {
            foreach (var e in _made)
            {
                if (e.panel == null || e.resolvedStyle.display == DisplayStyle.None)
                    continue;
                var p = RuntimePanelUtils.ScreenToPanel(e.panel, new Vector2(screen.x, Screen.height - screen.y));
                if (e.worldBound.Contains(p))
                    return true;
            }
            return false;
        }

        /// <summary>ltw_hud.gd 886-907 cancel_place / _cancel (RMB / Esc / the pad's slap): placing off, else deselect.</summary>
        public bool Cancel()
        {
            if (Placing >= 0)
            {
                Placing = -1;
                Ghost(-1, null);
                return true;
            }
            if (Selected())
            {
                Unpick();
                return true;
            }
            return false;
        }

        /// <summary>ltw_hud.gd 909-947 _click, on the lawn (clicks on our panels are UI Toolkit's): placing: the ghost says
        /// yes (Shift keeps placing) or flashes why; else pick there (all = double-click / Ctrl: every one like it).</summary>
        public void ClickWorld(System.Numerics.Vector3? at, bool shift, bool all)
        {
            if (at == null)
                return;
            if (Placing >= 0)
            {
                var g = Ghost(Placing, at);
                LastGhost = g;
                if (!g.Ok)
                {
                    Flash(g.Why != "" ? g.Why : "Can't build there");
                    Ui("clunk", 0.6);
                    return;
                }
                int a = Placing;
                if (!shift)
                {
                    Placing = -1;
                    Ghost(-1, null);
                }
                Place(a, at.Value);
                return;
            }
            if (all)
                PickAll(at.Value);
            else
                Pick(at.Value);
        }

        /// <summary>ltw_hud.gd 823-884 (the mouse half of _cursor_tick, 962-1009 _input): the ghost under the cursor while
        /// placing, LMB on the lawn, RMB / Esc to cancel. ground: the ground point under a screen point.</summary>
        public void CursorTick(Func<Vector2, System.Numerics.Vector3?> ground)
        {
            var m = Mouse.current;
            var kb = Keyboard.current;
            bool pad = UsingPad() && PadCursor.x >= 0f;
            if ((m == null && !pad) || !KeysLive() || V.Count == 0)
                return;
            var sp = pad ? PadCursor : m!.position.ReadValue();
            bool over = OverUi(sp);
            var at = over ? null : ground(sp);
            if (Placing >= 0)
                LastGhost = Ghost(Placing, at);
            HoverCell = HoverTier = -1;
            HoverTip = null;
            if (over)
                HoverUi(sp);
            else if (Placing < 0 && at != null && Ray(sp) is { } ray)
                HoverTip = Hover(at.Value, ray.O, ray.D);
            if (pad || m == null)
                return;   // (the controller's clicks: PadTick)
            if (m.leftButton.wasPressedThisFrame && !over)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                bool dbl = now - _lastClickT < 0.35;
                _lastClickT = now;
                bool shift = kb != null && kb.shiftKey.isPressed, ctrl = kb != null && kb.ctrlKey.isPressed;
                ClickWorld(at, shift, ctrl || dbl);
                BoxDown(sp, over);
            }
            else if (m.leftButton.isPressed)
                BoxMove(sp);
            if (m.leftButton.wasReleasedThisFrame)
                BoxUp(sp);
            if (m.rightButton.wasPressedThisFrame || (kb != null && kb.escapeKey.wasPressedThisFrame))
                Cancel();
        }

        // ---- the WC3 drag box (ltw_hud.gd 970-990): LMB down on the lawn (not placing), 8 px of travel makes it a box,
        // drawn while held; let go: PickBox with the screen rectangle (pixels, origin bottom left).
        public const float BOX_MIN = 8f;
        public Action<Rect> PickBox = r => { };
        Vector2 _boxFrom = new Vector2(-1, -1);
        /// <summary>The box being dragged (screen pixels, origin bottom left), or null.</summary>
        public Rect? DragBox;

        public void BoxDown(Vector2 sp, bool overUi)
        {
            _boxFrom = Placing < 0 && !overUi ? sp : new Vector2(-1, -1);
            DragBox = null;
        }

        public void BoxMove(Vector2 sp)
        {
            if (_boxFrom.x < 0f || (DragBox == null && Vector2.Distance(sp, _boxFrom) <= BOX_MIN))
                return;
            DragBox = Rect.MinMaxRect(Mathf.Min(_boxFrom.x, sp.x), Mathf.Min(_boxFrom.y, sp.y), Mathf.Max(_boxFrom.x, sp.x), Mathf.Max(_boxFrom.y, sp.y));
        }

        /// <summary>LMB up: a box picks what's inside it. True when it did.</summary>
        public bool BoxUp(Vector2 sp)
        {
            BoxMove(sp);
            var b = DragBox;
            DragBox = null;
            _boxFrom = new Vector2(-1, -1);
            if (b == null)
                return false;
            PickBox(b.Value);
            return true;
        }

        VisualElement? _boxEl;

        VisualElement MakeBox()
        {
            var root = Ig(new VisualElement());
            _boxEl = Ig(new VisualElement());
            var st = _boxEl.style;
            st.position = Position.Absolute;
            st.backgroundColor = new Color(0.4f, 1.0f, 0.45f, 0.12f);
            st.borderLeftWidth = st.borderRightWidth = st.borderTopWidth = st.borderBottomWidth = 2;
            var bc = new Color(0.45f, 1.0f, 0.5f);
            st.borderLeftColor = st.borderRightColor = st.borderTopColor = st.borderBottomColor = bc;
            root.Add(_boxEl);
            return root;
        }

        void PaintBox(VisualElement root)
        {
            if (_boxEl == null || DragBox == null || root.panel == null)
                return;
            var b = DragBox.Value;
            var a = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(b.xMin, Screen.height - b.yMax));
            var z = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(b.xMax, Screen.height - b.yMin));
            var o = root.worldBound.position;
            var st = _boxEl.style;
            st.left = a.x - o.x;
            st.top = a.y - o.y;
            st.width = z.x - a.x;
            st.height = z.y - a.y;
        }

        // ------------------------------------------------------------------ the controller (ltw_hud.gd 823-837, 1355-1363, 1415-1430)

        /// <summary>The controller is the last device used (Controls.using_pad): the cursor is PadCursor, not the mouse.</summary>
        public Func<bool> UsingPad = () => SmuckoDome.Game.Input.InputDevices.UsingPad;
        /// <summary>The controller's cursor (screen pixels, origin bottom left); x &lt; 0 until first placed mid-screen.</summary>
        public Vector2 PadCursor = new Vector2(-1, -1);
        /// <summary>The card slot the D-pad is on (-1 none): the ring; {use} presses it.</summary>
        public int PadCur = -1;
        public int PadCurAction = -1;

        /// <summary>The right stick moves the cursor (900 px/s, at least 0.3 of it past a 0.15 tilt), kept 4 px inside.</summary>
        public void PadMove(Vector2 look, double dt, Vector2 screen)
        {
            if (PadCursor.x < 0f)
                PadCursor = screen * 0.5f;
            if (look.magnitude > 0.15f)
                PadCursor += look * (float)(900.0 * dt * Math.Clamp(look.magnitude, 0.3, 1.0));
            PadCursor = new Vector2(Mathf.Clamp(PadCursor.x, 4f, screen.x - 4f), Mathf.Clamp(PadCursor.y, 4f, screen.y - 4f));
        }

        /// <summary>ltw_hud.gd 909-930 _click at the controller's cursor ({grab}): on the card a slot or a send tier (a
        /// locked tier flashes why), else the lawn.</summary>
        public void PadClick(Func<Vector2, System.Numerics.Vector3?> ground)
        {
            var sp = PadCursor;
            if (OverUi(sp))
            {
                var p = new Vector2(sp.x, Screen.height - sp.y);
                for (int i = 0; i < _cells.Count; i++)
                    if (Hit(_cells[i].P, p))
                    {
                        Press(i);
                        return;
                    }
                var tiers = L(Card.Get("tiers", null));
                for (int j = 0; j < _tiers.Count && j < tiers.Count; j++)
                    if (Hit(_tiers[j].P, p))
                    {
                        var t = D(tiers[j]);
                        if (Num(t.Get("state", 0L)) == 2)
                        {
                            Flash(Str(t.Get("why", "")));
                            Ui("clunk", 0.6);
                        }
                        else
                        {
                            Ui("click", 0.6);
                            Commands.Add(A_TIER + j);
                            Command(A_TIER + j);
                        }
                        return;
                    }
                if (MapPointAt(p) is { } mw)
                    LookAt(mw.X, mw.Z);
                return;
            }
            ClickWorld(ground(sp), false, false);
        }

        // ------------------------------------------------------------------ the minimap (ltw_hud.gd 391-398, 795-809, 1636-1676)

        /// <summary>The mode's minimap picture (_map_data), its hover (_ui_map_hover: world x, z) and look-there (a click on
        /// it: look_at_world).</summary>
        public Func<SmuckoDome.Core.TowerWars.TwMap?> MapSrc = () => null;
        public Func<double, double, SmuckoDome.Core.TowerWars.LtwTip?> MapHover = (x, z) => null;
        public Action<double, double> LookAt = (x, z) => { };
        VisualElement? _map;

        /// <summary>ltw_hud.gd 795-809 _map_point: the world (x, z) under a point on the minimap (panel px), or null.</summary>
        public (double X, double Z)? MapPointAt(Vector2 screenTopLeft)
        {
            if (_map == null || _map.panel == null || _map.resolvedStyle.display == DisplayStyle.None)
                return null;
            var p = RuntimePanelUtils.ScreenToPanel(_map.panel, screenTopLeft);
            var r = _map.worldBound;
            if (!r.Contains(p))
                return null;
            return MapLocalToWorld(p - r.position, r.size);
        }

        /// <summary>A point inside a w x h minimap to the world (x, z), by MiniMap._draw's fit; null with no picture.</summary>
        public (double X, double Z)? MapLocalToWorld(Vector2 local, Vector2 size)
        {
            var d = MapSrc();
            if (d == null || size.x <= 0f || size.y <= 0f)
                return null;
            var (s, ox, oy) = d.Fit(size.x, size.y);
            return ((local.x - ox) / s, (local.y - oy) / s);
        }

        VisualElement MakeMap()
        {
            var root = Box(Panel, Edge, 3, 14);
            root.style.paddingLeft = root.style.paddingRight = 8;
            root.style.paddingTop = root.style.paddingBottom = 8;
            _map = new VisualElement { pickingMode = PickingMode.Position };
            _map.style.flexGrow = 1;
            _map.style.overflow = Overflow.Hidden;
            _map.generateVisualContent += DrawMap;
            _map.RegisterCallback<ClickEvent>(e =>
            {
                if (MapLocalToWorld(e.localPosition, _map.contentRect.size) is { } w)
                    LookAt(w.X, w.Z);
            });
            root.Add(_map);
            return root;
        }

        static Color Cc(SmuckoDome.Core.Gd.Rgba c) => new Color(c.R, c.G, c.B, c.A);

        /// <summary>ltw_hud.gd 1639-1676 MiniMap._draw: the backdrop, the rects (with borders), the towers (at least 1.5 px
        /// half size), the dots, you (a dark dot, a white dot, a ring).</summary>
        void DrawMap(MeshGenerationContext mgc)
        {
            var d = MapSrc();
            if (d == null || _map == null)
                return;
            var size = _map.contentRect.size;
            if (size.x <= 0f || size.y <= 0f)
                return;
            var (s, ox, oy) = d.Fit(size.x, size.y);
            var p = mgc.painter2D;
            void Rect(float x, float y, float w, float h, Color fill)
            {
                p.fillColor = fill;
                p.BeginPath();
                p.MoveTo(new Vector2(x, y));
                p.LineTo(new Vector2(x + w, y));
                p.LineTo(new Vector2(x + w, y + h));
                p.LineTo(new Vector2(x, y + h));
                p.ClosePath();
                p.Fill();
            }
            void Circle(Vector2 c, float r, Color col)
            {
                p.fillColor = col;
                p.BeginPath();
                p.Arc(c, r, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }
            Rect(0, 0, size.x, size.y, new Color(0.1f, 0.1f, 0.13f, 0.6f));
            foreach (var r in d.Rects)
            {
                float x = r.X * s + ox, y = r.Z * s + oy, w = r.W * s, h = r.H * s;
                Rect(x, y, w, h, r.Fill.G > r.Fill.R * 1.5f ? new Color(0.36f, 0.33f, 0.31f) : Cc(r.Fill));   // (paving, where Core's table still says lawn)
                if (r.Border is { } b)
                {
                    p.strokeColor = Cc(b);
                    p.lineWidth = 1.5f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, y));
                    p.LineTo(new Vector2(x + w, y));
                    p.LineTo(new Vector2(x + w, y + h));
                    p.LineTo(new Vector2(x, y + h));
                    p.ClosePath();
                    p.Stroke();
                }
            }
            foreach (var t in d.Towers)
            {
                float hs = Mathf.Max(1.5f, (float)(t.S * s * 0.5));
                Rect(t.X * s + ox - hs, t.Z * s + oy - hs, hs * 2f, hs * 2f, Cc(t.C));
            }
            foreach (var dot in d.Dots)
                Circle(new Vector2(dot.X * s + ox, dot.Z * s + oy), (float)dot.R, Cc(dot.C));
            if (d.Me is { } me)
            {
                var m = new Vector2(me.X * s + ox, me.Z * s + oy);
                Circle(m, 5f, Ink);
                Circle(m, 3.6f, Color.white);
                p.strokeColor = new Color(1f, 1f, 1f, 0.9f);
                p.lineWidth = 1.5f;
                p.BeginPath();
                p.Arc(m, 7.5f, 0f, 360f);
                p.Stroke();
            }
        }

        void PaintMap(VisualElement _) => _map?.MarkDirtyRepaint();

        static bool Hit(VisualElement e, Vector2 screenTopLeft, float grow = 0f)
        {
            if (e.panel == null || e.resolvedStyle.display == DisplayStyle.None)
                return false;
            var p = RuntimePanelUtils.ScreenToPanel(e.panel, screenTopLeft);
            var r = e.worldBound;
            return new Rect(r.x - grow, r.y - grow, r.width + 2 * grow, r.height + 2 * grow).Contains(p);
        }

        /// <summary>ltw_hud.gd 1415-1430 step_cursor: the D-pad to the next / previous filled slot.</summary>
        public void StepCursor(int d)
        {
            var items = Items;
            int n = items.Count;
            if (n == 0)
                return;
            int i = PadCur;
            for (int tries = 0; tries < n; tries++)
            {
                i = i >= 0 ? ((i + d) % n + n) % n : (d > 0 ? 0 : n - 1);
                if (items[i] != null)
                    break;
            }
            if (items[i] == null)
                return;
            PadCur = i;
            PadCurAction = (int)Num(D(items[i]).Get("a", 0L));
        }

        /// <summary>Per frame with a controller: the stick moves the cursor, {grab} clicks, {slap} cancels, the D-pad steps
        /// the card, {use} presses it, LB the send tier, L-stick the board (ltw_hud.gd 1355-1363; R-stick recenters in
        /// CursorRig).</summary>
        public void PadTick(double dt, Func<Vector2, System.Numerics.Vector3?> ground)
        {
            var g = Gamepad.current;
            if (g == null || !KeysLive() || V.Count == 0)
                return;
            if (CursorOn() && UsingPad())
            {
                PadMove(g.rightStick.ReadValue(), dt, new Vector2(Screen.width, Screen.height));
                if (g.rightTrigger.wasPressedThisFrame)
                    PadClick(ground);
                if (g.rightShoulder.wasPressedThisFrame)
                    Cancel();
            }
            if (g.leftStickButton.wasPressedThisFrame)
                BoardOpen = !BoardOpen;
            if (g.dpad.left.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame)
                StepCursor(g.dpad.right.wasPressedThisFrame ? 1 : -1);
            if (g.leftShoulder.wasPressedThisFrame && L(Card.Get("tiers", null)).Count > 0)
                CycleTier();
            if (g.buttonWest.wasPressedThisFrame && PadCur >= 0)
                Press(PadCur);
        }

        VisualElement? _vcur;

        /// <summary>ltw_hud.gd 1678-1686 VCursor: the controller's arrow (white, a dark edge).</summary>
        VisualElement MakeVCursor()
        {
            var root = Ig(new VisualElement());
            _vcur = Ig(new VisualElement());
            _vcur.style.position = Position.Absolute;
            _vcur.style.width = 18;
            _vcur.style.height = 27;
            _vcur.generateVisualContent += mgc =>
            {
                var pts = new[] { new Vector2(0, 0), new Vector2(0, 22), new Vector2(6, 17), new Vector2(10, 26), new Vector2(14, 24), new Vector2(10, 15), new Vector2(17, 15) };
                var p = mgc.painter2D;
                p.BeginPath();
                p.MoveTo(pts[0]);
                for (int i = 1; i < pts.Length; i++)
                    p.LineTo(pts[i]);
                p.ClosePath();
                p.fillColor = Color.white;
                p.Fill();
                p.strokeColor = new Color32(0x2b, 0x23, 0x40, 0xff);
                p.lineWidth = 2f;
                p.Stroke();
            };
            root.Add(_vcur);
            return root;
        }

        void PaintVCursor(VisualElement root)
        {
            if (_vcur == null || root.panel == null)
                return;
            var a = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(PadCursor.x, Screen.height - PadCursor.y));
            var o = root.worldBound.position;
            _vcur.style.left = a.x - o.x;
            _vcur.style.top = a.y - o.y;
        }

        // ------------------------------------------------------------------ the tooltip (ltw_hud.gd 1265-1330, S-TIP-01)

        /// <summary>The tooltip box: the title (+ [key]), the cost line, the body lines, the why (red / gold) or the hint
        /// (muted). Near: next to the cursor (the world, placing); else just above the card, right-aligned.</summary>
        public sealed class TipModel
        {
            public string Title = "", Key = "", Cost = "", Why = "";
            public List<string> Lines = new List<string>();
            public bool Gold, Hint, Near;
            public Color? C;
        }

        /// <summary>The mode's world hover (line_tower_wars.gd _ui_hover): a pest near the cursor's ray, else a gadget under
        /// the ground point. (ground point, ray origin, ray direction) -&gt; the tip, or null.</summary>
        public Func<System.Numerics.Vector3, System.Numerics.Vector3, System.Numerics.Vector3, SmuckoDome.Core.TowerWars.LtwTip?> Hover = (a, o, d) => null;
        /// <summary>The camera ray through a screen point (Godot space), or null.</summary>
        public Func<Vector2, (System.Numerics.Vector3 O, System.Numerics.Vector3 D)?> Ray = sp => null;
        /// <summary>What the cursor is over (set each frame by CursorTick; labs / tests may set them).</summary>
        public int HoverCell = -1, HoverTier = -1;
        public SmuckoDome.Core.TowerWars.LtwTip? HoverTip;

        static List<string> Strs(object? o)
        {
            var r = new List<string>();
            foreach (var x in L(o))
                r.Add(Str(x));
            return r;
        }

        /// <summary>ltw_hud.gd 1265-1293 _tip_tick's choice: the armed slot (Press again to sell), the hovered slot (mouse),
        /// the D-pad slot (controller), the slot just pressed (3 s, not while placing); else a hovered send tier; else
        /// placing (the gadget and the ghost's why); else the world hover. Null: no tip.</summary>
        public TipModel? TipNow()
        {
            var items = Items;
            bool pad = UsingPad();
            int i = -1;
            if (Armed >= 0)
                i = Armed;
            else if (HoverCell >= 0 && !pad)
                i = HoverCell;
            else if (PadCur >= 0 && pad)
                i = PadCur;
            else if (_focusT > 0.0 && Placing < 0)
                i = Focus;
            var it = i >= 0 && i < items.Count ? items[i] as GdDict<string, object?> : null;
            if (it != null)
            {
                var d = new TipModel
                {
                    Title = Str(it.Get("name", "")), Key = pad ? "" : KeyName(i), Cost = Str(it.Get("cost_long", it.Get("cost", ""))),
                    Lines = Strs(it.Get("tip", null)), Why = Str(it.Get("why", "")),
                };
                if (i == Armed)
                {
                    d.Why = "Press " + KeyName(i) + " again to sell";
                    d.Gold = true;
                }
                return d;
            }
            var tiers = L(Card.Get("tiers", null));
            if (HoverTier >= 0 && HoverTier < tiers.Count && !pad)
            {
                var t = D(tiers[HoverTier]);
                return new TipModel { Title = Str(t.Get("name", "")), Key = "`", Lines = Strs(t.Get("tip", null)), Why = Str(t.Get("why", "")) };
            }
            if (Placing >= 0)
            {
                TipModel? d = null;
                foreach (var x in items)
                    if (x is GdDict<string, object?> xi && Num(xi.Get("a", 0L)) == Placing)
                        d = new TipModel { Title = Str(xi.Get("name", "")), Cost = Str(xi.Get("cost", "")), Why = LastGhost.Why, Near = true };
                return d;
            }
            if (HoverTip != null)
            {
                var h = HoverTip;
                var d = new TipModel { Title = h.Title, Cost = h.Cost, Lines = new List<string>(h.Lines), Near = true, C = new Color(h.C.R, h.C.G, h.C.B, h.C.A) };
                if (!string.IsNullOrEmpty(h.Hint))
                {
                    d.Why = h.Hint!;
                    d.Hint = true;
                }
                return d;
            }
            return null;
        }

        /// <summary>ltw_hud.gd key_name: the slot's hotkey (the 1-= layout).</summary>
        public static string KeyName(int i) => i >= 0 && i < KEY_NAMES.Length ? KEY_NAMES[i] : "";

        /// <summary>The cursor over the card: which slot / send tier (screen px, origin bottom left).</summary>
        void HoverUi(Vector2 sp)
        {
            HoverCell = HoverTier = -1;
            var p = new Vector2(sp.x, Screen.height - sp.y);
            for (int i = 0; i < _cells.Count; i++)
                if (Hit(_cells[i].P, p))
                    HoverCell = i;
            for (int j = 0; j < _tiers.Count; j++)
                if (Hit(_tiers[j].P, p, 2f))
                    HoverTier = j;
            if (MapPointAt(p) is { } mw)
                HoverTip = MapHover(mw.X, mw.Z);
        }

        VisualElement? _tipBox, _tipRoot;
        Label? _tipTitle, _tipCost, _tipBody, _tipWhy;

        VisualElement MakeTip()
        {
            var root = Ig(new VisualElement());
            _tipRoot = root;
            var b = Box(new Color(0.1f, 0.08f, 0.17f, 0.95f), Gold * 0.7f, 2, 12);
            b.style.position = Position.Absolute;
            b.style.paddingLeft = b.style.paddingRight = 12;
            b.style.paddingTop = b.style.paddingBottom = 8;
            b.style.maxWidth = 380;
            _tipTitle = Lbl(17, Gold, true, 4);
            _tipCost = Lbl(14, new Color(1f, 0.9f, 0.55f), true, 3);
            _tipBody = Lbl(14, Cream, false, 3);
            _tipBody.style.whiteSpace = WhiteSpace.Normal;
            _tipBody.style.minWidth = 260;
            _tipWhy = Lbl(14, Red, true, 3);
            _tipWhy.style.whiteSpace = WhiteSpace.Normal;
            b.Add(_tipTitle);
            b.Add(_tipCost);
            b.Add(_tipBody);
            b.Add(_tipWhy);
            root.Add(b);
            _tipBox = b;
            return root;
        }

        /// <summary>The cursor in screen px (origin bottom left): the controller's or the mouse's.</summary>
        Vector2 CursorPos()
        {
            if (UsingPad() && PadCursor.x >= 0f)
                return PadCursor;
            return Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-1, -1);
        }

        void PaintTip(VisualElement root)
        {
            var d = TipNow();
            Show(_tipBox!, d != null);
            if (d == null || root.panel == null)
                return;
            _tipTitle!.text = d.Title + (d.Key != "" ? "   [" + d.Key + "]" : "");
            _tipTitle.style.color = d.C is Color c ? Color.Lerp(c, Color.white, 0.25f) : Gold;
            _tipCost!.text = d.Cost;
            Show(_tipCost, d.Cost != "");
            _tipBody!.text = string.Join("\n", d.Lines);
            Show(_tipBody, d.Lines.Count > 0);
            _tipWhy!.text = d.Why;
            Show(_tipWhy, d.Why != "");
            _tipWhy.style.color = d.Hint ? Muted : (d.Gold ? Gold : Red);
            // where: next to the cursor (flipped at the edges), or just above the card
            var rs = root.worldBound;
            var tsz = new Vector2(_tipBox!.resolvedStyle.width, _tipBox.resolvedStyle.height);
            if (float.IsNaN(tsz.x)) tsz = Vector2.zero;
            Vector2 pos;
            if (d.Near)
            {
                var cp = CursorPos();
                var sp = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(cp.x, Screen.height - cp.y)) - rs.position;
                pos = sp + new Vector2(22, 18);
                if (pos.x + tsz.x > rs.width - 6) pos.x = sp.x - tsz.x - 14;
                if (pos.y + tsz.y > rs.height - 6) pos.y = sp.y - tsz.y - 10;
            }
            else
            {
                float top = _cardRoot != null && _cardRoot.panel != null ? _cardRoot.worldBound.yMin - rs.yMin : rs.height - 200f;
                pos = new Vector2(rs.width - 10 - tsz.x, top - 34 - tsz.y);
            }
            pos.x = Mathf.Clamp(pos.x, 4f, Mathf.Max(4f, rs.width - tsz.x - 4f));
            pos.y = Mathf.Clamp(pos.y, 4f, Mathf.Max(4f, rs.height - tsz.y - 4f));
            _tipBox.style.left = pos.x;
            _tipBox.style.top = pos.y;
        }

        static void Ui(string ev, double vol)
        {
            if (Application.isBatchMode)
                return;
            SmuckoDome.Game.Audio.AudioSystem.Ui(ev, vol);
        }

        /// <summary>Per frame: timers, and the keys (ltw_hud.gd 1334-1365): B the board, ` the send tier, 1-= the card.</summary>
        public void Tick(double dt)
        {
            _hudClk += dt;
            _focusT -= dt;
            _armedT -= dt;
            _flashT -= dt;
            if (_armedT <= 0.0)
                Armed = -1;
            var kb = Keyboard.current;
            if (kb == null || !KeysLive() || V.Count == 0)
                return;
            if (kb.bKey.wasPressedThisFrame)
                BoardOpen = !BoardOpen;
            if (kb.backquoteKey.wasPressedThisFrame)
                CycleTier();
            if (Items.Count == 0)
                return;   // (spectators keep 1-9 for the camera)
            for (int i = 0; i < KEYS.Length; i++)
                if (kb[KEYS[i]].wasPressedThisFrame || (i < KP.Length && kb[KP[i]].wasPressedThisFrame))
                    Press(i);
        }

        // ------------------------------------------------------------------ builders

        static T Ig<T>(T e) where T : VisualElement { e.pickingMode = PickingMode.Ignore; return e; }

        static VisualElement Box(Color bg, Color border, float bw, float r, string name = "")
        {
            var e = Ig(new VisualElement { name = name });
            var s = e.style;
            s.backgroundColor = bg;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = r;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = bw;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = border;
            return e;
        }

        static void Paint(VisualElement e, Color bg, Color border, float bw)
        {
            var s = e.style;
            s.backgroundColor = bg;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = bw;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = border;
        }

        /// <summary>ltw_hud.gd _lbl: a label with a dark rim (outline) so it reads against the sky.</summary>
        static Label Lbl(int size, Color c, bool bold = true, float outline = 4f, string name = "")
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

        static VisualElement Row(float gap = 0f)
        {
            var e = Ig(new VisualElement());
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = Align.Center;
            return e;
        }

        static void Gap(VisualElement row, float gap)
        {
            for (int i = 1; i < row.childCount; i++)
                row[i].style.marginLeft = gap;
        }

        static void Fill(VisualElement e, float l, float t, float r, float b)
        {
            e.style.position = Position.Absolute;
            e.style.left = l;
            e.style.top = t;
            e.style.right = r;
            e.style.bottom = b;
        }

        static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>The team game's kinds (RatIcons).</summary>
        public bool Team;

        /// <summary>The kind's picture (RatIcons: the game's own models); with none, the kind's colour and the title's first letter.</summary>
        void Glyph(Label g, string kind, Color c, string title)
        {
            Show(g, kind != "");
            var pic = kind == "" ? null : RatIcons.Of(kind, Team);
            RatIcons.Put(g, pic);
            g.text = kind == "" || pic != null ? "" : (title.Length > 0 ? title.Substring(0, 1) : kind.Substring(0, 1).ToUpperInvariant());
            g.style.color = c;
        }

        // ------------------------------------------------------------------ the panels (ltw_hud.gd 260-551 places)

        /// <summary>A panel's Make, remembered for OverUi.</summary>
        Func<VisualElement> Kept(Func<VisualElement> make) => () => { var e = make(); _made.Add(e); return e; };

        public IReadOnlyList<ModeHudPanel> Panels()
        {
            var o = PanelsRaw();
            foreach (var p in o)
                if (p.Id != "tw.flash" && p.Id != "tw.box" && p.Id != "tw.vcur" && p.Id != "tw.tip")
                    p.Make = Kept(p.Make);
            return o;
        }

        IReadOnlyList<ModeHudPanel> PanelsRaw()
        {
            bool On() => V.Count > 0;
            return new List<ModeHudPanel>
            {
                new ModeHudPanel { Id = "tw.lives", At = new HudAnchor(0.5f, 0, 0.5f, 0, -420, 10, -50, 44), Make = MakeLives, Paint = PaintLives, Model = () => V.Get("lives", null), Shown = On },
                new ModeHudPanel { Id = "tw.clock", At = new HudAnchor(0.5f, 0, 0.5f, 0, -120, 4, 120, 74), Make = MakeClock, Paint = PaintClock, Model = () => V.Get("clock", null), Shown = On },
                new ModeHudPanel { Id = "tw.res", At = new HudAnchor(0.5f, 0, 0.5f, 0, 52, 10, 640, 44), Make = MakeRes, Paint = PaintRes, Model = () => V.Get("res", null), Shown = On },
                new ModeHudPanel { Id = "tw.feed", At = new HudAnchor(0, 0, 0, 0, 10, 10, 460, 140), Make = MakeFeed, Paint = PaintFeed, Model = () => V.Get("feed", null), Shown = On },
                new ModeHudPanel { Id = "tw.next", At = new HudAnchor(1, 0, 1, 0, -282, 54, -10, 82), Make = MakeNext, Paint = PaintNext, Model = () => V.Get("next", null),
                    Shown = () => On() && Num(V.Get("next", -1L)) >= 0 },
                new ModeHudPanel { Id = "tw.board", At = new HudAnchor(1, 0, 1, 0, -282, 88, -10, 520), Make = MakeBoard, Paint = PaintBoard, Model = () => V.Get("board", null),
                    Shown = () => On() && D(V.Get("board", null)).Count > 0 },
                new ModeHudPanel { Id = "tw.port", At = new HudAnchor(0.5f, 1, 0.5f, 1, -MID_W * 0.5f, -CON_H - 10, MID_W * 0.5f, -10), Make = MakePort, Paint = PaintPort,
                    Model = () => V.Get("port", null), Shown = () => On() && D(V.Get("port", null)).Count > 0 },
                new ModeHudPanel { Id = "tw.card", At = CardAt(), Make = MakeCard, Paint = PaintCard, Model = () => Card, Shown = () => On() && Items.Count > 0 },
                new ModeHudPanel { Id = "tw.box", At = new HudAnchor(0, 0, 1, 1, 0, 0, 0, 0), Make = MakeBox, Paint = PaintBox, Model = () => DragBox, Shown = () => On() && DragBox != null },
                new ModeHudPanel { Id = "tw.vcur", At = new HudAnchor(0, 0, 1, 1, 0, 0, 0, 0), Make = MakeVCursor, Paint = PaintVCursor, Model = () => PadCursor,
                    Shown = () => On() && CursorOn() && UsingPad() && PadCursor.x >= 0f },
                new ModeHudPanel { Id = "tw.tip", At = new HudAnchor(0, 0, 1, 1, 0, 0, 0, 0), Make = MakeTip, Paint = PaintTip, Model = () => TipNow(), Shown = On },
                new ModeHudPanel { Id = "tw.map", At = new HudAnchor(0, 1, 0, 1, 10, -CON_H - 10, 300, -10), Make = MakeMap, Paint = PaintMap, Model = () => MapSrc(),
                    Shown = () => On() && MapSrc() != null },
                new ModeHudPanel { Id = "tw.flash", At = HudAnchor.Full, Make = MakeFlash, Paint = PaintFlash,
                    Model = () => FlashText, Shown = () => On() && _flashT > 0.0 },
            };
        }

        /// <summary>ltw_hud.gd 552-563 _layout_card (the default 6 x 2 card on 1-=): the card and its header tab.</summary>
        static HudAnchor CardAt()
        {
            int cols = CARD_COLS, rows = 12 / cols;
            // (+ 6: the grid box's 3 px border is inside its width in UI Toolkit; without it the 6th key wrapped to a third
            // row below the screen's edge: playtest 2026-12-17)
            float cw = CELL * cols + 5 * (cols - 1) + 20 + 6, ch = CELL * rows + 5 * (rows - 1) + 16 + 6;
            return new HudAnchor(1, 1, 1, 1, -cw - 10, -ch - 30, -10, -10);
        }

        // ---- lives bars (260-283, _show_top)
        readonly List<(VisualElement Bg, VisualElement Fill, Label L)> _lives = new List<(VisualElement, VisualElement, Label)>();

        VisualElement MakeLives()
        {
            var row = Row();
            row.style.justifyContent = Justify.FlexEnd;
            row.style.flexGrow = 1;
            _lives.Clear();
            for (int i = 0; i < 2; i++)
            {
                var bg = Box(Panel, Edge, 2, 10);
                bg.style.width = 176;
                bg.style.height = 30;
                bg.style.marginLeft = 8;
                var f = Box(Cream, Color.clear, 0, 8);
                Fill(f, 3, 3, 3, 3);
                bg.Add(f);
                var l = Centred(Lbl(15, Color.white, true, 5));
                bg.Add(l);
                row.Add(bg);
                _lives.Add((bg, f, l));
            }
            return row;
        }

        void PaintLives(VisualElement _)
        {
            var lv = L(V.Get("lives", null));
            for (int i = 0; i < _lives.Count; i++)
            {
                var (bg, f, l) = _lives[i];
                Show(bg, i < lv.Count);
                if (i >= lv.Count)
                    continue;
                var b = D(lv[i]);
                double v = Math.Clamp(Dbl(b.Get("v", 0.0)), 0.0, 1.0);
                f.style.right = new Length((float)((1.0 - v) * 100.0), LengthUnit.Percent);
                Show(f, v > 0.01);
                f.style.backgroundColor = Col(b.Get("c", null), Color.white);
                l.text = Str(b.Get("text", ""));
            }
        }

        // ---- the clock medallion (284-296)
        Label? _clock, _clockSub;

        VisualElement MakeClock()
        {
            var root = Ig(new VisualElement());
            var med = Box(Plum, Gold, 3, 40);
            Fill(med, 74, 0, 74, 22);
            _clock = Centred(Lbl(24, Cream, true, 6));
            med.Add(_clock);
            root.Add(med);
            _clockSub = Lbl(14, new Color(1f, 0.93f, 0.75f), true, 5);
            Fill(_clockSub, -200, 50, -200, 0);
            _clockSub.style.unityTextAlign = TextAnchor.MiddleCenter;
            _clockSub.style.whiteSpace = WhiteSpace.NoWrap;
            root.Add(_clockSub);
            return root;
        }

        double _hudClk;
        string _news = "";
        double _newsT;
        /// <summary>What happened, in the small line under the clock for a few seconds (these games have no words across the picture).</summary>
        public void News(string text)
        {
            _news = text;
            _newsT = _hudClk + 4.0;
        }

        void PaintClock(VisualElement _)
        {
            double t = Dbl(V.Get("clock", -1.0));
            if (V.Get("clock", null) is long tl) t = tl;
            _clock!.text = t < 0 ? "" : GdFormat.F("%d:%02d", (long)t / 60, (long)t % 60);
            _clockSub!.text = _newsT > _hudClk ? _news : Str(V.Get("clock_sub", ""));
        }

        // ---- resources + status (297-319)
        readonly List<(Label G, Label L, VisualElement H)> _res = new List<(Label, Label, VisualElement)>();
        VisualElement? _statusPanel;
        Label? _status;

        VisualElement MakeRes()
        {
            var outer = Row();
            var rp = Box(Panel, Edge, 2, 12);
            rp.style.paddingLeft = rp.style.paddingRight = 10;
            rp.style.paddingTop = rp.style.paddingBottom = 3;
            var box = Row();
            rp.Add(box);
            _res.Clear();
            for (int i = 0; i < 3; i++)
            {
                var h = Row();
                var g = Lbl(16, Cream, true, 3);
                g.style.width = 20;
                g.style.unityTextAlign = TextAnchor.MiddleCenter;
                var l = Lbl(18, Cream, true, 4);
                l.style.minWidth = 44;
                l.style.marginLeft = 5;
                h.Add(g);
                h.Add(l);
                h.style.marginRight = 14;
                box.Add(h);
                _res.Add((g, l, h));
            }
            _statusPanel = Box(Hex(0x3bb273), Ink, 2, 9);
            _statusPanel.style.paddingLeft = _statusPanel.style.paddingRight = 8;
            _status = Lbl(14, Color.white, true, 4);
            _statusPanel.Add(_status);
            box.Add(_statusPanel);
            outer.Add(rp);
            return outer;
        }

        void PaintRes(VisualElement _)
        {
            var res = L(V.Get("res", null));
            for (int i = 0; i < _res.Count; i++)
            {
                var (g, l, h) = _res[i];
                Show(h, i < res.Count);
                if (i >= res.Count)
                    continue;
                var r = L(res[i]);
                var c = Col(r.Count > 2 ? r[2] : null, Cream);
                Glyph(g, Str(r[0]), c, Str(r[0]) == "gold" ? "$" : Str(r[0]) == "income" ? "+" : "!");
                l.text = Str(r[1]);
                l.style.color = c;
            }
            var st = L(V.Get("status", null));
            Show(_statusPanel!, st.Count > 0);
            if (st.Count > 0)
            {
                _status!.text = Str(st[0]);
                _statusPanel!.style.backgroundColor = Col(st.Count > 1 ? st[1] : null, Hex(0x3bb273));
            }
        }

        // ---- help keys + the send feed (320-341)
        readonly List<Label> _feed = new List<Label>();
        Label? _boardKey;

        VisualElement MakeFeed()
        {
            var root = Ig(new VisualElement());
            var hk = Row();
            foreach (var (cap, what) in new[] { ("Tab", "Help"), ("B", "Board") })
            {
                var p = Box(Panel, Edge, 2, 9);
                p.style.paddingLeft = p.style.paddingRight = 6;
                p.style.paddingTop = p.style.paddingBottom = 2;
                p.style.marginRight = 6;
                var h = Row();
                var k = Lbl(12, Ink, true, 0);
                Paint(k, Cream, Ink, 1);
                k.style.paddingLeft = k.style.paddingRight = 4;
                k.text = cap;
                if (cap == "B") _boardKey = k;
                var t = Lbl(14, Cream, true, 4);
                t.text = what;
                t.style.marginLeft = 5;
                h.Add(k);
                h.Add(t);
                p.Add(h);
                hk.Add(p);
            }
            root.Add(hk);
            var fd = Ig(new VisualElement());
            fd.style.marginTop = 6;
            _feed.Clear();
            for (int k = 0; k < 4; k++)
            {
                var l = Lbl(14, Color.white, false, 5);
                fd.Add(l);
                _feed.Add(l);
            }
            root.Add(fd);
            return root;
        }

        void PaintFeed(VisualElement _)
        {
            var fd = L(V.Get("feed", null));
            for (int i = 0; i < _feed.Count; i++)
            {
                var l = _feed[i];
                Show(l, i < fd.Count);
                if (i >= fd.Count)
                    continue;
                var r = L(fd[i]);
                l.text = Str(r[0]);
                var c = Col(r.Count > 1 ? r[1] : null, Color.white);
                c.a = 1f - i * 0.2f;
                l.style.color = c;
            }
        }

        // ---- next income + the board (342-390, _show_board)
        Label? _nextLbl, _boardTitle;
        readonly List<Label> _boardCols = new List<Label>();
        readonly List<(VisualElement Row, VisualElement Sw, Label Nm, Label V0, Label V1)> _rows = new List<(VisualElement, VisualElement, Label, Label, Label)>();

        VisualElement MakeNext()
        {
            var p = Box(Panel, Gold * 0.75f, 2, 10);
            p.style.paddingLeft = p.style.paddingRight = 10;
            var h = Row();
            var nl = Lbl(15, new Color(1f, 0.92f, 0.7f), true, 4);
            nl.text = "Next income";
            nl.style.flexGrow = 1;
            _nextLbl = Lbl(16, Gold, true, 4);
            h.Add(nl);
            h.Add(_nextLbl);
            p.Add(h);
            return p;
        }

        void PaintNext(VisualElement _)
        {
            long nx = Num(V.Get("next", -1L));
            _nextLbl!.text = nx < 60 ? GdFormat.F("0:%02d", nx) : GdFormat.F("%d:%02d", nx / 60, nx % 60);
        }

        VisualElement MakeBoard()
        {
            // (the panel's slot is the whole anchor box: the board sits at its top, as tall as its rows, not the box's
            // 432 px; playtest 2026-12-17)
            var slot = Ig(new VisualElement());
            var b = Box(Panel, Edge, 2, 12);
            b.style.paddingLeft = b.style.paddingRight = 8;
            b.style.paddingTop = b.style.paddingBottom = 6;
            b.style.alignSelf = Align.Stretch;
            slot.Add(b);
            var head = Row();
            _boardTitle = Lbl(14, Gold, true, 4);
            _boardTitle.style.flexGrow = 1;
            head.Add(_boardTitle);
            _boardCols.Clear();
            for (int i = 0; i < 2; i++)
            {
                var cl = Lbl(13, Muted, true, 3);
                cl.style.width = 56;
                cl.style.whiteSpace = WhiteSpace.NoWrap;   // ("Income" wrapped to "Incom / e" at 50 px)
                cl.style.unityTextAlign = TextAnchor.MiddleRight;
                head.Add(cl);
                _boardCols.Add(cl);
            }
            b.Add(head);
            _rows.Clear();
            _lost.Clear();
            for (int k = 0; k < 18; k++)   // (Team LTW: 2 team rows + 8 yards a side)
            {
                var row = Row();
                var sw = Box(Cream, Ink, 1, 5);
                sw.style.width = sw.style.height = 10;
                sw.style.marginRight = 4;
                var nm = Lbl(14, Cream, false, 4);
                nm.style.flexGrow = 1;
                nm.style.overflow = Overflow.Hidden;
                nm.style.whiteSpace = WhiteSpace.NoWrap;   // ("RED 65 flamingos" wrapped onto two rows)
                nm.style.textOverflow = TextOverflow.Ellipsis;
                var v0 = Lbl(14, Cream, true, 4);
                v0.style.width = 56;
                v0.style.unityTextAlign = TextAnchor.MiddleRight;
                var v1 = Lbl(14, Cream, true, 4);
                v1.style.width = 56;
                v1.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(sw);
                row.Add(nm);
                // (what it just lost: a small red sign for a few seconds)
                var lost = Lbl(13, Color.white, true, 0);
                lost.style.backgroundColor = new Color(0.7f, 0.1f, 0.1f);
                lost.style.paddingLeft = lost.style.paddingRight = 4;
                lost.style.whiteSpace = WhiteSpace.NoWrap;
                lost.style.flexShrink = 0;
                lost.style.borderTopLeftRadius = lost.style.borderTopRightRadius = lost.style.borderBottomLeftRadius = lost.style.borderBottomRightRadius = 5;
                row.Add(lost);
                _lost.Add(lost);
                row.Add(v0);
                row.Add(v1);
                b.Add(row);
                _rows.Add((row, sw, nm, v0, v1));
            }
            return slot;
        }

        readonly List<Label> _lost = new List<Label>();
        readonly Dictionary<int, (long Lives, long Lost, double Until)> _lostAt = new Dictionary<int, (long, long, double)>();

        /// <summary>The lives (lights) of the board's row k now: fewer than before puts a small "-5" beside its name.</summary>
        public void RowLives(int k, long lives)
        {
            double now = _hudClk;
            if (_lostAt.TryGetValue(k, out var w))
            {
                if (lives < w.Lives)
                    _lostAt[k] = (lives, (now < w.Until ? w.Lost : 0) + w.Lives - lives, now + 4.0);
                else if (lives != w.Lives)
                    _lostAt[k] = (lives, w.Lost, w.Until);
            }
            else
                _lostAt[k] = (lives, 0, 0.0);
        }
        /// <summary>(labs) what row k's sign says ("" none).</summary>
        public string LostSign(int k) => _lostAt.TryGetValue(k, out var w) && w.Lost > 0 && _hudClk < w.Until ? "-" + w.Lost : "";

        void PaintBoard(VisualElement _)
        {
            var b = D(V.Get("board", null));
            _boardTitle!.text = Str(b.Get("title", "")) + (BoardOpen ? "" : "   (B)");
            var cols = L(b.Get("cols", null));
            for (int i = 0; i < 2; i++)
                _boardCols[i].text = i < cols.Count && BoardOpen ? Str(cols[i]) : "";
            var rows = L(b.Get("rows", null));
            for (int k = 0; k < _rows.Count; k++)
            {
                var (row, sw, nm, v0, v1) = _rows[k];
                bool on = BoardOpen && k < rows.Count;
                Show(row, on);
                if (!on)
                    continue;
                _lost[k].text = LostSign(k);
                Show(_lost[k], _lost[k].text != "");
                var r = D(rows[k]);
                var c = Col(r.Get("c", null), Cream);
                bool @out = Num(r.Get("out", false)) != 0, head = Num(r.Get("head", false)) != 0, me = Num(r.Get("me", false)) != 0;
                sw.style.backgroundColor = @out ? new Color(0.4f, 0.4f, 0.45f) : c;
                sw.style.width = sw.style.height = head ? 12 : 10;
                nm.text = (me ? "> " : "") + Str(r.Get("name", ""));
                var nc = @out ? new Color(0.55f, 0.53f, 0.6f) : Color.Lerp(c, Color.white, head ? 0.5f : 0.35f);
                nm.style.color = nc;
                nm.style.unityFontStyleAndWeight = head || me ? FontStyle.Bold : FontStyle.Normal;
                var vals = L(r.Get("v", null));
                var vc = @out ? new Color(0.55f, 0.53f, 0.6f) : (head ? Gold : Cream);
                v0.text = vals.Count > 0 ? Str(vals[0]) : "";
                v1.text = vals.Count > 1 ? Str(vals[1]) : "";
                v0.style.color = v1.style.color = vc;
                row.style.opacity = @out ? 0.75f : 1f;
            }
        }

        // ---- the selected thing (448-528, _show_port)
        VisualElement? _portFrame, _pips, _portBar, _portBarFill;
        VisualElement? _coming;
        public const int ComingMax = 8;
        /// <summary>What's on its way to you, by kind (the mode's client count); shown with your own summary.</summary>
        public Func<IReadOnlyList<(int Kind, int N)>>? Coming;
        Label? _portGlyph, _portTitle, _portSub, _portBarLbl;
        readonly List<(Label K, Label V)> _stats = new List<(Label, Label)>();

        VisualElement MakePort()
        {
            var sp = Box(Panel, Edge, 3, 14);
            sp.style.paddingLeft = sp.style.paddingRight = 12;
            sp.style.paddingTop = sp.style.paddingBottom = 10;
            var sh = Row();
            sh.style.flexGrow = 1;
            _portFrame = Box(Plum, Gold * 0.8f, 3, 14);
            _portFrame.style.width = _portFrame.style.height = 124;
            _portGlyph = Centred(Lbl(64, Cream, true, 6));
            _portFrame.Add(_portGlyph);
            sh.Add(_portFrame);
            var iv = Ig(new VisualElement());
            iv.style.flexGrow = 1;
            iv.style.marginLeft = 14;
            var tr = Row();
            _portTitle = Lbl(20, Gold, true, 5);
            tr.Add(_portTitle);
            _pips = Row();
            _pips.style.marginLeft = 10;
            for (int k = 0; k < 6; k++)
            {
                var pip = Box(Plum, Edge, 2, 5);
                pip.style.paddingLeft = pip.style.paddingRight = 4;
                pip.style.marginRight = 3;
                var pl = Lbl(12, Muted, true, 0);
                pl.text = (k + 1).ToString();
                pip.Add(pl);
                _pips.Add(pip);
            }
            tr.Add(_pips);
            iv.Add(tr);
            _portSub = Lbl(14, new Color(0.85f, 0.82f, 0.95f), false, 4);
            _portSub.style.overflow = Overflow.Hidden;
            _portSub.style.maxHeight = 34;   // (two lines: a long list of what's coming ran over the numbers)
            _portSub.style.flexShrink = 0;
            iv.Add(_portSub);
            var grid = Ig(new VisualElement());
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            _stats.Clear();
            for (int k = 0; k < 8; k++)
            {
                var kl = Lbl(14, Muted, false, 3);
                kl.style.width = 64;
                var vl = Lbl(15, Cream, true, 4);
                vl.style.width = 96;
                grid.Add(kl);
                grid.Add(vl);
                _stats.Add((kl, vl));
            }
            iv.Add(grid);
            var spacer = Ig(new VisualElement());
            spacer.style.flexGrow = 1;
            iv.Add(spacer);
            _portBar = Box(new Color(0, 0, 0, 0.45f), Edge, 2, 8);
            _portBar.style.height = 20;
            _portBarFill = Box(Green, Color.clear, 0, 6);
            Fill(_portBarFill, 2, 2, 2, 2);
            _portBar.Add(_portBarFill);
            _portBarLbl = Centred(Lbl(13, Color.white, true, 4));
            _portBar.Add(_portBarLbl);
            iv.Add(_portBar);
            // what's coming at you: a picture and a number each (no sentence)
            _coming = Row();
            _coming.style.height = 40;
            _coming.style.flexShrink = 0;
            iv.Insert(1, _coming);
            for (int k = 0; k < ComingMax; k++)
            {
                var pic = Ig(new VisualElement());
                pic.style.width = pic.style.height = 40;
                pic.style.marginRight = 2;
                var n = Lbl(13, Cream, true, 5);
                n.style.position = Position.Absolute;
                n.style.right = 0;
                n.style.bottom = -2;
                pic.Add(n);
                _coming.Add(pic);
            }
            sh.Add(iv);
            sp.Add(sh);
            return sp;
        }

        void PaintPort(VisualElement _)
        {
            var p = D(V.Get("port", null));
            var c = Col(p.Get("c", null), Cream);
            string title = Str(p.Get("title", "?"));
            Glyph(_portGlyph!, Str(p.Get("glyph", p.Get("icon", ""))), c, title);
            _portFrame!.style.borderLeftColor = _portFrame.style.borderRightColor = _portFrame.style.borderTopColor = _portFrame.style.borderBottomColor =
                Color.Lerp(Col(p.Get("c", null), Gold), Color.white, 0.1f);
            _portTitle!.text = Str(p.Get("title", ""));
            var next = Str(p.Get("glyph", "")) == "face" ? Coming?.Invoke() : null;
            bool some = next != null && next.Count > 0;
            Show(_coming!, some);
            Show(_portSub!, !some);
            for (int k = 0; some && k < ComingMax; k++)
            {
                var pic = _coming![k];
                Show(pic, k < next!.Count);
                if (k >= next.Count)
                    continue;
                RatIcons.Put(pic, RatIcons.Of("c" + next[k].Kind, Team));
                ((Label)pic[0]).text = next[k].N.ToString();
            }
            _portSub!.text = Str(p.Get("sub", ""));
            var st = L(p.Get("stats", null));
            for (int k = 0; k < _stats.Count; k++)
            {
                var (kl, vl) = _stats[k];
                Show(kl, k < st.Count);
                Show(vl, k < st.Count);
                if (k < st.Count)
                {
                    var r = L(st[k]);
                    kl.text = Str(r[0]);
                    vl.text = Str(r[1]);
                }
            }
            var pips = L(p.Get("pips", null));
            Show(_pips!, pips.Count > 0);
            if (pips.Count > 0)
                for (int k = 0; k < _pips!.childCount; k++)
                {
                    var pip = _pips[k];
                    Show(pip, k < Num(pips[0]));
                    bool lit = k < Num(pips[1]);
                    Paint(pip, lit ? Gold : Plum, lit ? Ink : Edge, 2);
                    ((Label)pip[0]).style.color = lit ? Ink : Muted;
                }
            var bar = L(p.Get("bar", null));
            Show(_portBar!, bar.Count > 0);
            if (bar.Count > 0)
            {
                double f = Math.Clamp(Dbl(bar[0]), 0.0, 1.0);
                _portBarFill!.style.right = new Length((float)((1.0 - f) * 100.0), LengthUnit.Percent);
                Show(_portBarFill, f > 0.01);
                _portBarFill.style.backgroundColor = Col(bar.Count > 2 ? bar[2] : null, Green);
                _portBarLbl!.text = Str(bar[1]);
            }
        }

        // ---- the command card (400-447, 589-636, _show_card)
        sealed class CellView { public VisualElement P = null!, Sweep = null!, Ring = null!; public Label Glyph = null!, Key = null!, Cost = null!, Note = null!, Stock = null!; }
        readonly List<CellView> _cells = new List<CellView>();
        readonly List<(VisualElement P, Label L)> _tiers = new List<(VisualElement, Label)>();
        Label? _cardHead, _cardFoot;
        string _cardTitle = "";

        VisualElement? _cardRoot;

        VisualElement MakeCard()
        {
            var root = Ig(new VisualElement());
            _cardRoot = root;
            // the header tab (title, the send tiers, the pad hint)
            var tab = Box(Plum, Edge, 2, 8);
            tab.style.position = Position.Absolute;
            tab.style.left = 8;
            tab.style.right = 2;
            tab.style.top = 0;
            tab.style.height = 22;
            tab.style.paddingLeft = tab.style.paddingRight = 10;
            var th = Row();
            th.style.flexGrow = 1;
            _cardHead = Lbl(13, Gold, true, 4);
            _cardHead.style.flexGrow = 1;
            _cardHead.style.overflow = Overflow.Hidden;
            th.Add(_cardHead);
            _tiers.Clear();
            for (int j = 0; j < 4; j++)
            {
                var tp = Box(Plum, Edge, 2, 6);
                tp.style.width = 28;
                tp.style.height = 18;
                tp.style.marginLeft = 4;
                var tl = Centred(Lbl(12, Cream, true, 3));
                tp.Add(tl);
                Show(tp, false);
                int jj = j;
                tp.pickingMode = PickingMode.Position;
                tp.RegisterCallback<ClickEvent>(_ => { Commands.Add(A_TIER + jj); Command(A_TIER + jj); });
                th.Add(tp);
                _tiers.Add((tp, tl));
            }
            _cardFoot = Lbl(11, Muted, false, 3);
            _cardFoot.style.marginLeft = 6;
            th.Add(_cardFoot);
            tab.Add(th);
            root.Add(tab);
            // the 6 x 2 grid
            var cp = Box(Panel, Edge, 3, 14);
            cp.style.position = Position.Absolute;
            cp.style.left = 0;
            cp.style.right = 0;
            cp.style.top = 20;
            cp.style.bottom = 0;
            cp.style.paddingLeft = cp.style.paddingRight = 10;
            cp.style.paddingTop = cp.style.paddingBottom = 8;
            var grid = Ig(new VisualElement());
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            _cells.Clear();
            for (int i = 0; i < 12; i++)
            {
                var c = new CellView { P = Box(Plum, Edge, 2, 10) };
                c.P.style.width = c.P.style.height = CELL;
                c.P.style.marginRight = i % CARD_COLS == CARD_COLS - 1 ? 0 : 5;
                c.P.style.marginBottom = i < 12 - CARD_COLS ? 5 : 0;
                c.Glyph = Centred(Lbl(26, Cream, true, 4));
                c.P.Add(c.Glyph);
                c.Sweep = Box(new Color(0, 0, 0, 0.5f), Color.clear, 0, 8);
                Fill(c.Sweep, 2, 2, 2, 0);
                c.P.Add(c.Sweep);
                c.Key = Lbl(12, Ink, true, 0);
                Paint(c.Key, Cream, Ink, 1);
                c.Key.style.position = Position.Absolute;
                c.Key.style.left = -3;
                c.Key.style.top = -3;
                c.Key.style.paddingLeft = c.Key.style.paddingRight = 3;
                c.Key.text = KEY_NAMES[i];
                c.P.Add(c.Key);
                c.Cost = Lbl(13, Gold, true, 3);
                c.Cost.style.position = Position.Absolute;
                c.Cost.style.right = -2;
                c.Cost.style.bottom = -2;
                c.Cost.style.backgroundColor = new Color(0.08f, 0.06f, 0.14f, 0.85f);
                c.Cost.style.paddingLeft = c.Cost.style.paddingRight = 3;
                c.P.Add(c.Cost);
                c.Stock = Lbl(12, Cream, true, 4);
                c.Stock.style.position = Position.Absolute;
                c.Stock.style.right = 2;
                c.Stock.style.top = -2;
                c.P.Add(c.Stock);
                c.Note = Centred(Lbl(11, Color.white, true, 4));
                c.P.Add(c.Note);
                c.Ring = Box(Color.clear, new Color(0.55f, 0.95f, 1.0f), 3, 11);
                Fill(c.Ring, -3, -3, -3, -3);
                Show(c.Ring, false);
                c.P.Add(c.Ring);
                int ii = i;
                c.P.pickingMode = PickingMode.Position;
                c.P.RegisterCallback<ClickEvent>(_ => Press(ii));
                grid.Add(c.P);
                _cells.Add(c);
            }
            cp.Add(grid);
            root.Add(cp);
            return root;
        }

        void PaintCard(VisualElement _)
        {
            var c = Card;
            string title = Str(c.Get("title", ""));
            _cardHead!.text = title;
            bool padOn = UsingPad();
            if (title != _cardTitle)
            {
                _cardTitle = title;
                PadCur = -1;
                PadCurAction = -1;
            }
            _cardFoot!.text = padOn ? "D-pad  " + SmuckoDome.Game.UI.PromptText.KeyOf("use", true) : "";
            var tiers = L(c.Get("tiers", null));
            int on = (int)Num(c.Get("tier", 0L));
            Tier = tiers.Count > 0 ? on : -1;
            for (int j = 0; j < _tiers.Count; j++)
            {
                var (tp, tl) = _tiers[j];
                Show(tp, j < tiers.Count);
                if (j >= tiers.Count)
                    continue;
                var t = D(tiers[j]);
                bool sel = j == on, locked = Num(t.Get("state", 0L)) == 2, isNew = Num(t.Get("new", false)) != 0;
                Paint(tp, sel ? Gold : (locked ? new Color(0.16f, 0.13f, 0.24f) : Plum), sel ? Cream : (isNew ? Gold : Edge), 2);
                tl.text = Str(t.Get("text", ""));
                tl.style.color = sel ? Ink : (locked ? Muted : Cream);
            }
            var items = L(c.Get("items", null));
            for (int i = 0; i < _cells.Count; i++)
            {
                var w = _cells[i];
                var it = i < items.Count ? items[i] as GdDict<string, object?> : null;
                bool empty = it == null;
                Show(w.Key, !empty && !padOn);
                Show(w.Ring, !empty && padOn && i == PadCur);
                Show(w.Cost, !empty);
                if (empty)
                {
                    Paint(w.P, new Color(0.07f, 0.05f, 0.12f, 0.85f), new Color(0.22f, 0.18f, 0.32f), 2);
                    Glyph(w.Glyph, "", Color.white, "");
                    w.Note.text = "";
                    Show(w.Stock, false);
                    Show(w.Sweep, false);
                    continue;
                }
                long stt = Num(it!.Get("state", 0L));
                bool sel = Num(it.Get("sel", false)) != 0 || i == Armed || (Placing >= 0 && Num(it.Get("a", 0L)) == Placing);
                var col = Col(it.Get("c", null), Cream);
                var bg = stt == 0 ? Plum : new Color(0.16f, 0.13f, 0.24f);
                var border = sel ? Gold : (stt == 0 ? col * 0.85f : new Color(0.32f, 0.28f, 0.42f));
                Paint(w.P, bg, border, sel ? 3 : 2);
                Glyph(w.Glyph, Str(it.Get("glyph", it.Get("icon", ""))), col, Str(it.Get("name", "")));
                w.Glyph.style.unityBackgroundImageTintColor = stt == 0 ? Color.white : stt == 1 ? new Color(0.8f, 0.75f, 0.75f) : new Color(0.75f, 0.75f, 0.85f);
                w.Glyph.style.opacity = stt == 0 ? 1f : (stt == 1 ? 0.8f : 0.6f);
                w.Cost.text = Str(it.Get("cost", ""));
                w.Cost.style.color = stt == 1 ? Red : (stt == 0 ? Gold : Muted);
                w.Note.text = stt == 2 ? Str(it.Get("note", "")) : (i == Armed ? "SELL?" : "");
                long st = Num(it.Get("stock", -1L));
                Show(w.Stock, st >= 0);
                w.Stock.text = st.ToString();
                w.Stock.style.color = st == 0 ? Red : Cream;
                double cdf = Math.Clamp(Dbl(it.Get("cd", 0.0)), 0.0, 1.0);
                Show(w.Sweep, cdf > 0.0 && cdf < 1.0);
                w.Sweep.style.bottom = new Length((float)(cdf * 100.0), LengthUnit.Percent);
                w.Key.style.color = stt != 3 ? Ink : new Color(0.55f, 0.5f, 0.62f);
            }
        }

        // ---- the flash line (538-539)
        Label? _flash;

        VisualElement MakeFlash()
        {
            var root = Ig(new VisualElement());
            _flash = Lbl(16, Red, true, 6);
            _flash.style.position = Position.Absolute;
            _flash.style.whiteSpace = WhiteSpace.NoWrap;
            root.Add(_flash);
            return root;
        }

        /// <summary>(labs) where the flash line sits: panel px of its top-left, and whether it follows the cursor.</summary>
        public Vector2 FlashAt;
        public bool FlashOnCursor;

        /// <summary>ltw_hud.gd 1295-1296: a short "can't" next to the cursor (18 right, 30 up), so the reason is where you
        /// were looking. With no cursor (a batch run): over the console, as before.</summary>
        public static Vector2 FlashSpot(Vector2? cursorPanel, Vector2 panelSize) =>
            cursorPanel is { } c ? c + new Vector2(18f, -30f) : new Vector2(panelSize.x * 0.5f - MID_W * 0.5f, panelSize.y - CON_H - 52f);

        void PaintFlash(VisualElement root)
        {
            _flash!.text = FlashText;
            _flash.style.opacity = (float)FlashAlpha;
            Vector2? cp = null;
            var sc = CursorPos();
            if (sc.x >= 0f && root.panel != null)
                cp = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(sc.x, Screen.height - sc.y)) - root.worldBound.position;
            var size = root.worldBound.size;
            FlashOnCursor = cp != null;
            FlashAt = FlashSpot(cp, size);
            _flash.style.left = FlashAt.x;
            _flash.style.top = FlashAt.y;
        }
    }
}
