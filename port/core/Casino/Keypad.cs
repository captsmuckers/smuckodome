using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// One keypad's server state (scripts/lobby/casino/keypad.gd:22-66, 97-126): each player's pending bet and whether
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

        /// <summary>keypad.gd:56-60 handles: this button id is one of this keypad's keys (prefix + a KEYS / PRESETS id).</summary>
        public bool Handles(string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>keypad.gd:97-98 value: the player's pending bet (the default until they press something).</summary>
        public long Value(long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>keypad.gd:101-102 ok.</summary>
        public bool Ok(long pid, long chips)
        {
            throw new NotImplementedException();
        }

        /// <summary>keypad.gd:105-114 on_key: a key pressed (bid = the full button id, prefix included).</summary>
        public void OnKey(long pid, string bid, long chips)
        {
            throw new NotImplementedException();
        }

        /// <summary>keypad.gd:118-119 used: the bet was used (a spin, a deal): the next digit starts a new number.</summary>
        public void Used(long pid)
        {
            throw new NotImplementedException();
        }
    }
}
