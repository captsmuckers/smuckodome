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
            return Math.Min(Cap, Math.Floor(Math.Exp(Rate * Math.Max(0.0, t)) * 100.0 + 0.0001) / 100.0);
        }

        /// <summary>balloon.gd:54-55 pop_point: the pop multiplier for a uniform u in (0, 1].</summary>
        public static double PopPoint(double u)
        {
            return GdMath.Clamp(Math.Floor(Edge / Math.Max(u, 1e-9) * 100.0) / 100.0, 1.0, Cap);
        }

        /// <summary>balloon.gd:58-59 pay_of: int(floor(bet * m + 0.0001)).</summary>
        public static int PayOf(int bet, double m)
        {
            return (int)Math.Floor(bet * m + 0.0001);
        }

        /// <summary>balloon.gd:63-80 lab_rtp: n seeded rounds against a random cash-out target.</summary>
        public static BalloonLab LabRtp(int n, long seedV = 71)
        {
            var rng = new GodotRng(seedV);
            long bet = 0;
            long paid = 0;
            long wins = 0;
            long instant = 0;
            for (int i = 0; i < n; i++)
            {
                long b = 10 + 5 * rng.RandiRange(0, 18);
                double target = Math.Floor(Math.Exp(rng.RandfRange((float)Math.Log(1.01), (float)Math.Log(20.0))) * 100.0) / 100.0;
                double m = PopPoint(1.0 - rng.Randf());
                bet += b;
                if (m <= 1.0)
                    instant += 1;
                if (target < m)
                {
                    paid += PayOf((int)b, target);
                    wins += 1;
                }
            }
            return new BalloonLab
            {
                Rounds = n,
                Rtp = (double)paid / bet,
                Won = (double)wins / n,
                Instant = (double)instant / n,
            };
        }

        /// <summary>balloon.gd:341-348 _start: lift-off; the pop point is force_pop (labs, when &gt;= 1.0) or
        /// pop_point(1.0 - randf()) (no draw when forced).</summary>
        public static void Start(BalloonTable t, GodotRng rng)
        {
            t.Phase = "up";
            t.TUp = 0.0;
            t.PopAt = t.ForcePop >= 1.0 ? t.ForcePop : PopPoint(1.0 - rng.Randf());
            t.ForcePop = -1.0;
        }

        /// <summary>balloon.gd:172-173 betting_open.</summary>
        public static bool BettingOpen(BalloonTable t)
        {
            return t.Phase == "idle" || t.Phase == "bets";
        }

        /// <summary>balloon.gd:199-203 _split: "s&lt;i&gt;.&lt;key&gt;" -&gt; (i, key), or (-1, "").</summary>
        public static (int Station, string Key) Split(string bid)
        {
            int dot = bid.IndexOf('.');
            if (!bid.StartsWith("s", StringComparison.Ordinal) || dot < 2)
                return (-1, "");
            string part = bid.Substring(1, dot - 1);
            if (!IsValidInt(part))
                return (-1, "");
            return ((int)GdVar.Int(part), bid.Substring(dot + 1));
        }

        /// <summary>balloon.gd:207-212 owner_of: a station is someone's while their chips ride on the round from it.</summary>
        public static int OwnerOf(BalloonTable t, string place)
        {
            int i = Split(place + ".x").Station;
            if (i < 0 || i >= Stations || t.SeatOf[i] == 0)
                return 0;
            int o = t.SeatOf[i];
            return t.Bets.Has(o) && t.Bets[o].St == i ? o : 0;
        }

        /// <summary>balloon.gd:215-229 button_enabled: may pid press bid now?</summary>
        public static bool ButtonEnabled(BalloonTable t, int pid, string bid)
        {
            (int Station, string Key) sp = Split(bid);
            int i = sp.Station;
            if (i < 0 || i >= Stations)
                return false;
            if (t.SeatOf[i] != 0 && t.SeatOf[i] != pid)
                return false;   // (someone else holds the station)
            if (t.Bets.Has(pid) && t.Bets[pid].St != i)
                return false;   // (you're in the round from another station)
            switch (sp.Key)
            {
                case "play":
                    return BettingOpen(t) && !t.Bets.Has(pid);
                case "cash":
                    return t.Phase == "up" && t.Bets.Has(pid) && t.Bets[pid].Out <= 0.0;
            }
            return true;
        }

        /// <summary>balloon.gd:261-278 cash_out at the current multiplier: returns the pay (0 = too late or not in) and,
        /// when it pays, marks the bet out. <paramref name="settled"/> is true when casino.settle(id, pid, bet, pay, true)
        /// is called; <paramref name="callout"/> the High Rollers line at x20 or more (else null).</summary>
        public static int CashOut(BalloonTable t, int pid, string pname, out bool settled, out string? callout)
        {
            settled = false;
            callout = null;
            if (t.Phase != "up" || !t.Bets.Has(pid) || t.Bets[pid].Out > 0.0)
                return 0;
            double m = MultAt(t.TUp);
            if (m >= t.PopAt)
                return 0;   // (it's popping this very tick)
            BalloonBet b = t.Bets[pid];
            int pay = PayOf(b.Bet, m);
            b.Out = m;
            settled = true;
            if (m >= 20.0)
                callout = GdFormat.F("%s cashed out at x%.2f on BALLOON POP!", pname, m);
            return pay;
        }

        /// <summary>String.is_valid_int: an optional one leading + or -, then 1+ digits, nothing else.</summary>
        static bool IsValidInt(string s)
        {
            if (s.Length == 0)
                return false;
            int i = (s[0] == '+' || s[0] == '-') ? 1 : 0;
            if (i == 1 && s.Length == 1)
                return false;
            for (; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }
    }
}
