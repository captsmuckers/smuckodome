using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SmuckoDome.Game.UI
{
    /// <summary>
    /// P4-S-UI-03, the pure half (no UnityEngine): {token} fill per device. controls.gd:9-37 DEFAULTS as the names
    /// describe() gives them (OS.get_keycode_string for keys, "Left click" / "LB" / "RT" / "L-stick up"...) and
    /// :231-238 text_for; hud.gd:534-539 key_of (the first binding, else the other device's), :541-553 _pair_tokens
    /// ("{kb|pad}": a mode's own pad layout), :564-578 _fill, :309-311 cap_of (short mouse names for key caps) and
    /// :313-326 fill_prompt (tokens become "[cap]" chips). Rebinding (Settings > Controls) is a later card: this is the
    /// default map, which the Unity GameControls also binds.
    /// </summary>
    public static class PromptText
    {
        /// <summary>action -&gt; (keyboard / mouse names, pad names), controls.gd DEFAULTS order.</summary>
        public static readonly Dictionary<string, (string[] Kb, string[] Pad)> Defaults = new Dictionary<string, (string[], string[])>
        {
            ["move_up"] = (new[] { "W", "Up" }, new[] { "L-stick up" }),
            ["move_down"] = (new[] { "S", "Down" }, new[] { "L-stick down" }),
            ["move_left"] = (new[] { "A", "Left" }, new[] { "L-stick left" }),
            ["move_right"] = (new[] { "D", "Right" }, new[] { "L-stick right" }),
            ["jump"] = (new[] { "Space" }, new[] { "A" }),
            ["grab"] = (new[] { "Left click" }, new[] { "RT" }),
            ["slap"] = (new[] { "Right click" }, new[] { "RB" }),
            ["use"] = (new[] { "E" }, new[] { "X" }),
            ["rotate"] = (new[] { "Q" }, new[] { "LT" }),
            ["sprint"] = (new[] { "Shift" }, new[] { "LB" }),
            ["reload"] = (new[] { "R" }, new[] { "X" }),
            ["crouch"] = (new[] { "C", "Ctrl" }, new[] { "B" }),
            ["brake"] = (new string[0], new[] { "LT" }),
            ["vote"] = (new[] { "V" }, new[] { "Y" }),
            ["scores"] = (new[] { "Tab" }, new[] { "Back" }),
            ["zoom_in"] = (new[] { "Wheel up" }, new[] { "D-pad up" }),
            ["zoom_out"] = (new[] { "Wheel down" }, new[] { "D-pad down" }),
            ["look_left"] = (new string[0], new[] { "R-stick left" }),
            ["look_right"] = (new string[0], new[] { "R-stick right" }),
            ["look_up"] = (new string[0], new[] { "R-stick up" }),
            ["look_down"] = (new string[0], new[] { "R-stick down" }),
            ["menu"] = (new[] { "Escape" }, new[] { "Start" }),
            ["chat"] = (new[] { "Enter", "Kp Enter" }, new string[0]),
            ["chat_team"] = (new[] { "Y" }, new string[0]),
            ["voice_ptt"] = (new[] { "T" }, new[] { "D-pad left" }),
            ["bug_report"] = (new[] { "F8" }, new string[0]),
        };

        static readonly string[] Fillable = { "grab", "slap", "use", "jump", "sprint", "vote", "rotate", "brake", "chat", "menu", "scores", "reload", "crouch" };
        static readonly Regex PairRe = new Regex("\\[?\\{(\\w+)\\|(\\w+)\\}\\]?");

        /// <summary>controls.gd:231-238 text_for: "E / Shift" style, keyboard or pad; "-" when unbound.</summary>
        public static string TextFor(string action, bool pad)
        {
            if (!Defaults.TryGetValue(action, out var b))
                return "-";
            var l = pad ? b.Pad : b.Kb;
            return l.Length == 0 ? "-" : string.Join(" / ", l);
        }

        static string First(string t)
        {
            int i = t.IndexOf(" /", StringComparison.Ordinal);
            return i >= 0 ? t.Substring(0, i) : t;
        }

        /// <summary>hud.gd:534-539 key_of.</summary>
        public static string KeyOf(string action, bool pad)
        {
            string t = First(TextFor(action, pad));
            if (t == "-")
                t = First(TextFor(action, !pad));
            return t;
        }

        /// <summary>hud.gd:309-311 cap_of.</summary>
        public static string CapOf(string action, bool pad)
        {
            string t = KeyOf(action, pad);
            switch (t)
            {
                case "Left click": return "LMB";
                case "Right click": return "RMB";
                case "Middle click": return "MMB";
                case "Wheel up": case "Wheel down": return "Wheel";
            }
            return t;
        }

        /// <summary>hud.gd:541-553 _pair_tokens.</summary>
        public static string PairTokens(string text, bool caps, bool pad)
        {
            if (!text.Contains("|"))
                return text;
            foreach (Match m in PairRe.Matches(text))
            {
                string a = pad ? m.Groups[2].Value : m.Groups[1].Value;
                text = text.Replace(m.Value, caps ? "[" + CapOf(a, pad) + "]" : KeyOf(a, pad));
            }
            return text;
        }

        /// <summary>hud.gd:557-561 drive_text.</summary>
        public static string DriveText(bool pad) => pad
            ? GdF("%s/%s gas/brake, left stick steer", First(TextFor("grab", true)), First(TextFor("brake", true)))
            : GdF("%s/%s gas/brake, %s/%s steer", KeyOf("move_up", false), KeyOf("move_down", false), KeyOf("move_left", false), KeyOf("move_right", false));

        static string GdF(string f, params string[] a)
        {
            int i = 0;
            return Regex.Replace(f, "%s", _ => i < a.Length ? a[i++] : "");
        }

        /// <summary>hud.gd:564-578 _fill: tokens become key names in words.</summary>
        public static string Fill(string text, bool pad)
        {
            if (!text.Contains("{"))
                return text;
            text = PairTokens(text, false, pad);
            foreach (var a in Fillable)
                text = text.Replace("{" + a + "}", KeyOf(a, pad));
            text = text.Replace("{talk}", KeyOf("voice_ptt", pad));
            string wasd = KeyOf("move_up", pad) + KeyOf("move_left", pad) + KeyOf("move_down", pad) + KeyOf("move_right", pad);
            text = text.Replace("{move}", pad ? "left stick" : wasd);
            text = text.Replace("{camera}", pad ? "right stick" : "the mouse");
            text = text.Replace("{zoom}", pad ? "the D-pad" : "the mouse wheel");
            text = text.Replace("{choose}", pad ? "the stick" : KeyOf("move_up", pad) + "/" + KeyOf("move_down", pad));
            text = text.Replace("{aim}", pad ? "the stick" : wasd);
            return text.Replace("{drive}", DriveText(pad));
        }

        /// <summary>hud.gd:300-307 drive_chips.</summary>
        public static string DriveChips(bool pad) => pad
            ? GdF("[%s/%s] gas/brake    [L-stick] steer", First(TextFor("grab", true)), First(TextFor("brake", true)))
            : GdF("[%s/%s] gas/brake    [%s/%s] steer", CapOf("move_up", false), CapOf("move_down", false), CapOf("move_left", false), CapOf("move_right", false));

        /// <summary>hud.gd:313-326 fill_prompt: tokens become key caps "[E]".</summary>
        public static string FillPrompt(string text, bool pad)
        {
            if (!text.Contains("{"))
                return text;
            text = PairTokens(text, true, pad);
            foreach (var a in Fillable)
                text = text.Replace("[{" + a + "}]", "{" + a + "}").Replace("{" + a + "}", "[" + CapOf(a, pad) + "]");
            text = text.Replace("[{talk}]", "{talk}").Replace("{talk}", "[" + CapOf("voice_ptt", pad) + "]");
            text = text.Replace("{drive}", DriveChips(pad));
            string ch = pad ? "[L-stick]" : "[" + CapOf("move_up", false) + "/" + CapOf("move_down", false) + "]";
            text = text.Replace("[{choose}]", "{choose}").Replace("{choose}", ch);
            string mv = pad ? "[L-stick]" : "[" + CapOf("move_up", false) + CapOf("move_left", false) + CapOf("move_down", false) + CapOf("move_right", false) + "]";
            foreach (var a in new[] { "aim", "move" })
                text = text.Replace("[{" + a + "}]", "{" + a + "}").Replace("{" + a + "}", mv);
            return Fill(text, pad);
        }

        /// <summary>hud.gd:246-276 fill_chips, as data: parts split on 3+ spaces or " · "; each part's "[key]" caps and the
        /// words between them.</summary>
        public static List<List<(bool Cap, string Text)>> Chips(string text)
        {
            var o = new List<List<(bool, string)>>();
            foreach (var p in Regex.Split(text, "\\s{3,}|\\s+·\\s+"))
            {
                string seg = p.Trim();
                if (seg == "")
                    continue;
                var chip = new List<(bool, string)>();
                int at = 0;
                foreach (Match m in Regex.Matches(seg, "\\[([^\\]]+)\\]"))
                {
                    string before = seg.Substring(at, m.Index - at).Trim();
                    if (before != "")
                        chip.Add((false, before));
                    chip.Add((true, m.Groups[1].Value));
                    at = m.Index + m.Length;
                }
                string rest = seg.Substring(at).Trim();
                if (rest != "")
                    chip.Add((false, rest));
                o.Add(chip);
            }
            return o;
        }
    }
}
