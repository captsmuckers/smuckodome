using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>derby.gd:26 one row of <c>bets</c>: {"pid", "snail", "amt"}.</summary>
    public sealed class DerbyBet
    {
        public int Pid;
        public int Snail;
        public int Amt;
    }

    /// <summary>derby.gd:21-22 a race card: the posted odds (N:1) and the real win chances per snail.</summary>
    public sealed class DerbyCard
    {
        public List<int> Odds = new List<int>();
        public List<double> Strength = new List<double>();
    }

    /// <summary>derby.gd:436-459 a race: the winner and each snail's progress curve [(t, distance 0..1)].</summary>
    public sealed class DerbyRace
    {
        public int Winner;
        public List<List<(double T, double D)>> Curves = new List<List<(double T, double D)>>();
    }

    /// <summary>
    /// scripts/lobby/casino/derby.gd: the Snail Derby, the rules only (card L1-39 derby). Six snails; the server
    /// posts odds (2..8 to 1, about 90% back on every snail), draws the winner at those odds at post time, and makes
    /// up the race around it. A winning ticket pays amt * (odds + 1).
    /// Left out: the track, consoles, tote board and snail geometry (lane_z, snail_pos, con_c...), button-id parsing
    /// (con_of, bare), the commentary, drawing, networking, the casino/store.gd tally.
    /// </summary>
    public static class DerbyRules
    {
        /// <summary>derby.gd:18</summary>
        public const int N = 6;
        /// <summary>derby.gd:19</summary>
        public static readonly string[] Names = { "GARY", "SHELLY", "TURBO", "SIR SLIMES", "NUGGET", "DOT JR." };
        /// <summary>derby.gd:22</summary>
        public const int MinBet = 10;
        /// <summary>derby.gd:23</summary>
        public const int MaxBet = 100;
        /// <summary>derby.gd:24</summary>
        public const int StartBet = 25;
        /// <summary>derby.gd:25 seconds of betting between races.</summary>
        public const double CycleBets = 32.0;
        /// <summary>derby.gd:26 the winner's time.</summary>
        public const double Race = 20.0;
        /// <summary>derby.gd:27</summary>
        public const double Show = 8.0;
        /// <summary>derby.gd:28</summary>
        public const double Rtp = 0.9;
        /// <summary>derby.gd:29 no race card may return more than this.</summary>
        public const double RtpMax = 0.95;
        /// <summary>derby.gd:72 a photo finish: the runner-up this close (seconds) behind the winner.</summary>
        public const double Photo = 0.45;
        /// <summary>derby.gd:63 limit.</summary>
        public const int Limit = 500;

        /// <summary>derby.gd:353-381 _new_card: fresh odds for the next race (N draws of randf_range(0.4, 2.2)).</summary>
        public static DerbyCard NewCard(GodotRng rng)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:385-389 card_rtp: what every bet on a card returns: 1 / sum(1 / (odds + 1)).</summary>
        public static double CardRtp(IReadOnlyList<int> o)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:392-398 pick_winner: one randf() walked down the strengths.</summary>
        public static int PickWinner(GodotRng rng, IReadOnlyList<double> strength)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:403-430 _curve: a progress curve finishing at <paramref name="finish"/> s with up to 2 comedy
        /// stops. style: 0 even, 1 a closer, 2 a front-runner.</summary>
        public static List<(double T, double D)> Curve(GodotRng rng, double finish, int style = 0)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:436-459 _start_race: the winner is drawn at the posted odds, then the show is made up round it.</summary>
        public static DerbyRace StartRace(GodotRng rng, IReadOnlyList<double> strength)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:462-464 _finish_time: the time of the curve's last point.</summary>
        public static double FinishTime(IReadOnlyList<(double T, double D)> c)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:537-540 (tick) the first snail home: the lowest finish time, the first index on a tie.</summary>
        public static int FirstHome(IReadOnlyList<List<(double T, double D)>> curves)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:604-613 _state's "photo" during a race: the two best finish times under PHOTO + 0.01 apart.</summary>
        public static bool PhotoFinish(IReadOnlyList<List<(double T, double D)>> curves)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:221-233 at_time: where a snail is at time t of its curve (0..1 of the track).</summary>
        public static double AtTime(IReadOnlyList<(double T, double D)> curve, double t)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:236-240 resting: is the snail stopped at time t (a flat stretch short of the line)?</summary>
        public static bool Resting(IReadOnlyList<(double T, double D)> curve, double t)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:478-479 legal: a snail index as a whole number string (String.is_valid_int), 0..N-1.</summary>
        public static bool Legal(string kind)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:482-484 on_bet: always a new ticket.</summary>
        public static void OnBet(List<DerbyBet> bets, int pid, string kind, int amount)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:562-586 _resolve (the money): casino.settle(id, pid, amt, win ? amt * (odds[first] + 1) : 0, true)
        /// per ticket in order, returned as (pid, amt, pay, true); <paramref name="lastPaid"/> is cleared and gets each
        /// player who won something (pid -&gt; total won, in the order they first bet). Clears the bets.</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Resolve(List<DerbyBet> bets, IReadOnlyList<int> odds, int first, GdDict<int, int> lastPaid)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:618-627 my_state's derby_mine: this player's chips per snail.</summary>
        public static GdDict<int, int> Mine(IReadOnlyList<DerbyBet> bets, int pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>derby.gd:637-643 lab_rtp: races fresh cards and winners from the table's rng (1 chip on every snail).</summary>
        public static (double Rtp, bool Ok) LabRtp(GodotRng rng, int races)
        {
            throw new NotImplementedException();
        }
    }
}
