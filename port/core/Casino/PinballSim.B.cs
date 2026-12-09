using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// pinball_sim.gd part B (card L1-24b): small queries on the state, the display text and the playfield lamps.
    /// Needs part A (fields, Fmt).
    /// </summary>
    public sealed partial class PinballSim
    {
        /// <summary>:1219 LAMP_COLS.</summary>
        public static readonly Rgba[] LampCols = { new Rgba(1.0f, 0.25f, 0.2f), new Rgba(1.0f, 0.75f, 0.15f), new Rgba(0.3f, 0.9f, 1.0f),
            new Rgba(0.45f, 1.0f, 0.35f), new Rgba(1.0f, 0.45f, 0.95f), new Rgba(1, 1, 1) };

        /// <summary>:1220-1233 LAMPS rows [name, x, y, colour index]. b0-b2 and grill take their x/y from the Vector2
        /// constants (float32 values widened to double, exactly as GDScript stores them).</summary>
        public static readonly (string Name, double X, double Y, int Col)[] Lamps =
        {
            ("lane0", 0.15, 0.965, 1), ("lane1", 0.238, 0.965, 1), ("lane2", 0.326, 0.965, 1),
            ("drop0", 0.2, 0.47, 0), ("drop1", 0.238, 0.47, 0), ("drop2", 0.276, 0.47, 0),
            ("kick", 0.0275, 0.15, 3), ("inl", 0.0625, 0.24, 2), ("inr", 0.4135, 0.24, 2), ("outl", 0.0275, 0.2, 0), ("outr", 0.4485, 0.2, 0),
            ("lock", 0.135, 0.565, 2), ("extra", 0.15, 0.6, 1), ("mission", 0.123, 0.535, 4),
            ("ramp", 0.395, 0.62, 3), ("jackpot", 0.395, 0.585, 0), ("orbit", 0.0425, 0.5, 3),
            ("x2", 0.19, 0.39, 1), ("x3", 0.214, 0.405, 1), ("x4", 0.262, 0.405, 1), ("x5", 0.286, 0.39, 1),
            ("m0", 0.17, 0.33, 4), ("m1", 0.204, 0.355, 4), ("m2", 0.238, 0.363, 4), ("m3", 0.272, 0.355, 4), ("m4", 0.306, 0.33, 4),
            ("r0", 0.193, 0.26, 2), ("r1", 0.208, 0.278, 2), ("r2", 0.223, 0.29, 2), ("r3", 0.238, 0.294, 2), ("r4", 0.253, 0.29, 2), ("r5", 0.268, 0.278, 2),
            ("again", 0.238, 0.085, 0), ("save", 0.238, 0.115, 3),
            ("b0", Bumpers[0].X, Bumpers[0].Y, 0), ("b1", Bumpers[1].X, Bumpers[1].Y, 0), ("b2", Bumpers[2].X, Bumpers[2].Y, 0),
            ("sl", 0.105, 0.255, 5), ("sr", 0.371, 0.255, 5), ("grill", Saucer.X, Saucer.Y, 1),
            ("arrow_c", 0.238, 0.56, 1), ("arrow_l", 0.06, 0.44, 3), ("arrow_r", 0.395, 0.53, 3),
        };

        /// <summary>:404-409 balls_live.</summary>
        public int BallsLive() => throw new NotImplementedException();

        /// <summary>:412-413 in_lane.</summary>
        public bool InLane(int i) => throw new NotImplementedException();

        /// <summary>:563-567 _any_in_lane.</summary>
        public bool AnyInLane() => throw new NotImplementedException();

        /// <summary>:1160-1174 display_text (the score display: two lines joined by "\n").</summary>
        public string DisplayText() => throw new NotImplementedException();

        /// <summary>:1177-1201 msg_line.</summary>
        public string MsgLine() => throw new NotImplementedException();

        /// <summary>:1236-1301 lamp_on(i): lit this tick (chases and flashes from the tick count).</summary>
        public bool LampOn(int i) => throw new NotImplementedException();

        /// <summary>:1304-1310 lamp_bits: every lamp as bits, (LAMPS.size() + 7) / 8 bytes.</summary>
        public byte[] LampBits() => throw new NotImplementedException();
    }
}
