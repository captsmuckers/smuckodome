// Port-only: a predicting driver's boost against the server's answers (core/Kart/KartBoostAgree.cs).
using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartBoostAgreeTests
    {
        /// <summary>Two sides of one kart, 400 ticks: pads give boosts at these ticks to me and to the server; its answers come `lag` ticks late. How often mine was put
        /// right, the most by which mine was ever over the server's for the same tick with either's pads, and the difference in the end.</summary>
        static (int Fixes, double Over, double End) Run(int lag, IReadOnlyList<int> mine, IReadOnlyList<int> theirs, double t = 1.0)
        {
            var tune = KartTune.Fast;
            var (me, sv) = (new KartBoostState(tune.Top, tune), new KartBoostState(tune.Top, tune));
            var agree = new KartBoostAgree();
            var server = new List<double> { 0.0 };
            double over = 0.0, end = 0.0;
            for (int i = 1; i <= 400; i++)
            {
                foreach (int p in mine) if (p == i) me.Give(t, tune.PadPow);
                foreach (int p in theirs) if (p == i) sv.Give(t, tune.PadPow);
                agree.Mine(i, me.BoostT);
                server.Add(sv.BoostT);
                if (i > lag)
                    me.BoostT = Math.Max(0.0, me.BoostT + agree.Theirs(i - lag, server[i - lag]));
                over = Math.Max(over, me.BoostT - sv.BoostT);
                end = Math.Abs(me.BoostT - sv.BoostT);
                me.BoostT = Math.Max(0.0, me.BoostT - 1.0 / 60.0);
                sv.BoostT = Math.Max(0.0, sv.BoostT - 1.0 / 60.0);
            }
            return (agree.Fixes, over, end);
        }

        /// <summary>One pad, crossed up to eight ticks apart, at any lag: never put right twice, never the boost twice over; up to four ticks apart not at all.</summary>
        [Test]
        public void TheSamePadIsTheSameBoost([Values(0, 1, 3, 7, 10, 16)] int lag)
        {
            for (int apart = -8; apart <= 8; apart++)
            {
                var r = Run(lag, new[] { 100 }, new[] { 100 + apart });
                string at = "lag " + lag + ", the server " + apart + " ticks later";
                Assert.LessOrEqual(r.Fixes, Math.Abs(apart) <= 4 ? 0 : 1, at);
                Assert.Less(r.Over, 1.05, at + ": never more than the one boost");
            }
        }

        /// <summary>Two pads close together, the second on top of the first.</summary>
        [Test]
        public void ChainedPadsToo([Values(1, 7, 12)] int lag, [Values(12, 25, 40)] int gap)
        {
            for (int apart = -4; apart <= 4; apart++)
            {
                var r = Run(lag, new[] { 100, 100 + gap }, new[] { 100 + apart, 100 + gap + apart });
                Assert.LessOrEqual(r.Fixes, 0, "lag " + lag + ", " + gap + " between, " + apart + " apart");
            }
        }

        /// <summary>A boost only one side has (a slipstream; a pad I only thought I touched) is put right, once, a few ticks after I hear of it.</summary>
        [Test]
        public void ABoostOnlyOneSideHasIsPutRight([Values(0, 1, 7, 12)] int lag)
        {
            foreach (var (mine, theirs) in new[] { (new int[0], new[] { 100 }), (new[] { 100 }, new int[0]), (new[] { 100 }, new[] { 100, 130 }), (new[] { 100, 130 }, new[] { 100 }) })
            {
                var tune = KartTune.Fast;
                var r = Run(lag, mine, theirs, 1.5);
                Assert.AreEqual(1, r.Fixes, "lag " + lag + ", " + mine.Length + " of mine, " + theirs.Length + " of theirs");
                Assert.Less(r.End, KartBoostAgree.Slack);
            }
        }
    }
}
