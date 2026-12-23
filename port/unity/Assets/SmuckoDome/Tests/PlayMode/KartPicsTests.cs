using System.Collections;
using System.Threading;
using NUnit.Framework;
using SmuckoDome.Modes.Kart.Tracks;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The tracks' pictures (Pics.cs): painted once, by worker threads during a build, all there when it's over, forgotten when kart is left.</summary>
    public class KartPicsTests
    {
        [TearDown]
        public void Clean()
        {
            Pics.Finish(this);
            Pics.Drop();
        }

        static Texture2D Make(string name, System.Action<Color32[]> paint)
            => Pics.Of(name, 8, 8, new Pics.Sheet<Color32>(64, paint), TextureWrapMode.Repeat, 1);

        [UnityTest]
        public IEnumerator PaintedOnceAndKept()
        {
            int n = 0;
            var a = Make("test a", px => Interlocked.Increment(ref n));
            var b = Make("test a", px => Interlocked.Increment(ref n));
            Assert.AreSame(a, b);
            Assert.AreEqual(1, n, "painted once");
            Assert.AreEqual(0, Pics.Wet, "outside a build it's done at once");
            Assert.IsFalse(a.isReadable, "filled and handed over");
            Pics.Drop();
            Assert.IsNull(Pics.Find("test a"), "forgotten");
            Assert.AreNotSame(a, Make("test a", px => Interlocked.Increment(ref n)));
            Assert.AreEqual(2, n);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheBuildGoesOnWhileTheyArePainted()
        {
            using var hold = new ManualResetEventSlim();
            int mine = Thread.CurrentThread.ManagedThreadId, by = mine;
            Pics.Begin(this);
            var t = Make("test slow", px =>
            {
                by = Thread.CurrentThread.ManagedThreadId;
                hold.Wait(5000);
            });
            Assert.IsNotNull(t, "handed out before it's painted");
            Assert.AreEqual(1, Pics.Wet);
            yield return null;
            Assert.IsFalse(Pics.Fill(), "none is dry");
            hold.Set();
            Pics.Finish(new object());
            Assert.AreEqual(1, Pics.Wet, "somebody else's to finish");
            Pics.Finish(this);
            Assert.AreEqual(0, Pics.Wet);
            Assert.IsFalse(t.isReadable);
            Assert.AreNotEqual(mine, by, "a worker's job");
        }

        /// <summary>The same pixels whatever order the rows are painted in.</summary>
        [Test]
        public void TwoPicturesInOneGo()
        {
            var first = new Pics.Sheet<Color32>(64, (a, b) => Pics.Rows(8, y =>
            {
                for (int x = 0; x < 8; x++)
                {
                    a[y * 8 + x] = new Color32((byte)y, (byte)x, 0, 255);
                    b[y * 8 + x] = new Color32(0, 0, (byte)(x + y), 255);
                }
            }), out var second);
            // (the second one first: either may be asked for)
            Assert.IsNotNull(Pics.Of("test glow", 8, 8, second, TextureWrapMode.Repeat, 1));
            Assert.IsNotNull(Pics.Of("test face", 8, 8, first, TextureWrapMode.Repeat, 1));
            Assert.AreEqual(2, Pics.Kept.N);
        }

        /// <summary>Whoever leaves waits for no painter: the picture is forgotten, and painted when it's next wanted.</summary>
        [Test]
        public void LeavingWaitsForNobody()
        {
            using var hold = new ManualResetEventSlim();
            using var at = new ManualResetEventSlim();
            int rows = 0;
            Pics.Begin(this);
            Make("test left", px =>
            {
                at.Set();
                hold.Wait(5000);
                Pics.Rows(8, y => Interlocked.Increment(ref rows));
            });
            Assert.IsTrue(at.Wait(5000), "it's being painted");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Pics.Leave(this);
            Assert.Less(clock.ElapsedMilliseconds, 200);
            Assert.AreEqual(0, Pics.Wet);
            Assert.IsNull(Pics.Find("test left"));
            hold.Set();
            Thread.Sleep(100);
            Assert.AreEqual(0, rows, "the rest of it isn't painted");
            bool again = false;
            Assert.IsFalse(Make("test left", px => again = true).isReadable);
            Assert.IsTrue(again);
        }

        /// <summary>One race straight after another: the new one is building by the time the old one goes.</summary>
        [Test]
        public void LeavingAfterTheNextHasBegun()
        {
            Pics.Begin(this);
            var t = Make("test shared", px => { });
            var next = new object();
            Pics.Begin(next);
            Pics.Leave(this);
            Assert.AreSame(t, Pics.Find("test shared"));
            Pics.Finish(next);
            Assert.IsFalse(t.isReadable);
        }

        [Test]
        public void EveryRowOnce([Values(1, 7, 500)] int n)
        {
            var hits = new int[n];
            // (more jobs at once than there are hands, each with rows to share out)
            var jobs = new System.Threading.Tasks.Task[64];
            for (int j = 0; j < jobs.Length; j++)
                jobs[j] = Crew.Run(() => Crew.Rows(n, i => Interlocked.Increment(ref hits[i])));
            Assert.IsTrue(System.Threading.Tasks.Task.WaitAll(jobs, 20000), "nobody waits for a hand");
            foreach (int h in hits)
                Assert.AreEqual(jobs.Length, h);
            Assert.Throws<System.AggregateException>(() => Crew.Rows(n, i => throw new System.InvalidOperationException("on purpose")));
        }
    }
}
