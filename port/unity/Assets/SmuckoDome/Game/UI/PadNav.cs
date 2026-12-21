using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SmuckoDome.Game.UI
{
    /// <summary>One frame of a controller's menu input (Godot's ui_up / ui_down / ui_left / ui_right on the D-pad and the
    /// left stick, ui_accept = A, ui_cancel = B; LB / RB step tabs or filters).</summary>
    public struct PadInput
    {
        public Vector2Int Dir;   // (x right, y down: screen order)
        public bool Accept, Cancel, Lb, Rb;
        public bool Any => Dir != Vector2Int.zero || Accept || Cancel || Lb || Rb;
    }

    /// <summary>
    /// A controller's focus in the UI Toolkit menus, as Godot's Control focus does it for the pause menu, Settings, the
    /// pre-match screen, the vote menu and the shop (controls.gd _menu_pad: the D-pad / stick move the focus, A presses
    /// the focused button, B backs out). The menu that is up is the scope; its buttons that show are the candidates
    /// (focusable = false ones are skipped: Godot's FOCUS_NONE filter chips and shop tabs). A move picks the nearest
    /// button lying wholly past the focused one in that direction (Control::_window_find_focus_neighbor; no wrap). The
    /// focused button wears theme.gd's focus box: a 3 px yellow ring, 3 px outside, radius 14 (drawn as its own element:
    /// the buttons' inline borders would hide a :focus rule). A ScrollView scrolls to the focused button.
    /// </summary>
    public sealed class PadNav
    {
        public readonly VisualElement Ring = new VisualElement { name = "pad_focus" };
        public VisualElement? Scope { get; private set; }
        public VisualElement? Focus { get; private set; }
        /// <summary>The ring shows only while a controller is in use (the mouse has no focus box).</summary>
        public bool ShowRing = true;

        public PadNav()
        {
            Ring.pickingMode = PickingMode.Ignore;
            Ring.style.position = Position.Absolute;
            Ring.style.borderTopWidth = Ring.style.borderBottomWidth = Ring.style.borderLeftWidth = Ring.style.borderRightWidth = 3;
            Ring.style.borderTopColor = Ring.style.borderBottomColor = Ring.style.borderLeftColor = Ring.style.borderRightColor = UiStyle.Yellow;
            Ring.style.borderTopLeftRadius = Ring.style.borderTopRightRadius = Ring.style.borderBottomLeftRadius = Ring.style.borderBottomRightRadius = 14;
            Ring.style.display = DisplayStyle.None;
        }

        /// <summary>Control::_window_find_focus_neighbor: of the rects lying wholly past rects[from] along dir, the one
        /// nearest it (rect to rect); -1 when none does. dir: (x right, y down).</summary>
        public static int Pick(IReadOnlyList<Rect> rects, int from, Vector2Int dir)
        {
            if (from < 0 || from >= rects.Count || dir == Vector2Int.zero)
                return -1;
            var d = new Vector2(dir.x, dir.y).normalized;
            var cur = rects[from];
            float maxd = Mathf.Max(Vector2.Dot(new Vector2(cur.xMin, cur.yMin), d), Vector2.Dot(new Vector2(cur.xMax, cur.yMin), d),
                Vector2.Dot(new Vector2(cur.xMin, cur.yMax), d), Vector2.Dot(new Vector2(cur.xMax, cur.yMax), d));
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < rects.Count; i++)
            {
                if (i == from)
                    continue;
                var c = rects[i];
                float mind = Mathf.Min(Vector2.Dot(new Vector2(c.xMin, c.yMin), d), Vector2.Dot(new Vector2(c.xMax, c.yMin), d),
                    Vector2.Dot(new Vector2(c.xMin, c.yMax), d), Vector2.Dot(new Vector2(c.xMax, c.yMax), d));
                if (mind < maxd - 0.01f)
                    continue;   // (not wholly past the focused one)
                float dx = Mathf.Max(0, Mathf.Max(c.xMin - cur.xMax, cur.xMin - c.xMax));
                float dy = Mathf.Max(0, Mathf.Max(c.yMin - cur.yMax, cur.yMin - c.yMax));
                float dist = dx * dx + dy * dy;
                if (dist < bestD)
                {
                    bestD = dist;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>The buttons of the scope that show and take focus, in tree order.</summary>
        public static List<Button> Candidates(VisualElement scope)
        {
            var o = new List<Button>();
            scope.Query<Button>().ForEach(b =>
            {
                if (Shows(b, scope))
                    o.Add(b);
            });
            return o;
        }

        /// <summary>Shown (no display:none / invisible up to the scope), enabled, focusable.</summary>
        public static bool Shows(VisualElement e, VisualElement scope)
        {
            if (!e.focusable || !e.enabledInHierarchy)
                return false;
            for (var x = e; x != null; x = x.parent)
            {
                if (x.style.display == DisplayStyle.None || x.resolvedStyle.display == DisplayStyle.None || !x.visible)
                    return false;
                if (x == scope)
                    return true;
            }
            return false;
        }

        /// <summary>A menu came up (or the focus is set): this scope, focus on `first` (else the current focus if it
        /// still shows in the scope, else the scope's first button).</summary>
        public void Use(VisualElement? scope, VisualElement? first = null)
        {
            Scope = scope;
            if (scope == null)
            {
                Focus = null;
                return;
            }
            if (first != null && Shows(first, scope))
                Focus = first;
            else if (Focus == null || !Shows(Focus, scope))
            {
                var c = Candidates(scope);
                Focus = c.Count > 0 ? c[0] : null;
            }
            Reveal();
        }

        /// <summary>Focus there (if it shows in the scope).</summary>
        public void Set(VisualElement? e)
        {
            if (Scope != null && e != null && Shows(e, Scope))
            {
                Focus = e;
                Reveal();
            }
        }

        /// <summary>Clears the scope (no menu up).</summary>
        public void Drop()
        {
            Scope = null;
            Focus = null;
            Ring.style.display = DisplayStyle.None;
        }

        /// <summary>D-pad / stick: the neighbour in that direction; true when the focus moved.</summary>
        public bool Move(Vector2Int dir)
        {
            if (Scope == null)
                return false;
            var c = Candidates(Scope);
            if (c.Count == 0)
                return false;
            int at = Focus is Button fb ? c.IndexOf(fb) : -1;
            if (at < 0)
            {
                Focus = c[0];   // (nothing focused: the first one, as the pre-match READY start)
                Reveal();
                return true;
            }
            var rects = c.ConvertAll(b => b.worldBound);
            int n = Pick(rects, at, dir);
            if (n < 0)
                return false;
            Focus = c[n];
            Reveal();
            return true;
        }

        /// <summary>A: presses the focused button (a navigation submit event = the button's click).</summary>
        public bool Submit()
        {
            if (Scope == null || Focus == null || !Shows(Focus, Scope))
                return false;
            using (var e = NavigationSubmitEvent.GetPooled())
            {
                e.target = Focus;
                Focus.SendEvent(e);
            }
            return true;
        }

        bool _reveal;

        /// <summary>A ScrollView holding the new focus scrolls to it (done in Paint, once it is laid out).</summary>
        void Reveal() => _reveal = true;

        void ScrollToFocus()
        {
            if (!_reveal || Focus == null || Focus.panel == null || float.IsNaN(Focus.layout.height) || Focus.layout.height <= 0)
                return;
            _reveal = false;
            for (var p = Focus.parent; p != null && p != Scope?.parent; p = p.parent)
                if (p is ScrollView sv)
                {
                    sv.ScrollTo(Focus);
                    break;
                }
        }

        /// <summary>The ring over the focused button (its parent is the UI root; call each frame).</summary>
        public void Paint()
        {
            ScrollToFocus();
            bool on = ShowRing && Scope != null && Focus != null && Shows(Focus, Scope) && Ring.parent != null;
            Ring.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on)
                return;
            var wb = Focus!.worldBound;
            var tl = Ring.parent!.WorldToLocal(new Vector2(wb.xMin, wb.yMin));
            Ring.style.left = tl.x - 3;
            Ring.style.top = tl.y - 3;
            Ring.style.width = wb.width + 6;
            Ring.style.height = wb.height + 6;
            Ring.BringToFront();
        }

        Vector2Int _stick;

        /// <summary>This frame's pad menu input: the D-pad and the left stick (past 0.5, once per push), A, B, LB, RB.</summary>
        public PadInput Read(Gamepad? g)
        {
            var o = new PadInput();
            if (g == null)
                return o;
            if (g.dpad.up.wasPressedThisFrame) o.Dir = new Vector2Int(0, -1);
            else if (g.dpad.down.wasPressedThisFrame) o.Dir = new Vector2Int(0, 1);
            else if (g.dpad.left.wasPressedThisFrame) o.Dir = new Vector2Int(-1, 0);
            else if (g.dpad.right.wasPressedThisFrame) o.Dir = new Vector2Int(1, 0);
            var s = g.leftStick.ReadValue();
            var sd = Mathf.Abs(s.x) >= Mathf.Abs(s.y)
                ? (s.x > 0.5f ? new Vector2Int(1, 0) : s.x < -0.5f ? new Vector2Int(-1, 0) : Vector2Int.zero)
                : (s.y > 0.5f ? new Vector2Int(0, -1) : s.y < -0.5f ? new Vector2Int(0, 1) : Vector2Int.zero);
            if (sd != _stick && sd != Vector2Int.zero && o.Dir == Vector2Int.zero)
                o.Dir = sd;
            _stick = sd;
            o.Accept = g.buttonSouth.wasPressedThisFrame;
            o.Cancel = g.buttonEast.wasPressedThisFrame;
            o.Lb = g.leftShoulder.wasPressedThisFrame;
            o.Rb = g.rightShoulder.wasPressedThisFrame;
            return o;
        }
    }
}
