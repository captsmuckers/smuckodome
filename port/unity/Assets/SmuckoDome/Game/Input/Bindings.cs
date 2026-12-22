using System;
using System.Collections.Generic;

namespace SmuckoDome.Game.Input
{
    /// <summary>
    /// scripts/controls.gd: the rebindable input map. Each action (Godot's names) has its keyboard / mouse bindings and its
    /// controller bindings; the player rebinds one action at a time (Settings &gt; Controls: one binding replaces that
    /// column's list, as controls.gd rebind does), resets all, and the choices are kept (Godot: user://settings.cfg
    /// [controls] "action.kb" / "action.pad" lists + "scheme"; here the same keys through Load / Save, PlayerPrefs in the
    /// game). Codes are Input System binding paths ("&lt;Keyboard&gt;/e", "&lt;Mouse&gt;/leftButton", "&lt;Gamepad&gt;/rightTrigger",
    /// "&lt;Gamepad&gt;/leftStick/up"); Describe names them as controls.gd describe() does ("E", "Left click", "RT",
    /// "L-stick up"), so the prompts, key_of and the HUD's key chips read the bound keys. GameControls binds from here.
    /// No UnityEngine (the pure half, like PromptText).
    /// </summary>
    public static class Bindings
    {
        public sealed class Def
        {
            public string Label = "";
            public string[] Kb = Array.Empty<string>(), Pad = Array.Empty<string>();
        }

        static Def D(string label, string[] kb, string[] pad) => new Def { Label = label, Kb = kb, Pad = pad };
        static string[] K(params string[] k) => k;

        /// <summary>controls.gd:9-36 DEFAULTS (the same keys and buttons, as Input System paths).</summary>
        public static readonly Dictionary<string, Def> Defaults = new Dictionary<string, Def>
        {
            ["move_up"] = D("Move forward", K("<Keyboard>/w", "<Keyboard>/upArrow"), K("<Gamepad>/leftStick/up")),
            ["move_down"] = D("Move back", K("<Keyboard>/s", "<Keyboard>/downArrow"), K("<Gamepad>/leftStick/down")),
            ["move_left"] = D("Move left", K("<Keyboard>/a", "<Keyboard>/leftArrow"), K("<Gamepad>/leftStick/left")),
            ["move_right"] = D("Move right", K("<Keyboard>/d", "<Keyboard>/rightArrow"), K("<Gamepad>/leftStick/right")),
            ["jump"] = D("Jump / boost", K("<Keyboard>/space"), K("<Gamepad>/buttonSouth")),
            ["grab"] = D("Grab (tap: pick up / place, hold: hang on) / paddle", K("<Mouse>/leftButton"), K("<Gamepad>/rightTrigger")),
            ["slap"] = D("Slap / throw (hold to throw further) / ram", K("<Mouse>/rightButton"), K("<Gamepad>/rightShoulder")),
            ["use"] = D("Interact (get in / out, tape...)", K("<Keyboard>/e"), K("<Gamepad>/buttonWest")),
            ["rotate"] = D("Turn what you carry", K("<Keyboard>/q"), K("<Gamepad>/leftTrigger")),
            ["sprint"] = D("Sprint", K("<Keyboard>/shift"), K("<Gamepad>/leftShoulder")),
            ["reload"] = D("Reload (shooters; pad: shares X with Interact)", K("<Keyboard>/r"), K("<Gamepad>/buttonWest")),
            ["crouch"] = D("Crouch / slide (paintball)", K("<Keyboard>/c", "<Keyboard>/ctrl"), K("<Gamepad>/buttonEast")),
            ["brake"] = D("Brake / reverse (driving)", K(), K("<Gamepad>/leftTrigger")),
            ["vote"] = D("Vote for the next game (the yard)", K("<Keyboard>/v"), K("<Gamepad>/buttonNorth")),
            ["scores"] = D("How to play / scores (hold)", K("<Keyboard>/tab"), K("<Gamepad>/select")),
            ["zoom_in"] = D("Camera zoom in", K("<Mouse>/scroll/up"), K("<Gamepad>/dpad/up")),
            ["zoom_out"] = D("Camera zoom out", K("<Mouse>/scroll/down"), K("<Gamepad>/dpad/down")),
            ["look_left"] = D("Look left", K(), K("<Gamepad>/rightStick/left")),
            ["look_right"] = D("Look right", K(), K("<Gamepad>/rightStick/right")),
            ["look_up"] = D("Look up", K(), K("<Gamepad>/rightStick/up")),
            ["look_down"] = D("Look down", K(), K("<Gamepad>/rightStick/down")),
            ["menu"] = D("Pause menu", K("<Keyboard>/escape"), K("<Gamepad>/start")),
            ["chat"] = D("Text chat (Tab: All / Team)", K("<Keyboard>/enter", "<Keyboard>/numpadEnter"), K()),
            ["chat_team"] = D("Team chat", K("<Keyboard>/y"), K()),
            ["voice_ptt"] = D("Push to talk (voice)", K("<Keyboard>/t"), K("<Gamepad>/dpad/left")),
            ["bug_report"] = D("Report a bug", K("<Keyboard>/f8"), K()),
            // Kart's own (2026-12-21, the owner: "left stick steer, LT items, RT drift, A to accelerate")
            ["kart_gas"] = D("Kart: accelerate", K("<Keyboard>/w", "<Keyboard>/upArrow", "<Mouse>/leftButton"), K("<Gamepad>/buttonSouth")),
            ["kart_brake"] = D("Kart: brake / reverse", K("<Keyboard>/s", "<Keyboard>/downArrow"), K("<Gamepad>/buttonEast")),
            ["kart_left"] = D("Kart: steer left", K("<Keyboard>/a", "<Keyboard>/leftArrow"), K("<Gamepad>/leftStick/left")),
            ["kart_right"] = D("Kart: steer right", K("<Keyboard>/d", "<Keyboard>/rightArrow"), K("<Gamepad>/leftStick/right")),
            ["kart_drift"] = D("Kart: drift / hop / trick", K("<Keyboard>/shift", "<Keyboard>/space"), K("<Gamepad>/rightTrigger")),
            ["kart_item"] = D("Kart: use item (hold back: behind you)", K("<Mouse>/rightButton"), K("<Gamepad>/leftTrigger")),
            ["kart_rear"] = D("Kart: rear view (hold)", K("<Keyboard>/c"), K("<Gamepad>/buttonWest")),
        };

