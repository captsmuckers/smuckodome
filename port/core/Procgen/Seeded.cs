// Port of scripts/procgen/seeded.gd (the random-draw half and layout_hash). The symmetry helpers
// (mirror_x, rotate_n, ring, ...) need the shared vector types and are not ported yet.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Procgen
{
    /// <summary>
    /// Seeded randomness for procedural layouts: one stream per (seed, salts...). Bit-exact with the Godot
    /// build (tests/Procgen/SeededTests.cs against golden/procgen).
    /// </summary>
    public sealed partial class Seeded
    {
        public readonly GodotRng Rng;
        public readonly long SeedUsed;

        /// <summary>Seeded.new(base, salts). Salts are ints (int/long) or strings.</summary>
        public Seeded(long baseSeed = 0, IEnumerable<object>? salts = null)
        {
            SeedUsed = Derive(baseSeed, salts ?? Array.Empty<object>());
            Rng = new GodotRng(SeedUsed);
        }

        /// <summary>A 31-bit hash step (no 64-bit overflow).</summary>
        public static long Mix(long h, long v)
        {
            h = (h ^ (v & 0x7FFFFFFF)) & 0x7FFFFFFF;
            h = ((h ^ (h >> 16)) * 0x45D9F3B) & 0x7FFFFFFF;
            h = ((h ^ (h >> 16)) * 0x45D9F3B) & 0x7FFFFFFF;
            return (h ^ (h >> 16)) & 0x7FFFFFFF;
        }

        /// <summary>seed + salts -> a stream seed. Strings are hashed by Unicode code point (like GDScript's
        /// unicode_at), so characters outside the BMP count once, not as two UTF-16 halves.</summary>
        public static long Derive(long baseSeed, IEnumerable<object> salts)
        {
            long h = Mix(0x1234567, baseSeed & 0x7FFFFFFF);
            h = Mix(h, (baseSeed >> 31) & 0x7FFFFFFF);
            foreach (var s in salts)
            {
                if (s is string str)
                {
                    for (int i = 0; i < str.Length; i++)
                    {
                        int cp = char.ConvertToUtf32(str, i);
                        if (char.IsHighSurrogate(str[i]))
                            i++;
                        h = Mix(h, cp);
                    }
                }
                else if (s is double || s is float)
                {
                    h = Mix(h, (long)Math.Truncate(Convert.ToDouble(s, CultureInfo.InvariantCulture))); // int(1.7) == 1
                }
                else
                {
                    h = Mix(h, Convert.ToInt64(s, CultureInfo.InvariantCulture));
                }
            }
            return h;
        }

        /// <summary>f(a, b): rng.randf_range(a, b) (float math, like Godot).</summary>
        public float F(float a, float b) => Rng.RandfRange(a, b);

        /// <summary>i(a, b): rng.randi_range(a, b), inclusive.</summary>
        public int I(int a, int b) => Rng.RandiRange(a, b);

        public bool Chance(double p) => Rng.Randf() < p;

        /// <summary>A value from a..b on a grid of `step`.</summary>
        public double OnGrid(double a, double b, double step)
        {
            int n = (int)Math.Floor((b - a) / step + 0.0001);
            return a + step * (double)I(0, Math.Max(n, 0));
        }

        /// <summary>A random element, or default (null) for an empty list (no draw then).</summary>
        public T Pick<T>(IReadOnlyList<T> arr)
        {
            if (arr.Count == 0)
                return default!;
            return arr[I(0, arr.Count - 1)];
        }

        /// <summary>Index by weight (weights &gt;= 0; all zero = uniform).</summary>
        public int PickWeighted(IReadOnlyList<double> weights)
        {
            double tot = 0.0;
            foreach (var w in weights)
                tot += Math.Max(w, 0.0);
            if (tot <= 0.0)
                return I(0, weights.Count - 1);
            double r = Rng.Randf() * tot;
            for (int k = 0; k < weights.Count; k++)
            {
                r -= Math.Max(weights[k], 0.0);
                if (r < 0.0)
                    return k;
            }
            return weights.Count - 1;
        }

        /// <summary>A shuffled copy (Fisher-Yates with randi_range on this stream).</summary>
        public List<T> Shuffled<T>(IEnumerable<T> arr)
        {
            var output = new List<T>(arr);
            for (int k = output.Count - 1; k > 0; k--)
            {
                int j = I(0, k);
                T t = output[k];
                output[k] = output[j];
                output[j] = t;
            }
            return output;
        }

        /// <summary>
        /// md5 of a canonical string: equal on two peers iff they built the same thing. Supported values:
        /// null, bool, int/long, float/double (rounded to 1/1000), string, IList (in order),
        /// IDictionary with any keys (sorted by their string form). Vectors are not supported yet.
        /// </summary>
        public static string LayoutHash(object? v)
        {
            using var md5 = MD5.Create();
            byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(Canon(v)));
            var sb = new StringBuilder(32);
            foreach (byte b in hash)
                sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static string Canon(object? v)
        {
            switch (v)
            {
                case null:
                    return "<null>";
                case bool b:
                    return b ? "1" : "0";
                case float f:
                    return Canon((double)f);
                case double d:
                    return ((long)Math.Round(d * 1000.0, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);
                case int or long or short or byte or uint:
                    return Convert.ToInt64(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                case string s:
                    return s;
                // seeded.gd:111-120: vectors, rects and colours (32-bit components, each canonised as a float).
                case System.Numerics.Vector3 v3:
                    return "(" + Canon(v3.X) + "," + Canon(v3.Y) + "," + Canon(v3.Z) + ")";
                case System.Numerics.Vector2 v2:
                    return "(" + Canon(v2.X) + "," + Canon(v2.Y) + ")";
                case SmuckoDome.Core.Gd.Rect2 r2:
                    return "[" + Canon(r2.Position) + "," + Canon(r2.Size) + "]";
                case SmuckoDome.Core.Gd.Aabb ab:
                    return "[" + Canon(ab.Position) + "," + Canon(ab.Size) + "]";
                case SmuckoDome.Core.Gd.Rgba col:
                    return "#" + Canon(col.R) + "," + Canon(col.G) + "," + Canon(col.B);
                // Vector2i is not in _canon's match: it falls through to str(v) = "(x, y)" (with a space).
                case SmuckoDome.Core.Gd.Vector2I vi:
                    return vi.ToString();
                case IDictionary dict:
                {
                    var keys = new List<object>();
                    foreach (var k in dict.Keys)
                        keys.Add(k);
                    var sorted = keys.OrderBy(k => Str(k), StringComparer.Ordinal).ToList();
                    var parts = sorted.Select(k => Str(k) + ":" + Canon(dict[k]));
                    return "{" + string.Join(",", parts) + "}";
                }
                case IEnumerable list:
                {
                    var parts = new List<string>();
                    foreach (var x in list)
                        parts.Add(Canon(x));
                    return "[" + string.Join(",", parts) + "]";
                }
            }
            throw new ArgumentException("Seeded.Canon: unsupported value type " + v.GetType().Name);
        }

        // str(k) for a dictionary key.
        static string Str(object k) => k switch
        {
            string s => s,
            bool b => b ? "true" : "false",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => k.ToString() ?? "",
        };
    }
}
