// scripts/modes/paintball/maps.gd -> port/core/Paintball/Maps.cs, against golden/pbmaps (tools/port_export/pbmaps.gd).
// Card L1-36 (57a).
using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Paintball
{
    [NonParallelizable]
    public class PaintballMapsTests
    {
        [Test]
        public void Info() => Golden.Run("pbmaps", "info", item =>
        {
            string id = item.In.Str("id");
            return new { range = Maps.RangeOf(id), size = Maps.SizeOf(id), max_team = Maps.MaxTeamOf(id) };
        });

        [Test]
        public void Pick() => Golden.Run("pbmaps", "pick", item =>
        {
            Maps.Played.Clear();
            Maps.Played.AddRange(item.In.StrList("played"));
            string lab = item.In.Str("lab");
            var picks = new List<string>();
            foreach (int n in item.In.IntList("players"))
                picks.Add(Maps.Pick(n, Array.Empty<string>(), lab));
            return new { picks, played = new List<string>(Maps.Played) };
        });

        [Test]
        public void PickCommandLineWins()
        {
            Maps.Played.Clear();
            Assert.That(Maps.Pick(3, new[] { "--port=7810", "--pb-map=mall" }, "paintball_map_park"), Is.EqualTo("mall"));
            Assert.That(Maps.Pick(3, new[] { "--pb-map=nope" }, ""), Is.EqualTo("backyard"), "unknown id: ignored, rotation");
            Assert.That(Maps.Pick(3, new[] { "--pb-map=site", "--pb-map=park" }, ""), Is.EqualTo("site"), "first match wins");
            Assert.That(Maps.Played, Is.EqualTo(new[] { "mall", "backyard", "site" }));
        }

        [Test]
        public void SizeFitsAndHas()
        {
            Assert.That(Maps.SizeFits("small"), Is.EqualTo(new[] { 0, 10 }));
            Assert.That(Maps.SizeFits("medium"), Is.EqualTo(new[] { 0, 99 }));
            Assert.That(Maps.SizeFits("large"), Is.EqualTo(new[] { 6, 99 }));
            Assert.That(Maps.SizeFits("huge"), Is.EqualTo(new[] { 0, 99 }));
            Assert.That(Maps.Has("park"), Is.True);
            Assert.That(Maps.Has("Park"), Is.False);
        }

        [Test]
        public void PlayedKeepsTwenty()
        {
            Maps.Played.Clear();
            for (int i = 0; i < 25; i++)
                Maps.Pick(0, Array.Empty<string>(), "paintball");
            Assert.That(Maps.Played.Count, Is.EqualTo(20));
        }
    }
}
