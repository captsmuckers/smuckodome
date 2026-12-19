using SmuckoDome.Core.Gd;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// P4-S-UI-00: scripts/ui/theme.gd:1-121, the SmuckoDome look for UI Toolkit (chunky cartoon cards, thick ink outlines,
    /// hard drop shadows). The palette; Box / Pad (theme.gd box / _pad) as inline styles on any VisualElement; Text, Chip,
    /// Button (theme.gd make's Label / _button, paint's colour variants). The shared sheet Resources/UI/Theme.uss carries
    /// the same rules as classes (sd-card, sd-chip, sd-button, sd-label) for screens built from UXML later; runtime-built
    /// screens use these helpers so they look right without it.
    /// </summary>
    public static class UiStyle
    {
        public static readonly Color Ink = Hex("2b2340"), Cream = Hex("fff6e0"), Paper = Hex("fffdf7"), Yellow = Hex("ffd23f"),
            Red = Hex("ef476f"), Green = Hex("3bb273"), Orange = Hex("ff8c42"), Blue = Hex("4d9de0"), Muted = Hex("7a6f8f");

        public static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out var c) ? c : Color.magenta;

        public static Color Named(string n) => n switch
        {
            "red" => Red, "yellow" => Yellow, "green" => Green, "orange" => Orange, "blue" => Blue, "paper" => Paper,
            "cream" => Cream, "muted" => Muted, _ => Ink,
        };

        public static Color Of(Rgba c) => new Color(c.R, c.G, c.B, c.A);

        static StyleSheet? _sheet;
        /// <summary>Resources/UI/Theme.uss (null when the build has none).</summary>
        public static StyleSheet? Sheet => _sheet ??= Resources.Load<StyleSheet>("UI/Theme");

        /// <summary>theme.gd box(bg, radius, border, shadow, border_color): the shadow is a darker bottom border (UI
        /// Toolkit has no box shadow).</summary>
        public static T Box<T>(T e, Color bg, float radius = 14, float border = 3, float shadow = 5, Color? borderColor = null) where T : VisualElement
        {
            var s = e.style;
            s.backgroundColor = bg;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = radius;
            var bc = borderColor ?? Ink;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = border;
            s.borderBottomWidth = border + shadow;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = bc;
            s.borderBottomColor = shadow > 0 ? new Color(Ink.r, Ink.g, Ink.b, 0.9f) : bc;
            return e;
        }

        /// <summary>theme.gd _pad(h, v).</summary>
        public static T Pad<T>(T e, float h, float v) where T : VisualElement
        {
            e.style.paddingLeft = e.style.paddingRight = h;
            e.style.paddingTop = e.style.paddingBottom = v;
            return e;
        }

        public static Label Text(string text, int size = 18, Color? color = null, bool bold = true, string name = "")
        {
            var l = new Label(text) { name = name };
            l.style.fontSize = size;
            l.style.color = color ?? Ink;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.AddToClassList("sd-label");
            return l;
        }

        /// <summary>prematch_hud.gd _chip: a rounded tag.</summary>
        public static VisualElement Chip(string text, Color bg, Color fg, int size = 16, string name = "")
        {
            var c = Pad(Box(new VisualElement { name = name }, bg, 10, 0, 0), 10, 3);
            c.AddToClassList("sd-chip");
            c.Add(Text(text, size, fg));
            return c;
        }

        /// <summary>theme.gd _button / paint: the chunky button in a colour.</summary>
        public static Button Btn(string text, Color bg, Color fg, System.Action? click = null, int size = 18, string name = "")
        {
            var b = new Button(click) { text = text, name = name };
            Pad(Box(b, bg, 12, 3, 5), 18, 8);
            b.style.color = fg;
            b.style.fontSize = size;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.AddToClassList("sd-button");
            return b;
        }

        /// <summary>prematch_hud.gd _panel / hud.gd panels: a card.</summary>
        public static VisualElement Card(Color bg, float pad = 12, float border = 3, string name = "")
        {
            var c = Pad(Box(new VisualElement { name = name }, bg, 14, border, 5), pad, pad);
            c.AddToClassList("sd-card");
            return c;
        }

        public static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        public static bool Shown(VisualElement e) => e.style.display != DisplayStyle.None;
    }
}
