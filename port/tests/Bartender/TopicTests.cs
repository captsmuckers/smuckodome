// She lets go of a subject when the customer does (2026-12-22: a question about the mirror stayed in her next replies, over two
// drink orders), keeps it when they're still on it, and pours both drinks of one order. Fakes only; the live check is
// `bartender-cli talks` (tools/bartender/README.md).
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
    public class TopicTests
    {
        const string Mirror = "Why can't I see you in that mirror?";
        const string NoReflection = "Vampire, darling. That glass gave up on me ages ago.";

        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 7, string action = "wipe_glass")
        {
            var llm = new FakeLlm { Action = action };
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text, BarState? state = null) =>
            b.RespondAsync("Vinny", text, state ?? new BarState { Chips = 300 }, CancellationToken.None).Result;

        static string User(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 1, "content")!;

        static string LastLineCall(FakeLlm llm) => User(llm.Bodies.Last(x => x.Contains("answer this")));

        // ------------------------------------------------------------------ do their words belong to the last exchange?

        [TestCase("Why not?")]
        [TestCase("Really?")]
        [TestCase("Wait, seriously?")]
        [TestCase("No, really.")]
        [TestCase("Is it broken?")]
        [TestCase("That's a bit creepy.")]
        [TestCase("Can you fix it?")]
        [TestCase("So that mirror doesn't work?")]
        [TestCase("Vampire? You don't look like one.")]   // (her word)
        [TestCase("Like in the movies?")]
        [TestCase("Because of the lights?")]
        [TestCase("uh how come")]
        [TestCase("since when")]
        public void StillOnIt(string text) => Assert.AreEqual(Ties.Back, LineText.TiesTo(text, Mirror, NoReflection), text);

        [TestCase("Do you like cats?")]
        [TestCase("How's business tonight?")]
        [TestCase("It's loud in here tonight.")]
        [TestCase("Is it always this quiet?")]
        [TestCase("It's my birthday today.")]
        [TestCase("What's the wifi password?")]
        [TestCase("Never mind that. Who sings this?")]
        [TestCase("Anyway, how are you?")]
        [TestCase("I think I'm gonna go play some slots machines, my feet hurt.")]
        public void MovedOn(string text) => Assert.AreEqual(Ties.None, LineText.TiesTo(text, Mirror, NoReflection), text);

        [TestCase("Are you any good?")]
        [TestCase("Do you ever get a night off?")]
        public void Unclear(string text) => Assert.AreEqual(Ties.Last, LineText.TiesTo(text, Mirror, NoReflection), text);

        [Test]
        public void NothingBeforeNothingToGoBackTo() => Assert.AreEqual(Ties.None, LineText.TiesTo("Why not?", ""));

        [TestCase("Thanks.", true)]
        [TestCase("Thank you, Lilith.", true)]
        [TestCase("Thanks, that hits the spot.", true)]
        [TestCase("ok thanks", true)]
        [TestCase("Cheers.", true)]
        [TestCase("Thanks, now where's the bathroom?", false)]
        [TestCase("Okay.", false)]
        public void OnlyThanks(string text, bool only) => Assert.AreEqual(only, LineText.ThanksOnly(text), text);

        // ------------------------------------------------------------------ what her line call is shown

        [Test]
        public void AnOrderAfterTheMirrorHasNoMirrorInThePrompt()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line(NoReflection));
            Say(b, Mirror);
            StringAssert.Contains(BartenderBrain.MirrorHint, LastLineCall(llm));
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Suds. Foam suits you, it doesn't last either."));
            Say(b, "Can I get a beer?");
            StringAssert.DoesNotContain("mirror", LastLineCall(llm));
            llm.Lines.Enqueue(Line("One Hot Sauce Shot, for a tongue that needs punishing."));
            Say(b, "And a shot.", new BarState { Chips = 290, LastOrder = "suds" });
            StringAssert.DoesNotContain("mirror", LastLineCall(llm));
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Cats and I get along, we both ignore men."));
            Say(b, "Do you like cats?");
            StringAssert.DoesNotContain("mirror", LastLineCall(llm));
        }

        [Test]
        public void AFollowUpGetsTheExchangeAndHerReply()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line(NoReflection));
            Say(b, Mirror);
            llm.Lines.Enqueue(Line("Vampires don't get a mirror, handsome. We get better lighting."));
            var r = Say(b, "Really?");
            string user = LastLineCall(llm);
            StringAssert.Contains("that mirror?", user);
            StringAssert.Contains("you said: 'Vampire, darling.", user);
            StringAssert.Contains(BartenderBrain.MirrorHint, user, "still the mirror: she may not deny it now");
            Assert.AreEqual(0, r.Retries, "the subject's words aren't a repeat while they're on it");
            StringAssert.Contains("mirror", r.Say);
        }

        [Test]
        public void ThanksIsNeitherAGoodbyeNorTheOldSubject()
        {
            var (b, llm) = Make();
            Say(b, Mirror);
            llm.Action = "none";
            llm.Lines.Enqueue(Line("You're welcome, I suppose. Manners look strange on you."));
            var r = Say(b, "Thanks.");
            Assert.AreEqual("wipe_glass", r.Action);
            StringAssert.DoesNotContain("They're leaving", LastLineCall(llm));
            StringAssert.DoesNotContain("mirror", LastLineCall(llm));
        }

        [Test]
        public void ALikedDressDoesntBringTheMirrorBack()
        {
            var (b, llm) = Make();
            b.Remember("Vinny", Mirror, "wipe_glass", NoReflection);
            for (int i = 0; i < 3; i++)
                b.Remember("Vinny", "Evening.", "wipe_glass", "Line " + i + " of the night.");
            llm.Action = "lean_in";
            llm.Lines.Enqueue(Line("You have taste after all. I'd started to worry."));
            Say(b, "I like your dress.");
            StringAssert.DoesNotContain("mirror", LastLineCall(llm));
        }

        // ------------------------------------------------------------------ the retry

        [Test]
        public void ARetryNeverQuotesTheRejectedLine()
        {
            var (b, llm) = Make();
            b.Remember("Vinny", Mirror, "wipe_glass", "That mirror and I are not on speaking terms.");
            b.Remember("Vinny", "Can I get a beer?", "pour", "Suds. Foam suits you, it doesn't last either.", "", 0);
            llm.Lines.Enqueue(Line("The mirror doesn't care about your complaints."));
            llm.Lines.Enqueue(Line("Cats and I get along, we both ignore men."));
            var r = Say(b, "Do you like cats?");
            Assert.AreEqual("Cats and I get along, we both ignore men.", r.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.StaleWhy }, r.RetryWhy);
            string note = LastLineCall(llm).Split('\n').Last();
            StringAssert.DoesNotContain("mirror", note);
            StringAssert.Contains("'Do you like cats?'", note, "back to what they said");
        }

        [Test]
        public void ASentenceBackOnTheOldSubjectIsCutInPlace()
        {
            var (b, llm) = Make();
            b.Remember("Vinny", Mirror, "wipe_glass", NoReflection);
            b.Remember("Vinny", "Can I get a beer?", "pour", "Suds. Foam suits you, it doesn't last either.", "", 0);
            llm.Lines.Enqueue(Line("Cats and I get along just fine. Unlike you and that mirror."));
            var r = Say(b, "Do you like cats?");
            Assert.AreEqual("Cats and I get along just fine.", r.Say);
            Assert.AreEqual(0, r.Retries);
        }

        [Test]
        public void NowAndThenACallbackStays()
        {
            int kept = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var (b, _) = Make(seed);
                b.Remember("Vinny", Mirror, "wipe_glass", NoReflection);
                b.Remember("Vinny", "Can I get a beer?", "pour", "Suds. Foam suits you.", "", 0);
                b.Remember("Vinny", "Thanks.", "wipe_glass", "How polite.");
                var c = b.ChecksFor("Vinny", "Do you like cats?", new BartenderBrain.OrderPlan("wipe_glass", -1, ""), "question");
                kept += c.Stale.Contains("mirror") ? 0 : 1;
            }
            Assert.That(kept, Is.InRange(8, 36), "about one in ten");
        }

        [TestCase("I had a terrible day at work.", false)]
        [TestCase("I'm terrible at poker.", false)]
        [TestCase("My boss is an idiot.", false)]
        [TestCase("I think you're terrible at this.", true)]
        [TestCase("I hate this lousy place.", true)]
        [TestCase("Terrible service.", true)]
        [TestCase("My drink is gross.", true)]
        public void ABadDayIsntAnInsult(string text, bool insult) => Assert.AreEqual(insult, ScriptedBartender.Insults(text), text);

        // ------------------------------------------------------------------ whole sentences (the PC's live lines, 2026-12-22)

        [TestCase("The glass wasn't erased. It was just.")]
        [TestCase("Says who? That was.")]
        [TestCase("I see you've been watching the tables, how very.")]
        [TestCase("Suds. Oh, aren't you?")]
        [TestCase("You mean the ones that play when someone loses? Like?")]
        public void CutShortIsBroken(string say) => Assert.IsNotNull(LineText.Garbled(say), say);

        [TestCase("Of course it was. You're late, aren't you?")]
        [TestCase("Not just yet. Sit, and tell me why you're here.")]
        [TestCase("You're still here, aren't you?")]
        [TestCase("Yes, I am. I always was.")]
        [TestCase("I'd pour it if I thought so.")]
        public void WholeIsWhole(string say) => Assert.IsNull(LineText.Garbled(say), say);

        [Test]
        public void EllipsesDontCutALine()
        {
            Assert.AreEqual("The glass wasn't erased, T. It was just shy around you.", LineText.Clean("The glass wasn't erased, T. It was just... shy around you."));
            Assert.AreEqual("Careful. You might like it.", LineText.Clean("Careful… You might like it."));
        }

        [TestCase("Hot Sauce Shot.", "And a shot.", true)]
        [TestCase("Bubbly. Mm.", "I'll have a Bubbly.", true)]
        [TestCase("Another Hot Sauce Shot.", "And a shot.", true)]
        [TestCase("Suds, darling. Beer?", "Can I get a beer?", true)]
        [TestCase("Suds. Never mind that.", "Never mind that. Beer.", true)]
        [TestCase("Suds. How original.", "Beer.", false)]
        [TestCase("Hot Sauce Shot. Try not to cry.", "And a shot.", false)]
        public void AnOrderGetsMoreThanItsName(string say, string heard, bool bare) => Assert.AreEqual(bare, LineText.BareOrder(say, heard), say);

        [Test]
        public void ALineThatStaysBareIsAScriptedOne()
        {
            var (b, llm) = Make(action: "pour");
            llm.LastLine = Line("Hot Sauce Shot.");
            var r = Say(b, "And a shot.");
            CollectionAssert.Contains(Repo.Persona().Scripted["pour"].Lines, r.Say);
            Assert.AreNotEqual("", r.Fallback);
            Assert.AreEqual("hot", r.Drink, "the drink is still poured");
        }

        // ------------------------------------------------------------------ no guess at who's playing

        [TestCase("Mm, look at you, still ordering like a man who's never lost.", "Mm, look at you, still ordering like someone who's never lost.")]
        [TestCase("You look like a man who's just won a bet he didn't know he was in.", "You look like someone who's just won a bet they didn't know they were in.")]
        [TestCase("Still looking like a man who thinks he's charming.", "Still looking like someone who thinks they're charming.")]
        [TestCase("That's the look of a man who's lost his nerve.", "That's the look of someone who's lost their nerve.")]
        [TestCase("I prefer the drama of a man who can't quit.", "I prefer the drama of someone who can't quit.")]
        [TestCase("Perfect for someone who thinks he's got the edge.", "Perfect for someone who thinks they've got the edge.")]
        [TestCase("Says the man who tips in lint.", "Says the one who tips in lint.")]
        [TestCase("You're not the kind of man who drinks water.", "You're not the kind of person who drinks water.")]
        [TestCase("It costs a lot to keep a man like you alive.", "It costs a lot to keep someone like you alive.")]
        [TestCase("Careful with that one, big boy.", "Careful with that one.")]
        [TestCase("I've buried better men than you.", "I've buried better people than you.")]
        [TestCase("That's a portrait of a man who lost everything.", "That's a portrait of a man who lost everything.")]
        [TestCase("From a dead man's wardrobe, darling.", "From a dead man's wardrobe, darling.")]
        [TestCase("The Grandma. She's stronger than you think.", "The Grandma. She's stronger than you think.")]
        [TestCase("So you're meeting a date? I hope she knows the odds.", "So you're meeting a date? I hope she knows the odds.")]
        [TestCase("Careful, gorgeous. I'm watching.", "Careful, gorgeous. I'm watching.")]
        public void SheDoesntGuessWhoTheyAre(string say, string neutral) => Assert.AreEqual(neutral, LineText.Ungender(say));

        [Test]
        public void TheWomanInThePaintingStaysOne() =>
            Assert.AreEqual("The woman? She's been dead for ages.", LineText.Ungender("The woman? She's been dead for ages.", "Who's the woman in that painting?"));

        [TestCase("I'm a married man, Lilith.", true)]
        [TestCase("As a woman, I resent that.", true)]
        [TestCase("Who's the man in the corner?", false)]
        [TestCase("I'm looking for a man.", false)]
        public void UnlessTheySay(string text, bool says) => Assert.AreEqual(says, LineText.SaysGender(text), text);

        [Test]
        public void NoScriptedLineGuesses()
        {
            foreach (var l in ScriptedBartender.AllLines(Repo.Persona()).Concat(Repo.Persona().LikedLines).Concat(BartenderBrain.ComebackShapes))
                Assert.AreEqual(l, LineText.Ungender(l), l);
        }

        [Test]
        public void TheLineIsMendedNotRetried()
        {
            var (b, llm) = Make(action: "pour");
            llm.Lines.Enqueue(Line("Suds and Hot Sauce Shot. Look at you, ordering like a man who's never lost."));
            var r = Say(b, "Give me a beer and a shot.");
            Assert.AreEqual("Suds and Hot Sauce Shot. Look at you, ordering like someone who's never lost.", r.Say);
            Assert.AreEqual(0, r.Retries);
        }

        [Test]
        public void TwoDrinksNamesAreNotARepeat()
        {
            var (b, llm) = Make(action: "pour");
            llm.Lines.Enqueue(Line("Suds and Hot Sauce Shot."));
            llm.Lines.Enqueue(Line("Suds and Hot Sauce Shot. One to drown in, one to regret."));
            CollectionAssert.AreEqual(new[] { BartenderBrain.BareOrderWhy }, Say(b, "Give me a beer and a shot.").RetryWhy);
        }

        [Test]
        public void AnotherIsJustDropped()
        {
            var (b, llm) = Make(action: "pour");
            llm.Lines.Enqueue(Line("Ah, another Hot Sauce Shot. Try not to cry."));
            var r = Say(b, "And a shot.");
            Assert.AreEqual("Hot Sauce Shot. Try not to cry.", r.Say);
            Assert.AreEqual(0, r.Retries);
        }

        [TestCase("whats with the painting on the wall its kinda creepy", false)]
        [TestCase("That painting is ugly and so are you.", true)]
        [TestCase("This place is a dump, worst bar ever.", true)]
        public void AnUglyPaintingIsntHer(string text, bool insult) => Assert.AreEqual(insult, ScriptedBartender.Insults(text), text);

        // ------------------------------------------------------------------ two drinks in one order

        [TestCase("Give me a beer and a shot.", "suds", "hot")]
        [TestCase("a beer and uh a shot please", "suds", "hot")]
        [TestCase("A coffee, a water.", "coffee", "water")]
        [TestCase("A beer, and then can I also get a coffee?", "suds", "coffee")]
        [TestCase("Beer & pickle juice", "suds", "pickle")]
        [TestCase("Suds with a shot of hot sauce", "suds", "hot")]
        [TestCase("A beer and a shot of pickle juice", "suds", "pickle")]
        [TestCase("Can I get a beer?", "suds", "")]
        [TestCase("A beer or a shot?", "suds", "")]
        [TestCase("A beer. No, a coffee.", "suds", "")]
        [TestCase("A beer and a beer", "suds", "")]
        [TestCase("A bottle of beer", "pacifico", "")]
        [TestCase("The hot sauce shot, please", "hot", "")]
        [TestCase("Beer is better than coffee and you know it", "suds", "")]
        [TestCase("Do you like cats?", "", "")]
        public void TheSecondDrink(string text, string first, string second)
        {
            Assert.AreEqual(BarMenu.ById(first), BarMenu.Match(text), text);
            Assert.AreEqual(BarMenu.ById(second), BarMenu.MatchSecond(text), text);
        }

        [Test]
        public void BothArePouredAndNamed()
        {
            var (b, llm) = Make(action: "pour");
            llm.Lines.Enqueue(Line("Suds for you, and nothing else."));
            llm.Lines.Enqueue(Line("Suds and a Hot Sauce Shot. One to drown in, one to regret."));
            var r = Say(b, "Give me a beer and a shot.");
            StringAssert.Contains("both drinks they ordered, Suds and Hot Sauce Shot", User(llm.Bodies[1]));
            CollectionAssert.AreEqual(new[] { "name both, Suds and Hot Sauce Shot" }, r.RetryWhy);
            Assert.AreEqual("Suds and a Hot Sauce Shot. One to drown in, one to regret.", r.Say);
            Assert.AreEqual("suds", r.Drink);
            Assert.AreEqual("hot", r.Also);
            StringAssert.Contains("1 exchange, 2 served", BartenderBrain.FactsText(BartenderBrain.FactsOf(b.History("Vinny"), "Hi", new BartenderBrain.OrderPlan("wipe_glass", -1, "")),
                new BarState(), false, "talk", b.History("Vinny")));
        }

        [Test]
        public void AScriptedLineForTwoStillNamesBoth()
        {
            var (b, llm) = Make(action: "pour");
            llm.LastLine = Line("Suds and Hot Sauce Shot.");
            var r = Say(b, "Give me a beer and a shot.");
            Assert.AreNotEqual("", r.Fallback);
            StringAssert.StartsWith("Suds and Hot Sauce Shot. ", r.Say);
        }

        [Test]
        public void TheLastTryGetsTheMissingOneAdded()
        {
            var (b, llm) = Make(action: "pour");
            llm.LastLine = Line("Suds for you, and nothing else.");
            var r = Say(b, "Give me a beer and a shot.");
            CollectionAssert.AreEquivalent(new[] { BarMenu.ById("suds"), BarMenu.ById("hot") }, BarMenu.NamedIn(r.Say), r.Say);
        }

        [Test]
        public void ASecondOneTheyCantPayForWaits()
        {
            var plan = BartenderBrain.Plan("A beer and a shot.", "pour", "suds", new BarState { Chips = 20 });
            Assert.AreEqual((BarMenu.ById("suds"), BarMenu.ById("hot"), "chips"), (plan.Drink, plan.Also, plan.AlsoRefused));
            var (b, llm) = Make(action: "pour");
            llm.Lines.Enqueue(Line("Suds. The Hot Sauce Shot waits until your chips grow up."));
            var r = Say(b, "A beer and a shot.", new BarState { Chips = 20 });
            Assert.AreEqual(("suds", ""), (r.Drink, r.Also));
            Assert.AreEqual(0, r.Retries);
            StringAssert.Contains("can't pay for both", LastLineCall(llm));
        }

        [Test]
        public void TheOrderTakesBothAtOnceButNotAThird()
        {
            var o = new BarOrders();
            long? night = 0;
            Assert.AreEqual("", BarRules.Order(o, 1, 0, false, 100, out long spent, ref night));
            Assert.AreEqual(10, spent);
            Assert.AreEqual("", BarRules.Order(o, 1, 4, false, 90, out spent, ref night, second: true));
            Assert.AreEqual(25, spent);
            CollectionAssert.AreEqual(new[] { (1, 0), (1, 4) }, o.Queue);
            Assert.AreEqual("queued", BarRules.Order(o, 1, 0, false, 65, out _, ref night));
        }

        [TestCase("uh yeah let me get a a beer", "pour")]
        [TestCase("can i get uh a beer", "pour")]
        [TestCase("A beer, please.", "pour")]
        [TestCase("How much is a beer?", "ask_menu")]
        [TestCase("Do you have beer?", "ask_menu")]
        [TestCase("Can I get a whiskey?", "ask_menu")]
        public void ADrinkOnTheMenuAskedForIsPoured(string text, string action) =>
            Assert.AreEqual(action, BartenderBrain.GuardAction("ask_menu", text, new BarState { Chips = 100 }, ""));

        [TestCase("Cheers.")]
        [TestCase("Thanks for the beer.")]
        [TestCase("Thank you so much for that hot sauce shot.")]
        public void ThanksOrdersNothing(string text)
        {
            var plan = BartenderBrain.Plan(text, BartenderBrain.GuardAction("slide_drink", text, new BarState { Chips = 100, LastOrder = "suds" }, ""), "", new BarState { Chips = 100, LastOrder = "suds" });
            Assert.AreEqual(("wipe_glass", -1), (plan.Action, plan.Drink));
            Assert.AreEqual(-1, BarMenu.Resolve(text, "wipe_glass", "", "suds"));
        }

        [Test]
        public void ThanksForOneAndAnotherPlease() => Assert.AreEqual(BarMenu.ById("coffee"), BarMenu.Match("Thanks for the beer, now a coffee."));

        [Test]
        public void AStrayQuoteAndCommaGo() => Assert.AreEqual("Is that a bet worth making?", LineText.Clean("Is that a bet worth making?”,"));

        [Test]
        public void SheKnowsTheirWordForTheDrink()
        {
            var (b, llm) = Make(action: "pour");
            Say(b, "Can I get a beer?");
            StringAssert.Contains("Suds is this bar's beer.", User(llm.Bodies[1]));
            Say(b, "One Suds.");
            StringAssert.DoesNotContain("this bar's", LastLineCall(llm));
        }

        [Test]
        public void AFirstShotIsPouredNotAnother()
        {
            Assert.AreEqual("pour", BartenderBrain.Plan("And a shot.", "slide_drink", "hot", new BarState { Chips = 100, LastOrder = "suds" }).Action);
            Assert.AreEqual("slide_drink", BartenderBrain.Plan("One more beer.", "slide_drink", "suds", new BarState { Chips = 100, LastOrder = "suds" }).Action);
        }
    }
}
