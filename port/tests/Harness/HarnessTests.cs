// Tests of the harness itself, so a broken comparer can never wave a wrong port through.
using System.Collections.Generic;
using System.Text.Json;
using NUnit.Framework;

namespace SmuckoDome.Core.Tests.Harness
{
    public class HarnessTests
    {
        static JsonElement J(string json) => JsonDocument.Parse(json).RootElement;

        [Test]
        public void EqualTreesMatch()
        {
            Assert.IsNull(Compare.First(J("{\"a\":[1,2.5,\"x\",true,null],\"b\":{\"c\":-3}}"),
                new { a = new object?[] { 1, 2.5, "x", true, null }, b = new Dictionary<string, object> { ["c"] = -3L } }, "out", Tol.Exact));
            Assert.IsNull(Compare.First(J("[7,true]"), (7, true), "out", Tol.Exact));
            Assert.IsNull(Compare.First(J("4294967295"), uint.MaxValue, "out", Tol.Exact));
            Assert.IsNull(Compare.First(J("0.30000001192092896"), 0.3f, "out", Tol.Exact));
        }

        [Test]
        public void DifferencesAreFoundWithTheirPath()
        {
            StringAssert.Contains("out.a[1]", Compare.First(J("{\"a\":[1,2]}"), new { a = new[] { 1, 3 } }, "out", Tol.Exact));
            StringAssert.Contains("expected 2 elements, got 3", Compare.First(J("[1,2]"), new[] { 1, 2, 3 }, "out", Tol.Exact));
            StringAssert.Contains("missing", Compare.First(J("{\"a\":1,\"b\":2}"), new { a = 1 }, "out", Tol.Exact));
            StringAssert.Contains("keys the golden data does not", Compare.First(J("{\"a\":1}"), new { a = 1, z = 2 }, "out", Tol.Exact));
            Assert.IsNotNull(Compare.First(J("true"), 1, "out", Tol.Exact));
            Assert.IsNotNull(Compare.First(J("\"1\""), 1, "out", Tol.Exact));
            Assert.IsNotNull(Compare.First(J("5"), 6L, "out", Tol.Exact));
            Assert.IsNotNull(Compare.First(J("null"), 0, "out", Tol.Exact));
        }

        [Test]
        public void FloatTolerance()
        {
            Assert.IsNotNull(Compare.First(J("0.1"), 0.1 + 1e-15, "out", Tol.Exact));
            Assert.IsNull(Compare.First(J("0.1"), 0.1 + 1e-15, "out", Tol.Default));
            Assert.IsNotNull(Compare.First(J("0.1"), 0.1 + 1e-6, "out", Tol.Default));
            Assert.IsNull(Compare.First(J("1000.0"), 1000.0005, "out", Tol.Float32));
            Assert.IsNull(Compare.First(J("2"), 2.0, "out", Tol.Exact));   // a GDScript int may be computed as a double
        }

        [Test]
        public void InputsRoundTripIntVsFloat()
        {
            var v = J("{\"i\":2,\"f\":2.0,\"e\":1e-09,\"s\":\"x\",\"l\":[1,{\"k\":null}]}").ToObject() as Dictionary<string, object?>;
            Assert.IsInstanceOf<long>(v!["i"]);
            Assert.IsInstanceOf<double>(v["f"]);
            Assert.IsInstanceOf<double>(v["e"]);
            Assert.IsInstanceOf<List<object?>>(v["l"]);
        }
    }
}
