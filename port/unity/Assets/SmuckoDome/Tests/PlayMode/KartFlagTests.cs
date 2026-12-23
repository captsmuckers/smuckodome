using NUnit.Framework;
using SmuckoDome.Modes.Kart;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The chequered flag over a track that's being built: when it goes (KartFlag.cs).</summary>
    public class KartFlagTests
    {
        const float Dt = 1f / 60f;

        /// <summary>Seconds till it starts to go, till it's gone, with a track ready after readyAt s and the green after greenAt s.</summary>
        static (float Pull, float Gone) Run(float readyAt, double greenAt, bool racing = false, float dt = Dt)
        {
            var c = new KartCurtain();
            float t = 0f, pull = -1f, last = 0f;
            for (int i = 0; i < 5000 && !c.Gone; i++)
            {
                t += dt;
                c.Step(dt, t >= readyAt, greenAt - t, racing);
                Assert.GreaterOrEqual(c.Open, last, "it never comes back");
                last = c.Open;
                if (pull < 0f && c.Pulling)
                    pull = t;
            }
            Assert.IsTrue(c.Gone);
            return (pull, t);
        }

        [Test]
        public void AVeryShortLoadIsOneMovement()
        {
            var (pull, gone) = Run(0f, 3.5);
            Assert.That(pull, Is.InRange(KartCurtain.Hang, KartCurtain.Hang + 0.1f));
            Assert.That(gone - pull, Is.EqualTo(KartCurtain.Pull).Within(0.05f));
        }

        [Test]
        public void ItGoesWhenTheTrackIsReady() => Assert.That(Run(1.2f, 3.5).Pull, Is.InRange(1.2f, 1.35f));

        [Test]
        public void GoneASecondBeforeTheGreen([Values(1f / 144f, 1f / 60f, 1f / 25f)] float dt)
            => Assert.That(3.5f - Run(99f, 3.5, false, dt).Gone, Is.GreaterThan(KartCurtain.Before - 0.1f));

        /// <summary>However few pictures a second: it's off the screen by the first one after a second before the green.</summary>
        [Test]
        public void OnASlowPcToo([Values(5f, 10f, 15f)] float fps)
            => Assert.That(3.5f - Run(99f, 3.5, false, 1f / fps).Gone, Is.GreaterThan(KartCurtain.Before - 1f / fps - 0.01f));

        [Test]
        public void ComingIntoARaceOnASlowPc([Values(5f, 10f)] float fps)
            => Assert.That(Run(99f, 0.0, true, 1f / fps).Gone, Is.LessThan(KartCurtain.Late + KartCurtain.Pull + 2.1f / fps));

        [Test]
        public void WhoComesIntoARaceSeesItSoon() => Assert.That(Run(99f, 0.0, true).Pull, Is.EqualTo(KartCurtain.Late).Within(0.05f));

        [Test]
        public void NotToldTheClockItWaitsForTheTrack()
        {
            var c = new KartCurtain();
            for (int i = 0; i < 600; i++)
                c.Step(Dt, false, null, false);
            Assert.IsFalse(c.Pulling);
            for (int i = 0; i < 100; i++)
                c.Step(Dt, true, null, false);
            Assert.IsTrue(c.Gone);
        }

        /// <summary>A frame that took half a second doesn't throw it across the screen.</summary>
        [Test]
        public void ASlowFrameIsASmallStep()
        {
            var c = new KartCurtain();
            while (!c.Pulling)
                c.Step(Dt, true, 3.0, false);
            c.Step(0.5f, true, 2.5, false);
            Assert.Less(c.Open, 0.05f);
        }
    }
}
