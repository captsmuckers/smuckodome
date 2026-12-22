using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    /// <summary>A dartboard, metres from the bull (x to the right as you face it, y up): by the book, but for the treble ring, which is
    /// where the lounge's board has its wires.</summary>
    public static class DartBoard
    {
        public const double Bull = 0.00635, Outer = 0.0159, Treble0 = 0.101, Treble1 = 0.110, Double0 = 0.162, Double1 = 0.170, Edge = 0.2255;
        /// <summary>The numbers clockwise from the top.</summary>
        public static readonly int[] Ring = { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 };

        /// <summary>What a dart there scores: the number (25 the bull) and how many times. (0, 0): off the scoring, still in the board or not.</summary>
        public static (int Number, int Times) At(double x, double y)
        {
            double r = Math.Sqrt(x * x + y * y);
            if (r <= Bull) return (25, 2);
            if (r <= Outer) return (25, 1);
            if (r > Double1) return (0, 0);
            double a = Math.Atan2(x, y) * 180.0 / Math.PI;   // (clockwise from the top)
            int i = (int)Math.Floor((a + 369.0) / 18.0) % 20;
            return (Ring[i], r >= Double0 ? 2 : r >= Treble0 && r <= Treble1 ? 3 : 1);
        }

        public static int Points(double x, double y)
        {
            var (n, t) = At(x, y);
            return n * t;
        }

        /// <summary>The middle of a bed (times 1: the big single, outside the treble).</summary>
        public static (double X, double Y) Bed(int number, int times)
        {
            if (number == 25)
                return times == 2 ? (0, 0) : (0, (Bull + Outer) * 0.5);
            double a = Array.IndexOf(Ring, number) * 18.0 * Math.PI / 180.0, r = times == 3 ? 0.1055 : times == 2 ? 0.166 : 0.136;
            return (Math.Sin(a) * r, Math.Cos(a) * r);
        }

        /// <summary>How near a wire (0 = on it): a dart there may ring.</summary>
        public static double ToWire(double x, double y)
        {
            double r = Math.Sqrt(x * x + y * y), d = 1;
            foreach (double w in new[] { Bull, Outer, Treble0, Treble1, Double0, Double1 })
                d = Math.Min(d, Math.Abs(r - w));
            if (r > Outer && r < Double1)
            {
                double a = Math.Atan2(x, y) * 180.0 / Math.PI, off = Math.Abs(((a + 369.0) % 18.0 + 18.0) % 18.0);
                off = Math.Min(off, 18.0 - off);
                d = Math.Min(d, r * Math.Sin(off * Math.PI / 180.0));
            }
            return d;
        }
    }

    /// <summary>One throw as a player made it, on the table's clock since the hand came up: when they pressed, when they let go, and when
    /// they held their breath (From less than 0: not).</summary>
    public struct DartThrow
    {
        public double AimX, AimY, Press, Release, BreathFrom, BreathTo;
    }

    /// <summary>
    /// The hand (2026-12-22). It sways in a smooth figure whose size is Core's own drunk number (Buzz, 0..100); a held breath stills it for
    /// a moment, too long a one shakes it. The arm draws back while the button is down: let go when it's back (<see cref="Sweet0"/> to
    /// <see cref="Sweet1"/> seconds) and the dart goes where the hand was, give or take a few millimetres; sooner it drops short, later it
    /// strays. The player's screen and the server work the same figure out of the same seed; the last few millimetres are the server's.
    /// </summary>
    public static class DartHand
    {
        public const double Sweet0 = 0.50, Sweet1 = 0.95, Breath = 2.6, Gasp = 1.6;

        /// <summary>The figure's reach (metres on the board) at this buzz.</summary>
        public static double Size(double buzz) => 0.016 + 0.102 * Math.Pow(Math.Max(0, Math.Min(100, buzz)) / 100.0, 1.5);

        /// <summary>The spread of a well-timed dart (standard deviation each way, metres).</summary>
        public static double Spread(double buzz) => 0.0118 + 0.019 * Math.Max(0, Math.Min(100, buzz)) / 100.0;

        static double Ease(double u) => u <= 0 ? 0 : u >= 1 ? 1 : u * u * (3 - 2 * u);

        /// <summary>What the breath does to the sway at t: 0.3 while it's held, over 1 after it ran out.</summary>
        public static double Still(double t, double from, double to)
        {
            if (from < 0 || t < from)
                return 1;
            double end = Math.Min(to < from ? double.PositiveInfinity : to, from + Breath);
            bool out_ = end >= from + Breath - 1e-9;
            if (t <= end)
                return 1 - 0.7 * Ease((t - from) / 0.3);
            double u = (t - end) / 0.35, at = 1 - 0.7 * Ease((end - from) / 0.3);
            double back = at + (1 - at) * Ease(u);
            return out_ ? back + 0.6 * Ease(u) * (1 - Ease((t - end - 0.35) / Gasp)) : back;
        }

        /// <summary>Where the hand is off the aim at t (metres on the board).</summary>
        public static (double X, double Y) Sway(int seed, double t, double buzz, double breathFrom = -1, double breathTo = -1)
        {
            double a = (seed & 1023) * 0.00614, b = ((seed >> 10) & 1023) * 0.00614, s = Size(buzz) * Still(t, breathFrom, breathTo);
            double slow = 1 - 0.25 * Math.Min(1, buzz / 100.0);   // (a drunk hand goes further, not faster)
            t *= slow;
            return (s * (0.66 * Math.Sin(1.7 * t + a) + 0.34 * Math.Sin(3.1 * t + b * 1.7)), s * (0.62 * Math.Sin(2.3 * t + b) + 0.38 * Math.Sin(1.1 * t + a * 1.3)));
        }

        /// <summary>How badly timed a release is, 0..1, and whether it was early.</summary>
        public static (double Bad, bool Early) Timing(double held) =>
            held < Sweet0 ? (Math.Min(1, (Sweet0 - held) / Sweet0), true) : held > Sweet1 ? (Math.Min(1, (held - Sweet1) / 1.4), false) : (0, false);

        /// <summary>Where the dart lands. gauss: a standard normal number, each call another.</summary>
        public static (double X, double Y) Land(DartThrow d, int seed, double buzz, Func<double> gauss)
        {
            var (sx, sy) = Sway(seed, d.Release, buzz, d.BreathFrom, d.BreathTo);
            var (bad, early) = Timing(d.Release - d.Press);
            double g = Spread(buzz) * (1 + 2.0 * bad);
            double y = d.AimY + sy + gauss() * g - (early ? 0.10 * bad * bad : 0) + (early ? 0 : 0.02 * bad);
            return (d.AimX + sx + gauss() * g, y);
        }

        /// <summary>Gaussian numbers from even ones.</summary>
        public static Func<double> Gauss(Func<double> rnd) => () =>
        {
            double u = Math.Max(1e-12, rnd());
            return Math.Max(-3.2, Math.Min(3.2, Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * rnd())));
        };
    }

    /// <summary>301, straight in, straight out: three darts a turn; below nothing is a bust and the turn never was. Two players, or one with
    /// the number of darts it took to remember.</summary>
    public sealed class DartsGame
    {
        public const int From = 301, PerTurn = 3;
        /// <summary>The seconds for a dart (two players): after that it's lost.</summary>
        public const double DartClock = 30.0;

        public readonly int[] Left = { From, From };
        /// <summary>Darts each has thrown this leg.</summary>
        public readonly int[] Thrown = new int[2];
        public int Turn, Dart, TurnFrom = From, Winner = -1;
        public bool Alone;
        /// <summary>This turn's darts: what each scored.</summary>
        public readonly List<int> Scored = new List<int>();
        /// <summary>The turn is over (three darts, a bust, the last one in): the darts come out before the next.</summary>
        public bool Over;
        public bool Bust;
        public double Clock = DartClock;

        public void Start(bool alone, int first)
        {
            Alone = alone;
            Left[0] = Left[1] = From;
            Thrown[0] = Thrown[1] = 0;
            Winner = -1;
            Turn = alone ? 0 : first;
            Fresh();
        }

        void Fresh()
        {
            Dart = 0;
            TurnFrom = Left[Turn];
            Scored.Clear();
            Over = Bust = false;
            Clock = DartClock;
        }

        /// <summary>A dart for this many points. false: it isn't time for one.</summary>
        public bool Score(int points)
        {
            if (Over || Winner >= 0)
                return false;
            Dart++;
            Thrown[Turn]++;
            Scored.Add(points);
            Clock = DartClock;
            int left = Left[Turn] - points;
            if (left < 0)
            {
                Left[Turn] = TurnFrom;
                Bust = Over = true;
            }
            else
            {
                Left[Turn] = left;
                if (left == 0)
                {
                    Winner = Turn;
                    Over = true;
                }
                else if (Dart >= PerTurn)
                    Over = true;
            }
            return true;
        }

        /// <summary>The darts are out of the board: the next turn.</summary>
        public void Next()
        {
            if (!Over || Winner >= 0)
                return;
            if (!Alone)
                Turn = 1 - Turn;
            Fresh();
        }

        /// <summary>true: this dart's time ran out (it counts as thrown, for nothing).</summary>
        public bool TickClock(double dt)
        {
            if (Alone || Over || Winner >= 0)
                return false;
            Clock -= dt;
            if (Clock > 0)
                return false;
            Score(0);
            return true;
        }

        public long[] Pack() => new long[] { Left[0], Left[1], Thrown[0], Thrown[1], Turn, Dart, TurnFrom, Winner, Alone ? 1 : 0, Over ? 1 : 0, Bust ? 1 : 0, (long)Math.Round(Clock * 1000) };
        public void Unpack(IReadOnlyList<long> a)
        {
            Left[0] = (int)a[0]; Left[1] = (int)a[1]; Thrown[0] = (int)a[2]; Thrown[1] = (int)a[3]; Turn = (int)a[4]; Dart = (int)a[5]; TurnFrom = (int)a[6];
            Winner = (int)a[7]; Alone = a[8] != 0; Over = a[9] != 0; Bust = a[10] != 0; Clock = a[11] / 1000.0;
        }
    }
}
