// NetReader against bytes no honest peer writes (port/core/Net/NetTypes.cs): a count is never believed beyond the bytes that are
// there, and lists don't nest without end. New code, no GDScript source.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Core.Tests.Net
{
    public class NetReaderLimitsTests
    {
        static NetReader Of(NetWriter w) => new NetReader(w.ToSegment());

        /// <summary>What reading this sets aside, in bytes; it must throw.</summary>
        static long Cost(NetWriter w)
        {
            var r = Of(w);
            long before = GC.GetAllocatedBytesForCurrentThread();
            bool threw = false;
            try { r.Var(); }
            catch (Exception) { threw = true; }
            long n = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.IsTrue(threw, "a count past the end of the message is refused");
            return n;
        }

        [TestCase((byte)5)]
        [TestCase((byte)6)]
        public void AClaimedCountSetsNothingAside(byte tag)
        {
            foreach (long claim in new[] { 3L, 1000L, 5_000_000L, int.MaxValue, 1L << 33, (1L << 32) + 1, long.MaxValue, -1L, long.MinValue })
            {
                var w = new NetWriter();
                w.Byte(tag);
                w.VarInt(claim);
                w.Byte(0);
                Assert.Less(Cost(w), 20_000, "claiming " + claim);
            }
        }

        /// <summary>Every list in a list claims as many as there are bytes left: each claim could be true, all together can't.</summary>
        [Test]
        public void ClaimsInsideClaimsSetNothingAside()
        {
            var w = new NetWriter();
            for (int i = 0; i < 60; i++) { w.Byte(5); w.VarInt(3900 - 3 * i); }
            while (w.ToSegment().Count < 4095) w.Byte(0);
            w.Byte(99);
            Assert.Less(Cost(w), 200_000);
        }

        [Test]
        public void ListsInListsEndSomewhere()
        {
            foreach (int deep in new[] { 100, 10_000, 500_000 })
            {
                var w = new NetWriter();
                for (int i = 0; i < deep; i++) { w.Byte(5); w.VarInt(1); }
                w.Byte(0);
                // (on a thread with a small stack: a stack overflow can't be caught, so the first depth has to fail by itself)
                Exception? got = null;
                var t = new System.Threading.Thread(() => { try { Of(w).Var(); } catch (Exception e) { got = e; } }, 1 << 20);
                t.Start();
                t.Join();
                Assert.IsNotNull(got, deep + " lists in each other");
            }
        }

        [Test]
        public void HonestOnesStillArrive()
        {
            // a long flat list, and nesting far beyond ours
            var big = new List<object?>();
            for (int i = 0; i < 200_000; i++) big.Add(null);
            var w = new NetWriter();
            w.Var(big);
            Assert.AreEqual(200_000, ((List<object?>)Of(w).Var()!).Count);

            object? deep = 7L;
            for (int i = 0; i < 40; i++)
                deep = i % 2 == 0 ? new List<object?> { deep, 1L } : (object)new GdDict<string, object?> { [""] = deep };
            w.Reset();
            w.Var(deep);
            w.Var(deep);   // (the depth is of one value, not of the message)
            var r = Of(w);
            r.Var();
            r.Var();
            Assert.IsTrue(r.AtEnd);
        }
    }
}
