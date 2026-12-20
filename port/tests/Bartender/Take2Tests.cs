// The PC's take-2 live session (2026-12-20, ~/Projects/smuckodome-shots/pc_run/lilith_take2/REPORT.md): her mood never
// left annoyed / amused / eyeroll, she brought up the tab in 10 of 15 lines, copied her own lines, said a mood word, named
// another drink than the one rung up, said nothing when an order was refused, and an off-menu whiskey sour became SUDS.
// Every test here uses the fake LLM and checks the prompts, the retries, the mood rule and the matcher.
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class Take2Tests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 3)
        {
            var llm = new FakeLlm();
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text, BarState s, string player = "Vinny") =>
            b.RespondAsync(player, text, s, CancellationToken.None).Result;

        /// <summary>The user message of a line call (the JSON body's second message).</summary>
        static string User(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 1, "content")!;

        // ------------------------------------------------------------------ 6. mood

        [Test]
        public void PoliteFirstOrderIsSultryNotAnnoyed()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Suds for the gentleman. Try to look less hopeful.", "annoyed"));
            var r = Say(b, "Evening. Can I get a Suds?", new BarState { Chips = 400 });
            Assert.AreEqual("sultry", r.Mood);
            StringAssert.Contains("Mood: sultry is your default", llm.Bodies[1]);
        }

        [TestCase("annoyed", "pour", "a suds please", false, "sultry")]
        [TestCase("eyeroll", "wipe_glass", "nice night", false, "sultry")]
        [TestCase("eyeroll", "wipe_glass", "nice night", true, "eyeroll")]   // (an occasional comic turn)
        [TestCase("bored", "pour", "a suds please", false, "sultry")]
        [TestCase("bored", "wipe_glass", "nice night", false, "bored")]
        [TestCase("amused", "wipe_glass", "I lost it all at blackjack", false, "amused")]
        [TestCase("sultry", "wipe_glass", "You're a lousy bartender", false, "annoyed")]       // insult
        [TestCase("sultry", "refuse", "put it on my tab", false, "annoyed")]                  // begging for credit
        [TestCase("sultry", "pour", "a suds, and give me a discount", false, "eyeroll")]      // haggling
        [TestCase("amused", "pour", "a suds, hurry up", false, "eyeroll")]                    // pushy
        [TestCase("annoyed", "pour", "a suds, hurry up", false, "annoyed")]
        [TestCase("bored", "refuse", "a grandma", false, "smirk")]                           // can't pay: not a snap
        [TestCase("annoyed", "none", "goodnight", false, "eyeroll")]
        [TestCase("bored", "none", "goodnight", false, "sultry")]
        public void MoodRule(string mood, string action, string text, bool comic, string want)
        {
            var moods = Repo.Persona().Moods;
            Assert.AreEqual(want, BartenderBrain.MoodFor(mood, action, text, moods, comic), mood + " / " + action + " / " + text);
        }

        [Test]
        public void ProvocationDetectors()
        {
            Assert.IsTrue(BartenderBrain.Provoked("how about a discount"));
            Assert.IsTrue(BartenderBrain.Provoked("hurry up, I'm thirsty"));
            Assert.IsTrue(BartenderBrain.Provoked("I'm not paying for that"));
            Assert.IsTrue(BartenderBrain.Provoked("put it on my tab"));
            Assert.IsTrue(BartenderBrain.Provoked("you're useless"));
            Assert.IsFalse(BartenderBrain.Provoked("Evening. Can I get a whiskey sour?"));
            Assert.IsFalse(BartenderBrain.Provoked("What's your name?"));
        }

        [Test]
        public void MoodsOfALongPoliteSessionAreMostlySultry()
        {
            // the model answers "annoyed" every time; ten polite lines: no snap in the first two, few after
            var (b, llm) = Make(11);
            llm.Action = "wipe_glass";
            string[] says = { "Quiet night.", "Nice music.", "What's your name?", "Busy tonight?", "I like the candles.",
                "Where are you from?", "Do you ever sleep?", "Cold out there.", "Good crowd.", "Love the neon." };
            string[] hers = { "Quiet suits me, darling.", "The band plays for tips, unlike you.", "Lilith. Don't wear it out.",
                "Busy enough to ignore you properly.", "They flatter everyone, sweetheart.", "Somewhere older than your excuses.",
                "Sleep is for mortals and losers.", "Then sit closer to the candles.", "A crowd of future regrets.", "It hums like you when you lose." };
            int sultry = 0;
            for (int i = 0; i < says.Length; i++)
            {
                Assert.AreEqual(says.Length, hers.Length);
                llm.Lines.Enqueue(Line(hers[i], "annoyed"));
                var r = Say(b, says[i], new BarState { Chips = 100 });
                if (i < 2)
                    Assert.AreEqual("sultry", r.Mood, "no comic snap in the first exchanges");
                if (r.Mood == "sultry")
                    sultry++;
            }
            Assert.GreaterOrEqual(sultry, 7);
        }

        // ------------------------------------------------------------------ 7. the tab

        [Test]
        public void TabOnlyWhenRelevant()
        {
            var (b, llm) = Make();
            llm.Action = "lean_in";
            llm.Lines.Enqueue(Line("Mm, flattery. Sweet of you to try."));
            Say(b, "You look stunning tonight.", new BarState { Chips = 100, Tab = 90 });
            StringAssert.DoesNotContain("paid for drinks", User(llm.Bodies[1]), "a compliment: no tab");
            // asking for credit: now it's relevant
            llm.Action = "refuse";
            llm.Lines.Enqueue(Line("Ninety chips spent and you want credit? No."));
            var r = Say(b, "Put the next one on my tab?", new BarState { Chips = 100, Tab = 90 });
            Assert.AreEqual("refuse", r.Action);
            Assert.AreEqual("credit", r.Refusal);
            StringAssert.Contains("paid for drinks tonight: 90 chips (all paid, nothing owed)", User(llm.Bodies[3]));
        }

        [Test]
        public void TabComesUpUnaskedAtMostOnceInAWhile()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("You've spent enough here to owe me a smile."));
            Assert.AreEqual(0, Say(b, "Nice music.", new BarState { Chips = 100, Tab = 30 }).Retries, "once is fine");
            llm.Lines.Enqueue(Line("Still running up that tab of yours, I see."));
            llm.Lines.Enqueue(Line("Mm. The candles like you more than I do."));
            var r = Say(b, "Busy tonight?", new BarState { Chips = 100, Tab = 30 });
            Assert.AreEqual("Mm. The candles like you more than I do.", r.Say);
            Assert.AreEqual(1, r.Retries);
            StringAssert.Contains("Not that (leave the tab out of it)", User(llm.Bodies[llm.Bodies.Count - 1]));
            Assert.IsTrue(LineText.MentionsTab("You still owe me ninety chips."));
            Assert.IsTrue(LineText.MentionsTab("three drinks behind on the debt"));
            Assert.IsFalse(LineText.MentionsTab("The table is cold tonight."));
        }

        // ------------------------------------------------------------------ 8. her own lines

        [Test]
        public void CopiesOfHerOwnLines()
        {
            var own = new List<string> { "A Swamp Juice, then. Drink it slowly.", "You count your losses like they're poetry, darling." };
            Assert.IsNotNull(LineText.CopiesOwn("A Swamp Juice, then. Drink it slowly.", own), "exact");
            Assert.IsNotNull(LineText.CopiesOwn("A swamp juice then, you still owe me.", own), "the same opener");
            Assert.IsNotNull(LineText.CopiesOwn("Sit down. You count your losses like they're poetry.", own), "five words in a row");
            Assert.IsNull(LineText.CopiesOwn("Swamp Juice for the poet. Sit.", own));
            Assert.IsNull(LineText.CopiesOwn("", own));
        }

        [Test]
        public void ExactRepeatAndOpenerRepeatAreRetried()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("A Swamp Juice, then. You'll never learn."));
            Assert.AreEqual(0, Say(b, "Give me a Swamp Juice.", new BarState { Chips = 400 }).Retries);
            llm.Lines.Enqueue(Line("A Swamp Juice, then. Try not to drown in it."));    // (her opener again)
            llm.Lines.Enqueue(Line("A Swamp Juice, then. You'll never learn."));           // (word for word)
            llm.Lines.Enqueue(Line("Swamp Juice twice. Bold, or just lonely?"));
            var r = Say(b, "Surprise me.", new BarState { Chips = 400 });
            Assert.AreEqual("Swamp Juice twice. Bold, or just lonely?", r.Say);
            Assert.AreEqual(2, r.Retries);
            StringAssert.Contains("Not that (you said that already): 'A Swamp Juice, then. Try not to drown in it.'", User(llm.Bodies[4]));
        }

        [Test]
        public void EveryTryCopyingHerselfFallsBackToAScriptedLine()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Counting your losses like they're poetry."));
            Say(b, "Rough night.", new BarState { Chips = 100 });
            llm.LastLine = Line("Counting your losses like they're poetry.");
            var r = Say(b, "Rough night, again.", new BarState { Chips = 100 });
            Assert.AreEqual("repeats", r.Fallback);
            CollectionAssert.Contains(Repo.Persona().Scripted["wipe_glass"].Lines, r.Say);
        }

        // ------------------------------------------------------------------ 9. mood words

        [Test]
        public void MoodWordsAreStrippedOrRetried()
        {
            var moods = Repo.Persona().Moods;
            Assert.AreEqual("You're still here.", LineText.StripMoodLabel("Amused? You're still here.", moods));
            Assert.AreEqual("You're still here.", LineText.StripMoodLabel("(sultry) You're still here.", moods));
            Assert.AreEqual("You're still here.", LineText.StripMoodLabel("Mood: smirk. You're still here.", moods));
            Assert.AreEqual("Sit. You're still here.", LineText.StripMoodLabel("Sit. [eyeroll] You're still here.", moods));
            Assert.IsTrue(LineText.NamesMood("You don't look amused.", moods));
            Assert.IsTrue(LineText.NamesMood("Cue the eye roll.", moods));
            Assert.IsFalse(LineText.NamesMood("Don't bore me, darling.", moods));

            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Amused? You're losing, darling.", "amused"));
            var r = Say(b, "I lost again.", new BarState { Chips = 100 });
            Assert.AreEqual("You're losing, darling.", r.Say, "a leading label is stripped, no retry");
            Assert.AreEqual(0, r.Retries);
            llm.Lines.Enqueue(Line("I'm terribly amused by your luck."));
            llm.Lines.Enqueue(Line("Your luck is a rumour, sweetheart."));
            var r2 = Say(b, "Lost again, can you believe it?", new BarState { Chips = 100 });
            Assert.AreEqual("Your luck is a rumour, sweetheart.", r2.Say);
            StringAssert.Contains("Not that (never say a mood word)", User(llm.Bodies[llm.Bodies.Count - 1]));
        }

        // ------------------------------------------------------------------ 10. the drink she names is the one rung up

        [Test]
        public void WordsDecideTheDrinkAndTheLineIsToldIt()
        {
            // "something sad" by voice: the matcher says MOON MILK; her brain's drink call said swamp. The words win, and her
            // line is told Moon Milk.
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"swamp";
            llm.Lines.Enqueue(Line("A Swamp Juice, then."));
            llm.Lines.Enqueue(Line("Moon Milk, for the sad ones. Sip it."));
            var r = Say(b, "Make me something sad.", new BarState { Chips = 400 });
            Assert.AreEqual("moon", r.Drink);
            Assert.AreEqual("Moon Milk, for the sad ones. Sip it.", r.Say);
            Assert.AreEqual(1, r.Retries);
            StringAssert.Contains("What you do: you pour them Moon Milk. Say its name, Moon Milk, anywhere in the line, and no other drink, with a remark of your own (not its price).", User(llm.Bodies[1]));
            StringAssert.Contains("Not that (you pour Moon Milk, not Swamp Juice)", User(llm.Bodies[2]));
        }

        [Test]
        public void AnOffMenuDrinkInHerLineIsRetriedThenFixed()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.LastLine = Line("Strongest? I pour bourbon.");
            var r = Say(b, "What's the strongest thing you pour?", new BarState { Chips = 400 });
            Assert.AreEqual("grandma", r.Drink);
            Assert.AreEqual(BartenderBrain.MaxTries + 1, llm.Bodies.Count);
            StringAssert.Contains("Not that (you pour the Grandma, not bourbon)", User(llm.Bodies[2]));
            Assert.AreEqual("Strongest? I pour the Grandma.", r.Say, "the last try is fixed");
            Assert.AreEqual("A Moon Milk, then.", LineText.FixDrink("A Swamp Juice, then.", BarMenu.ById("moon")));
            Assert.AreEqual("Suds. Drink up.", LineText.FixDrink("Drink up.", BarMenu.ById("suds")));
            Assert.AreEqual("One Pacifico, cold.", LineText.FixDrink("One Pacifico, cold.", BarMenu.ById("pacifico")));
        }

        [Test]
        public void HerLineMustNameTheDrink()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("There. Try not to spill it."));
            llm.Lines.Enqueue(Line("Bubbly, for a man with nothing to celebrate."));
            var r = Say(b, "Champagne, please.", new BarState { Chips = 400 });
            Assert.AreEqual("bubbly", r.Drink);
            Assert.AreEqual(1, r.Retries);
            StringAssert.Contains("Not that (name the Bubbly)", User(llm.Bodies[2]));
        }

        // ------------------------------------------------------------------ 11. refusals are decided up front and spoken

        [TestCase(12, false, false, false, "Make me something sad.", "chips", "they asked for \"something sad\", and they can't afford anything like that (they have 12 chips)")]
        [TestCase(400, true, false, false, "A Suds please", "cut", "cut them off the booze")]
        [TestCase(400, false, true, false, "The Grandma", "cheat", "no Grandma for cheats")]
        [TestCase(400, false, false, true, "A Suds please", "queued", "their last order is still coming")]
        public void OrdersThatCantBeServedAreRefusedBeforeHerLine(long chips, bool cut, bool cheat, bool waiting, string text, string why, string does)
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Not tonight, darling."));
            var r = Say(b, text, new BarState { Chips = chips, CutOff = cut, Cheat = cheat, Waiting = waiting, Tab = 60 });
            Assert.AreEqual("refuse", r.Action);
            Assert.AreEqual(why, r.Refusal);
            Assert.AreEqual("", r.Drink, "nothing is ordered");
            StringAssert.Contains(does, User(llm.Bodies[1]));
            Assert.AreEqual(why == "chips", User(llm.Bodies[1]).Contains("paid for drinks tonight: 60 chips"), "the tab only when they can't pay");
            Assert.AreEqual(-1, BarMenu.Resolve(text, r.Action, r.Drink, ""));
        }

        [Test]
        public void RefusalReasonsMatchTheServersOrder()
        {
            int suds = BarMenu.ById("suds"), grandma = BarMenu.ById("grandma"), water = BarMenu.ById("water");
            Assert.AreEqual("", BarRules.Refusal(suds, 10, false, false, false));
            Assert.AreEqual("chips", BarRules.Refusal(suds, 9, false, false, false));
            Assert.AreEqual("", BarRules.Refusal(suds, -1, false, false, false), "unknown chips are not checked");
            Assert.AreEqual("cut", BarRules.Refusal(suds, 100, true, false, false));
            Assert.AreEqual("", BarRules.Refusal(water, 0, true, false, false), "water while cut off");
            Assert.AreEqual("cheat", BarRules.Refusal(grandma, 100, false, true, false));
            Assert.AreEqual("queued", BarRules.Refusal(suds, 100, false, false, true));
            // the server's Order says the same
            var o = new BarOrders();
            long? night = null;
            Assert.AreEqual("chips", BarRules.Order(o, 1, suds, false, 9, out _, ref night));
            Assert.AreEqual("", BarRules.Order(o, 1, suds, false, 10, out long spent, ref night));
            Assert.AreEqual(10, spent);
            Assert.AreEqual("queued", BarRules.Order(o, 1, water, false, 0, out _, ref night));
        }

        [Test]
        public void ScriptedRefusalsHaveALineForEveryReason()
        {
            var p = Repo.Persona();
            var s = new ScriptedBartender(p, new GodotRng(5));
            foreach (var why in new[] { "chips", "cut", "cheat", "queued", "credit" })
            {
                var r = s.ForRefusal(why, "t");
                Assert.AreEqual("refuse", r.Action);
                Assert.AreEqual(why, r.Refusal);
                CollectionAssert.Contains(p.Scripted["refuse_" + why].Lines, r.Say, why);
                CollectionAssert.Contains(ScriptedBartender.AllLines(p), r.Say, "pre-rendered: voiced with the AI off");
            }
            CollectionAssert.Contains(p.Scripted["refuse"].Lines, s.ForRefusal("?", "t").Say, "an unknown reason: the plain set");
            // AI off: a drink they can't pay for is refused with the reason's lines
            var off = s.Reply("one moon milk", new BarState { Chips = 12 }, "no llm");
            Assert.AreEqual("refuse", off.Action);
            Assert.AreEqual("chips", off.Refusal);
            CollectionAssert.Contains(p.Scripted["refuse_chips"].Lines, off.Say);
        }

        [Test]
        public void TheServiceSpeaksAFailedOrder()
        {
            using var d = new TempDir();
            var plan = new BartenderPlan { Tier = Tier.Off, Rung = Rung.Off };
            var svc = new BartenderService(plan, null, new ScriptedBartender(Repo.Persona(), new GodotRng(1)), null, null, null, null, d.Path);
            var r = svc.Refused("chips", "something sad");
            Assert.AreEqual("refuse", r.Action);
            Assert.AreEqual("chips", r.Refusal);
            CollectionAssert.Contains(Repo.Persona().Scripted["refuse_chips"].Lines, r.Say);
            Assert.AreNotEqual("", r.Say);
        }

        // ------------------------------------------------------------------ 12. off-menu asks order nothing

        [Test]
        public void WhiskeySourOrdersNothingWhateverTheBrainSays()
        {
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"suds";
            llm.Lines.Enqueue(Line("We don't do sours here, darling. Read the board."));
            var r = Say(b, "Evening. Can I get a whiskey sour?", new BarState { Chips = 400 });
            Assert.AreEqual("ask_menu", r.Action);
            Assert.AreEqual("", r.Drink);
            StringAssert.Contains("you don't pour whiskey sour here", User(llm.Bodies[1]));
            Assert.AreEqual(-1, BarMenu.Resolve("Evening. Can I get a whiskey sour?", "pour", "suds", ""));
            Assert.AreEqual((-1, "ask_menu"), BarMenu.Decide("a whiskey sour", "pour", "suds", ""));
            // a flirt that mentions wine isn't an order
            Assert.AreEqual((-1, "lean_in"), BarMenu.Decide("you're finer than wine", "lean_in", "", ""));
        }

        [TestCase("I'll take a shot at blackjack")]
        [TestCase("give it a shot")]
        [TestCase("I'm in a pickle")]
        [TestCase("I'm over the moon")]
        [TestCase("big shot over there")]
        [TestCase("a ticket out of here")]
        [TestCase("scratch that")]
        [TestCase("a whiskey sour")]
        public void IdiomsAndOffMenuDrinksNameNoMenuDrink(string text) => Assert.AreEqual(-1, BarMenu.Match(text), text);

        [Test]
        public void DecideAndNamedIn()
        {
            Assert.AreEqual((BarMenu.ById("moon"), "pour"), BarMenu.Decide("something sad", "pour", "swamp", ""), "the words first");
            Assert.AreEqual((BarMenu.ById("swamp"), "pour"), BarMenu.Decide("whatever you like", "pour", "swamp", ""), "then her brain's drink");
            Assert.AreEqual((BarMenu.ById("suds"), "slide_drink"), BarMenu.Decide("same again", "slide_drink", "", "suds"));
            Assert.AreEqual((-1, "ask_menu"), BarMenu.Decide("pour me something", "pour", "", ""), "pouring nothing: the board");
            Assert.AreEqual((BarMenu.ById("suds"), "pour"), BarMenu.Decide("a suds", "wipe_glass", "", ""));
            Assert.AreEqual((BarMenu.ById("suds"), "refuse"), BarMenu.Decide("a suds on my tab", "refuse", "", ""));
            Assert.AreEqual((-1, "none"), BarMenu.Decide("a suds, bye", "none", "suds", ""));
            CollectionAssert.AreEqual(new[] { BarMenu.ById("pacifico") }, BarMenu.NamedIn("A bottle of beer, cold."));
            CollectionAssert.AreEqual(new[] { BarMenu.ById("suds") }, BarMenu.NamedIn("Your choice, darling. Suds it is."));
            CollectionAssert.AreEqual(new int[0], BarMenu.NamedIn("The strongest thing I have is patience."));
            Assert.AreEqual("bourbon", BarMenu.OffMenuIn("I pour bourbon."));
            Assert.AreEqual("", BarMenu.OffMenuIn("Don't give me that sour face."));
            Assert.AreEqual("the Grandma", BarMenu.Spoken(BarMenu.ById("grandma")));
            Assert.AreEqual("Swamp Juice", BarMenu.Spoken(BarMenu.ById("swamp")));
        }

        // ------------------------------------------------------------------ 13. prompt length

        [Test]
        public void LinePromptStaysShortOverASession()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            string[] hers = { "Quiet suits me, darling.", "The band plays for tips, unlike you.", "Lilith. Don't wear it out.",
                "Busy enough to ignore you properly.", "They flatter everyone, sweetheart.", "Somewhere older than your excuses.",
                "Sleep is for mortals and losers.", "Then sit closer to the candles." };
            int third = 0;
            for (int i = 0; i < 8; i++)
            {
                llm.Lines.Enqueue(Line(hers[i]));
                Say(b, "Small talk number " + i + ", nothing more.", new BarState { Chips = 100, Tab = 90 });
                int len = User(llm.Bodies[llm.Bodies.Count - 1]).Length;
                if (i == 3)
                    third = len;
                else if (i > 3)
                    Assert.Less(len, third + 60, "history is bounded: 3 turns, her last line only");
            }
            string last = User(llm.Bodies[llm.Bodies.Count - 1]);
            StringAssert.DoesNotContain("paid for drinks", last, "small talk: no tab");
            StringAssert.DoesNotContain("Busy enough", last, "older lines of hers are not in the prompt");
        }
    }
}
