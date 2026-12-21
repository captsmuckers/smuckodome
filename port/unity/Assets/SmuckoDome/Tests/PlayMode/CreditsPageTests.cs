using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Credits;
using SmuckoDome.Game.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Settings &gt; Credits: credits.gd's MODELS (CC BY) and SOUNDS AND MODELS parts, from the CREDITS.txt files
    /// the build carries (Editor/AssetSync -&gt; Resources/Credits), parsed by Core CreditsText (golden-checked).</summary>
    public class CreditsPageTests
    {
        [SetUp]
        public void Fresh() => UserSettings.UseMemory();

        static List<string> Texts(VisualElement page, string name) => page.Query<Label>(name).ToList().Select(l => l.text).ToList();

        [Test]
        public void TheRealFiles()
        {
            foreach (var f in CreditsText.Files)
                Assert.IsNotNull(Resources.Load<TextAsset>("Credits/" + CreditsText.ResourceName(f)), "AssetSync copied " + f);
            var s = new SettingsScreen();
            s.Open();
            s.Show("Credits");
            var page = s.Root.Q("page_Credits");
            var heads = Texts(page, "head");
            Assert.AreEqual(new[] { "MUSIC", "MODELS (CC BY)", "SOUNDS AND MODELS" }, heads.ToArray());
            var files = SettingsScreen.CreditFiles();
            Assert.AreEqual(CreditsText.CcByModels(files).Count, Texts(page, "model").Count);
            StringAssert.StartsWith("\"Animated Zombie\" Quaternius", Texts(page, "model")[0], "the CC BY rows (Godot's golden has this first)");
            var other = Texts(page, "other");
            Assert.AreEqual(CreditsText.OtherLines(files), other);
            Assert.AreEqual("Sounds and music: Kenney (www.kenney.nl), Creative Commons Zero (CC0).", other[0]);
            // the Unity build's own CC BY models (Resources/Credits/models_thirdparty.txt), after Godot's
            var models = Texts(page, "model");
            CollectionAssert.IsSubsetOf(new[] { "\"Blackjack Table\" Ravi Jangid", "\"Roulette Table\" Notto", "\"Pool Table Traditional\" fizyman" }, models);
            StringAssert.StartsWith("\"Pool Table Traditional\" fizyman", models[models.Count - 1]);
            CollectionAssert.Contains(other, "Dartboard (LILITH'S and the Rec Room): \"Dartboard\" by Poly Haven (polyhaven.com), Creative Commons Zero (CC0).");
        }

        [Test]
        public void FromTheFilesGiven()
        {
            var was = SettingsScreen.CreditFiles;
            try
            {
                SettingsScreen.CreditFiles = () => new List<(string, string?)>
                {
                    ("res://audio/CREDITS.txt", "# a comment\nBoing: made up, CC0.\n# music begin\nA song line\n# music end\n"),
                    ("res://models/CREDITS.txt", "Hats (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/):\n- hat.glb: \"Top Hat\" by Someone (https://example.org/hat)\nPlain models: CC0.\n"),
                };
                var s = new SettingsScreen();
                s.Open();
                s.Show("Credits");
                var page = s.Root.Q("page_Credits");
                Assert.AreEqual(new[] { "\"Top Hat\" Someone" }, Texts(page, "model").ToArray());
                Assert.AreEqual(new[] { "    Hats  ·  https://example.org/hat" }, Texts(page, "model_where").ToArray());
                Assert.AreEqual(new[] { "Boing: made up, CC0.", "Plain models: CC0." }, Texts(page, "other").ToArray(), "no comments, no music block, no CC BY block");
            }
            finally
            {
                SettingsScreen.CreditFiles = was;
            }
        }
    }
}
