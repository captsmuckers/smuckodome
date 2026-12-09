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
        public static readonly string[] SegNames = { "2x", "4x", "6x", "GRANDMA", "SMUCK" };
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
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:76-77 win_of: what a winning bet of amt on seg pays back.</summary>
        public static int WinOf(int seg, int amt)
        {
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:81-84 seg_at: the segment under the flapper at angle a (layout = the table's slot list).</summary>
        public static int SegAt(IReadOnlyList<int> layout, double a)
        {
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:87-88 stop_angle: where a wheel at a0 turning at w0 stops under FRICTION.</summary>
        public static double StopAngle(double a0, double w0)
        {
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:293-294 legal: a segment index as a whole number string (String.is_valid_int).</summary>
        public static bool Legal(string kind)
        {
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:304-322 spin (the server's decision): draw the speed, start from fposmod(angle, TAU),
        /// find the stop segment. <paramref name="drunkCheck"/> = the spinner is present, the bar exists and their
        /// drink level is 3 or more: only then one more draw, randf() &lt; 0.4 = they fall into the wheel.</summary>
        public static WheelSpin Spin(GodotRng rng, double angle, IReadOnlyList<int> layout, bool drunkCheck)
        {
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:297-300 on_bet: always a new row.</summary>
        public static void OnBet(List<WheelBet> bets, int pid, string kind, int amount)
        {
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:391-401 _resolve (the money): casino.settle(id, pid, amt, win ? win_of(result, amt) : 0, true)
        /// for every bet in order, returned as (pid, amt, pay, true); clears the bets. The new resting angle is
        /// stop_angle(angle, spin_speed). (Flashes, callouts, Grandma's round of drinks and sounds left out.)</summary>
        public static List<(int Pid, int Amt, int Pay, bool Flag)> Resolve(List<WheelBet> bets, int result)
        {
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:434-449 lab_weights: n * 50 seeded spins (seed 99) land on each segment about as often as
        /// its share of the wheel.</summary>
        public static WheelWeights LabWeights(IReadOnlyList<int> layout, int n)
        {
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:452-455 the "bets" of _state: chips per segment, in the order segments were first bet.</summary>
        public static GdDict<int, int> BetTotals(IReadOnlyList<WheelBet> bets)
        {
            throw new NotImplementedException();
        }

        /// <summary>wheel.gd:469-474 my_state's spin_mine: this player's chips per segment.</summary>
        public static GdDict<int, int> Mine(IReadOnlyList<WheelBet> bets, int pid)
        {
            throw new NotImplementedException();
        }
    }
}
