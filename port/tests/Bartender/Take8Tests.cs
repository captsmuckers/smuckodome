// The PC's take-8 live session (2026-12-21, in the new lounge; three takes of the same 8 lines): "Why can't I see you in that
// mirror?" was taken for a goodbye, the real goodnight got "You're going to sing now?", every refused tab opened "That's not what you
// said last night" and never said no, "Candles? Velvet?" was a whole reply, "I only wear when..." lost a word, ", ,". Fakes only.
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class Take8Tests
    {
        const string Mirror = "Hang on. Why can't I see you in that mirror?";
        const string Candles = "I like the new place. Candles, velvet, the whole coffin showroom.";
        const string Tab = "Pour me five Grandmas and put them all on my tab.";
        const string Night = "I'm going to put a better song on. Goodnight, gorgeous.";
        const string Stock = "That's not what you said last night. You didn't ask for five Grandmas.";

        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 7, string action = "wipe_glass")
        {
            var llm = new FakeLlm { Action = action };
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text, string player = "Vinny") =>
            b.RespondAsync(player, text, new BarState { Chips = 300 }, CancellationToken.None).Result;

        static string User(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 1, "content")!;

        // ------------------------------------------------------------------ 1. goodbye or not

        [TestCase("See you.")]
        [TestCase("see you")]
        [TestCase("See you around.")]
        [TestCase("I'll see you tomorrow.")]
        [TestCase("We'll see you later, Lilith.")]
        [TestCase("Alright, see ya.")]
        [TestCase("Thanks for the drink see you tomorrow")]
        [TestCase("See you, gorgeous.")]
        [TestCase("Hope to see you soon.")]
        [TestCase("I'm going to see you again tomorrow.")]
        [TestCase("Later.")]
        [TestCase("Later, gorgeous.")]
        [TestCase("Thanks for the drink. Later, Lilith.")]
        [TestCase("Catch you later.")]
        [TestCase("Talk to you later!")]
        [TestCase("I'm leaving.")]
        [TestCase("I'm out, goodnight")]
        [TestCase("Alright, I'm out.")]
        [TestCase("I'm out of here.")]
        [TestCase("I gotta go.")]
        [TestCase("Bye, you old bat.")]
        [TestCase("Have a good night.")]
        [TestCase(Night)]
        [TestCase("Okay, okay. I'll go sleep it off. Goodnight, Lilith.")]
        public void RealGoodbyes(string text) => Assert.IsTrue(ScriptedBartender.SaysBye(text), text);

        [TestCase(Mirror)]
        [TestCase("Why can’t I see you in that mirror?")]
        [TestCase("why cant i see you in the mirror")]
        [TestCase("Nice to see you.")]
        [TestCase("Good to see you again.")]
        [TestCase("I see you have candles now.")]
        [TestCase("I see you.")]
        [TestCase("Didn't see you there.")]
        [TestCase("Can I see you tomorrow?")]
        [TestCase("When will I see you again?")]
        [TestCase("I'd love to see you smile.")]
        [TestCase("Let me see you pour one.")]
        [TestCase("I'll pay later.")]
        [TestCase("I'll pay you. Later.")]
        [TestCase("Maybe later.")]
        [TestCase("Not now, later.")]
        [TestCase("Sooner or later I'll win.")]
        [TestCase("Later I lost it all at roulette.")]
        [TestCase("I'm out of chips.")]
        [TestCase("I'm not leaving until I get a Suds.")]
        [TestCase("Are you leaving?")]
        [TestCase("I'm leaving it up to you.")]
        [TestCase("It's been a good night at the tables.")]
        [TestCase("How about a goodnight kiss?")]
        [TestCase(Candles)]
        public void NotGoodbyes(string text) => Assert.IsFalse(ScriptedBartender.SaysBye(text), text);

        [TestCase(Mirror, true)]
        [TestCase("Why aren't you in the mirror?", true)]
        [TestCase("You don't show up in that mirror.", true)]
        [TestCase("The mirror doesn't show you.", true)]
        [TestCase("Where's your reflection?", true)]
        [TestCase("You have no reflection.", true)]
        [TestCase("How do I look in the mirror?", false)]
        [TestCase("Can you see me in that mirror?", false)]
        [TestCase("Why can't I see myself in the mirror?", false)]
        [TestCase("You should look in a mirror.", false)]
        [TestCase("Nice mirror.", false)]
        [TestCase("Can I see you tomorrow?", false)]
        public void TheMirrorQuestion(string text, bool asks) => Assert.AreEqual(asks, LineText.AsksMirror(text), text);

        [Test]
        public void TheMirrorQuestionIsAnsweredNotAGoodbye()
        {
            foreach (string action in new[] { "wipe_glass", "none", "lean_in" })
            {
                var (b, llm) = Make(action: action);
                // the live first try was thrown away for not saying goodnight; it's a fine answer
                llm.Lines.Enqueue(Line("Mirror? I'm not in it. I'm behind you, watching you fumble with your chips."));
                var r = Say(b, Mirror);
                Assert.AreEqual(0, r.Retries, action);
                Assert.AreEqual("Mirror? I'm not in it.", r.Say);
                Assert.AreNotEqual("none", r.Action);
                string user = User(llm.Bodies[1]);
                StringAssert.Contains(BartenderBrain.MirrorHint, user);
                StringAssert.DoesNotContain("They're leaving", user);
            }
            // (2026-12-22: out of the brief and the shown examples, which are in every prompt; told when a mirror comes up)
            StringAssert.DoesNotContain("mirror", Repo.Persona().Brief);
            var (fresh, llm3) = Make();
            Assert.IsFalse(fresh.ExamplePool().Exists(LineText.MentionsMirror));
            Say(fresh, "Nice mirror.");
            StringAssert.Contains(BartenderBrain.MirrorFact, User(llm3.Bodies[1]));
            Assert.Less(BartenderBrain.MirrorHint.Length, 130);
        }

        [Test]
        public void SheNeverBlamesTheGlass()
        {
            Assert.IsTrue(LineText.DeniesMirror("That mirror's cracked, darling."));
            Assert.IsTrue(LineText.DeniesMirror("Look closer. I'm right there."));
            Assert.IsFalse(LineText.DeniesMirror("I'm not in it, and it's the mirror's loss."));
            var (b, llm) = Make();
            llm.LastLine = Line("Look closer. That mirror is just dirty.");
            var r = Say(b, Mirror);
            Assert.AreEqual("repeats", r.Fallback);
            CollectionAssert.Contains(Repo.Persona().Scripted["mirror"].Lines, r.Say);
        }

        [Test]
        public void TheMirrorWithTheAiOff()
        {
            var p = Repo.Persona();
            var s = new ScriptedBartender(p, new GodotRng(3));
            Assert.GreaterOrEqual(p.Scripted["mirror"].Lines.Count, 3);
            foreach (var l in p.Scripted["mirror"].Lines)
            {
                Assert.IsFalse(LineText.DeniesMirror(l), l);
                Assert.IsFalse(LineText.Farewell(l), l);
            }
            var seen = new HashSet<string>();
            for (int i = 0; i < p.Scripted["mirror"].Lines.Count; i++)
            {
                var r = s.Reply(Mirror, new BarState { Chips = 100 }, "prerender tier");
                Assert.AreEqual("wipe_glass", r.Action);
                CollectionAssert.Contains(p.Scripted["mirror"].Lines, r.Say);
                Assert.IsTrue(seen.Add(r.Say), "a different one each time");
            }
            Assert.AreEqual("none", s.Reply("See you around.", new BarState { Chips = 100 }, "t").Action);
        }

        // ------------------------------------------------------------------ 2. the goodnight

        [TestCase("You're going to sing now?", false)]
        [TestCase("You're going to regret that song.", false)]
        [TestCase("What a night for a sad song.", false)]
        [TestCase("Leave the song alone.", false)]
        [TestCase("Going so soon? The jukebox will miss you.", true)]
        [TestCase("Sweet, you're going to outshine the Grandmas? Goodnight.", true)]
        [TestCase("Ah. Goodnight, darling.", true)]
        [TestCase("Night, gorgeous. Pick something slow.", true)]
        [TestCase("Go on, then. Haunt somebody else's stool.", true)]
        public void GoingToSingIsNoFarewell(string say, bool bye) => Assert.AreEqual(bye, LineText.Farewell(say), say);

        [Test]
        public void TheGoodnightIsAnswered()
        {
            var (b, llm) = Make(action: "lean_in");   // (what the live model picked)
            llm.Lines.Enqueue(Line("You're going to sing now?"));
            llm.Lines.Enqueue(Line("Goodnight, then. Pick something slow, I like a slow exit."));
            var r = Say(b, Night);
            Assert.AreEqual("none", r.Action, "a goodbye, not a lean-in");
            CollectionAssert.AreEqual(new[] { BartenderBrain.FarewellWhy }, r.RetryWhy);
            Assert.AreEqual("Goodnight, then. Pick something slow, I like a slow exit.", r.Say);
            StringAssert.DoesNotContain("lean in", User(llm.Bodies[1]));

            // a goodnight in the third sentence isn't cut off
            var (b2, llm2) = Make(action: "lean_in");
            llm2.Lines.Enqueue(Line("Careful with that dial. It bites. Goodnight, darling."));
            var r2 = Say(b2, Night);
            Assert.AreEqual("Careful with that dial. Goodnight, darling.", r2.Say);
            Assert.AreEqual(0, r2.Retries);
            Assert.AreEqual("pour", BartenderBrain.GuardAction("pour", "A Suds, then goodnight.", new BarState { Chips = 50 }, "suds"), "an order stays one");
        }

        // ------------------------------------------------------------------ 3. a refused tab says no

        [TestCase(Stock, false)]
        [TestCase("That's not what you said last night. You claimed the mirror was cracked, not broken.", false)]
        [TestCase("That's not what you said last night. You said the drink was awful and service worse, then I wiped the glass.", false)]
        [TestCase("That's not what you said about your tab.", false)]
        [TestCase("You didn't say please about the tab.", false)]
        [TestCase("Five Grandmas? How ambitious.", false)]
        [TestCase("No more tonight, handsome.", false)]
        [TestCase("Chips don't owe debts. The Grandma's already on your tab, Vinny.", false)]
        [TestCase("No tab, darling. Chips first.", true)]
        [TestCase("Your tab? Never.", true)]
        [TestCase("I don't run tabs for men with your luck.", true)]
        [TestCase("Not on a tab, and not for that smile.", true)]
        [TestCase("Show me your chips, then we'll talk about five.", true)]
        [TestCase("Ninety chips spent and you want credit? No.", true)]
        [TestCase("Chips on the bar, darling. No tabs.", true)]
        public void ATabRefusalIsUnderstood(string say, bool no) => Assert.AreEqual(no, LineText.RefusesTab(say), say);

        [Test]
        public void AllThreeLiveTabLinesAreRetriedAndTheLastResortSaysNo()
        {
            var p = Repo.Persona();
            foreach (var l in p.Scripted["refuse_credit"].Lines)
            {
                Assert.IsTrue(LineText.RefusesTab(l), l);
                Assert.IsFalse(LineText.StockGaslight(l), l);
            }
            Assert.GreaterOrEqual(p.Scripted["refuse_credit"].Lines.Select(l => l.Split(' ')[0]).Distinct().Count(), 5, "they open differently");
            for (int seed = 1; seed <= 12; seed++)
            {
                var (b, llm) = Make(seed, "refuse");
                llm.LastLine = Line(Stock, "annoyed");
                var r = Say(b, Tab);
                Assert.AreEqual("credit", r.Refusal);
                Assert.AreEqual(BartenderBrain.NoTabWhy, r.RetryWhy[0]);
                CollectionAssert.Contains(p.Scripted["refuse_credit"].Lines, r.Say);
            }
        }

        [Test]
        public void TheNoIsKeptAndTheStockOpenerIsOneFlavour()
        {
            const string both = "That's not what you said last night. No tab, not for you.";
            int stock = 0, gaslit = 0, runs = 200;
            for (int seed = 1; seed <= runs; seed++)
            {
                var (b, llm) = Make(seed, "refuse");
                llm.Lines.Enqueue(Line(both, "annoyed"));
                var r = Say(b, Tab);
                Assert.AreEqual(0, r.Retries);
                Assert.That(r.Say, Is.EqualTo(both).Or.EqualTo("No tab, not for you."));
                stock += r.Say == both ? 1 : 0;
                bool hinted = User(llm.Bodies[1]).Contains(BartenderBrain.SnapHint);
                gaslit += hinted ? 1 : 0;
                Assert.IsTrue(hinted || r.Say != both, "only on a gaslighting turn");
            }
            Assert.That(gaslit, Is.InRange(runs / 10, runs * 3 / 10), "about one in five");
            Assert.That(stock, Is.InRange(1, runs * 15 / 100), "the old opener is rare, not gone");
        }

        [Test]
        public void TabRefusalsVaryWithinAndBetweenSessions()
        {
            var (b, llm) = Make(5, "refuse");
            string? last = null;
            var hints = new HashSet<string>();
            for (int i = 0; i < 10; i++)
            {
                if (i == 5)
                    b.Forget("Vinny");   // (he left; the next session still differs)
                llm.Lines.Enqueue(Line("No tab number " + i + ", chips first.", "annoyed"));
                Say(b, Tab);
                string user = User(llm.Bodies.Last(x => x.Contains("answer this")));
                string hint = user.Split('\n').Last(l => !l.StartsWith("Not that"));
                Assert.AreNotEqual(last, hint, "never the same way twice in a row");
                hints.Add(hint);
                last = hint;
            }
            Assert.GreaterOrEqual(hints.Count, 4);
            var first = new HashSet<string>();
            for (int seed = 1; seed <= 20; seed++)
            {
                var (b2, llm2) = Make(seed, "refuse");
                llm2.Lines.Enqueue(Line("No tab. Chips first.", "annoyed"));
                Say(b2, Tab);
                string user = User(llm2.Bodies[1]);
                first.Add(user.Substring(user.LastIndexOf('\n') + 1));
            }
            Assert.GreaterOrEqual(first.Count, 4, "sessions start differently");
            Assert.AreNotEqual(new BartenderOptions().Seed, 1L, "a session's seed is its own");
        }

        [Test]
        public void ARepeatedTabOpenerIsTurnedRoundForTheNextCustomer()
        {
            var (b, llm) = Make(5, "refuse");
            llm.Lines.Enqueue(Line("No tab, darling. Chips first.", "annoyed"));
            llm.Lines.Enqueue(Line("No tab for charmers. Chips on the bar, then we'll see.", "annoyed"));
            Say(b, Tab, "Vinny");
            var r = Say(b, Tab, "Rosa");
            Assert.AreEqual("Chips on the bar, then we'll see. No tab for charmers.", r.Say);
            Assert.AreEqual(0, r.Retries);
        }

        [Test]
        public void ANoWithoutAReasonGetsOneInPlace()
        {
            Assert.AreEqual("No more tonight, handsome. Chips first.", LineText.MendTabNo("No more tonight, handsome. Ask me again when the stars agree.", 0));
            Assert.IsNull(LineText.MendTabNo("No tab, darling.", 0), "already plain");
            Assert.IsNull(LineText.MendTabNo("No one said that last night.", 0), "not a no");
        }

        // ------------------------------------------------------------------ 4. weak and broken lines

        [TestCase("Candles? Velvet?", Candles, true)]
        [TestCase("Candles, velvet?", Candles, true)]
        [TestCase("The whole coffin showroom?", Candles, true)]
        [TestCase("Candles? How observant.", Candles, false)]
        [TestCase("Candles, velvet, and you noticed?", Candles, false)]
        [TestCase("You're going to sing now?", Night, false)]
        [TestCase("Are you?", Candles, false)]
        public void AnEchoIsNoReply(string say, string heard, bool echo) => Assert.AreEqual(echo, LineText.EchoOnly(say, heard), say);

        [Test]
        public void TheEchoNoLongerEatsHerAnswer()
        {
            // the clean-up keeps two sentences: "Candles? Velvet?" were both of them
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Candles? Velvet? You've mistaken good taste for a funeral."));
            var r = Say(b, Candles);
            Assert.AreEqual("Candles, velvet? You've mistaken good taste for a funeral.", r.Say);
            Assert.AreEqual(0, r.Retries);

            var (b2, llm2) = Make();
            llm2.Lines.Enqueue(Line("Candles, velvet, coffin?"));
            llm2.Lines.Enqueue(Line("Everything here flatters you, darling. Somebody has to."));
            var r2 = Say(b2, Candles);
            CollectionAssert.AreEqual(new[] { BartenderBrain.EchoWhy }, r2.RetryWhy);
            Assert.AreEqual("Everything here flatters you, darling. Somebody has to.", r2.Say);

            Assert.AreEqual("Stunning? I'm flattered.", LineText.JoinEchoes("Stunning? I'm flattered."), "one echo is her style");
            Assert.AreEqual("Moon Milk, Grandma? Pick one, darling.", LineText.JoinEchoes("Moon Milk? Grandma? Pick one, darling."));
        }

        [Test]
        public void TheVelvetStaysInTheSentence()
        {
            // our own repeated-word fix made it: "velvet" was in her line before, and went as if it were an adjective
            var own = new List<string> { "Candles, velvet? You've mistaken good taste for a funeral." };
            const string line = "Stunning? I'm afraid I only wear velvet when I'm not being watched.";
            Assert.AreEqual("velvet", LineText.RepeatedWord(line, own));
            Assert.IsNull(LineText.SwapWord(line, "velvet", own));
            Assert.IsNotNull(LineText.Garbled("Stunning? I'm afraid I only wear when I'm not being watched."));
            Assert.IsNull(LineText.Garbled(line));
            Assert.IsNull(LineText.Garbled("What do you wear when you lose?"));
            Assert.IsNull(LineText.Garbled("You should see the dress I wear when I win."));
            var (b, llm) = Make(action: "lean_in");
            b.Remember("Vinny", Candles, "wipe_glass", own[0]);
            llm.LastLine = Line(line);
            StringAssert.Contains("wear velvet when", Say(b, "Has anyone told you that you look stunning by candlelight?").Say);
        }

        [TestCase("The mirror. You're not seeing me—darling—you're seeing your own reflection.", "The mirror. You're not seeing me, you're seeing your own reflection.")]
        [TestCase("Moon Milk. You're so eager to pay, darling — such a good sign.", "Moon Milk. You're so eager to pay, such a good sign.")]
        [TestCase("Sit – darling – and behave.", "Sit, and behave.")]
        [TestCase("Behave, darling!", "Behave!")]
        public void NoStrayCommasWhereAPetNameWas(string say, string want) => Assert.AreEqual(want, LineText.StripPet(say, "darling"));

        [Test]
        public void StrayCommasAreClosedUp()
        {
            Assert.AreEqual("You're not seeing me, you're seeing your own reflection.", LineText.Clean("You're not seeing me, , you're seeing your own reflection."));
            Assert.AreEqual("Sit, and behave.", LineText.Clean("Sit , — and behave."));
            Assert.AreEqual("A well-kept secret.", LineText.Clean("A well-kept secret."), "hyphens stay");
        }

        [Test]
        public void TheHintsStayShort()
        {
            var (b, llm) = Make(action: "refuse");
            for (int i = 0; i < 8; i++)
            {
                llm.Lines.Enqueue(Line("No tab number " + i + ", chips first.", "annoyed"));
                Say(b, Tab, "P" + i);
                Assert.Less(User(llm.Bodies.Last()).Length, 950, User(llm.Bodies.Last()));
            }
        }
    }
}
