using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Kart;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Modes.Kart.Tracks;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>One piece of a track's looks that fails (a piece, a part of one, a shape worked out elsewhere, what it hands back, a picture)
    /// costs that piece and nothing else: the track gets ready, the flag opens, the rest is there.</summary>
    public class KartBrokenPieceTests
    {
        public enum Kind { Piece, Part, Shape, Post, Picture }
        const int Each = 4;

        /// <summary>A track of four of each; the nth of one kind fails.</summary>
        sealed class Broken : TrackView
        {
            public Kind Bad;
            public int Nth;
            public int Frames;
            public bool Trips;
            public int WentTimes;
            public System.Threading.ManualResetEventSlim? Hold;
            public override void Gone() => WentTimes++;
            public readonly List<string> Built = new List<string>();
            public readonly List<Texture2D> Pictures = new List<Texture2D>();
            protected override bool Shown => true;

            void Do(Kind k, int i)
            {
                if (k == Bad && i == Nth)
                    throw new InvalidOperationException("broken on purpose: " + Name(k, i));
            }

            void Put(Kind k, int i)
            {
                Do(k, i);
                Built.Add(Name(k, i));
                new GameObject(Name(k, i)).transform.SetParent(Root, false);
            }

            public static string Name(Kind k, int i) => k + " " + i;

            protected override void BuildScene()
            {
                for (int n = 0; n < Each; n++)
                {
                    int i = n;
                    Later(() =>
                    {
                        Later(() => Put(Kind.Part, i));
                        Pictures.Add(Pics.Of("broken test " + i, 4, 4, new Pics.Sheet<Color32>(16, px => Do(Kind.Picture, i)), TextureWrapMode.Repeat, 1));
                        Put(Kind.Piece, i);
                    });
                    Elsewhere(() =>
                    {
                        Hold?.Wait(5000);
                        Away.Post(() => Put(Kind.Post, i));
                        Do(Kind.Shape, i);
                        Away.Post(() => Built.Add(Name(Kind.Shape, i)));
                    });
                }
            }

            public override void Frame(double t, double dt)
            {
                Frames++;
                if (Trips)
                    throw new InvalidOperationException("broken on purpose: the frame");
            }
        }

        GameObject? _root;

        Broken Make(Kind bad, int nth)
        {
            LogAssert.ignoreFailingMessages = true;   // (the log is told, on purpose; set in the test itself: a SetUp's doesn't last)
            _root = new GameObject("broken track");
            var v = new Broken { Bad = bad, Nth = nth, T = KartTracks.Make("park")!, Root = _root.transform };
            v.T.Pads.Clear();
            return v;
        }

        [TearDown]
        public void Clean()
        {
            LogAssert.ignoreFailingMessages = false;
            Pics.Drop();
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
        }

        [UnityTest]
        public IEnumerator TheRestIsBuiltAndTheFlagOpens([Values] Kind bad, [Values(0, 1, 3)] int nth)
        {
            var v = Make(bad, nth);
            v.Build_();
            var flag = new KartCurtain();
            int thrown = 0;
            for (int f = 0; f < 600 && !flag.Gone; f++)
            {
                try
                {
                    v.BuildMore();
                    flag.Step(1f / 60f, v.Ready, null, false);   // (as in ClientFrame: what BuildMore throws, the flag never hears of)
                }
                catch (Exception)
                {
                    thrown++;
                }
                yield return null;
            }
            Assert.AreEqual(0, thrown, "frames lost to it");
            Assert.IsTrue(v.Ready, "the track is ready");
            Assert.IsTrue(flag.Gone, "the flag is gone");
            for (int i = 0; i < Each; i++)
                foreach (Kind k in Enum.GetValues(typeof(Kind)))
                    if (k != Kind.Picture)
                        Assert.AreEqual(k == bad && i == nth ? 0 : 1, v.Built.FindAll(s => s == Broken.Name(k, i)).Count, Broken.Name(k, i));
            Assert.AreEqual(0, Pics.Wet);
            Assert.AreEqual(Each, v.Pictures.Count);
            foreach (var p in v.Pictures)
                Assert.IsFalse(p.isReadable, "filled and handed over");
            for (int i = 0; i < Each; i++)
                Assert.AreEqual(!(bad == Kind.Picture && i == nth), Pics.Find("broken test " + i) != null, "a failed picture is forgotten, the others kept");
        }

        /// <summary>The same when all is built at once (films), and the failed picture is painted again for the next track.</summary>
        [Test]
        public void AtOnceToo([Values] Kind bad)
        {
            var v = Make(bad, 1);
            v.Build_();
            Assert.DoesNotThrow(() => v.BuildMore(double.PositiveInfinity));
            Assert.IsTrue(v.Ready);
            bool again = false;
            Pics.Of("broken test 1", 4, 4, new Pics.Sheet<Color32>(16, px => again = true), TextureWrapMode.Repeat, 1);
            Assert.AreEqual(bad == Kind.Picture, again, "painted again only if it had failed");
        }

        /// <summary>Its moving things may trip over what's missing, every frame: the karts and the signs come after them.</summary>
        [Test]
        public void AFrameThatFailsStopsNobody()
        {
            var v = Make(Kind.Piece, 99);
            v.Trips = true;
            for (int i = 0; i < 3; i++)
                Assert.DoesNotThrow(() => v.Move(0.0, 0.016));
            Assert.AreEqual(3, v.Frames, "it's tried again");
        }

        /// <summary>Leaving half way through: at once, whatever the workers are at; what hasn't begun never does; the scene is put back once.</summary>
        [UnityTest]
        public IEnumerator LeavingHalfWay([Values(0, 1, 2, 4)] int frames)
        {
            var v = Make(Kind.Piece, 99);
            using var hold = new System.Threading.ManualResetEventSlim();
            v.Hold = hold;
            v.Build_();
            for (int f = 0; f < frames; f++)
            {
                v.BuildMore();
                yield return null;
            }
            Assert.IsFalse(v.Ready);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            v.Leave();
            v.Leave();
            Assert.Less(clock.ElapsedMilliseconds, 200);
            Assert.AreEqual(1, v.WentTimes);
            Assert.AreEqual(0, Pics.Wet);
            hold.Set();
            int built = v.Built.Count;
            for (int f = 0; f < 10; f++)
            {
                v.BuildMore();
                yield return null;
            }
            Assert.AreEqual(built, v.Built.Count, "nothing more is built");
            Assert.IsFalse(v.Ready);
        }
    }
}
