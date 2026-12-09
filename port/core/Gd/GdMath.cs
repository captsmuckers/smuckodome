using System;

namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// GDScript global math functions with Godot 4.7's exact semantics (core/math/math_funcs.h). Use these instead of
    /// System.Math whenever the GDScript name exists: several System.Math methods differ (Math.Round is banker's
    /// rounding by default, Math.Sign returns int, Math.IEEERemainder is not fmod).
    /// Checked on godot 4.7.2: round(2.5)=3, round(-2.5)=-3, snappedf(2.345,0.01)=2.35, posmod(-7,3)=2,
    /// fposmod(-7.5,3)=1.5, wrapf(370,0,360)=10, -7%3=-1 (C# same), int(-2.7)=-2 (C# cast same).
    /// </summary>
    public static class GdMath
    {
        public const double PI = Math.PI;
        public const double TAU = Math.PI * 2.0;
        public const double INF = double.PositiveInfinity;
        public const double CMP_EPSILON = 0.00001;

        /// <summary><c>round(x)</c>: half away from zero (NOT Math.Round's default).</summary>
        public static double Round(double x) => Math.Round(x, MidpointRounding.AwayFromZero);
        /// <summary><c>roundi(x)</c> / <c>int(round(x))</c>.</summary>
        public static long RoundI(double x) => (long)Math.Round(x, MidpointRounding.AwayFromZero);
        public static long FloorI(double x) => (long)Math.Floor(x);
        public static long CeilI(double x) => (long)Math.Ceiling(x);

        /// <summary><c>snappedf(x, step)</c>: floor(x / step + 0.5) * step; step 0 returns x.</summary>
        public static double Snapped(double x, double step) => step != 0.0 ? Math.Floor(x / step + 0.5) * step : x;
        /// <summary><c>snappedi(x, step)</c>.</summary>
        public static long SnappedI(double x, long step) => step != 0 ? (long)(Math.Floor(x / step + 0.5) * step) : (long)x;

        /// <summary><c>posmod(a, b)</c> (ints): result has the sign of b.</summary>
        public static long PosMod(long a, long b)
        {
            long v = a % b;
            if ((v < 0 && b > 0) || (v > 0 && b < 0)) v += b;
            return v;
        }

        /// <summary><c>fposmod(a, b)</c>.</summary>
        public static double FPosMod(double a, double b)
        {
            double v = a % b;   // C# % on doubles == C fmod
            if ((v < 0 && b > 0) || (v > 0 && b < 0)) v += b;
            return v + 0.0;
        }

        /// <summary><c>fmod(a, b)</c>: C# <c>a % b</c> on doubles. Never Math.IEEERemainder.</summary>
        public static double FMod(double a, double b) => a % b;

        /// <summary><c>wrapf(v, min, max)</c>.</summary>
        public static double Wrapf(double v, double min, double max)
        {
            double range = max - min;
            if (IsZeroApprox(range)) return min;
            double result = v - (range * Math.Floor((v - min) / range));
            if (IsEqualApprox(result, max)) return min;
            return result;
        }

        /// <summary><c>wrapi(v, min, max)</c>.</summary>
        public static long Wrapi(long v, long min, long max)
        {
            long range = max - min;
            return range == 0 ? min : min + ((((v - min) % range) + range) % range);
        }

        /// <summary><c>move_toward(from, to, delta)</c>.</summary>
        public static double MoveToward(double from, double to, double delta)
            => Math.Abs(to - from) <= delta ? to : from + Math.Sign(to - from) * delta;

        /// <summary><c>lerp</c> / <c>lerpf</c> (no clamping).</summary>
        public static double Lerp(double a, double b, double t) => a + (b - a) * t;
        public static double InverseLerp(double a, double b, double v) => (v - a) / (b - a);
        public static double Remap(double v, double i0, double i1, double o0, double o1) => Lerp(o0, o1, InverseLerp(i0, i1, v));

        /// <summary><c>lerp_angle(from, to, w)</c>.</summary>
        public static double LerpAngle(double from, double to, double w)
        {
            double difference = (to - from) % TAU;
            double distance = ((2.0 * difference) % TAU) - difference;
            return from + distance * w;
        }

        /// <summary><c>smoothstep(from, to, x)</c> (Godot 4.3+ handles from == to).</summary>
        public static double SmoothStep(double from, double to, double x)
        {
            if (IsEqualApprox(from, to))
            {
                if (from <= to) return x <= from ? 0.0 : 1.0;
                return x <= to ? 1.0 : 0.0;
            }
            double s = Clamp((x - from) / (to - from), 0.0, 1.0);
            return s * s * (3.0 - 2.0 * s);
        }

        /// <summary><c>ease(x, curve)</c>.</summary>
        public static double Ease(double x, double c)
        {
            if (x < 0) x = 0; else if (x > 1.0) x = 1.0;
            if (c > 0)
            {
                if (c < 1.0) return 1.0 - Math.Pow(1.0 - x, 1.0 / c);
                return Math.Pow(x, c);
            }
            if (c < 0)
            {
                if (x < 0.5) return Math.Pow(x * 2.0, -c) * 0.5;
                return (1.0 - Math.Pow(1.0 - (x - 0.5) * 2.0, -c)) * 0.5 + 0.5;
            }
            return 0.0;
        }

        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);
        public static long ClampI(long v, long lo, long hi) => v < lo ? lo : (v > hi ? hi : v);
        /// <summary><c>signf(x)</c>: -1.0, 0.0 or 1.0 (NaN gives 0).</summary>
        public static double Sign(double x) => x > 0 ? 1.0 : (x < 0 ? -1.0 : 0.0);
        public static long SignI(long x) => x > 0 ? 1 : (x < 0 ? -1 : 0);
        public static double DegToRad(double d) => d * (PI / 180.0);
        public static double RadToDeg(double r) => r * (180.0 / PI);

        /// <summary><c>is_equal_approx(a, b)</c> for floats.</summary>
        public static bool IsEqualApprox(double a, double b)
        {
            if (a == b) return true;
            double tolerance = CMP_EPSILON * Math.Abs(a);
            if (tolerance < CMP_EPSILON) tolerance = CMP_EPSILON;
            return Math.Abs(a - b) < tolerance;
        }

        public static bool IsZeroApprox(double x) => Math.Abs(x) < CMP_EPSILON;

        /// <summary>Godot <c>String.hash()</c> / <c>hash(String)</c>: djb2 over UTF-32 code points (hash("ab") = 5863208).</summary>
        public static uint HashString(string s)
        {
            uint h = 5381;
            for (int i = 0; i < s.Length; i++)
            {
                int cp = char.ConvertToUtf32(s, i);
                if (char.IsHighSurrogate(s[i])) i++;
                h = unchecked((h << 5) + h + (uint)cp);
            }
            return h;
        }
    }
}
