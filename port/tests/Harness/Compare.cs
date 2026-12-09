// Tree comparison of a golden JSON value against a C# value, with float tolerance. Returns the first
// difference as text ("at out.draws[17]: expected 5 (int), got 6 (Int32)") or null when equal.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace SmuckoDome.Core.Tests.Harness
{
    /// <summary>
    /// Float tolerance. A float pair matches when |a - b| &lt;= Abs or |a - b| &lt;= Rel * max(|a|, |b|).
    /// Integers, strings and bools are always compared exactly.
    /// </summary>
    public sealed class Tol
    {
        public readonly double Abs;
        public readonly double Rel;

        public Tol(double abs, double rel)
        {
            Abs = abs;
            Rel = rel;
        }

        /// <summary>Bit-exact floats (use for RNG output and anything that must replay identically).</summary>
        public static readonly Tol Exact = new Tol(0, 0);

        /// <summary>The default: 1e-9 absolute or relative. Right for double math ported as double math.</summary>
        public static readonly Tol Default = new Tol(1e-9, 1e-9);

        /// <summary>For values Godot computed in 32-bit float (real_t: Vector3, RandomNumberGenerator.randf_range,
        /// Transform math) that C# computes in double: 1e-5 absolute or 1e-6 relative.</summary>
        public static readonly Tol Float32 = new Tol(1e-5, 1e-6);

        public static Tol Absolute(double abs) => new Tol(abs, 0);
        public static Tol Relative(double rel) => new Tol(0, rel);

        public bool Equal(double a, double b)
        {
            if (a.Equals(b))
                return true; // also NaN == NaN, inf == inf
            double d = Math.Abs(a - b);
            return d <= Abs || d <= Rel * Math.Max(Math.Abs(a), Math.Abs(b));
        }

        public override string ToString() => Abs == 0 && Rel == 0 ? "exact" : $"abs {Abs:g3} / rel {Rel:g3}";
    }

    public static class Compare
    {
        /// <summary>The first difference between expected (golden JSON) and actual (C#), or null.</summary>
        public static string? First(JsonElement expected, object? actual, string path, Tol tol)
        {
            switch (expected.ValueKind)
            {
                case JsonValueKind.Null:
                    return actual == null ? null : At(path, "null", actual);

                case JsonValueKind.True:
                case JsonValueKind.False:
                {
                    bool e = expected.GetBoolean();
                    if (actual is bool b)
                        return b == e ? null : At(path, e ? "true" : "false", actual);
                    return At(path, (e ? "true" : "false") + " (bool)", actual, "a bool");
                }

                case JsonValueKind.String:
                {
                    string e = expected.GetString()!;
                    if (actual is string s)
                        return s == e ? null : At(path, Quote(e), actual) + FirstCharDiff(e, s);
                    if (actual is char c)
                        return e == c.ToString() ? null : At(path, Quote(e), actual);
                    return At(path, Quote(e) + " (string)", actual, "a string");
                }

                case JsonValueKind.Number:
                    return Number(expected, actual, path, tol);

                case JsonValueKind.Array:
                {
                    List<object?> act;
                    if (actual is System.Runtime.CompilerServices.ITuple tup)   // (a, b) compares like [a, b]
                        act = Enumerable.Range(0, tup.Length).Select(k => tup[k]).ToList();
                    else if (actual == null || actual is string || !(actual is IEnumerable en))
                        return At(path, "an array of " + expected.GetArrayLength(), actual, "a list/array/tuple");
                    else
                        act = en.Cast<object?>().ToList();
                    int n = expected.GetArrayLength();
                    int i = 0;
                    foreach (var e in expected.EnumerateArray())
                    {
                        if (i >= act.Count)
                            return $"at {path}: expected {n} elements, got {act.Count} (first missing: {path}[{i}] = {Short(e)})";
                        var d = First(e, act[i], $"{path}[{i}]", tol);
                        if (d != null)
                            return d;
                        i++;
                    }
                    if (act.Count > n)
                        return $"at {path}: expected {n} elements, got {act.Count} (first extra: {path}[{n}] = {Show(act[n])})";
                    return null;
                }

                case JsonValueKind.Object:
                {
                    var map = AsMap(actual);
                    if (map == null)
                        return At(path, "an object {" + string.Join(", ", expected.EnumerateObject().Select(p => p.Name)) + "}",
                            actual, "a dictionary or an object with those members");
                    foreach (var p in expected.EnumerateObject())
                    {
                        if (!map.TryGetValue(p.Name, out var v))
                            return $"at {path}.{p.Name}: missing in the C# result (expected {Short(p.Value)}). C# keys: [{string.Join(", ", map.Keys)}]";
                        var d = First(p.Value, v, path + "." + p.Name, tol);
                        if (d != null)
                            return d;
                    }
                    var extra = map.Keys.Where(k => !expected.TryGetProperty(k, out _)).ToList();
                    if (extra.Count > 0)
                        return $"at {path}: the C# result has keys the golden data does not: [{string.Join(", ", extra)}]";
                    return null;
                }
            }
            return $"at {path}: unsupported JSON kind {expected.ValueKind}";
        }

        static string? Number(JsonElement expected, object? actual, string path, Tol tol)
        {
            string raw = expected.GetRawText();
            bool expectedIsInt = raw.IndexOfAny(new[] { '.', 'e', 'E' }) < 0;
            switch (actual)
            {
                case sbyte _: case byte _: case short _: case ushort _: case int _: case uint _: case long _:
                {
                    long a = Convert.ToInt64(actual, CultureInfo.InvariantCulture);
                    if (expectedIsInt)
                        return expected.TryGetInt64(out long e) && e == a ? null : At(path, raw + " (int)", actual);
                    return tol.Equal(expected.GetDouble(), a) ? null : At(path, raw + " (float)", actual) + $"  [tolerance {tol}]";
                }
                case ulong u:
                {
                    if (expectedIsInt && expected.TryGetInt64(out long e))
                        return unchecked((ulong)e) == u && e >= 0 ? null : At(path, raw + " (int)", actual);
                    if (expectedIsInt && expected.TryGetUInt64(out ulong eu))
                        return eu == u ? null : At(path, raw + " (int)", actual);
                    return tol.Equal(expected.GetDouble(), u) ? null : At(path, raw, actual) + $"  [tolerance {tol}]";
                }
                case float f:
                    return CompareFloat(expected.GetDouble(), f, raw, actual, path, tol);
                case double d:
                    return CompareFloat(expected.GetDouble(), d, raw, actual, path, tol);
                case decimal m:
                    return CompareFloat(expected.GetDouble(), (double)m, raw, actual, path, tol);
            }
            return At(path, raw + (expectedIsInt ? " (int)" : " (float)"), actual, "a number");
        }

        static string? CompareFloat(double e, double a, string raw, object actual, string path, Tol tol)
        {
            if (tol.Equal(e, a))
                return null;
            return At(path, raw, actual) + $"  [diff {Math.Abs(e - a):g6}, tolerance {tol}]";
        }

        /// <summary>A C# value as string-keyed members: IDictionary, or the public properties/fields of an
        /// object (anonymous types, records, small classes). Value tuples use Item1, Item2, ...</summary>
        public static Dictionary<string, object?>? AsMap(object? actual)
        {
            if (actual == null || actual is string || actual.GetType().IsPrimitive)
                return null;
            if (actual is IDictionary dict)
            {
                var m = new Dictionary<string, object?>();
                foreach (DictionaryEntry kv in dict)
                    m[Convert.ToString(kv.Key, CultureInfo.InvariantCulture) ?? ""] = kv.Value;
                return m;
            }
            if (actual is IEnumerable)
                return null;
            var map = new Dictionary<string, object?>();
            var t = actual.GetType();
            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (p.GetIndexParameters().Length == 0)
                    map[p.Name] = p.GetValue(actual);
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                map[f.Name] = f.GetValue(actual);
            return map;
        }

        static string At(string path, string expected, object? actual, string? wanted = null)
        {
            string s = $"at {path}: expected {expected}, got {Show(actual)}";
            if (wanted != null)
                s += $" (the C# value must be {wanted})";
            return s;
        }

        static string Show(object? v)
        {
            if (v == null)
                return "null";
            string text = v switch
            {
                string s => Quote(s),
                bool b => b ? "true" : "false",
                double d => d.ToString("R", CultureInfo.InvariantCulture),
                float f => f.ToString("R", CultureInfo.InvariantCulture) + " (as double " + ((double)f).ToString("R", CultureInfo.InvariantCulture) + ")",
                IFormattable fm => fm.ToString(null, CultureInfo.InvariantCulture),
                IEnumerable en => "[" + string.Join(", ", en.Cast<object?>().Take(8).Select(Show)) + (en.Cast<object?>().Count() > 8 ? ", ..." : "") + "]",
                _ => v.ToString() ?? "",
            };
            return $"{text} ({v.GetType().Name})";
        }

        static string Short(JsonElement e)
        {
            var s = e.GetRawText();
            return s.Length > 80 ? s.Substring(0, 80) + "..." : s;
        }

        static string Quote(string s) => "\"" + s + "\"";

        static string FirstCharDiff(string e, string a)
        {
            int n = Math.Min(e.Length, a.Length);
            for (int i = 0; i < n; i++)
                if (e[i] != a[i])
                    return $" (first different character at index {i})";
            return $" (one is a prefix of the other; lengths {e.Length} vs {a.Length})";
        }
    }
}
