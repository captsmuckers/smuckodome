// StepBudget and SendBudget (port/core/Net): what a client may have stepped and may send over time. New code, no GDScript source.
using System;
using NUnit.Framework;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Core.Tests.Net
{
    public class BudgetTests
    {
        /// <summary>A minute of host ticks; come(i) inputs arrive before tick i. Returns the steps taken and how many inputs waited at most.</summary>
        static (int Steps, int Waited) Walk(Func<int, int> come, int ticks = 3600, Func<int, double>? clock = null)
        {
            var b = new StepBudget();
            int steps = 0, wait = 0, most = 0;
            for (int i = 0; i < ticks; i++)
            {
                b.Tick(clock != null ? clock(i) : i / 60.0);
                wait += come(i);
                while (wait > 0 && b.Take()) { wait--; steps++; }
                most = Math.Max(most, wait);
            }
            return (steps, most);
        }

        [Test]
        public void AnHonestWalkIsNeverHeldUp()
        {
            Assert.AreEqual((3600, 0), Walk(i => 1), "one a tick");
            Assert.AreEqual(0, Walk(i => i % 100 == 0 ? 2 : 1).Waited, "a clock 1 % fast");
            Assert.AreEqual(0, Walk(i => i % 25 == 0 ? 2 : 1).Waited, "4 % fast, a client that is catching up");
            Assert.AreEqual(0, Walk(i => i % 7 == 0 ? 7 : 0).Waited, "in lumps");
            // held up for half a second every other second, then all at once
            Assert.AreEqual(0, Walk(i => i % 120 >= 90 ? 0 : i % 120 == 0 && i > 0 ? 31 : 1).Waited, "late bursts");
            // the host drops two ticks of three: the client's sixty a second are all taken
            Assert.AreEqual((3600, 0), Walk(i => 3, 1200, i => i / 20.0), "a slow host");
        }

        [Test]
        public void MoreInputsAreNotMoreSteps()
        {
            foreach (int k in new[] { 2, 6, 26 })
            {
                Assert.LessOrEqual(Walk(i => k).Steps, 3600 * StepBudget.Slack + StepBudget.Kept + 1, k + " a tick");
                // the ticks themselves come in pairs, or by hand with no clock at all
                Assert.LessOrEqual(Walk(i => k, 3600, i => i / 2 / 30.0).Steps, 3600 * StepBudget.Slack + StepBudget.Kept + 3, k + " a tick, ticks in pairs");
                Assert.LessOrEqual(Walk(i => k, 3600, i => 0).Steps, 3600 * StepBudget.Slack + StepBudget.Kept + 1, k + " a tick, by hand");
            }
            // standing still first saves up no more than what a late burst needs
            Assert.LessOrEqual(Walk(i => i < 3000 ? 0 : 26, 3060).Steps, 60 * StepBudget.Slack + StepBudget.Kept + 1);
        }

        [Test]
        public void ASlowerOneForWhatCostsTheHostMore()
        {
            var b = new SendBudget(5, 40);
            for (int i = 0; i < 40; i++) Assert.IsTrue(b.Take(10, 0), "somebody trying on everything there is");
            Assert.IsFalse(b.Take(10, 0));
            for (int i = 0; i < 600; i++) Assert.IsTrue(b.Take(10, 1 + i / 5.0), "five a second for two minutes");
        }

        [Test]
        public void ManyMessagesPassAndAFloodDoesNot()
        {
            var b = new SendBudget();
            for (int i = 0; i < 60 * 600; i++)   // a minute, four times what the busiest game sends
                Assert.IsTrue(b.Take(300, i / 600.0));
            for (int i = 0; i < 40 * 150; i++)   // the host stood still for forty seconds
                Assert.IsTrue(b.Take(200, 1000));
            int took = 0;
            for (int i = 0; i < 100_000; i++)
                if (b.Take(100, 1000 + i / 50_000.0)) took++;
            Assert.LessOrEqual(took, 2 * SendBudget.Messages + 1);
            b = new SendBudget();
            took = 0;
            for (int i = 0; i < 1000; i++)
                if (b.Take(20_000, 0)) took++;
            Assert.AreEqual((int)(SendBudget.BytesKept / 20_000), took);
        }
    }
}
