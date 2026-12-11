using System;
using System.Globalization;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// The bet keypad on a machine (scripts/lobby/casino/keypad.gd): 1-9, C, 0, 000 and the presets MIN, 1/4, 1/2, ALL.
    /// This file: the pure rules (keypad.gd:72-95), card P4-CAS-08a. The per-player state is Keypad.cs (card P4-CAS-08b).
    /// Golden: port/golden/casino_keypad (tools/port_export/casino_keypad.gd).
    /// </summary>
    public sealed partial class Keypad
    {
        /// <summary>keypad.gd:18-19 KEYS: [glyph, key id] in the 4 x 3 grid.</summary>
        public static readonly string[][] Keys =
        {
            new[] { "1", "k1" }, new[] { "2", "k2" }, new[] { "3", "k3" }, new[] { "4", "k4" }, new[] { "5", "k5" }, new[] { "6", "k6" },
            new[] { "7", "k7" }, new[] { "8", "k8" }, new[] { "9", "k9" }, new[] { "C", "kC" }, new[] { "0", "k0" }, new[] { "000", "k000" },
        };

        /// <summary>keypad.gd:20 PRESETS: [glyph, key id, label].</summary>
        public static readonly string[][] Presets =
        {
            new[] { "MIN", "pMIN", "MIN BET" }, new[] { "1/4", "pQ", "1/4 BET" }, new[] { "1/2", "pH", "1/2 BET" }, new[] { "ALL", "pALL", "ALL IN" },
        };

        /// <summary>keypad.gd:74-91 apply: the pending bet v after key k (a key id without the button prefix), for a table
        /// taking lo..hi and a player holding chips.</summary>
        public static long Apply(long v, string k, long lo, long hi, long chips)
        {
            long top = Math.Min(chips, hi);
            switch (k)   // (ordinal, case-sensitive: "K5" and "pq" are NOT keys)
            {
                case "kC":
                    return 0;
                case "k000":
                    return Math.Min(v * 1000, hi);
                case "pMIN":
                    return lo;
                case "pQ":
                    return Math.Clamp(top / 4, lo, hi);   // (int division: truncates)
                case "pH":
                    return Math.Clamp(top / 2, lo, hi);
                case "pALL":
                    return Math.Clamp(top, 0, hi);
            }
            if (k.StartsWith("k", StringComparison.Ordinal) && IsValidInt(k.Substring(1)))
                return Math.Min(v * 10 + long.Parse(k.Substring(1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture), hi);
            return v;
        }

        /// <summary>keypad.gd:94-95 valid: the table would take bet v.</summary>
        public static bool Valid(long v, long lo, long hi, long chips)
        {
            return v >= lo && v <= hi && v <= chips;
        }

        /// <summary>String.is_valid_int: an optional one leading + or -, then 1+ ASCII digits '0'-'9', nothing else
        /// (no spaces, no other Unicode digits; "k 5" and "k5 " must not count).</summary>
        static bool IsValidInt(string s)
        {
            if (s.Length == 0)
                return false;
            int i = (s[0] == '+' || s[0] == '-') ? 1 : 0;
            if (i == 1 && s.Length == 1)
                return false;
            for (; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }
    }
}
