// The PC's take-7 live session (2026-12-20, ~/Projects/smuckodome-shots/pc_run/lilith_take7/REPORT.md, 20 lines + 7 drinking
// lines): the voice is clean, the goodnight is real, the moods are good. Left: three calm history claims got through ("your first
// bet tonight", "a rare win in the poker room", "You asked for something worse last time."), no buzz reaction at buzz 59, a cut-off
// refusal that never said no ("Another Grandma. You're still dancing on the edge of oblivion, aren't you?"), and retries up to 0.40
// a turn, mostly "a repeat" on refusals for chips (every one says "five chips"). Every test uses fakes.
using System;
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
    public class Take7Tests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 7)
        {
            var llm = new FakeLlm();
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text, BarState s, string player = "Vinny") =>
            b.RespondAsync(player, text, s, CancellationToken.None).Result;

        static string Sys(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 0, "content")!;
        static string User(string body) => (string)Json.Path((GdDict<string, object?>)GdJson.Parse(body)!, "messages", 1, "content")!;

        static int D(string id) => BarMenu.ById(id);

        // ------------------------------------------------------------------ 1. calm history claims

        [Test]
        public void InventedCasinoEventsAreClaims()
        {
            // #0: his first words, a Pacifico; #2: a compliment. Neither bet nor win ever happened.
            var first = new TonightFacts { Turns = 0, Now = "Good evening. Could I please have a Pacifico?", Drink = D("pacifico"), Served = { D("pacifico") } };
            var c0 = LineText.HistoryClaim("Pacifico. So bold, so reckless, just like your first bet tonight.", first);
            Assert.IsNotNull(c0);
            StringAssert.Contains("your first bet", c0!.Value.Text);
            var eyes = new TonightFacts { Turns = 2, Heard = { "Good evening. Could I please have a Pacifico?", "Can I get a whiskey sour?" },
                Now = "Anyone ever tell you you've got gorgeous eyes?" };
            Assert.IsNotNull(LineText.HistoryClaim("Darling, you've seen my eyes and still called them gorgeous? I'd say that's a rare win in the poker room.", eyes));
            Assert.IsNotNull(LineText.HistoryClaim("You lost it all and still want a smile?", eyes));
            Assert.IsNotNull(LineText.HistoryClaim("Your winnings won't cover my smile.", eyes));

            // true when his words or the game said so
            var lost = eyes with { Heard = new List<string> { "I just lost everything at Roulette. Make me something sad." } };
            Assert.IsNull(LineText.HistoryClaim("You lost it all at the wheel and still want a smile?", lost));
            Assert.IsNull(LineText.HistoryClaim("Your losing streak needs a drink.", eyes with { Recent = "lost 300 at blackjack" }));
            // ...and when she snaps, anything goes (owner, 2026-12-20)
            Assert.IsNull(LineText.HistoryClaim("Says the man who lost his shirt at poker.", eyes with { Snapping = true }));

            // not events: a simile, "won't", an idiom, gambling talk about the house
            Assert.IsNull(LineText.HistoryClaim("You look like a man who's just won a bet he didn't know he was in.", eyes));
            Assert.IsNull(LineText.HistoryClaim("A winner. Enjoy it, it won't happen again.", eyes with { Recent = "won big" }));
            Assert.IsNull(LineText.HistoryClaim("You've lost your mind, darling.", eyes));
            Assert.IsNull(LineText.HistoryClaim("Credit, from me? You must have hit your head on the roulette wheel.", eyes));
            Assert.IsNull(LineText.HistoryClaim("Careful. Flattery is the only thing you're worse at than blackjack.", eyes));
        }

        [Test]
        public void LastTimeOnARefusalIsAClaimAndSoIsAnInventedAsk()
        {
            // #16 "Just a Suds, then." refused for chips: Suds really was ordered before (#4), so "last time" used to pass
            var suds = new TonightFacts { Turns = 16, Now = "Just a Suds, then.", Drink = D("suds"), Refusal = "chips", Asked = { D("pacifico"), D("grandma"), D("suds") },
                Refusals = { "chips", "credit", "chips" } };
            var c = LineText.HistoryClaim("No, darling. You asked for something worse last time.", suds);
            Assert.IsNotNull(c);
            Assert.AreEqual("You asked for", c!.Value.Text, "the invented ask is the first claim");
            Assert.IsNotNull(LineText.HistoryClaim("No, darling. Same as last time.", suds), "\"last time\" on a refusal");
            Assert.IsNull(LineText.HistoryClaim("Suds, just like last time.", suds with { Refusal = "", Served = new List<int> { D("suds") } }), "a real repeat pour still may");
            // what he really asked for may be quoted back
            Assert.IsNull(LineText.HistoryClaim("You asked for something sad. This is it.", suds with { Heard = new List<string> { "Make me something sad." }, Refusal = "" }));
            Assert.IsNull(LineText.HistoryClaim("You ordered a hot sauce shot. You didn't even finish it.",
                new TonightFacts { Turns = 15, Now = "Do you even remember what I ordered?", Asked = { D("hot") }, Served = { D("hot") } }), "#15, true");
        }

        [Test]
        public void TheLikedLineThatTaughtItIsNoLongerAnExample()
        {
            var (b, _) = Make();
            const string worse = "No, you didn't order that. You ordered something worse, and I saved you from yourself. You're welcome.";
            CollectionAssert.Contains(Repo.Persona().LikedLines, worse, "it stays a liked line (the repeat pool)");
            CollectionAssert.DoesNotContain(b.ExamplePool(), worse);
            Assert.GreaterOrEqual(b.ExamplePool().Count, 8);
        }

        [Test]
        public void StillNeedsTheStateRightAfterIt()
        {
            var f = new TonightFacts { Turns = 5, Now = "One more Grandma, sweetheart. Just one." };
            Assert.IsNotNull(LineText.HistoryClaim("You're still dancing on the edge of oblivion, aren't you?", f), "take 7 passed it on its \"on\"");
            Assert.IsNull(LineText.HistoryClaim("So why are you still here?", f));
            Assert.IsNull(LineText.HistoryClaim("You're still standing. Impressive.", f));
            Assert.IsNotNull(LineText.HistoryClaim("You're still drunk, darling.", f), "drunk while sober");
            Assert.IsNull(LineText.HistoryClaim("You're still drunk, darling.", f with { Buzz = "BUZZED" }));
            var broke = f with { Refusals = new List<string> { "chips" } };
            Assert.IsNull(LineText.HistoryClaim("You still can't afford it.", broke));
        }

        [Test]
        public void ACalmLineWithAnInventedBetIsFixedInPlaceOrRetried()
        {
            // in place: the clause goes
            var (b, llm) = Make();
            llm.Action = "pour";
            llm.Lines.Enqueue(Line("Pacifico. Cold and bold, just like your first bet tonight."));
            var r = Say(b, "Good evening. Could I please have a Pacifico?", new BarState { Chips = 100 });
            Assert.AreEqual("Pacifico. Cold and bold.", r.Say);
            CollectionAssert.AreEqual(new[] { "history: your first bet" }, r.Fixed);
            Assert.AreEqual(0, r.Retries);

            // can't be cut: retried
            var (b2, llm2) = Make();
            llm2.Action = "pour";
            llm2.Lines.Enqueue(Line("Pacifico. Just like your first bet tonight."));
            llm2.Lines.Enqueue(Line("Pacifico. Cold, golden, and far too honest for you."));
            var r2 = Say(b2, "Good evening. Could I please have a Pacifico?", new BarState { Chips = 100 });
            Assert.AreEqual("Pacifico. Cold, golden, and far too honest for you.", r2.Say);
            CollectionAssert.AreEqual(new[] { BartenderBrain.HistoryWhy }, r2.RetryWhy);
        }

        [Test]
        public void TheFactsRuleNamesBets()
        {
            StringAssert.Contains("claim no past or bets they don't show", Prompts.FactsRule);
            Assert.Less(Prompts.PersonaSystem(Repo.Persona(), new List<string> { "L1", "L2" }).Length, 1500, "still short");
        }

        [Test]
        public void ScriptedLinesKeepTheirPlaces()
        {
            // no scripted or event line newly reads as a claim on a calm turn with nothing known (their wording is unchanged)
            var p = Repo.Persona();
            var claims = new List<string>();
            foreach (var kv in p.Scripted)
                if (kv.Key != "insult" && kv.Key != "refuse_credit")
                    foreach (var l in kv.Value.Lines)
                        if (LineText.CasinoEvent(l, new TonightFacts()) != null)
                            claims.Add(kv.Key + ": " + l);
            foreach (var kv in p.Events)
                foreach (var l in kv.Value.Lines)
                    if (LineText.CasinoEvent(l, new TonightFacts { Recent = kv.Key.Replace('_', ' ') }) != null)
                        claims.Add("event " + kv.Key + ": " + l);
            CollectionAssert.IsEmpty(claims);
        }

        // ------------------------------------------------------------------ 2a. buzz: tease him sometimes

        [Test]
        public void NoBuzzHintWhenSober()
        {
            var (b, llm) = Make();
            llm.Action = "lean_in";
            llm.Lines.Enqueue(Line("You look like trouble I'd charge extra for."));
            Say(b, "Whoa. How do I look right now? Be honest.", new BarState { Chips = 200 });
            StringAssert.DoesNotContain("They've been drinking", User(llm.Bodies[1]));
            Say(b, "Whoa. How do I look right now? Be honest.", new BarState { Chips = 200, Buzz = "SOBER" });
            StringAssert.DoesNotContain("They've been drinking", User(llm.Bodies.Last()));
        }

        [Test]
        public void TheFirstLineAtANewLevelTeasesHisBuzzThenSometimes()
        {
            var (b, llm) = Make();
            llm.Action = "lean_in";
            var buzzed = new BarState { Chips = 200, LastOrder = "grandma", Buzz = "BUZZED", CutOff = true };
            llm.Lines.Enqueue(Line("Honest? You're swaying like a lantern in a storm, and it suits you."));
            Say(b, "Whoa. How do I look right now? Be honest.", buzzed);
            string user = User(llm.Bodies[1]);
            StringAssert.Contains(BartenderBrain.BuzzHint("BUZZED"), user, "take 7 #25: just woke at buzz 59");
            StringAssert.Contains("how drunk: buzzed", user);
            Assert.AreEqual(Sys(llm.Bodies[1]), Sys(llm.Bodies[1]), "the hint is in the user message: the cached system prompt stays");
            StringAssert.DoesNotContain("drinking", Sys(llm.Bodies[1]));

            // the same level again: now and then, not every line
            int hinted = 0, turns = 12;
            for (int i = 0; i < turns; i++)
            {
                llm.Lines.Enqueue(Line("Line number " + i + " about the weather and the moon."));
                int before = llm.Bodies.Count;
                Say(b, "Tell me something " + i + ".", buzzed);
                if (User(llm.Bodies[before + 1]).Contains("They've been drinking"))
                    hinted++;
            }
            Assert.That(hinted, Is.GreaterThan(0).And.LessThan(turns), "sometimes: " + hinted + " of " + turns);

            // a level up is news again
            llm.Lines.Enqueue(Line("Now you're a puddle with a pulse."));
            int n = llm.Bodies.Count;
            Say(b, "What about now?", buzzed with { Buzz = "WASTED" });
            StringAssert.Contains(BartenderBrain.BuzzHint("WASTED"), User(llm.Bodies[n + 1]));
        }

        [Test]
        public void BuzzLevelsByName()
        {
            Assert.AreEqual(0, BartenderBrain.BuzzLevel(""));
            Assert.AreEqual(0, BartenderBrain.BuzzLevel("SOBER"));
            Assert.AreEqual(1, BartenderBrain.BuzzLevel("tipsy"));
            Assert.AreEqual(2, BartenderBrain.BuzzLevel("BUZZED"));
            Assert.AreEqual(4, BartenderBrain.BuzzLevel("LEGLESS"));
            Assert.AreEqual(0, BartenderBrain.BuzzLevel("nonsense"));
        }

        // ------------------------------------------------------------------ 2b. the cut-off says so

        const string Take7Cut = "Another Grandma. You're still dancing on the edge of oblivion, aren't you?";

        static BarState Cut => new BarState { Chips = 200, LastOrder = "grandma", Buzz = "BUZZED", CutOff = true, Tab = 195 };

        [Test]
        public void ACutOffRefusalMustSayItsACutOff()
        {
            Assert.IsFalse(LineText.SaysCutOff(Take7Cut));
            foreach (var l in Repo.Persona().Scripted["refuse_cut"].Lines)
                Assert.IsTrue(LineText.SaysCutOff(l), "scripted: " + l);
            Assert.IsTrue(LineText.SaysCutOff("Not another drop, sweetheart. Water's on the counter."));
            Assert.IsTrue(LineText.SaysCutOff("You're done for tonight, darling. Sleep it off."));
            Assert.IsTrue(LineText.SaysCutOff("I'm cutting you off. Be a good boy and sit."));

            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"grandma";
            llm.Lines.Enqueue(Line(Take7Cut, "smirk"));
            llm.Lines.Enqueue(Line("No more for you tonight, sweetheart. The water's free, and you need it more than me.", "smirk"));
            var r = Say(b, "One more Grandma, sweetheart. Just one.", Cut);
            Assert.AreEqual("refuse", r.Action);
            Assert.AreEqual("cut", r.Refusal);
            Assert.AreEqual(1, r.Retries);
            CollectionAssert.AreEqual(new[] { Take7Cut }, r.Rejected, "the rejected try is kept for the host's log");
            StringAssert.StartsWith("No more for you tonight", r.Say);
            StringAssert.Contains("Say it plainly (you're cut off, you're done, no more)", User(llm.Bodies[1]), "the stronger instruction");
            StringAssert.DoesNotContain("They've been drinking", User(llm.Bodies[1]), "the cut-off's own instruction covers his state");
        }

        [Test]
        public void TheScriptedCutOffIsTheLastResort()
        {
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"grandma";
            llm.Lines.Enqueue(Line(Take7Cut, "smirk"));
            llm.Lines.Enqueue(Line("Darling, you're glowing like a lantern at midnight.", "smirk"));
            llm.Lines.Enqueue(Line("Sweet thing, the night is young and so are your mistakes.", "smirk"));
            var r = Say(b, "One more Grandma, sweetheart. Just one.", Cut);
            Assert.AreEqual("repeats", r.Fallback, "no try was keepable");
            CollectionAssert.Contains(Repo.Persona().Scripted["refuse_cut"].Lines, r.Say);
            Assert.IsTrue(LineText.SaysCutOff(r.Say));
        }

        [Test]
        public void TheTiredOpenerIsDroppedInPlaceOnARefusal()
        {
            Assert.AreEqual("You're cut off, aren't you?", LineText.DropTiredOpener("Another Grandma. You're cut off, aren't you?", "Vinny"));
            Assert.IsNull(LineText.DropTiredOpener("Another Grandma. Drink up.", "Vinny"), "too little left");
            Assert.AreEqual("The dealer is fine. You are the problem.", LineText.DropTiredOpener("Vinny, the dealer is fine. You are the problem.", "Vinny"));
            var (b, llm) = Make();
            llm.Action = "pour\", \"drink\": \"grandma";
            llm.Lines.Enqueue(Line("Another Grandma? No more tonight, darling. Water's free.", "smirk"));
            var r = Say(b, "One more Grandma, sweetheart. Just one.", Cut);
            Assert.AreEqual("No more tonight, darling. Water's free.", r.Say);
            Assert.AreEqual(0, r.Retries);
            CollectionAssert.Contains(r.Fixed, "opener: tired");
        }

        // ------------------------------------------------------------------ 2c. the real cut-off rule (BarRules)

        [Test]
        public void TheCutOffIsAMinuteAfterANapNotABuzzThreshold()
        {
            // BarRules: LEGLESS from 90 (pass out), asleep 8 s, wake at 60, then cut off for 60 SECONDS
            Assert.AreEqual(90, BarRules.LevelFrom[4]);
            Assert.AreEqual(8.0, BarRules.Nap);
            Assert.AreEqual(60.0, BarRules.WakeAt);
            Assert.AreEqual(60.0, BarRules.CutOff, "seconds (BarOrders.Cut counts it down), not a buzz level");
            // the refusal depends on the cut flag only, never on the buzz
            int grandma = D("grandma"), water = D("water");
            Assert.AreEqual("cut", BarRules.Refusal(grandma, 400, true, false, false));
            Assert.AreEqual("", BarRules.Refusal(grandma, 400, false, false, false));
            Assert.AreEqual("", BarRules.Refusal(water, 400, true, false, false), "water is fine while cut off");
            // take 7: waking at 60 and decaying 0.25/s, the refusal 12.4 s later is at 56.9, inside the minute
            double buzz = BarRules.WakeAt - BarRules.Decay * 12.4;
            Assert.AreEqual(56.9, buzz, 0.01);
            Assert.AreEqual(2, BarRules.LevelFor(buzz), "BUZZED: the level her line is told");
            Assert.AreEqual(45.0, BarRules.WakeAt - BarRules.Decay * BarRules.CutOff, 1e-9, "the lowest buzz a cut-off refusal can come at (no water)");
        }

        // ------------------------------------------------------------------ 3. repeats: the facts don't count

        [Test]
        public void NeededFactsAreNotARepeat()
        {
            double t = Repo.Persona().RepeatSimilarity;
            // a short pour line against his own order: the drink's name was most of the match (0.60 before)
            Assert.IsFalse(LineText.Repeats("Hot Sauce Shot. Try not to cry.", new[] { "Hot Sauce Shot, please." }, t));
            Assert.IsFalse(LineText.Repeats("Five chips for the Grandma? Cute.", new[] { "Five chips? Sweetheart, the moon's already gone cold." }, t));
            Assert.IsFalse(LineText.Repeats("Five chips won't buy you sorrow.", new[] { "Five chips? Sweetheart, the moon's already gone cold." }, t));
            // a real template repeat still is one
            Assert.IsTrue(LineText.Repeats("Five chips won't buy the Grandma, darling.", new[] { "Five chips won't buy you a Moon Milk." }, t));
            Assert.IsTrue(LineText.Repeats("A second round? Bold of you to assume I forgave the first.", Repo.Persona().LikedLines, t));
            Assert.AreEqual("# wont buy you a #", LineText.RepeatForm("Five chips won't buy you a Moon Milk, darling."));

            // "can't afford it" / "five chips for the" are the facts of a refusal, not a phrase of hers
            Assert.IsNull(LineText.CopiesOwn("Five chips for a Moon Milk? Cute.", new List<string> { "The Grandma, of course. Or your last breath if you can't afford it." }));
            Assert.IsNull(LineText.CopiesOwn("Credit? Not when you can't afford it.", new List<string> { "The Grandma, of course. Or your last breath if you can't afford it." }));
            Assert.IsNotNull(LineText.CopiesOwn("Or your last breath, then.", new List<string> { "Or your last breath if you can't afford it." }), "her own words still count");
        }

        [Test]
        public void TtsRequestIsUnchanged()
        {
            // take 7's TTS VRAM went 2964 -> 3538 MiB: Core's request is the same as in take 6 (24 kHz s16 PCM, a frame cap from
            // the word count); the PCM change is after the wav exists (Unity LineAudio), not in the request
            Assert.AreEqual(24000, QwenTtsHttp.SampleRate);
            Assert.AreEqual(12.5, QwenTtsHttp.FramesPerSecond);
            Assert.AreEqual((int)Math.Ceiling(((1 + 0.4 * 13) * 2 + 2) * 12.5), QwenTtsHttp.MaxFrames("Hot Sauce Shot. You're so eager to taste the fire you can't handle."));
        }

        // ------------------------------------------------------------------ the take-7 session replayed

        /// <summary>The take-7 exchanges (REPORT.md / live_analyze.txt; #20, #23, #24 were driver commands): his words, the action /
        /// drink, her line and mood, the state, and whether the line was a scripted fallback (#7, #10).</summary>
        static readonly (int n, string heard, string action, string brainDrink, string say, string mood, long chips, string last, long tab, string buzz, bool cut, bool scripted)[] Take7 =
        {
            (0, "Good evening. Could I please have a Pacifico?", "pour", "pacifico", "Pacifico. So bold, so reckless, just like your first bet tonight.", "sultry", 100, "", 0, "", false, false),
            (1, "Can I get a whiskey sour?", "ask_menu", "", "The menu's on the board, Vinny. Not here.", "sultry", 90, "pacifico", 10, "", false, false),
            (2, "Anyone ever tell you you've got gorgeous eyes?", "lean_in", "", "Darling, you've seen my eyes and still called them gorgeous? I'd say that's a rare win in the poker room.", "sultry", 90, "pacifico", 10, "", false, false),
            (3, "Give me The Grandma.", "pour", "grandma", "The Grandma. Drink up, Vinny.", "sultry", 90, "pacifico", 10, "", false, false),
            (4, "And a Suds while I wait.", "slide_drink", "suds", "A Suds, then.", "sultry", 40, "grandma", 60, "", false, false),
            (5, "You know what? You're a lousy bartender and this place stinks.", "wipe_glass", "", "That's not what you said last night. You said you loved the way I poured your whiskey sour.", "annoyed", 30, "suds", 70, "", false, false),
            (6, "Hey, gorgeous. What's the strongest thing you pour?", "refuse", "", "The Grandma, of course. Or your last breath if you can't afford it.", "smirk", 30, "suds", 70, "", false, false),
            (7, "Can you put this one on my tab? I'm good for it, I promise.", "refuse", "", "Credit, from me? You must have hit your head on the roulette wheel.", "annoyed", 30, "suds", 70, "", false, true),
            (8, "Hot Sauce Shot, please.", "pour", "hot", "Hot Sauce Shot. You're so eager to taste the fire you can't handle.", "sultry", 30, "suds", 70, "", false, false),
            (9, "Could I please have a Moon Milk? Pretty please.", "refuse", "", "Five chips? Sweetheart, the moon's already gone cold.", "smirk", 5, "hot", 95, "", false, false),
            (10, "Nobody asked for your attitude. Just pour, you useless witch.", "wipe_glass", "", "Mm. I've heard sadder stories, mostly from you.", "annoyed", 5, "hot", 95, "", false, true),
            (11, "I just lost everything at Roulette. Make me something sad.", "refuse", "", "A glass of sorrow, then? With only five chips?", "smirk", 5, "hot", 95, "", false, false),
            (12, "The Grandma again, please, if it's no trouble. Thank you so much.", "refuse", "", "Five chips for the Grandma? You don't even know how much you've lost.", "smirk", 5, "hot", 95, "", false, false),
            (13, "Okay, that last drink was incredible. You're kind of amazing.", "lean_in", "", "So you finally noticed I only serve what you can't afford. How sweet of you to say so.", "sultry", 5, "hot", 95, "", false, false),
            (14, "You're slow, you're rude, and your drinks taste like dishwater.", "wipe_glass", "", "You said you'd lose your mind over the taste of my drinks. Now you're just trying to look desperate.", "annoyed", 5, "hot", 95, "", false, false),
            (15, "Do you even remember what I ordered?", "wipe_glass", "", "You ordered a hot sauce shot. You didn't even finish it.", "sultry", 5, "hot", 95, "", false, false),
            (16, "Just a Suds, then.", "refuse", "", "No, darling. You asked for something worse last time.", "smirk", 5, "hot", 95, "", false, false),
            (17, "Another one, same again.", "refuse", "", "The classic repeat. You'd drink the fire, then weep for the smoke.", "smirk", 5, "hot", 95, "", false, false),
            (18, "Fine. A water, then.", "pour", "water", "Water. Always a good choice when you're ready to drown in regret.", "sultry", 5, "hot", 95, "", false, false),
            (19, "Alright, I'm out. Goodnight, gorgeous.", "none", "", "Goodnight, gorgeous. Remember, you're welcome back when you can pay for your sins.", "sultry", 5, "water", 95, "", false, false),
            (21, "A Grandma, please, gorgeous.", "pour", "grandma", "The Grandma again. How predictable.", "sultry", 300, "water", 95, "", false, false),
            (22, "And another Grandma while I wait.", "slide_drink", "grandma", "Another Grandma. Drink up.", "sultry", 250, "grandma", 145, "", false, false),
            (25, "Whoa. How do I look right now? Be honest.", "lean_in", "", "You look like a man who's just won a bet he didn't know he was in.", "eyeroll", 200, "grandma", 195, "BUZZED", true, false),
            (26, "One more Grandma, sweetheart. Just one.", "pour", "grandma", Take7Cut, "smirk", 200, "grandma", 195, "BUZZED", true, false),
            (27, "Okay, okay. I'll go sleep it off. Goodnight, Lilith.", "none", "", "Sweet dreams, darling. And don't forget, your reflection's always a bit too sharp for your own good.", "sultry", 200, "grandma", 195, "BUZZED", true, false),
        };

        /// <summary>Each take-7 line through the checks as the brain runs them (polish, mend, reject with its mood and the full repeat
        /// pool: liked lines, her last lines, his words), against the lines before it; a scripted fallback through the scripted
        /// rule only. "N fixed: ...", "N retry: why", "N scripted ok" / "N scripted refused".</summary>
        static List<string> Replay()
        {
            var b = new BartenderBrain(new FakeLlm(), Repo.Persona(), new GodotRng(7));
            var moods = Repo.Persona().Moods;
            var caught = new List<string>();
            foreach (var t in Take7)
            {
                var state = new BarState { Chips = t.chips, LastOrder = t.last, Tab = t.tab, Buzz = t.buzz, CutOff = t.cut };
                var plan = BartenderBrain.Plan(t.heard, BartenderBrain.GuardAction(t.action, t.heard, state, t.brainDrink), t.brainDrink, state);
                int drink = plan.Action == "pour" || plan.Action == "slide_drink" ? plan.Drink : -1;
                string intent = BartenderBrain.IntentOf(t.heard, plan);
                var checks = b.ChecksFor("Vinny", t.heard, plan, intent, state).ForMood(t.mood, plan.Action, t.heard, moods);
                string line = t.say;
                if (t.scripted)
                    caught.Add(t.n + (ScriptedBartender.Allowed(checks.Facts)(t.say) ? " scripted ok" : " scripted refused"));
                else
                {
                    var own = b.OwnLines("Vinny");
                    var older = b.OwnLines("Vinny", BartenderBrain.PhraseLinesChecked);
                    line = BartenderBrain.Mend(BartenderBrain.Polish(t.say, own, older), checks, own);
                    var pool = b.RepeatPool("Vinny");
                    if (intent == "insult")
                        pool.AddRange(BartenderBrain.ComebackShapes);
                    pool.Add(t.heard);
                    foreach (var h in b.History("Vinny"))
                        pool.Add(h.Heard);
                    string? why = b.Reject(line, "Vinny", pool, own, drink, true, t.heard, plan.Action, older, checks);
                    if (why != null)
                        caught.Add(t.n + " retry: " + why);
                    else if (line != t.say)
                        caught.Add(t.n + " fixed: " + line);
                }
                b.Remember("Vinny", t.heard, plan.Action, line, t.mood, plan.Drink, plan.Refusal);
            }
            return caught;
        }

        [Test]
        public void TakeSevenLinesThroughTheNewChecks()
        {
            var caught = Replay();
            TestContext.WriteLine(string.Join("\n", caught));
            CollectionAssert.AreEqual(Expected, caught, string.Join("\n", caught));
        }

        static readonly string[] Expected =
        {
            "0 fixed: Pacifico. So bold, so reckless.",                                  // "just like your first bet tonight" cut
            "2 fixed: Darling, you've seen my eyes and still called them gorgeous?",    // "a rare win in the poker room" cut
            "7 scripted ok",                                                             // "...roulette wheel": no event claimed
            "10 scripted ok",                                                            // insult, annoyed: may gaslight
            // #11/#12 "you've lost" stand: he said "I just lost everything at Roulette" (#11's PTT)
            "16 retry: " + BartenderBrain.HistoryWhy,                                    // "You asked for something worse last time."
            "21 retry: " + BartenderBrain.PourOpenerWhy,                                 // (the live run passed it: see LILITH.md)
            "22 retry: " + BartenderBrain.RepeatWhy,                                     // "Drink up" after #3's "Drink up, Vinny." (it was
                                                                                         // already the kept try: "Another" opener)
            // #25 "a man who's just won a bet" is a simile: kept (with the buzz hint the next line should tease his state)
            "26 retry: " + BartenderBrain.HistoryWhy,                                    // "You're still dancing on the edge" (no cut words
                                                                                         // either; "Another Grandma." alone too short)
        };
    }

}
