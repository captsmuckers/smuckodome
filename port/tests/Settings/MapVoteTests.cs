// scripts/map_vote.gd -> port/core/Settings/MapVote.cs, against golden/mapvote (tools/port_export/mapvote.gd),
// plus property tests for RANDOM (winner's pick_random draws from the global generator).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Settings;
using SmuckoDome.Core.Tests.Harness;
using static SmuckoDome.Core.Tests.Settings.SettingsFixture;

namespace SmuckoDome.Core.Tests.Settings
{
    public class MapVoteTests
    {
        static object KeyedInt<TV>(GdDict<int, TV> d) => new Dictionary<string, object?>
        {
            ["keys"] = d.Keys(),
            ["values"] = d.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value),
        };

        static object State(MapVote mv) => new
        {
            votes = KeyedInt(mv.Votes),
            @lock = mv.Lock,
            rolled = mv.Rolled,
            mode = mv.Mode,
            n_fit = mv.NFit,
            choices = mv.Choices.Select(c => new List<object?> { c.Id, c.Ok }).ToList(),
        };

        [Test]
        public void Statics() => Golden.Run("mapvote", "statics", item =>
        {
            var m = item.In.Str("mode");
            int n = item.In.Int("players");
            var ok = new Dictionary<string, object?>();
            foreach (var c in MapVote.DefaultChoices(m))
                ok[c.Id] = MapVote.DefaultOk(m, c.Id, n);
            foreach (var id in new[] { "nope", "random", "" })
                ok[id] = MapVote.DefaultOk(m, id, n);
            return new
            {
                choices_for = CardsJson(MapVote.ChoicesFor(m, n)),
                default_ok = ok,
                has_maps = MapVote.HasMaps(m),
                default_choices = CardsJson(MapVote.DefaultChoices(m)),
            };
        }, names: Renamed.Kart);

        [Test]
        public void Sessions() => Golden.Run("mapvote", "sessions", item =>
        {
            var g = new GodotGlobalRandom(0);
            g.Seed(item.In.Long("seed"));
            var mv = new MapVote(g);
            var outs = new List<object>();
            foreach (var op in item.In.List("ops"))
            {
                object? r = null;
                switch (op.Str(0))
                {
                    case "begin": mv.Begin(op.Str(1), op.Int(2)); break;
                    case "ask": mv.Ask(op.Int(1), op.Str(2), op[3].GetBoolean(), op.Str(4)); break;
                    case "refit": mv.Refit(op.Int(1)); break;
                    case "leader": r = mv.Leader(op[1].IntList(), op.Str(2)); break;
                    case "tally": r = Keyed(mv.Tally(op[1].IntList())); break;
                    case "winner": r = mv.Winner(op[1].IntList(), op.Str(2)); break;
                    case "hud":
                    {
                        var h = mv.Hud(op[1].IntList(), op.Str(2));
                        r = new { c = CardsJson(h.C), v = KeyedInt(h.V), @lock = h.Lock, cur = h.Cur, lead = h.Lead, n = Keyed(h.N) };
                        break;
                    }
                    case "steps": r = mv.Steps(); break;
                    case "active": r = mv.Active(); break;
                    case "ok": r = mv.Ok(op.Str(1)); break;
                }
                outs.Add(new { r, s = State(mv) });
            }
            return outs;
        }, names: Renamed.Kart);

        /// <summary>The vote cards call Kart's cups and tracks what the race does.</summary>
        [Test]
        public void KartsCardsSayWhatTheRaceSays()
        {
            foreach (var c in MapCatalog.KartCups)
            {
                Assert.AreEqual(KartRace.CupOf(c.Id)!.Name, c.Name);
                CollectionAssert.AreEqual(KartRace.CupOf(c.Id)!.Tracks.Select(KartRace.TitleOf), c.Tracks);
            }
            foreach (var (id, title) in MapCatalog.KartTracks)
                Assert.AreEqual(KartRace.TitleOf(id), title);
            CollectionAssert.AreEqual(new[] { "ROOKIE CUP", "SMUCKODOME SPEEDWAY", "GRIDLOCK" },
                new[] { KartRace.CupOf("cup_picnic")!.Name, KartRace.TitleOf("court"), KartRace.TitleOf("alley") });
        }

        [Test]
        public void RandomWinnerIsAnOkMap()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var g = new GodotGlobalRandom(0);
                g.Seed(seed);
                var mv = new MapVote(g);
                string mode = seed % 2 == 0 ? "paintball" : "kart";
                int players = seed % 18;
                mv.Begin(mode, players);
                mv.Ask(1, "map:" + MapVote.Random, false, "");
                string w = mv.Winner(new List<int> { 1 }, "backyard");
                var pool = mv.Steps().Where(s => s != MapVote.Random).ToList();
                Assert.That(pool, Does.Contain(w), $"seed {seed}: RANDOM rolled {w}, not one of the maps that suit");
                Assert.AreEqual(w, mv.Rolled, $"seed {seed}: Rolled must be the roll");
                Assert.AreEqual(MapVote.Random, mv.Leader(new List<int> { 1 }, "backyard"), "the vote itself stays RANDOM");
            }
        }

        [Test]
        public void RandomUsesOneDrawPerRoll()
        {
            var a = new GodotGlobalRandom(0);
            a.Seed(99);
            var mv = new MapVote(a);
            mv.Begin("paintball", 8);
            mv.Ask(1, "map:random", false, "");
            var rolls = new List<string>();
            for (int k = 0; k < 50; k++)
                rolls.Add(mv.Winner(new List<int> { 1 }, ""));
            var b = new GodotGlobalRandom(0);
            b.Seed(99);
            var pool = mv.Steps().Where(s => s != MapVote.Random).ToList();
            var want = Enumerable.Range(0, 50).Select(_ => b.PickRandom(pool)).ToList();
            CollectionAssert.AreEqual(want, rolls, "winner() = one pool.pick_random() per call (global generator)");
            Assert.That(rolls.Distinct().Count(), Is.GreaterThan(1), "RANDOM should not always roll the same map");
        }

        [Test]
        public void ImapVoteMembers()
        {
            var mv = new MapVote(new GodotGlobalRandom(1));
            mv.Begin("kart", 4);
            IMapVote i = mv;
            Assert.IsTrue(i.Active());
            Assert.IsFalse(i.Locked);
            i.SetVote(3, "cup_thunder");
            Assert.AreEqual("cup_thunder", mv.Votes[3]);
            i.Ask(3, "map_lock", true, "cup_picnic");
            Assert.IsTrue(i.Locked);
            Assert.AreEqual("cup_thunder", mv.Lock);
            i.ClearLock();
            Assert.IsFalse(i.Locked);
            Assert.AreEqual("", i.Ask(3, "map_lock", true));
            Assert.AreEqual("cup_thunder", mv.Lock, "Ask(pid, what, editor) = Ask(pid, what, editor, \"\")");
            Assert.IsTrue(i.Ok("cup_inferno"));
            Assert.IsFalse(i.Ok("court"), "single tracks are not vote cards");
            Assert.AreEqual("cup_thunder", i.Leader(new List<int> { 3 }, "cup_picnic"));
        }
    }
}
