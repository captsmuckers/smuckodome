// The PC's take-3 live session (2026-12-20, ~/Projects/smuckodome-shots/pc_run/lilith_take3/REPORT.md, 18 lines): she
// snapped at plain "can't afford it" refusals (the polite "Moon Milk, please." too), both insult replies offered another
// drink and opened "One more", template echoes ("Pacifico. Ten chips." / "Suds. Ten chips."), "sweetheart" in 3 lines,
// the whiskey sour got no pointer to the board, odd lines ("Chips don't owe debts...", "Enjoy the one that's already lost
// you 50 chips", "Are we?", a bare "Water"), and the server's refusal path never ran. Every test here uses the fake LLM.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class Take3Tests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 3)
        {
            var llm = new FakeLlm();
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text, BarState s, string player = "Vinny") =>
            b.RespondAsync(player, text, s, CancellationToken.None).Result;

        static string User(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 1, "content")!;

        // ------------------------------------------------------------------ a. a polite no is teasing, not a snap

        [TestCase("annoyed", "refuse", "Moon Milk, please.", "sultry")]
        [TestCase("eyeroll", "refuse", "Another one, same again.", "sultry")]
        [TestCase("annoyed", "refuse", "Hey, gorgeous. What's the strongest thing you pour?", "sultry")]
        [TestCase("sultry", "refuse", "Moon Milk, please.", "smirk")]
        [TestCase("smirk", "refuse", "Moon Milk, please.", "smirk")]
        [TestCase("annoyed", "refuse", "Can you put this one on my tab? I'm good for it.", "annoyed")]   // credit-begging
        [TestCase("sultry", "wipe_glass", "Just pour, you useless witch.", "annoyed")]                  // insult
        [TestCase("annoyed", "slide_drink", "Hot Sauce Shot. Now. Hurry up.", "annoyed")]               // pushy
        public void OnlyProvocationSnaps(string mood, string action, string text, string want) =>
            Assert.AreEqual(want, BartenderBrain.MoodFor(mood, action, text, Repo.Persona().Moods), mood + " / " + action + " / " + text);

        [Test]
        public void PoliteBrokeOrderGetsASultryNo()
        {
            var (b, llm) = Make();
            llm.Action = "refuse";
            llm.Lines.Enqueue(Line("Moon Milk on fifteen chips? Win something first, then come back and flirt.", "annoyed"));
            var r = Say(b, "Moon Milk, please.", new BarState { Chips = 15, Tab = 85 });
            Assert.AreEqual("refuse", r.Action);
            Assert.AreEqual("chips", r.Refusal);
            Assert.AreEqual("", r.Drink);
            Assert.That(r.Mood, Is.EqualTo("sultry").Or.EqualTo("smirk"));
            string user = User(llm.Bodies[1]);
            StringAssert.Contains("can't afford Moon Milk (30 chips; they have 15)", user);
            StringAssert.Contains("turn them down teasing and sultry, never cross", user);
            // provoked: no such softening
            var (b2, llm2) = Make();
            llm2.Action = "refuse";
            llm2.Lines.Enqueue(Line("Moon Milk for a man who calls me useless? Count again.", "annoyed"));
            Say(b2, "Moon Milk, you useless witch.", new BarState { Chips = 15 });
            StringAssert.DoesNotContain("teasing and sultry", User(llm2.Bodies[1]));
        }

        // ------------------------------------------------------------------ b. an insult gets a comeback, not a drink

        [Test]
        public void InsultIsAnsweredNotDeflectedIntoADrink()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("One more? The Grandma, darling.", "annoyed"));
            llm.Lines.Enqueue(Line("I'll pour you something stronger, you need it.", "annoyed"));
            llm.Lines.Enqueue(Line("Lousy? You've been staring at my bar all night, so your nose is the problem.", "annoyed"));
            var r = Say(b, "You know what? You're a lousy bartender and this place stinks.", new BarState { Chips = 100, LastOrder = "grandma" });
            Assert.AreEqual("Lousy? You've been staring at my bar all night, so your nose is the problem.", r.Say);
            Assert.AreEqual(2, r.Retries);
            Assert.AreEqual("annoyed", r.Mood);
            Assert.AreEqual("", r.Drink);
            StringAssert.Contains("answer the insult itself", User(llm.Bodies[1]));
            StringAssert.Contains("cutting comeback built on what they", User(llm.Bodies[1]));
            StringAssert.Contains("Don't offer them a drink.", User(llm.Bodies[1]));
            // (take 5: the Grandma he isn't ordering is caught before the tired opener)
            StringAssert.Contains("Not that (" + BartenderBrain.OtherDrinkWhy + ")", User(llm.Bodies[2]));
            StringAssert.Contains("Not that (" + BartenderBrain.InsultWhy + ")", User(llm.Bodies[3]));
        }

        [Test]
        public void InsultThatOnlyEverOffersADrinkFallsBackToAComeback()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.LastLine = Line("One more hot sauce shot, then you'll be grounded for good.", "annoyed");
            var r = Say(b, "Nobody asked for your attitude. Just pour, you useless witch.", new BarState { Chips = 100 });
            Assert.AreEqual("repeats", r.Fallback);
            CollectionAssert.Contains(Repo.Persona().Scripted["insult"].Lines, r.Say);
            Assert.AreEqual("wipe_glass", r.Action);
            Assert.AreEqual("annoyed", r.Mood);
            // the AI off (scripted) answers an insult with the same set
            var s = new ScriptedBartender(Repo.Persona(), new GodotRng(4));
            var off = s.Reply("You're a lousy bartender.", new BarState { Chips = 100 }, "no llm");
            CollectionAssert.Contains(Repo.Persona().Scripted["insult"].Lines, off.Say);
            Assert.AreEqual("wipe_glass", off.Action);
        }

        [TestCase("One more? The Grandma, darling.", true)]
        [TestCase("One more hot sauce shot, then you'll be grounded for good.", true)]
        [TestCase("I'll pour you something to wash that mouth out.", true)]
        [TestCase("Lousy? Says the man who tips in lint.", false)]
        public void DrinkOffers(string say, bool offers) => Assert.AreEqual(offers, LineText.OffersDrink(say), say);

        [Test]
        public void OneMoreIsATiredOpener()
        {
            Assert.IsTrue(LineText.BadOpener("One more? Bold.", "Vinny"));
            Assert.IsTrue(LineText.BadOpener("one  more round for the loser.", "Vinny"));
            Assert.IsFalse(LineText.BadOpener("Once more, with feeling.", "Vinny"));
            foreach (var l in Repo.Persona().LikedLines)
                Assert.IsFalse(LineText.BadOpener(l, "Vinny"), "a liked line opens the way she mustn't: " + l);
        }

        // ------------------------------------------------------------------ c. template echoes and pet names

        [Test]
        public void TemplateEchoesAreCaught()
        {
            Assert.AreEqual("drink n chips", LineText.Shape("Pacifico. Ten chips."));
            Assert.AreEqual("drink n chips", LineText.Shape("Suds. 10 chips."));
            Assert.AreEqual("drink n chips", LineText.Shape("The Grandma. Fifty chips."));
            Assert.AreEqual("Pacifico. Ten chips.", LineText.EchoesShape("Suds. Ten chips.", new[] { "Pacifico. Ten chips." }));
            Assert.AreEqual("Hot Sauce Shot. Again?", LineText.EchoesShape("Suds. Again?", new[] { "Hot Sauce Shot. Again?" }));
            Assert.IsNull(LineText.EchoesShape("Suds. Drink it before the foam gives up on you.", new[] { "Pacifico. Ten chips." }));
            Assert.IsNull(LineText.EchoesShape("Sit down before you fall down.", new[] { "Sit down and stay down." }), "no drink or number: CopiesOwn's job");
        }

        [Test]
        public void TemplateEchoIsRetried()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Pacifico. Ten chips, and worth every one."));
            Say(b, "Could I please have a Pacifico?", new BarState { Chips = 100 });
            llm.Lines.Enqueue(Line("Suds. Ten chips, mind the foam."));
            llm.Lines.Enqueue(Line("Suds, foam and all. Try to keep it off your shirt."));
            var r = Say(b, "Just a Suds, then.", new BarState { Chips = 90 });
            Assert.AreEqual("Suds, foam and all. Try to keep it off your shirt.", r.Say);
            Assert.AreEqual(1, r.Retries);
            StringAssert.Contains("Not that (" + BartenderBrain.SamePatternWhy + ")", User(llm.Bodies[llm.Bodies.Count - 1]));
        }

        [Test]
        public void PetNames()
        {
            CollectionAssert.AreEqual(new[] { "sweetheart" }, LineText.PetsIn("Moon Milk? You've got 15 chips, sweetheart."));
            CollectionAssert.AreEqual(new[] { "sweet thing" }, LineText.PetsIn("Sit, sweet thing."));
            CollectionAssert.IsEmpty(LineText.PetsIn("I'd love to, but no."));
            var own = new List<string> { "Suds? You're running out of chips, sweetheart.", "Fine.", "Mm.", "Sit." };
            Assert.AreEqual("sweetheart", LineText.StalePet("Moon Milk? You've got 15 chips, sweetheart.", own));
            Assert.IsNull(LineText.StalePet("Moon Milk? You've got 15 chips, darling.", own), "a different one is fine");
            own = new List<string> { "Suds, sweetheart.", "Fine, darling.", "Mm.", "Sit." };
            Assert.AreEqual("honey", LineText.StalePet("Sit, honey.", own), "two lines of five with a pet name already");
            own = new List<string> { "Suds, sweetheart.", "Fine.", "Mm.", "Sit.", "Stay." };
            Assert.AreEqual("sweetheart", LineText.StalePet("Moon Milk, sweetheart.", own), "five lines on: still too soon (take 5: once in 8)");
            own.AddRange(new[] { "Go.", "Well.", "Next." });
            Assert.IsNull(LineText.StalePet("Moon Milk, sweetheart.", own), "eight lines on: fine again");
            Assert.AreEqual("Moon Milk? You've got 15 chips.", LineText.StripPet("Moon Milk? You've got 15 chips, sweetheart.", "sweetheart"));
            Assert.AreEqual("No sours here. Read the board.", LineText.StripPet("Darling, no sours here. Read the board.", "darling"));
            Assert.AreEqual("No sours here. Read the board.", LineText.StripPet("No sours here. Darling, read the board.", "darling"));
            Assert.AreEqual("Mm, that's sweet.", LineText.StripPet("Mm, darling, that's sweet.", "darling"));
        }

        /// <summary>A model that calls him "sweetheart" in every line: over 18 exchanges no 5 lines in a row carry it twice.</summary>
        sealed class SweetheartLlm : ILlm
        {
            int _n;
            static readonly string[] Bits =
            {
                "the candles like you", "your luck smells of smoke", "that shirt is a confession", "the ice is warmer than you",
                "your stool missed you", "the house sends its regards", "the roulette wheel laughs at you", "your tie is losing too",
                "a vampire knows a loser", "the neon flatters nobody", "you tip like a ghost", "my patience has a curfew",
                "your excuses age badly", "the dealer remembers you", "midnight suits me better", "your chips look lonely",
                "the jukebox pities you", "your shadow left early", "my nails are sharper than your jokes", "the bar keeps your secrets",
                "the mirror sighs at you", "you lose with such style", "your coat is a cry for help", "my evening was quiet before you",
            };
            public Task<LlmResult> ChatAsync(string bodyJson, bool stream, CancellationToken ct)
            {
                if (!stream)
                    return Task.FromResult(new LlmResult("{\"action\":\"wipe_glass\"}", 0.1, 0.1));
                string bit = Bits[_n++ % Bits.Length];
                string say = char.ToUpperInvariant(bit[0]) + bit.Substring(1) + ", sweetheart.";
                return Task.FromResult(new LlmResult(Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = "sultry" }), 0.1, 0.2));
            }
        }

        [Test]
        public void PetNameAtMostOnceInFiveLines()
        {
            var b = new BartenderBrain(new SweetheartLlm(), Repo.Persona(), new GodotRng(9));
            var said = new List<string>();
            string[] talk = { "Quiet night.", "Nice music.", "Busy tonight?", "I like the candles.", "Cold out there.", "Good crowd." };
            for (int i = 0; i < 18; i++)
                said.Add(Say(b, talk[i % talk.Length] + " " + i, new BarState { Chips = 100 }).Say);
            for (int i = 0; i + LineText.PetWindow <= said.Count; i++)
            {
                int n = 0;
                for (int k = i; k < i + LineText.PetWindow; k++)
                    n += LineText.PetsIn(said[k]).Count;
                Assert.LessOrEqual(n, 1, "lines " + i + ".." + (i + LineText.PetWindow - 1) + ": " + string.Join(" | ", said.GetRange(i, LineText.PetWindow)));
            }
            foreach (var l in said)
                Assert.GreaterOrEqual(LineText.WordCount(l), 3, l);
        }

        /// <summary>Scripted lines go through the same clean-up as hers (at most two sentences...): none may change there, or
        /// its pre-rendered voice (cached by text) would be lost.</summary>
        [Test]
        public void ScriptedLinesSurviveTheCleanUp()
        {
            var p = Repo.Persona();
            // (the owner's own words, 2026-12-22, three short sentences: event lines are said as written, the two-sentence rule is for her brain's)
            const string own = "A round for the house? How sweet. Buying friends by the glass, are you?";
            CollectionAssert.Contains(p.Events["round"].Lines, own);
            foreach (var l in ScriptedBartender.AllLines(p))
                if (l != own && System.Text.RegularExpressions.Regex.Matches(l, @"[.?](?=\s|$)").Count <= 2)   // (a fallback isn't cut to two sentences any more)
                    Assert.AreEqual(l, LineText.Clean(l, p.MaxWords), l);
        }

        // ------------------------------------------------------------------ d. off the menu: the board

        [Test]
        public void OffMenuPointsAtTheBoard()
        {
            var (b, llm) = Make();
            llm.Action = "ask_menu";
            llm.Lines.Enqueue(Line("Whiskey sour? We don't serve that here, darling."));
            llm.Lines.Enqueue(Line("Whiskey sour? Not in my bar, it's on the board or it doesn't exist."));
            var r = Say(b, "Can I get a whiskey sour?", new BarState { Chips = 100 });
            Assert.AreEqual("ask_menu", r.Action);
            Assert.AreEqual("", r.Drink);
            Assert.AreEqual("Whiskey sour? Not in my bar, it's on the board or it doesn't exist.", r.Say.Length > 0 ? r.Say : "");
            StringAssert.Contains("you don't pour whiskey sour here: you point them at the chalk board behind you", User(llm.Bodies[1]));
            StringAssert.Contains("Not that (point them at the board behind you)", User(llm.Bodies[2]));
            // every try misses it: the last one is made to point
            var (b2, llm2) = Make();
            llm2.Action = "ask_menu";
            llm2.LastLine = Line("Whiskey sour? We don't serve that here, darling.");
            var r2 = Say(b2, "Can I get a whiskey sour?", new BarState { Chips = 100 });
            Assert.IsTrue(LineText.PointsAtBoard(r2.Say), r2.Say);
            Assert.AreEqual("", r2.Fallback);
            StringAssert.StartsWith("Whiskey sour?", r2.Say);
            foreach (var l in Repo.Persona().Scripted["ask_menu"].Lines)
                Assert.IsTrue(LineText.PointsAtBoard(l), "the scripted ask_menu lines point at the board too: " + l);
        }

        // ------------------------------------------------------------------ e. odd lines

        [TestCase("Water", true)]
        [TestCase("Water.", true)]
        [TestCase("Lilith. And you?", false)]
        [TestCase("Mm. No, not tonight.", false)]
        public void ShortLines(string say, bool shortLine) => Assert.AreEqual(shortLine, LineText.TooShort(say), say);

        [TestCase("Are we? A compliment from the man who loses at roulette?", "Okay, that last drink was incredible. You're kind of amazing.", true)]
        [TestCase("Am I? Say it again when you can afford me.", "Okay, that last drink was incredible. You're kind of amazing.", false)]
        [TestCase("Are you? Prove it with chips.", "I'm good for it, I promise.", false)]
        [TestCase("Are you? Prove it.", "You're kind of amazing.", true)]
        [TestCase("Is it? I hadn't noticed.", "This place is dead tonight.", false)]
        [TestCase("Are we? Bold of you.", "We should go out sometime.", false)]
        [TestCase("Gorgeous eyes? I've seen far worse on a casino floor.", "Anyone ever tell you you've got gorgeous eyes?", false)]
        public void EchoQuestionsMustMatchWhoTheyTalkAbout(string say, string heard, bool bad) =>
            Assert.AreEqual(bad, LineText.NotAReply(say, heard), say + " <- " + heard);

        [Test]
        public void BareWaterAndAreWeAreRetried()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Water"));
            llm.Lines.Enqueue(Line("Water, then. Finally, a choice I can respect."));
            var r = Say(b, "Fine. A water, then.", new BarState { Chips = 5 });
            Assert.AreEqual("Water, then. Finally, a choice I can respect.", r.Say);
            Assert.AreEqual("water", r.Drink);
            StringAssert.Contains("Not that (" + BartenderBrain.TooShortWhy + ")", User(llm.Bodies[2]));
            StringAssert.Contains("(it's free)", User(llm.Bodies[1]));

            var (b2, llm2) = Make();
            llm2.Action = "lean_in";
            llm2.Lines.Enqueue(Line("Are we? A compliment from the man who loses at roulette?", "amused"));
            llm2.Lines.Enqueue(Line("Amazing is a big word for a man with fifteen chips. Say it again slower.", "amused"));
            var r2 = Say(b2, "Okay, that last drink was incredible. You're kind of amazing.", new BarState { Chips = 15 });
            Assert.AreEqual(1, r2.Retries);
            StringAssert.Contains("Not that (" + BartenderBrain.NotAReplyWhy + ")", User(llm2.Bodies[2]));

            // every try a fragment: a scripted line, never the fragment
            var (b3, llm3) = Make();
            llm3.Action = "pour";
            llm3.LastLine = Line("Water");
            var r3 = Say(b3, "Fine. A water, then.", new BarState { Chips = 5 });
            Assert.AreEqual("repeats", r3.Fallback);
            CollectionAssert.Contains(Repo.Persona().Scripted["pour"].Lines, r3.Say);
            Assert.AreEqual("water", r3.Drink);
        }

        [Test]
        public void APourIsNotToldItsPrice()
        {
            // "The Grandma, then. Enjoy the one that's already lost you 50 chips.": she was told "(50 chips)"
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("The Grandma, then. Try to stay on the stool."));
            Say(b, "Give me The Grandma.", new BarState { Chips = 90 });
            string user = User(llm.Bodies[1]);
            StringAssert.Contains("you pour them the Grandma. Say its name", user);
            Assert.IsFalse(Regex.IsMatch(user.Substring(user.IndexOf("What you do", System.StringComparison.Ordinal)), @"\b50\b"), user);
            StringAssert.DoesNotContain("paid for drinks", user, "an order: no tab");
        }

        [Test]
        public void CreditAskIsACreditRefusalWithNothingOwed()
        {
            // "Chips don't owe debts. The Grandma's already on your tab, Vinny.": a credit ask with a last order he couldn't
            // pay for was refused for chips, and the prompt said "spent at the bar tonight: 60" next to the price
            var (b, llm) = Make();
            llm.Action = "refuse";
            llm.Lines.Enqueue(Line("Credit? From me? Chips on the bar, or water.", "annoyed"));
            var r = Say(b, "Can you put this one on my tab? I'm good for it, I promise.", new BarState { Chips = 40, Tab = 60, LastOrder = "grandma" });
            Assert.AreEqual("refuse", r.Action);
            Assert.AreEqual("credit", r.Refusal);
            Assert.AreEqual("annoyed", r.Mood);
            string user = User(llm.Bodies[1]);
            StringAssert.Contains("you refuse: no credit and no tab, ever; chips on the bar first.", user);
            StringAssert.Contains("paid for drinks tonight: 60 chips (all paid, nothing owed)", user);
            StringAssert.DoesNotContain("spent at the bar", user);
            StringAssert.DoesNotContain("can't afford", user);
        }

        // ------------------------------------------------------------------ f. every refusal reason, end to end

        static BartenderService Service(FakeLlm llm, string dir)
        {
            var p = Repo.Persona();
            var rng = new GodotRng(5);
            var plan = new TierPlanner(Repo.Manifest()).Layout(Rung.Full, HardwareProbe.Fake("RTX:8000:8000"), null, 0, false, "test");
            return new BartenderService(plan, new BartenderBrain(llm, p, rng), new ScriptedBartender(p, rng), null, new FakeStt(), new FakeLips(), null, dir,
                new StageGovernor(null));
        }

        /// <summary>The brain's path: the model wants to pour THE GRANDMA every time, the game state says it can't be served;
        /// the service's reply is a refusal for that reason, nothing is ordered (BarMenu.Resolve -1: the server's TakeOrder
        /// orders nothing), and her line is the model's.</summary>
        [TestCase("chips", "The Grandma, please.", 20L, false, false)]
        [TestCase("cheat", "The Grandma, please.", 400L, true, false)]
        [TestCase("queued", "The Grandma, please.", 400L, false, true)]
        [TestCase("credit", "Put a Grandma on my tab, I'm good for it.", 400L, false, false)]
        public void EveryRefusalReasonThroughTheBrain(string why, string text, long chips, bool cheat, bool waiting)
        {
            using var d = new TempDir();
            var llm = new FakeLlm { Action = why == "credit" ? "refuse" : "pour\", \"drink\": \"grandma" };
            llm.Lines.Enqueue(Line("No more tonight, handsome. Ask me again when the stars agree.", "annoyed"));
            var svc = Service(llm, d.Path);
            var r = svc.TalkAsync(new TalkRequest { Player = "Vinny", Text = text, Voice = false,
                State = new BarState { Chips = chips, Cheat = cheat, Waiting = waiting, Tab = 60 } }).Result;
            Assert.AreEqual("refuse", r.Action, why);
            Assert.AreEqual(why, r.Refusal);
            Assert.AreEqual("", r.Drink, "nothing is ordered");
            Assert.AreEqual("", r.Fallback, "her own line");
            Assert.AreEqual(-1, BarMenu.Resolve(r.Heard, r.Action, r.Drink, ""), "the server orders nothing");
            bool provoked = BartenderBrain.Provoked(text) || why == "cheat";
            if (!provoked)
                Assert.That(r.Mood, Is.EqualTo("sultry").Or.EqualTo("smirk"), why + ": a polite no");
        }

        /// <summary>The server's path: the order she said she'd pour fails on the server (BarRules.Order) for each of its
        /// reasons; the service answers with that reason's scripted line (BarTalk then says it instead).</summary>
        [Test]
        public void EveryServerRefusalHasItsScriptedLine()
        {
            using var d = new TempDir();
            var svc = Service(new FakeLlm(), d.Path);
            int grandma = BarMenu.ById("grandma"), suds = BarMenu.ById("suds");
            var cases = new List<(string why, BarOrders o, int drink, long chips)>();
            var o1 = new BarOrders();
            cases.Add(("chips", o1, grandma, 20));
            var o3 = new BarOrders();
            o3.Cheats[1] = true;
            cases.Add(("cheat", o3, grandma, 400));
            var o4 = new BarOrders();
            o4.Queue.Add((1, suds));
            cases.Add(("queued", o4, grandma, 400));
            var p = Repo.Persona();
            foreach (var (why, o, drink, chips) in cases)
            {
                long? night = null;
                string got = BarRules.Order(o, 1, drink, false, chips, out long spent, ref night);
                Assert.AreEqual(why, got, "the server's order fails for " + why);
                Assert.AreEqual(0, spent);
                var r = svc.Refused(got, "The Grandma, please.");
                Assert.AreEqual("refuse", r.Action);
                Assert.AreEqual(why, r.Refusal);
                CollectionAssert.Contains(p.Scripted["refuse_" + why].Lines, r.Say, why);
            }
        }
    }
}
