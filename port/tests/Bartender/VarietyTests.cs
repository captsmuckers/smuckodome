// Her jokes don't repeat all night, and she makes up a player's past only when she snaps (2026-12-22). Fakes only; the live numbers are
// tools/bartender/measure_talks.py over `bartender-cli talks`.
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
    public class VarietyTests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 7, string action = "wipe_glass")
        {
            var llm = new FakeLlm { Action = action };
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string text, BarState? state = null, string player = "Vinny") =>
            b.RespondAsync(player, text, state ?? new BarState { Chips = 300 }, CancellationToken.None).Result;

        static GdDict<string, object?> Body(FakeLlm llm) => (GdDict<string, object?>)GdJson.Parse(llm.Bodies.Last(x => x.Contains("answer this")))!;
        static string User(FakeLlm llm) => (string)Json.Path(Body(llm), "messages", 1, "content")!;

        static Dictionary<string, double> Bias(FakeLlm llm)
        {
            var d = new Dictionary<string, double>();
            if (Body(llm).Get("logit_bias", null) is List<object?> l)
                foreach (var e in l)
                    d[(string)((List<object?>)e!)[0]!] = GdVar.Float(((List<object?>)e)[1]);
            return d;
        }

        // ------------------------------------------------------------------ made-up history

        static readonly TonightFacts Calm = new TonightFacts { Turns = 3, Heard = { "Evening.", "A beer, please.", "Nice place." }, Now = "Thanks.", Served = { 0 }, Asked = { 0 }, Chips = 390 };

        [TestCase("Cheers. Still chasing ghosts, are we?")]
        [TestCase("You've been staring at my glass for ten minutes.")]
        [TestCase("I've seen you order those before.")]
        [TestCase("Suds. The one you've been eyeing since last Tuesday.")]
        [TestCase("So you're back for another dry spell.")]
        [TestCase("Why do you keep coming back with your chips still warm?")]
        [TestCase("You spilled three of these on my bar.")]
        [TestCase("You've had three already.")]
        [TestCase("Your ex would hate this.")]
        [TestCase("You still owe me a drink.")]
        [TestCase("Not bad for someone who's already lost half their chips.")]
        [TestCase("Cheers. Your chips are down to 200.")]
        [TestCase("Your favourite mistake, freshly poured.")]
        [TestCase("Darling, you remember how I knew exactly what to say.")]
        [TestCase("A dead phone? Just like the last four times.")]
        [TestCase("Suds. To the night you thought you could outlast me.")]
        [TestCase("Suds. Pouring it slow, just like you like it.")]
        [TestCase("That drink's been served five times tonight.")]
        public void MadeUp(string say) => Assert.IsNotNull(LineText.HistoryClaim(say, Calm), say);

        [TestCase("You look like someone who's never lost.")]
        [TestCase("Still, I'll pour it.")]
        [TestCase("Do you remember the way out?")]
        [TestCase("A drink like you, all fizz.")]
        [TestCase("You're still here.")]
        [TestCase("I've seen better manners on a corpse.")]
        [TestCase("I've been pouring since the first moon.")]
        [TestCase("I've waited centuries for a decent tip.")]
        [TestCase("Your chips are down to 390.")]
        [TestCase("You've had one. It shows.")]
        [TestCase("Try not to spill it on your last few chips.")]
        [TestCase("You should have come sooner.")]
        [TestCase("If you left now, I'd cope.")]
        [TestCase("Nice place, you said. It's a coffin with a licence.")]
        public void Fair(string say) => Assert.IsNull(LineText.HistoryClaim(say, Calm)?.Text, say);

        [Test]
        public void WhatTheySaidOrDidIsFair()
        {
            Assert.IsNull(LineText.HistoryClaim("Your friend left you? Smart friend.", Calm with { Now = "My friend left without me." }));
            Assert.IsNull(LineText.HistoryClaim("You were face down on my bar.", Calm with { KnockedOut = 1 }));
            Assert.IsNull(LineText.HistoryClaim("You've been staring at my glass for ten minutes.", Calm with { Snapping = true }), "the owner's rule: she may when she snaps");
        }

        [Test]
        public void AMadeUpSentenceIsCutNotRetried()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Long weeks taste better cold. You've been crying into my ice since Tuesday."));
            var r = Say(b, "I had a long week.");
            Assert.AreEqual("Long weeks taste better cold.", r.Say);
            Assert.AreEqual(0, r.Retries);
        }

        [Test]
        public void HerPromptAsksForNoPast()
        {
            StringAssert.DoesNotContain("bad bets", Repo.Persona().Brief);
            var (b, llm) = Make();
            Say(b, "Nice place.");
            StringAssert.DoesNotContain("chips:", User(llm), "she read the count out to them");
            Say(b, "Am I rich?");
            StringAssert.Contains("chips: 300", User(llm));
        }

        // ------------------------------------------------------------------ variety

        [Test]
        public void EveryLineGetsANewAngle()
        {
            var f = new Freshness(new GodotRng(3));
            var seen = new List<string>();
            for (int i = 0; i < 24; i++)
                seen.Add(f.Angle(i % 2 == 0 ? "talk" : "question"));
            Assert.AreEqual(10, seen.Take(10).Distinct().Count(), "the whole deck before one comes back");
            for (int i = 1; i < seen.Count; i++)
                Assert.AreNotEqual(seen[i - 1], seen[i]);
            Assert.AreEqual("", f.Angle("insult"), "an insult has its comeback shapes");
            var (b, llm) = Make();
            Say(b, "Nice place.");
            string hint = User(llm).Split('\n').Last(l => !l.StartsWith("Not that"));
            StringAssert.StartsWith("Answer what they said, about that. ", hint);
            Assert.Greater(hint.Length, 45, "and one angle");
        }

        [Test]
        public void WordsCoolDownForEverybody()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Shadows suit this velvet, darling."));
            Say(b, "Nice place.");
            llm.Lines.Enqueue(Line("Every glass here is cleaner than its owner."));
            Say(b, "Hello there.", null, "Rosa");
            var bias = Bias(llm);
            Assert.Less(bias[" shadows"], -1.0);
            Assert.Less(bias[" darling"], -1.0);
            Assert.Less(bias["Shadows"], -1.0, "and as an opening");
            StringAssert.DoesNotContain("velvet", User(llm), "the words are never shown to her");
        }

        [Test]
        public void TheirWordsAndTheDrinkStayFree()
        {
            var (b, llm) = Make(action: "pour");
            llm.Lines.Enqueue(Line("Suds. Velvet would cost more."));
            Say(b, "A beer, please.");
            llm.Lines.Enqueue(Line("Suds. Cold as my heart, and cheaper."));
            Say(b, "Another beer. I like the velvet.");
            var bias = Bias(llm);
            Assert.IsFalse(bias.ContainsKey(" velvet"));
            Assert.IsFalse(bias.ContainsKey(" suds"));
        }

        [Test]
        public void TheCooldownEnds()
        {
            var f = new Freshness(new GodotRng(3));
            f.Said("Shadows suit you.");
            for (int i = 0; i < Freshness.Lines; i++)
                f.Said("Plain line.");
            Assert.AreEqual(-2.0, f.Cooldown(new HashSet<string>()).Find(kv => kv.Key == " shadows").Value, "back to where pictures always are");
            f.Said("Buttons suit you.");
            for (int i = 0; i < Freshness.Lines; i++)
                f.Said("Plain line.");
            Assert.IsFalse(f.Cooldown(new HashSet<string>()).Exists(kv => kv.Key == " buttons"));
            Assert.IsTrue(f.Cooldown(new HashSet<string>()).TrueForAll(kv => kv.Value >= Freshness.Never && kv.Value < 0));
        }

        [Test]
        public void TiredOpeningsAreKeptOffNotRetried()
        {
            var (b, llm) = Make();
            Say(b, "Nice place.");
            Assert.AreEqual(Freshness.Never, Bias(llm)["Vinny"]);
            Assert.AreEqual(Freshness.Never, Bias(llm)["Another"]);
        }

        [Test]
        public void ANameAfterAnAhIsDroppedInPlace()
        {
            var (b, llm) = Make();
            llm.Lines.Enqueue(Line("Ah, Vinny. The dark suits you."));
            var r = Say(b, "Nice place.");
            Assert.AreEqual("The dark suits you.", r.Say);
            Assert.AreEqual(0, r.Retries);
        }

        [TestCase("What's your name?", true)]
        [TestCase("Where are you from?", true)]
        [TestCase("Can I get a beer?", false)]
        [TestCase("Same again?", false)]
        [TestCase("Could you make me something sweet?", false)]
        [TestCase("Can I have a whiskey?", false)]
        public void AQuestionAboutSomethingElseOrdersNothing(string text, bool other)
        {
            Assert.AreEqual(other, BartenderBrain.AsksSomethingElse(text), text);
            if (!other)
                return;
            var (b, llm) = Make(action: "pour\", \"drink\": \"suds");
            var r = Say(b, text);
            Assert.AreEqual(("wipe_glass", ""), (r.Action, r.Drink));
        }

        [Test]
        public void SheMayCallItAShot()
        {
            var (b, llm) = Make(action: "pour");
            llm.Lines.Enqueue(Line("A shot? Oh, you're asking for fire."));
            var r = Say(b, "Can I get a shot?");
            Assert.AreEqual("A Hot Sauce Shot? Oh, you're asking for fire.", r.Say);
            Assert.AreEqual(0, r.Retries);
        }

        [Test]
        public void TheThirdDrinkFirstLineIsTurnedRound()
        {
            var (b, llm) = Make(action: "pour");
            llm.Lines.Enqueue(Line("Pacifico. Bright, for someone who isn't."));
            Say(b, "A Pacifico.");
            llm.Lines.Enqueue(Line("Bubbly. It giggles so you don't have to."));
            Say(b, "A Bubbly.");
            llm.Lines.Enqueue(Line("Suds, darling. Cheap, pale and flat by ten."));
            var r = Say(b, "A beer.");
            Assert.AreEqual("Cheap, pale and flat by ten. Suds, darling.", r.Say);
            Assert.AreEqual(0, r.Retries);
        }

        sealed class Tokens : ITokens
        {
            public int Calls;
            public System.Threading.Tasks.Task<HashSet<string>> SingleAsync(IReadOnlyList<string> texts, CancellationToken ct)
            {
                Calls++;
                return System.Threading.Tasks.Task.FromResult(new HashSet<string>(texts.Where(t => t != " bubbled")));
            }
        }

        [Test]
        public void OnlyWholeTokensAreBiased()
        {
            var f = new Freshness(new GodotRng(3));
            var bias = new List<KeyValuePair<string, double>> { new KeyValuePair<string, double>(" bubbled", -2), new KeyValuePair<string, double>(" cold", -2) };
            var t = new Tokens();
            for (int i = 0; i < 2; i++)
                CollectionAssert.AreEqual(new[] { " cold" }, f.WholeTokensAsync(bias, t, CancellationToken.None).Result.Select(kv => kv.Key));
            Assert.AreEqual(1, t.Calls, "each word is asked once");
        }

        [Test]
        public void ARecommendationIsARealDrink()
        {
            foreach (var text in new[] { "What do you recommend?", "What should I drink next?", "What would you order?" })
            {
                var (b, llm) = Make();
                llm.LastLine = Line("The board behind me knows, and so do I.");
                var r = Say(b, text);
                Assert.AreEqual("ask_menu", r.Action, text);
                Assert.AreEqual("", r.Drink, "nothing is ordered");
                Assert.AreEqual(1, BarMenu.NamedIn(User(llm).Split('\n').First(l => l.StartsWith("What you do"))).Count, User(llm));
            }
        }
    }
}
