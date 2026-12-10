// scripts/procgen/level_seed.gd + round_mode.gd level_seed_for -> port/core/Procgen/LevelSeed.cs (card P4-S-FW-05a),
// against golden/level_seed/*.json (tools/port_export/level_seed.gd). Everything is exact.
// The exporter fakes Seeded.random_seed() as 900000 + call number and counts the calls; FakeRandom does the same.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Procgen;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Procgen
{
    public class LevelSeedTests
    {
        const long RandBase = 900000;

        sealed class FakeRandom
        {
            public int Calls;
            public long Next() => RandBase + ++Calls;
        }

        static string? NullableStr(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetString();
        static long? NullableLong(JsonElement e) => e.ValueKind == JsonValueKind.Null ? (long?)null : e.GetInt64();

        static Dictionary<string, string> Env(JsonElement e)
        {
            var d = new Dictionary<string, string>();
            foreach (var p in e.EnumerateObject())
                d[p.Name] = p.Value.GetString()!;
            return d;
        }

        /// <summary>The exporter's FakeGame JSON -> LevelSeed.Game (null game -> null).</summary>
        static LevelSeed.Game? Game(JsonElement g)
        {
            if (g.ValueKind == JsonValueKind.Null)
                return null;
            var pm = g.Get("prematch");
            var md = g.Get("mode");
            bool row = pm.ValueKind != JsonValueKind.Null && md.ValueKind != JsonValueKind.Null
                && pm.Str("store_mode_id") == g.Str("mode_id") && pm.StrList("rows").Contains("level");
            return new LevelSeed.Game
            {
                IsServer = g.Bool("is_server"),
                LevelRow = row,
                Level = md.ValueKind == JsonValueKind.Null ? null : NullableLong(md.Get("level")),
                Replay = g.Str("replay"),
            };
        }

        static LevelSeed.Opts Opts(JsonElement o) => new LevelSeed.Opts
        {
            SeededLabs = o.Has("seeded_labs") ? o.StrList("seeded_labs") : new List<string>(),
            ClassicLabs = o.Has("classic_labs") ? o.Str("classic_labs") : "",
        };

        /// <summary>The process context the exporter shimmed (args, env, Net.lab) for this item's game and prefix.</summary>
        static LevelSeed.Context Ctx(JsonElement i, LevelSeed.Game? game)
        {
            var env = Env(i.Get("env"));
            return LevelSeed.ContextFor(game, i.Str("prefix"), NullableStr(i.Get("lab")), i.StrList("args"),
                k => env.TryGetValue(k, out var v) ? v : null);
        }

        [Test]
        public void Label() => Golden.Run("level_seed", "label", item =>
        {
            var c = item.In.Get("classic");
            return c.ValueKind == JsonValueKind.Null
                ? LevelSeed.Label(item.In.Long("s"), item.In.Str("noun"))
                : LevelSeed.Label(item.In.Long("s"), item.In.Str("noun"), c.GetString()!);
        }, Tol.Exact);

        [Test]
        public void Keys() => Golden.Run("level_seed", "keys", item => item.In.Str("op") == "level_key"
            ? (object)LevelSeed.LevelKey(item.In.Str("prefix"), item.In.Long("s"))
            : LevelSeed.FromKey(item.In.Str("prefix"), item.In.Str("key")), Tol.Exact);

        [Test]
        public void Forced() => Golden.Run("level_seed", "forced", item => LevelSeed.Forced(item.In.Str("prefix"),
            new LevelSeed.Context { Args = item.In.StrList("args"), Env = Env(item.In.Get("env")) }), Tol.Exact);

        [Test]
        public void Resolve() => Golden.Run("level_seed", "resolve", item =>
        {
            var c = item.In.Get("ctx");
            var ctx = new LevelSeed.Context { Replay = c.Str("replay"), Lab = c.Str("lab"), Args = c.StrList("args"), Env = Env(c.Get("env")) };
            return LevelSeed.Resolve(item.In.Str("prefix"), ctx, Opts(item.In.Get("opts")));
        }, Tol.Exact);

        [Test]
        public void Context() => Golden.Run("level_seed", "context", item =>
        {
            var r = NullableStr(item.In.Get("game_replay"));
            var game = r == null ? null : new LevelSeed.Game { Replay = r };
            var ctx = Ctx(item.In, game);
            return new Dictionary<string, object?>
            {
                ["replay"] = ctx.Replay, ["lab"] = ctx.Lab, ["args"] = ctx.Args.ToList(),
                ["env"] = ctx.Env.ToDictionary(kv => kv.Key, kv => (object?)kv.Value),
            };
        }, Tol.Exact);

        [Test]
        public void SettingSeed() => Golden.Run("level_seed", "setting_seed", item => LevelSeed.SettingSeed(Game(item.In.Get("game"))), Tol.Exact);

        [Test]
        public void Pick() => Golden.Run("level_seed", "pick", item =>
        {
            var game = Game(item.In.Get("game"));
            var rnd = new FakeRandom();
            long s = LevelSeed.Pick(game, item.In.Str("prefix"), Ctx(item.In, game), Opts(item.In.Get("opts")), rnd.Next);
            return new Dictionary<string, object?> { ["seed"] = s, ["random_calls"] = (long)rnd.Calls };
        }, Tol.Exact);

        [Test]
        public void SeedFor() => Golden.Run("level_seed", "seed_for", item =>
        {
            var game = Game(item.In.Get("game"));
            var rnd = new FakeRandom();
            long s = LevelSeed.SeedFor(item.In.Str("prefix"), NullableLong(item.In.Get("level")), game, Ctx(item.In, game),
                Opts(item.In.Get("opts")), rnd.Next);
            return new Dictionary<string, object?> { ["seed"] = s, ["random_calls"] = (long)rnd.Calls };
        }, Tol.Exact);

        /// <summary>seeded.gd random_seed: randi_range(1, 999999) on a fresh generator; with a fixed entropy it is the
        /// Godot draw for that seed, and it never leaves 1..999999.</summary>
        [Test]
        public void RandomSeedRange()
        {
            for (long e = -50; e < 2000; e++)
            {
                long s = LevelSeed.RandomSeed(e * 7919);
                Assert.That(s, Is.InRange(1L, 999999L), "entropy " + e);
                Assert.That(LevelSeed.RandomSeed(e * 7919), Is.EqualTo(s));
            }
            var r = new SmuckoDome.Core.Rng.GodotRng(12345);
            Assert.That(LevelSeed.RandomSeed(12345), Is.EqualTo((long)r.RandiRange(1, 999999)));
            Assert.That(LevelSeed.RandomSeed(), Is.InRange(1L, 999999L));
        }
    }
}
