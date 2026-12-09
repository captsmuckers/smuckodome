// The Gd compat layer (port/core/Gd) against values printed by godot 4.7.2 headless on 2026-12-08
// (scratch scripts, not a golden export: these are fixed facts about the engine, not about game code).
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Tests.Gd
{
    public class GdCompatTests
    {
        [Test]
        public void StrOfFloat()
        {
            Assert.AreEqual("1.0", GdFormat.Str(1.0));
            Assert.AreEqual("0.1", GdFormat.Str(0.1));
            Assert.AreEqual("0.33333333333333", GdFormat.Str(1.0 / 3.0));
            Assert.AreEqual("123456.789", GdFormat.Str(123456.789));
            Assert.AreEqual("100000000000000000000.0", GdFormat.Str(1e20));
            Assert.AreEqual("0.00000025", GdFormat.Str(2.5e-7));
            Assert.AreEqual("100.0", GdFormat.Str(99.99999999999999));
            Assert.AreEqual("1000000000000000.0", GdFormat.Str(1e15));
            Assert.AreEqual("1234567.0", GdFormat.Str(1234567.0));
            Assert.AreEqual("-12.5", GdFormat.Str(-12.5));
            Assert.AreEqual("0.000001", GdFormat.Str(0.000001));
            Assert.AreEqual("0.0", GdFormat.Str(-0.0));
        }

        [Test]
        public void StrOfValues()
        {
            Assert.AreEqual("(0.1, 0.333333, 123.456)", GdFormat.Str(new Vector3(0.1f, 1f / 3f, 123.456f)));
            Assert.AreEqual("(-0.5, 2.0)", GdFormat.Str(new Vector2(-0.5f, 2f)));
            Assert.AreEqual("(1.0, 0.5, 0.25, 1.0)", GdFormat.Str(new Rgba(1f, 0.5f, 0.25f)));
            Assert.AreEqual("[P: (1.0, 2.0, 3.0), S: (4.0, 5.0, 6.0)]", GdFormat.Str(new Aabb(new Vector3(1, 2, 3), new Vector3(4, 5, 6))));
            Assert.AreEqual("[1, \"a\", 2.5]", GdFormat.Str(new List<object?> { 1L, "a", 2.5 }));
            var d = new GdDict<object, object?>();
            d["k"] = 2.0;
            d[3L] = "v";
            Assert.AreEqual("{ \"k\": 2.0, 3: \"v\" }", GdFormat.Str(d));
            Assert.AreEqual("<null>", GdFormat.Str(null));
            Assert.AreEqual("true", GdFormat.Str(true));
        }

        [Test]
        public void Printf()
        {
            Assert.AreEqual("2.2|0.12|3|  2.0|05|1.5|2.0|2|4",
                GdFormat.F("%.1f|%.2f|%d|%5.1f|%02d|%s|%s|%.0f|%.0f", 2.25, 0.125, 3.7, 2.0, 5L, 1.5, 2.0, 2.5, 3.5));
            Assert.AreEqual(" 3.14|2.0   |-01.50|+5|-05| -5",
                GdFormat.F("%5.2f|%-6.1f|%06.2f|%+d|%03d|%3d", 3.14159, 2.0, -1.5, 5L, -5L, -5L));
            Assert.AreEqual("1.500000|2.001|ff|FF|10", GdFormat.F("%f|%.3f|%x|%X|%o", 1.5, 2.0005, 255L, 255L, 8L));
            Assert.AreEqual("0.0|-0.0", GdFormat.F("%.1f|%.1f", -0.0, -0.04));
            Assert.AreEqual("true|<null>|7", GdFormat.F("%s|%s|%s", true, null, 7L));
            Assert.AreEqual("50% loss", GdFormat.F("%d%% loss", 50L));
            Assert.AreEqual("PRACTICE  1:05", GdFormat.F("PRACTICE  %d:%02d", 65L / 60, 65L % 60));
        }

        [Test]
        public void MathFunctions()
        {
            Assert.AreEqual(3.0, GdMath.Round(2.5));
            Assert.AreEqual(-3.0, GdMath.Round(-2.5));
            Assert.AreEqual(2.35, GdMath.Snapped(2.345, 0.01), 1e-12);
            Assert.AreEqual(2L, GdMath.PosMod(-7, 3));
            Assert.AreEqual(1.5, GdMath.FPosMod(-7.5, 3.0));
            Assert.AreEqual(10.0, GdMath.Wrapf(370.0, 0.0, 360.0));
            Assert.AreEqual(5863208u, GdMath.HashString("ab"));
            Assert.AreEqual(Vector3.Zero, Vector3.Zero.Normalized());
        }

        [Test]
        public void StableSort()
        {
            var s = new List<(int, string)> { (3, "a"), (1, "b"), (3, "c"), (1, "d"), (2, "e") };
            GdSort.Custom(s, (x, y) => x.Item1 < y.Item1);
            Assert.AreEqual("b,d,e,a,c", string.Join(",", s.ConvertAll(x => x.Item2)));
        }

        [Test]
        public void OrderedDict()
        {
            var d = new GdDict<int, double>();
            d[1] = 5; d[2] = 5; d[3] = 1;
            d.Remove(1);
            d[1] = 6;      // re-added: goes to the end (mode.gd bump relies on it)
            d[2] = 7;      // existing key keeps its place
            Assert.AreEqual(new List<int> { 2, 3, 1 }, d.Keys());
        }
    }
}
