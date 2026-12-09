using System;
using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// GDScript <c>str()</c> and the <c>"fmt" % args</c> operator, matching Godot 4.7 output exactly. Players see these
    /// strings (results card, HUD lines, award titles) and golden tests compare them byte for byte.
    ///
    /// Checked on godot 4.7.2 (2026-12-08):
    ///   str(1.0)="1.0"  str(0.1)="0.1"  str(1.0/3.0)="0.33333333333333"  str(123456.789)="123456.789"
    ///   str(1e20)="100000000000000000000.0"  str(2.5e-7)="0.00000025"  str(99.99999999999999)="100.0"
    ///   str(Vector3(0.1, 1.0/3.0, 123.456))="(0.1, 0.333333, 123.456)"  (vector parts are 32-bit: 6 digits)
    ///   "%.1f" % 2.25="2.2"  "%.2f" % 0.125="0.12"  "%.0f" % 2.5="2"  "%.0f" % 3.5="4"  "%.3f" % 2.0005="2.001"
    ///     (exact binary value, ties to even: NOT .NET's "F" format, which rounds ties away from zero)
    ///   "%d" % 3.7="3"  "%5.2f" % 3.14159=" 3.14"  "%-6.1f" % 2.0="2.0   "  "%06.2f" % -1.5="-01.50"
    ///   "%+d" % 5="+5"  "%03d" % -5="-05"  "%3d" % -5=" -5"  "%f" % 1.5="1.500000"  "%x" % 255="ff"
    ///   "%.1f" % -0.04="-0.0"  "%.1f" % -0.0="0.0"  "%s" % [true, null]="true", "&lt;null&gt;"
    ///   str([1, "a", 2.5])="[1, \"a\", 2.5]"  str({"k": 2.0, 3: "v"})="{ \"k\": 2.0, 3: \"v\" }"
    /// Never use string.Format / interpolation / ToString("F") for text a player or a test sees: use these.
    /// </summary>
    public static class GdFormat
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>printf("%.{decimals}f", x) with the exact binary value of x and ties to even (what Godot does).</summary>
        public static string Fixed(double x, int decimals)
        {
            if (double.IsNaN(x)) return "nan";
            if (double.IsInfinity(x)) return x > 0 ? "inf" : "-inf";
            if (decimals < 0) decimals = 0;
            bool neg = x < 0;
            double a = Math.Abs(x);
            long bits = BitConverter.DoubleToInt64Bits(a);
            int exp = (int)((bits >> 52) & 0x7FF);
            long frac = bits & 0xFFFFFFFFFFFFFL;
            BigInteger m;
            int e;
            if (exp == 0) { m = frac; e = -1074; }
            else { m = frac | (1L << 52); e = exp - 1075; }
            BigInteger scaled;
            BigInteger pow10 = BigInteger.Pow(10, decimals);
            if (e >= 0)
            {
                scaled = m * BigInteger.Pow(2, e) * pow10;
            }
            else
            {
                BigInteger num = m * pow10;
                BigInteger den = BigInteger.Pow(2, -e);
                BigInteger q = BigInteger.DivRem(num, den, out BigInteger r);
                int c = (r * 2).CompareTo(den);
                if (c > 0 || (c == 0 && !q.IsEven)) q += 1;
                scaled = q;
            }
            string digits = scaled.ToString(Inv);
            if (decimals > 0)
            {
                if (digits.Length <= decimals) digits = new string('0', decimals + 1 - digits.Length) + digits;
                digits = digits.Substring(0, digits.Length - decimals) + "." + digits.Substring(digits.Length - decimals);
            }
            return neg ? "-" + digits : digits;   // (x < 0 only: -0.0 is not negative, -0.04 gives "-0.0", as in Godot)
        }

        static string Num(double x, int baseDecimals)
        {
            if (double.IsNaN(x)) return "nan";
            if (double.IsInfinity(x)) return x > 0 ? "inf" : "-inf";
            if (x == 0.0) return "0.0";
            int dec = baseDecimals;
            double a = Math.Abs(x);
            if (a > 10) dec -= (int)Math.Floor(Math.Log10(a));
            if (dec < 0) dec = 0;
            string s = Fixed(x, dec);
            if (s.IndexOf('.') >= 0)
            {
                s = s.TrimEnd('0');
                if (s.EndsWith(".")) s = s.Substring(0, s.Length - 1);
            }
            if (s.IndexOf('.') < 0) s += ".0";
            return s;
        }

        /// <summary><c>str(float)</c> for a GDScript float (64-bit): 14 significant decimals, trailing zeros cut, at least ".0".</summary>
        public static string Str(double x) => Num(x, 14);

        /// <summary>A 32-bit component (Vector2/3, Color) as Godot prints it inside str(vector): 6 decimals base.</summary>
        public static string Str(float x) => Num(x, 6);

        /// <summary><c>str(int)</c>: "1000" (without these overloads a long/int would bind to Str(double) and print "1000.0").</summary>
        public static string Str(long x) => x.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary><c>str(int)</c> for a C# int.</summary>
        public static string Str(int x) => x.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static string Str(Vector3 v) => "(" + Str(v.X) + ", " + Str(v.Y) + ", " + Str(v.Z) + ")";
        public static string Str(Vector2 v) => "(" + Str(v.X) + ", " + Str(v.Y) + ")";
        public static string Str(Rgba c) => "(" + Str(c.R) + ", " + Str(c.G) + ", " + Str(c.B) + ", " + Str(c.A) + ")";
        public static string Str(Aabb b) => "[P: " + Str(b.Position) + ", S: " + Str(b.Size) + "]";
        public static string Str(Rect2 r) => "[P: " + Str(r.Position) + ", S: " + Str(r.Size) + "]";

        /// <summary><c>str(v)</c> for any value: null, bool, integers, double/float, string, vectors, lists, dictionaries.</summary>
        public static string Str(object? v) => Repr(v, false);

        static string Repr(object? v, bool nested)
        {
            switch (v)
            {
                case null: return "<null>";
                case bool b: return b ? "true" : "false";
                case string s: return nested ? "\"" + s + "\"" : s;
                case double d: return Str(d);
                case float f: return Str((double)f);   // a lone float value is a GDScript float (64-bit)
                case int i: return i.ToString(Inv);
                case long l: return l.ToString(Inv);
                case uint ui: return ui.ToString(Inv);
                case Vector3 v3: return Str(v3);
                case Vector2 v2: return Str(v2);
                case Rgba c: return Str(c);
                case Aabb ab: return Str(ab);
                case Rect2 r2: return Str(r2);
                case IDictionary dict:
                {
                    if (dict.Count == 0) return "{  }";
                    var sb = new StringBuilder("{ ");
                    bool first = true;
                    foreach (DictionaryEntry kv in dict)
                    {
                        if (!first) sb.Append(", ");
                        first = false;
                        sb.Append(Repr(kv.Key, true)).Append(": ").Append(Repr(kv.Value, true));
                    }
                    return sb.Append(" }").ToString();
                }
                case IEnumerable list:
                {
                    var sb = new StringBuilder("[");
                    bool first = true;
                    foreach (object? e in list)
                    {
                        if (!first) sb.Append(", ");
                        first = false;
                        sb.Append(Repr(e, true));
                    }
                    return sb.Append("]").ToString();
                }
                case IFormattable fm: return fm.ToString(null, Inv);
                default: return v.ToString() ?? "";
            }
        }

        /// <summary>
        /// The GDScript <c>%</c> operator: <c>"%s scored %d" % [name, n]</c> becomes <c>GdFormat.F("%s scored %d", name, n)</c>.
        /// Supports %s %d %f %x %X %o %c %%, flags - 0 +, width, .precision and * (width/precision from the args).
        /// %d truncates a float toward zero. Wrong argument count throws FormatException (GDScript errors too).
        /// </summary>
        public static string F(string fmt, params object?[] args)
        {
            var sb = new StringBuilder();
            int ai = 0;
            for (int i = 0; i < fmt.Length; i++)
            {
                char ch = fmt[i];
                if (ch != '%') { sb.Append(ch); continue; }
                i++;
                if (i >= fmt.Length) throw new FormatException("incomplete format: " + fmt);
                if (fmt[i] == '%') { sb.Append('%'); continue; }
                bool left = false, zero = false, plus = false;
                while (i < fmt.Length && (fmt[i] == '-' || fmt[i] == '0' || fmt[i] == '+'))
                {
                    if (fmt[i] == '-') left = true; else if (fmt[i] == '0') zero = true; else plus = true;
                    i++;
                }
                int width = 0;
                if (i < fmt.Length && fmt[i] == '*') { width = (int)ToLong(Arg(args, ai++)); i++; }
                while (i < fmt.Length && char.IsDigit(fmt[i])) { width = width * 10 + (fmt[i] - '0'); i++; }
                int prec = -1;
                if (i < fmt.Length && fmt[i] == '.')
                {
                    i++;
                    prec = 0;
                    if (i < fmt.Length && fmt[i] == '*') { prec = (int)ToLong(Arg(args, ai++)); i++; }
                    while (i < fmt.Length && char.IsDigit(fmt[i])) { prec = prec * 10 + (fmt[i] - '0'); i++; }
                }
                if (i >= fmt.Length) throw new FormatException("incomplete format: " + fmt);
                char conv = fmt[i];
                object? a = Arg(args, ai++);
                string body;
                bool negative = false;
                switch (conv)
                {
                    case 's':
                        body = Str(a);
                        sb.Append(Pad(body, width, left, ' ', null));
                        continue;
                    case 'c':
                        body = a is string cs ? cs.Substring(0, Math.Min(1, cs.Length)) : char.ConvertFromUtf32((int)ToLong(a));
                        sb.Append(Pad(body, width, left, ' ', null));
                        continue;
                    case 'd':
                    case 'x':
                    case 'X':
                    case 'o':
                    {
                        long n = ToLong(a);
                        negative = n < 0;
                        ulong mag = negative ? (ulong)(-(n + 1)) + 1UL : (ulong)n;
                        if (conv == 'd') body = mag.ToString(Inv);
                        else if (conv == 'o') body = Convert.ToString((long)mag, 8);
                        else body = mag.ToString(conv == 'x' ? "x" : "X", Inv);
                        break;
                    }
                    case 'f':
                    {
                        double d = ToDouble(a);
                        negative = d < 0;
                        body = Fixed(Math.Abs(d), prec < 0 ? 6 : prec);
                        break;
                    }
                    default:
                        throw new FormatException("unsupported format character '" + conv + "' in: " + fmt);
                }
                string sign = negative ? "-" : (plus ? "+" : "");
                sb.Append(Pad(body, width, left, zero && !left ? '0' : ' ', sign));
            }
            if (ai < args.Length) throw new FormatException("not all arguments converted: " + fmt);
            return sb.ToString();
        }

        static object? Arg(object?[] args, int i)
        {
            if (i >= args.Length) throw new FormatException("not enough arguments for format string");
            return args[i];
        }

        // Godot: pad the digits to (width - sign) with the pad char, then insert the sign before the digits
        // (zero padding: at the very front).
        static string Pad(string body, int width, bool left, char pad, string? sign)
        {
            sign ??= "";
            int target = width - sign.Length;
            if (body.Length < target)
            {
                string fill = new string(pad, target - body.Length);
                if (left) return sign + body + fill;
                return pad == '0' ? sign + fill + body : fill + sign + body;
            }
            return sign + body;
        }

        static long ToLong(object? a)
        {
            switch (a)
            {
                case int i: return i;
                case long l: return l;
                case uint u: return u;
                case double d: return (long)d;
                case float f: return (long)f;
                case bool b: return b ? 1 : 0;
                default: throw new FormatException("a number is required, got " + Str(a));
            }
        }

        static double ToDouble(object? a)
        {
            switch (a)
            {
                case int i: return i;
                case long l: return l;
                case uint u: return u;
                case double d: return d;
                case float f: return f;
                case bool b: return b ? 1 : 0;
                default: throw new FormatException("a number is required, got " + Str(a));
            }
        }
    }
}
