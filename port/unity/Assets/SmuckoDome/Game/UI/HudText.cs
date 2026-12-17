using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// Section 7 item #2: a mode's HUD text as a rimmed UI Toolkit label (the HudScreen look: bold, a dark outline and a
    /// drop shadow, so it reads against the sky) instead of default-skin IMGUI. One ModeHudPanel a line (or a block of
    /// lines): its place as Godot anchors + offsets on the 1280 x 720 reference, its text / colour / visibility from the
    /// mode each frame. A mode's HudPanels() returns these.
    /// </summary>
    public static class HudText
    {
        public static readonly Color Rim = new Color(0.17f, 0.14f, 0.25f, 0.92f);

        /// <summary>A rimmed label (size px, bold, the ink outline and shadow), picking ignored.</summary>
        public static Label Rimmed(int size, Color color, TextAnchor align = TextAnchor.UpperLeft, string name = "")
        {
            var l = new Label("") { name = name, pickingMode = PickingMode.Ignore };
            var s = l.style;
            s.fontSize = size;
            s.color = color;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.unityTextAlign = align;
            s.whiteSpace = WhiteSpace.NoWrap;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.unityTextOutlineWidth = Mathf.Clamp(size * 0.08f, 1f, 2.5f);
            s.unityTextOutlineColor = Rim;
            s.textShadow = new TextShadow { offset = new Vector2(0, 2), blurRadius = 3, color = new Color(0, 0, 0, 0.85f) };
            s.flexGrow = 1;
            return l;
        }

        /// <summary>One text panel: id, where (anchors + offsets), the text each frame, the size, the colour each frame
        /// (null: cream), the alignment, shown (null: always while the HUD is up; an empty text hides it too).</summary>
        public static ModeHudPanel Line(string id, HudAnchor at, Func<string> text, int size, Func<Color>? color = null,
            TextAnchor align = TextAnchor.UpperLeft, Func<bool>? shown = null)
        {
            return new ModeHudPanel
            {
                Id = id,
                At = at,
                Make = () =>
                {
                    var root = new VisualElement { pickingMode = PickingMode.Ignore };
                    root.Add(Rimmed(size, color?.Invoke() ?? UiStyle.Cream, align, "text"));
                    return root;
                },
                Paint = e =>
                {
                    var l = e.Q<Label>("text");
                    if (l == null)
                        return;
                    l.text = text();
                    if (color != null)
                        l.style.color = color();
                },
                Model = text,
                Shown = () => (shown?.Invoke() ?? true) && text() != "",
            };
        }

        /// <summary>A line centred on x = the screen's middle + dx, at y (top), w wide.</summary>
        public static HudAnchor TopMid(float dx, float y, float w, float h = 30) => new HudAnchor(0.5f, 0, 0.5f, 0, dx - w * 0.5f, y, dx + w * 0.5f, y + h);

        /// <summary>From the top-left / top-right / bottom-left / bottom-right corners (x, y inward; w x h).</summary>
        public static HudAnchor TopLeft(float x, float y, float w, float h) => new HudAnchor(0, 0, 0, 0, x, y, x + w, y + h);
        public static HudAnchor TopRight(float x, float y, float w, float h) => new HudAnchor(1, 0, 1, 0, -x - w, y, -x, y + h);
        public static HudAnchor BottomLeft(float x, float y, float w, float h) => new HudAnchor(0, 1, 0, 1, x, -y - h, x + w, -y);
        public static HudAnchor BottomRight(float x, float y, float w, float h) => new HudAnchor(1, 1, 1, 1, -x - w, -y - h, -x, -y);
    }
}
