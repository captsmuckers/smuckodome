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
        public static readonly string[] Names = { "GARY", "SHELLY", "TURBO", "SIR SLIMES", "NUGGET", "HANGOVER" };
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
            var card = new DerbyCard();
            double tot = 0.0;
            for (int i = 0; i < N; i++)
            {
                double s = rng.RandfRange(0.4f, 2.2f);
                card.Strength.Add(s);
                tot += s;
            }
            for (int i = 0; i < N; i++)
            {
                card.Strength[i] = card.Strength[i] / tot;
                card.Odds.Add((int)GdMath.ClampI(GdMath.RoundI(Rtp / card.Strength[i] - 1.0), 2, 8));
            }
            // Every bet on a card returns 1 / sum(1 / (odds + 1)) (the chances below follow the odds): rounding and the
            // 2..8 clamp could post a card worth up to 107% (1 race in ~2,700): shorten the longest odds until it isn't.
            while (CardRtp(card.Odds) > RtpMax)
            {
                int k = 0;
                for (int j = 0; j < N; j++)
                    if (card.Odds[j] > card.Odds[k])
                        k = j;
                if (card.Odds[k] <= 2)
                    break;
                card.Odds[k] = card.Odds[k] - 1;
            }
            // The real chances follow the posted odds (about 90% back on every snail)
            tot = 0.0;
            for (int i = 0; i < N; i++)
            {
                card.Strength[i] = Rtp / (card.Odds[i] + 1.0);
                tot += card.Strength[i];
            }
            for (int i = 0; i < N; i++)
                card.Strength[i] = card.Strength[i] / tot;
            return card;
        }

        /// <summary>derby.gd:385-389 card_rtp: what every bet on a card returns: 1 / sum(1 / (odds + 1)).</summary>
        public static double CardRtp(IReadOnlyList<int> o)
        {
            double inv = 0.0;
            foreach (int x in o)
                inv += 1.0 / (x + 1.0);
            return 1.0 / inv;
        }

        /// <summary>derby.gd:392-398 pick_winner: one randf() walked down the strengths.</summary>
        public static int PickWinner(GodotRng rng, IReadOnlyList<double> strength)
        {
            double r = rng.Randf();
            for (int i = 0; i < N; i++)
            {
                r -= strength[i];
                if (r <= 0.0)
                    return i;
            }
            return N - 1;
        }

        /// <summary>derby.gd:403-430 _curve: a progress curve finishing at <paramref name="finish"/> s with up to 2 comedy
        /// stops. style: 0 even, 1 a closer, 2 a front-runner.</summary>
        public static List<(double T, double D)> Curve(GodotRng rng, double finish, int style = 0)
        {
            var pts = new List<(double T, double D)> { (0.0, 0.0) };
            double t = 0.0;
            double d = 0.0;
            const int segs = 8;
            int stops = rng.RandiRange(0, 2);
            var raw = new List<double>();
            double tot = 0.0;
            for (int k = 0; k < segs; k++)
            {
                double w = rng.RandfRange(0.5f, 1.5f);
                if (style == 1)
                    w *= 0.6 + 0.8 * k / (segs - 1);
                else if (style == 2)
                    w *= 1.4 - 0.8 * k / (segs - 1);
                raw.Add(w);
                tot += w;
            }
            double moveTime = finish - stops * 1.2;
            for (int k = 0; k < segs; k++)
            {
                double dt = moveTime / segs;
                d += raw[k] / tot;
                t += dt;
                pts.Add((t, Math.Min(d, 1.0)));
                if (stops > 0 && rng.Randf() < 0.3 && k < segs - 2)
                {
                    stops -= 1;
                    t += 1.2;   // tipped over / a nap / Biscuit licked it
                    pts.Add((t, Math.Min(d, 1.0)));
                }
            }
            pts[pts.Count - 1] = (finish, 1.0);
            return pts;
        }

        /// <summary>derby.gd:436-459 _start_race: the winner is drawn at the posted odds, then the show is made up round it.</summary>
        public static DerbyRace StartRace(GodotRng rng, IReadOnlyList<double> strength)
        {
            var race = new DerbyRace();
            race.Winner = PickWinner(rng, strength);
            bool photo = rng.Randf() < 0.4;
            int second = (race.Winner + 1 + rng.RandiRange(0, N - 2)) % N;
            int front = (race.Winner + 1 + rng.RandiRange(0, N - 2)) % N;
            for (int i = 0; i < N; i++)
            {
                double fin = Race + rng.RandfRange(0.6f, 5.0f);
                if (i == race.Winner)
                    fin = Race;
                else if (i == second)
                    fin = Race + (photo ? rng.RandfRange(0.06f, (float)Photo) : rng.RandfRange(0.6f, 1.6f));
                int style = 0;
                if (i == race.Winner && rng.Randf() < 0.55)
                    style = 1;
                else if (i == front)
                    style = 2;
                race.Curves.Add(Curve(rng, fin, style));
            }
            return race;
        }

        /// <summary>derby.gd:462-464 _finish_time: the time of the curve's last point.</summary>
        public static double FinishTime(IReadOnlyList<(double T, double D)> c) => c[c.Count - 1].T;

        /// <summary>derby.gd:537-540 (tick) the first snail home: the lowest finish time, the first index on a tie.</summary>
        public static int FirstHome(IReadOnlyList<List<(double T, double D)>> curves)
        {
            int first = 0;
            for (int i = 0; i < N; i++)
                if (FinishTime(curves[i]) < FinishTime(curves[first]))
                    first = i;
            return first;
        }

        /// <summary>derby.gd:604-613 _state's "photo" during a race: the two best finish times under PHOTO + 0.01 apart.</summary>
        public static bool PhotoFinish(IReadOnlyList<List<(double T, double D)>> curves)
        {
            var ft = new List<double>();
            for (int i = 0; i < N; i++)
                ft.Add(FinishTime(curves[i]));
            GdSort.Natural(ft);
            double gap = ft[1] - ft[0];
            return gap < Photo + 0.01;
        }

        /// <summary>derby.gd:221-233 at_time: where a snail is at time t of its curve (0..1 of the track).</summary>
        public static double AtTime(IReadOnlyList<(double T, double D)> curve, double t)
        {
            if (curve.Count == 0)
                return 0.0;
            if (t <= curve[0].T)
                return curve[0].D;
            for (int k = 1; k < curve.Count; k++)
            {
                if (t <= curve[k].T)
                {
                    var a = curve[k - 1];
                    var b = curve[k];
                    double u = (t - a.T) / Math.Max(b.T - a.T, 0.001);
                    return GdMath.Lerp(a.D, b.D, u);
                }
            }
            return curve[curve.Count - 1].D;
        }

        /// <summary>derby.gd:236-240 resting: is the snail stopped at time t (a flat stretch short of the line)?</summary>
        public static bool Resting(IReadOnlyList<(double T, double D)> curve, double t)
        {
            for (int k = 1; k < curve.Count; k++)
            {
                if (t <= curve[k].T)
                    return t > curve[k - 1].T && Math.Abs(curve[k].D - curve[k - 1].D) < 0.0001 && curve[k].D < 1.0;
            }
            return false;
        }

        /// <summary>derby.gd:478-479 legal: a snail index as a whole number string (String.is_valid_int), 0..N-1.</summary>
        public static bool Legal(string kind)
        {
            if (!IsValidInt(kind))
                return false;
            long v = GdVar.Int(kind);
            return v >= 0 && v < N;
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

        /// <summary>derby.gd:482-484 on_bet: always a new ticket.</summary>
        public static void OnBet(List<DerbyBet> bets, int pid, string kind, int amount)
        {
            bets.Add(new DerbyBet { Pid = pid, Snail = (int)GdVar.Int(kind), Amt = amount });
        }

        /// <summary>derby.gd:562-586 _resolve (the money): casino.settle(id, pid, amt, win ? amt * (odds[first] + 1) : 0, true)
        /// per ticket in order, returned as (pid, amt, pay, true); <paramref name="lastPaid"/> is cleared and gets each
        /// player who won something (pid -&gt; total won, in the order they first bet). Clears the bets.</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Resolve(List<DerbyBet> bets, IReadOnlyList<int> odds, int first, GdDict<int, int> lastPaid)
        {
            var settles = new List<(int Pid, int Amt, int Pay, bool Flag)>();
            var won = new GdDict<int, int>();
            foreach (var b in bets)
            {
                bool win = b.Snail == first;
                int pay = win ? b.Amt * (odds[first] + 1) : 0;
                settles.Add((b.Pid, b.Amt, pay, true));
                won[b.Pid] = won.Get(b.Pid, 0) + pay;
            }
            lastPaid.Clear();
            foreach (var kv in won)
                if (kv.Value > 0)
                    lastPaid[kv.Key] = kv.Value;
            bets.Clear();
            return settles;
        }

        /// <summary>derby.gd:618-627 my_state's derby_mine: this player's chips per snail.</summary>
        public static GdDict<int, int> Mine(IReadOnlyList<DerbyBet> bets, int pid)
        {
            var mine = new GdDict<int, int>();
            foreach (var b in bets)
                if (b.Pid == pid)
                    mine[b.Snail] = mine.Get(b.Snail, 0) + b.Amt;
            return mine;
        }

        /// <summary>derby.gd:637-643 lab_rtp: races fresh cards and winners from the table's rng (1 chip on every snail).</summary>
        public static (double Rtp, bool Ok) LabRtp(GodotRng rng, int races)
        {
            double paid = 0.0;
            for (int r = 0; r < races; r++)
            {
                var card = NewCard(rng);
                int w = PickWinner(rng, card.Strength);
                paid += (card.Odds[w] + 1.0) / N;   // 1 chip on every snail
            }
            return (GdMath.Snapped(paid / races, 0.001), Math.Abs(paid / races - Rtp) < 0.03);
        }
    }
}
