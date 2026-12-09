// scripts/music.gd -> port/core/Audio/MusicPlan.cs, against golden/music (tools/port_export/music.gd). Card L1-33.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Audio;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Audio
{
    public class MusicPlanTests
    {
        static object Row(MusicTrack t) => new
        {
            file = t.File, sets = t.Sets, title = t.Title, author = t.Author, url = t.Url, licence = t.Licence,
            licence_url = t.LicenceUrl,
        };

        /// <summary>The real audio/music.txt, as the export read it (first item of the manifest case).</summary>
        static List<MusicTrack> RealManifest() =>
            MusicPlan.ParseManifest(Golden.Items("music", "manifest")[0].In.Str("text"));

        [Test]
        public void Manifest() => Golden.Run("music", "manifest", item =>
            MusicPlan.ParseManifest(item.In.Str("text")).Select(Row).ToList());

        [Test]
        public void ManifestMissingFile() => Assert.That(MusicPlan.ParseManifest(null), Is.Empty);

        [Test]
        public void Tracks()
        {
            var m = RealManifest();
            Golden.Run("music", "tracks", item => MusicPlan.Tracks(item.In.Str("set"), m));
        }

        [Test]
        public void SetFor()
        {
            var m = RealManifest();
            Golden.Run("music", "set_for", item =>
            {
                var own = item.In.Get("own");
                var mm = item.In.Get("meta_music");
                return MusicPlan.SetFor(item.In.Str("id"),
                    own.ValueKind == System.Text.Json.JsonValueKind.Null ? null : own.GetString(), m,
                    mm.ValueKind == System.Text.Json.JsonValueKind.Null ? null : mm.GetString(),
                    item.In.Bool("meta_long"), item.In.Str("meta_type"));
            });
        }

        [Test]
        public void Names() => Golden.Run("music", "names", item =>
        {
            string s = item.In.Str("s");
            var builtin = item.In.StrList("builtin");
            var reg = item.In.StrList("registry");
            var d = new Dictionary<string, object>
            {
                ["canon"] = MusicPlan.Canon(s),
                ["valid"] = MusicPlan.ValidSet(s, builtin, reg),
                ["valid_nobuiltin"] = MusicPlan.ValidSet(s, new List<string>(), reg),
            };
            if (item.Out.Has("place_true"))
            {
                d["place_true"] = MusicPlan.Place(true);
                d["place_false"] = MusicPlan.Place(false);
            }
            return d;
        });

        [Test]
        public void PlayTime() => Golden.Run("music", "play_time", item => MusicPlan.PlayTime(item.In.Double("length")));

        [Test]
        public void Shuffle() => Golden.Run("music", "shuffle", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var order = MusicPlan.Shuffle(item.In.Int("n"), item.In.Int("last"), rng);
            return new { order, state = rng.State };
        }, Tol.Exact);
    }
}
