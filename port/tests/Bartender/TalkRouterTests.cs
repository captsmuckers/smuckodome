using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class TalkRouterTests
    {
        static byte[] F() => new byte[SmuckoDome.Core.Net.VoiceCodec.Bytes];

        [Test]
        public void TextAtTheCounterOnlyOneAtATime()
        {
            var r = new TalkRouter();
            Assert.IsFalse(r.OfferText(1, "hi", false, 0));        // across the room: not to her
            Assert.IsFalse(r.OfferText(1, "   ", true, 0));
            Assert.IsTrue(r.OfferText(1, "a whiskey sour", true, 0));
            Assert.IsFalse(r.OfferText(1, "and another", true, 0)); // one waiting line each
            Assert.IsTrue(r.OfferText(2, "evening", true, 0.1));
            var j = r.Next();
            Assert.AreEqual(1, j!.Pid);
            Assert.AreEqual("a whiskey sour", j.Text);
            Assert.IsFalse(j.Voice);
            Assert.IsNull(r.Next());                                 // busy with 1
            Assert.IsFalse(r.OfferText(1, "hello?", true, 0.2));     // still being answered
            r.Done();
            Assert.AreEqual(2, r.Next()!.Pid);
            r.Done();
            Assert.IsNull(r.Next());
            Assert.AreEqual(new string('x', TalkRouter.MaxText), Offer(new string('x', 500)));
        }

        static string Offer(string t)
        {
            var r = new TalkRouter();
            r.OfferText(5, t, true, 0);
            return r.Next()!.Text;
        }

        [Test]
        public void QueueIsShort()
        {
            var r = new TalkRouter();
            for (int p = 1; p <= TalkRouter.MaxQueue + 2; p++)
                r.OfferText(p, "x", true, p);
            Assert.AreEqual(TalkRouter.MaxQueue, r.Waiting);
            Assert.AreEqual(2, r.Dropped);
            r.Forget(1);
            Assert.AreEqual(2, r.Next()!.Pid);
        }

        [Test]
        public void PushToTalkCutsAtAPause()
        {
            var r = new TalkRouter();
            double t = 0;
            for (int i = 0; i < 25; i++, t += 0.04)      // 1 s of speech
                r.OfferFrame(3, F(), true, t);
            r.Tick(t + 0.3);
            Assert.IsNull(r.Next());                     // still talking (a short pause)
            r.Tick(t + TalkRouter.PttGap + 0.01);
            var j = r.Next();
            Assert.IsNotNull(j);
            Assert.IsTrue(j!.Voice);
            Assert.AreEqual(25, j.Frames!.Count);
            Assert.AreEqual(1, r.Utterances);
            r.Done();
            for (int i = 0; i < 5; i++)                 // a blip (0.2 s): dropped
                r.OfferFrame(3, F(), true, 10 + i * 0.04);
            r.Tick(20);
            Assert.IsNull(r.Next());
            for (int i = 0; i < 20; i++)                 // walked away mid-sentence: gone
                r.OfferFrame(4, F(), i < 10, 30 + i * 0.04);
            r.Tick(40);
            Assert.IsNull(r.Next());
            int n = (int)(TalkRouter.PttMax / LineAudio.FrameS) + 5;   // a monologue is cut at PttMax
            for (int i = 0; i < n; i++)
                r.OfferFrame(6, F(), true, 50 + i * 0.04);
            Assert.AreEqual((int)System.Math.Ceiling(TalkRouter.PttMax / LineAudio.FrameS), r.Next()!.Frames!.Count);
        }

        [Test]
        public void HearersInRangeNearestFirst()
        {
            var mouth = new Vector3(0, 1.6f, 0);
            var ps = new List<(int, Vector3)> { (1, new Vector3(10, 1.6f, 0)), (2, new Vector3(1, 1.6f, 0)), (3, new Vector3(30, 0, 0)), (4, new Vector3(0, 1.6f, -13.9f)) };
            CollectionAssert.AreEqual(new[] { 2, 1, 4 }, TalkRouter.Hearers(ps, mouth));
            CollectionAssert.AreEqual(new[] { 2 }, TalkRouter.Hearers(ps, mouth, 5));
        }
    }
}