        /// <summary>controls.gd:38 SCHEME: saved bindings from another scheme are dropped once.</summary>
        public const int Scheme = 2;

        /// <summary>controls.gd:39-40 ORDER (the Controls page's rows).</summary>
        public static readonly string[] Order = { "move_up", "move_down", "move_left", "move_right", "jump", "grab", "slap", "use", "rotate", "sprint", "reload", "crouch",
            "brake", "vote", "scores", "zoom_in", "zoom_out", "look_left", "look_right", "look_up", "look_down", "menu", "chat", "chat_team", "voice_ptt", "bug_report",
            "kart_gas", "kart_brake", "kart_left", "kart_right", "kart_drift", "kart_item", "kart_rear" };

        /// <summary>The store (the game: PlayerPrefs strings; tests: a dictionary). Key "controls.&lt;action&gt;.kb" / ".pad"
        /// = the paths joined by "|" ("" = none bound), "controls.scheme".</summary>
        public static Func<string, string?> Load = k => Mem.TryGetValue(k, out var v) ? v : null;
        public static Action<string, string?> Save = (k, v) => { if (v == null) Mem.Remove(k); else Mem[k] = v; };
        /// <summary>The store until the game sets PlayerPrefs (tests, a dedicated server): this run only.</summary>
        public static readonly Dictionary<string, string> Mem = new Dictionary<string, string>();

        /// <summary>Back to the in-memory store, every action on its default (tests).</summary>
        public static void UseMemory()
        {
            Mem.Clear();
            Load = k => Mem.TryGetValue(k, out var v) ? v : null;
            Save = (k, v) => { if (v == null) Mem.Remove(k); else Mem[k] = v; };
            Reset();
        }
        /// <summary>Raised after a rebind / reset (GameControls rebuilds its bindings, the prompts re-read).</summary>
        public static event Action? Changed;

        static Dictionary<string, (string[] Kb, string[] Pad)>? _cur;

