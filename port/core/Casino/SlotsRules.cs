using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>slots.gd:295-311 what exact() returns.</summary>
    public sealed class SlotsExact
    {
        public double Rtp;
        public double Hit;
        public long Jackpot1In;
    }

    /// <summary>slots.gd:314-356 what lab_rtp returns.</summary>
    public sealed class SlotsLab
    {
        public double Rtp;
        public double Base;
        public double Exact;
        public double ExactHit;
        public double JackpotRtp;
        public double Hit;
        public double NearMiss;
        public double Tease;
        public int Jackpots;
        public long Jackpot1In;
        /// <summary>multiplier -&gt; wins, in the order first hit.</summary>
        public GdDict<int, int> WinsByMult = new GdDict<int, int>();
        public bool Ok;
    }

    /// <summary>What _resolve settles for one spin (slots.gd:496-522).</summary>
    public sealed class SlotsResult
    {
        /// <summary>pays(names): 0 lost, -1 the jackpot, else x bet.</summary>
        public int Mult;
        /// <summary>The casino.settle pay (the direct part of a jackpot).</summary>
        public long Pay;
        /// <summary>The casino.settle solo flag (true for the jackpot, false otherwise).</summary>
        public bool Solo;
        /// <summary>The pot after the spin.</summary>
        public long Jackpot;
        /// <summary>A jackpot's chips sprayed on the floor (pay - direct); 0 otherwise.</summary>
        public long Sprayed;
    }

    /// <summary>
    /// scripts/lobby/casino/slots.gd: the slot machines, the rules only (card L1-39 slots). Three 20-stop reels, one
    /// line; THREE[sym] x bet for three of a kind (three toilets = the progressive jackpot, bet / MAX_BET of the pot,
    /// 80% paid, 20% sprayed on the floor for the winner), DOGS[count] x bet for hot dogs anywhere on the line.
    /// Left out: cabinets, reels and lights (drawing), reel_p/_rem (client reel animation), the spray chips' floor
    /// positions (layout), the drunk button miss (unseeded global randf), machine claiming (buttons), networking.
    /// </summary>
    public static class SlotsRules
    {
        /// <summary>slots.gd:22</summary>
        public const int HotDog = 0;
        /// <summary>slots.gd:27</summary>
        public const int Toilet = 5;
        /// <summary>slots.gd:28</summary>
        public static readonly string[] Syms = { "HOT DOG", "DONUT", "PIE", "BURGER", "CAKE", "TOILET" };
        /// <summary>slots.gd:32-35 the three reel strips (symbol ids).</summary>
        public static readonly int[][] Strips =
        {
            new[] { 2, 1, 4, 2, 0, 1, 2, 4, 5, 4, 1, 2, 3, 1, 2, 4, 0, 2, 1, 3 },
            new[] { 4, 5, 4, 1, 2, 3, 1, 2, 4, 0, 2, 1, 3, 2, 1, 4, 2, 0, 1, 2 },
            new[] { 1, 3, 1, 0, 3, 1, 2, 3, 1, 4, 5, 1, 3, 1, 0, 3, 1, 2, 3, 1 },
        };
        /// <summary>slots.gd:36</summary>
        public const int N = 20;
        /// <summary>slots.gd:37 3 of a kind on the line (x bet; -1 = the jackpot).</summary>
        public static readonly int[] Three = { 10, 5, 8, 15, 30, -1 };
        /// <summary>slots.gd:38 1 or 2 hot dogs anywhere on the line.</summary>
        public static readonly int[] Dogs = { 0, 2, 4 };
        /// <summary>slots.gd:39 a pair of these on reels 1+2 slows reel 3 down.</summary>
        public static readonly int[] Tease = { 0, 3, 4, 5 };
        /// <summary>slots.gd:40 the odds lab's bet mix.</summary>
        public static readonly int[] Bets = { 10, 25, 50, 100 };
        /// <summary>slots.gd:41</summary>
        public const int MinBet = 10;
        /// <summary>slots.gd:42 a jackpot pays bet / MAX_BET of the pot.</summary>
        public const int MaxBet = 100;
        /// <summary>slots.gd:43</summary>
        public const int StartBet = 25;
        /// <summary>slots.gd:44</summary>
        public const int JackpotSeed = 5000;
        /// <summary>slots.gd:45</summary>
        public const double JackpotCut = 0.03;
        /// <summary>slots.gd:46</summary>
        public const double Spray = 0.2;
        /// <summary>slots.gd:47</summary>
        public const int SprayN = 16;
        /// <summary>slots.gd:48 seconds after the pull each reel lands.</summary>
        public static readonly double[] Stop = { 0.7, 1.1, 1.5 };
        /// <summary>slots.gd:49</summary>
        public const double TeaseStop = 2.3;

        /// <summary>slots.gd:243-244 sym: the symbol id at a stop of reel r (posmod N).</summary>
        public static int Sym(int r, int stop)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:247-248 names_of: the line's symbol names.</summary>
        public static List<string> NamesOf(IReadOnlyList<int> stops)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:251-252 roll_stops: three <c>rng.randi() % N</c>.</summary>
        public static List<int> RollStops(GodotRng rng)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:255-256 pack: 5 bits per stop.</summary>
        public static long Pack(IReadOnlyList<int> stops)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:259-260 unpack.</summary>
        public static List<int> Unpack(long code)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:264-267 pays: multiplier for a line of symbol names (0 = lost; 3 toilets = -1: the jackpot).</summary>
        public static int Pays(IReadOnlyList<string> s)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:271-274 stop_at: when reel r lands (seconds after the pull), for this line of names.</summary>
        public static double StopAt(int r, IReadOnlyList<string> s)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:277-278 teases: a pair of TEASE symbols on reels 1+2.</summary>
        public static bool Teases(IReadOnlyList<string> s)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:283-291 near_miss: two of a 10x+ symbol on the line and the third right above or below the
        /// line on the reel that missed: the symbol id, or -1.</summary>
        public static int NearMiss(IReadOnlyList<int> stops)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:295-311 exact: the exact return of the paytable over all 8,000 stop combinations.</summary>
        public static SlotsExact Exact()
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:314-356 lab_rtp: n seeded spins at the BETS mix through the same roll/pay code, with the pot.</summary>
        public static SlotsLab LabRtp(int n, long seedV = 777)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:391-394 on_bet's pot: the pot grows by ceil(amount * JACKPOT_CUT) on every pull.</summary>
        public static long JackpotAfterBet(long jackpot, int amount)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:496-522 _resolve (the money) for a spin of <paramref name="bet"/> landing on
        /// <paramref name="names"/> with the pot at <paramref name="jackpot"/>. A jackpot pays pot * bet / MAX_BET:
        /// int(pay * (1.0 - SPRAY)) settled directly (solo true), the rest sprayed; the pot drops to
        /// max(JACKPOT_SEED, pot - pay). Otherwise settle bet * mult (solo false).</summary>
        public static SlotsResult Resolve(long jackpot, int bet, IReadOnlyList<string> names)
        {
            throw new NotImplementedException();
        }

        /// <summary>slots.gd:525-536 _spray_out: the sprayed chips in SPRAY_N piles (each = max(1, chips / SPRAY_N), the
        /// last pile takes what's left). Each pile draws its angle then its distance from the table's _rng
        /// (randf_range(-1.2, 1.2), randf_range(1.5, 6.0)); returned as (chips, a, d). The floor position is layout.</summary>
        public static List<(long Chips, double A, double D)> SprayOut(GodotRng rng, long chips)
        {
            throw new NotImplementedException();
        }
    }
}
