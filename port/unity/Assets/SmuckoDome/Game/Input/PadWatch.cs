using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SmuckoDome.Game.Input
{
    /// <summary>
    /// Says in the log which controllers the game has and when one is first used, and sees to it that no key stays down when one comes,
    /// goes or takes over, or when the window loses focus.
    /// </summary>
    public sealed class PadWatch
    {
        sealed class Seen { public bool Used; }
        readonly Dictionary<int, Seen> _pads = new Dictionary<int, Seen>();
        readonly List<int> _gone = new List<int>();

        static bool Moving(Gamepad g)
        {
            foreach (var c in g.allControls)
                if (c is ButtonControl b ? b.isPressed : c is StickControl s && s.ReadValue().magnitude > 0.3f)
                    return true;
            return false;
        }

        /// <summary>Look at the pads (every frame).</summary>
        public void Tick()
        {
            foreach (var g in Gamepad.all)
            {
                if (!_pads.TryGetValue(g.deviceId, out var s))
                {
                    _pads[g.deviceId] = s = new Seen();
                    Debug.Log("Controller: " + g.description.manufacturer + " " + g.description.product + " (" + g.layout + ")");
                }
                if (!s.Used && Moving(g))
                {
                    s.Used = true;
                    LetGo("a controller woke up");
                    Debug.Log("Controller in use: " + g.description.product);
                }
            }
            if (_pads.Count > Gamepad.all.Count)
            {
                _gone.Clear();
                foreach (var id in _pads.Keys)
                    if (InputSystem.GetDeviceById(id) == null)
                        _gone.Add(id);
                foreach (var id in _gone)
                {
                    _pads.Remove(id);
                    LetGo("a controller went");
                    Debug.Log("Controller gone");
                }
            }
            bool front = Application.isFocused;
            if (_front && !front)
                LetGo("the window lost focus");
            _front = front;
            if (InputDevices.UsingPad && !_padNow)
                LetGo("the player took the controller");
            _padNow = InputDevices.UsingPad;
        }

        bool _front = true, _padNow;
        /// <summary>(tests) how often every key was let go of.</summary>
        public int Released { get; private set; }

        /// <summary>Every key and mouse button up. A Steam Controller's pads and d-pad are a keyboard and mouse until it wakes: a key it holds
        /// at that moment never comes up again (2026-12-21, the owner's kart went round in a circle). A key really held counts again from
        /// its next press.</summary>
        public void LetGo(string why)
        {
            bool held = Keyboard.current != null && Keyboard.current.anyKey.isPressed || Mouse.current != null && Mouse.current.leftButton.isPressed;
            if (Keyboard.current != null)
                InputSystem.ResetDevice(Keyboard.current);
            if (Mouse.current != null)
                InputSystem.ResetDevice(Mouse.current);
            Released++;
            if (held)
                Debug.Log("Controller: keys let go of (" + why + ")");
        }
    }
}
