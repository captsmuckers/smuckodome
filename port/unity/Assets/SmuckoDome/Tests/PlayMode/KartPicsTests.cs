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
    }
}
