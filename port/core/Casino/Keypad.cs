using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// One keypad's server state (scripts/lobby/casino/keypad.gd:22-69, 100-123): each player's pending bet and whether
    /// they are typing a number. The engine side (keys, LED, mirroring to the client) is Unity's. Card P4-CAS-08b.
    /// </summary>
    public sealed partial class Keypad
    {
        public string Pre = "";                                  // :25 pre: button id prefix ("m3." = slot machine 3)
        public long Mn = 1;                                      // :26 mn
        public long Mx = 100;                                    // :27 mx
        public long Dflt = 25;                                   // :28 dflt
        public GdDict<long, long> Pend = new GdDict<long, long>();     // :29 pend: pid -> pending bet
        public GdDict<long, bool> Typing = new GdDict<long, bool>();   // :30 typing: pid -> true while typing a number
        /// <summary>Called where the GDScript calls btn.mirror(pid, self) (send the player their LED).</summary>
        public Action<long>? Mirror;

        public Keypad(string prefix, long lo, long hi, long start)
        {
            Pre = prefix;
            Mn = lo;
            Mx = hi;
            Dflt = start;
        }

        /// <summary>keypad.gd:58-62 handles: this button id is one of this keypad's keys (prefix + a KEYS / PRESETS id,
        /// the ids of _IDS at keypad.gd:65-69).</summary>
        public bool Handles(string bid)
        {
            if (!bid.StartsWith(Pre, StringComparison.Ordinal))
                return false;
            string k = bid.Substring(Pre.Length);
            foreach (var e in Keys)
                if (e[1] == k)
                    return true;
            foreach (var e in Presets)
                if (e[1] == k)
                    return true;
            return false;
        }

        /// <summary>keypad.gd:100-101 value: the player's pending bet (the default until they press something).</summary>
        public long Value(long pid)
        {
            return Pend.Get(pid, Dflt);
        }

        /// <summary>keypad.gd:104-105 ok.</summary>
        public bool Ok(long pid, long chips)
        {
            return Valid(Value(pid), Mn, Mx, chips);
        }

        /// <summary>keypad.gd:108-118 on_key: a key pressed (bid = the full button id, prefix included).</summary>
        public void OnKey(long pid, string bid, long chips)
        {
            string k = bid.Substring(Pre.Length);
            long v = Value(pid);
            if (k.StartsWith("k", StringComparison.Ordinal) && k != "kC" && !Typing.Has(pid))
                v = 0;   // (the first digit starts a new number: the shown bet isn't typed onto)
            Pend[pid] = Apply(v, k, Mn, Mx, chips);
            if (k.StartsWith("k", StringComparison.Ordinal))
                Typing[pid] = true;
            else
                Typing.Remove(pid);
            Mirror?.Invoke(pid);
        }

        /// <summary>keypad.gd:122-123 used: the bet was used (a spin, a deal): the next digit starts a new number.</summary>
        public void Used(long pid)
        {
            Typing.Remove(pid);
        }
    }
}
