using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// GDScript's conversions for loosely typed values (<c>object?</c> holding long, double, string, bool, null, List,
    /// GdDict): what <c>int(x)</c>, <c>float(x)</c>, <c>str(x)</c> and truthiness do. Use them only at the loose
    /// boundaries (JSON files, settings values, META tables); typed code never needs them.
    /// JSON numbers from Godot's parser are always doubles (JSON.parse_string("{\"a\": 3}") gives 3.0), so
    /// int(d.get("coins", 150)) in wallet.gd:72 becomes <c>GdVar.Int(d.Get("coins", 150L))</c>.
    /// Card L1-00a (ported by Claude), checked against golden/gd/var_*.json (tools/port_export/gd.gd, godot 4.7.2).
    /// </summary>
    public static class GdVar
    {
        static bool IsInt(object? v) => v is long || v is int || v is short || v is sbyte || v is byte || v is ushort || v is uint;
        static bool IsFloat(object? v) => v is double || v is float;

        /// <summary><c>int(x)</c>: double truncates toward zero; bool 0/1; a String follows Godot's String.to_int():
        /// ASCII digits accumulate wherever they are ("a1b2c3" = 123, "4_2" = 42, "1e5" = 15), the first '.' stops,
        /// and every '-' seen while the number is still 0 flips the sign ("--5" = 5, "0-5" = -5, "1-2" = 12).
        /// null, Array and Dictionary throw (GDScript errors).</summary>
        public static long Int(object? v)
        {
            switch (v)
            {
                case bool b: return b ? 1 : 0;
                case double d: return (long)d;
                case float f: return (long)f;
                case string s: return ToInt(s);
                default:
                    if (IsInt(v)) return Convert.ToInt64(v, CultureInfo.InvariantCulture);
                    throw new InvalidCastException("int() of " + (v == null ? "null" : v.GetType().Name));
            }
        }

        static long ToInt(string s)
        {
            ulong integer = 0;
            bool neg = false;
            foreach (char c in s)
            {
                if (c >= '0' && c <= '9') integer = unchecked(integer * 10 + (ulong)(c - '0'));
                else if (c == '.') break;
                else if (integer == 0 && c == '-') neg = !neg;
            }
            return neg ? unchecked(-(long)integer) : unchecked((long)integer);
        }

        /// <summary><c>float(x)</c>: ints widen, bool 0/1, String uses String.to_float(): leading whitespace skipped,
        /// then the longest prefix [+-]digits[.digits][e[+-]digits] ("12abc" = 12, "1.2.3" = 1.2, "4_2" = 4,
        /// "--5", "nan", "inf", "0x1F" = 0, "1e400" = INF). null and containers throw.</summary>
        public static double Float(object? v)
        {
            switch (v)
            {
                case bool b: return b ? 1.0 : 0.0;
                case double d: return d;
                case float f: return f;
                case string s: return ToFloat(s);
                default:
                    if (IsInt(v)) return Convert.ToInt64(v, CultureInfo.InvariantCulture);
                    throw new InvalidCastException("float() of " + (v == null ? "null" : v.GetType().Name));
            }
        }

        internal static double ToFloat(string s)
        {
            int i = 0, n = s.Length;
            while (i < n && s[i] <= ' ') i++;
            int start = i;
            if (i < n && (s[i] == '+' || s[i] == '-')) i++;
            int digits = 0;
            while (i < n && s[i] >= '0' && s[i] <= '9') { i++; digits++; }
            if (i < n && s[i] == '.') { i++; while (i < n && s[i] >= '0' && s[i] <= '9') { i++; digits++; } }
            if (digits == 0) return 0.0;
            int end = i;
            if (i < n && (s[i] == 'e' || s[i] == 'E'))
            {
                int j = i + 1;
                if (j < n && (s[j] == '+' || s[j] == '-')) j++;
                int ed = 0;
                while (j < n && s[j] >= '0' && s[j] <= '9') { j++; ed++; }
                if (ed > 0) end = j;
            }
            string t = s.Substring(start, end - start);
            if (t.EndsWith(".")) t += "0";
            try { return double.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture); }
            catch (OverflowException) { return t.StartsWith("-") ? double.NegativeInfinity : double.PositiveInfinity; }
        }

        /// <summary><c>str(x)</c>: same as <see cref="GdFormat.Str(object)"/>.</summary>
        public static string Str(object? v) => GdFormat.Str(v);

        /// <summary>GDScript truthiness (<c>if x:</c>): null, false, 0, 0.0, "", empty Array / Dictionary are false
        /// (NaN is true).</summary>
        public static bool Truthy(object? v)
        {
            switch (v)
            {
                case null: return false;
                case bool b: return b;
                case double d: return d != 0.0;
                case float f: return f != 0f;
                case string s: return s.Length > 0;
                case ICollection c: return c.Count > 0;
                default:
                    if (IsInt(v)) return Convert.ToInt64(v, CultureInfo.InvariantCulture) != 0;
                    return true;
            }
        }

        /// <summary>GDScript <c>==</c> between loose values: 3 == 3.0 is true, NaN == NaN false, null == x false unless both
        /// null. Arrays compare element by element and Dictionaries key by key (order ignored), STRICTLY typed inside
        /// ([1] == [1.0] is false). Pairs GDScript rejects with a script error (int vs bool, int vs String,
        /// Array vs Dictionary) return false here.</summary>
        public static bool Equal(object? a, object? b)
        {
            if (a == null || b == null) return a == null && b == null;
            if ((IsInt(a) || IsFloat(a)) && (IsInt(b) || IsFloat(b)))
            {
                if (IsInt(a) && IsInt(b)) return Convert.ToInt64(a, CultureInfo.InvariantCulture) == Convert.ToInt64(b, CultureInfo.InvariantCulture);
                return Convert.ToDouble(a, CultureInfo.InvariantCulture) == Convert.ToDouble(b, CultureInfo.InvariantCulture);
            }
            return Deep(a, b, false);
        }

        static bool Deep(object? a, object? b, bool strict)
        {
            if (a == null || b == null) return a == null && b == null;
            if (strict)
            {
                if (IsInt(a) != IsInt(b) || IsFloat(a) != IsFloat(b)) return false;
                if (IsInt(a)) return Convert.ToInt64(a, CultureInfo.InvariantCulture) == Convert.ToInt64(b, CultureInfo.InvariantCulture);
                if (IsFloat(a)) { double x = Convert.ToDouble(a, CultureInfo.InvariantCulture), y = Convert.ToDouble(b, CultureInfo.InvariantCulture); return x == y || (double.IsNaN(x) && double.IsNaN(y)); }
            }
            if (a is bool ba) return b is bool bb && ba == bb;
            if (a is string sa) return b is string sb && sa == sb;
            if (a is IDictionary da)
            {
                if (!(b is IDictionary db) || da.Count != db.Count) return false;
                foreach (DictionaryEntry e in da)
                {
                    if (!db.Contains(e.Key) || !Deep(e.Value, db[e.Key], true)) return false;
                }
                return true;
            }
            if (a is IList la)
            {
                if (!(b is IList lb) || la.Count != lb.Count) return false;
                for (int i = 0; i < la.Count; i++)
                    if (!Deep(la[i], lb[i], true)) return false;
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// JSON with Godot 4.7's rules (card L1-00b, ported by Claude; golden/gd/json_*.json): parse gives
    /// GdDict&lt;string, object?&gt; / List&lt;object?&gt; / double / string / bool / null (numbers are ALWAYS double);
    /// stringify sorts dictionary keys by code point (Godot's default sort_keys = true), writes floats with
    /// max(1, 14 - floor(log10|x|)) decimals (at most 32), trailing zeros cut but at least ".0", integers as "2",
    /// no spaces when indent is "" ({"a":2.0,"b":1,"c":[1.5,"x"]}), and with an indent puts each entry on its own line
    /// with ": ". Only \" \\ \b \f \n \r \t are escaped; other characters are written as they are.
    /// No System.Text.Json (not in Unity's netstandard2.1 profile without a package): a small hand parser/writer.
    /// </summary>
    public static class GdJson
    {
        /// <summary><c>JSON.parse_string(text)</c>: null on a parse error (as Godot). Godot's quirks kept: trailing commas
        /// ("[1,]", "{\"a\":1,}") and leading zeros ("01") are accepted, "+1" / ".5" / NaN / comments are not, a
        /// duplicate key keeps its first position and its last value, a lone surrogate \ud83d is an error, nesting deeper
        /// than 1025 containers is an error. Godot's own strtod is sometimes 1 ulp off double.Parse (tests allow 1e-15).</summary>
        public static object? Parse(string text)
        {
            var p = new P(text);
            try
            {
                p.Ws();
                var v = p.Value(0);
                p.Ws();
                if (p.I != text.Length) return null;
                return v;
            }
            catch (FormatException) { return null; }
        }

        sealed class P
        {
            readonly string s; public int I;
            public P(string t) { s = t; }
            public void Ws() { while (I < s.Length && (s[I] == ' ' || s[I] == '\t' || s[I] == '\n' || s[I] == '\r')) I++; }
            static FormatException Err() => new FormatException();
            public object? Value(int depth)
            {
                if (I >= s.Length) throw Err();
                char c = s[I];
                if ((c == '{' || c == '[') && depth > 1024) throw Err();
                if (c == '{')
                {
                    I++;
                    var d = new GdDict<string, object?>();
                    Ws();
                    if (I < s.Length && s[I] == '}') { I++; return d; }
                    while (true)
                    {
                        Ws();
                        if (I < s.Length && s[I] == '}') { I++; return d; }   // trailing comma accepted
                        if (I >= s.Length || s[I] != '"') throw Err();
                        string k = Str();
                        Ws();
                        if (I >= s.Length || s[I] != ':') throw Err();
                        I++;
                        Ws();
                        d[k] = Value(depth + 1);
                        Ws();
                        if (I < s.Length && s[I] == ',') { I++; continue; }
                        if (I < s.Length && s[I] == '}') { I++; return d; }
                        throw Err();
                    }
                }
                if (c == '[')
                {
                    I++;
                    var l = new List<object?>();
                    Ws();
                    if (I < s.Length && s[I] == ']') { I++; return l; }
                    while (true)
                    {
                        Ws();
                        if (l.Count > 0 && I < s.Length && s[I] == ']') { I++; return l; }
                        l.Add(Value(depth + 1));
                        Ws();
                        if (I < s.Length && s[I] == ',') { I++; continue; }
                        if (I < s.Length && s[I] == ']') { I++; return l; }
                        throw Err();
                    }
                }
                if (c == '"') return Str();
                if (Lit("true")) return true;
                if (Lit("false")) return false;
                if (Lit("null")) return null;
                if (c == '-' || (c >= '0' && c <= '9')) return Num();
                throw Err();
            }
            bool Lit(string w)
            {
                if (string.CompareOrdinal(s, I, w, 0, w.Length) == 0) { I += w.Length; return true; }
                return false;
            }
            double Num()
            {
                int st = I;
                if (s[I] == '-') I++;
                int dg = 0;
                while (I < s.Length && char.IsDigit(s[I]) && s[I] < 128) { I++; dg++; }
                if (dg == 0) throw Err();
                if (I < s.Length && s[I] == '.') { I++; while (I < s.Length && s[I] >= '0' && s[I] <= '9') I++; }
                if (I < s.Length && (s[I] == 'e' || s[I] == 'E'))
                {
                    I++;
                    if (I < s.Length && (s[I] == '+' || s[I] == '-')) I++;
                    while (I < s.Length && s[I] >= '0' && s[I] <= '9') I++;
                }
                return GdVar.ToFloat(s.Substring(st, I - st));
            }
            string Str()
            {
                I++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (I >= s.Length) throw Err();
                    char c = s[I++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (I >= s.Length) throw Err();
                    char e = s[I++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                        {
                            int u = Hex4();
                            if (u >= 0xD800 && u <= 0xDBFF)
                            {
                                if (I + 1 < s.Length && s[I] == '\\' && s[I + 1] == 'u') { I += 2; int lo = Hex4(); if (lo < 0xDC00 || lo > 0xDFFF) throw Err(); sb.Append((char)u).Append((char)lo); }
                                else throw Err();
                            }
                            else if (u >= 0xDC00 && u <= 0xDFFF) throw Err();
                            else sb.Append((char)u);
                            break;
                        }
                        default: throw Err();
                    }
                }
            }
            int Hex4()
            {
                if (I + 4 > s.Length) throw Err();
                int v = 0;
                for (int k = 0; k < 4; k++)
                {
                    char h = s[I++];
                    int d = h >= '0' && h <= '9' ? h - '0' : h >= 'a' && h <= 'f' ? h - 'a' + 10 : h >= 'A' && h <= 'F' ? h - 'A' + 10 : -1;
                    if (d < 0) throw Err();
                    v = v * 16 + d;
                }
                return v;
            }
        }

        /// <summary><c>JSON.stringify(v, indent)</c> (sort_keys = true, full_precision = false).</summary>
        public static string Stringify(object? v, string indent = "")
        {
            var sb = new StringBuilder();
            W(sb, v, indent, "");
            return sb.ToString();
        }

        static string Num(double x)
        {
            if (x == 0.0) return "0.0";
            int dec = 14 - (int)Math.Floor(Math.Log10(Math.Abs(x)));
            if (dec < 1) dec = 1;
            if (dec > 32) dec = 32;
            string s = GdFormat.Fixed(x, dec);
            if (s.IndexOf('.') >= 0) { s = s.TrimEnd('0'); if (s.EndsWith(".")) s = s.Substring(0, s.Length - 1); }
            if (s == "-0") s = "0";
            if (s.IndexOf('.') < 0) s += ".0";
            return s;
        }

        static int CmpCp(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                int ca = char.ConvertToUtf32(a, i), cb = char.ConvertToUtf32(b, j);
                if (ca != cb) return ca < cb ? -1 : 1;
                i += char.IsSurrogatePair(a, i) ? 2 : 1;
                j += char.IsSurrogatePair(b, j) ? 2 : 1;
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }

        static void W(StringBuilder sb, object? v, string ind, string cur)
        {
            switch (v)
            {
                case null: sb.Append("null"); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case string s: Q(sb, s); return;
                case double d: sb.Append(Num(d)); return;
                case float f: sb.Append(Num(f)); return;
                case IDictionary dict:
                {
                    if (dict.Count == 0) { sb.Append("{}"); return; }
                    var keys = new List<string>();
                    foreach (DictionaryEntry e in dict) keys.Add((string)e.Key);
                    keys.Sort(CmpCp);
                    string inner = cur + ind;
                    sb.Append('{');
                    if (ind.Length > 0) sb.Append('\n');
                    for (int k = 0; k < keys.Count; k++)
                    {
                        if (k > 0) { sb.Append(','); if (ind.Length > 0) sb.Append('\n'); }
                        sb.Append(inner);
                        Q(sb, keys[k]);
                        sb.Append(ind.Length > 0 ? ": " : ":");
                        W(sb, dict[keys[k]], ind, inner);
                    }
                    if (ind.Length > 0) sb.Append('\n').Append(cur);
                    sb.Append('}');
                    return;
                }
                case IEnumerable list:
                {
                    var items = new List<object?>();
                    foreach (object? e in list) items.Add(e);
                    if (items.Count == 0) { sb.Append("[]"); return; }
                    string inner = cur + ind;
                    sb.Append('[');
                    if (ind.Length > 0) sb.Append('\n');
                    for (int k = 0; k < items.Count; k++)
                    {
                        if (k > 0) { sb.Append(','); if (ind.Length > 0) sb.Append('\n'); }
                        sb.Append(inner);
                        W(sb, items[k], ind, inner);
                    }
                    if (ind.Length > 0) sb.Append('\n').Append(cur);
                    sb.Append(']');
                    return;
                }
                default:
                    sb.Append(Convert.ToInt64(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                    return;
            }
        }

        static void Q(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            sb.Append('"');
        }
    }
}
