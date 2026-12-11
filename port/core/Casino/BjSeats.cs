using System;
using System.Numerics;

namespace SmuckoDome.Core.Casino
{
    /// <summary>Place i's console frame (blackjack.gd:110-115 con_frame): c = its centre, n = out of the desk top,
    /// d = along the desk toward the player, right = the player's right, out = away from the table.</summary>
    public sealed record BjConFrame(Vector3 C, Vector3 N, Vector3 D, Vector3 Right, Vector3 Out);

    /// <summary>
    /// Where Grandma's blackjack table puts things (scripts/lobby/casino/blackjack.gd:14-48 constants, 69-120): six places
    /// round the +Z arc of the table. World space (Godot), 32-bit vectors. Card P4-CAS-02a.
    /// Golden: port/golden/casino_blackjack/seats (tools/port_export/casino_blackjack.gd).
    /// </summary>
    public static class BjSeats
    {
        public const int Seats = 6;                                    // blackjack.gd:15 SEATS
        public static readonly Vector3 Bj = new Vector3(-7.4f, 0, 7.0f);   // layout.gd:107 BJ (room space)
        public const double BjR = 1.5;                                 // layout.gd:108 BJ_R
        public const double Top = 0.92;                                // blackjack.gd:40 TOP (felt height)
        public const double SpotR = 1.05;                              // :41 SPOT_R
        public const double ConR = 1.74;                               // :42 CON_R
        public const double Ang0 = 25.0;                               // :43 ANG0 (degrees)
        public const double AngStep = 26.0;                            // :45 ANG_STEP
        public const double Tilt = 32.0;                               // :46 TILT

        /// <summary>blackjack.gd:69-70 _ang: place i's angle round the table, radians.</summary>
        public static double Ang(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:74-76 seat_pos: where you stand to play place i (on the floor).</summary>
        public static Vector3 SeatPos(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:80-82 spot: where seat i's cards lie (on the felt).</summary>
        public static Vector3 Spot(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:110-115 con_frame.</summary>
        public static BjConFrame ConFrame(int i)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:119-120 on_con: a point on a console: u along it toward the player, z to the player's left.</summary>
        public static Vector3 OnCon(BjConFrame f, double u, double z)
        {
            throw new NotImplementedException();
        }

        /// <summary>blackjack.gd:101-105 total_pos: the floating total by hand i (i &gt;= Seats: Grandma's).</summary>
        public static Vector3 TotalPos(int i)
        {
            throw new NotImplementedException();
        }
    }
}
