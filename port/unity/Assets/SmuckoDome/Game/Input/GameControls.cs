using UnityEngine.InputSystem;

namespace SmuckoDome.Game.Input
{
    /// <summary>
    /// The gameplay input map, built in code exactly as Godot's scripts/controls.gd:9-37 DEFAULTS builds its InputMap
    /// (Godot names, the same default keys / mouse buttons / pad controls). Every binding matches any device, as
    /// controls.gd:117-123 does. The bindings come from Input.Bindings (controls.gd: the defaults or the player's Settings >
    /// Controls) and are rebuilt when they change.
    /// Only SmuckoDome.Game.Input reads devices (CONVENTIONS "Input").
    /// </summary>
    public sealed class GameControls
    {
        public readonly InputActionMap Map = new InputActionMap("gameplay");
        public readonly InputAction Move, Look, Jump, Grab, Slap, Use, Rotate, Sprint, Reload, Crouch, Brake, ZoomIn, ZoomOut;
        /// <summary>controls.gd DEFAULTS vote / scores / menu / chat / voice_ptt (the HUD and menus read these).</summary>
        public readonly InputAction Vote, Scores, Menu, Chat, ChatTeam, VoicePtt, BugReport;
        /// <summary>Kart's own controls (Settings > Controls, the "Kart:" rows); KartSteer: -1 left .. 1 right.</summary>
        public readonly InputAction KartGas, KartBrake, KartSteer, KartDrift, KartItem, KartRear;
        /// <summary>What Kart's controls say now. Back: the stick (or the brake's key) pulled back.</summary>
        public struct Driving
        {
            public float Steer;
            public bool Gas, Brake, Drift, Item, Back, Rear;
        }

        public Driving Drive() => new Driving
        {
            Steer = UnityEngine.Mathf.Clamp(KartSteer.ReadValue<float>(), -1f, 1f), Gas = KartGas.IsPressed(), Brake = KartBrake.IsPressed(),
            Drift = KartDrift.IsPressed(), Item = KartItem.IsPressed(), Rear = KartRear.IsPressed(), Back = Move.ReadValue<UnityEngine.Vector2>().y < -0.6f,
        };

        /// <summary>A mode's own extra actions (Deadline's G / F / stick click, game.gd _ensure_actions), any device.</summary>
        public readonly InputActionMap ExtraMap = new InputActionMap("extra");

        public GameControls()
        {
            Move = Map.AddAction("move", InputActionType.Value);
            Look = Map.AddAction("look", InputActionType.Value);
            Jump = Map.AddAction("jump", InputActionType.Button);
            Grab = Map.AddAction("grab", InputActionType.Button);
            Slap = Map.AddAction("slap", InputActionType.Button);
            Use = Map.AddAction("use", InputActionType.Button);
            Rotate = Map.AddAction("rotate", InputActionType.Button);
            Sprint = Map.AddAction("sprint", InputActionType.Button);
            Reload = Map.AddAction("reload", InputActionType.Button);
            Crouch = Map.AddAction("crouch", InputActionType.Button);
            Brake = Map.AddAction("brake", InputActionType.Button);
            ZoomIn = Map.AddAction("zoom_in", InputActionType.Button);
            ZoomOut = Map.AddAction("zoom_out", InputActionType.Button);
            Vote = Map.AddAction("vote", InputActionType.Button);
            Scores = Map.AddAction("scores", InputActionType.Button);
            Menu = Map.AddAction("menu", InputActionType.Button);
            Chat = Map.AddAction("chat", InputActionType.Button);
            ChatTeam = Map.AddAction("chat_team", InputActionType.Button);
            VoicePtt = Map.AddAction("voice_ptt", InputActionType.Button);
            BugReport = Map.AddAction("bug_report", InputActionType.Button);   // (F8: the report window, hud.gd:1032)
            KartGas = Map.AddAction("kart_gas", InputActionType.Button);
            KartBrake = Map.AddAction("kart_brake", InputActionType.Button);
            KartSteer = Map.AddAction("kart_steer", InputActionType.Value);
            KartDrift = Map.AddAction("kart_drift", InputActionType.Button);
            KartItem = Map.AddAction("kart_item", InputActionType.Button);
            KartRear = Map.AddAction("kart_rear", InputActionType.Button);
            ApplyBindings();
            Bindings.Changed += ApplyBindings;
        }