        static string[] Split(string? s) => s == null ? Array.Empty<string>() : s == "" ? Array.Empty<string>() : s.Split('|');

        /// <summary>controls.gd:65-80 setup: the saved lists (a scheme change drops them), else the defaults.</summary>
        public static void Reload()
        {
            if (Load("controls.scheme") != Scheme.ToString())
            {
                foreach (var a in Order)
                {
                    Save("controls." + a + ".kb", null);
                    Save("controls." + a + ".pad", null);
                }
                Save("controls.scheme", Scheme.ToString());
            }
            var cur = new Dictionary<string, (string[], string[])>();
            foreach (var a in Order)
            {
                var d = Defaults[a];
                string? kb = Load("controls." + a + ".kb"), pad = Load("controls." + a + ".pad");
                cur[a] = (kb != null ? Split(kb) : d.Kb, pad != null ? Split(pad) : d.Pad);
            }
            _cur = cur;
        }

        /// <summary>controls.gd:167-170 bindings: (keyboard / mouse paths, controller paths).</summary>
        public static (string[] Kb, string[] Pad) Of(string action)
        {
            if (_cur == null)
                Reload();
            return _cur!.TryGetValue(action, out var b) ? b : (Array.Empty<string>(), Array.Empty<string>());
        }

        /// <summary>controls.gd:163-164 is_pad.</summary>
        public static bool IsPad(string path) => path.StartsWith("<Gamepad>", StringComparison.Ordinal);

        /// <summary>controls.gd:173-178 rebind: the action's column (keyboard or pad, by the code) becomes just this.</summary>
        public static void Rebind(string action, string path)
        {
            Save("controls." + action + (IsPad(path) ? ".pad" : ".kb"), path);
            Reload();
            Changed?.Invoke();
        }

        /// <summary>controls.gd:181-188 reset: every action back to the defaults.</summary>
        public static void Reset()
        {
            foreach (var a in Order)
            {
                Save("controls." + a + ".kb", null);
                Save("controls." + a + ".pad", null);
            }
            Save("controls.scheme", Scheme.ToString());
            Reload();
            Changed?.Invoke();
        }

        /// <summary>A pressed control's path ("/Keyboard/e", "/Mouse/leftButton", "/DualShockGamepadHID/buttonSouth",
        /// "/XInputControllerWindows/leftStick/up") as a binding code ("&lt;Keyboard&gt;/e", "&lt;Gamepad&gt;/buttonSouth"...); a
        /// left / right Shift / Ctrl / Alt binds the either-side key, as Godot's KEY_SHIFT. "" when it isn't bindable (the
        /// pointer's position, a stick's raw x / y...).</summary>
        public static string CodeOf(string controlPath, bool isKeyboard, bool isMouse, bool isPad)
        {
            int at = controlPath.IndexOf('/', 1);
            if (at < 0)
                return "";
            string rest = controlPath.Substring(at + 1);
            if (isKeyboard)
            {
                if (rest == "anyKey")
                    return "";
                foreach (var side in new[] { "shift", "ctrl", "alt" })
                    if (rest.Equals("left" + char.ToUpperInvariant(side[0]) + side.Substring(1), StringComparison.Ordinal)
                        || rest.Equals("right" + char.ToUpperInvariant(side[0]) + side.Substring(1), StringComparison.Ordinal))
                        rest = side;
                return "<Keyboard>/" + rest;
            }
            if (isMouse)
                return rest is "leftButton" or "rightButton" or "middleButton" or "backButton" or "forwardButton" or "scroll/up" or "scroll/down" ? "<Mouse>/" + rest : "";
            if (isPad)
                return PadNames.ContainsKey(rest) ? "<Gamepad>/" + rest : "";
            return "";
        }

