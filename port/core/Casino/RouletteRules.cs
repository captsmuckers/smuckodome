using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>roulette.gd:34 one row of <c>bets</c>: {"pid", "sq", "amt"} (the colour is visual only, left out).</summary>
    public sealed class RouletteBet
    {
        public int Pid;
        public string Sq = "";
        public int Amt;
    }

    /// <summary>
    /// scripts/lobby/casino/roulette.gd: THE BIG WHEEL OF MAYBE, the rules only (card L1-39 roulette).
    /// 0 and 1..18. A number pays 17:1 (18 back); RED/BLACK, ODD/EVEN, 1-9/10-18 pay 1:1 (2 back); 0 takes the even bets.
    /// Geometry (felt squares, consoles, desk frames), drawing and the networking are left for the phase 5 table.
    /// </summary>
    public static class RouletteRules
    {
        /// <summary>roulette.gd:18</summary>
        public const int N = 19;
        /// <summary>roulette.gd:19 pockets round the wheel.</summary>
        public static readonly int[] Order = { 0, 11, 4, 15, 2, 13, 6, 17, 8, 1, 12, 5, 16, 3, 14, 7, 18, 9, 10 };
        /// <summary>roulette.gd:20</summary>
        public static readonly int[] Reds = { 1, 3, 5, 7, 9, 12, 14, 16, 18 };
        /// <summary>roulette.gd:21</summary>
        public const int MinBet = 10;
        /// <summary>roulette.gd:22</summary>
        public const int MaxBet = 100;
        /// <summary>roulette.gd:23</summary>
        public const int StartBet = 25;
        /// <summary>roulette.gd:24 once the first chip is down.</summary>
        public const double BetTime = 20.0;
        /// <summary>roulette.gd:25 SPIN NOW: the whistle this soon.</summary>
        public const double Hurry = 3.0;
        /// <summary>roulette.gd:26</summary>
        public const double SpinTime = 7.5;
        /// <summary>roulette.gd:27</summary>
        public const double ShowTime = 4.0;
        /// <summary>roulette.gd:28-29 OUTSIDE: [id, label] (the colours are visual, left out).</summary>
        public static readonly string[][] Outside =
        {
            new[] { "red", "RED" }, new[] { "black", "BLACK" }, new[] { "odd", "ODD" },
            new[] { "even", "EVEN" }, new[] { "low", "1-9" }, new[] { "high", "10-18" },
        };

        /// <summary>roulette.gd:72-73 is_red.</summary>
        public static bool IsRed(int n)
        {
            throw new NotImplementedException();
        }

        /// <summary>roulette.gd:76-90 payout: what a bet of amt on sq pays back if the ball lands in n (0 = lost).</summary>
        public static int Payout(string sq, int n, int amt)
        {
            throw new NotImplementedException();
        }

        /// <summary>roulette.gd:93-96 label_of.</summary>
        public static string LabelOf(string sq)
        {
            throw new NotImplementedException();
        }

        /// <summary>roulette.gd:99-102 is_square (String.is_valid_int: optional leading + or -, then 1+ digits).</summary>
        public static bool IsSquare(string sq)
        {
            throw new NotImplementedException();
        }

        /// <summary>roulette.gd:561-562 square_of: a packed square code back to its id.</summary>
        public static string SquareOf(int code)
        {
            throw new NotImplementedException();
        }

        /// <summary>roulette.gd:456-457 pick_pocket: <c>_rng.randi() % N</c>.</summary>
        public static int PickPocket(GodotRng rng)
        {
            throw new NotImplementedException();
        }

        /// <summary>roulette.gd:382-394 on_bet (the bet logic): add amount to this player's row on kind, or append a new
        /// row; the first bet starts the clock. Returns the new timer.</summary>
        public static double OnBet(List<RouletteBet> bets, int pid, string kind, int amount, double timer)
        {
            throw new NotImplementedException();
        }

        /// <summary>roulette.gd:552-558 packed_bets: 3 ints per stack: square code (0-18 a number, 100+ an outside bet,
        /// 99 for an unknown outside id), amount, pid.</summary>
        public static List<int> PackedBets(IReadOnlyList<RouletteBet> bets)
        {
            throw new NotImplementedException();
        }

        /// <summary>roulette.gd:449-453 all_ready: everyone with chips on the table (escrow &gt; 0) has pressed SPIN NOW.
        /// escrow = casino.escrow[id] (pid -&gt; chips held), null when the table has none.</summary>
        public static bool AllReady(GdDict<int, int>? escrow, ICollection<int> ready)
        {
            throw new NotImplementedException();
        }

        /// <summary>roulette.gd:501-528 _resolve (the money): for every bet row in order, casino.settle(id, pid, amt,
        /// payout(sq, pocket, amt), false), returned as (pid, amt, pay, false). Pushes pocket to the front of last
        /// (kept to 10) and clears bets. (Flashes, callouts and sounds are left out.)</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Resolve(List<RouletteBet> bets, int pocket, List<int> last)
        {
            throw new NotImplementedException();
        }
    }
}
