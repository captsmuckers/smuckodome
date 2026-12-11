using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>Place i's console frame (blackjack.gd:118-123 con_frame): c = its centre, n = out of the desk top,
    /// d = along the desk toward the player, right = the player's right, out = away from the table.</summary>
    public sealed record BjConFrame(Vector3 C, Vector3 N, Vector3 D, Vector3 Right, Vector3 Out);

    /// <summary>
    /// Where Grandma's blackjack table puts things (scripts/lobby/casino/blackjack.gd:16-47 constants, 69-128): six places
    /// round the +Z arc of the table. World space (Godot), 32-bit vectors. Card P4-CAS-02a.
    /// Golden: port/golden/casino_blackjack/seats (tools/port_export/casino_blackjack.gd).
    /// </summary>
    public static class BjSeats
    {
        public const int Seats = 6;                                    // blackjack.gd:16 SEATS
        public static readonly Vector3 Bj = new Vector3(-7.4f, 0, 7.0f);   // layout.gd:107 BJ (room space)
        public const double BjR = 1.5;                                 // layout.gd:108 BJ_R
        public const double Top = 0.92;                                // blackjack.gd:42 TOP (felt height)
        public const double SpotR = 1.05;                              // :43 SPOT_R
        public const double ConR = 1.74;                               // :44 CON_R
        public const double Ang0 = 25.0;                               // :45 ANG0 (degrees)
        public const double AngStep = 26.0;                            // :46 ANG_STEP
        public const double Tilt = 32.0;                               // :47 TILT

        /// <summary>blackjack.gd:69-70 _ang: place i's angle round the table, radians.</summary>
        public static double Ang(int i)
        {
            return GdMath.DegToRad(Ang0 + i * AngStep);
        }

        /// <summary>blackjack.gd:74-76 seat_pos: where you stand to play place i (on the floor).</summary>
        public static Vector3 SeatPos(int i)
        {
            double a = Ang(i);
            Vector3 dir = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
            return CasinoLayout.C + (Bj + dir * (float)(BjR + 0.85));
        }

        /// <summary>blackjack.gd:80-82 spot: where seat i's cards lie (on the felt).</summary>
        public static Vector3 Spot(int i)
        {
            double a = Ang(i);
            Vector3 dir = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
            return CasinoLayout.C + (Bj + dir * (float)SpotR) + new Vector3(0, (float)Top, 0);
        }

        /// <summary>blackjack.gd:118-123 con_frame.</summary>
        public static BjConFrame ConFrame(int i)
        {
            double a = Ang(i);
            Vector3 o = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
            double t = GdMath.DegToRad(Tilt);
            Vector3 up = new Vector3(0, 1, 0);
            return new BjConFrame(
                CasinoLayout.C + Bj + o * (float)ConR + new Vector3(0, 1.0f, 0),
                o * (float)Math.Sin(t) + up * (float)Math.Cos(t),
                o * (float)Math.Cos(t) - up * (float)Math.Sin(t),
                new Vector3((float)Math.Sin(a), 0, (float)-Math.Cos(a)),
                o);
        }

        /// <summary>blackjack.gd:127-128 on_con: a point on a console: u along it toward the player, z to the player's left.</summary>
        public static Vector3 OnCon(BjConFrame f, double u, double z)
        {
            return f.C + f.D * (float)u - f.Right * (float)z;
        }

        /// <summary>blackjack.gd:109-113 total_pos: the floating total by hand i (i &gt;= Seats: Grandma's).</summary>
        public static Vector3 TotalPos(int i)
        {
            if (i >= Seats)
                return CasinoLayout.C + (Bj + new Vector3(0, (float)(Top + 0.004), -0.3f));
            Vector3 o = Spot(i);
            Vector3 flat = new Vector3(1, 0, 1);
            return new Vector3(0, (float)(CasinoLayout.C.Y + Top + 0.004), 0)
                + (o + GdVec.Normalized((o - (CasinoLayout.C + Bj)) * flat) * 0.52f) * flat;
        }
    }
}
