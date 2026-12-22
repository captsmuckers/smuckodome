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
    /// :313-326 fill_prompt (tokens become "[cap]" chips). The names come from the bound keys (Input.Bindings = controls.gd:
    /// the defaults or what the player rebound in Settings &gt; Controls), which GameControls also binds.
    /// </summary>
    public static class PromptText
    {
        static readonly string[] Fillable = { "grab", "slap", "use", "jump", "sprint", "vote", "rotate", "brake", "chat", "menu", "scores", "reload", "crouch",
            "kart_gas", "kart_brake", "kart_left", "kart_right", "kart_drift", "kart_item", "kart_rear" };
        static readonly Regex PairRe = new Regex("\\[?\\{(\\w+)\\|(\\w+)\\}\\]?");

        /// <summary>controls.gd:231-238 text_for: "E / Shift" style, keyboard or pad; "-" when unbound.</summary>
        public static string TextFor(string action, bool pad) => SmuckoDome.Game.Input.Bindings.TextFor(action, pad);   // (the bound keys: Settings > Controls)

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

        /// <summary>The same for Kart's own controls.</summary>
        static string KartDrive(bool pad, bool caps)
        {
            string K(string a) => caps ? "[" + CapOf(a, pad) + "]" : KeyOf(a, pad);
            bool stick = pad && SmuckoDome.Game.Input.Bindings.Of("kart_left").Pad is { Length: 1 } l && l[0] == "<Gamepad>/leftStick/left";
            return K("kart_gas") + " gas" + (caps ? "    " : ", ") + K("kart_brake") + " brake" + (caps ? "    " : ", ")
                + (stick ? (caps ? "[L-stick]" : "left stick") : K("kart_left") + (caps ? " " : "/") + K("kart_right")) + " steer";
        }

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
            return text.Replace("{kart_drive}", KartDrive(pad, false)).Replace("{drive}", DriveText(pad));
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
            text = text.Replace("{kart_drive}", KartDrive(pad, true)).Replace("{drive}", DriveChips(pad));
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
