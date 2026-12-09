using System;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// scripts/press_track.gd: client side of the loss-proof buttons. Press counters (4 bits each, wrap mod 16)
    /// grab | throw &lt;&lt; 4 | use &lt;&lt; 8 | jump &lt;&lt; 12 | rotate &lt;&lt; 16, and press durations gd | td &lt;&lt; 8 (saturating at 255).
    /// One instance per local player; call <see cref="Step"/> once per physics frame.
    /// </summary>
    public sealed class PressTrack
    {
        /// <summary>press_track.gd:8 BITS: grab, throw (slap), use, jump, rotate (Q / LT; brake shares LT).</summary>
        public static readonly int[] Bits = { 2, 4, 8, 1, 96 };

        /// <summary>press_track.gd:10 pc.</summary>
        public readonly int[] Pc = { 0, 0, 0, 0, 0 };
        /// <summary>press_track.gd:11 prev.</summary>
        public int Prev;
        /// <summary>press_track.gd:12 gd.</summary>
        public int Gd;
        /// <summary>press_track.gd:13 td.</summary>
        public int Td;

        /// <summary>press_track.gd:17-31 step(b): call once per physics frame with that frame's button bits.</summary>
        public void Step(int b)
        {
            for (int i = 0; i < Bits.Length; i++)
            {
                int m = Bits[i];
                if ((b & m) != 0 && (Prev & m) == 0)
                {
                    Pc[i] = (Pc[i] + 1) & 15;
                    if (i == 0)
                        Gd = 0;
                    else if (i == 1)
                        Td = 0;
                }
            }
            if ((b & 2) != 0)
                Gd = Math.Min(Gd + 1, 255);
            if ((b & 4) != 0)
                Td = Math.Min(Td + 1, 255);
            Prev = b;
        }

        /// <summary>press_track.gd:34-35 packed_pc().</summary>
        public int PackedPc() => Pc[0] | (Pc[1] << 4) | (Pc[2] << 8) | (Pc[3] << 12) | (Pc[4] << 16);

        /// <summary>press_track.gd:38-39 packed_d().</summary>
        public int PackedD() => Gd | (Td << 8);
    }
}
