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
            return Array.IndexOf(Reds, n) >= 0;
        }

        /// <summary>roulette.gd:76-90 payout: what a bet of amt on sq pays back if the ball lands in n (0 = lost).</summary>
        public static int Payout(string sq, int n, int amt)
        {
            if (sq.StartsWith("n", StringComparison.Ordinal))
                return GdVar.Int(sq.Substring(1)) == n ? amt * 18 : 0;
            if (n == 0)
                return 0;
            bool win = false;
            switch (sq)
            {
                case "red": win = IsRed(n); break;
                case "black": win = !IsRed(n); break;
                case "odd": win = n % 2 == 1; break;
                case "even": win = n % 2 == 0; break;
                case "low": win = n <= 9; break;
                case "high": win = n >= 10; break;
            }
            return win ? amt * 2 : 0;
        }

        /// <summary>roulette.gd:93-96 label_of.</summary>
        public static string LabelOf(string sq)
        {
            if (sq.StartsWith("n", StringComparison.Ordinal))
                return sq.Substring(1);
            switch (sq)
            {
                case "red": return "RED";
                case "black": return "BLACK";
                case "odd": return "ODD";
                case "even": return "EVEN";
                case "low": return "1-9";
                case "high": return "10-18";
                default: return sq;
            }
        }

        /// <summary>roulette.gd:99-102 is_square (String.is_valid_int: optional leading + or -, then 1+ digits).</summary>
        public static bool IsSquare(string sq)
        {
            if (sq.StartsWith("n", StringComparison.Ordinal))
            {
                string r = sq.Substring(1);
                if (!IsValidInt(r))
                    return false;
                long v = GdVar.Int(r);
                return v >= 0 && v < N && GdFormat.Str(v) == r;
            }
            return sq == "red" || sq == "black" || sq == "odd" || sq == "even" || sq == "low" || sq == "high";
        }

        /// <summary>Godot String.is_valid_int: an optional sign, then one or more ASCII digits, nothing else.</summary>
        static bool IsValidInt(string s)
        {
            int i = 0;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
                i++;
            if (i >= s.Length)
                return false;
            for (; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }

        /// <summary>roulette.gd:561-562 square_of: a packed square code back to its id.</summary>
        public static string SquareOf(int code)
        {
            return code < 100 ? GdFormat.F("n%d", (long)code) : Outside[(int)GdMath.ClampI(code - 100, 0, Outside.Length - 1)][0];
        }

        /// <summary>roulette.gd:456-457 pick_pocket: <c>_rng.randi() % N</c>.</summary>
        public static int PickPocket(GodotRng rng)
        {
            return (int)(rng.Randi() % (uint)N);
        }

        /// <summary>roulette.gd:382-394 on_bet (the bet logic): add amount to this player's row on kind, or append a new
        /// row; the first bet starts the clock. Returns the new timer.</summary>
        public static double OnBet(List<RouletteBet> bets, int pid, string kind, int amount, double timer)
        {
            bool found = false;
            foreach (RouletteBet b in bets)
            {
                if (b.Pid == pid && b.Sq == kind)
                {
                    b.Amt += amount;
                    found = true;
                }
            }
            if (!found)
                bets.Add(new RouletteBet { Pid = pid, Sq = kind, Amt = amount });
            if (timer < 0.0)
                timer = BetTime;
            return timer;
        }

        /// <summary>roulette.gd:552-558 packed_bets: 3 ints per stack: square code (0-18 a number, 100+ an outside bet,
        /// 99 for an unknown outside id), amount, pid.</summary>
        public static List<int> PackedBets(IReadOnlyList<RouletteBet> bets)
        {
            var packed = new List<int>();
            foreach (RouletteBet b in bets)
            {
                string sq = b.Sq;
                int code;
                if (sq.StartsWith("n", StringComparison.Ordinal))
                    code = (int)GdVar.Int(sq.Substring(1));
                else
                {
                    int idx = -1;
                    for (int i = 0; i < Outside.Length; i++)
                    {
                        if (Outside[i][0] == sq)
                        {
                            idx = i;
                            break;
                        }
                    }
                    code = 100 + idx;
                }
                packed.Add(code);
                packed.Add(b.Amt);
                packed.Add(b.Pid);
            }
            return packed;
        }

        /// <summary>roulette.gd:449-453 all_ready: everyone with chips on the table (escrow &gt; 0) has pressed SPIN NOW.
        /// escrow = casino.escrow[id] (pid -&gt; chips held), null when the table has none.</summary>
        public static bool AllReady(GdDict<int, int>? escrow, ICollection<int> ready)
        {
            if (escrow == null)
                return true;
            foreach (var kv in escrow)
            {
                if (kv.Value > 0 && !ready.Contains(kv.Key))
                    return false;
            }
            return true;
        }

        /// <summary>roulette.gd:501-528 _resolve (the money): for every bet row in order, casino.settle(id, pid, amt,
        /// payout(sq, pocket, amt), false), returned as (pid, amt, pay, false). Pushes pocket to the front of last
        /// (kept to 10) and clears bets. (Flashes, callouts and sounds are left out.)</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Resolve(List<RouletteBet> bets, int pocket, List<int> last)
        {
            last.Insert(0, pocket);
            if (last.Count > 10)
                last.RemoveRange(10, last.Count - 10);
            var settles = new List<(int Pid, int Amt, int Pay, bool Flag)>();
            foreach (RouletteBet b in bets)
            {
                int pay = Payout(b.Sq, pocket, b.Amt);
                settles.Add((b.Pid, b.Amt, pay, false));
            }
            bets.Clear();
            return settles;
        }
    }
}
