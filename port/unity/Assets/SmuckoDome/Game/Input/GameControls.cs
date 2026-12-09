using UnityEngine.InputSystem;

namespace SmuckoDome.Game.Input
{
    /// <summary>
    /// The gameplay input map, built in code exactly as Godot's scripts/controls.gd:9-37 DEFAULTS builds its InputMap
    /// (Godot names, the same default keys / mouse buttons / pad controls). Every binding matches any device, as
    /// controls.gd:117-123 does. Rebinding (Settings > Controls) and the menu/chat/voice actions come with the UI.
    /// Only SmuckoDome.Game.Input reads devices (CONVENTIONS "Input").
    /// </summary>
    public sealed class GameControls
    {
        public readonly InputActionMap Map = new InputActionMap("gameplay");
        public readonly InputAction Move, Look, Jump, Grab, Slap, Use, Rotate, Sprint, Reload, Crouch, Brake, ZoomIn, ZoomOut;

        public GameControls()
        {
            // move_left/right/up/down as one Vector2 (Input.get_vector: x right, y DOWN = back, length limited to 1)
            Move = Map.AddAction("move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            Move.AddBinding("<Gamepad>/leftStick").WithProcessor("stickDeadzone(min=0.3)");
            Look = Map.AddAction("look", InputActionType.Value);
            Look.AddBinding("<Gamepad>/rightStick").WithProcessor("stickDeadzone(min=0.3)");
            Jump = Button("jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Grab = Button("grab", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            Slap = Button("slap", "<Mouse>/rightButton", "<Gamepad>/rightShoulder");
            Use = Button("use", "<Keyboard>/e", "<Gamepad>/buttonWest");
            Rotate = Button("rotate", "<Keyboard>/q", "<Gamepad>/leftTrigger");
            Sprint = Button("sprint", "<Keyboard>/shift", "<Gamepad>/leftShoulder");
            Reload = Button("reload", "<Keyboard>/r", "<Gamepad>/buttonWest");
            Crouch = Button("crouch", "<Keyboard>/c", "<Gamepad>/buttonEast");
            Crouch.AddBinding("<Keyboard>/ctrl");
            Brake = Button("brake", null, "<Gamepad>/leftTrigger");
            ZoomIn = Button("zoom_in", null, "<Gamepad>/dpad/up");
            ZoomOut = Button("zoom_out", null, "<Gamepad>/dpad/down");
        }

        InputAction Button(string name, string? kb, string? pad)
        {
            var a = Map.AddAction(name, InputActionType.Button);
            if (kb != null)
                a.AddBinding(kb);
            if (pad != null)
                a.AddBinding(pad).WithInteraction("press(pressPoint=0.3)");
            return a;
        }

        public void Enable() => Map.Enable();
        public void Disable() => Map.Disable();
    }
}
