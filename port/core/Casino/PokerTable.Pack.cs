using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:1074-1110 _state: the public state (no hole card in it until shown). Values: see the card.</summary>
        public GdDict<string, object?> State()
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:1117-1136 pack: the state on the wire. Returns object?[12]: [0] long hand, [1] int phase, [2] int dealer, [3] int actor, [4] long pot, [5] byte[] board, [6] int[] nums (6 per place), [7] byte[] cards (2 per place), [8] string[] names, [9] int[] options (0 or 4 ints), [10] double clock, [11] object?[] result (empty, or [string name, int[] won pairs]).</summary>
        public static object?[] Pack(GdDict<string, object?> s)
        {
            throw new NotImplementedException();
        }

        /// <summary>poker.gd:1139-1162 unpack: the inverse of Pack (a is what Pack returned).</summary>
        public static GdDict<string, object?> Unpack(object?[] a)
        {
            throw new NotImplementedException();
        }
    }
}
