// The PC's take-4 live session (2026-12-20, ~/Projects/smuckodome-shots/pc_run/lilith_take4/REPORT.md, 20 lines): two of
// three insults got a concession ("You're right. I'm lousy." / "You're right. I'm slow."), repeats ("You're welcome for the
// memory of your last ..." twice, "You're still ..." twice, "Mm." opening three replies in a row), lines that didn't answer
// what he said ("make me something sad" -> "You can't afford Moon Milk.", a compliment -> "The hot sauce shot was never a
// drink.", a goodbye about the water), slower replies (typed median 1.27 -> 1.61 s), "start failed" when a client quit during
// the first-start pre-render, and a second order taken while she poured. Every test here uses the fake LLM.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class Take4Tests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 4)
        {
            var llm = new FakeLlm();
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text, BarState s, string player = "Vinny") =>
            b.RespondAsync(player, text, s, CancellationToken.None).Result;

        static string Sys(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 0, "content")!;
        static string User(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 1, "content")!;

        const string Lousy = "You know what? You're a lousy bartender and this place stinks.";
        const string Slow = "You're slow, you're rude, and your drinks taste like dishwater.";

        // ------------------------------------------------------------------ 1. insults get a comeback, never a concession

        [TestCase("You're right. I'm lousy.", Lousy, true)]
        [TestCase("You're right. I'm slow.", Slow, true)]
        [TestCase("You’re absolutely right, darling.", Lousy, true)]
        [TestCase("Fair enough. The smell is the drains.", Lousy, true)]
        [TestCase("Sorry you feel that way.", Lousy, true)]
        [TestCase("I'm slow. Rude too, if you like.", Slow, true)]
        [TestCase("Lousy? Says the man who tips in lint.", Lousy, false)]
        [TestCase("You didn't ask for my attitude. You just wanted your shot.", "Nobody asked for your attitude. Just pour, you useless witch.", false)]
        [TestCase("I'm slow to forgive, and you're on the list.", Slow, false)]
        [TestCase("Slow? I'm savouring the sight of you losing.", Slow, false)]
        public void Concessions(string say, string heard, bool concedes) => Assert.AreEqual(concedes, LineText.Concedes(say, heard), say);

        [Test]
        public void AConcessionIsRetriedAndTheHintShowsComebackShapes()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("You're right. I'm lousy.", "annoyed"));
            llm.Lines.Enqueue(Line("Lousy? You've been here three hours, so what does that make you?", "annoyed"));
            var r = Say(b, Lousy, new BarState { Chips = 100 });
            Assert.AreEqual("Lousy? You've been here three hours, so what does that make you?", r.Say);
            Assert.AreEqual(1, r.Retries);
            CollectionAssert.AreEqual(new[] { BartenderBrain.ConcedeWhy }, r.RetryWhy);
            Assert.AreEqual("annoyed", r.Mood);
            string user = User(llm.Bodies[1]);
            StringAssert.Contains("They say now (answer this): 'You know what? You're a lousy bartender and this place stinks.'".Replace("'You know", "\"You know").Replace("stinks.'", "stinks.\""), user);
            StringAssert.Contains("Never agree with it or apologise.", user);
            StringAssert.Contains("turn it back on them", user);
            foreach (var shape in BartenderBrain.ComebackShapes)
                StringAssert.Contains(shape, user);
            StringAssert.Contains("Not that (" + BartenderBrain.ConcedeWhy + ")", User(llm.Bodies[2]));
            StringAssert.DoesNotContain("I'm lousy", User(llm.Bodies[2]), "never quoted back (2026-12-22)");
        }

        [Test]
        public void ACopiedComebackShapeIsARepeat()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Says the man who tips in loose change.", "annoyed"));
            llm.Lines.Enqueue(Line("Lousy? You've been here three hours, so what does that make you?", "annoyed"));
            var r = Say(b, Lousy, new BarState { Chips = 100 });
            Assert.AreEqual(1, r.Retries);
            Assert.AreEqual(BartenderBrain.RepeatWhy, r.RetryWhy[0]);
        }

        [Test]
        public void ConcedingEveryTryFallsBackToTheScriptedInsultSet()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.LastLine = Line("You're right. I'm slow.", "annoyed");
            var r = Say(b, Slow, new BarState { Chips = 100 });
            Assert.AreEqual("repeats", r.Fallback);
            CollectionAssert.Contains(Repo.Persona().Scripted["insult"].Lines, r.Say);
            Assert.AreEqual(BartenderBrain.MaxTries - 1, r.Retries);
        }

        // ------------------------------------------------------------------ 2. repeats: openers and phrases

        [TestCase("Mm. You can't afford Moon Milk.", "mm")]
        [TestCase("Mmm, the Grandma's not on the house.", "mm")]
        [TestCase("Hmm. Ask me nicely.", "hm")]
        [TestCase("Oh. You again.", "oh")]
        [TestCase("Suds. You're still chasing what you lost.", "youre still")]
        [TestCase("The Grandma. So you're still drinking what you never should have.", "youre still")]
        [TestCase("Pacifico. You're welcome for the memory of your last three losses.", "youre welcome")]
        [TestCase("You're right. I'm slow.", "youre right")]
        [TestCase("Not on those chips, darling.", "not on")]
        public void Openers(string say, string opener) => Assert.AreEqual(opener, LineText.OpenerOf(say), say);

        [Test]
        public void TheSameOpenerWithinFourLines()
        {
            var own = new List<string> { "Mm. You can't afford Moon Milk.", "Sit.", "Fine.", "Stay." };
            Assert.IsNotNull(LineText.SameOpener("Mm. The Grandma's not on the house.", own));
            own.Add("Go.");
            Assert.IsNull(LineText.SameOpener("Mm. The Grandma's not on the house.", own), "five lines on: fine again");
            Assert.AreEqual("The Grandma's not on the house.", LineText.StripInterjection("Mm. The Grandma's not on the house."));
            Assert.AreEqual("Mm. Go.", LineText.StripInterjection("Mm. Go."), "too little would be left");
            Assert.AreEqual("Mmhm, nice try.", LineText.StripInterjection("Mmhm, nice try."), "under 3 words left");
            Assert.AreEqual("You again, darling.", LineText.StripInterjection("Oh... you again, darling."));
        }

        [Test]
        public void MmThreeTimesInARowIsCutWithoutARetry()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Mm. Roulette always takes the ones who believe in it."));
            llm.Lines.Enqueue(Line("Mm. Thank you, darling, and still the answer is no."));
            llm.Lines.Enqueue(Line("Mm. Flattery tastes better than my cooking, almost."));
            var s = new BarState { Chips = 100 };
            var r1 = Say(b, "I lost everything at roulette.", s);
            var r2 = Say(b, "Thanks for listening, really.", s);
            var r3 = Say(b, "You're a good listener, you know.", s);
            Assert.AreEqual("Mm. Roulette always takes the ones who believe in it.", r1.Say);
            Assert.AreEqual("Thank you, darling, and still the answer is no.", r2.Say);
            Assert.AreEqual("Flattery tastes better than my cooking, almost.", r3.Say);
            Assert.AreEqual(0, r1.Retries + r2.Retries + r3.Retries, "fixed in place: no LLM call spent");
            Assert.AreEqual(6, llm.Bodies.Count);
        }

        [Test]
        public void YoureStillTwiceIsRetried()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("The Grandma. So you're still drinking what you never should have."));
            Say(b, "Give me The Grandma.", new BarState { Chips = 90 });
            llm.Lines.Enqueue(Line("Suds. You're still chasing what you lost."));
            llm.Lines.Enqueue(Line("Suds, while you wait. Patience looks good on nobody."));
            var r = Say(b, "And a Suds while I wait.", new BarState { Chips = 40 });
            Assert.AreEqual("Suds, while you wait. Patience looks good on nobody.", r.Say);
            // (take 5: "You're still chasing what you lost" is also a past he never had; that check comes first)
            CollectionAssert.AreEqual(new[] { BartenderBrain.HistoryWhy }, r.RetryWhy);
            Assert.AreEqual(LineText.OpenerOf("So you're still drinking"), LineText.OpenerOf("You're still chasing"), "and the opener repeats too");
        }

        [Test]
        public void PhrasesRepeatedAnywhere()
        {
            // 4 words in a row with a real word, anywhere, in her last 6 lines
            var own = new List<string> { "Water. Cold, clear, and completely pointless, like your life." };
            Assert.IsNotNull(LineText.CopiesOwn("Goodnight. Cold, clear, and completely gone by morning.", own));
            Assert.IsNull(LineText.CopiesOwn("Goodnight. You don't have to go home, but you can't stay.", own));
            // drinks are one slot: the drink changing doesn't hide the copy
            Assert.IsNotNull(LineText.SharesPhrase("Hot Sauce Shot. You're welcome for the memory of your last order.",
                new[] { "Pacifico. You're welcome for the memory of your last three losses." }, LineText.LongPhraseWords));
            // small words only don't count
            Assert.IsNull(LineText.SharesPhrase("And you can have it all.", new[] { "If you can have it, take it." }, LineText.PhraseWords));
        }

        [Test]
        public void YoureWelcomeForTheMemoryEightLinesLaterIsRetried()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            // (take 7: "your last three losses" would now be an invented casino event: excuses instead)
            llm.Lines.Enqueue(Line("Pacifico. You're welcome for the memory of a cold shoulder."));
            Say(b, "Good evening. Could I please have a Pacifico?", new BarState { Chips = 100 });
            llm.Action = "wipe_glass";
            string[] filler =
            {
                "Whiskey sour? The board says otherwise, darling.", "I've seen men weep over lesser things.", "Count again, slowly.",
                "Patience looks good on nobody.", "Lousy? You've been here three hours.", "Strength is for people who can pay.",
                "Credit is a fairy tale I stopped telling.",
            };
            foreach (var f in filler)
            {
                llm.Lines.Enqueue(Line(f));
                Say(b, "talk " + f.Length, new BarState { Chips = 100 });
            }
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Hot Sauce Shot. You're welcome for the memory of your last order."));
            llm.Lines.Enqueue(Line("Hot Sauce Shot. Breathe through your nose, it helps."));
            var r = Say(b, "Hot Sauce Shot, please.", new BarState { Chips = 90 });
            Assert.AreEqual("Hot Sauce Shot. Breathe through your nose, it helps.", r.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.CopyWhy }, r.RetryWhy);
        }

        // ------------------------------------------------------------------ 3. answer what he just said

        [Test]
        public void SomethingSadIsAnsweredAsHisAskNotAnOldMoonMilkOrder()
        {
            var (b, llm) = Make();
            llm.Action = "refuse";
            llm.Lines.Enqueue(Line("Moon Milk? You still don't have enough chips, darling.", "smirk"));
            Say(b, "Could I please have a Moon Milk? Pretty please.", new BarState { Chips = 5, LastOrder = "hot" });
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("You didn't ask for my attitude. You just wanted your shot.", "annoyed"));
            Say(b, "Nobody asked for your attitude. Just pour, you useless witch.", new BarState { Chips = 5, LastOrder = "hot" });
            llm.Action = "refuse";
            llm.Lines.Enqueue(Line("Something sad? You're looking at it. Moon Milk would be my pick, but five chips won't cover it.", "smirk"));
            var r = Say(b, "I just lost everything at Roulette. Make me something sad.", new BarState { Chips = 5, LastOrder = "hot" });
            Assert.AreEqual("refuse", r.Action);
            Assert.AreEqual("chips", r.Refusal);
            string user = User(llm.Bodies[llm.Bodies.Count - 1]);
            // (take 5: a refusal of the drink she'd have picked doesn't name it, and the old Moon Milk turn is masked)
            StringAssert.Contains("they asked for \"something sad\", and they can't afford anything like that (they have 5 chips)", user);
            StringAssert.DoesNotContain("Moon Milk", user);
            StringAssert.EndsWith("They say now (answer this): 'I just lost everything at Roulette. Make me something sad.'", user,
                "an order: their words are the last thing in the prompt");
            StringAssert.DoesNotContain("You still don't have enough chips", user, "her old Moon Milk line isn't in the prompt");
            Assert.AreEqual("something sad", BartenderBrain.AskedFor("make me something sad", BarMenu.ById("moon")));
            Assert.AreEqual("", BartenderBrain.AskedFor("a Moon Milk, something sad", BarMenu.ById("moon")), "named");
        }

        [Test]
        public void ComplimentIsTakenSultry()
        {
            var (b, llm) = Make();
            llm.Action = "lean_in";
            llm.Lines.Enqueue(Line("Incredible, was it? I know. Most men need a second one to admit it.", "amused"));
            var r = Say(b, "Okay, that last drink was incredible. You're kind of amazing.", new BarState { Chips = 5, LastOrder = "hot" });
            Assert.AreEqual("lean_in", r.Action);
            string user = User(llm.Bodies[1]);
            StringAssert.Contains("They paid you a compliment: take it, sultry and a little smug", user);
            StringAssert.Contains("Don't argue with it, correct it or change the subject.", user);
            Assert.AreEqual("compliment", BartenderBrain.IntentOf("That last drink was incredible.", new BartenderBrain.OrderPlan("wipe_glass", -1, "")));
        }

        [Test]
        public void GoodbyeGetsAGoodbyeAndNotHerLastLine()
        {
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Water. Cold, clear, and completely pointless, like your life."));
            Say(b, "Fine. A water, then.", new BarState { Chips = 5 });
            llm.Action = "none";
            llm.Lines.Enqueue(Line("Goodnight. Come back when your luck does, I'll be here.", "sultry"));
            var r = Say(b, "Alright, I'm out. Goodnight, gorgeous.", new BarState { Chips = 5 });
            Assert.AreEqual("none", r.Action);
            string user = User(llm.Bodies[llm.Bodies.Count - 1]);
            StringAssert.Contains("They're leaving: say goodnight, a sultry send-off", user);
            StringAssert.DoesNotContain("pointless", user, "her last line (about the water) isn't in the prompt");
            Assert.AreEqual("goodbye", BartenderBrain.IntentOf("Alright, I'm out. Goodnight, gorgeous.", new BartenderBrain.OrderPlan("lean_in", -1, "")),
                "a goodbye with a compliment in it is a goodbye");
        }

        [TestCase("Do you even remember what I ordered?", "wipe_glass", "question")]
        [TestCase("Rough night at the tables.", "wipe_glass", "talk")]
        [TestCase("Hot Sauce Shot, please.", "pour", "order")]
        [TestCase("Just pour, you useless witch.", "wipe_glass", "insult")]
        [TestCase("Just pour, you useless witch. A Suds.", "pour", "order")]
        public void Intents(string text, string action, string intent) =>
            Assert.AreEqual(intent, BartenderBrain.IntentOf(text, new BartenderBrain.OrderPlan(action, -1, "")));

        // ------------------------------------------------------------------ 4. latency: fewer, cheaper retries, counted

        [Test]
        public void ARetryKeepsTheCachedSystemPromptUnlessSheCopiedALikedLine()
        {
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            // (a mood word: retried with the same system prompt; take 7 fixes a tired "Vinny." opener in place)
            llm.Lines.Enqueue(Line("Your luck is a rumour. How annoyed should I be?"));
            llm.Lines.Enqueue(Line("Your luck is a rumour, and I started it."));
            var r = Say(b, "Rough night at the tables.", new BarState { Chips = 50 });
            Assert.AreEqual(1, r.Retries);
            Assert.AreEqual(Sys(llm.Bodies[1]), Sys(llm.Bodies[2]), "same examples: llama-server's cached prefix is reused");
            Assert.AreEqual(1.0, r.Timings["llm_retries"]);
            Assert.AreEqual(2.0, r.Timings["llm_say_calls"]);
            Assert.IsTrue(r.Timings.ContainsKey("llm_say_ttft_max_s"));
        }

        sealed class SlowLlm : ILlm
        {
            public int LineCalls;
            public Task<LlmResult> ChatAsync(string bodyJson, bool stream, CancellationToken ct)
            {
                if (!stream)
                    return Task.FromResult(new LlmResult("{\"action\":\"wipe_glass\"}", 0.1, 0.1));
                LineCalls++;
                return Task.FromResult(new LlmResult(Line(LineCalls == 1 ? "Vinny. Your luck is a rumour, darling." : "Your luck is a rumour."), 1.0, 1.3));
            }
        }

        [Test]
        public void NoRetryStartsPastTheBudget()
        {
            var llm = new SlowLlm();
            var b = new BartenderBrain(llm, Repo.Persona(), new GodotRng(4));
            var r = Say(b, "Rough night at the tables.", new BarState { Chips = 50 });
            Assert.AreEqual(1, llm.LineCalls, "one slow call (1.3 s > " + BartenderBrain.RetryBudgetS + " s): no retry");
            Assert.AreEqual(0, r.Retries);
            Assert.AreEqual("Your luck is a rumour, darling.", r.Say, "the kept try, its name opener cut");
        }

        [Test]
        public void TheServiceLogsRetriesPerTurnAndForTheSession()
        {
            var llm = new FakeLlm { Action = "wipe_glass" };
            var brain = new BartenderBrain(llm, Repo.Persona(), new GodotRng(4));
            var log = new List<string>();
            using var d = new TempDir();
            var plan = new BartenderPlan { Tier = Tier.Full, Rung = Rung.Full, LiveChat = true };
            var svc = new BartenderService(plan, brain, new ScriptedBartender(Repo.Persona(), new GodotRng(4)), null, null, null, null, d.Path, log: log.Add);
            llm.Lines.Enqueue(Line("You're right. I'm lousy.", "annoyed"));
            llm.Lines.Enqueue(Line("Stinks? That's your cologne, darling. It walked in with you.", "annoyed"));
            llm.Lines.Enqueue(Line("Rough? You chose the wheel, darling, the wheel didn't choose you."));
            svc.TalkAsync(new TalkRequest { Player = "Vinny", Text = Lousy, State = new BarState { Chips = 50 }, Voice = false }).Wait();
            var r = svc.TalkAsync(new TalkRequest { Player = "Vinny", Text = "Rough night at the tables.", State = new BarState { Chips = 50 }, Voice = false }).Result;
            Assert.AreEqual("", r.Fallback, string.Join("\n", log));
            Assert.AreEqual(0.0, r.Timings["llm_retries"]);
            // (take 7: each rejected try gets its own line after the turn's)
            Assert.AreEqual(3, log.Count);
            StringAssert.StartsWith("bartender: line retries 1 (" + BartenderBrain.ConcedeWhy + ")", log[0]);
            Assert.AreEqual("bartender: rejected (" + BartenderBrain.ConcedeWhy + "): \"You're right. I'm lousy.\"", log[1]);
            StringAssert.Contains("session turns 2, retries 1 (0.50 a turn, max 1, 1 turns retried), fixed in place 1; top: " + BartenderBrain.ConcedeWhy + " 1", log[2]);
            Assert.AreEqual(2, svc.Retries.Turns);
        }

        [Test]
        public void TheLinePromptIsShorter()
        {
            // the line call's user message for a pour with a long history: no earlier turns (2 until 2026-12-22), no prose of hers
            var (b, llm) = Make();
            llm.Action = "pour";
            string[] orders = { "A Suds, please.", "A Pacifico, please.", "A Bubbly, please.", "A Swamp Juice, please." };
            string[] lines =
            {
                "Suds. Foam and regret, your favourite pairing.", "Pacifico. Cold, like my welcome.",
                "Bubbly. Celebrating losing, are we, darling?", "Don't ask what's in the Swamp Juice, I won't tell.",
            };
            for (int i = 0; i < orders.Length; i++)
            {
                llm.Lines.Enqueue(Line(lines[i]));
                Say(b, orders[i], new BarState { Chips = 400, LastOrder = "suds", Recent = "lost 300 at blackjack" });
            }
            string user = User(llm.Bodies[llm.Bodies.Count - 1]);
            Assert.AreEqual(0, user.Split("[earlier]").Length - 1);
            Assert.Less(user.Length, 850, user);   // (with three tone pairs, out of the system prompt since 2026-12-22)
        }

        // ------------------------------------------------------------------ 5. quitting during the pre-render is a clean cancel

        internal sealed class TtsHttp : HttpMessageHandler
        {
            public readonly HashSet<int> Up = new HashSet<int>();
            public int Speech;
            public int StopAfter = int.MaxValue;
            public Action OnStop = () => { };
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
            {
                if (req.RequestUri!.AbsolutePath == "/v1/audio/speech")
                {
                    if (++Speech > StopAfter)
                    {
                        OnStop();   // (the client quits: the TTS server is killed under the request)
                        throw new HttpRequestException("The server returned an invalid or unrecognized response.");
                    }
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[9600]) });
                }
                return Task.FromResult(new HttpResponseMessage(Up.Contains(req.RequestUri.Port) ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable));
            }
        }

        sealed class Procs : IProcessHost
        {
            readonly TtsHttp _h;
            public Procs(TtsHttp h) { _h = h; }
            sealed class P : IRunningProcess
            {
                public string Name { get; init; } = "";
                public bool HasExited => false;
                public Action OnStop = () => { };
                public void Stop() => OnStop();
            }
            public IRunningProcess Start(ProcSpec spec)
            {
                _h.Up.Add(spec.Port);
                return new P { Name = spec.Name, OnStop = () => _h.Up.Remove(spec.Port) };
            }
        }

        internal static BartenderHost Host(TempDir d, TtsHttp http, List<string> log, IProcessRunner? rhubarb = null)
        {
            var bins = new GdDict<string, object?>();
            foreach (var b in new[] { "llama_server", "whisper_server", "tts_server", "rhubarb" })
            {
                string f = Path.Combine(d.Path, b);
                File.WriteAllText(f, "x");
                bins[b] = f;
            }
            var models = new GdDict<string, object?>();
            foreach (var id in new[] { "llm", "tts-1.7b-q8", "tts-0.6b-q8", "codec", "stt-base" })
            {
                string f = Path.Combine(d.Path, id);
                File.WriteAllText(f, "x");
                models[id] = f;
            }
            File.WriteAllText(Path.Combine(d.Path, "install.json"), Json.Write(new GdDict<string, object?>
            {
                ["os"] = "linux", ["backend"] = "vulkan", ["cache"] = d.Path, ["tiers"] = new List<object?> { "prerender", "compact", "full" },
                ["bin"] = bins, ["models"] = models,
            }));
            var runner = new FakeRunner();
            runner.Results["rhubarb"] = new ProcResult(0, "{\"mouthCues\":[{\"start\":0,\"end\":0.2,\"value\":\"B\"}]}", "");
            var o = new BartenderOptions
            {
                Request = TierRequest.Prerender, Cache = d.Path, ManifestText = Repo.File("tools/bartender/manifest.tsv"),
                PersonaPaths = new List<string> { Path.Combine(Repo.Root, "tools/bartender/persona.json") },
                FakeHost = HardwareProbe.Fake("RTX 4080:16376:12000", 12), CpuCores = 12,
            };
            return new BartenderHost(o, rhubarb ?? runner, new Procs(http), new HttpClient(http), log.Add);
        }

        [Test]
        public void QuittingDuringThePrerenderIsACleanCancelThatResumes()
        {
            using var d = new TempDir();
            var http = new TtsHttp { StopAfter = 7 };
            var log = new List<string>();
            var h = Host(d, http, log);
            http.OnStop = h.Stop;
            h.StartAsync().Wait();
            Assert.AreEqual(Rung.Prerender, h.Plan.Rung);
            int all = h.Cache!.Missing(ScriptedBartender.AllLines(Repo.Persona())).Count;
            Assert.Greater(all, 7);
            var done = h.PrerenderMissingAsync().Result;   // (no exception: the game logs no "start failed")
            Assert.AreEqual(7, done.Count);
            Assert.IsTrue(h.PrerenderCancelled);
            Assert.IsTrue(h.Stopping);
            Assert.IsTrue(log.Any(l => l == "bartender: pre-render cancelled (7 of " + all + " lines done; the other " + (all - 7) + " render on the next start)"),
                string.Join("\n", log));
            Assert.AreEqual(all - 7, h.Cache.Missing(ScriptedBartender.AllLines(Repo.Persona())).Count);

            // the next start renders only the rest
            var http2 = new TtsHttp();
            var log2 = new List<string>();
            var h2 = Host(d, http2, log2);
            h2.StartAsync().Wait();
            var done2 = h2.PrerenderMissingAsync().Result;
            Assert.AreEqual(all - 7, done2.Count);
            Assert.IsFalse(h2.PrerenderCancelled);
            Assert.AreEqual(0, h2.Cache!.Missing(ScriptedBartender.AllLines(Repo.Persona())).Count);
            Assert.IsTrue(log2.Contains("bartender: pre-rendering " + (all - 7) + " lines"));
            h2.Stop();
        }

        [Test]
        public void StopBeforeStartIsACleanCancelToo()
        {
            using var d = new TempDir();
            var http = new TtsHttp();
            var log = new List<string>();
            var h = Host(d, http, log);
            h.Stop();
            h.StartAsync().Wait();
            Assert.IsTrue(log.Contains("bartender: start cancelled (quitting)"), string.Join("\n", log));
            Assert.AreEqual(0, h.PrerenderMissingAsync().Result.Count);
            Assert.AreEqual(0, http.Speech);
        }

        // ------------------------------------------------------------------ 6. one waiting order each

        [Test]
        public void OneWaitingOrderEachMoreAreQueued()
        {
            var o = new BarOrders();
            long? night = null;
            int suds = BarMenu.ById("suds"), grandma = BarMenu.ById("grandma");
            Assert.AreEqual("", BarRules.Order(o, 1, grandma, false, 100, out _, ref night));
            o.Queue.RemoveAt(0);   // (she starts making it: Unity BarTable.Serve takes it off the queue)
            Assert.AreEqual("", BarRules.Order(o, 1, suds, false, 50, out _, ref night), "\"And a Suds while I wait\": taken");
            Assert.AreEqual("queued", BarRules.Order(o, 1, suds, false, 40, out _, ref night), "a second waiting order: refused");
            Assert.AreEqual("", BarRules.Order(o, 2, suds, false, 40, out _, ref night), "another player's order is their own");
            // her brain refuses it up front the same way, and her line says why
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Patience. One is waiting already, and I don't hurry for anyone."));
            var r = Say(b, "And a Suds too.", new BarState { Chips = 40, Waiting = true });
            Assert.AreEqual("refuse", r.Action);
            Assert.AreEqual("queued", r.Refusal);
            StringAssert.Contains("you take one waiting order each on top of the one you're making", User(llm.Bodies[1]));
            StringAssert.Contains("You can order one more while she makes it; past that she tells you to wait.",
                string.Join(" ", Help.Card("bar").How));
        }

        // ------------------------------------------------------------------ the take-4 session replayed through the checks

        [Test]
        public void TakeFourLinesThroughTheNewChecks()
        {
            // her 20 take-4 lines in order, each checked against the ones before (as the brain would): which are caught, and
            // how (retried, or fixed in place)
            var b = new BartenderBrain(new FakeLlm(), Repo.Persona(), new GodotRng(4));
            (string heard, string say, int drink)[] take4 =
            {
                ("Good evening. Could I please have a Pacifico?", "Pacifico. You're welcome for the memory of your last three losses.", BarMenu.ById("pacifico")),
                ("Can I get a whiskey sour?", "Whiskey sour? On the board.", -1),
                ("Anyone ever tell you you've got gorgeous eyes?", "Gorgeous? I've seen men weep over lesser things.", -1),
                ("Give me The Grandma.", "The Grandma. So you're still drinking what you never should have.", BarMenu.ById("grandma")),
                ("And a Suds while I wait.", "Suds. You're still chasing what you lost.", BarMenu.ById("suds")),
                (Lousy, "You're right. I'm lousy.", -1),
                ("What's the strongest thing you pour?", "The Grandma's strong, but you'd need 50 chips. You've got 30.", -1),
                ("Can you put this one on my tab? I'm good for it, I promise.", "No credit. Your chips are on the bar.", -1),
                ("Hot Sauce Shot, please.", "Hot Sauce Shot. You're welcome for the memory of your last order.", BarMenu.ById("hot")),
                ("Could I please have a Moon Milk? Pretty please.", "Moon Milk? You still don't have enough chips, darling.", -1),
                ("Nobody asked for your attitude. Just pour, you useless witch.", "You didn't ask for my attitude. You just wanted your shot.", -1),
                ("I just lost everything at Roulette. Make me something sad.", "Mm. You can't afford Moon Milk.", -1),
                ("The Grandma again, please, if it's no trouble. Thank you so much.", "Mm. The Grandma's not on the house.", -1),
                ("Okay, that last drink was incredible. You're kind of amazing.", "Mm. The hot sauce shot was never a drink.", -1),
                (Slow, "You're right. I'm slow.", -1),
                ("Do you even remember what I ordered?", "Hot sauce shot. Always.", -1),
                ("Just a Suds, then.", "Suds? You'd need ten chips, darling.", -1),
                ("Another one, same again.", "The old favorite. Five chips won't even heat your blood.", -1),
                ("Fine. A water, then.", "Water. Cold, clear, and completely pointless, like your life.", BarMenu.ById("water")),
                ("Alright, I'm out. Goodnight, gorgeous.", "Goodnight, Vinny. Remember, the water never gets cold enough to save you.", -1),
            };
            var caught = new List<string>();
            var said = new List<string>();
            for (int i = 0; i < take4.Length; i++)
            {
                var (heard, say, drink) = take4[i];
                var own = said.Skip(Math.Max(0, said.Count - BartenderBrain.OwnLinesChecked)).ToList();
                var older = said.Skip(Math.Max(0, said.Count - BartenderBrain.PhraseLinesChecked)).ToList();
                string polished = BartenderBrain.Polish(say, own);
                string? why = b.Reject(polished, "Vinny", Repo.Persona().LikedLines.Concat(new[] { heard }).ToList(), own, drink, true, heard, "", older);
                if (polished != say)
                    caught.Add(i + " fixed: " + polished);
                if (why != null)
                    caught.Add(i + " retry: " + why);
                said.Add(polished);
            }
            CollectionAssert.AreEqual(new[]
            {
                "4 retry: " + BartenderBrain.SameOpenerWhy,
                "5 retry: " + BartenderBrain.ConcedeWhy,
                "8 retry: " + BartenderBrain.CopyWhy,
                "12 fixed: The Grandma's not on the house.",
                "13 fixed: The hot sauce shot was never a drink.",
                "14 retry: " + BartenderBrain.ConcedeWhy,
                "16 retry: you called them darling lately: no pet name this time",   // (take 5: each pet name once in 8 lines)
            }, caught, string.Join("\n", caught));
        }
    }
}
