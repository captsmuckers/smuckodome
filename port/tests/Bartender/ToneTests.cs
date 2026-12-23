// Dry, not poetic: her jokes are about people (2026-12-22, second variety round). Fakes only.
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class ToneTests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 7, string action = "wipe_glass")
        {
            var llm = new FakeLlm { Action = action };
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text) => b.RespondAsync("Vinny", text, new BarState { Chips = 300 }, CancellationToken.None).Result;

        [TestCase("Like a ghost who forgot its own name, wandering off.", "My friend left without me.", true)]
        [TestCase("A dead phone. So sudden, like a dead lover.", "My phone died.", true)]
        [TestCase("The moon suits you.", "Evening.", true)]
        [TestCase("I don't serve thanks, I serve silence.", "Thanks.", true)]
        [TestCase("Ghosts? Only the ones who still owe me.", "Do you believe in ghosts?", false)]
        [TestCase("Moon Milk. It won't help.", "Moon Milk, please.", false)]
        [TestCase("I like you better when you're leaving.", "Bye.", false)]
        [TestCase("Did you bring a new set of ears?", "Evening.", false)]
        public void Pictures(string say, string heard, bool picture) => Assert.AreEqual(picture, LineText.Picture(say, heard) != null, say);

        [Test]
        public void OnePictureThenPlainForTenLines()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("The shadows suit you."));
            Assert.AreEqual("The shadows suit you.", Say(b, "Nice place.").Say);
            llm.Lines.Enqueue(Line("Then try the door, it's thrilling. Like a moth at a candle."));
            Assert.AreEqual("Then try the door, it's thrilling.", Say(b, "I'm bored.").Say, "cut in place");
            llm.Lines.Enqueue(Line("Your soul whispers to the moon."));
            llm.Lines.Enqueue(Line("Late for whom? Nobody's waiting."));
            var r = Say(b, "It's getting late.");
            Assert.AreEqual("Late for whom? Nobody's waiting.", r.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.PlainWhy }, r.RetryWhy);
        }

        [Test]
        public void NoHintIsAPicture()
        {
            var f = new Freshness(new GodotRng(1));
            foreach (var intent in new[] { "talk", "order", "thanks", "goodbye" })
                for (int i = 0; i < 12; i++)
                {
                    string a = f.Angle(intent);
                    Assert.IsNull(LineText.Picture(a, ""), a);
                    Assert.IsTrue(a == "" || a.EndsWith("."), a);
                    StringAssert.DoesNotContain("tip", a);
                }
        }

        [TestCase("Wicked advice: leave your shirt open.", "", true)]
        [TestCase("I doubt that they can handle it, frankly.", "Doubt that they can handle it.", true)]
        [TestCase("You're welcome. I do it for the money, not your gratitude.", "Say you do it for the money.", true)]
        [TestCase("You can't handle this one.", "Doubt that they can handle it.", false)]
        public void TheHintStaysAHint(string say, string angle, bool read) => Assert.AreEqual(read, LineText.ReadsHint(say, angle) != null, say);

        [TestCase("Ask for the last drink I served you, no charge.", true)]
        [TestCase("This one's on the house.", true)]
        [TestCase("Nothing is on the house.", false)]
        [TestCase("This round is on me.", true)]
        [TestCase("That glass gave up on me ages ago.", false)]
        [TestCase("I don't pour for free.", false)]
        [TestCase("Still thinks he's entitled to a free pour.", false)]
        public void NothingIsFree(string say, bool gives) => Assert.AreEqual(gives, LineText.GivesAway(say) != null, say);

        [TestCase("The board says 'Velvet Eclipse', darling.", true)]
        [TestCase("How about the Midnight Blood?", true)]
        [TestCase("I'd rather have a bourbon.", true)]
        [TestCase("How about the Swamp Juice?", false)]
        [TestCase("Vinny, the board is right there.", false)]
        public void OnlyTheMenu(string say, bool invented) => Assert.AreEqual(invented, LineText.InventedDrink(say, "What should I drink?", "Vinny") != null, say);

        [TestCase("The Swamp Juice, please. You're not wrong.", "The Swamp Juice, please.", true)]
        [TestCase("I think I'm in love. How quaint.", "I think I'm in love.", true)]
        [TestCase("What's it like being a bartender? Loud.", "What's it like being a bartender?", true)]
        [TestCase("Fancy? You should see the bill.", "This place is fancy.", false)]
        [TestCase("Hot Sauce Shot. Try not to cry.", "Hot Sauce Shot, please.", false)]
        public void TheirWordsAreNotHerLine(string say, string heard, bool back) => Assert.AreEqual(back, LineText.ReadsBack(say, heard) != null, say);

        [Test]
        public void AskingTheirWordsBackIsForNowAndThen()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Fancy? You should see the bill."));
            Assert.AreEqual("Fancy? You should see the bill.", Say(b, "This place is fancy.").Say);
            llm.Lines.Enqueue(Line("Bored? Try being the one who has to listen."));
            Assert.AreEqual("Try being the one who has to listen.", Say(b, "I'm bored.").Say);
        }

        [Test]
        public void AnOrderReadBackIsJustTheName()
        {
            var (b, llm) = Make(action: "pour");
            llm.Lines.Enqueue(Line("The Moon Milk, then. It won't make you interesting."));
            var r = Say(b, "The Moon Milk, then.");
            Assert.AreEqual("Moon Milk. It won't make you interesting.", r.Say, string.Join("; ", r.RetryWhy) + " | " + string.Join(" | ", r.Rejected));
        }

        [Test]
        public void ACutLeavesSenseOrNothing()
        {
            const string wallet = "Hey there? Oh, you've got the grace of someone who's just won at roulette, and lost their wallet.";
            Assert.IsNull(LineText.HistoryClaim(wallet, new TonightFacts { Now = "Hey there." }), "a comparison");
            Assert.IsNull(LineText.StripAt("Hey there? You lost it all, darling, and your wallet.", 11), "not \"Hey there?\" alone");
            Assert.IsNull(LineText.StripAt("Another long week? Tell it to the ice. It's been waiting all night.", 24), "\"It\" would hang");
            Assert.AreEqual("Tell it to the ice. It's been waiting.", LineText.DropSaid("Tell it to the ice. It's been waiting.", new[] { "Tell it to the ice, darling." }));
            Assert.IsNull(LineText.HistoryClaim("Ghosts? I saw one last night.", new TonightFacts { Now = "Do you believe in ghosts?" }), "hers");
            Assert.AreEqual("You mean my shot.", LineText.Clean("You mean *my* shot."));
            Assert.AreEqual("It comes with heat.", LineText.Clean("*leans in* It comes with heat."));
        }

        // ------------------------------------------------------------------ whole sentences, true ones (the PC's batch)

        [TestCase("I don't it. I it.", true)]
        [TestCase("I it here.", true)]
        [TestCase("You're welcome. Next time.", true)]
        [TestCase("You're welcome. Next time, bring a bill.", false)]
        [TestCase("You never them, do you?", true)]
        [TestCase("I don't like it. I own it.", false)]
        [TestCase("I'd give it to you if you asked.", false)]
        [TestCase("They, the regulars, tip.", false)]
        public void AVerbGoneMissing(string say, bool broken) => Assert.AreEqual(broken, LineText.Garbled(say) != null, say);

        [Test]
        public void LikeAndLoveNeverCoolDown()
        {
            var none = new HashSet<string>();
            var cool = LineText.CoolWords("I like it here. I love how they never leave, darling, and enjoy the terrible carpet.", none).ToList();
            CollectionAssert.IsSubsetOf(new[] { "never", "darling", "carpet" }, cool);
            foreach (var w in new[] { "like", "love", "leave", "enjoy", "here", "they", "how" })
                CollectionAssert.DoesNotContain(cool, w);
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Some people love a carpet. They like it more than guests."));
            Say(b, "Nice place.");
            llm.Lines.Enqueue(Line("I don't it. I it."));
            llm.Lines.Enqueue(Line("I like it more when it's empty."));
            var r = Say(b, "Do you like it here?");
            Assert.AreEqual("I like it more when it's empty.", r.Say);
            StringAssert.DoesNotContain("[\" like\"", llm.Bodies.Last(x => x.Contains("logit_bias")));
            StringAssert.DoesNotContain("[\" love\"", llm.Bodies.Last(x => x.Contains("logit_bias")));
        }

        [TestCase("Your chips are gone.", true)]
        [TestCase("The shot was already gone.", true)]
        [TestCase("Your glass is already dry.", true)]
        [TestCase("You're the first to say my name in centuries.", true)]
        [TestCase("You've spent 90 chips on this.", true)]
        [TestCase("You've spent 20 chips here. I've seen bigger mistakes.", false)]
        [TestCase("You're not the first to ask.", false)]
        [TestCase("First one tonight, and it shows.", false)]
        public void TonightIsOnlyWhatSheKnows(string say, bool claim)
        {
            var f = new TonightFacts { Turns = 3, Heard = { "A beer.", "Another beer." }, Now = "Thanks.", Served = { 0, 0 }, Asked = { 0, 0 }, Chips = 380, Tab = 20 };
            Assert.AreEqual(claim, LineText.HistoryClaim(say, f) != null, say);
            if (say.StartsWith("Your chips"))
                Assert.IsNull(LineText.HistoryClaim(say, f with { Chips = 0 }), "broke: it's so");
        }

        [Test]
        public void AnApprovedPhraseOrOneOfTonightIsNotSaidAgain()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("You're welcome, I suppose. I've poured you the strong one."));
            Assert.AreEqual("You're welcome, I suppose.", Say(b, "Thanks.").Say, "her liked line's words");
            llm.Lines.Enqueue(Line("My shoes cost more than this whole counter."));
            Say(b, "Nice shoes.");
            llm.Lines.Enqueue(Line("Sit down first. My shoes cost more than this whole table."));
            var r = b.RespondAsync("Rosa", "Hello there.", new BarState { Chips = 300 }, CancellationToken.None).Result;
            Assert.AreEqual("Sit down first.", r.Say, "to somebody else too");
        }

        [TestCase("Thanks? You're welcome.", "Thanks.", true)]
        [TestCase("Thank you. You're welcome.", "Thank you.", true)]
        [TestCase("You're welcome. Tips are quieter.", "Thanks.", false)]
        public void AWelcomeNeedsADig(string say, string heard, bool bare) => Assert.AreEqual(bare, LineText.BareWelcome(say, heard));

        [TestCase("Vinny usually orders that when he thinks he's got the night under control.", true)]
        [TestCase("Nothing fixes a man who calls himself Vinny.", true)]
        [TestCase("Vinny, she's a painting.", true)]
        [TestCase("Goodnight, Vinny. The door is behind you.", false)]
        public void TheyAreYou(string say, bool third) => Assert.AreEqual(third, LineText.NamesAsHeOrShe(say, "Vinny"), say);

        [Test]
        public void ANameThatIsTheSubjectStays()
        {
            Assert.IsFalse(LineText.BadOpener("Vinny usually orders that.", "Vinny"));
            Assert.AreEqual("Vinny usually orders that.", LineText.StripName("Vinny usually orders that.", "Vinny"));
            Assert.IsTrue(LineText.BadOpener("Vinny. Sit.", "Vinny"));
        }

        [Test]
        public void AQuestionKeepsItsAnswer()
        {
            Assert.IsFalse(LineText.KeepsFirst("From the shadows, darling. You'd need a map to get there.", "You'd need a map to get there."));
            Assert.IsTrue(LineText.KeepsFirst("Lonely? Never. I have the regulars, and the moon.", "Never. I have the regulars."));
        }

        [Test]
        public void SheKnowsHerName()
        {
            var (b, llm) = Make();
            Say(b, "What's your name?");
            StringAssert.Contains("Your name is Lilith", llm.Bodies.Last(x => x.Contains("answer this")));
        }

        [Test]
        public void AWholeSentenceIsSaidOnce()
        {
            Assert.IsTrue(LineText.SaidBefore("So you're in love? That's a lovely shirt.", new[] { "That's a lovely shirt. Did you lose a bet?" }));
            Assert.IsFalse(LineText.SaidBefore("Hot Sauce Shot. You'll cry.", new[] { "Hot Sauce Shot. Try not to cry." }));
            Assert.AreEqual("So you're in love?", LineText.DropSaid("So you're in love? That's a lovely shirt.", new[] { "That's a lovely shirt." }));
        }

        [TestCase("Suds? You're not even trying to impress me.", "youre not")]
        [TestCase("Hot Sauce Shot. You're not from around here.", "youre not")]
        [TestCase("You're asking for a seat, not a date.", "youre asking")]
        [TestCase("You're welcome. Next time, bring a better excuse.", "next time")]
        [TestCase("Suds. You'll be louder than the machines.", "youll be")]
        [TestCase("Sit where I can ignore you.", "")]
        public void ATemplateIsItsShape(string say, string frame) => Assert.AreEqual(frame, string.Join("|", LineText.Frames(say)));

        [Test]
        public void ATemplateRestsForEverybody()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Late again? You're not even trying to be missed."));
            Say(b, "Hello there.");
            llm.Lines.Enqueue(Line("Somebody has to pay for this. You're not from the rich table, are you?"));
            var r = b.RespondAsync("Rosa", "Nice place.", new BarState { Chips = 300 }, CancellationToken.None).Result;
            Assert.AreEqual("Somebody has to pay for this.", r.Say, "its sentence goes, to another customer too");
            llm.Lines.Enqueue(Line("You're not my first complaint tonight."));
            llm.Lines.Enqueue(Line("Complain to the carpet, it has time."));
            r = b.RespondAsync("Kim", "It smells odd.", new BarState { Chips = 300 }, CancellationToken.None).Result;
            CollectionAssert.AreEqual(new[] { BartenderBrain.TemplateWhy }, r.RetryWhy);
        }

        [Test]
        public void TheTonePairsAreDealt()
        {
            var p = Repo.Persona();
            var f = new Freshness(new GodotRng(5));
            var seen = new HashSet<string>();
            for (int i = 0; i < p.Tone.Count / p.TonePerPrompt; i++)
                foreach (var t in f.Tones(p.Tone, p.TonePerPrompt, "Hello."))
                    Assert.IsTrue(seen.Add(t.Said), "none twice before all were shown: " + t.Said);
            for (int i = 0; i < 40; i++)
                Assert.IsFalse(f.Tones(p.Tone, 3, "I'm in a hurry.").Exists(t => t.Said == "I'm in a hurry."), "not the one that would answer this");
            var (b, llm) = Make();
            Say(b, "Hello there.");
            StringAssert.DoesNotContain("->", (string)Json.Path((GdDict<string, object?>)GdJson.Parse(llm.Bodies[1])!, "messages", 0, "content")!, "the cached prompt stays the same");
        }

        [TestCase("Suds. You'll be warm, slow.", true)]
        [TestCase("Suds, you said 'Ha. So, did you just learn to speak?", true)]
        [TestCase("You're broke, Vinny.", false)]
        [TestCase("You're late, darling.", false)]
        [TestCase("It's quiet, dark and overpriced.", false)]
        [TestCase("You said 'please' like it hurt.", false)]
        public void HalfAListOrAQuote(string say, bool broken) => Assert.AreEqual(broken, LineText.Garbled(say) != null, say);

        [Test]
        public void AScriptedFallbackIsWordForWordAndNotOneOfTonight()
        {
            var (b, llm) = Make();
            llm.LastLine = Line("Mm.");
            var said = new List<string>();
            int n = Repo.Persona().Scripted["wipe_glass"].Lines.Count;
            for (int i = 0; i < n; i++)
                said.Add(b.RespondAsync("Guest" + i, "Small talk.", new BarState { Chips = 300 }, CancellationToken.None).Result.Say);
            Assert.AreEqual(n, said.Distinct().Count());
            CollectionAssert.IsSubsetOf(said, Repo.Persona().Scripted["wipe_glass"].Lines);
        }

        [Test]
        public void ANightStartsWithTheStockTemplatesResting()
        {
            var f = new Freshness(new GodotRng(1));
            Assert.IsNull(f.Resting("You're not even trying to be missed."));
            f.StartNight();
            foreach (var l in new[] { "You're not even trying to be missed.", "You're asking the wrong vampire.", "Next time, knock.", "Suds. You're late.", "You'll be fine, sadly." })
                Assert.AreEqual(l != "Next time, knock.", f.Resting(l) != null, l);   // (three words: no template)
            Assert.IsNull(f.Resting("You're welcome."));
            Assert.AreEqual("Crooked? Since 2 am last night, and nobody complained.", LineText.Punct("Crooked? Since 2 a.m. last night, and nobody complained."));
            Assert.IsNotNull(LineText.HistoryClaim("Good for you. Still owe me 290.", new TonightFacts { Now = "I won." }));
            Assert.IsNotNull(LineText.InventedDrink("I'll pour you a glass of Blood & Smoke.", "How do I look?", "Vinny"));
        }

        [TestCase("Lilith's gaze lingers, sharp as a blade.", true)]
        [TestCase("Lilith leans in. You smell of defeat.", true)]
        [TestCase("Lilith. And you?", false)]
        public void SheDoesntNarrate(string say, bool narrates) => Assert.AreEqual(narrates, LineText.Narrates(say, "Lilith"), say);

        [Test]
        public void MmIsRare()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Mm. Sit where I can ignore you."));
            StringAssert.StartsWith("Mm.", Say(b, "Hello there.").Say);
            llm.Lines.Enqueue(Line("Mm. The door works both ways."));
            Assert.AreEqual("The door works both ways.", Say(b, "It's getting late.").Say);
        }

        [Test]
        public void ANameWithAnSIsNoOpener()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Oh, Vinny's night? Shorter than his jokes."));
            StringAssert.StartsWith("Vinny's night?", Say(b, "How's your evening?").Say);
        }
    }
}
