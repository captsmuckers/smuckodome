using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using UnityEngine;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// S-UI-HUD: scripts/ui/hud.gd:735-768 set_hud + 843-859 _set_bars, the mode's top bar every peer draws from the 5 Hz
    /// hud() packet (GameSession.LastHud): the title, the clock (m:ss, none when -1), the lines, the center text, the
    /// corner chips and up to two bars ({"text", "v" 0..1, "c" [r, g, b, a]}; bar 0 fills from the right, bar 1 from the
    /// left). <see cref="Describe"/> is what is shown, as data (tests); <see cref="Draw"/> is the placeholder look
    /// (TODO-L2: hud.gd's panels and fonts). Mode keys a mode draws itself (paintball's "pb") stay in HudData.Extra.
    /// </summary>
    public static class ModeHudView
    {
        public sealed class Bar
        {
            public string Text = "";
            public double V;
            public Rgba C = new Rgba(1, 1, 1);
        }

        public sealed class Shown
        {
            public string Title = "", Clock = "", Lines = "", Center = "", Chips = "";
            public List<Bar> Bars = new List<Bar>();
        }

        /// <summary>"ROUND 1  ·  3" is only "3": the round has just been announced in big letters, and the two lay on top of each other.</summary>
        public static string Count(string center)
        {
            int i = center.LastIndexOf("  ·  ", StringComparison.Ordinal);
            return i >= 0 && long.TryParse(center.Substring(i + 5), out _) ? center.Substring(i + 5) : center;
        }

        static double Num(object? o) => o == null ? 0.0 : Convert.ToDouble(o);

        /// <summary>hud.gd set_hud: the texts and bars a HUD dictionary shows.</summary>
        public static Shown Describe(HudData? h)
        {
            var s = new Shown();
            if (h == null)
                return s;
            s.Title = h.Title;
            s.Clock = h.Timer < 0 ? "" : GdFormat.F("%d:%02d", (long)h.Timer / 60, (long)h.Timer % 60);
            s.Lines = string.Join("\n", h.Lines);
            s.Center = Count(h.Center);
            if (h.Extra.TryGetValue("chips", out var ch) && ch != null)
                s.Chips = ch is System.Collections.IEnumerable e && !(ch is string) ? JoinAll(e) : ch.ToString()!;
            if (h.Extra.TryGetValue("bars", out var bv) && bv is System.Collections.IList bl)
                foreach (var o in bl)
                {
                    if (!(o is GdDict<string, object?> d))
                        continue;
                    var b = new Bar { Text = d.TryGetValue("text", out var t) ? t?.ToString() ?? "" : "", V = GdMath.Clamp(Num(d.TryGetValue("v", out var v) ? v : 0.0), 0.0, 1.0) };
                    if (d.TryGetValue("c", out var c) && c is System.Collections.IList cl && cl.Count >= 3)
                        b.C = new Rgba((float)Num(cl[0]), (float)Num(cl[1]), (float)Num(cl[2]), cl.Count > 3 ? (float)Num(cl[3]) : 1f);
                    s.Bars.Add(b);
                }
            return s;
        }

        static string JoinAll(System.Collections.IEnumerable e)
        {
            var l = new List<string>();
            foreach (var x in e) l.Add(x?.ToString() ?? "");
            return string.Join("  ·  ", l);
        }

        static GUIStyle? _t, _c;

        /// <summary>The placeholder look (IMGUI), called from the client's OnGUI.</summary>
        public static void Draw(HudData? h)
        {
            if (h == null)
                return;
            var s = Describe(h);
            _t ??= new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
            _c ??= new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float w = Screen.width;
            GUI.Label(new Rect(0, 8, w, 28), s.Title, _t);
            if (s.Clock != "")
                GUI.Label(new Rect(0, 34, w, 28), s.Clock, _t);
            if (s.Chips != "")
                GUI.Label(new Rect(14, 12, w * 0.4f, 24), s.Chips);
            if (s.Lines != "")
                GUI.Label(new Rect(14, s.Chips != "" ? 52 : 12, w * 0.45f, 200), s.Lines);
            if (s.Center != "")
                GUI.Label(new Rect(0, Screen.height * 0.3f, w, 80), s.Center, _c);
            for (int i = 0; i < s.Bars.Count && i < 2; i++)
            {
                var b = s.Bars[i];
                var r = new Rect(i == 0 ? w * 0.5f - 330 : w * 0.5f + 70, 66, 260, 18);
                GUI.color = new Color(0, 0, 0, 0.5f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = new Color(b.C.R, b.C.G, b.C.B, b.C.A);
                float fw = r.width * (float)b.V;
                GUI.DrawTexture(i == 0 ? new Rect(r.xMax - fw, r.y, fw, r.height) : new Rect(r.x, r.y, fw, r.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(r, b.Text);
            }
        }
    }
}
