using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class LineTextTests
    {
        static double R(string a, string b) => LineText.Similarity(LineText.Normalize(a), LineText.Normalize(b));

        [Test]
        public void SimilarityMatchesPythonDifflib()
        {
            // values from python3 difflib.SequenceMatcher(None, n(a), n(b)).ratio() with brain.py's normaliser
            Assert.AreEqual(0.976, R("Another round? Bold of you to assume I have forgiven the last one.", "Another round? Bold of you to assume I've forgiven the last one."), 1e-12);
            Assert.AreEqual(0.2222222222222222, R("Fine, one whiskey sour.", "Back again? I'd say I missed you, but I've told enough lies for one shift."), 1e-12);
            Assert.AreEqual(0.6666666666666666, R("abc", "abd"), 1e-12);
            Assert.AreEqual(1.0, R("", ""));
            Assert.AreEqual(0.6153846153846154, R("kitten", "sitting"), 1e-12);
            // difflib's autojunk: a 240-character b with every character "popular" matches nothing
            Assert.AreEqual(0.0, R(new string('x', 150) + string.Concat(Enumerable.Repeat("the quick brown fox jumps over the lazy dog ", 3)),
                string.Concat(Enumerable.Repeat("the lazy dog jumps over ", 10))));
        }

        [Test]
        public void RepeatCheck()
        {
            var liked = Repo.Persona().LikedLines;
            Assert.IsTrue(LineText.Repeats("Another round? Bold of you to think I've forgiven the last one.", liked, 0.6));
            Assert.IsFalse(LineText.Repeats("Red? You're already down to forty chips, darling.", liked, 0.6));
        }

        [Test]
        public void Clean()
        {
            Assert.AreEqual("Fine. I'll pour it.", LineText.Clean("*sighs* Fine! I’ll pour it."));
            Assert.AreEqual("Sure, darling.", LineText.Clean("Oh, sure, darling."));
            Assert.AreEqual("One. Two?", LineText.Clean("One. Two? Three."));
            Assert.AreEqual("Wait, what.", LineText.Clean("wait—what."));
            string longOne = string.Join(" ", Enumerable.Repeat("word", 40)) + ".";
            Assert.AreEqual(30, LineText.Clean(longOne).Split(' ').Length);
            StringAssert.EndsWith(".", LineText.Clean(longOne));
            // a second sentence that would pass 30 words is dropped
            string s = string.Join(" ", Enumerable.Repeat("a", 20)) + ". " + string.Join(" ", Enumerable.Repeat("b", 15)) + ".";
            Assert.AreEqual(20, LineText.Clean(s).Split(' ').Length);
        }

        [Test]
        public void SafeJson()
        {
            Assert.AreEqual("x", LineText.SafeJson("{\"say\":\"x\"}").Get("say", null));
            Assert.AreEqual("y", LineText.SafeJson("Sure: {\"say\":\"y\"} ok").Get("say", null));
            Assert.AreEqual(0, LineText.SafeJson("no json here").Count);
        }
    }

    public class PromptTests
    {
        [Test]
        public void StateText()
        {
            Assert.AreEqual("customer: Vinny, chips: 420, last order: whiskey sour, recently: lost 300 at blackjack, unpaid tab: 50",
                Prompts.StateText("Vinny", new BarState { Chips = 420, LastOrder = "whiskey sour", Recent = "lost 300 at blackjack", Tab = 50 }));
            Assert.AreEqual("customer: Ann, chips: 0", Prompts.StateText("Ann", new BarState { Chips = 0 }));
            Assert.AreEqual("customer: Ann", Prompts.StateText("Ann", new BarState()));
        }

        [Test]
        public void ReprLikePython()
        {
            Assert.AreEqual("'hi'", Prompts.Repr("hi"));
            Assert.AreEqual("\"I'm out\"", Prompts.Repr("I'm out"));
            Assert.AreEqual("'say \"it\" isn\\'t'", Prompts.Repr("say \"it\" isn't"));
        }

        [Test]
        public void HistoryIsActionsNotProse()
        {
            var h = new List<HistoryEntry> { new HistoryEntry("one", "pour", "PROSE1"), new HistoryEntry("two", "refuse", "PROSE2"),
                new HistoryEntry("three", "lean_in", "x"), new HistoryEntry("four", "none", "y") };
            string t = Prompts.HistoryText(h, 3);
            Assert.AreEqual("\n[earlier] customer said: 'two' -> you did: refuse\n[earlier] customer said: 'three' -> you did: lean_in\n[earlier] customer said: 'four' -> you did: none", t);
            StringAssert.DoesNotContain("PROSE", t);
        }

        [Test]
        public void PersonaSystemPrompt()
        {
            var p = Repo.Persona();
            string sys = Prompts.PersonaSystem(p, new List<string> { "L1", "L2" });
            StringAssert.StartsWith("You are Lilith, the vampire bartender at SMUCKO'S casino bar", sys);
            StringAssert.Contains("\n- L1\n- L2\n", sys);
            StringAssert.EndsWith("one of smirk|bored|sultry|annoyed|amused|eyeroll}", sys);
            StringAssert.DoesNotContain("{name}", sys);
        }

        [Test]
        public void ChatBodyIsValidJson()
        {
            var p = Repo.Persona();
            string body = Prompts.ChatBody("sys \"q\"", "user\nline\u0001", Prompts.ActionSchema(p), 0.3, 16, false, 0);
            var d = (GdDict<string, object?>)GdJson.Parse(body)!;
            Assert.AreEqual(0.3, d["temperature"]);
            Assert.AreEqual(16.0, d["max_tokens"]);
            Assert.AreEqual(false, d["stream"]);
            Assert.AreEqual(true, d["cache_prompt"]);
            Assert.AreEqual("user\nline\u0001", Json.Path(d, "messages", 1, "content"));
            Assert.AreEqual(false, Json.Path(d, "chat_template_kwargs", "enable_thinking"));
            var en = (List<object?>)Json.Path(d, "response_format", "json_schema", "schema", "properties", "action", "enum")!;
            CollectionAssert.AreEqual(p.Actions, en.Cast<string>().ToList());
            StringAssert.Contains("\\u0001", body);
        }
    }

    public class BrainTests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 3)
        {
            var llm = new FakeLlm();
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        [Test]
        public void TwoCallSplit()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Fine. One sour, poured by someone far too good for this room."));
            var r = b.RespondAsync("Vinny", "Whiskey sour, please.", new BarState { Chips = 420 }, CancellationToken.None).Result;
            Assert.AreEqual("pour", r.Action);
            Assert.AreEqual("sultry", r.Mood);
            Assert.AreEqual(0, r.Retries);
            Assert.AreEqual(2, llm.Bodies.Count);
            // call 1 has no persona; call 2 has it and is told what her body does
            StringAssert.Contains("You control the body", llm.Bodies[0]);
            StringAssert.DoesNotContain("Lilith", llm.Bodies[0]);
            StringAssert.Contains("Lilith", llm.Bodies[1]);
            StringAssert.Contains("What you do: you pour the drink they asked for", llm.Bodies[1]);
            Assert.AreEqual(1, b.History("Vinny").Count);
            Assert.AreEqual("pour", b.History("Vinny")[0].Action);
            Assert.IsTrue(r.Timings.ContainsKey("llm_total_s"));
        }

        [Test]
        public void ActionCallNamesTheDrink()
        {
            // (2026-12-20 ordering by talking: the action call also names the menu drink; the menu is in its prompt)
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"grandma";
            llm.Lines.Enqueue(Line("One Grandma. She'd be ashamed of you."));
            var r = b.RespondAsync("Vinny", "Give me the strongest thing you've got", new BarState { Chips = 420 }, CancellationToken.None).Result;
            Assert.AreEqual("pour", r.Action);
            Assert.AreEqual("grandma", r.Drink);
            StringAssert.Contains("grandma (THE GRANDMA, 50 chips)", llm.Bodies[0]);
            var d = (GdDict<string, object?>)GdJson.Parse(llm.Bodies[0])!;
            var en = (List<object?>)Json.Path(d, "response_format", "json_schema", "schema", "properties", "drink", "enum")!;
            CollectionAssert.Contains(en, "suds");
            CollectionAssert.Contains(en, "");
            // a drink that isn't on the menu (or none) is ""
            var (b2, llm2) = Make();
            llm2.Action = "pour\", \"drink\": \"mojito";
            Assert.AreEqual("", b2.RespondAsync("V", "a mojito", new BarState { Chips = 9 }, CancellationToken.None).Result.Drink);
            var (b3, _) = Make();
            Assert.AreEqual("", b3.RespondAsync("V", "hi", new BarState(), CancellationToken.None).Result.Drink);
        }

        [Test]
        public void BadActionAndMoodFallBack()
        {
            var (b, llm) = Make();
            llm.Action = "dance";
            llm.Lines.Enqueue(Line("Mm. No.", "ecstatic"));
            var r = b.RespondAsync("A", "hi", new BarState(), CancellationToken.None).Result;
            Assert.AreEqual("none", r.Action);
            Assert.AreEqual("bored", r.Mood);
        }

        [Test]
        public void ParrotedLineIsRegeneratedWithFreshExamples()
        {
            var (b, llm) = Make();
            var before = new List<string>(b.Examples("V"));
            llm.Lines.Enqueue(Line("Another round? Bold of you to assume I've forgiven the last one."));
            llm.Lines.Enqueue(Line("Your luck called. It wants a divorce."));
            var r = b.RespondAsync("V", "another", new BarState { Chips = 10 }, CancellationToken.None).Result;
            Assert.AreEqual("Your luck called. It wants a divorce.", r.Say);
            Assert.AreEqual(1, r.Retries);
            Assert.AreEqual(3, llm.Bodies.Count);
            Assert.AreEqual(2, b.Examples("V").Count);
            Assert.AreNotEqual(llm.Bodies[1], llm.Bodies[2], "the retry uses a rebuilt prompt");
            _ = before;
        }

        [Test]
        public void ThreeRepeatsKeepTheLast()
        {
            var (b, llm) = Make();
            llm.LastLine = Line("Well, look who crawled back in. I kept your stool warm, mostly out of pity.");
            var r = b.RespondAsync("V", "hey", new BarState(), CancellationToken.None).Result;
            Assert.AreEqual(BartenderBrain.MaxTries + 1, llm.Bodies.Count);
            Assert.AreEqual(2, r.Retries);
            StringAssert.StartsWith("Well, look who crawled back in.", r.Say);
        }

        [Test]
        public void HerOwnRecentLinesCountAsRepeats()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Your luck called. It wants a divorce."));
            b.RespondAsync("V", "one", new BarState(), CancellationToken.None).Wait();
            llm.Lines.Enqueue(Line("Your luck called again. It wants a divorce."));
            llm.Lines.Enqueue(Line("Sit down before you fall down."));
            var r = b.RespondAsync("V", "two", new BarState(), CancellationToken.None).Result;
            Assert.AreEqual("Sit down before you fall down.", r.Say);
            // another player is a different conversation
            llm.Lines.Enqueue(Line("Your luck called. It wants a divorce."));
            Assert.AreEqual(0, b.RespondAsync("W", "one", new BarState(), CancellationToken.None).Result.Retries);
        }

        [Test]
        public void ExamplesStayFixedPerPlayer()
        {
            var (b, _) = Make();
            var a1 = b.Examples("A");
            Assert.AreEqual(2, a1.Count);
            CollectionAssert.AreEqual(a1, b.Examples("A"));
            Assert.AreNotEqual(a1[0], a1[1]);
            b.Forget("A");
            Assert.AreEqual(0, b.History("A").Count);
        }
    }

    public class ScriptedTests
    {
        [TestCase("Can I get a whiskey sour?", 100, "", "ask_menu")]
        [TestCase("A SUDS please", 100, "", "pour")]
        [TestCase("one grandma's punch", 20, "", "refuse")]
        [TestCase("just a water", 0, "", "pour")]
        [TestCase("put a coffee on my tab", 100, "", "refuse")]
        [TestCase("Can I get a drink?", 0, "", "refuse")]
        [TestCase("Another one, same again", 100, "gin", "slide_drink")]
        [TestCase("Another one", 0, "gin", "refuse")]
        [TestCase("Put it on my tab", 100, "", "refuse")]
        [TestCase("You've got gorgeous eyes", 100, "", "lean_in")]
        [TestCase("This dealer is cheating", 100, "", "wipe_glass")]
        [TestCase("I'm out, goodnight", 100, "", "none")]
        public void Intent(string text, long chips, string last, string action)
        {
            Assert.AreEqual(action, ScriptedBartender.Intent(text, new BarState { Chips = chips, LastOrder = last }));
        }

        [Test]
        public void ScriptedPourNamesTheDrink()
        {
            var s = new ScriptedBartender(Repo.Persona(), new GodotRng(2));
            var r = s.Reply("Hot sauce shot, darling", new BarState { Chips = 100 }, "t");
            Assert.AreEqual("pour", r.Action);
            Assert.AreEqual("hot", r.Drink);
            Assert.AreEqual("", s.Reply("hello", new BarState { Chips = 100 }, "t").Drink);
            var m = s.Reply("can i get a mojito", new BarState { Chips = 100 }, "t");
            Assert.AreEqual("ask_menu", m.Action);
            CollectionAssert.Contains(Repo.Persona().Scripted["ask_menu"].Lines, m.Say);
        }

        [Test]
        public void LinesRotateWithoutRepeats()
        {
            var p = Repo.Persona();
            var s = new ScriptedBartender(p, new GodotRng(9));
            int n = p.Scripted["refuse"].Lines.Count;
            var seen = new HashSet<string>();
            for (int i = 0; i < n; i++)
                Assert.IsTrue(seen.Add(s.ForAction("refuse", "t").Say), "no repeat within one pass");
            string last = "";
            for (int i = 0; i < 50; i++)
            {
                string say = s.ForAction("refuse", "t").Say;
                Assert.AreNotEqual(last, say, "never twice in a row");
                last = say;
            }
        }

        [Test]
        public void BarksAndAllLines()
        {
            var p = Repo.Persona();
            var s = new ScriptedBartender(p, new GodotRng(1));
            var b = s.Bark("won_big")!;
            Assert.AreEqual("amused", b.Mood);
            CollectionAssert.Contains(p.Events["won_big"].Lines, b.Say);
            Assert.IsNull(s.Bark("nope"));
            var all = ScriptedBartender.AllLines(p);
            Assert.Greater(all.Count, 30);
            Assert.AreEqual(all.Count, all.Distinct().Count());
            foreach (var l in all)
            {
                StringAssert.DoesNotContain("!", l);
                Assert.LessOrEqual(l.Split(' ').Length, p.MaxWords, l);
            }
        }
    }

    public class GovernorTests
    {
        [Test]
        public void ThreeInARowTrips()
        {
            var g = new StageGovernor();
            g.Report("llm", false);
            g.Report("llm", false);
            Assert.IsFalse(g.ShouldStepDown);
            g.Report("llm", false);
            Assert.IsTrue(g.ShouldStepDown);
            Assert.AreEqual("llm", g.Tripped);
            g.Reset();
            Assert.IsFalse(g.ShouldStepDown);
        }

        [Test]
        public void SuccessResetsTheStreakButTheWindowRemembers()
        {
            var g = new StageGovernor();
            foreach (var ok in new[] { false, true, false, true, false, true })
                g.Report("tts", ok);
            Assert.IsFalse(g.ShouldStepDown, "3 of 6 bad");
            g.Report("tts", false);
            Assert.IsFalse(g.ShouldStepDown, "still 3 of the last 6, 1 in a row");
            g.Report("tts", false);
            Assert.IsTrue(g.ShouldStepDown, "4 of the last 6 bad (2 in a row)");
            Assert.AreEqual("tts", g.Tripped);
        }

        [Test]
        public void TtsLimits()
        {
            var g = new StageGovernor();
            Assert.IsTrue(g.TtsOk(0.4, 5, 5));
            Assert.IsFalse(g.TtsOk(5, 5, 5), "first audio too late");
            Assert.IsFalse(g.TtsOk(0.4, 12, 5), "much slower than real time");
            Assert.IsTrue(g.ReportTime("stt", 1, 6));
            Assert.IsFalse(g.ReportTime("stt", 7, 6));
        }
    }
}
