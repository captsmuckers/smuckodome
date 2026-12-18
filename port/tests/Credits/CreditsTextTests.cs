using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Credits;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Credits
{
    /// <summary>scripts/ui/credits.gd's text parts against Godot's own output over the same CREDITS.txt files
    /// (port/golden/credits, tools/port_export/credits.gd).</summary>
    public class CreditsTextTests
    {
        static List<(string, string?)> Files(JsonElement inp) =>
            inp.List("files").Select(f => (f.Str("path"), (string?)f.Str("text"))).ToList();

        [Test]
        public void OtherLines() => Golden.Run("credits", "other_lines", item => CreditsText.OtherLines(Files(item.In)));

        [Test]
        public void CcByModels() => Golden.Run("credits", "cc_by_models", item => CreditsText.CcByModels(Files(item.In)));

        [Test]
        public void LicenceText() => Golden.Run("credits", "licence_text", item => CreditsText.LicenceText(item.In.Str("licence")));

        /// <summary>The branches the real files don't reach, by credits.gd's code: "#" lines outside the music block,
        /// a CC BY block in a non-model file (shown as lines, not as model rows), CC BY 4.0, "CC-BY", a "Where: (" header.</summary>
        [Test]
        public void Branches()
        {
            var files = new List<(string, string?)>
            {
                ("res://audio/CREDITS.txt", "# about this file\nBoing: CC0.\nVoices (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/):\n- a.ogg: \"Yell\" by Ann (https://x.org/a)\n"),
                ("res://models/CREDITS.txt", "Hats: (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/)\n- hat.glb: \"Top Hat\" by Bo (https://x.org/h)\nShoes CC-BY https://creativecommons.org/licenses/by/3.0/\n- s.glb: \"Shoe\" by Cy (https://x.org/s)\n# a note\nPlain: CC0.\n"),
            };
            Assert.AreEqual(new[] { "Boing: CC0.", "Plain: CC0." }, CreditsText.OtherLines(files).ToArray(), "no # lines, no CC BY blocks (any file)");
            var m = CreditsText.CcByModels(files);
            Assert.AreEqual(2, m.Count, "model files only: the audio file's CC BY rows aren't models");
            Assert.AreEqual("Top Hat", m[0]["title"]);
            Assert.AreEqual("Hats", m[0]["where"], "\"Hats:\" before \" (\": the colon trimmed");
            Assert.AreEqual("CC BY 4.0", m[0]["licence"]);
            Assert.AreEqual("https://creativecommons.org/licenses/by/4.0/", m[0]["licence_url"]);
            Assert.AreEqual("Shoe", m[1]["title"], "CC-BY counts too");
            Assert.AreEqual("CC BY 3.0", m[1]["licence"], "no version: 3.0");
        }

        [Test]
        public void FilesInOrder()
        {
            Assert.AreEqual(5, CreditsText.Files.Length);
            Assert.AreEqual(new[] { "audio", "models", "models_surfaces", "models_characters", "models_wear" }, CreditsText.Files.Select(CreditsText.ResourceName).ToArray());
        }
    }
}
