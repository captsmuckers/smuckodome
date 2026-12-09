using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>
    /// The live HI-LO round (wing_machine.gd:36 <c>rnd</c> plus the keys hilo.gd:60-65 adds). A Dictionary mutated
    /// in place in GDScript: a class here. <c>null</c> stands for <c>rnd = {}</c> (no round).
    /// </summary>
    public sealed class HiloRound
    {
        /// <summary>"pid" (wing_machine.gd:229).</summary>
        public int Pid;
        /// <summary>"bet": the stake in escrow.</summary>
        public int Bet;
        /// <summary>"mult": what you'd cash out at (1.0 until the first right guess).</summary>
        public double Mult = 1.0;
        /// <summary>"step": right guesses so far.</summary>
        public int Step;
        /// <summary>"card": the card showing (0..51).</summary>
        public int Card;
        /// <summary>"prod": the product of the factors so far (1.0 before the first right guess).</summary>
        public double Prod = 1.0;
        /// <summary>"hist": the last cards shown (at most 7, oldest first).</summary>
        public List<int> Hist = new List<int>();
        /// <summary>"last": "deal", "same", "next", "right" or "wrong".</summary>
        public string Last = "";
    }

    /// <summary>A round ending: what wing_machine.gd passes to casino.settle(id, pid, bet, pay, true).</summary>
    public sealed class HiloSettle
    {
        public int Pid;
        public int Bet;
        public int Pay;
        /// <summary>"cash", "cap" (wing_machine.gd:290 cash_out) or "bust" (wing_machine.gd:310).</summary>
        public string Why = "";
    }

    /// <summary>
    /// scripts/lobby/casino/hilo.gd rules: the card maths, a round (deal, guess, cash out, bust) and the lab RTP
    /// simulation, plus the wing_machine.gd payout helpers it uses (snapped_mult, pay_of, mult_s).
    /// Every card is drawn from a full fresh deck: <c>rng.randi_range(0, 51)</c> on the machine's RandomNumberGenerator.
    /// </summary>
    public static class HiloRules
    {
        /// <summary>hilo.gd:17 EDGE: the house's one cut, on the first right guess.</summary>
        public const double Edge = 0.95;
        /// <summary>hilo.gd:18 CAP: multipliers cap here (cashed out for you).</summary>
        public const double Cap = 500.0;

        /// <summary>hilo.gd:33 rank: A=1 .. K=13.</summary>
        public static int Rank(int c)
        {
            return c % 13 + 1;
        }

        /// <summary>hilo.gd:37 factor: the fair factor of a guess on rank r (0.0 when it can't win).</summary>
        public static double Factor(int r, bool hi)
        {
            int n = hi ? (13 - r) : (r - 1);
            return n > 0 ? 12.0 / n : 0.0;
        }

        /// <summary>hilo.gd:43 chance: the next card beats this one (ties push), 0..1.</summary>
        public static double Chance(int r, bool hi)
        {
            return (double)(hi ? (13 - r) : (r - 1)) / 13.0;
        }

        /// <summary>hilo.gd:48 next_mult: the multiplier after a right guess from `prod`.</summary>
        public static double NextMult(double prod, int r, bool hi)
        {
            return Edge * prod * Factor(r, hi);
        }

        /// <summary>wing_machine.gd:331 snapped_mult: floored to 2 decimals.</summary>
        public static double SnappedMult(double m)
        {
            return System.Math.Floor(m * 100.0 + 0.0001) / 100.0;
        }

        /// <summary>wing_machine.gd:335 pay_of: floor(bet x snapped mult).</summary>
        public static int PayOf(int bet, double mult)
        {
            return (int)System.Math.Floor(bet * SnappedMult(mult) + 0.0001);
        }

        /// <summary>wing_machine.gd:339 mult_s: "x1.34", or "x123" from 100 up.</summary>
        public static string MultS(double m)
        {
            return m < 100.0 ? GdFormat.F("x%.2f", m) : GdFormat.F("x%d", (long)m);
        }

        /// <summary>wing_machine.gd:228 on_bet + hilo.gd:60 begin: the bet is in escrow, the first card turns up.</summary>
        public static HiloRound Begin(int pid, int bet, GodotRng rng)
        {
            var r = new HiloRound { Pid = pid, Bet = bet, Mult = 1.0, Step = 0 };
            int c = rng.RandiRange(0, 51);
            r.Card = c;
            r.Prod = 1.0;
            r.Hist = new List<int> { c };
            r.Last = "deal";
            return r;
        }

        /// <summary>hilo.gd:68 can: may this button be pressed now? (rnd null = no round.)</summary>
        public static bool Can(HiloRound? rnd, string bid)
        {
            switch (bid)
            {
                case "play":
                    return rnd == null;
                case "hi":
                case "lo":
                    return rnd != null && Factor(Rank(rnd.Card), bid == "hi") >= 1.0;
                case "cash":
                    return rnd != null && rnd.Step > 0;
            }
            return false;
        }

        /// <summary>
        /// hilo.gd:90 guess: the next card flips up. Returns null while the round goes on, or the settlement when it
        /// ends (a capped win: cash_out("cap"); a wrong guess: bust()). The caller then drops the round.
        /// </summary>
        public static HiloSettle? Guess(HiloRound rnd, bool hi, GodotRng rng)
        {
            int r = Rank(rnd.Card);
            if (Factor(r, hi) < 1.0)
                return null;
            int c = rng.RandiRange(0, 51);
            int r2 = Rank(c);
            rnd.Card = c;
            rnd.Hist.Add(c);
            if (rnd.Hist.Count > 7)
                rnd.Hist.RemoveAt(0);
            if (r2 == r || Factor(r, hi) == 1.0)
            {
                rnd.Last = r2 == r ? "same" : "next";
                return null;
            }
            if ((r2 > r) == hi)
            {
                rnd.Prod = rnd.Prod * Factor(r, hi);
                rnd.Mult = Edge * rnd.Prod;
                rnd.Step = rnd.Step + 1;
                rnd.Last = "right";
                if (rnd.Mult >= Cap)
                {
                    rnd.Mult = Cap;
                    return CashOut(rnd, "cap");
                }
                return null;
            }
            rnd.Last = "wrong";
            return Bust(rnd);
        }

        /// <summary>wing_machine.gd:290 cash_out: pays floor(bet x snapped mult).</summary>
        public static HiloSettle CashOut(HiloRound rnd, string why = "cash")
        {
            double mult = SnappedMult(rnd.Mult);
            return new HiloSettle { Pid = rnd.Pid, Bet = rnd.Bet, Pay = PayOf(rnd.Bet, mult), Why = why };
        }

        /// <summary>wing_machine.gd:310 bust: the stake stays with the house (pay 0).</summary>
        public static HiloSettle Bust(HiloRound rnd, string why = "bust")
        {
            return new HiloSettle { Pid = rnd.Pid, Bet = rnd.Bet, Pay = 0, Why = why };
        }

        /// <summary>hilo.gd:128 lab_rtp: n random rounds with the server's maths. Keys "rounds", "rtp", "cashed".</summary>
        public static (int Rounds, double Rtp, double Cashed) LabRtp(int n, long seedV = 31)
        {
            var r = new GodotRng(seedV);
            long bet = 0;
            long paid = 0;
            int wins = 0;
            for (int i = 0; i < n; i++)
            {
                int b = 10 + 5 * r.RandiRange(0, 18);
                bet += b;
                double prod = 1.0;
                int steps = 0;
                int target = r.RandiRange(1, 5);
                int c = r.RandiRange(0, 51);
                bool alive = true;
                while (alive && steps < target)
                {
                    int rk = Rank(c);
                    bool hi = rk != 7 ? rk < 7 : r.Randf() < 0.5;
                    if (r.Randf() < 0.03 && Factor(rk, !hi) > 1.0)
                        hi = !hi;
                    int c2 = r.RandiRange(0, 51);
                    int r2 = Rank(c2);
                    c = c2;
                    if (r2 == rk || Factor(rk, hi) == 1.0)
                        continue;
                    if ((r2 > rk) == hi)
                    {
                        prod *= Factor(rk, hi);
                        steps += 1;
                        if (Edge * prod >= Cap)
                        {
                            prod = Cap / Edge;
                            break;
                        }
                    }
                    else
                    {
                        alive = false;
                    }
                }
                if (alive)
                {
                    paid += PayOf(b, Edge * prod);
                    wins += 1;
                }
            }
            return (n, (double)paid / bet, (double)wins / n);
        }
    }
}
