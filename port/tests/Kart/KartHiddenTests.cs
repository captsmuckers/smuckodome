using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Settings;

namespace SmuckoDome.Core.Tests.Kart
{
    /// <summary>Tracks that aren't ready (KartRace.NotReady) are offered nowhere, and a cup without one of its tracks still ends.</summary>
    [NonParallelizable]
    public class KartHiddenTests
    {
        [TearDown]
        public void Back() => KartRace.Hidden = Array.Empty<string>();

        [Test]
        public void NobodyIsOfferedThem()
        {
            foreach (var id in KartRace.NotReady)
                Assert.Contains(id, KartRace.TrackIds, "a track that exists");
            Assert.AreEqual(12, MapVote.DefaultChoices("kart").Count(c => c.Single));
            KartRace.Hidden = KartRace.NotReady;
            var cards = MapVote.DefaultChoices("kart");
            Assert.AreEqual(12 - KartRace.NotReady.Length, cards.Count(c => c.Single));
            foreach (var c in cards)
            {
                Assert.IsFalse(c.ClipLevels.Any(KartRace.IsHidden), c.Id);
                Assert.IsFalse(KartRace.IsHidden(c.Id));
                if (!c.Single)
                {
                    int open = KartRace.Cups.First(k => k.Id == c.Id).Tracks.Count(t => !KartRace.NotReady.Contains(t));
                    Assert.AreEqual((open, open), (c.ClipLevels.Count, c.Tracks.Count), c.Id);
                }
            }
        }

        [Test]
        public void ACupEndsAfterItsOpenTracks([Values(false, true)] bool hide)
        {
            KartRace.Hidden = hide ? KartRace.NotReady : Array.Empty<string>();
            foreach (var c in KartRace.Cups)
            {
                int n = hide ? c.Tracks.Count(t => !KartRace.NotReady.Contains(t)) : 4;
                Assert.AreEqual((n, n, n), (c.Open.Length, KartRace.CupRaces(c.Id), KartRace.CupRaces(c.Name)));
                Assert.AreEqual(4, c.Tracks.Length);
                for (int i = 0; i < n; i++)
                    Assert.AreEqual(i == n - 1, KartRace.LastOf(new KartCupState { Id = c.Id, Race = i }), c.Id + " race " + (i + 1));
            }
        }
    }
}
