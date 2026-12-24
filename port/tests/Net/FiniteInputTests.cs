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
        public void TheHostsReaderTakesThemAsNothingAndReadsOn()
        {
            foreach (double v in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                var w = new NetWriter();
                w.Float((float)v);
                w.Int(7);
                var r = new NetReader(w.ToSegment(), finite: true);
                Assert.AreEqual(0f, r.Float());
                Assert.AreEqual(7, r.Int(), "the rest counts");
                Assert.AreEqual(1, r.NotNumbers);
                Assert.AreEqual((float)v, new NetReader(w.ToSegment()).Float(), "a client's own reader takes the host's as before");
                w.Reset();
                w.Var(v);
                Assert.AreEqual(0.0, new NetReader(w.ToSegment(), finite: true).Var());
                Assert.AreEqual(v, new NetReader(w.ToSegment()).Var());
            }
            // one odd aim: that tick has none, and the stick, the buttons and the two inputs it repeats still count
            var odd = new InputMsg { Count = 3 };
            for (int i = 0; i < 3; i++)
                odd.Frames[i] = new InputFrame { Seq = (uint)(9 - i), Move = Vector2.UnitX, Raw = Vector2.UnitX, Aim = i == 0 ? new Vector3(float.NaN) : -Vector3.UnitZ, Held = Buttons.Jump, CamOrigin = GdVec.Inf };
            var o = new NetWriter();
            odd.Write(o);
            var read = new InputMsg();
            read.Read(new NetReader(o.ToSegment(), finite: true));
            for (int i = 0; i < 3; i++)
            {
                var f = InputSanitize.FromWire(read.Frames[i]);
                Assert.AreEqual((9u - (uint)i, Vector2.UnitX, Buttons.Jump), (f.Seq, f.Move, f.Held));
                Assert.AreEqual(i == 0 ? Vector3.Zero : -Vector3.UnitZ, f.Aim);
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
