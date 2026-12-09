// NetWriter / NetReader / InputFrame.Of (port/core/Net/NetTypes.cs). New code, no GDScript source and no golden data:
// fixed byte layouts (from the NetWriter doc comment) plus seeded round-trip property tests.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Core.Tests.Net
{
    public class NetCodecTests
    {
        static string Hex(NetWriter w)
        {
            var seg = w.ToSegment();
            var parts = new List<string>();
            for (int i = 0; i < seg.Count; i++)
                parts.Add(seg.Array![seg.Offset + i].ToString("X2"));
            return string.Join(" ", parts);
        }

        static string Bytes(Action<NetWriter> write)
        {
            var w = new NetWriter();
            write(w);
            return Hex(w);
        }

        static NetReader ReaderOf(NetWriter w) => new NetReader(w.ToSegment());

        static NetReader ReaderOf(params byte[] b) => new NetReader(new ArraySegment<byte>(b));

        [Test]
        public void FixedLayouts()
        {
            Assert.AreEqual("01", Bytes(w => w.Bool(true)));
            Assert.AreEqual("00", Bytes(w => w.Bool(false)));
            Assert.AreEqual("AB", Bytes(w => w.Byte(0xAB)));
            Assert.AreEqual("78 56 34 12", Bytes(w => w.Int(0x12345678)));
            Assert.AreEqual("FF FF FF FF", Bytes(w => w.Int(-1)));
            Assert.AreEqual("00 00 00 80", Bytes(w => w.Int(int.MinValue)));
            Assert.AreEqual("EF CD AB 89 67 45 23 01", Bytes(w => w.Long(0x0123456789ABCDEFL)));
            Assert.AreEqual("FE FF FF FF FF FF FF FF", Bytes(w => w.Long(-2)));
            Assert.AreEqual("00 00 80 3F", Bytes(w => w.Float(1f)));
            Assert.AreEqual("00 00 C0 BF", Bytes(w => w.Float(-1.5f)));
            Assert.AreEqual("00 00 00 00 00 00 F0 3F", Bytes(w => w.Double(1.0)));
            Assert.AreEqual("9A 99 99 99 99 99 B9 3F", Bytes(w => w.Double(0.1)));
            Assert.AreEqual("00 00 80 3F 00 00 00 40", Bytes(w => w.Vec2(new Vector2(1, 2))));
            Assert.AreEqual("00 00 80 3F 00 00 00 40 00 00 40 40", Bytes(w => w.Vec3(new Vector3(1, 2, 3))));
            Assert.AreEqual("00 00 80 3F 00 00 00 40 00 00 40 40 00 00 80 40", Bytes(w => w.Quat(new Quaternion(1, 2, 3, 4))));
            Assert.AreEqual("00 00 00 3F 00 00 80 3F 00 00 00 00 00 00 80 3F", Bytes(w => w.Color(new Rgba(0.5f, 1f, 0f, 1f))));
        }

        [Test]
        public void VarIntLayout()
        {
            Assert.AreEqual("00", Bytes(w => w.VarInt(0)));
            Assert.AreEqual("01", Bytes(w => w.VarInt(-1)));
            Assert.AreEqual("02", Bytes(w => w.VarInt(1)));
            Assert.AreEqual("03", Bytes(w => w.VarInt(-2)));
            Assert.AreEqual("7E", Bytes(w => w.VarInt(63)));
            Assert.AreEqual("7F", Bytes(w => w.VarInt(-64)));
            Assert.AreEqual("80 01", Bytes(w => w.VarInt(64)));
            Assert.AreEqual("81 01", Bytes(w => w.VarInt(-65)));
            Assert.AreEqual("AC 02", Bytes(w => w.VarInt(150)));
            Assert.AreEqual("FE FF FF FF FF FF FF FF FF 01", Bytes(w => w.VarInt(long.MaxValue)));
            Assert.AreEqual("FF FF FF FF FF FF FF FF FF 01", Bytes(w => w.VarInt(long.MinValue)));
            // Byte counts: |v| < 64 -> 1, < 8192 -> 2, < 2^20 -> 3 ...
            foreach (var (v, n) in new[] { (0L, 1), (63L, 1), (-64L, 1), (64L, 2), (-65L, 2), (8191L, 2), (-8192L, 2),
                         (8192L, 3), (1048575L, 3), (1048576L, 4), (int.MaxValue, 5), (int.MinValue, 5), (1L << 55, 9), (1L << 62, 10) })
            {
                var w = new NetWriter();
                w.VarInt(v);
                Assert.AreEqual(n, w.ToSegment().Count, "VarInt(" + v + ") byte count");
            }
        }

        [Test]
        public void StringLayout()
        {
            Assert.AreEqual("00", Bytes(w => w.String("")));
            Assert.AreEqual("06 61 62 63", Bytes(w => w.String("abc")));
            Assert.AreEqual("04 C3 A9", Bytes(w => w.String("é")));                // 2 UTF-8 bytes, VarInt(2) = 04
            Assert.AreEqual("08 F0 9F 98 80", Bytes(w => w.String("😀")));         // 4 UTF-8 bytes (one surrogate pair)
            var big = new string('x', 100);
            Assert.AreEqual("C8 01", Bytes(w => w.String(big)).Substring(0, 5));   // VarInt(100) = C8 01
        }

        [Test]
        public void VarLayout()
        {
            Assert.AreEqual("00", Bytes(w => w.Var(null)));
            Assert.AreEqual("01 01", Bytes(w => w.Var(true)));
            Assert.AreEqual("02 0A", Bytes(w => w.Var(5L)));
            Assert.AreEqual("02 0A", Bytes(w => w.Var(5)));
            Assert.AreEqual("03 00 00 00 00 00 00 F8 3F", Bytes(w => w.Var(1.5)));
            Assert.AreEqual("03 00 00 00 00 00 00 F8 3F", Bytes(w => w.Var(1.5f)));
            Assert.AreEqual("04 02 61", Bytes(w => w.Var("a")));
            Assert.AreEqual("05 04 02 02 00", Bytes(w => w.Var(new List<object?> { 1L, null })));
            var d = new GdDict<string, object?>();
            d["b"] = 1L;
            d["a"] = "x";
            Assert.AreEqual("06 04 02 62 02 02 02 61 04 02 78", Bytes(w => w.Var(d)));   // insertion order, not sorted
            Assert.Throws<ArgumentException>(() => new NetWriter().Var(new object()));
        }

        [Test]
        public void RoundTripEveryType()
        {
            var rnd = new Random(1234);
            var w = new NetWriter();
            for (int round = 0; round < 500; round++)
            {
                w.Reset();
                bool b = rnd.Next(2) == 1;
                byte by = (byte)rnd.Next(256);
                int i = rnd.Next(int.MinValue, int.MaxValue);
                long vi = round < 20 ? new[] { 0L, 1L, -1L, 63L, -64L, 64L, -65L, long.MaxValue, long.MinValue, int.MaxValue,
                    int.MinValue, 127L, 128L, -128L, 255L, 256L, 8191L, 8192L, -8192L, -8193L }[round]
                    : ((long)rnd.Next() << 33) ^ ((long)rnd.Next() << 2) ^ rnd.Next(4) ^ (rnd.Next(2) == 0 ? 0 : long.MinValue) >> rnd.Next(64);
                long l = ((long)rnd.Next() << 32) ^ (uint)rnd.Next() ^ (rnd.Next(2) == 0 ? 0 : long.MinValue);
                float f = round == 0 ? float.NaN : round == 1 ? float.NegativeInfinity : (float)(rnd.NextDouble() * 2e6 - 1e6);
                double dd = round == 0 ? double.NaN : round == 1 ? -0.0 : round == 2 ? double.Epsilon : (rnd.NextDouble() - 0.5) * Math.Pow(10, rnd.Next(-30, 30));
                string s = RandomString(rnd, rnd.Next(0, round % 50 == 0 ? 300 : 20));
                var v2 = new Vector2((float)rnd.NextDouble(), -(float)rnd.NextDouble());
                var v3 = new Vector3((float)rnd.NextDouble() * 100, float.PositiveInfinity, -0.25f);
                var q = new Quaternion((float)rnd.NextDouble(), 0.5f, -0.5f, (float)rnd.NextDouble());
                var c = new Rgba((float)rnd.NextDouble(), 0.25f, 1f, (float)rnd.NextDouble());
                w.Bool(b); w.Byte(by); w.Int(i); w.VarInt(vi); w.Long(l); w.Float(f); w.Double(dd); w.String(s);
                w.Vec2(v2); w.Vec3(v3); w.Quat(q); w.Color(c);
                var r = ReaderOf(w);
                Assert.AreEqual(b, r.Bool(), "Bool round " + round);
                Assert.AreEqual(by, r.Byte(), "Byte");
                Assert.AreEqual(i, r.Int(), "Int");
                Assert.AreEqual(vi, r.VarInt(), "VarInt");
                Assert.AreEqual(l, r.Long(), "Long");
                Assert.AreEqual(BitConverter.SingleToInt32Bits(f), BitConverter.SingleToInt32Bits(r.Float()), "Float bits");
                Assert.AreEqual(BitConverter.DoubleToInt64Bits(dd), BitConverter.DoubleToInt64Bits(r.Double()), "Double bits");
                Assert.AreEqual(s, r.String(), "String");
                Assert.AreEqual(v2, r.Vec2(), "Vec2");
                Assert.AreEqual(v3, r.Vec3(), "Vec3");
                Assert.AreEqual(q, r.Quat(), "Quat");
                var c2 = r.Color();
                Assert.AreEqual((c.R, c.G, c.B, c.A), (c2.R, c2.G, c2.B, c2.A), "Color");
                Assert.IsTrue(r.AtEnd, "AtEnd after reading everything");
            }
        }

        static string RandomString(Random rnd, int n)
        {
            var sb = new System.Text.StringBuilder();
            string[] pool = { "a", "Z", "0", " ", "é", "日", "😀", "\n", "\"", "\0" };
            for (int k = 0; k < n; k++)
                sb.Append(pool[rnd.Next(pool.Length)]);
            return sb.ToString();
        }

        static object? RandomVar(Random rnd, int depth)
        {
            switch (rnd.Next(depth > 3 ? 5 : 7))
            {
                case 0: return null;
                case 1: return rnd.Next(2) == 1;
                case 2: return ((long)rnd.Next() << rnd.Next(32)) * (rnd.Next(2) == 0 ? 1 : -1);
                case 3: return (rnd.NextDouble() - 0.5) * 1e6;
                case 4: return RandomString(rnd, rnd.Next(8));
                case 5:
                {
                    var l = new List<object?>();
                    for (int k = rnd.Next(5); k > 0; k--)
                        l.Add(RandomVar(rnd, depth + 1));
                    return l;
                }
                default:
                {
                    var d = new GdDict<string, object?>();
                    for (int k = rnd.Next(5); k > 0; k--)
                        d[RandomString(rnd, rnd.Next(1, 4))] = RandomVar(rnd, depth + 1);
                    return d;
                }
            }
        }

        /// <summary>Deep equality that also checks C# types and GdDict key ORDER.</summary>
        static void AssertSameVar(object? want, object? got, string path)
        {
            if (want == null) { Assert.IsNull(got, path); return; }
            Assert.IsNotNull(got, path);
            Assert.AreEqual(want.GetType(), got!.GetType(), path + " type");
            if (want is List<object?> lw)
            {
                var lg = (List<object?>)got;
                Assert.AreEqual(lw.Count, lg.Count, path + " count");
                for (int k = 0; k < lw.Count; k++)
                    AssertSameVar(lw[k], lg[k], path + "[" + k + "]");
            }
            else if (want is GdDict<string, object?> dw)
            {
                var dg = (GdDict<string, object?>)got;
                Assert.AreEqual(dw.Keys(), dg.Keys(), path + " keys in order");
                foreach (var kv in dw)
                    AssertSameVar(kv.Value, dg[kv.Key], path + "." + kv.Key);
            }
            else
                Assert.AreEqual(want, got, path);
        }

        [Test]
        public void RoundTripVar()
        {
            var rnd = new Random(99);
            var w = new NetWriter();
            for (int round = 0; round < 400; round++)
            {
                w.Reset();
                var vals = new List<object?>();
                for (int k = rnd.Next(1, 6); k > 0; k--)
                    vals.Add(RandomVar(rnd, 0));
                foreach (var v in vals)
                    w.Var(v);
                w.Int(0x5EED);   // something after the Vars: they must consume exactly their own bytes
                var r = ReaderOf(w);
                for (int k = 0; k < vals.Count; k++)
                    AssertSameVar(vals[k], r.Var(), "round " + round + " var " + k);
                Assert.AreEqual(0x5EED, r.Int());
                Assert.IsTrue(r.AtEnd);
            }
            // int and float come back as long and double.
            var w2 = new NetWriter();
            w2.Var(7);
            w2.Var(2.5f);
            var r2 = ReaderOf(w2);
            Assert.AreEqual(7L, r2.Var());
            Assert.AreEqual(2.5, r2.Var());
        }

        [Test]
        public void ResetAndSegment()
        {
            var w = new NetWriter();
            w.Int(1);
            w.Long(2);
            Assert.AreEqual(12, w.ToSegment().Count);
            w.Reset();
            Assert.AreEqual(0, w.ToSegment().Count);
            w.Byte(7);
            Assert.AreEqual("07", Hex(w));
            for (int k = 0; k < 10000; k++)   // grows past any initial capacity
                w.Int(k);
            Assert.AreEqual(1 + 40000, w.ToSegment().Count);
            var r = ReaderOf(w);
            Assert.AreEqual(7, r.Byte());
            for (int k = 0; k < 10000; k++)
                Assert.AreEqual(k, r.Int());
            Assert.IsTrue(r.AtEnd);
        }

        [Test]
        public void ReaderUsesSegmentBounds()
        {
            // Bytes 0xEE around the payload must not be read.
            var buf = new byte[] { 0xEE, 0xEE, 0x78, 0x56, 0x34, 0x12, 0x02, 0xEE };
            var r = new NetReader(new ArraySegment<byte>(buf, 2, 5));
            Assert.IsFalse(r.AtEnd);
            Assert.AreEqual(0x12345678, r.Int());
            Assert.AreEqual(1L, r.VarInt());
            Assert.IsTrue(r.AtEnd);
            Assert.That(() => r.Byte(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.IsTrue(new NetReader(new ArraySegment<byte>(buf, 3, 0)).AtEnd);
        }

        [Test]
        public void ShortOrBadBuffersThrow()
        {
            Assert.That(() => ReaderOf().Bool(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.That(() => ReaderOf(1, 2, 3).Int(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.That(() => ReaderOf(1, 2, 3, 4, 5, 6, 7).Long(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.That(() => ReaderOf(1, 2, 3).Float(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.That(() => ReaderOf(1, 2, 3, 4, 5, 6, 7).Double(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.That(() => ReaderOf(0x80).VarInt(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());          // continuation, no next byte
            Assert.That(() => ReaderOf(0x06, 0x61).String(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());    // says 3 bytes, has 1
            Assert.That(() => ReaderOf(0x01).String(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());          // length -1
            Assert.That(() => ReaderOf(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0).Vec3(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());
            Assert.That(() => ReaderOf(0x09).Var(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());             // unknown tag
            Assert.That(() => ReaderOf(0x05, 0x04, 0x00).Var(), Throws.InstanceOf<Exception>().And.Not.InstanceOf<NotImplementedException>());  // list of 2, has 1
        }

        [Test]
        public void InputFrameOf()
        {
            var f = InputFrame.Of(new Vector2(0.5f, -1f), Buttons.Jump | Buttons.Grab);
            Assert.AreEqual(new Vector2(0.5f, -1f), f.Move);
            Assert.AreEqual(Buttons.Jump | Buttons.Grab, f.Held);
            Assert.AreEqual(new Vector3(0, 0, -1), f.Aim);
            Assert.IsTrue(float.IsPositiveInfinity(f.CamOrigin.X) && float.IsPositiveInfinity(f.CamOrigin.Y)
                && float.IsPositiveInfinity(f.CamOrigin.Z), "CamOrigin = Inf (no camera)");
            Assert.AreEqual(Vector2.Zero, f.Raw);
            Assert.AreEqual(0, f.PressCounters);
            Assert.AreEqual(0, f.GrabFrames);
            Assert.AreEqual(0, f.ThrowFrames);
            Assert.AreEqual(0u, f.Seq);
            Assert.IsTrue(f.Has(Buttons.Grab));
            Assert.IsFalse(f.Has(Buttons.Use));
        }
    }
}