        static bool Same(string[] a, string[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }

        static void Clear(InputAction a)
        {
            while (a.bindings.Count > 0)
                a.ChangeBinding(0).Erase();
        }

        /// <summary>move_* / look_* as one Vector2 (Input.get_vector: x right, y DOWN = back, length 1 at most): the keys as a
        /// 2DVector composite; the stick whole with its dead zone while its directions are the defaults, else the rebound
        /// directions in an analog composite.</summary>
        static void Vector(InputAction a, string up, string down, string left, string right, string stick)
        {
            var (ku, pu) = Bindings.Of(up);
            var (kd, pd) = Bindings.Of(down);
            var (kl, pl) = Bindings.Of(left);
            var (kr, pr) = Bindings.Of(right);
            if (ku.Length + kd.Length + kl.Length + kr.Length > 0)
            {
                var c = a.AddCompositeBinding("2DVector");
                foreach (var p in ku) c.With("Up", p);
                foreach (var p in kd) c.With("Down", p);
                foreach (var p in kl) c.With("Left", p);
                foreach (var p in kr) c.With("Right", p);
            }
            bool stock = Same(pu, Bindings.Defaults[up].Pad) && Same(pd, Bindings.Defaults[down].Pad) && Same(pl, Bindings.Defaults[left].Pad) && Same(pr, Bindings.Defaults[right].Pad);
            if (stock && pu.Length > 0)
                a.AddBinding(stick).WithProcessor("stickDeadzone(min=0.3)");
            else if (pu.Length + pd.Length + pl.Length + pr.Length > 0)
            {
                var c = a.AddCompositeBinding("2DVector(mode=2)");
                foreach (var p in pu) c.With("Up", p);
                foreach (var p in pd) c.With("Down", p);
                foreach (var p in pl) c.With("Left", p);
                foreach (var p in pr) c.With("Right", p);
            }
        }

        /// <summary>Two directions as one axis: the keys, and the stick itself (all of its travel but the slack round its middle) while it's on
        /// its default; else what the player chose, each side for itself.</summary>
        static void Steer(InputAction a, string left, string right)
        {
            var (kl, pl) = Bindings.Of(left);
            var (kr, pr) = Bindings.Of(right);
            void Two(string[] l, string[] r)
            {
                if (l.Length + r.Length == 0)
                    return;
                var c = a.AddCompositeBinding("1DAxis");
                foreach (var p in l) c.With("Negative", p);
                foreach (var p in r) c.With("Positive", p);
            }
            Two(kl, kr);
            if (pl.Length > 0 && Same(pl, Bindings.Defaults[left].Pad) && Same(pr, Bindings.Defaults[right].Pad))
                a.AddBinding("<Gamepad>/leftStick/x");   // (the slack round its middle is the Input System's own: an eighth)
            else
                Two(pl, pr);
        }

        static void ButtonBindings(InputAction a, string action)
        {
            var (kb, pad) = Bindings.Of(action);
            foreach (var p in kb)
                a.AddBinding(p);
            foreach (var p in pad)
                a.AddBinding(p).WithInteraction("press(pressPoint=0.3)");
        }

        /// <summary>controls.gd:65-80 setup / _apply: every action bound from Input.Bindings (the defaults, or the player's
        /// Settings &gt; Controls); again on a rebind / reset (the map is off while it changes).</summary>
        public void ApplyBindings()
        {
            bool on = Map.enabled;
            if (on)
                Map.Disable();
            foreach (var a in Map.actions)
                Clear(a);
            Vector(Move, "move_up", "move_down", "move_left", "move_right", "<Gamepad>/leftStick");
            Vector(Look, "look_up", "look_down", "look_left", "look_right", "<Gamepad>/rightStick");
            ButtonBindings(Jump, "jump");
            ButtonBindings(Grab, "grab");
            ButtonBindings(Slap, "slap");
            ButtonBindings(Use, "use");
            ButtonBindings(Rotate, "rotate");
            ButtonBindings(Sprint, "sprint");
            ButtonBindings(Reload, "reload");
            ButtonBindings(Crouch, "crouch");
            ButtonBindings(Brake, "brake");
            ButtonBindings(ZoomIn, "zoom_in");
            ButtonBindings(ZoomOut, "zoom_out");
            ButtonBindings(Vote, "vote");
            ButtonBindings(Scores, "scores");
            ButtonBindings(Menu, "menu");
            ButtonBindings(Chat, "chat");
            ButtonBindings(ChatTeam, "chat_team");
            ButtonBindings(VoicePtt, "voice_ptt");
            ButtonBindings(BugReport, "bug_report");
            ButtonBindings(KartGas, "kart_gas");
            ButtonBindings(KartBrake, "kart_brake");
            ButtonBindings(KartDrift, "kart_drift");
            ButtonBindings(KartItem, "kart_item");
            ButtonBindings(KartRear, "kart_rear");
            Steer(KartSteer, "kart_left", "kart_right");
            if (on)
                Map.Enable();
        }

        /// <summary>A mode's extra action (made once; the map is re-enabled around the change). Bindings are Input System
        /// paths; null = none on that device.</summary>
        public InputAction Extra(string name, string? kb, string? pad)
        {
            var have = ExtraMap.FindAction(name);
            if (have != null)
                return have;
            bool on = ExtraMap.enabled;
            if (on)
                ExtraMap.Disable();
            var a = ExtraMap.AddAction(name, InputActionType.Button);
            if (kb != null)
                a.AddBinding(kb);
            if (pad != null)
                a.AddBinding(pad).WithInteraction("press(pressPoint=0.3)");
            if (on || Map.enabled)
                ExtraMap.Enable();   // (an empty map can report disabled: the controls' state decides)
            return a;
        }

        public void Enable() { Map.Enable(); ExtraMap.Enable(); }
        public void Disable() { Map.Disable(); ExtraMap.Disable(); }
    }
}
