// GdVar (port/core/Gd/GdVar.cs: Int, Float, Truthy, Equal) against golden/gd/var_*.json (tools/port_export/gd.gd):
// what Godot 4.7.2's int(x), float(x), `if x:` and == do on loose values.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Gd
{
    public class GdVarTests
    {
        /// <summary>A golden input as the loose C# value GDScript had: long, double, string, bool, null,
        /// List&lt;object?&gt;, GdDict&lt;string, object?&gt;. {"__f": "nan"|"inf"|"-inf"} is a non-finite double.</summary>
        internal static object? Decode(object? v)
        {
            if (v is Dictionary<string, object?> d)
            {
                if (d.Count == 1 && d.TryGetValue("__f", out var f) && f is string tag)
                    return tag == "nan" ? double.NaN : tag == "inf" ? double.PositiveInfinity : double.NegativeInfinity;
                var g = new GdDict<string, object?>();
                foreach (var kv in d)
                    g[kv.Key] = Decode(kv.Value);
                return g;
            }
            if (v is List<object?> l)
            {
                var o = new List<object?>();
                foreach (var e in l)
                    o.Add(Decode(e));
                return o;
            }
            return v;
        }

        /// <summary>A double as the golden file writes it (non-finite as {"__f": ...}).</summary>
        internal static object Encode(double x)
        {
            if (double.IsNaN(x)) return new Dictionary<string, object> { ["__f"] = "nan" };
            if (double.IsInfinity(x)) return new Dictionary<string, object> { ["__f"] = x > 0 ? "inf" : "-inf" };
            return x;
        }

        static object? In(GoldenItem item, string key) => Decode(item.In.Get(key).ToObject());

        [Test]
        public void Int() => Golden.Run("gd", "var_int", item => GdVar.Int(In(item, "v")));

        // Godot's String.to_float() is its own strtod, sometimes 1-2 ulp off a correctly rounded parse: 1e-15 relative.
        [Test]
        public void Float() => Golden.Run("gd", "var_float", item => Encode(GdVar.Float(In(item, "v"))), Tol.Relative(1e-15));

        [Test]
        public void Truthy() => Golden.Run("gd", "var_truthy", item => GdVar.Truthy(In(item, "v")));

        [Test]
        public void Equal() => Golden.Run("gd", "var_equal", item => GdVar.Equal(In(item, "a"), In(item, "b")));

        [Test]
        public void NullAndContainersThrow()
        {
            // int(null) / float(null) / int([]) are script errors in GDScript.
            Assert.That(() => GdVar.Int(null), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.That(() => GdVar.Float(null), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.That(() => GdVar.Int(new List<object?>()), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.That(() => GdVar.Int(new GdDict<string, object?>()), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
        }

        [Test]
        public void OtherNumberTypesAndMismatchedPairs()
        {
            // C# callers may hand in int / float as well as long / double.
            Assert.AreEqual(7L, GdVar.Int(7));
            Assert.AreEqual(-2L, GdVar.Int(-2.9f));
            Assert.AreEqual(2.5, GdVar.Float(2.5f));
            Assert.AreEqual(3.0, GdVar.Float(3));
            Assert.IsTrue(GdVar.Truthy(5));
            Assert.IsFalse(GdVar.Truthy(0f));
            Assert.IsTrue(GdVar.Equal(3, 3L));
            Assert.IsTrue(GdVar.Equal(3L, 3.0));
            // Pairs GDScript's == rejects with a script error (int vs bool, int vs String, Array vs Dictionary):
            // the port returns false (GdVar.cs doc comment).
            Assert.IsFalse(GdVar.Equal(1L, true));
            Assert.IsFalse(GdVar.Equal(1L, "1"));
            Assert.IsFalse(GdVar.Equal("", false));
            Assert.IsFalse(GdVar.Equal(new List<object?>(), new GdDict<string, object?>()));
        }
    }
}
