// Numbers that aren't: InputSanitize and the host's reader (port/core/Net). New code, no GDScript source.
using System;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Core.Tests.Net
{
    public class FiniteInputTests
    {
        static readonly float[] Wild = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, -float.MaxValue, 1e30f, 1e-45f, 0f, 1f, -1f };

        [Test]
        public void WhateverComesTheInputIsFiniteAndNoLongerThanOne()
        {
            foreach (float x in Wild)
                foreach (float y in Wild)
                    foreach (float z in Wild)
                    {
                        var f = InputSanitize.FromWire(new InputFrame { Move = new Vector2(x, y), Raw = new Vector2(y, z), Aim = new Vector3(x, y, z), CamOrigin = new Vector3(z, x, y) });
                        string at = x + " " + y + " " + z;
                        Assert.IsTrue(float.IsFinite(f.Move.X) && float.IsFinite(f.Move.Y) && f.Move.Length() <= 1.0001f, "move " + at);
                        Assert.IsTrue(float.IsFinite(f.Raw.X) && float.IsFinite(f.Raw.Y) && f.Raw.Length() <= 1.0001f, "raw " + at);
                        float l = f.Aim.Length();
                        Assert.IsTrue(l == 0f || Math.Abs(l - 1f) < 1e-3f, "aim " + at + ": " + f.Aim);   // (none, or a direction)
                    }
        }

        [Test]
        public void TheHostsReaderRefusesThem()
        {
            foreach (double v in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                var w = new NetWriter();
                w.Float((float)v);
                Assert.Throws<InvalidOperationException>(() => new NetReader(w.ToSegment(), finite: true).Float());
                Assert.AreEqual((float)v, new NetReader(w.ToSegment()).Float(), "a client's own reader takes the host's as before");
                w.Reset();
                w.Var(v);
                Assert.Throws<InvalidOperationException>(() => new NetReader(w.ToSegment(), finite: true).Var());
                Assert.AreEqual(v, new NetReader(w.ToSegment()).Var());
            }
            // an input without a camera (infinitely far in memory) sends none, so it isn't one of them
            var m = new InputMsg { Count = 1 };
            m.Frames[0] = InputFrame.Of(Vector2.UnitX, 0);
            Assert.IsFalse(m.Frames[0].CamOrigin.IsFinite());
            var u = new NetWriter();
            m.Write(u);
            var got = new InputMsg();
            got.Read(new NetReader(u.ToSegment(), finite: true));
            Assert.AreEqual(Vector2.UnitX, got.Frames[0].Move);
            Assert.IsFalse(got.Frames[0].CamOrigin.IsFinite());
        }
    }
}
