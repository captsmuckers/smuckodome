using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// Where a mode panel sits, as Godot's Control anchors + offsets (engine-free numbers): anchors 0..1 of the screen,
    /// offsets in reference pixels (1280 x 720) from those anchors. L == R: a fixed width (OR - OL) from the L anchor; L &lt; R:
    /// stretched between them. Same for T / B.
    /// </summary>
    public readonly struct HudAnchor
    {
        public readonly float L, T, R, B, OL, OT, OR, OB;

        public HudAnchor(float l, float t, float r, float b, float ol, float ot, float or_, float ob)
        {
            L = l; T = t; R = r; B = b; OL = ol; OT = ot; OR = or_; OB = ob;
        }

        /// <summary>The whole screen (the panel places its own pieces).</summary>
        public static readonly HudAnchor Full = new HudAnchor(0, 0, 1, 1, 0, 0, 0, 0);
    }

    /// <summary>
    /// One mode HUD panel (a mode's own screen piece: Lunch Wars' ability bar, minimap, shop...). Engine-free data (id,
    /// where, when, the model it draws) plus the UI Toolkit factory and painter. A mode returns them from
    /// <see cref="SmuckoDome.Game.Modes.ModeBase.HudPanels"/>; the client's <see cref="ModePanels"/> (UiRoot) mounts them for
    /// the active mode and unmounts them on a mode change. Modes never reference the App layer.
    /// </summary>
    public sealed class ModeHudPanel
    {
        public string Id = "";
        public HudAnchor At = HudAnchor.Full;
        /// <summary>Builds the element once, at mount.</summary>
        public Func<VisualElement> Make = () => new VisualElement();
        /// <summary>Each frame while shown: refresh the element from the model.</summary>
        public Action<VisualElement>? Paint;
        /// <summary>Shown now (null: always while the HUD is up).</summary>
        public Func<bool>? Shown;
        /// <summary>What the panel shows, as data (tests read it; the painter draws it).</summary>
        public Func<object?>? Model;
        /// <summary>Esc closes this panel while it is shown (a shop, a picker).</summary>
        public Action? Close;
        /// <summary>While shown, Tab belongs to this panel (a scoreboard): the shared how-to-play card stays away.</summary>
        public bool TakesTab;
    }

    /// <summary>
    /// The mode panels' layer in UiRoot: mounts what the active mode's HudPanels() returns, unmounts on a mode change,
    /// shows / paints each per frame while the HUD is up. Built without a panel in batch tests (the elements still exist).
    /// </summary>
    public sealed class ModePanels
    {
        public readonly VisualElement Root = new VisualElement { name = "modepanels" };
        readonly List<(ModeHudPanel P, VisualElement E)> _on = new List<(ModeHudPanel, VisualElement)>();
        object? _for;
        float _w, _h;

        public ModePanels()
        {
            Root.pickingMode = PickingMode.Ignore;
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.right = Root.style.top = Root.style.bottom = 0;
        }

        /// <summary>The mode whose panels are mounted (null: none).</summary>
        public object? For => _for;
        public IReadOnlyList<(ModeHudPanel P, VisualElement E)> Mounted => _on;

        /// <summary>Mount this mode's panels (the same mode again: nothing; another, or none: the old ones go first).</summary>
        public void Mount(SmuckoDome.Game.Modes.ModeBase? mode)
        {
            object? m = mode != null ? mode : null;   // (a destroyed mode is null here)
            if (ReferenceEquals(m, _for))
                return;
            Unmount();
            _for = m;
            _w = _h = 0f;
            if (mode == null)
                return;
            foreach (var p in mode.HudPanels())
            {
                var e = p.Make();
                e.name = e.name == "" || e.name == null ? p.Id : e.name;
                Place(e, p.At);
                e.style.display = DisplayStyle.None;
                Root.Add(e);
                _on.Add((p, e));
            }
        }

        public void Unmount()
        {
            foreach (var (_, e) in _on)
                e.RemoveFromHierarchy();
            _on.Clear();
            _for = null;
        }

        /// <summary>Per frame: each panel shown when the HUD is (on) and it wants to be, then painted.</summary>
        public void Tick(bool on)
        {
            // In a drawn panel: the anchors as pixels of the screen's own size (percent edges don't resolve vertically on
            // the runtime root); a batch test keeps the percent styles.
            var vt = Root.panel?.visualTree;
            if (vt != null && vt.layout.width > 0f && vt.layout.height > 0f && (vt.layout.width != _w || vt.layout.height != _h))
            {
                _w = vt.layout.width;
                _h = vt.layout.height;
                foreach (var (p, e) in _on)
                    PlacePx(e, p.At, _w, _h);
            }
            foreach (var (p, e) in _on)
            {
                bool show = on && (p.Shown?.Invoke() ?? true);
                e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (show)
                    p.Paint?.Invoke(e);
            }
        }

        public bool IsShown(string id)
        {
            foreach (var (p, e) in _on)
                if (p.Id == id)
                    return e.style.display != DisplayStyle.None;
            return false;
        }

        public ModeHudPanel? Panel(string id)
        {
            foreach (var (p, _) in _on)
                if (p.Id == id)
                    return p;
            return null;
        }

        public VisualElement? Element(string id)
        {
            foreach (var (p, e) in _on)
                if (p.Id == id)
                    return e;
            return null;
        }

        /// <summary>Esc: close the last shown panel that closes. True when one did.</summary>
        public bool TryClose()
        {
            for (int i = _on.Count - 1; i >= 0; i--)
                if (_on[i].P.Close != null && _on[i].E.style.display != DisplayStyle.None)
                {
                    _on[i].P.Close!();
                    return true;
                }
            return false;
        }

        /// <summary>A shown panel owns Tab (the shared how-to-play card stays away).</summary>
        public bool TabTaken
        {
            get
            {
                foreach (var (p, e) in _on)
                    if (p.TakesTab && e.style.display != DisplayStyle.None)
                        return true;
                return false;
            }
        }

        /// <summary>The anchors as pixels of a w x h screen.</summary>
        public static void PlacePx(VisualElement e, HudAnchor a, float w, float h)
        {
            var s = e.style;
            float l = a.L * w + a.OL, r = a.R * w + a.OR, t = a.T * h + a.OT, b = a.B * h + a.OB;
            s.position = Position.Absolute;
            s.left = l;
            s.top = t;
            s.width = Mathf.Max(0f, r - l);
            s.height = Mathf.Max(0f, b - t);
            s.right = StyleKeyword.Auto;
            s.bottom = StyleKeyword.Auto;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
        }

        /// <summary>Godot's anchors + offsets as absolute UI Toolkit position: percent edges, pixel margins.</summary>
        public static void Place(VisualElement e, HudAnchor a)
        {
            var s = e.style;
            s.position = Position.Absolute;
            s.left = Length.Percent(a.L * 100f);
            s.marginLeft = a.OL;
            if (a.L == a.R)
                s.width = a.OR - a.OL;
            else
            {
                s.right = Length.Percent((1f - a.R) * 100f);
                s.marginRight = -a.OR;
            }
            s.top = Length.Percent(a.T * 100f);
            s.marginTop = a.OT;
            if (a.T == a.B)
                s.height = a.OB - a.OT;
            else
            {
                s.bottom = Length.Percent((1f - a.B) * 100f);
                s.marginBottom = -a.OB;
            }
        }
    }
}
