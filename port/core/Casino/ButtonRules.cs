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
            int dot = bid.IndexOf('.');   // (find("."): the first ".", -1 when there is none)
            if (dot < 2)
                return "";
            string pre = bid.Substring(0, dot);
            return IsPlace(pre) ? pre : "";
        }

        /// <summary>_PLACE_RE "^[a-z][0-9]+$": one ASCII letter 'a'..'z', then ONE OR MORE ASCII digits '0'..'9' and
        /// nothing else. Checked by hand with char ranges: char.IsLower / char.IsDigit accept other Unicode letters
        /// and digits ("é1" and "s٣" must give "").</summary>
        static bool IsPlace(string s)
        {
            if (s.Length < 2)
                return false;
            if (s[0] < 'a' || s[0] > 'z')
                return false;
            for (int i = 1; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }
    }
}
