using System;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// The bet keypad on a machine (scripts/lobby/casino/keypad.gd): 1-9, C, 0, 000 and the presets MIN, 1/4, 1/2, ALL.
    /// This file: the pure rules (keypad.gd:71-92), card P4-CAS-08a. The per-player state is Keypad.cs (card P4-CAS-08b).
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

        /// <summary>keypad.gd:73-89 apply: the pending bet v after key k (a key id without the button prefix), for a table
        /// taking lo..hi and a player holding chips.</summary>
        public static long Apply(long v, string k, long lo, long hi, long chips)
        {
            throw new NotImplementedException();
        }

        /// <summary>keypad.gd:92-93 valid: the table would take bet v.</summary>
        public static bool Valid(long v, long lo, long hi, long chips)
        {
            throw new NotImplementedException();
        }
    }
}