        static readonly Dictionary<string, string> PadNames = new Dictionary<string, string>
        {
            ["buttonSouth"] = "A", ["buttonEast"] = "B", ["buttonWest"] = "X", ["buttonNorth"] = "Y", ["leftShoulder"] = "LB", ["rightShoulder"] = "RB",
            ["select"] = "Back", ["start"] = "Start", ["leftStickPress"] = "L-stick click", ["rightStickPress"] = "R-stick click",
            ["dpad/up"] = "D-pad up", ["dpad/down"] = "D-pad down", ["dpad/left"] = "D-pad left", ["dpad/right"] = "D-pad right",
            ["leftTrigger"] = "LT", ["rightTrigger"] = "RT",
            ["leftStick/up"] = "L-stick up", ["leftStick/down"] = "L-stick down", ["leftStick/left"] = "L-stick left", ["leftStick/right"] = "L-stick right",
            ["rightStick/up"] = "R-stick up", ["rightStick/down"] = "R-stick down", ["rightStick/left"] = "R-stick left", ["rightStick/right"] = "R-stick right",
        };

        static readonly Dictionary<string, string> KeyNames = new Dictionary<string, string>
        {
            ["space"] = "Space", ["shift"] = "Shift", ["leftShift"] = "Shift", ["rightShift"] = "Shift", ["ctrl"] = "Ctrl", ["leftCtrl"] = "Ctrl",
            ["rightCtrl"] = "Ctrl", ["alt"] = "Alt", ["leftAlt"] = "Alt", ["rightAlt"] = "Alt", ["tab"] = "Tab", ["escape"] = "Escape", ["enter"] = "Enter",
            ["numpadEnter"] = "Kp Enter", ["upArrow"] = "Up", ["downArrow"] = "Down", ["leftArrow"] = "Left", ["rightArrow"] = "Right",
            ["backspace"] = "BackSpace", ["backquote"] = "QuoteLeft", ["quote"] = "Apostrophe", ["semicolon"] = "Semicolon", ["comma"] = "Comma",
            ["period"] = "Period", ["slash"] = "Slash", ["backslash"] = "BackSlash", ["leftBracket"] = "BracketLeft", ["rightBracket"] = "BracketRight",
            ["minus"] = "Minus", ["equals"] = "Equal", ["capsLock"] = "CapsLock", ["insert"] = "Insert", ["delete"] = "Delete", ["home"] = "Home",
            ["end"] = "End", ["pageUp"] = "PageUp", ["pageDown"] = "PageDown",
        };

        /// <summary>controls.gd:198-227 describe: a code's name as Godot shows it (OS.get_keycode_string for keys).</summary>
        public static string Describe(string path)
        {
            int gt = path.IndexOf('>');
            if (gt < 0 || gt + 2 > path.Length)
                return path;
            string dev = path.Substring(1, gt - 1), rest = path.Substring(gt + 2);
            switch (dev)
            {
                case "Keyboard":
                    if (KeyNames.TryGetValue(rest, out var kn))
                        return kn;
                    if (rest.Length == 1)
                        return rest.ToUpperInvariant();
                    if (rest.StartsWith("numpad", StringComparison.Ordinal) && rest.Length > 6)
                        return "Kp " + char.ToUpperInvariant(rest[6]) + rest.Substring(7);
                    if (rest.Length >= 2 && rest[0] == 'f' && char.IsDigit(rest[1]))
                        return "F" + rest.Substring(1);
                    if (rest.StartsWith("digit", StringComparison.Ordinal))
                        return rest.Substring(5);
                    return char.ToUpperInvariant(rest[0]) + rest.Substring(1);
                case "Mouse":
                    return rest switch
                    {
                        "leftButton" => "Left click", "rightButton" => "Right click", "middleButton" => "Middle click", "backButton" => "Mouse 4",
                        "forwardButton" => "Mouse 5", "scroll/up" => "Wheel up", "scroll/down" => "Wheel down", _ => "Mouse " + rest,
                    };
                case "Gamepad":
                    return PadNames.TryGetValue(rest, out var pn) ? pn : "Button " + rest;
            }
            return path;
        }

        /// <summary>controls.gd:231-238 text_for: "E / Shift" style, keyboard or pad; "-" when none is bound.</summary>
        public static string TextFor(string action, bool pad)
        {
            var (kb, pd) = Of(action);
            var l = pad ? pd : kb;
            if (l.Length == 0)
                return "-";
            var parts = new string[l.Length];
            for (int i = 0; i < l.Length; i++)
                parts[i] = Describe(l[i]);
            return string.Join(" / ", parts);
        }
    }
}
