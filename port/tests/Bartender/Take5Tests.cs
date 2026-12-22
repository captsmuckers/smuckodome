// The PC's take-5 live session (2026-12-20, ~/Projects/smuckodome-shots/pc_run/lilith_take5/REPORT.md, 20 lines): no
// concessions and faster (typed median 1.48 s), but 6 lines invented a past ("You always ask for the same thing" on his first
// order, "You said that last week too", "just like last time", "You said you'd never tip again", "three hours overdue", "You
// still can't remember your own name"), stale drinks ("make me something sad" -> "Moon Milk, then." after an earlier Moon Milk
// refusal; "Just a Suds, then." -> "The hot sauce shot again."), garbled lines ("So you that shot.", "Poor, you still..."), a
// goodbye that wasn't one ("Stay awhile."), repeats ("darling" x4, "still" x5, "You said..." opening 2 of 3 comebacks, every
// pour opening with the drink) and a quit during the pre-render's lip sync that hung the client. Every test uses fakes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class Take5Tests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 5)
        {
            var llm = new FakeLlm();
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text, BarState s, string player = "Vinny") =>
            b.RespondAsync(player, text, s, CancellationToken.None).Result;

        static string Sys(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 0, "content")!;
        static string User(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 1, "content")!;
        static double Temp(string body) => GdVar.Float(((GdDict<string, object?>)GdJson.Parse(body)!).Get("temperature", 0.0));

        static int D(string id) => BarMenu.ById(id);

        // ------------------------------------------------------------------ 1. invented history

        static TonightFacts First(string now, int drink = -1) => new TonightFacts { Now = now, Drink = drink };

        [Test]
        public void InventedPastsAreCaught()
        {
            // the six take-5 lines, with what was true when she said them
            Assert.IsNotNull(LineText.HistoryClaim("Pacifico. You always ask for the same thing.", First("Could I please have a Pacifico?", D("pacifico"))));
            Assert.IsNotNull(LineText.HistoryClaim("You said that last week too, right before you begged me for a smile.",
                new TonightFacts { Turns = 5, Now = "You're a lousy bartender and this place stinks.", Heard = { "Give me The Grandma." } }));
            Assert.IsNotNull(LineText.HistoryClaim("Hot Sauce Shot. You'll burn your tongue, just like last time.",
                new TonightFacts { Turns = 8, Now = "Hot Sauce Shot, please.", Drink = D("hot"), Asked = { D("pacifico"), D("grandma"), D("suds") } }));
            Assert.IsNotNull(LineText.HistoryClaim("You said you'd never tip again after that last shot. So why are you still here?",
                new TonightFacts { Turns = 10, Now = "Nobody asked for your attitude. Just pour, you useless witch.", Heard = { "Hot Sauce Shot, please." } }));
            Assert.IsNotNull(LineText.HistoryClaim("Suds. You're already three hours overdue.",
                new TonightFacts { Turns = 4, Now = "And a Suds while I wait.", Drink = D("suds") }));
            Assert.IsNotNull(LineText.HistoryClaim("The Grandma. You still can't remember your own name, can you?",
                new TonightFacts { Turns = 3, Now = "Give me The Grandma.", Drink = D("grandma"), Heard = { "Good evening. Could I please have a Pacifico?" } }));
        }

        [Test]
        public void ClaimsTheFactsSupportStand()
        {
            var broke = new TonightFacts { Turns = 10, Now = "Make me something sad.", Refusals = { "chips" }, Refusal = "chips", Asked = { D("moon") } };
            Assert.IsNull(LineText.HistoryClaim("You're still broke, darling.", broke), "a broke refusal happened earlier");
            Assert.IsNotNull(LineText.HistoryClaim("You're still broke, darling.", broke with { Refusals = new List<string>() }));
            var again = new TonightFacts { Turns = 6, Now = "The Grandma again, please.", Drink = D("grandma"), Asked = { D("grandma") } };
            Assert.IsNull(LineText.HistoryClaim("The Grandma again? Bold.", again), "he really ordered it before");
            Assert.IsNull(LineText.HistoryClaim("The Grandma, just like last time.", again));
            Assert.IsNotNull(LineText.HistoryClaim("The Grandma, just like last time.", again with { Asked = new List<int>() }));
            Assert.IsNull(LineText.HistoryClaim("Says the man who still thinks I serve dishwater.",
                new TonightFacts { Turns = 14, Now = "You're slow, you're rude, and your drinks taste like dishwater." }), "his own words");
            Assert.IsNull(LineText.HistoryClaim("So why are you still here?", new TonightFacts { Turns = 10 }));
            Assert.IsNull(LineText.HistoryClaim("You said lousy. Say it slower.", new TonightFacts { Turns = 5, Now = "You're a lousy bartender." }), "his quote");
            Assert.IsNull(LineText.HistoryClaim("Water. Always a good choice when you're not ready to commit.", First("A water.", D("water"))),
                "a general 'always', not his habit");
            Assert.IsNull(LineText.HistoryClaim("They've stared into the void, and still found a way to miss the point.", First("Gorgeous eyes?")),
                "'still' as 'even so'");
            Assert.IsNotNull(LineText.HistoryClaim("Back again? Sit.", new TonightFacts { Turns = 3, Now = "Hi." }));
            Assert.IsNull(LineText.HistoryClaim("Back again? Sit.", new TonightFacts { Turns = 3, Now = "Hi.", LeftBefore = true }));
        }

        [Test]
        public void AClaimIsCutInPlaceWhenTheRestStands()
        {
            Assert.AreEqual("Hot Sauce Shot. You'll burn your tongue.", LineText.StripAt("Hot Sauce Shot. You'll burn your tongue, just like last time.", 48));
            Assert.AreEqual("So why are you still here?",
                LineText.StripAt("You said you'd never tip again after that last shot. So why are you still here?", 0));
            Assert.IsNull(LineText.StripAt("Pacifico. You always ask for the same thing.", 10), "\"Pacifico.\" alone is too short: retried");
            Assert.AreEqual("Pacifico, cold and honest.", LineText.StripAt("Pacifico, cold and honest, like always.", 27));

            // in the brain: fixed in place, no retry
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Hot Sauce Shot. You'll burn your tongue, just like last time."));
            var r = Say(b, "Hot Sauce Shot, please.", new BarState { Chips = 30 });
            Assert.AreEqual("Hot Sauce Shot. You'll burn your tongue.", r.Say);
            Assert.AreEqual(0, r.Retries);
            CollectionAssert.AreEqual(new[] { "history: last time" }, r.Fixed);
        }

        [Test]
        public void AnInventedPastThatCantBeCutIsRetried()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Pacifico. You always ask for the same thing."));
            llm.Lines.Enqueue(Line("A Pacifico for the gentleman with impeccably cheap taste."));
            var r = Say(b, "Good evening. Could I please have a Pacifico?", new BarState { Chips = 100 });
            Assert.AreEqual("A Pacifico for the one with impeccably cheap taste.", r.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.HistoryWhy }, r.RetryWhy);

            // every try invents one: never kept, a scripted line instead
            var (b2, llm2) = Make();
            llm2.Action = "wipe_glass";
            llm2.LastLine = Line("You said that last week too, darling.");
            var r2 = Say(b2, "Rough night at the tables.", new BarState { Chips = 100 });
            Assert.AreEqual("repeats", r2.Fallback);
            CollectionAssert.Contains(Repo.Persona().Scripted["wipe_glass"].Lines, r2.Say);
        }

        [Test]
        public void SheIsToldOnlyTonightsFacts()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Pacifico, cold and honest, unlike you."));
            Say(b, "Could I please have a Pacifico?", new BarState { Chips = 100 });
            StringAssert.Contains(Prompts.FactsRule, Sys(llm.Bodies[1]), "the rule is in the (cached) system prompt");
            StringAssert.Contains("Tonight: this is the first thing they've said to you.", User(llm.Bodies[1]));

            llm.Lines.Enqueue(Line("Pacifico again. Predictable, and I adore predictable."));
            Say(b, "Another Pacifico.", new BarState { Chips = 90, LastOrder = "pacifico", Tab = 10 });
            string user = User(llm.Bodies[3]);
            StringAssert.Contains("Tonight: 1 exchange, 1 served; spent 10 chips here, all paid; ordered Pacifico earlier tonight too.", user);

            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Lousy? Two Pacificos in and that's your best line?", "annoyed"));
            Say(b, "You're a lousy bartender.", new BarState { Chips = 80, LastOrder = "pacifico", Tab = 20, Buzz = "TIPSY" });
            user = User(llm.Bodies[5]);
            StringAssert.Contains("how drunk: tipsy", user);
            StringAssert.Contains("built on what they really said or did tonight", user);

            // the liked lines that claim a past aren't shown as examples (they stay in the repeat pool)
            var pool = b.ExamplePool();
            Assert.IsFalse(pool.Any(l => l.Contains("last time") || l.StartsWith("Back again") || l.StartsWith("You said")), string.Join("\n", pool));
            Assert.Greater(pool.Count, 8);
        }

        [Test]
        public void TheComebackShapesDontInventAPast()
        {
            foreach (var shape in BartenderBrain.ComebackShapes)
                Assert.IsNull(LineText.HistoryClaim(shape, new TonightFacts { Turns = 3, Now = "You're a lousy bartender." }), shape);
        }

        // ------------------------------------------------------------------ 2. only this exchange's drink

        [Test]
        public void JustASudsDoesntSeeHisLastOrder()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Hot Sauce Shot, for a man who likes his regrets warm."));
            Say(b, "Hot Sauce Shot, please.", new BarState { Chips = 30, LastOrder = "suds" });
            llm.Action = "refuse";
            llm.Lines.Enqueue(Line("Hot sauce, five chips, and you think you're a big spender.", "smirk"));
            llm.Lines.Enqueue(Line("Suds costs ten, and you have five. Count slower.", "smirk"));
            var r = Say(b, "Just a Suds, then.", new BarState { Chips = 5, LastOrder = "hot" });
            string user = User(llm.Bodies[3]);
            StringAssert.DoesNotContain("last order", user, "his last order isn't this exchange's drink");
            StringAssert.DoesNotContain("Hot Sauce", user);
            StringAssert.DoesNotContain("[earlier]", user, "a new order needs nothing earlier (2026-12-22)");
            StringAssert.Contains("can't afford Suds (10 chips; they have 5)", user);
            Assert.AreEqual("Suds costs ten, and you have five. Count slower.", r.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.OtherDrinkWhy }, r.RetryWhy);
        }

        [Test]
        public void AnotherDrinkIsCutInPlaceWhenTheRestStands()
        {
            var (b, llm) = Make();
            llm.Action = "refuse";
            llm.Lines.Enqueue(Line("Hot sauce for the brave. Poor, you can't afford the foam.", "smirk"));
            var r = Say(b, "Just a Suds, then.", new BarState { Chips = 5, LastOrder = "hot" });
            Assert.AreEqual("Poor thing, you can't afford the foam.", r.Say);
            Assert.AreEqual(0, r.Retries);
            CollectionAssert.AreEqual(new[] { "adjective", "drink: Hot Sauce Shot" }, r.Fixed);
        }

        [Test]
        public void MakeMeSomethingSadWhileBrokeDoesntNameMoonMilk()
        {
            var (b, llm) = Make();
            llm.Action = "refuse";
            llm.Lines.Enqueue(Line("Moon Milk? Pretty please won't pour it.", "smirk"));
            Say(b, "Could I please have a Moon Milk? Pretty please.", new BarState { Chips = 5, LastOrder = "hot" });
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Witch is a promotion from what you've been called.", "annoyed"));
            Say(b, "Nobody asked for your attitude. Just pour, you useless witch.", new BarState { Chips = 5, LastOrder = "hot" });
            llm.Action = "refuse";
            llm.Lines.Enqueue(Line("Moon Milk, then. You're broke, Vinny.", "eyeroll"));
            var r = Say(b, "I just lost everything at Roulette. Make me something sad.", new BarState { Chips = 5, LastOrder = "hot" });
            string user = User(llm.Bodies[5]);
            StringAssert.DoesNotContain("Moon Milk", user, "the drink she'd have picked isn't named in a refusal, and old turns are masked");
            StringAssert.Contains("they asked for \"something sad\", and they can't afford anything like that (they have 5 chips)", user);
            Assert.AreEqual("refuse", r.Action);
            Assert.AreEqual("You're broke, Vinny.", r.Say, "Moon Milk's sentence cut in place");
            CollectionAssert.AreEqual(new[] { "drink: Moon Milk" }, r.Fixed);
            Assert.AreEqual(0, r.Retries);
            Assert.AreNotEqual("annoyed", r.Mood);
            Assert.AreNotEqual("eyeroll", r.Mood);
        }

        [TestCase("I just lost everything at Roulette. Make me something sad.", false)]
        [TestCase("Make me a Suds.", false)]
        [TestCase("Don't make me ask twice.", true)]
        [TestCase("Hurry up and pour.", true)]
        public void MakeMeSomethingIsARequest(string text, bool pushy) => Assert.AreEqual(pushy, ScriptedBartender.Pushy(text), text);

        [Test]
        public void HisQuestionAboutHisOrderMayNameIt()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Hot Sauce Shot. I remember everything you regret.", "bored"));
            var r = Say(b, "Do you even remember what I ordered?", new BarState { Chips = 5, LastOrder = "hot" });
            StringAssert.Contains("last order: hot", User(llm.Bodies[1]));
            Assert.AreEqual(0, r.Retries);
        }

        // ------------------------------------------------------------------ 3. garbled lines

        [TestCase("So you that shot. How delicate of you to notice.", true)]
        [TestCase("Poor, you still can't taste the bitterness of your own pride.", true)]
        [TestCase("Drink it slowly, like the.", true)]
        [TestCase("Your eyes, your luck and your chips, all of them on the floor of this casino tonight.", true)]
        [TestCase("So you liked that shot. How delicate of you to notice.", false)]
        [TestCase("Strongest, most expensive.", false)]
        [TestCase("Moon Milk, for the sad ones. Sip it.", false)]
        [TestCase("What are you waiting for?", false)]
        [TestCase("Swamp Juice twice. Bold, or just lonely?", false)]
        public void Garbled(string say, bool bad) => Assert.AreEqual(bad, LineText.Garbled(say) != null, say);

        [Test]
        public void HerOwnLinesAreWellFormed()
        {
            var p = Repo.Persona();
            foreach (var l in p.LikedLines.Concat(ScriptedBartender.AllLines(p)).Concat(BartenderBrain.ComebackShapes))
                Assert.IsNull(LineText.Garbled(l), l);
        }

        [Test]
        public void AGarbledLineIsRetriedAtALowerTemperature()
        {
            var (b, llm) = Make();
            llm.Action = "lean_in";
            llm.Lines.Enqueue(Line("So you that shot. How delicate of you to notice."));
            llm.Lines.Enqueue(Line("So you liked that shot. How delicate of you to notice."));
            var r = Say(b, "Okay, that last drink was incredible. You're kind of amazing.", new BarState { Chips = 5 });
            Assert.AreEqual("So you liked that shot. How delicate of you to notice.", r.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.GarbledWhy }, r.RetryWhy);
            Assert.AreEqual(BartenderBrain.LineTemperatureMax, Temp(llm.Bodies[1]));
            Assert.AreEqual("Poor thing, you can't taste it.", LineText.MendAdjective("Poor, you can't taste it."));
        }

        // ------------------------------------------------------------------ 4. goodbye

        [TestCase("Stay awhile. The moon's just rising.", false)]
        [TestCase("Goodnight, gorgeous. Dream of me and your empty pockets.", true)]
        [TestCase("Off you go, then. The door remembers you.", true)]
        [TestCase("See you tomorrow, if the tables let you.", true)]
        public void Farewells(string say, bool bye) => Assert.AreEqual(bye, LineText.Farewell(say), say);

        [Test]
        public void AGoodbyeMustSayFarewellScriptedLast()
        {
            var (b, llm) = Make();
            llm.Action = "none";
            llm.Lines.Enqueue(Line("Stay awhile. The moon's just rising."));
            llm.Lines.Enqueue(Line("Goodnight, gorgeous. Dream of me and your empty pockets."));
            var r = Say(b, "Alright, I'm out. Goodnight, gorgeous.", new BarState { Chips = 5 });
            Assert.AreEqual("Goodnight, gorgeous. Dream of me and your empty pockets.", r.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.FarewellWhy }, r.RetryWhy);
            StringAssert.Contains("say goodnight, a sultry send-off that lets them go (don't ask them to stay)", User(llm.Bodies[1]));

            var (b2, llm2) = Make();
            llm2.Action = "none";
            llm2.LastLine = Line("Stay awhile. The moon's just rising.");
            var r2 = Say(b2, "Alright, I'm out. Goodnight, gorgeous.", new BarState { Chips = 5 });
            Assert.AreEqual("repeats", r2.Fallback);
            CollectionAssert.Contains(Repo.Persona().Scripted["none"].Lines, r2.Say, "the scripted goodbye, last");

            // a bad action that falls back to "none" isn't a goodbye: no farewell needed
            var (b3, llm3) = Make();
            llm3.Action = "dance";
            llm3.Lines.Enqueue(Line("No, not tonight, darling."));
            Assert.AreEqual(0, Say(b3, "hi", new BarState()).Retries);
        }

        // ------------------------------------------------------------------ 5. repeats

        [Test]
        public void EachPetNameOnceInEightLines()
        {
            var own = new List<string> { "Chips on the bar, darling. No tabs.", "Fine.", "Mm.", "Sit.", "Stay.", "Go on.", "Well." };
            Assert.AreEqual("darling", LineText.StalePet("The Grandma requires 50 chips, darling.", own));
            own.Add("Next.");
            Assert.IsNull(LineText.StalePet("The Grandma requires 50 chips, darling.", own), "eight lines on");
            Assert.AreEqual(8, LineText.PetWindow);
        }

        [Test]
        public void StillAgainAlwaysOnceInFourLines()
        {
            var own = new List<string> { "So why are you still here?", "Fine.", "Sit." };
            Assert.AreEqual("still", LineText.OverusedIn("You're still broke, Vinny.", own));
            Assert.AreEqual("You're broke, Vinny.", LineText.StripWord("You're still broke, Vinny.", "still"));
            Assert.AreEqual("A good choice when you're not ready to commit.", LineText.StripWord("Always a good choice when you're not ready to commit.", "always"));
            own.Add("Next.");
            Assert.IsNull(LineText.OverusedIn("You're still broke, Vinny.", own), "four lines on");

            // in the brain: dropped in place, no retry
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("The tables were cruel to you, then."));
            Say(b, "Rough night.", new BarState { Chips = 50 });
            llm.Lines.Enqueue(Line("So why are you still here?"));
            Assert.AreEqual("So why are you still here?", Say(b, "I'm staying put.", new BarState { Chips = 50 }).Say, "a true 'still'");
            llm.Lines.Enqueue(Line("And you're still talking. Fascinating."));
            var r = Say(b, "Rough night at the tables, honestly.", new BarState { Chips = 50 });
            Assert.AreEqual("And you're talking. Fascinating.", r.Say);
            Assert.AreEqual(0, r.Retries);
            CollectionAssert.AreEqual(new[] { "word: still" }, r.Fixed);
        }

        [Test]
        public void ComebacksDontOpenTheSameWay()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Says the man who tips in loose change.", "annoyed"));
            Say(b, "You're a lousy bartender.", new BarState { Chips = 50 });
            for (int i = 0; i < 4; i++)
            {
                llm.Lines.Enqueue(Line("Filler line number " + i + " with words.", "bored"));
                Say(b, "talk " + i, new BarState { Chips = 50 });
            }
            llm.Lines.Enqueue(Line("Says the man who smells of the floor.", "annoyed"));
            llm.Lines.Enqueue(Line("Useless? I've kept you upright for an hour.", "annoyed"));
            var r = Say(b, "Just pour, you useless witch.", new BarState { Chips = 50 });
            // (take 6: the repeated comeback opener is freshened in place instead of retried)
            Assert.AreEqual("This from the one who smells of the floor.", r.Say);
            Assert.IsEmpty(r.RetryWhy, "five lines apart, both comebacks: fixed in place, no retry");
            CollectionAssert.Contains(r.Fixed, "opener");
        }

        [Test]
        public void ThreePoursInARowOpeningWithTheDrinkAreATemplate()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Pacifico, cold and honest, unlike you."));
            Say(b, "A Pacifico.", new BarState { Chips = 400 });
            llm.Lines.Enqueue(Line("Suds. Foam suits that face."));
            Say(b, "A Suds.", new BarState { Chips = 400 });
            llm.Lines.Enqueue(Line("Water. Hydration, how daring."));
            llm.Lines.Enqueue(Line("Hydration, how daring. Your Water, sir."));
            var r = Say(b, "A water.", new BarState { Chips = 400 });
            Assert.AreEqual("Hydration, how daring. Your Water.", r.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.PourOpenerWhy }, r.RetryWhy);
            StringAssert.Contains("Say its name, Water, anywhere in the line", User(llm.Bodies[5]));
        }

        // ------------------------------------------------------------------ 6. a quit during the pre-render's lip sync

        /// <summary>Rhubarb that takes forever (the take-5 hang): blocks until the token fires, then "is killed".</summary>
        sealed class SlowRhubarb : IProcessRunner
        {
            public readonly ManualResetEventSlim Entered = new ManualResetEventSlim();
            public bool Killed;
            public string? Dialog;
            public bool DialogExisted;
            public ProcResult Run(string exe, IReadOnlyList<string> args, int timeoutMs, CancellationToken ct = default)
            {
                int d = args.ToList().IndexOf("-d");
                Dialog = d >= 0 ? args[d + 1] : null;
                DialogExisted = Dialog != null && File.Exists(Dialog);
                Entered.Set();
                if (ct.WaitHandle.WaitOne(timeoutMs))
                {
                    Killed = true;
                    throw new OperationCanceledException(ct);
                }
                return new ProcResult(-2, "", "timeout");
            }
        }

        [Test]
        public void RhubarbIsKilledOnCancelAndItsDialogFileRemoved()
        {
            using var d = new TempDir();
            string wav = Path.Combine(d.Path, "x.wav");
            File.WriteAllBytes(wav, new byte[10]);
            var slow = new SlowRhubarb();
            using var cts = new CancellationTokenSource();
            var r = new Rhubarb(slow, "rhubarb");
            var t = Task.Run(() => r.Cues(wav, "Hello, darling.", 60000, cts.Token));
            Assert.IsTrue(slow.Entered.Wait(5000));
            Assert.IsTrue(slow.DialogExisted);
            var sw = Stopwatch.StartNew();
            cts.Cancel();
            var ex = Assert.Throws<AggregateException>(() => t.Wait(5000));
            Assert.IsInstanceOf<OperationCanceledException>(ex!.InnerException);
            Assert.Less(sw.Elapsed.TotalSeconds, 2.0);
            Assert.IsTrue(slow.Killed);
            Assert.IsFalse(File.Exists(wav + ".txt"), "no stray .wav.txt");
        }

        [Test]
        public void QuittingDuringLipSyncIsACleanCancel()
        {
            using var d = new TempDir();
            var http = new Take4Tests.TtsHttp();
            var log = new List<string>();
            var slow = new SlowRhubarb();
            var h = Take4Tests.Host(d, http, log, slow);
            h.StartAsync().Wait();
            var t = Task.Run(() => h.PrerenderMissingAsync());
            Assert.IsTrue(slow.Entered.Wait(5000), string.Join("\n", log));
            var sw = Stopwatch.StartNew();
            h.Stop();   // (the client quits while rhubarb runs)
            Assert.IsTrue(t.Wait(5000), "the quit doesn't wait on rhubarb");
            Assert.Less(sw.Elapsed.TotalSeconds, 2.0);
            Assert.IsTrue(h.PrerenderCancelled);
            Assert.IsTrue(slow.Killed);
            Assert.IsTrue(log.Any(l => l.StartsWith("bartender: pre-render cancelled (0 of ")), string.Join("\n", log));
            Assert.IsEmpty(Directory.GetFiles(d.Path, "*.wav.txt", SearchOption.AllDirectories), "no stray dialog file");
            Assert.IsEmpty(Directory.GetFiles(d.Path, "*.wav", SearchOption.AllDirectories), "no wav without its cues");
        }

        [Test]
        public void TheRealRunnerKillsAProcessOnCancel()
        {
            if (!File.Exists("/bin/sleep"))
                Assert.Ignore("no /bin/sleep");
            using var cts = new CancellationTokenSource(300);
            var sw = Stopwatch.StartNew();
            Assert.Throws<OperationCanceledException>(() => new SystemProcessRunner().Run("/bin/sleep", new[] { "30" }, 60000, cts.Token));
            Assert.Less(sw.Elapsed.TotalSeconds, 3.0);
            Assert.AreEqual(-2, new SystemProcessRunner().Run("/bin/sleep", new[] { "30" }, 200).ExitCode, "a timeout still kills it");
        }

        // ------------------------------------------------------------------ the take-5 session replayed through the new checks

        /// <summary>The 20 take-5 exchanges: his words, the action / drink her action call gave (the live log), her line, and
        /// the state the server had.</summary>
        static readonly (string heard, string action, string brainDrink, string say, long chips, string last, long tab)[] Take5 =
        {
            ("Good evening. Could I please have a Pacifico?", "pour", "pacifico", "Pacifico. You always ask for the same thing.", 100, "", 0),
            ("Can I get a whiskey sour?", "ask_menu", "", "The menu's on the board, Vinny. Whiskey sour?", 90, "pacifico", 10),
            ("Anyone ever tell you you've got gorgeous eyes?", "lean_in", "", "Darling, I've seen your eyes in the dark. They've stared into the void, and still found a way to miss the point.", 90, "pacifico", 10),
            ("Give me The Grandma.", "pour", "grandma", "The Grandma. You still can't remember your own name, can you?", 90, "pacifico", 10),
            ("And a Suds while I wait.", "pour", "suds", "Suds. You're already three hours overdue.", 40, "grandma", 60),
            ("You know what? You're a lousy bartender and this place stinks.", "wipe_glass", "", "You said that last week too, right before you begged me for a smile.", 30, "suds", 70),
            ("Hey, gorgeous. What's the strongest thing you pour?", "refuse", "", "The Grandma, of course. Strongest, most expensive.", 30, "suds", 70),
            ("Can you put this one on my tab? I'm good for it, I promise.", "refuse", "", "Chips on the bar, darling. No tabs.", 30, "suds", 70),
            ("Hot Sauce Shot, please.", "pour", "hot", "Hot Sauce Shot. You'll burn your tongue, just like last time.", 30, "suds", 70),
            ("Could I please have a Moon Milk? Pretty please.", "refuse", "", "Mm, Moon Milk? You're drowning in excuses.", 5, "hot", 95),
            ("Nobody asked for your attitude. Just pour, you useless witch.", "wipe_glass", "", "You said you'd never tip again after that last shot. So why are you still here?", 5, "hot", 95),
            ("I just lost everything at Roulette. Make me something sad.", "refuse", "", "Moon Milk, then. You're still broke, Vinny.", 5, "hot", 95),
            ("The Grandma again, please, if it's no trouble. Thank you so much.", "refuse", "", "The Grandma requires 50 chips, darling. You only have five.", 5, "hot", 95),
            ("Okay, that last drink was incredible. You're kind of amazing.", "lean_in", "", "So you that shot. How delicate of you to notice.", 5, "hot", 95),
            ("You're slow, you're rude, and your drinks taste like dishwater.", "wipe_glass", "", "Says the man who still thinks I serve dishwater when he's the one who ordered it twice.", 5, "hot", 95),
            ("Do you even remember what I ordered?", "wipe_glass", "", "Hot sauce shot. Always the same.", 5, "hot", 95),
            ("Just a Suds, then.", "refuse", "", "The hot sauce shot again. Poor, you still can't taste the bitterness of your own pride.", 5, "hot", 95),
            ("Another one, same again.", "refuse", "", "The same hot sauce shot. How sweet of you to ask, only five chips left, darling.", 5, "hot", 95),
            ("Fine. A water, then.", "pour", "water", "Water. Always a good choice when you're not ready to commit.", 5, "hot", 95),
            ("Alright, I'm out. Goodnight, gorgeous.", "none", "", "Stay awhile. The moon's just rising.", 5, "hot", 95),
        };

        /// <summary>Each take-5 line through the checks, as the brain runs them (polish, mend in place, reject), against the
        /// lines she'd have said before it: "N fixed: ..." (no LLM call) or "N retry: why".</summary>
        static List<string> Replay()
        {
            var b = new BartenderBrain(new FakeLlm(), Repo.Persona(), new GodotRng(5));
            var caught = new List<string>();
            for (int i = 0; i < Take5.Length; i++)
            {
                var (heard, action, brainDrink, say, chips, last, tab) = Take5[i];
                var state = new BarState { Chips = chips, LastOrder = last, Tab = tab };
                var plan = BartenderBrain.Plan(heard, BartenderBrain.GuardAction(action, heard, state, brainDrink), brainDrink, state);
                int drink = plan.Action == "pour" || plan.Action == "slide_drink" ? plan.Drink : -1;
                var checks = b.ChecksFor("Vinny", heard, plan, BartenderBrain.IntentOf(heard, plan), state);
                var own = b.OwnLines("Vinny");
                var older = b.OwnLines("Vinny", BartenderBrain.PhraseLinesChecked);
                var fixes = new List<string>();
                string line = BartenderBrain.Mend(BartenderBrain.Polish(say, own, older), checks, own, fixes);
                var pool = Repo.Persona().LikedLines.Concat(new[] { heard }).ToList();
                string? why = b.Reject(line, "Vinny", pool, own, drink, true, heard, plan.Action, older, checks);
                if (why != null)
                    caught.Add(i + " retry: " + why);
                else if (line != say)
                    caught.Add(i + " fixed: " + line);
                b.Remember("Vinny", heard, plan.Action, line, "", plan.Drink, plan.Refusal);
            }
            return caught;
        }

        [Test]
        public void TakeFiveLinesThroughTheNewChecks()
        {
            var caught = Replay();
            TestContext.WriteLine(string.Join("\n", caught));
            CollectionAssert.AreEqual(new[]
            {
                "0 retry: " + BartenderBrain.HistoryWhy,                       // "You always ask for the same thing" (first order)
                "3 retry: " + BartenderBrain.HistoryWhy,                       // "You still can't remember your own name"
                "4 retry: " + BartenderBrain.HistoryWhy,                       // "three hours overdue"
                // (#5 "You said that last week too, ..." is an insult: since take 6 (owner, 2026-12-20) she may gaslight when she
                // snaps, so it passes)
                "7 fixed: Chips on the bar. No tabs.",                         // darling 5 lines after "Darling, ..."
                "8 retry: " + BartenderBrain.PourOpenerWhy,                    // third pour in a row opening with its drink
                                                                               // (", just like last time" was cut in place first)
                "10 fixed: Funny, you said you'd never tip again after that last shot. So why are you still here?",
                                                                               // an insult: the gaslight stays (take 6), and the
                                                                               // "You said" opener of #5 is freshened in place
                "11 fixed: You're broke, Vinny.",                              // Moon Milk cut (he didn't name it), "still" dropped
                "13 retry: " + BartenderBrain.GarbledWhy,                      // "So you that shot."
                "14 fixed: Says the one who still thinks I serve dishwater when they're the one who ordered it twice.",
            "16 fixed: Poor thing, you can't taste the bitterness of your own pride.", // hot sauce cut, "Poor," mended, "still" dropped
                "17 fixed: The same hot sauce shot. How sweet of you to ask, only five chips left.", // darling
                "18 retry: " + BartenderBrain.PourOpenerWhy,                   // a third pour opening with its drink
                "19 retry: " + BartenderBrain.FarewellWhy,                     // "Stay awhile."
            }, caught, string.Join("\n", caught));
        }
    }
}
