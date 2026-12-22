// scripts/intros.gd -> port/core/Modes/Intros.cs, against golden/intros (tools/port_export/intros.gd). Card L1-34.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes
{
    public class IntrosTests
    {
        /// <summary>A META.card from the golden input (the test's own reader; the port never sees JSON).</summary>
        static IntroCard? FromJson(JsonElement e)
        {
            if (e.ValueKind != JsonValueKind.Object)
                return null;
            static List<(string, string)>? Rows(JsonElement o, string k) => o.Has(k)
                ? o.Get(k).EnumerateArray().Select(r => (r[0].GetString()!, r[1].GetString()!)).ToList()
                : null;
            return new IntroCard
            {
                Goal = e.Has("goal") ? e.Str("goal") : null,
                How = e.Has("how") ? e.StrList("how") : null,
                Tip = e.Has("tip") ? e.Str("tip") : null,
                Team = e.Has("team") ? e.Str("team") : null,
                Score = e.Has("score") ? e.Str("score") : null,
                Controls = Rows(e, "controls"),
                ControlsPad = Rows(e, "controls_pad"),
            };
        }

        /// <summary>The card as the GDScript Dictionary: only the keys that are present.</summary>
        static Dictionary<string, object?> ToDict(IntroCard c)
        {
            var d = new Dictionary<string, object?>();
            if (c.Goal != null) d["goal"] = c.Goal;
            if (c.How != null) d["how"] = c.How;
            if (c.Tip != null) d["tip"] = c.Tip;
            if (c.Team != null) d["team"] = c.Team;
            if (c.Score != null) d["score"] = c.Score;
            if (c.Controls != null) d["controls"] = c.Controls;
            if (c.ControlsPad != null) d["controls_pad"] = c.ControlsPad;
            return d;
        }

        [Test]
        public void Cards() => Golden.Run("intros", "cards", item =>
        {
            string id = item.In.Str("id");
            var meta = FromJson(item.In.Get("meta_card"));
            IntroCard? Lookup(string x) => x == id ? meta : null;
            var c = Intros.Card(id, Lookup);
            if (id == "kart")   // (the port's own since 2026-12-21: the hooks' two lines, where Godot's yard sale had one; the rest is compared)
            {
                Assert.That(c.How![3], Does.Contain("hook").And.Contain("two"));
                Assert.That(c.How[4], Does.Contain("{slap}").And.Contain("behind"));
                Assert.IsTrue(c.Controls!.Any(r => r.Item1 == "{look_back}") && c.ControlsPad!.Any(r => r.Item1 == "{look_back}"), "looking back is the port's own too");
                c = new IntroCard { Goal = c.Goal, How = c.How.Take(3).Append("Drive through a YARD SALE box for an item, {slap} to use it. The further back you are, the better the item.").ToList(),
                    Tip = c.Tip, Team = c.Team, Score = c.Score, Controls = c.Controls!.Where(r => r.Item1 != "{look_back}").ToArray(), ControlsPad = c.ControlsPad!.Where(r => r.Item1 != "{look_back}").ToArray() };
            }
            return new
            {
                card = ToDict(c),
                has_card = Intros.HasCard(id, Lookup),
            };
        }, names: Renamed.Kart);

        [Test]
        public void CardsTableOrder()
        {
            var want = new[] { "lobby", "moving", "elevator", "bombs", "derby", "hottub", "bridge", "fire", "tug", "siege",
                "lunch", "tltw", "ltw", "kart", "paintball" };
            Assert.That(Intros.Cards.Keys(), Is.EqualTo(want));
        }
    }
}
