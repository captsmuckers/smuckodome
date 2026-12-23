// What's rung up is what they asked for (2026-12-23). Fakes only.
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
    public class OrderTests
    {
        static (BartenderBrain brain, FakeLlm llm) Make(long seed = 7, string action = "wipe_glass")
        {
            var llm = new FakeLlm { Action = action };
            return (new BartenderBrain(llm, Repo.Persona(), new GodotRng(seed)), llm);
        }

        static string Line(string say, string mood = "sultry") => Json.Write(new GdDict<string, object?> { ["say"] = say, ["mood"] = mood });

        static BrainReply Say(BartenderBrain b, string who, string text) => b.RespondAsync(who, text, new BarState { Chips = 300 }, CancellationToken.None).Result;

        [TestCase("What's your name?", true)]
        [TestCase("Where are you from?", true)]
        [TestCase("Can I get a beer?", false)]
        [TestCase("Same again?", false)]
        [TestCase("Can I have a whiskey?", false)]
        public void AQuestionAboutSomethingElseOrdersNothing(string text, bool other)
        {
            Assert.AreEqual(other, BartenderBrain.AsksSomethingElse(text), text);
            if (!other)
                return;
            var (b, llm) = Make(action: "pour\", \"drink\": \"suds");
            llm.Lines.Enqueue(Line("Lilith, and that's all you get."));
            var r = Say(b, "Vinny", text);
            Assert.AreEqual(("wipe_glass", ""), (r.Action, r.Drink));
        }

        [Test]
        public void MoonMilkBeforeAnIt() => CollectionAssert.Contains(BarMenu.NamedIn("Moon Milk. It won't help."), BarMenu.ById("moon"));
    }
}
