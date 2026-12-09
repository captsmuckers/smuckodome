// Reading golden inputs: item.In.Long("seed"), item.In.IntList("cards"), item.In.Get("calls")[3].Int(0) ...
// Every accessor names the missing key in its error, so a typo shows up clearly.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace SmuckoDome.Core.Tests.Harness
{
    public static class JsonInput
    {
        public static JsonElement Get(this JsonElement e, string key)
        {
            if (e.ValueKind != JsonValueKind.Object)
                throw new ArgumentException($"input is a {e.ValueKind}, not an object; cannot read \"{key}\"");
            if (!e.TryGetProperty(key, out var v))
                throw new KeyNotFoundException($"input has no key \"{key}\" (keys: {string.Join(", ", e.EnumerateObject().Select(p => p.Name))})");
            return v;
        }

        public static bool Has(this JsonElement e, string key) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out _);

        // Scalars by key.
        public static long Long(this JsonElement e, string key) => e.Get(key).GetInt64();
        public static int Int(this JsonElement e, string key) => e.Get(key).GetInt32();
        public static double Double(this JsonElement e, string key) => e.Get(key).GetDouble();
        public static float Float(this JsonElement e, string key) => (float)e.Get(key).GetDouble();
        public static bool Bool(this JsonElement e, string key) => e.Get(key).GetBoolean();
        public static string Str(this JsonElement e, string key) => e.Get(key).GetString()!;

        // Scalars by array index (for op lists like ["randi_range", 1, 6]).
        public static long Long(this JsonElement e, int i) => e[i].GetInt64();
        public static int Int(this JsonElement e, int i) => e[i].GetInt32();
        public static double Double(this JsonElement e, int i) => e[i].GetDouble();
        public static string Str(this JsonElement e, int i) => e[i].GetString()!;

        // Lists.
        public static List<JsonElement> List(this JsonElement e, string key) => e.Get(key).EnumerateArray().ToList();
        public static List<JsonElement> List(this JsonElement e) => e.EnumerateArray().ToList();
        public static List<int> IntList(this JsonElement e, string key) => e.Get(key).IntList();
        public static List<int> IntList(this JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToList();
        public static List<long> LongList(this JsonElement e, string key) => e.Get(key).EnumerateArray().Select(x => x.GetInt64()).ToList();
        public static List<double> DoubleList(this JsonElement e, string key) => e.Get(key).DoubleList();
        public static List<double> DoubleList(this JsonElement e) => e.EnumerateArray().Select(x => x.GetDouble()).ToList();
        public static List<string> StrList(this JsonElement e, string key) => e.Get(key).EnumerateArray().Select(x => x.GetString()!).ToList();

        /// <summary>
        /// Any JSON value as a plain C# tree, the way GDScript saw it: integer literals -> long, numbers with
        /// '.' or 'e' -> double, strings, bools, null, List&lt;object?&gt;, Dictionary&lt;string, object?&gt;.
        /// (The exporter writes GDScript floats with a '.', e.g. 2.0, so int vs float survives the trip.)
        /// </summary>
        public static object? ToObject(this JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Null: return null;
                case JsonValueKind.True: return true;
                case JsonValueKind.False: return false;
                case JsonValueKind.String: return e.GetString();
                case JsonValueKind.Number:
                {
                    var raw = e.GetRawText();
                    if (raw.IndexOfAny(new[] { '.', 'e', 'E' }) < 0 && e.TryGetInt64(out long l))
                        return l;
                    return e.GetDouble();
                }
                case JsonValueKind.Array:
                    return e.EnumerateArray().Select(ToObject).ToList();
                case JsonValueKind.Object:
                {
                    var d = new Dictionary<string, object?>();
                    foreach (var p in e.EnumerateObject())
                        d[p.Name] = p.Value.ToObject();
                    return d;
                }
            }
            throw new ArgumentException("unsupported JSON kind " + e.ValueKind);
        }
    }
}
