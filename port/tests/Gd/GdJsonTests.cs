// GdJson (port/core/Gd/GdVar.cs: Parse, Stringify) against golden/gd/json_*.json (tools/port_export/gd.gd):
// Godot 4.7.2 JSON.stringify(v, indent) (sort_keys = true, full_precision = false) and JSON.parse_string(text).
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Gd
{
    public class GdJsonTests
    {
        /// <summary>The golden input value, with every dictionary's keys REVERSED (the golden file stores them sorted),
        /// so Stringify has to sort them itself.</summary>
        static object? Reversed(object? v)
        {
            if (v is Dictionary<string, object?> d)
            {
                var keys = new List<string>(d.Keys);
                keys.Reverse();
                var g = new GdDict<string, object?>();
                foreach (var k in keys)
                    g[k] = Reversed(d[k]);
                return g;
            }
            if (v is List<object?> l)
            {
                var o = new List<object?>();
                foreach (var e in l)
                    o.Add(Reversed(e));
                return o;
            }
            return v;
        }

        /// <summary>Parse result -> the golden "value" shape (non-finite doubles as {"__f": ...}).</summary>
        static object? Enc(object? v)
        {
            switch (v)
            {
                case double x: return GdVarTests.Encode(x);
                case GdDict<string, object?> d:
                {
                    var o = new Dictionary<string, object?>();
                    foreach (var kv in d)
                        o[kv.Key] = Enc(kv.Value);
                    return o;
                }
                case List<object?> l:
                {
                    var o = new List<object?>();
                    foreach (var e in l)
                        o.Add(Enc(e));
                    return o;
                }
                default: return v;
            }
        }

        /// <summary>Key order, as tools/port_export/gd.gd order(): dict -> [[key, order(value)], ...], array -> [order(e)...], else null.</summary>
        static object? Order(object? v)
        {
            if (v is GdDict<string, object?> d)
            {
                var o = new List<object?>();
                foreach (var kv in d)
                    o.Add(new List<object?> { kv.Key, Order(kv.Value) });
                return o;
            }
            if (v is List<object?> l)
            {
                var o = new List<object?>();
                foreach (var e in l)
                    o.Add(Order(e));
                return o;
            }
            return null;
        }

        static string TypeName(object? v) => v switch
        {
            null => "Nil",
            bool _ => "bool",
            double _ => "float",
            string _ => "String",
            List<object?> _ => "Array",
            GdDict<string, object?> _ => "Dictionary",
            _ => "unexpected C# type " + v.GetType().Name + " (Parse must return GdDict<string, object?> / List<object?> / double / string / bool / null)",
        };

        [Test]
        public void Stringify() => Golden.Run("gd", "json_stringify", item =>
            GdJson.Stringify(Reversed(item.In.Get("v").ToObject()), item.In.Str("indent")));

        // Godot parses numbers with its own strtod, sometimes 1-2 ulp off a correctly rounded parse: 1e-15 relative.
        [Test]
        public void Parse() => Golden.Run("gd", "json_parse", item =>
        {
            var v = GdJson.Parse(item.In.Str("text"));
            return new { value = Enc(v), type = TypeName(v), order = Order(v) };
        }, Tol.Relative(1e-15));

        // Nesting limit: d brackets "[[..]]" (or d braces {"a":{"a":{}}}) parse up to Godot's max depth, then null.
        [Test]
        public void Depth() => Golden.Run("gd", "json_depth", item =>
        {
            int d = item.In.Int("depth");
            bool dicts = item.In.Bool("dicts");
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < d - 1; i++)
                sb.Append(dicts ? "{\"a\":" : "[");
            sb.Append(dicts ? "{" : "[");
            for (int i = 0; i < d; i++)
                sb.Append(dicts ? "}" : "]");
            return GdJson.Parse(sb.ToString()) != null;
        });

        [Test]
        public void OtherNumberTypes()
        {
            // C# callers also hand in int / float / Dictionary-free GdDicts of other value types.
            Assert.AreEqual("[1,2.5,3]", GdJson.Stringify(new List<object?> { 1, 2.5f, (byte)3 }));
            Assert.AreEqual("{\"a\":1,\"b\":\"x\"}", GdJson.Stringify(new GdDict<string, object?> { ["b"] = "x", ["a"] = 1L }));
        }
    }
}
