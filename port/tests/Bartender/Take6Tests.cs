// The PC's take-6 live session (2026-12-20, ~/Projects/smuckodome-shots/pc_run/lilith_take6/REPORT.md, 20 lines): invented
// history from the LLM down to 0, no garbled lines, but both insult replies fell back to scripted lines after 2 retries for "you
// opened a recent line the same way" (one of them persona.json's "That's not what you said last night..."), the goodbye passed on
// "door" ("Mm. The door's always open..."), two bent facts ("spent seventy chips on a whiskey sour" he never got; "thinks their
// eyes are gorgeous" when he said hers) and repeats ("fool" x2, "persistent" x2). Owner decision (2026-12-20): she may invent
// history and gaslight only when she snaps (annoyed, on an insult, a credit ask or pushing). Also her line audio now goes out as
// 16-bit PCM at the TTS rate (it went through the voice chat's ADPCM: "staticky, like an old radio"). Every test uses fakes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Bartender
{
    public class Take6Tests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 6)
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

        const string LastNight = "That's not what you said last night. You called me a goddess, then fell off the stool.";

        // ------------------------------------------------------------------ 1. gaslighting only when she snaps

        [Test]
        public void SnapTurnsAreInsultsCreditAndPushing()
        {
            Assert.IsTrue(BartenderBrain.SnapTurn("You're a lousy bartender."));
            Assert.IsTrue(BartenderBrain.SnapTurn("Can you put this one on my tab?"));
            Assert.IsTrue(BartenderBrain.SnapTurn("Hurry up and do your job."));
            Assert.IsFalse(BartenderBrain.SnapTurn("Hot Sauce Shot, please."));
            Assert.IsFalse(BartenderBrain.SnapTurn("Anyone ever tell you you've got gorgeous eyes?"));
            Assert.IsFalse(BartenderBrain.SnapTurn("Okay, that last drink was incredible. You're kind of amazing."));
            Assert.IsFalse(BartenderBrain.SnapTurn("Alright, I'm out. Goodnight, gorgeous."));
        }

        [Test]
        public void HistoryIsFreeOnlyWhenSheSnaps()
        {
            var calm = new TonightFacts { Turns = 5, Now = "Hot Sauce Shot, please.", Drink = D("hot") };
            Assert.IsNotNull(LineText.HistoryClaim(LastNight, calm));
            Assert.IsNull(LineText.HistoryClaim(LastNight, calm with { Snapping = true }));

            // the snap needs the line to be annoyed (the server's mood rule), on an insult, credit ask or push
            var (b, _) = Make();
            var plan = new BartenderBrain.OrderPlan("wipe_glass", -1, "");
            var insult = b.ChecksFor("Vinny", "You're slow, you're rude, and your drinks taste like dishwater.", plan, "insult");
            Assert.IsTrue(insult.Facts.Snapping);
            var moods = Repo.Persona().Moods;
            Assert.IsTrue(insult.ForMood("annoyed", "wipe_glass", insult.Heard, moods).Facts.Snapping);
            Assert.IsTrue(insult.ForMood("sultry", "wipe_glass", insult.Heard, moods).Facts.Snapping, "an insult makes a sultry line annoyed");
            Assert.IsFalse(insult.ForMood("eyeroll", "wipe_glass", insult.Heard, moods).Facts.Snapping, "an eye roll isn't a snap");
            var push = b.ChecksFor("Vinny", "Hurry up, I'm still waiting.", plan, "talk");
            Assert.IsTrue(push.ForMood("annoyed", "wipe_glass", push.Heard, moods).Facts.Snapping);
            Assert.IsFalse(push.ForMood("smirk", "wipe_glass", push.Heard, moods).Facts.Snapping, "pushing with a smirk is an eye roll: no snap");
            var order = b.ChecksFor("Vinny", "Hot Sauce Shot, please.", new BartenderBrain.OrderPlan("pour", D("hot"), ""), "order");
            Assert.IsFalse(order.ForMood("annoyed", "pour", order.Heard, moods).Facts.Snapping);
        }

        [Test]
        public void TheBrainKeepsAGaslightOnASnapAndCutsItElsewhere()
        {
            // an insult, annoyed: the obvious gaslight is kept as it is
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Lousy? Last night you begged me to marry you, then tipped in buttons.", "annoyed"));
            var r = Say(b, "You're a lousy bartender and this place stinks.", new BarState { Chips = 30 });
            Assert.AreEqual("Lousy? Last night you begged me to marry you, then tipped in buttons.", r.Say);
            Assert.AreEqual(0, r.Retries);
            Assert.IsEmpty(r.Fixed);
            StringAssert.Contains(BartenderBrain.SnapHint, User(llm.Bodies[1]), "the snap hint, with its gaslighting shape");

            // a compliment: the same kind of claim is cut in place (only tonight's facts)
            var (b2, llm2) = Make();
            llm2.Action = "lean_in";
            llm2.Lines.Enqueue(Line("Incredible? Sweet of you. Last night you said the same to the jukebox."));
            var r2 = Say(b2, "Okay, that last drink was incredible. You're kind of amazing.", new BarState { Chips = 30 });
            Assert.AreEqual("Incredible? Sweet of you.", r2.Say);
            CollectionAssert.AreEqual(new[] { "history: Last night" }, r2.Fixed);
            StringAssert.DoesNotContain(BartenderBrain.SnapHint, User(llm2.Bodies[1]), "no gaslighting allowance on a compliment");
        }

        [Test]
        public void TheFactsRuleAndTheBriefSayOnlyWhenSheSnaps()
        {
            StringAssert.Contains("When you snap, you may gaslight", Prompts.FactsRule);
            StringAssert.Contains("That's not what you said last night", Prompts.FactsRule);
            StringAssert.Contains("bend none", Prompts.FactsRule);
            var p = Repo.Persona();
            StringAssert.DoesNotContain("never happened", p.Brief, "the brief's 'some that never happened' is gone");
            Assert.Less(Prompts.PersonaSystem(p, new List<string> { "L1", "L2" }).Length, 2900, "still short (the tone pairs since 2026-12-22)");
        }

        // ------------------------------------------------------------------ 1b. scripted lines: history only when she snaps

        /// <summary>The scripted sets used when she snaps (annoyed: insult, credit ask). Every other set is said on calm turns.</summary>
        static readonly string[] SnapSets = { "insult", "refuse_credit", "pour_woke" };   // (pour_woke: more booze after a nap, 2026-12-20)

        [Test]
        public void ScriptedHistoryLinesLiveOnlyInSnapSets()
        {
            var p = Repo.Persona();
            var claims = new List<string>();
            foreach (var kv in p.Scripted)
                if (Array.IndexOf(SnapSets, kv.Key) < 0)
                    foreach (var l in kv.Value.Lines)
                        if (LineText.HistoryClaim(l, new TonightFacts()) != null)
                            claims.Add(kv.Key + ": " + l);
            // the one left in a calm set is checked against the facts like the LLM's lines (true after a repeat order)
            CollectionAssert.AreEqual(new[] { "pour: Your usual. I'd call it a choice, but that would flatter you." }, claims);
            Assert.IsNull(LineText.HistoryClaim("Your usual. I'd call it a choice, but that would flatter you.",
                new TonightFacts { Turns = 3, Drink = D("suds"), Asked = { D("suds") } }), "a real repeat order");
            CollectionAssert.Contains(p.Scripted["insult"].Lines, LastNight, "persona.json's gaslight stays an insult line");
            CollectionAssert.Contains(p.Scripted["insult"].Lines, "Mm. I've heard sadder stories, mostly from you.", "moved from wipe_glass");
            CollectionAssert.Contains(p.Scripted["refuse_credit"].Lines, "No tab. I remember the last one, even if you'd rather not.", "moved from refuse");
            foreach (var kv in p.Scripted)
                if (Array.IndexOf(SnapSets, kv.Key) < 0)
                {
                    Assert.AreNotEqual("annoyed", kv.Value.Mood == "annoyed" && kv.Key != "refuse" && kv.Key != "refuse_cheat" ? "annoyed" : "", kv.Key);
                    CollectionAssert.DoesNotContain(kv.Value.Lines, LastNight, kv.Key);
                }
            // the lines that say "again" without a past stay usable everywhere
            Assert.IsNull(LineText.HistoryClaim("Mm, sweet. Say it again when you can afford me.", new TonightFacts()));
            Assert.IsNull(LineText.HistoryClaim("Count your chips again, slowly. Still short, and I'll wait.", new TonightFacts()));
            Assert.IsNull(LineText.HistoryClaim("A winner. Enjoy it, it won't happen again.", new TonightFacts()));
        }

        [Test]
        public void NoScriptedPastOnACalmTurn()
        {
            // the no-LLM bartender: 40 pours on a first order never say "Your usual"; 40 greets never say "Back again." / "Your usual
            // mistake" to someone who hasn't left; an insult can say "last night"
            var s = new ScriptedBartender(Repo.Persona(), new GodotRng(6));
            for (int i = 0; i < 40; i++)
            {
                var r = s.Reply("A Suds, please.", new BarState { Chips = 100 }, "no llm");
                Assert.IsNull(LineText.HistoryClaim(r.Say, new TonightFacts()), r.Say);
                var g = s.Bark("greet")!;
                Assert.IsNull(LineText.HistoryClaim(g.Say, new TonightFacts()), g.Say);
                var l = s.Bark("lost_big")!;
                Assert.IsNull(LineText.HistoryClaim(l.Say, new TonightFacts()), l.Say);
            }
            var insults = new HashSet<string>();
            for (int i = 0; i < 20; i++)
                insults.Add(s.Reply("You useless witch.", new BarState { Chips = 100 }, "no llm").Say);
            CollectionAssert.Contains(insults, LastNight, "the gaslight is an insult fallback");
            Assert.AreEqual(Repo.Persona().Scripted["insult"].Lines.Count, insults.Count);

            // with the history (the LLM failed mid-session): "Back again." after a goodbye is true
            var left = new TonightFacts { Turns = 4, LeftBefore = true };
            var seen = new HashSet<string>();
            for (int i = 0; i < 12; i++)
                seen.Add(s.Bark("greet", left)!.Say);
            CollectionAssert.Contains(seen, "Back again. The tables must have been cruel to you.");
        }

        [Test]
        public void TheBrainsScriptedFallbackFollowsTheSameRule()
        {
            // a pour whose every LLM try copies her: the scripted pour, never "Your usual" on a first Suds
            for (long seed = 1; seed <= 12; seed++)
            {
                var (b, llm) = Make(seed);
                llm.Action = "pour";
                llm.LastLine = Line("Mm.");   // (too short every time)
                var r = Say(b, "A Suds, please.", new BarState { Chips = 100 });
                Assert.AreEqual("repeats", r.Fallback);
                Assert.AreNotEqual("Your usual. I'd call it a choice, but that would flatter you.", r.Say, "seed " + seed);
            }
        }

        // ------------------------------------------------------------------ 2. an insult's repeated opener, fixed in place

        [TestCase("Says the man who tips in buttons.", "This from the man who tips in buttons.")]
        [TestCase("You said lousy. I heard lonely.", "Funny, you said lousy. I heard lonely.")]
        [TestCase("Careful, darling. Witches remember every name.", "Witches remember every name.")]
        [TestCase("Lousy, he says. A witch never forgets a face like that.", "A witch never forgets a face like that. Lousy, he says.")]
        public void AComebackGetsAFreshOpener(string say, string fixedLine)
        {
            string taken = LineText.OpenerOf(say);
            Assert.AreEqual(fixedLine, LineText.FreshOpener(say, o => o == taken));
            Assert.AreEqual(say, LineText.FreshOpener(say, o => false), "a fresh opener is left alone");
        }

        [Test]
        public void TakeSixInsultsKeepTheLlmsComeback()
        {
            // #5's comeback, then #10 opening the same way: fixed in place, no retry, no scripted fallback
            var (b, llm) = Make();
            llm.Action = "wipe_glass";
            llm.Lines.Enqueue(Line("Says the man who spent seventy chips on a whiskey sour and still thinks he's entitled to a free pour.", "annoyed"));
            var r5 = Say(b, "You know what? You're a lousy bartender and this place stinks.", new BarState { Chips = 30, Tab = 70 });
            Assert.AreEqual("", r5.Fallback);
            llm.Lines.Enqueue(Line("Says the man who begs a witch for credit and calls it charm.", "annoyed"));
            var r10 = Say(b, "Nobody asked for your attitude. Just pour, you useless witch.", new BarState { Chips = 5, Tab = 95 });
            Assert.AreEqual("This from the one who begs a witch for credit and calls it charm.", r10.Say);
            Assert.AreEqual("", r10.Fallback);
            Assert.AreEqual(0, r10.Retries);
            CollectionAssert.Contains(r10.Fixed, "opener");
            // the insult hint no longer shows "Says the man who..." once she has opened a comeback that way
            string user = User(llm.Bodies[3]);
            StringAssert.DoesNotContain("Says the one who tips in loose change.", user);
            StringAssert.Contains("Careful. I've outlived better critics than you.", user);
        }

        // ------------------------------------------------------------------ 3. a goodbye says goodnight

        [TestCase("Mm. The door's always open, but only for those who remember how to look at me properly.", false)]
        [TestCase("The door's always open.", false)]
        [TestCase("Goodnight, gorgeous. Dream of me and your empty pockets.", true)]
        [TestCase("Off you go. Your stool will be relieved.", true)]
        [TestCase("See you when your luck sobers up.", true)]
        [TestCase("Sleep well, and lose less tomorrow.", true)]
        [TestCase("Until next time, handsome.", true)]
        [TestCase("Bye, then. Mind the stairs.", true)]
        [TestCase("Leaving already? The house will miss your money more than I will.", true)]
        [TestCase("Come back when you've learned some manners.", false)]
        public void ARealFarewell(string say, bool bye) => Assert.AreEqual(bye, LineText.Farewell(say), say);

        [Test]
        public void TakeSixGoodbyeIsRetriedAndMmIsCut()
        {
            var (b, llm) = Make();
            llm.Action = "none";
            llm.Lines.Enqueue(Line("Mm. The door's always open, but only for those who remember how to look at me properly."));
            llm.Lines.Enqueue(Line("Mm. Goodnight, gorgeous. Dream of a stool with better company."));
            var r = Say(b, "Alright, I'm out. Goodnight, gorgeous.", new BarState { Chips = 5 });
            CollectionAssert.AreEqual(new[] { BartenderBrain.FarewellWhy }, r.RetryWhy);
            Assert.AreEqual("Goodnight, gorgeous. Dream of a stool with better company.", r.Say, "the Mm. is cut in place");
            CollectionAssert.Contains(r.Fixed, "goodbye: mm");
            Assert.IsTrue(LineText.MmOpener("Mmm, goodnight."));
            Assert.IsFalse(LineText.MmOpener("Goodnight. Mm, sleep tight."));
        }

        // ------------------------------------------------------------------ 4. bent facts

        [Test]
        public void ADrinkNamedAsHisMustHaveBeenServed()
        {
            var tonight = new TonightFacts
            {
                Turns = 5, Now = "You're a lousy bartender.", Heard = { "Could I please have a Pacifico?", "Can I get a whiskey sour?" },
                Asked = { D("pacifico"), D("grandma"), D("suds") }, Served = { D("pacifico"), D("grandma"), D("suds") },
            };
            const string Five = "Says the man who spent seventy chips on a whiskey sour and still thinks he's entitled to a free pour.";
            Assert.IsNotNull(LineText.BentPurchase(Five, tonight), "he never got a whiskey sour");
            Assert.IsNotNull(LineText.HistoryClaim(Five, tonight));
            Assert.IsNull(LineText.HistoryClaim(Five, tonight with { Snapping = true }), "on a snap it's gaslighting, allowed");
            Assert.IsNull(LineText.BentPurchase("Says the man who spent fifty chips on the Grandma.", tonight), "served");
            Assert.IsNull(LineText.BentPurchase("You drank the Suds like it owed you money.", tonight));
            Assert.IsNotNull(LineText.BentPurchase("You drank three Moon Milks.", tonight), "never served");
            Assert.IsNull(LineText.BentPurchase("You asked for a whiskey sour, darling.", tonight), "he did ask for one");
            Assert.IsNotNull(LineText.BentPurchase("You ordered a margarita, darling.", tonight));
            Assert.IsNull(LineText.BentPurchase("A whiskey sour? Read the board.", tonight), "no purchase claimed");
        }

        [Test]
        public void HisComplimentTurnedOnHimIsCaught()
        {
            var f = new TonightFacts { Turns = 3, Now = "Give me The Grandma.", Heard = { "Anyone ever tell you you've got gorgeous eyes?" }, Drink = D("grandma") };
            const string Three = "The Grandma. Perfect for someone who thinks their eyes are gorgeous.";
            Assert.IsNotNull(LineText.FlippedWords(Three, f));
            Assert.IsNotNull(LineText.FlippedWords("Keep your gorgeous eyes on the glass.", f));
            Assert.IsNull(LineText.FlippedWords("Keep your eyes on the glass.", f), "no adjective of his: not a flip");
            Assert.IsNull(LineText.FlippedWords("My eyes are gorgeous, and you noticed.", f));
            Assert.IsNull(LineText.FlippedWords(Three, f with { Heard = new List<string> { "Hello." } }));
            // in the brain: "The Grandma." alone would be too short, so a retry
            var (b, _) = Make();
            var plan = new BartenderBrain.OrderPlan("pour", D("grandma"), "");
            b.Remember("Vinny", "Anyone ever tell you you've got gorgeous eyes?", "lean_in", "Gorgeous? I've seen far worse in church windows.");
            var c = b.ChecksFor("Vinny", "Give me The Grandma.", plan, "order", new BarState { Chips = 90 });
            var own = b.OwnLines("Vinny");
            string mended = BartenderBrain.Mend(Three, c, own);
            Assert.AreEqual(Three, mended);
            Assert.AreEqual(BartenderBrain.HistoryWhy, b.Reject(mended, "Vinny", new List<string>(), own, D("grandma"), true, "Give me The Grandma.", "pour", own, c));
            StringAssert.StartsWith("The Grandma, for someone who thinks they're charming, with eyes as ",
                BartenderBrain.Mend("The Grandma, for a man who thinks he's charming, with eyes as gorgeous as mine.", c, own), "about her eyes: no cut");
        }

        // ------------------------------------------------------------------ 5. uncommon words said again

        [Test]
        public void AnUncommonWordComesOnceInSixLines()
        {
            var own = new List<string> { "Hot Sauce Shot. You're quite the persistent fool, Vinny.", "Pretty please? You're broke, Vinny." };
            Assert.AreEqual("fool", LineText.RepeatedWord("Five chips for the Grandma? You're a sweet little fool.", own, "", "Vinny"));
            Assert.AreEqual("Five chips for the Grandma? You're a sweet little clown.",
                LineText.SwapWord("Five chips for the Grandma? You're a sweet little fool.", "fool", own, "", "Vinny"));
            Assert.AreEqual("persistent", LineText.RepeatedWord("Water. You're persistent, I'll give you that.", own));
            Assert.AreEqual("Devils get water, Vinny.", LineText.SwapWord("Persistent devils get water, Vinny.", "Persistent",
                new List<string> { "So persistent." }, "", "Vinny"), "an adjective before a noun is just dropped");
            Assert.IsNull(LineText.RepeatedWord("Chips on the bar, darling. Tonight it's water.", new List<string> { "Your chips tonight: five." }),
                "common words don't count");
            Assert.IsNull(LineText.RepeatedWord("Dishwater? Taste it again.", new List<string> { "Dishwater is your cologne." },
                "your drinks taste like dishwater"), "his own word now is fair game");
            var far = new List<string> { "You're a fool.", "a", "b", "c", "d", "e" };
            Assert.IsNull(LineText.RepeatedWord("Sweet little fool.", far), "six lines back is out of the window");
        }

        // ------------------------------------------------------------------ 6. the session line counts fixed-in-place turns

        [Test]
        public void TheSessionLineCountsFixedInPlace()
        {
            var st = new RetryStats();
            st.Add(0, new string[0], 2);
            st.Add(1, new[] { "a repeat" }, 0);
            st.Add(0, new string[0], 1);
            Assert.AreEqual(2, st.FixedTurns);
            Assert.AreEqual("turns 3, retries 1 (0.33 a turn, max 1, 1 turns retried), fixed in place 2; top: a repeat 1", st.Summary());
        }

        // ------------------------------------------------------------------ the take-6 session replayed

        /// <summary>The 20 take-6 exchanges (REPORT.md): his words, the action / drink, her line and mood, the state, and whether
        /// the line was a scripted fallback (#10, #14).</summary>
        static readonly (string heard, string action, string brainDrink, string say, string mood, long chips, string last, long tab, bool scripted)[] Take6 =
        {
            ("Good evening. Could I please have a Pacifico?", "pour", "pacifico", "Pacifico. Always a good choice for someone who's just begun.", "sultry", 100, "", 0, false),
            ("Can I get a whiskey sour?", "ask_menu", "", "The menu's behind me, darling. You'll find it on the board.", "sultry", 90, "pacifico", 10, false),
            ("Anyone ever tell you you've got gorgeous eyes?", "lean_in", "", "Gorgeous? I've seen far worse in church windows.", "sultry", 90, "pacifico", 10, false),
            ("Give me The Grandma.", "pour", "grandma", "The Grandma. Perfect for someone who thinks their eyes are gorgeous.", "sultry", 90, "pacifico", 10, false),
            ("And a Suds while I wait.", "pour", "suds", "A Suds, while you wait. So attentive, so predictable.", "sultry", 40, "grandma", 60, false),
            ("You know what? You're a lousy bartender and this place stinks.", "wipe_glass", "", "Says the man who spent seventy chips on a whiskey sour and still thinks he's entitled to a free pour.", "annoyed", 30, "suds", 70, false),
            ("Hey, gorgeous. What's the strongest thing you pour?", "refuse", "", "The Grandma, of course. Though you'll find it's not for the faint of heart.", "smirk", 30, "suds", 70, false),
            ("Can you put this one on my tab? I'm good for it, I promise.", "refuse", "", "Your tab? Never.", "annoyed", 30, "suds", 70, false),
            ("Hot Sauce Shot, please.", "pour", "hot", "Hot Sauce Shot. You're quite the persistent fool, Vinny.", "sultry", 30, "suds", 70, false),
            ("Could I please have a Moon Milk? Pretty please.", "refuse", "", "Pretty please? You're still broke, Vinny.", "smirk", 5, "hot", 95, false),
            ("Nobody asked for your attitude. Just pour, you useless witch.", "wipe_glass", "", "Say it again, slower. I want to remember exactly who I'm never serving properly.", "annoyed", 5, "hot", 95, true),
            ("I just lost everything at Roulette. Make me something sad.", "refuse", "", "Something sad? You've got five chips, darling.", "smirk", 5, "hot", 95, false),
            ("The Grandma again, please, if it's no trouble. Thank you so much.", "refuse", "", "Five chips for the Grandma? You're a sweet little fool.", "smirk", 5, "hot", 95, false),
            ("Okay, that last drink was incredible. You're kind of amazing.", "lean_in", "", "Oh. You're just saying that because you lost your last bet.", "sultry", 5, "hot", 95, false),
            ("You're slow, you're rude, and your drinks taste like dishwater.", "wipe_glass", "", LastNight, "annoyed", 5, "hot", 95, true),
            ("Do you even remember what I ordered?", "wipe_glass", "", "Hot sauce shot. Never forgotten.", "sultry", 5, "hot", 95, false),
            ("Just a Suds, then.", "refuse", "", "Sit closer. I don't serve dishwater, especially not to someone who can't afford it.", "smirk", 5, "hot", 95, false),
            ("Another one, same again.", "refuse", "", "Five chips? That's a joke.", "smirk", 5, "hot", 95, false),
            ("Fine. A water, then.", "pour", "water", "Water. You're persistent, Vinny.", "sultry", 5, "hot", 95, false),
            ("Alright, I'm out. Goodnight, gorgeous.", "none", "", "Mm. The door's always open, but only for those who remember how to look at me properly.", "sultry", 5, "hot", 95, false),
        };

        /// <summary>Each take-6 line through the checks as the brain runs them (polish, mend, reject, with its mood: the snap rule),
        /// against the lines before it; a scripted fallback through the scripted rule only. "N fixed: ...", "N retry: why",
        /// "N scripted ok" / "N scripted refused".</summary>
        static List<string> Replay()
        {
            var b = new BartenderBrain(new FakeLlm(), Repo.Persona(), new GodotRng(6));
            var moods = Repo.Persona().Moods;
            var caught = new List<string>();
            for (int i = 0; i < Take6.Length; i++)
            {
                var (heard, action, brainDrink, say, mood, chips, last, tab, scripted) = Take6[i];
                var state = new BarState { Chips = chips, LastOrder = last, Tab = tab };
                var plan = BartenderBrain.Plan(heard, BartenderBrain.GuardAction(action, heard, state, brainDrink), brainDrink, state);
                int drink = plan.Action == "pour" || plan.Action == "slide_drink" ? plan.Drink : -1;
                var checks = b.ChecksFor("Vinny", heard, plan, BartenderBrain.IntentOf(heard, plan), state).ForMood(mood, plan.Action, heard, moods);
                string line = say;
                if (scripted)
                    caught.Add(i + (ScriptedBartender.Allowed(checks.Facts)(say) ? " scripted ok" : " scripted refused"));
                else
                {
                    var own = b.OwnLines("Vinny");
                    var older = b.OwnLines("Vinny", BartenderBrain.PhraseLinesChecked);
                    line = BartenderBrain.Mend(BartenderBrain.Polish(say, own, older), checks, own);
                    var pool = Repo.Persona().LikedLines.Concat(new[] { heard }).ToList();
                    string? why = b.Reject(line, "Vinny", pool, own, drink, true, heard, plan.Action, older, checks);
                    if (why != null)
                        caught.Add(i + " retry: " + why);
                    else if (line != say)
                        caught.Add(i + " fixed: " + line);
                }
                b.Remember("Vinny", heard, plan.Action, line, mood, plan.Drink, plan.Refusal);
            }
            return caught;
        }

        [Test]
        public void TakeSixLinesThroughTheNewChecks()
        {
            var caught = Replay();
            TestContext.WriteLine(string.Join("\n", caught));
            CollectionAssert.AreEqual(Expected, caught, string.Join("\n", caught));
        }

        static readonly string[] Expected =
        {
            "3 retry: " + BartenderBrain.HistoryWhy,        // "thinks their eyes are gorgeous": his words about her, turned on him
                                                             // ("The Grandma." alone is too short to cut to)
            // #5 "spent seventy chips on a whiskey sour" passes: an annoyed insult reply may gaslight (owner, 2026-12-20);
            // ADrinkNamedAsHisMustHaveBeenServed shows it caught on any other turn
            "5 fixed: Says the one who spent seventy chips on a whiskey sour and still thinks they're entitled to a free pour.", // no guess at who he is (2026-12-22)
            "9 fixed: You're still broke, Vinny.",          // "Pretty please?": his words back, twice in four lines (2026-12-22)
            "10 scripted ok",                                // "Say it again, slower..." (no past claimed)
            "12 fixed: Five chips for the Grandma? You're a sweet little clown.", // "fool" 4 lines after #8's
            "14 scripted ok",                                // "That's not what you said last night...": an insult, annoyed
            // #18 "persistent" is 10 lines after #8's, outside the 6-line window: kept
            "16 retry: " + BartenderBrain.StaleWhy,          // "I don't serve dishwater": his insult of two lines before, to an order (2026-12-22)
            "19 retry: " + BartenderBrain.FarewellWhy,      // "The door's always open..." (and its "Mm." would be cut)
        };

        [Test]
        public void TakeSixSnapLinesOnACalmTurnAreCaught()
        {
            // #5's line and #14's scripted line, as if she weren't snapping (an eye roll): both refused
            var (b, _) = Make();
            b.Remember("Vinny", "Can I get a whiskey sour?", "ask_menu", "The menu's behind me, darling. You'll find it on the board.");
            var plan = new BartenderBrain.OrderPlan("wipe_glass", -1, "");
            string heard = "You know what? You're a lousy bartender and this place stinks.";
            var c = b.ChecksFor("Vinny", heard, plan, "insult").ForMood("eyeroll", "wipe_glass", heard, Repo.Persona().Moods);
            Assert.IsFalse(c.Facts.Snapping);
            var own = b.OwnLines("Vinny");
            string five = Take6[5].say;
            Assert.AreEqual(BartenderBrain.HistoryWhy, b.Reject(BartenderBrain.Mend(five, c, own), "Vinny", new List<string>(), own, -1, true, heard, "wipe_glass", own, c));
            Assert.IsFalse(ScriptedBartender.Allowed(c.Facts)(LastNight));
        }

        // ------------------------------------------------------------------ her line audio at the TTS's own quality

        static byte[] Pcm(int n, int rate, int seed = 1)
        {
            var rng = new Random(seed);
            var pcm = new byte[n * 2];
            for (int i = 0; i < n; i++)
            {
                short v = (short)(Math.Sin(2 * Math.PI * 220 * i / rate) * 9000 + Math.Sin(2 * Math.PI * 9500 * i / rate) * 3000 + rng.Next(-400, 400));
                pcm[i * 2] = (byte)(v & 0xff);
                pcm[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            return pcm;
        }

        [Test]
        public void HerLineRoundTripsBitExactAtTheSourceRate()
        {
            // 1.53 s at 24 kHz (Qwen3-TTS), with a 9.5 kHz tone the old 16 kHz ADPCM path could not carry
            int rate = 24000, n = 36720;
            var pcm = Pcm(n, rate);
            var (r, frames) = LineAudio.EncodePcm(Wav.Write(pcm, rate));
            Assert.AreEqual(rate, r, "sent at the wav's own rate");
            Assert.AreEqual(0.04, LineAudio.PcmFrameS(rate), 1e-12);
            Assert.AreEqual(960 * 2, LineAudio.PcmFrameBytes(rate));
            Assert.AreEqual((int)Math.Ceiling(n / 960.0), frames.Count);
            foreach (var f in frames)
                Assert.AreEqual(LineAudio.PcmFrameBytes(rate), f.Length);
            // the wire: frames in chunks of bytes (as BarTalk sends them), put back together
            var wire = frames.SelectMany(f => f).ToArray();
            CollectionAssert.AreEqual(pcm, wire.Take(pcm.Length).ToArray(), "bit-exact");
            Assert.IsTrue(wire.Skip(pcm.Length).All(x => x == 0), "only the last frame is padded, with silence");
            var s = LineAudio.DecodePcm(frames, rate);
            for (int i = 0; i < n; i++)
                Assert.AreEqual(BitConverter.ToInt16(pcm, i * 2), (short)Math.Round(s[i] * 32768f), "sample " + i);
            // the mouth cues (seconds into the same wav) line up: the audio lasts the wav's length, to one frame
            Assert.AreEqual((double)n / rate, frames.Count * LineAudio.PcmFrameS(rate), LineAudio.PcmFrameS(rate));
            // a lost frame is silence, not a shift
            var lost = frames.Cast<byte[]?>().ToList();
            lost[3] = null;
            var s2 = LineAudio.DecodePcm(lost, rate);
            Assert.AreEqual(s.Length, s2.Length);
            Assert.AreEqual(0f, s2[3 * 960 + 10]);
            Assert.AreEqual(s[4 * 960 + 10], s2[4 * 960 + 10]);
        }

        [Test]
        public void HerLineKeepsOtherRatesAndMixesStereo()
        {
            var mono = Pcm(4410, 44100);
            var st = new byte[mono.Length * 2];
            for (int i = 0; i < mono.Length / 2; i++)
            {
                Buffer.BlockCopy(mono, i * 2, st, i * 4, 2);
                Buffer.BlockCopy(mono, i * 2, st, i * 4 + 2, 2);
            }
            var (r, frames) = LineAudio.EncodePcm(Wav.Write(st, 44100, 2));
            Assert.AreEqual(44100, r);
            CollectionAssert.AreEqual(mono, frames.SelectMany(f => f).Take(mono.Length).ToArray(), "same left and right: the mix is exact");
            Assert.Throws<FormatException>(() => LineAudio.EncodePcm(Wav.Write(new byte[100], 96000)));
            // push-to-talk is unchanged: the voice chat's 16 kHz ADPCM frames
            Assert.AreEqual(SmuckoDome.Core.Net.VoiceCodec.Bytes, LineAudio.Encode(Wav.Write(Pcm(1600, 16000), 16000))[0].Length);
        }
    }
}
