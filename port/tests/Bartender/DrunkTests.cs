// No cut-off (the owner, 2026-12-20): Lilith keeps serving however drunk you get. Wasted or legless she mocks you for it; at
// LEGLESS you still pass out (BarRules.Nap) and wake at BarRules.WakeAt, and if you order more booze after that she insults you
// (annoyed or an eye roll, a snap: gaslighting allowed). The knockout is tonight's fact (BarState.KnockedOut / JustWokeUp), so
// "you were face down on my bar five minutes ago" is true even on a calm turn. Every test uses a fake LLM.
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
    public class DrunkTests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 11)
        {
            var llm = new FakeLlm();
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text, BarState s, string player = "Vinny") =>
            b.RespondAsync(player, text, s, CancellationToken.None).Result;

        static string User(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 1, "content")!;

        static int D(string id) => BarMenu.ById(id);

        /// <summary>Just woken from passing out (buzz 60: BUZZED), passed out once tonight.</summary>
        static BarState Woke => new BarState { Chips = 200, LastOrder = "grandma", Buzz = "BUZZED", JustWokeUp = true, KnockedOut = 1, Tab = 195 };

        // ------------------------------------------------------------------ the rules: no cut-off

        [Test]
        public void NothingIsEverRefusedAsCut()
        {
            // the knockout stays: LEGLESS from 90, asleep 8 s, wake at 60; "just woke up" lasts a minute (a label, not a refusal)
            Assert.AreEqual(90, BarRules.LevelFrom[4]);
            Assert.AreEqual(8.0, BarRules.Nap);
            Assert.AreEqual(60.0, BarRules.WakeAt);
            Assert.AreEqual(60.0, BarRules.JustWoke);
            foreach (var d in BarRules.Drinks)
            {
                string why = BarRules.Refusal(System.Array.IndexOf(BarRules.Drinks, d), 1000, false, false);
                Assert.AreEqual("", why, d.Id + ": served, however drunk");
            }
            // the server's order takes a Grandma from a man who just woke up
            var o = new BarOrders();
            long? night = 3;
            Assert.AreEqual("", BarRules.Order(o, 1, D("grandma"), false, 200, out long spent, ref night));
            Assert.AreEqual(50, spent);
            Assert.AreEqual(4L, night);
        }

        [Test]
        public void TheRefuseCutLinesStayButAreNeverPicked()
        {
            var p = Repo.Persona();
            // wording unchanged (their voice is cached), still pre-rendered
            CollectionAssert.AreEqual(new[]
            {
                "You're cut off, sweetheart. Water's free, and you need it.",
                "No more booze for you tonight. I like my customers upright.",
            }, p.Scripted["refuse_cut"].Lines);
            foreach (var l in p.Scripted["refuse_cut"].Lines)
                CollectionAssert.Contains(ScriptedBartender.AllLines(p), l);
            var (b, _) = Make();
            foreach (var s in new[] { Woke, Woke with { Buzz = "LEGLESS", JustWokeUp = false }, new BarState { Chips = 200, Buzz = "WASTED" } })
            {
                var plan = BartenderBrain.Plan("One more Grandma, sweetheart.", "pour", "grandma", s);
                Assert.AreEqual("pour", plan.Action);
                Assert.AreEqual("", plan.Refusal);
                Assert.AreNotEqual("refuse_cut", b.ScriptedSet(plan.Action, plan.Refusal, false, false, BartenderBrain.DrunkSet(plan, s)));
            }
        }

        // ------------------------------------------------------------------ wasted / legless: mocked, still served

        [TestCase("WASTED", "They're wasted")]
        [TestCase("LEGLESS", "They're legless, about to pass out")]
        public void WastedOrLeglessGetsTheMockeryHintAndIsServed(string buzz, string says)
        {
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"pacifico";
            llm.Lines.Enqueue(Line("Pacifico for the man who can't find his own stool. Steady, darling."));
            var r = Say(b, "Pacifico. Gimme a Pacifico.", new BarState { Chips = 200, Buzz = buzz });
            Assert.AreEqual("pour", r.Action);
            Assert.AreEqual("pacifico", r.Drink);
            Assert.AreEqual("", r.Refusal);
            string user = User(llm.Bodies[1]);
            StringAssert.Contains(says, user);
            StringAssert.Contains("tease or insult them for how drunk they got", user);
            StringAssert.Contains("you never cut anyone off", user);
            StringAssert.DoesNotContain("They've been drinking", user, "the mockery hint takes the buzz hint's place");
            StringAssert.DoesNotContain(BartenderBrain.WakeHint, user, "no knockout yet");
            Assert.AreEqual("sultry", r.Mood, "mocking while serving isn't a snap");
            Assert.AreEqual(BartenderBrain.MockHint(new BarState { Buzz = buzz }).Contains(says), true);
        }

        [Test]
        public void WastedIsMockedEveryTurnNotNowAndThen()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            for (int i = 0; i < 6; i++)
            {
                llm.Lines.Enqueue(Line("Line number " + i + " about the weather and the moon."));
                int n = llm.Bodies.Count;
                Say(b, "Tell me something " + i + ".", new BarState { Chips = 200, Buzz = "WASTED" });
                StringAssert.Contains("tease or insult them for how drunk they got", User(llm.Bodies[n + 1]), "turn " + i);
            }
        }

        // ------------------------------------------------------------------ after the nap

        [Test]
        public void MoreBoozeAfterWakingIsServedWithAnInsult()
        {
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"grandma";
            llm.Lines.Enqueue(Line("The Grandma, for the man who just drooled on my bar. Try to swallow this time."));
            var r = Say(b, "One more Grandma, sweetheart. Just one.", Woke);
            Assert.AreEqual("pour", r.Action, "no cut-off: she serves");
            Assert.AreEqual("grandma", r.Drink);
            Assert.AreEqual("", r.Refusal);
            Assert.AreEqual(0, r.Retries);
            Assert.That(r.Mood, Is.EqualTo("eyeroll").Or.EqualTo("annoyed"), "an insult, whatever mood the line said");
            string user = User(llm.Bodies[1]);
            StringAssert.Contains(BartenderBrain.WakeHint, user);
            StringAssert.Contains(BartenderBrain.SnapHint, user, "a snap turn: she may gaslight");
            StringAssert.Contains("passed out face down on your bar once tonight, and just woke up", user, "tonight's fact");
            StringAssert.DoesNotContain("cut off", user.Replace("never cut anyone off", ""));
        }

        [Test]
        public void TheWakeOrderMoodIsAnnoyedOrAnEyeRoll()
        {
            var moods = Repo.Persona().Moods;
            Assert.AreEqual("eyeroll", BartenderBrain.MoodFor("sultry", "pour", "A Grandma, please.", moods, false, true));
            Assert.AreEqual("eyeroll", BartenderBrain.MoodFor("smirk", "pour", "A Grandma, please.", moods, false, true));
            Assert.AreEqual("annoyed", BartenderBrain.MoodFor("annoyed", "pour", "A Grandma, please.", moods, false, true));
            Assert.AreEqual("eyeroll", BartenderBrain.MoodFor("eyeroll", "pour", "A Grandma, please.", moods, false, true));
            Assert.AreEqual("sultry", BartenderBrain.MoodFor("annoyed", "pour", "A Grandma, please.", moods), "not a wake order: polite pour");
        }

        [Test]
        public void AfterWakingSheMayGaslight()
        {
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"grandma";
            const string gaslight = "The Grandma again. Last week you swore you'd quit, right before you fell off that stool.";
            llm.Lines.Enqueue(Line(gaslight, "annoyed"));
            var r = Say(b, "Another Grandma.", Woke);
            Assert.AreEqual(0, r.Retries, string.Join(" | ", r.RetryWhy));
            StringAssert.Contains("Last week you swore you'd quit", r.Say);
            Assert.AreEqual("annoyed", r.Mood);
        }

        [Test]
        public void WhoIsAWakeOrder()
        {
            var grandma = new BartenderBrain.OrderPlan("pour", D("grandma"), "");
            var water = new BartenderBrain.OrderPlan("pour", D("water"), "");
            var broke = new BartenderBrain.OrderPlan("refuse", D("grandma"), "chips");
            Assert.IsTrue(BartenderBrain.WakeOrder(grandma, Woke));
            Assert.IsTrue(BartenderBrain.WakeOrder(grandma, Woke with { JustWokeUp = false, Buzz = "TIPSY" }), "after a nap, still drinking");
            Assert.IsFalse(BartenderBrain.WakeOrder(grandma, Woke with { JustWokeUp = false, Buzz = "SOBER" }), "sobered up: a fresh start");
            Assert.IsFalse(BartenderBrain.WakeOrder(grandma, new BarState { Chips = 200, Buzz = "LEGLESS" }), "never passed out");
            Assert.IsFalse(BartenderBrain.WakeOrder(water, Woke), "water after a nap is sensible");
            Assert.IsFalse(BartenderBrain.WakeOrder(broke, Woke), "not served (can't pay)");
            Assert.IsFalse(BartenderBrain.WakeOrder(grandma, null));
            Assert.AreEqual("pour_woke", BartenderBrain.DrunkSet(grandma, Woke));
            Assert.AreEqual("pour_drunk", BartenderBrain.DrunkSet(grandma, new BarState { Buzz = "WASTED" }));
            Assert.AreEqual("pour_drunk", BartenderBrain.DrunkSet(water, Woke), "just woke, water: mocked, not insulted");
            Assert.AreEqual("", BartenderBrain.DrunkSet(grandma, new BarState { Buzz = "BUZZED" }));
            Assert.IsTrue(BartenderBrain.MockTurn(Woke));
            Assert.IsFalse(BartenderBrain.MockTurn(new BarState { Buzz = "BUZZED", KnockedOut = 2 }));
        }

        [Test]
        public void WaterAfterWakingIsMockedNotInsulted()
        {
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"water";
            llm.Lines.Enqueue(Line("Water, the drink of a man who just napped on my counter. Sensible, for once."));
            var r = Say(b, "Can I get a water?", Woke);
            Assert.AreEqual("pour", r.Action);
            Assert.AreEqual("water", r.Drink);
            Assert.AreEqual("sultry", r.Mood);
            string user = User(llm.Bodies[1]);
            StringAssert.Contains("just woke up after passing out on your bar", user);
            StringAssert.DoesNotContain(BartenderBrain.WakeHint, user);
            StringAssert.DoesNotContain(BartenderBrain.SnapHint, user);
        }

        // ------------------------------------------------------------------ the knockout is tonight's fact

        [Test]
        public void TheKnockoutIsAFactOnCalmTurns()
        {
            var calm = new TonightFacts { Turns = 3, Now = "How do I look?" };
            const string face = "You were face down on my bar five minutes ago, darling. You look rested.";
            Assert.IsNotNull(LineText.HistoryClaim(face, calm), "never passed out: invented");
            Assert.IsNull(LineText.HistoryClaim(face, calm with { KnockedOut = 1 }));
            Assert.IsNull(LineText.HistoryClaim(face, calm with { JustWokeUp = true }));
            Assert.IsNotNull(LineText.HistoryClaim("Look at you, sleeping beauty, asking for a mirror.", calm));
            Assert.IsNotNull(LineText.HistoryClaim("You passed out on my counter, so no.", calm));
            Assert.IsNull(LineText.HistoryClaim("One more and you'll pass out, darling.", calm), "a tease about now, not a past");
            Assert.IsNull(LineText.HistoryClaim("I nearly fell asleep, darling.", calm), "about her, not him");

            // through the brain: a calm question, tipsy, passed out earlier tonight (no longer "just woke")
            var (b, llm) = Make();
            llm.Action = "lean_in";
            llm.Lines.Enqueue(Line(face));
            var s = new BarState { Chips = 200, Buzz = "TIPSY", KnockedOut = 1 };
            var r = Say(b, "Whoa. How do I look right now? Be honest.", s);
            Assert.AreEqual(0, r.Retries, string.Join(" | ", r.RetryWhy));
            StringAssert.Contains("face down on my bar", r.Say);
            StringAssert.Contains("passed out face down on your bar once tonight", User(llm.Bodies[1]));
            StringAssert.DoesNotContain("just woke up", User(llm.Bodies[1]));

            // never passed out: the same line is a history claim (its sentence cut in place, or retried)
            var (b2, llm2) = Make();
            llm2.Action = "lean_in";
            llm2.Lines.Enqueue(Line(face));
            llm2.Lines.Enqueue(Line("Honest? Like trouble I'd charge extra for."));
            var r2 = Say(b2, "Whoa. How do I look right now? Be honest.", s with { KnockedOut = 0 });
            StringAssert.DoesNotContain("face down", r2.Say);
        }

        [Test]
        public void TheFactCountsTheKnockouts()
        {
            StringAssert.Contains("twice tonight", BartenderBrain.KnockoutFact(new BarState { KnockedOut = 2 }));
            StringAssert.Contains("3 times tonight", BartenderBrain.KnockoutFact(new BarState { KnockedOut = 3 }));
            Assert.AreEqual("passed out face down on your bar once tonight, and just woke up", BartenderBrain.KnockoutFact(new BarState { JustWokeUp = true }));
        }

        // ------------------------------------------------------------------ the scripted fallback does the same

        [Test]
        public void TheScriptedFallbackMocksAndInsults()
        {
            var p = Repo.Persona();
            var s = new ScriptedBartender(p, new GodotRng(3));
            var woke = s.Reply("A Grandma, please.", Woke, "no llm");
            Assert.AreEqual("pour", woke.Action);
            Assert.AreEqual("grandma", woke.Drink);
            Assert.AreEqual("", woke.Refusal);
            CollectionAssert.Contains(p.Scripted["pour_woke"].Lines, woke.Say);
            Assert.AreEqual("annoyed", woke.Mood);

            var wasted = s.Reply("A Grandma, please.", new BarState { Chips = 200, Buzz = "WASTED" }, "no llm");
            Assert.AreEqual("pour", wasted.Action);
            CollectionAssert.Contains(p.Scripted["pour_drunk"].Lines, wasted.Say);

            var sober = s.Reply("A Grandma, please.", new BarState { Chips = 200, Buzz = "TIPSY" }, "no llm");
            CollectionAssert.Contains(p.Scripted["pour"].Lines, sober.Say);
        }

        [Test]
        public void EveryTryFailingAfterANapFallsBackToTheWokeSet()
        {
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"grandma";
            llm.Lines.Enqueue(Line("Mm."));
            var r = Say(b, "One more Grandma, sweetheart. Just one.", Woke);
            Assert.AreEqual("repeats", r.Fallback);
            Assert.AreEqual("pour", r.Action);
            Assert.AreEqual("grandma", r.Drink);
            CollectionAssert.Contains(Repo.Persona().Scripted["pour_woke"].Lines, r.Say);
            Assert.That(r.Mood, Is.EqualTo("eyeroll").Or.EqualTo("annoyed"));
        }

        [Test]
        public void TheNewLinesFitTheirTurns()
        {
            var p = Repo.Persona();
            var never = new TonightFacts { Turns = 4, Now = "A Grandma, please.", Drink = D("grandma"), Served = { D("grandma") }, Buzz = "WASTED" };
            foreach (var l in p.Scripted["pour_drunk"].Lines)
            {
                Assert.IsNull(LineText.HistoryClaim(l, never), "pour_drunk claims no nap: " + l);
                Assert.That(l.Split(' ').Length, Is.LessThanOrEqualTo(p.MaxWords), l);
                StringAssert.DoesNotContain("!", l);
            }
            var woke = never with { KnockedOut = 1, JustWokeUp = true };
            foreach (var l in p.Scripted["pour_woke"].Lines)
            {
                Assert.IsNull(LineText.HistoryClaim(l, woke), "pour_woke on a calm reading of the facts: " + l);
                Assert.That(l.Split(' ').Length, Is.LessThanOrEqualTo(p.MaxWords), l);
            }
            Assert.AreEqual("annoyed", p.Scripted["pour_woke"].Mood);
            foreach (var l in p.Scripted["pour_drunk"].Lines.Concat(p.Scripted["pour_woke"].Lines).Concat(p.Events["passed_out"].Lines))
            {
                CollectionAssert.Contains(ScriptedBartender.AllLines(p), l, "pre-rendered on the next start");
                // players can be any gender (2026-12-20): no he / she / man / beauty in these
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(l,
                    @"\b(he|him|his|himself|she|her|hers|herself|man|men|guy|boy|girl|lady|sir|madam|beauty|handsome|king|queen)\b",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase), "gender-neutral: " + l);
            }
        }

        [Test]
        public void ThePassOutBark()
        {
            var p = Repo.Persona();
            var s = new ScriptedBartender(p, new GodotRng(2));
            var seen = new HashSet<string>();
            for (int i = 0; i < 6; i++)
            {
                var r = s.Bark("passed_out");
                Assert.IsNotNull(r);
                CollectionAssert.Contains(p.Events["passed_out"].Lines, r!.Say);
                seen.Add(r.Say);
            }
            Assert.AreEqual(p.Events["passed_out"].Lines.Count, seen.Count, "every line comes up");
        }

        /// <summary>The bell: a round for the bar, or for yourself when nobody else is there (the owner's pick, 2026-12-22). Every line can come up on a
        /// first night, and each is recorded on the next start.</summary>
        [TestCase("round", 3)]
        [TestCase("round_alone", 1)]
        public void TheRoundBark(string ev, int lines)
        {
            var p = Repo.Persona();
            var s = new ScriptedBartender(p, new GodotRng(2));
            var seen = new HashSet<string>();
            for (int i = 0; i < lines * 3; i++)
            {
                var r = s.Bark(ev);
                Assert.IsNotNull(r);
                CollectionAssert.Contains(ScriptedBartender.AllLines(p), r!.Say);
                seen.Add(r.Say);
            }
            Assert.AreEqual(lines, seen.Count, "every line comes up");
            CollectionAssert.AreEquivalent(p.Events[ev].Lines, seen);
        }
    }
}
