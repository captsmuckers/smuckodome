using System;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// The casino's machine-button rules (scripts/lobby/casino/buttons.gd) that need no engine. Card P4-CAS-08a.
    /// Golden: port/golden/casino_keypad/place_of (tools/port_export/casino_keypad.gd).
    /// </summary>
    public static class ButtonRules
    {
        public const double Reach = 3.0;            // buttons.gd:5 REACH metres from your body to the button
        public const int Rate = 8;                  // :6 RATE presses a second, most (per player)

        /// <summary>buttons.gd:311-316 place_of: the place a button id belongs to ("s2.hit" -> "s2", "m1.k5" -> "m1";
        /// "spin", "k5", "led." -> "": the table). The place is the part before the first ".", when it matches
        /// buttons.gd:50 _PLACE_RE "^[a-z][0-9]+$".</summary>
        public static string PlaceOf(string bid)
        {
            throw new NotImplementedException();
        }
    }
}
