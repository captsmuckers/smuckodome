using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>The live CROSS THE STREET round (wing_machine.gd:36 <c>rnd</c>: {"pid", "bet", "mult", "step"}, plus
    /// "bonk" when a car got you). <c>null</c> stands for <c>rnd = {}</c>.</summary>
    public sealed class CrossRound
    {
        public int Pid;
        public int Bet;
        public double Mult = 1.0;
        /// <summary>Lanes crossed so far.</summary>
        public int Step;
        /// <summary>The lane where a car bonked you (-1 = not bonked).</summary>
        public int Bonk = -1;
    }

    /// <summary>wing_machine.gd:39 st: the machine's tally.</summary>
    public sealed class CrossStats
    {
        public long Rounds;
        public long Bet;
        public long Paid;
        public long Cashouts;
        public long Busts;
    }

    /// <summary>A round ending: casino.settle(id, pid, bet, pay, true), and whether casino.pity_check(pid) follows.</summary>
    public sealed class CrossSettle
    {
        public int Pid;
        public int Bet;
        public long Pay;
        /// <summary>"cash", "made" or "bonk".</summary>
        public string Why = "";
        /// <summary>A bust left the player under MIN_BET chips: the casino's pity check runs.</summary>
        public bool Pity;
    }

    /// <summary>
    /// scripts/lobby/casino/cross.gd: CROSS THE STREET (card L1-39 cross, ported). Eight lanes; lane k bonks you with
    /// chance BONK[k]; after k lanes the stake is worth EDGE / prod(1 - BONK) (x bet). The wing_machine.gd round
    /// plumbing it uses (on_bet, cash_out, bust, snapped_mult, pay_of, mult_s) is copied here so the class stands alone.
    /// Left out: the street geometry (st_n, st_d, on_street, lane_a), the kid and cars (drawing), the console and LED,
    /// the cash-out flash and callout (needs Chips.fmt; a cross multiplier never reaches x20 anyway: x9.6 tops),
    /// networking.
    /// </summary>
    public static class CrossRules
    {
        /// <summary>cross.gd:13</summary>
        public const int Lanes = 8;
        /// <summary>cross.gd:14</summary>
        public const double Edge = 0.95;
        /// <summary>cross.gd:15 the chance each lane's car bonks you.</summary>
        public static readonly double[] Bonk = { 0.10, 0.12, 0.15, 0.18, 0.20, 0.25, 0.30, 0.35 };
        /// <summary>wing_machine.gd:7</summary>
        public const int MinBet = 10;
        /// <summary>wing_machine.gd:8</summary>
        public const int MaxBet = 100;

        /// <summary>cross.gd:30-34 mult_at: the multiplier after k lanes (1.0 before the first).</summary>
        public static double MultAt(int k)
        {
            double p = 1.0;
            for (int i = 0; i < k; i++)
                p *= 1.0 - Bonk[i];
            return k > 0 ? Edge / p : 1.0;
        }

        /// <summary>cross.gd:37-40 _bonk: the labs' forced outcome (popped from the front) or one randf() &lt; BONK[lane].</summary>
        public static bool BonkAt(GodotRng rng, List<bool> force, int lane)
        {
            if (force.Count > 0)
            {
                bool f = force[0];
                force.RemoveAt(0);
                return f;
            }
            return rng.Randf() < Bonk[lane];
        }

        /// <summary>cross.gd:43-63 lab_rtp: n seeded rounds walking to a random target lane.</summary>
        public static (int Rounds, double Rtp, int MadeIt) LabRtp(int n, long seedV = 61)
        {
            var r = new GodotRng(seedV);
            long bet = 0;
            long paid = 0;
            int made = 0;
            for (int i = 0; i < n; i++)
            {
                int b = 10 + 5 * r.RandiRange(0, 18);
                int target = r.RandiRange(1, Lanes);
                bet += b;
                int k = 0;
                bool ok = true;
                while (ok && k < target)
                {
                    if (r.Randf() < Bonk[k])
                        ok = false;
                    else
                        k += 1;
                }
                if (ok)
                {
                    paid += PayOf(b, MultAt(k));
                    made += k == Lanes ? 1 : 0;
                }
            }
            return (n, (double)paid / bet, made);
        }

        /// <summary>wing_machine.gd:228-233 on_bet: the bet is in escrow, the round starts.</summary>
        public static CrossRound OnBet(CrossStats st, int pid, int amount)
        {
            st.Rounds += 1;
            st.Bet += amount;
            return new CrossRound { Pid = pid, Bet = amount, Mult = 1.0, Step = 0 };
        }

        /// <summary>cross.gd:68-77 can.</summary>
        public static bool Can(CrossRound? rnd, string bid)
        {
            bool on = rnd != null;
            switch (bid)
            {
                case "play":
                    return !on;
                case "step":
                    return on;
                case "cash":
                    return on && rnd!.Step > 0;
            }
            return false;
        }

        /// <summary>cross.gd:89-102 step: cross the next lane. null = the round goes on; else the settlement (a bonk:
        /// bust "bonk"; the far side: cash_out "made"). The caller drops the round when it ends.
        /// <paramref name="chipsOfPid"/> = casino.chips_of(pid) after the settle (for the pity check).</summary>
        public static CrossSettle? Step(CrossRound rnd, GodotRng rng, List<bool> force, CrossStats st, long chipsOfPid)
        {
            int lane = rnd.Step;
            if (BonkAt(rng, force, lane))
            {
                rnd.Bonk = lane;
                return Bust(rnd, st, chipsOfPid, "bonk");
            }
            rnd.Step = lane + 1;
            rnd.Mult = MultAt(rnd.Step);
            if (rnd.Step >= Lanes)
                return CashOut(rnd, st, "made");
            return null;
        }

        /// <summary>wing_machine.gd:297-315 cash_out: pays pay_of(bet, snapped_mult(mult)).</summary>
        public static CrossSettle CashOut(CrossRound rnd, CrossStats st, string why = "cash")
        {
            long pay = PayOf(rnd.Bet, SnappedMult(rnd.Mult));
            st.Paid += pay;
            st.Cashouts += 1;
            return new CrossSettle { Pid = rnd.Pid, Bet = rnd.Bet, Pay = pay, Why = why };
        }

        /// <summary>wing_machine.gd:318-328 bust: the stake stays with the house; a pity check under MIN_BET chips.</summary>
        public static CrossSettle Bust(CrossRound rnd, CrossStats st, long chipsOfPid, string why = "bust")
        {
            st.Busts += 1;
            return new CrossSettle { Pid = rnd.Pid, Bet = rnd.Bet, Pay = 0, Why = why, Pity = chipsOfPid < MinBet };
        }

        /// <summary>cross.gd:105-108 view: {} with no round, else {"bonk": lane or -1}.</summary>
        public static GdDict<string, object?> View(CrossRound? rnd)
        {
            var v = new GdDict<string, object?>();
            if (rnd != null)
                v["bonk"] = (long)rnd.Bonk;
            return v;
        }

        /// <summary>wing_machine.gd:331-332 snapped_mult: floorf(m * 100.0 + 0.0001) / 100.0.</summary>
        public static double SnappedMult(double m)
        {
            return Math.Floor(m * 100.0 + 0.0001) / 100.0;
        }

        /// <summary>wing_machine.gd:335-336 pay_of: int(floor(bet * snapped_mult(mult) + 0.0001)).</summary>
        public static long PayOf(long bet, double mult)
        {
            return (long)Math.Floor(bet * SnappedMult(mult) + 0.0001);
        }

        /// <summary>wing_machine.gd:339-340 mult_s: "x%.2f" under 100, else "x%d" of int(m).</summary>
        public static string MultS(double m)
        {
            return m < 100.0 ? GdFormat.F("x%.2f", m) : GdFormat.F("x%d", (long)m);
        }
    }
}
