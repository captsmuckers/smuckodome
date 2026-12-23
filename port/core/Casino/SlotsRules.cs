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
        public static readonly string[] Syms = { "CHERRY", "HORSESHOE", "DICE", "WHISKEY", "DIAMOND", "GOLDEN SKULL" };
        /// <summary>The symbols by id (the numbers on <see cref="Strips"/>; <see cref="HotDog"/> and <see cref="Toilet"/> are only the old
        /// names of ids 0 and 5): its name, more than one of it, and the picture or model a reel draws it with (Models/slots/...,
        /// none made yet).</summary>
        public static readonly (string Name, string Many, string Art)[] Symbols =
        {
            (Syms[0], "CHERRIES", "slots/cherry"), (Syms[1], "HORSESHOES", "slots/horseshoe"), (Syms[2], "DICE", "slots/dice"),
            (Syms[3], "WHISKEYS", "slots/whiskey"), (Syms[4], "DIAMONDS", "slots/diamond"), (Syms[5], "GOLDEN SKULLS", "slots/golden_skull"),
        };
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
            return Strips[r][(int)GdMath.PosMod(stop, N)];
        }

        /// <summary>slots.gd:247-248 names_of: the line's symbol names.</summary>
        public static List<string> NamesOf(IReadOnlyList<int> stops)
        {
            return new List<string> { Syms[Sym(0, stops[0])], Syms[Sym(1, stops[1])], Syms[Sym(2, stops[2])] };
        }

        /// <summary>slots.gd:251-252 roll_stops: three <c>rng.randi() % N</c>.</summary>
        public static List<int> RollStops(GodotRng rng)
        {
            return new List<int> { (int)(rng.Randi() % N), (int)(rng.Randi() % N), (int)(rng.Randi() % N) };
        }

        /// <summary>slots.gd:255-256 pack: 5 bits per stop.</summary>
        public static long Pack(IReadOnlyList<int> stops)
        {
            return stops[0] | (stops[1] << 5) | (stops[2] << 10);
        }

        /// <summary>slots.gd:259-260 unpack.</summary>
        public static List<int> Unpack(long code)
        {
            return new List<int> { (int)(code & 31), (int)((code >> 5) & 31), (int)((code >> 10) & 31) };
        }

        /// <summary>slots.gd:264-267 pays: multiplier for a line of symbol names (0 = lost; 3 toilets = -1: the jackpot).</summary>
        public static int Pays(IReadOnlyList<string> s)
        {
            if (s[0] == s[1] && s[1] == s[2])
                return Three[Array.IndexOf(Syms, s[0])];
            int dogs = 0;
            for (int i = 0; i < s.Count; i++)
                if (s[i] == Syms[HotDog])
                    dogs++;
            return Dogs[dogs];
        }

        /// <summary>slots.gd:271-274 stop_at: when reel r lands (seconds after the pull), for this line of names.</summary>
        public static double StopAt(int r, IReadOnlyList<string> s)
        {
            if (r < 2)
                return Stop[r];
            return Teases(s) ? TeaseStop : Stop[2];
        }

        /// <summary>slots.gd:277-278 teases: a pair of TEASE symbols on reels 1+2.</summary>
        public static bool Teases(IReadOnlyList<string> s)
        {
            return s[0] == s[1] && Array.IndexOf(Tease, Array.IndexOf(Syms, s[0])) >= 0;
        }

        /// <summary>slots.gd:283-291 near_miss: two of a 10x+ symbol on the line and the third right above or below the
        /// line on the reel that missed: the symbol id, or -1.</summary>
        public static int NearMiss(IReadOnlyList<int> stops)
        {
            int[] line = { Sym(0, stops[0]), Sym(1, stops[1]), Sym(2, stops[2]) };
            foreach (int s in Tease)
            {
                int count = 0;
                for (int i = 0; i < line.Length; i++)
                    if (line[i] == s)
                        count++;
                if (count != 2 || s == HotDog)
                    continue;
                int r = line[0] != s ? 0 : (line[1] != s ? 1 : 2);   // the reel that missed
                if (Sym(r, stops[r] + 1) == s || Sym(r, stops[r] - 1) == s)
                    return s;
            }
            return -1;
        }

        /// <summary>slots.gd:295-311 exact: the exact return of the paytable over all 8,000 stop combinations.</summary>
        public static SlotsExact Exact()
        {
            long paid = 0;
            long hits = 0;
            long jps = 0;
            for (int a = 0; a < N; a++)
                for (int b = 0; b < N; b++)
                    for (int c = 0; c < N; c++)
                    {
                        int k = Pays(NamesOf(new[] { a, b, c }));
                        if (k < 0)
                            jps++;
                        else if (k > 0)
                        {
                            paid += k;
                            hits++;
                        }
                    }
            double n = (double)(N * N * N);
            return new SlotsExact { Rtp = paid / n, Hit = hits / n, Jackpot1In = (long)(n / Math.Max(jps, 1)) };
        }

        /// <summary>slots.gd:314-356 lab_rtp: n seeded spins at the BETS mix through the same roll/pay code, with the pot.</summary>
        public static SlotsLab LabRtp(int n, long seedV = 777)
        {
            var rng = new GodotRng(seedV);
            long pot = JackpotSeed;
            long betSum = 0;
            long basePay = 0;
            long jpPaid = 0;
            long hits = 0;
            long near = 0;
            long tease = 0;
            long jps = 0;
            var top = new GdDict<int, int>();
            for (int k = 0; k < n; k++)
            {
                int bet = Bets[k % Bets.Length];
                betSum += bet;
                pot += (long)Math.Ceiling(bet * JackpotCut);   // double math: 100 * 0.03 is 3.0000000000000004 -> +4
                List<int> stops = RollStops(rng);
                List<string> s = NamesOf(stops);
                int m = Pays(s);
                if (Teases(s))
                    tease++;
                if (m < 0)
                {
                    long pay = pot * bet / Bets[Bets.Length - 1];
                    jpPaid += pay;
                    pot = Math.Max(JackpotSeed, pot - pay);
                    jps++;
                    hits++;
                }
                else if (m > 0)
                {
                    basePay += (long)bet * m;
                    hits++;
                    top[m] = top.Get(m, 0) + 1;
                }
                else if (NearMiss(stops) >= 0)
                    near++;
            }
            double rtp = (double)(basePay + jpPaid) / betSum;
            double hit = (double)hits / n;
            SlotsExact ex = Exact();
            bool ok = rtp > 0.93 && rtp < 0.985 && hit > 0.27 && hit < 0.36 && Math.Abs((double)basePay / betSum - ex.Rtp) < 0.01
                && ex.Rtp + JackpotCut < 0.98 && ex.Rtp > 0.9;
            return new SlotsLab
            {
                Rtp = GdMath.Snapped(rtp, 0.001),
                Base = GdMath.Snapped((double)basePay / betSum, 0.001),
                Exact = GdMath.Snapped(ex.Rtp, 0.0001),
                ExactHit = GdMath.Snapped(ex.Hit, 0.001),
                JackpotRtp = GdMath.Snapped((double)jpPaid / betSum, 0.001),
                Hit = GdMath.Snapped(hit, 0.001),
                NearMiss = GdMath.Snapped((double)near / n, 0.001),
                Tease = GdMath.Snapped((double)tease / n, 0.001),
                Jackpots = (int)jps,
                Jackpot1In = ex.Jackpot1In,
                WinsByMult = top,
                Ok = ok,
            };
        }

        /// <summary>slots.gd:391-394 on_bet's pot: the pot grows by ceil(amount * JACKPOT_CUT) on every pull.</summary>
        public static long JackpotAfterBet(long jackpot, int amount)
        {
            return jackpot + (long)Math.Ceiling(amount * JackpotCut);
        }

        /// <summary>slots.gd:496-522 _resolve (the money) for a spin of <paramref name="bet"/> landing on
        /// <paramref name="names"/> with the pot at <paramref name="jackpot"/>. A jackpot pays pot * bet / MAX_BET:
        /// int(pay * (1.0 - SPRAY)) settled directly (solo true), the rest sprayed; the pot drops to
        /// max(JACKPOT_SEED, pot - pay). Otherwise settle bet * mult (solo false).</summary>
        public static SlotsResult Resolve(long jackpot, int bet, IReadOnlyList<string> names)
        {
            int mult = Pays(names);
            var res = new SlotsResult { Mult = mult };
            if (mult == -1)
            {
                long pay = jackpot * bet / MaxBet;
                res.Jackpot = Math.Max(JackpotSeed, jackpot - pay);
                long direct = (long)(pay * (1.0 - Spray));   // truncates, like int(pay * (1.0 - SPRAY))
                res.Pay = direct;
                res.Solo = true;
                res.Sprayed = pay - direct;
            }
            else
            {
                res.Pay = (long)bet * mult;
                res.Solo = false;
                res.Jackpot = jackpot;
                res.Sprayed = 0;
            }
            return res;
        }

        /// <summary>slots.gd:525-536 _spray_out: the sprayed chips in SPRAY_N piles (each = max(1, chips / SPRAY_N), the
        /// last pile takes what's left). Each pile draws its angle then its distance from the table's _rng
        /// (randf_range(-1.2, 1.2), randf_range(1.5, 6.0)); returned as (chips, a, d). The floor position is layout.</summary>
        public static List<(long Chips, double A, double D)> SprayOut(GodotRng rng, long chips)
        {
            var outList = new List<(long Chips, double A, double D)>();
            long each = Math.Max(1, chips / SprayN);
            long left = chips;
            for (int k = 0; k < SprayN; k++)
            {
                long v = k < SprayN - 1 ? each : left;
                left -= v;
                float a = rng.RandfRange(-1.2f, 1.2f);
                float d = rng.RandfRange(1.5f, 6.0f);
                outList.Add((v, a, d));
            }
            return outList;
        }
    }
}
