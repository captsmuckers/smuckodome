using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    /// <summary>wing_machine.gd:36 the live round <c>rnd</c>: {"pid", "bet", "mult", "step"} (null = <c>{}</c>, no round).
    /// Each Rec Room game adds its own keys on top.</summary>
    public sealed class WingRound
    {
        public int Pid;
        public int Bet;
        public double Mult = 1.0;
        public int Step;
    }

    /// <summary>wing_machine.gd:39 st: the machine's tally.</summary>
    public sealed class WingStats
    {
        public long Rounds;
        public long Bet;
        public long Paid;
        public long Cashouts;
        public long Busts;
    }

    /// <summary>A round ending: casino.settle(id, pid, bet, pay, true), the High Rollers callout (x20 or more, else
    /// null) and whether casino.pity_check(pid) runs (a bust leaving the player under MIN_BET chips).</summary>
    public sealed class WingSettle
    {
        public int Pid;
        public int Bet;
        public long Pay;
        public string? Callout;
        public bool Pity;
    }

    /// <summary>
    /// scripts/lobby/casino/wing_machine.gd: the base of the Rec Room machines (keno, hilo, balloon's helpers, climb,
    /// cross), the rules only (card L1-39 wing_machine): the round's money (on_bet, cash_out, bust, walk_away,
    /// cash_up), the multiplier rounding and pay (snapped_mult, pay_of), mult_s, and Chips.fmt (chips.gd:204, copied
    /// so the class stands alone).
    /// Left out: the console and LED (desk_n, desk_d, on_desk, desk_btn, build_led, led_*), the kid model, pop-ups,
    /// coins, the camera, the player/range checks in tick (they need the players), owner_of (needs the button zones),
    /// networking.
    /// </summary>
    public static class WingMachineRules
    {
        /// <summary>wing_machine.gd:21</summary>
        public const int MinBet = 10;
        /// <summary>wing_machine.gd:22</summary>
        public const int MaxBet = 100;
        /// <summary>wing_machine.gd:23</summary>
        public const int StartBet = 25;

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

        /// <summary>chips.gd:204-210 fmt: thousands commas, "-" in front of a negative.</summary>
        public static string Fmt(long n)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:215-216 betting_open: no round going.</summary>
        public static bool BettingOpen(WingRound? rnd)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:223-224 legal.</summary>
        public static bool Legal(string kind)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:228-233 on_bet: the bet is in escrow, the round starts.</summary>
        public static WingRound OnBet(WingStats st, int pid, int amount)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:297-315 cash_out: the round is won at its multiplier (snapped to 2 decimals):
        /// pays pay_of(bet, mult). null (= 0 paid) with no round. The caller then drops the round.</summary>
        public static WingSettle? CashOut(WingRound? rnd, WingStats st, string pname, string title)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:318-328 bust: the stake stays with the house (pay 0); a pity check under MIN_BET.
        /// null with no round.</summary>
        public static WingSettle? Bust(WingRound? rnd, WingStats st, long chipsOfPid)
        {
            throw new NotImplementedException();
        }

        /// <summary>wing_machine.gd:365-370 walk_away (and cash_up, :380): cash out what you've got; the stake back
        /// (mult 1.0) before your first step.</summary>
        public static WingSettle? WalkAway(WingRound? rnd, WingStats st, string pname, string title)
        {
            throw new NotImplementedException();
        }
    }
}
