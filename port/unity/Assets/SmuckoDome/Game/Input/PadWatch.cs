using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SmuckoDome.Game.Input
{
    /// <summary>
    /// Says in the log which controllers the game has, and knows when a Steam Controller is on but silent. On Linux its driver
    /// (hid-steam) keeps it a mouse and keyboard until its menu button is held for half a second, unless Steam runs it: until then it is
    /// listed as a gamepad but never sends anything. (UI/PadHint.cs shows the picture.)
    /// </summary>
    public sealed class PadWatch
    {
        /// <summary>It has this long to send something first (s).</summary>
        public const double Wait = 3.0;

        sealed class Seen { public double Since; public bool Used; }
        readonly Dictionary<int, Seen> _pads = new Dictionary<int, Seen>();
        readonly List<int> _gone = new List<int>();

        /// <summary>Does this pad start out as a mouse and keyboard?</summary>
        public static bool StartsSilent(InputDevice d) =>
            (d.description.product ?? "").IndexOf("Steam Controller", StringComparison.OrdinalIgnoreCase) >= 0;

        static bool Moving(Gamepad g)
        {
            foreach (var c in g.allControls)
                if (c is ButtonControl b ? b.isPressed : c is StickControl s && s.ReadValue().magnitude > 0.3f)
                    return true;
            return false;
        }

        /// <summary>Look at the pads: is there one to be woken, and none that works? now: seconds, unscaled.</summary>
        public bool Tick(double now)
        {
            bool asleep = false, works = false;
            foreach (var g in Gamepad.all)
            {
                if (!_pads.TryGetValue(g.deviceId, out var s))
                {
                    _pads[g.deviceId] = s = new Seen { Since = now };
                    Debug.Log("Controller: " + g.description.manufacturer + " " + g.description.product + " (" + g.layout + ")");
                }
                if (!s.Used && Moving(g))
                {
                    s.Used = true;
                    Debug.Log("Controller in use: " + g.description.product);
                }
                works |= s.Used;
                asleep |= !s.Used && now >= s.Since + Wait && StartsSilent(g);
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
                    Debug.Log("Controller gone");
                }
            }
            return asleep && !works;
        }
    }
}
