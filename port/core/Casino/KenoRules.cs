using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>keno.gd:85-108 what lab_rtp returns: {"rounds", "rtp", "hit_rate"}.</summary>
    public sealed class KenoRtp
    {
        public int Rounds;
        public double Rtp;
        public double HitRate;
    }

    /// <summary>
    /// scripts/lobby/casino/keno.gd: KENO, the rules only (card L1-39 keno). 10 of 40 numbers drawn; PAYS[k][hits]
    /// = x bet for k picks. The pay helpers of scripts/lobby/casino/wing_machine.gd it settles with (snapped_mult,
    /// pay_of, mult_s) are copied here so the class stands alone.
    /// Left out: the cabinet, the number board and tray geometry, drawing, the ball animation, networking.
    /// </summary>
    public static class KenoRules
    {
        /// <summary>keno.gd:13</summary>
        public const int N = 40;
        /// <summary>keno.gd:14</summary>
        public const int Draw = 10;
        /// <summary>keno.gd:15</summary>
        public const int MaxPicks = 10;
        /// <summary>keno.gd:16 seconds between balls.</summary>
        public const double BallT = 0.38;
        /// <summary>keno.gd:17</summary>
        public const double DrawT = Draw * BallT + 0.9;
        /// <summary>keno.gd:19-22 PAYS[k][hits] = x bet for k picks (k = 1..10).</summary>
        public static readonly double[][] Pays =
        {
            new double[] { }, new double[] { 0, 3.8 }, new double[] { 0, 1.2, 8.5 }, new double[] { 0, 0.5, 2.6, 30 },
            new double[] { 0, 0, 2, 8, 85 }, new double[] { 0, 0, 1, 4, 25, 300 },
            new double[] { 0, 0, 0.5, 2.5, 12, 80, 500 }, new double[] { 0, 0, 0.5, 1.6, 6, 25, 150, 1000 },
            new double[] { 0, 0, 0, 1.5, 4.6, 12, 60, 400, 2000 },
            new double[] { 0, 0, 0, 1, 3, 8, 40, 200, 1000, 2500 }, new double[] { 0, 0, 0, 0.5, 2.3, 5, 25, 120, 500, 1500, 3000 },
        };

        /// <summary>keno.gd:36-41 hits: how many of the picks were drawn (a repeated pick counts each time).</summary>
        public static int Hits(IReadOnlyList<int> p, IReadOnlyList<int> drawn)
        {
            throw new NotImplementedException();
        }

        /// <summary>keno.gd:44-47 pay_mult: x bet for k picks and h hits (0.0 out of range).</summary>
        public static double PayMult(int k, int h)
        {
            throw new NotImplementedException();
        }

        /// <summary>keno.gd:50-62 roll_draw (without the labs' force list): DRAW numbers from 1..N, each
        /// <c>pool.remove_at(_rng.randi_range(0, pool.size() - 1))</c>.</summary>
        public static List<int> RollDraw(GodotRng rng)
        {
            throw new NotImplementedException();
        }

        /// <summary>keno.gd:65-72 lab_exact: the exact return for each pick count k = 1..10 (hypergeometric),
        /// snappedf to 0.0001.</summary>
        public static GdDict<int, double> LabExact()
        {
            throw new NotImplementedException();
        }

        /// <summary>keno.gd:75-81 _choose: n choose k as a float, built as r = r * (n - i) / (i + 1).</summary>
        public static double Choose(int n, int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>keno.gd:85-108 lab_rtp: n seeded random rounds paid the server's way.</summary>
        public static KenoRtp LabRtp(int n, long seedV = 41)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:331-332 snapped_mult: floorf(m * 100.0 + 0.0001) / 100.0.</summary>
        public static double SnappedMult(double m)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:335-336 pay_of: int(floor(bet * snapped_mult(mult) + 0.0001)).</summary>
        public static long PayOf(long bet, double mult)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:339-340 mult_s: "x%.2f" under 100, else "x%d" of int(m).</summary>
        public static string MultS(double m)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:297-302 the cash-out pay: pay_of(bet, snapped_mult(rnd.mult)).</summary>
        public static long CashOutPay(long bet, double mult)
        {
            throw new NotImplementedException();
        }

        /// <summary>keno.gd:111-118 can: may this button be pressed now? <paramref name="live"/> = a round is flying
        /// (rnd not empty).</summary>
        public static bool Can(IReadOnlyList<int> picks, string bid, bool live)
        {
            throw new NotImplementedException();
        }

        /// <summary>keno.gd:121-138 act for the pick board: "n&lt;x&gt;" toggles x (erase, or append while under
        /// MAX_PICKS), "clear" empties it, "quick" re-picks as many numbers (5 when empty) with the table's _rng.
        /// "play" is not handled here.</summary>
        public static void Act(List<int> picks, string bid, GodotRng rng)
        {
            throw new NotImplementedException();
        }
    }
}
