using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SmuckoDome.Game.Input
{
    /// <summary>
    /// controls.gd:44-64 using_pad / note_event: which device the player touched last, so prompts, the HUD and a mode's
    /// layout show the right buttons. A pad button or a stick / trigger past 0.5 makes it the pad; a key, a mouse button
    /// or a mouse move over 4 px makes it the keyboard. --pad starts on the pad (controls.gd setup).
    /// </summary>
    public static class InputDevices
    {
        /// <summary>F5, F6, F7 or F8 pressed this frame (5 to 8; 0 = none): the kart playtest's keys (--kart-tune).</summary>
        public static int TuneKey()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb == null ? 0 : kb.f5Key.wasPressedThisFrame ? 5 : kb.f6Key.wasPressedThisFrame ? 6 : kb.f7Key.wasPressedThisFrame ? 7 : kb.f8Key.wasPressedThisFrame ? 8 : kb.f9Key.wasPressedThisFrame ? 9 : 0;
        }

        public static bool UsingPad;

        /// <summary>Look at every device this frame (InputSampler calls it each sample; menus can too).</summary>
        public static void Note()
        {
            foreach (var g in Gamepad.all)
            {
                foreach (var c in g.allControls)
                {
                    if (c is ButtonControl b && !(c.parent is StickControl) && b.isPressed)
                    {
                        UsingPad = true;
                        return;
                    }
                    if (c is StickControl st && st.ReadValue().magnitude > 0.5f)
                    {
                        UsingPad = true;
                        return;
                    }
                }
            }
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.isPressed)
            {
                UsingPad = false;
                return;
            }
            var ms = Mouse.current;
            if (ms != null && (ms.leftButton.isPressed || ms.rightButton.isPressed || ms.middleButton.isPressed || ms.delta.ReadValue().magnitude > 4f))
                UsingPad = false;
        }
    }
}
