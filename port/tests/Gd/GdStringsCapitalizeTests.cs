// GdStrings.Capitalize against values printed by godot 4.7.2 headless on 2026-12-09 (String.capitalize()).
using NUnit.Framework;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Tests.Gd
{
    public class GdStringsCapitalizeTests
    {
        [TestCase("sprinkler jump", "Sprinkler Jump")]
        [TestCase("floor_is_lava", "Floor Is Lava")]
        [TestCase("FloorIsLava", "Floor Is Lava")]
        [TestCase("tug of war", "Tug Of War")]
        [TestCase("TLTW", "Tltw")]
        [TestCase("hello", "Hello")]
        [TestCase("", "")]
        [TestCase("a", "A")]
        [TestCase("big_rick", "Big Rick")]
        [TestCase("Ready or Not", "Ready Or Not")]
        [TestCase("kart2race", "Kart 2 Race")]
        [TestCase("HTTPRequest", "Http Request")]
        [TestCase("x  y", "X Y")]
        [TestCase("_lead_", "Lead")]
        [TestCase("ALL CAPS here", "All Caps Here")]
        [TestCase("camelCase", "Camel Case")]
        [TestCase("3d_mode", "3d Mode")]
        [TestCase("Deadline", "Deadline")]
        public void Capitalize(string s, string want) => Assert.AreEqual(want, GdStrings.Capitalize(s));
    }
}
