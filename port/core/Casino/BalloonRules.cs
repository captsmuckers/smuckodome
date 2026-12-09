using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>balloon.gd:33 one player's bet in the round: {"bet", "st" (station), "out" (0 = still in, else the cash-out multiplier)}.</summary>
    public sealed class BalloonBet
    {
        public int Bet;
        public int St;
        public double Out;
    }

    /// <summary>The table's rule state (balloon.gd:28-37).</summary>
    public sealed class BalloonTable
    {
        /// <summary>balloon.gd:28 idle -&gt; bets -&gt; up -&gt; pop -&gt; idle.</summary>
        public string Phase = "idle";
        /// <summary>balloon.gd:30 seconds since lift-off.</summary>
        public double TUp;
        /// <summary>balloon.gd:31 the pop point (server only).</summary>
        public double PopAt = 1.0;
        /// <summary>balloon.gd:32 pid -&gt; bet, in the order they bet.</summary>
        public GdDict<int, BalloonBet> Bets = new GdDict<int, BalloonBet>();
        /// <summary>balloon.gd:33 station -&gt; pid (0 = free).</summary>
        public int[] SeatOf = { 0, 0, 0, 0 };
        /// <summary>balloon.gd:35 labs: the next round's pop point (-1 = roll it).</summary>
        public double ForcePop = -1.0;
    }

    /// <summary>balloon.gd:63-80 what lab_rtp returns.</summary>
    public sealed class BalloonLab
    {
        public int Rounds;
        public double Rtp;
        public double Won;
        public double Instant;
    }

    /// <summary>
    /// scripts/lobby/casino/balloon.gd: BALLOON POP, the rules only (card L1-39 balloon). A crash game: the multiplier
    /// rises as e^(RATE t); the server's pop point is EDGE / u (u uniform); cash out before it pops to win
    /// floor(bet x multiplier). Four stations; nobody can press another player's station (owner_of, button_enabled).
    /// Left out: positions and station frames (centre, station_xf, stand_pos, desk_at, sd_*, on_sd, zone_at), the
    /// walk-away / disconnect handling in tick (it needs the players), _radius and every drawing function, networking.
    /// </summary>
    public static class BalloonRules
    {
        /// <summary>balloon.gd:15</summary>
        public const double Edge = 0.95;
        /// <summary>balloon.gd:16 the multiplier is e^(RATE x seconds).</summary>
        public const double Rate = 0.12;
        /// <summary>balloon.gd:17</summary>
        public const double Cap = 100.0;
        /// <summary>balloon.gd:18</summary>
        public const double BetT = 6.0;
        /// <summary>balloon.gd:19</summary>
        public const double PopT = 3.5;
        /// <summary>balloon.gd:20</summary>
        public const int Stations = 4;
        /// <summary>balloon.gd:23</summary>
        public const int MinBet = 10;
        /// <summary>balloon.gd:24</summary>
        public const int MaxBet = 250;
        /// <summary>balloon.gd:25</summary>
        public const int StartBet = 25;

        /// <summary>balloon.gd:49-50 mult_at: the multiplier t seconds after lift-off (2 decimals, floored, capped).</summary>
        public static double MultAt(double t)
        {
            throw new NotImplementedException();
        }

        /// <summary>balloon.gd:54-55 pop_point: the pop multiplier for a uniform u in (0, 1].</summary>
        public static double PopPoint(double u)
        {
            throw new NotImplementedException();
        }

        /// <summary>balloon.gd:58-59 pay_of: int(floor(bet * m + 0.0001)).</summary>
        public static int PayOf(int bet, double m)
        {
            throw new NotImplementedException();
        }

        /// <summary>balloon.gd:63-80 lab_rtp: n seeded rounds against a random cash-out target.</summary>
        public static BalloonLab LabRtp(int n, long seedV = 71)
        {
            throw new NotImplementedException();
        }

        /// <summary>balloon.gd:341-348 _start: lift-off; the pop point is force_pop (labs, when &gt;= 1.0) or
        /// pop_point(1.0 - randf()) (no draw when forced).</summary>
        public static void Start(BalloonTable t, GodotRng rng)
        {
            throw new NotImplementedException();
        }

        /// <summary>balloon.gd:172-173 betting_open.</summary>
        public static bool BettingOpen(BalloonTable t)
        {
            throw new NotImplementedException();
        }

        /// <summary>balloon.gd:199-203 _split: "s&lt;i&gt;.&lt;key&gt;" -&gt; (i, key), or (-1, "").</summary>
        public static (int Station, string Key) Split(string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>balloon.gd:207-212 owner_of: a station is someone's while their chips ride on the round from it.</summary>
        public static int OwnerOf(BalloonTable t, string place)
        {
            throw new NotImplementedException();
        }

        /// <summary>balloon.gd:215-229 button_enabled: may pid press bid now?</summary>
        public static bool ButtonEnabled(BalloonTable t, int pid, string bid)
        {
            throw new NotImplementedException();
        }

        /// <summary>balloon.gd:261-278 cash_out at the current multiplier: returns the pay (0 = too late or not in) and,
        /// when it pays, marks the bet out. <paramref name="settled"/> is true when casino.settle(id, pid, bet, pay, true)
        /// is called; <paramref name="callout"/> the High Rollers line at x20 or more (else null).</summary>
        public static int CashOut(BalloonTable t, int pid, string pname, out bool settled, out string? callout)
        {
            throw new NotImplementedException();
        }
    }
}
