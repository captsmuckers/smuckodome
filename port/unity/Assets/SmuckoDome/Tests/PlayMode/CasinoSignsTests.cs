using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using UnityEngine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The casino's neon signs (App/Casino/CasinoSigns.cs): a misspelt picture would leave a bare wall and no error.</summary>
    public class CasinoSignsTests
    {
        [Test]
        public void EveryPictureTheCasinoAsksForExists()
        {
            var dir = Path.Combine(Application.dataPath, "SmuckoDome", "App", "Casino");
            var call = new Regex(@"CasinoSigns\.(?:Pic|Plate)\(\w+, ""([a-z]+)""");
            var row = new Regex(@"foreach \(var g in new\[\] \{ ((?:""[a-z]+"",? ?)+)\}\)");
            var used = new HashSet<string>();
            foreach (var f in Directory.GetFiles(dir, "*.cs"))
            {
                var s = File.ReadAllText(f);
                foreach (Match m in call.Matches(s))
                    used.Add(m.Groups[1].Value);
                if (f.EndsWith("CasinoRoom.Wing.cs", System.StringComparison.Ordinal))
                    foreach (Match m in row.Matches(s))
                        foreach (Match w in Regex.Matches(m.Groups[1].Value, "[a-z]+"))
                            used.Add(w.Value);
            }
            Assert.Greater(used.Count, 15, "the signs in the code");
            foreach (var n in used)
            {
                CollectionAssert.Contains(CasinoSigns.Names, n);
                Assert.Greater(CasinoSigns.Width(n), 0.5f, n);
            }
            Assert.IsNotNull(Resources.Load<Texture2D>("Casino/exit"), "the exit sign's picture");
        }
    }
}
