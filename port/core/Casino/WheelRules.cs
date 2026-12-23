using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Casino
{
    /// <summary>wheel.gd:34 one row of <c>bets</c>: {"pid", "seg", "amt"}.</summary>
    public sealed class WheelBet
    {
        public int Pid;
        public int Seg;
        public int Amt;
    }

    /// <summary>What spin() decides (wheel.gd:304-322).</summary>
    public sealed class WheelSpin
    {
        /// <summary>The start angle: fposmod(angle, TAU) (also the table's new <c>angle</c>).</summary>
        public double A0;
        /// <summary>spin_speed (rad/s).</summary>
        public double Speed;
        /// <summary>The segment index the wheel will stop on.</summary>
        public int Result;
        /// <summary>The spin's timer: speed / FRICTION + 0.3.</summary>
        public double Timer;
        /// <summary>A drunk spinner fell into the wheel.</summary>
        public bool Fell;
    }

    /// <summary>What lab_weights returns (wheel.gd:434-449).</summary>
    public sealed class WheelWeights
    {
        public bool Ok;
        /// <summary>Each segment's share, in SEGS order (snappedf 0.001).</summary>
        public List<double> Share = new List<double>();
        public int Spins;
    }

    /// <summary>
    /// scripts/lobby/casino/wheel.gd: THE BIG SPIN, the rules only (card L1-39 wheel). 25 slots in 5 segments;
    /// a bet on the segment the wheel stops on pays amt * its multiplier back.
    /// Left out: the stand, disc and label geometry, drawing, the client spin animation, networking.
    /// </summary>
    public static class WheelRules
    {
        /// <summary>wheel.gd:23-24 SEGS: [name, x bet, slots on the wheel] (the colours are visual, left out).</summary>
        public static readonly string[] SegNames = { "2x", "4x", "6x", "COUNTESS", "SMUCK" };
        /// <summary>wheel.gd:23-24 SEGS[i][1]: the multiplier.</summary>
        public static readonly int[] SegMults = { 2, 4, 6, 12, 24 };
        /// <summary>wheel.gd:23-24 SEGS[i][2]: how many slots.</summary>
        public static readonly int[] SegSlots = { 12, 6, 4, 2, 1 };
        /// <summary>wheel.gd:25 segment index for each of the 25 slots round the wheel.</summary>
        public static readonly int[] Order = { 4, 0, 1, 0, 2, 0, 1, 0, 3, 0, 1, 0, 2, 0, 1, 0, 2, 0, 1, 0, 3, 0, 2, 0, 1 };
        /// <summary>wheel.gd:26 rad/s^2.</summary>
        public const double Friction = 3.0;
        /// <summary>wheel.gd:27 rad/s: a 4 s spin...</summary>
        public const double SpeedMin = 12.0;
        /// <summary>wheel.gd:28 ...to a 5 s one.</summary>
        public const double SpeedMax = 15.0;
        /// <summary>wheel.gd:29 the keypad's starting bet.</summary>
        public const int Bet = 25;
        /// <summary>wheel.gd:30</summary>
        public const int MinBet = 10;
        /// <summary>wheel.gd:31</summary>
        public const int MaxBet = 250;
        /// <summary>wheel.gd:32</summary>
        public const double Show = 4.0;
        /// <summary>wheel.gd:33 the first SPIN press when not everyone with chips riding is ready: last bets.</summary>
        public const double LastCall = 8.0;
        /// <summary>wheel.gd:63 limit.</summary>
        public const int Limit = 500;

        /// <summary>wheel.gd:68-72 slots: the sum of the segments' slot counts.</summary>
        public static int Slots()
        {
            int n = 0;
            for (int i = 0; i < SegSlots.Length; i++)
                n += SegSlots[i];
            return n;
        }

        /// <summary>wheel.gd:76-77 win_of: what a winning bet of amt on seg pays back.</summary>
        public static int WinOf(int seg, int amt) => amt * SegMults[seg];

        /// <summary>wheel.gd:81-84 seg_at: the segment under the flapper at angle a (layout = the table's slot list).</summary>
        public static int SegAt(IReadOnlyList<int> layout, double a)
        {
            int n = layout.Count;
            long k = (long)Math.Floor(GdMath.FPosMod(a, GdMath.TAU) / GdMath.TAU * n) % n;
            return layout[(int)k];
        }

        /// <summary>wheel.gd:87-88 stop_angle: where a wheel at a0 turning at w0 stops under FRICTION.</summary>
        public static double StopAngle(double a0, double w0) => a0 + w0 * w0 / (2.0 * Friction);

        /// <summary>wheel.gd:293-294 legal: a segment index as a whole number string (String.is_valid_int).</summary>
        public static bool Legal(string kind)
        {
            if (!IsValidInt(kind))
                return false;
            long v = GdVar.Int(kind);
            return v >= 0 && v < SegNames.Length;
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

        /// <summary>wheel.gd:304-322 spin (the server's decision): draw the speed, start from fposmod(angle, TAU),
        /// find the stop segment. <paramref name="drunkCheck"/> = the spinner is present, the bar exists and their
        /// drink level is 3 or more: only then one more draw, randf() &lt; 0.4 = they fall into the wheel.</summary>
        public static WheelSpin Spin(GodotRng rng, double angle, IReadOnlyList<int> layout, bool drunkCheck)
        {
            var s = new WheelSpin();
            s.Speed = rng.RandfRange((float)SpeedMin, (float)SpeedMax);
            s.A0 = GdMath.FPosMod(angle, GdMath.TAU);
            s.Result = SegAt(layout, StopAngle(s.A0, s.Speed));
            s.Timer = s.Speed / Friction + 0.3;
            if (drunkCheck)
                s.Fell = rng.Randf() < 0.4;
            return s;
        }

        /// <summary>wheel.gd:297-300 on_bet: always a new row.</summary>
        public static void OnBet(List<WheelBet> bets, int pid, string kind, int amount)
        {
            bets.Add(new WheelBet { Pid = pid, Seg = (int)GdVar.Int(kind), Amt = amount });
        }

        /// <summary>wheel.gd:391-401 _resolve (the money): casino.settle(id, pid, amt, win ? win_of(result, amt) : 0, true)
        /// for every bet in order, returned as (pid, amt, pay, true); clears the bets. The new resting angle is
        /// stop_angle(angle, spin_speed). (Flashes, callouts, Grandma's round of drinks and sounds left out.)</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Resolve(List<WheelBet> bets, int result)
        {
            var settles = new List<(int Pid, int Amt, int Pay, bool Flag)>();
            foreach (var b in bets)
            {
                bool win = b.Seg == result;
                int pay = win ? WinOf(result, b.Amt) : 0;
                settles.Add((b.Pid, b.Amt, pay, true));
            }
            bets.Clear();
            return settles;
        }

        /// <summary>wheel.gd:434-449 lab_weights: n * 50 seeded spins (seed 99) land on each segment about as often as
        /// its share of the wheel.</summary>
        public static WheelWeights LabWeights(IReadOnlyList<int> layout, int n)
        {
            var rng = new GodotRng(99);
            int total = n * 50;
            var counts = new GdDict<string, int>();
            for (int i = 0; i < total; i++)
            {
                double w0 = rng.RandfRange((float)SpeedMin, (float)SpeedMax);
                int k = SegAt(layout, StopAngle(rng.Randf() * GdMath.TAU, w0));
                string name = SegNames[k];
                counts[name] = counts.Get(name, 0) + 1;
            }
            bool ok = true;
            var share = new List<double>();
            for (int i = 0; i < SegNames.Length; i++)
            {
                double want = (double)SegSlots[i] / Slots();
                double got = (double)counts.Get(SegNames[i], 0) / total;
                share.Add(GdMath.Snapped(got, 0.001));
                ok = ok && Math.Abs(got - want) < Math.Max(0.012, want * 0.25);
            }
            return new WheelWeights { Ok = ok, Share = share, Spins = total };
        }

        /// <summary>wheel.gd:452-455 the "bets" of _state: chips per segment, in the order segments were first bet.</summary>
        public static GdDict<int, int> BetTotals(IReadOnlyList<WheelBet> bets)
        {
            var tot = new GdDict<int, int>();
            foreach (var b in bets)
                tot[b.Seg] = tot.Get(b.Seg, 0) + b.Amt;
            return tot;
        }

        /// <summary>wheel.gd:469-474 my_state's spin_mine: this player's chips per segment.</summary>
        public static GdDict<int, int> Mine(IReadOnlyList<WheelBet> bets, int pid)
        {
            var mine = new GdDict<int, int>();
            foreach (var b in bets)
                if (b.Pid == pid)
                    mine[b.Seg] = mine.Get(b.Seg, 0) + b.Amt;
            return mine;
        }
    }
}
