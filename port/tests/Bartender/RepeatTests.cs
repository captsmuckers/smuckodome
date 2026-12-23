// She doesn't repeat herself in a night, to anyone, and says whole sentences (2026-12-23). Her persona and hints are as they were:
// only her finished lines are checked. Fakes only.
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class RepeatTests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 7, string action = "wipe_glass")
        {
            var llm = new FakeLlm { Action = action };
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string who, string text) => b.RespondAsync(who, text, new BarState { Chips = 300 }, CancellationToken.None).Result;

        [Test]
        public void AnOpeningRestsForEverybody()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("So bold, walking in like the bill is paid."));
            Assert.AreEqual(0, Say(b, "Vinny", "Hello there.").Retries);
            llm.Lines.Enqueue(Line("So bold, asking a vampire for company."));
            llm.Lines.Enqueue(Line("Company costs extra, darling."));
            var r = Say(b, "Rosa", "Nobody came with me.");
            Assert.AreEqual("Company costs extra, darling.", r.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.OpeningRestsWhy }, r.RetryWhy);
        }

        [Test]
        public void APhraseRestsToo()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Look, always so eager to lose a shirt."));
            Say(b, "Vinny", "Hello there.");
            llm.Lines.Enqueue(Line("My, you're so eager to lose more than sleep."));
            llm.Lines.Enqueue(Line("Sleep is for people with softer pillows."));
            CollectionAssert.AreEqual(new[] { BartenderBrain.PhraseRestsWhy }, Say(b, "Rosa", "I can't sleep.").RetryWhy);
        }

        [Test]
        public void ARepeatIsKeptForWantOfBetter()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("So bold, walking in like the bill is paid."));
            Say(b, "Vinny", "Hello there.");
            llm.Lines.Enqueue(Line("So bold, asking a vampire for company."));
            llm.Lines.Enqueue(Line("So bold, bringing nobody and a wallet."));
            var r = Say(b, "Rosa", "Nobody came with me.");
            Assert.AreEqual("So bold, bringing nobody and a wallet.", r.Say);
            Assert.AreEqual(BartenderBrain.MaxTries - 1, r.Retries);
            Assert.AreEqual("", r.Fallback, "a repeat is better than a scripted line");
        }

        [Test]
        public void AnOpeningComesBackAfterAWhile()
        {
            var n = new NightMemory();
            n.Said("So bold, walking in like the bill is paid.");
            for (int i = 0; i < NightMemory.Rest; i++)
                n.Said("Plain" + (char)('a' + i) + " words" + (char)('a' + i) + " here.");
            Assert.IsNull(n.Tired("So bold, asking a vampire for company.", ""));
            Assert.AreEqual(BartenderBrain.SaidTonightWhy, n.Tired("Fine. So bold, walking in like the bill is paid.", ""), "a whole sentence rests longer");
        }

        [Test]
        public void OneYoureInEightLines()
        {
            var n = new NightMemory();
            n.Said("Suds. You're late.");
            Assert.AreEqual(BartenderBrain.YoureRestsWhy, n.Tired("Charming. You're lucky I'm bored.", ""));
            Assert.IsNull(n.Tired("You're welcome, darling.", ""));
            Assert.IsNull(n.Tired("Mm, you're trouble, darling.", ""), "only a sentence that begins with it");
            foreach (var l in new[] { "Velvet hides stains.", "Ask the ice.", "Doors work both ways.", "Nobody tips the moon.", "Chalk lies less.", "Sinners first.", "Losers next.", "Winners never." })
                n.Said(l);
            Assert.IsNull(n.Tired("Charming. You're lucky I'm bored.", ""));
        }

        [Test]
        public void TheirWordsAndTheDrinkAreNoRepeat()
        {
            var n = new NightMemory();
            n.Said("Hot Sauce Shot. Breathe through your nose.");
            Assert.IsNull(n.Tired("Hot Sauce Shot. Bold, for a Tuesday.", "And a shot."));
            n.Said("My velvet pool table bites.");
            Assert.IsNull(n.Tired("Leave my velvet pool table alone.", "Is that your velvet pool table?"));
        }

        [Test]
        public void HerVoiceIsLeftAlone()
        {
            var p = Repo.Persona();
            StringAssert.Contains("sultry and unhurried", p.Brief);
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("The moon and I both prefer you quiet, darling."));
            var r = Say(b, "Vinny", "Hello there.");
            Assert.AreEqual("The moon and I both prefer you quiet, darling.", r.Say);
            Assert.AreEqual(0, r.Retries);
            foreach (var kv in new NightMemory().Openings())
            {
                CollectionAssert.DoesNotContain(new[] { "darling", " darling", " moon", " blood", " shadows" }, kv.Key);
                Assert.GreaterOrEqual(kv.Value, -3.0, "light: " + kv.Key);
            }
        }

        [Test]
        public void AFallbackIsApprovedWordForWordAndNotOneOfTonight()
        {
            var (b, llm) = Make();
            llm.LastLine = Line("Mm.");
            var lines = Repo.Persona().Scripted["wipe_glass"].Lines;
            Assert.AreEqual(7, lines.Count);
            var said = new List<string>();
            for (int i = 0; i < lines.Count; i++)
                said.Add(Say(b, "Guest" + i, "Small talk.").Say);
            CollectionAssert.AreEquivalent(lines, said);
        }

        [TestCase("I don't it. I it.", true)]
        [TestCase("Suds. You'll be warm, slow.", true)]
        [TestCase("Suds, you said 'Ha. So, did you just learn to speak?", true)]
        [TestCase("You're welcome. Next time.", true)]
        [TestCase("I don't like it. I own it.", false)]
        [TestCase("You're broke, Vinny.", false)]
        [TestCase("You're late, darling.", false)]
        [TestCase("You said 'please' like it hurt.", false)]
        public void BrokenLines(string say, bool broken) => Assert.AreEqual(broken, LineText.Garbled(say) != null, say);

        [Test]
        public void ACutLeavesSenseOrNothing()
        {
            Assert.IsNull(LineText.StripAt("Another long week? Tell it to the ice. It's been waiting all night.", 24), "\"It\" would hang");
            Assert.IsNull(LineText.StripAt("Hey there? You lost it all, darling, and your wallet.", 11), "not \"Hey there?\" alone");
            Assert.AreEqual("You mean my shot.", LineText.Clean("You mean *my* shot."));
            Assert.AreEqual("Crooked? Since 2 am last night, and nobody complained.", LineText.Punct("Crooked? Since 2 a.m. last night, and nobody complained."));
        }

        [TestCase("Ah, Vinny. The dark suits you.", "The dark suits you.")]
        [TestCase("Oh, Vinny's night? Shorter than his jokes.", "Vinny's night? Shorter than his jokes.")]
        public void ANameAfterAnAh(string say, string kept)
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line(say));
            var r = Say(b, "Vinny", "Nice place.");
            Assert.AreEqual(kept, r.Say);
            Assert.AreEqual(0, r.Retries);
        }
    }
}
