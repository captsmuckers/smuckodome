// Port of scripts/procgen/level_seed.gd (the pure half: pick, setting_seed, resolve, forced, context, level_key,
// from_key, label) and scripts/modes/round_mode.gd:411-418 level_seed_for. Card P4-S-FW-05a.
// The handshake (send / send_all: the `_c_seed` RPC on the mode node) is the engine's: Game/World/LevelSeedSync.cs
// (card P4-S-FW-05b). Golden: golden/level_seed (tools/port_export/level_seed.gd); tests: tests/Procgen/LevelSeedTests.cs.
using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Procgen
{
    /// <summary>
    /// Which seed a procedural level is built from. Seed rules: 0 = the classic hand-built level, 1..999999 =
    /// generated, -1 = not known yet (a client waiting for the server's seed message).
    /// Resolution order (Pick on the server; Resolve is the same without the random fallback):
    ///   0. the pre-match LEVEL row (SettingSeed): CLASSIC or a typed seed wins;
    ///   1. the replay key "&lt;prefix&gt;:N" (practice round -> real round, restarts: LevelKey);
    ///   2. --level-seed=N, else env LEVEL_SEED; 3. --&lt;prefix&gt;-seed=N, else env &lt;PREFIX&gt;_SEED;
    ///   4. inside a lab: 0 unless the lab opts in (Opts.SeededLabs / Opts.ClassicLabs);
    ///   5. else a random seed (host only: clients never pick, they wait for the server's seed message).
    /// </summary>
    public static class LevelSeed
    {
        /// <summary>level_seed.gd CLASSIC</summary>
        public const long Classic = 0;
        /// <summary>level_seed.gd UNKNOWN</summary>
        public const long Unknown = -1;
        /// <summary>level_seed.gd RPC: the mode node's seed message name in the Godot build.</summary>
        public const string Rpc = "_c_seed";

        /// <summary>What Pick / SettingSeed read off `game`.</summary>
        public sealed class Game
        {
            /// <summary>game.is_server</summary>
            public bool IsServer;
            /// <summary>The mode shows a pre-match LEVEL row: game.prematch != null, game.mode != null,
            /// prematch.store.mode_id == game.mode_id and store.has_row("level").</summary>
            public bool LevelRow;
            /// <summary>game.mode.setting("level"): null (no such setting), -1 GENERATED, 0 CLASSIC, N a typed seed.</summary>
            public long? Level;
            /// <summary>game.replay_level ("" = none).</summary>
            public string Replay = "";
        }

        /// <summary>level_seed.gd context(): what Resolve looks at.</summary>
        public sealed class Context
        {
            /// <summary>game.replay_level ("" without a game).</summary>
            public string Replay = "";
            /// <summary>Net.lab ("" outside labs).</summary>
            public string Lab = "";
            /// <summary>The user command line args (after "--").</summary>
            public IReadOnlyList<string> Args = Array.Empty<string>();
            /// <summary>LEVEL_SEED and &lt;PREFIX&gt;_SEED when set (other keys are ignored).</summary>
            public IReadOnlyDictionary<string, string> Env = new Dictionary<string, string>();
        }

        /// <summary>pick()'s opts.</summary>
        public sealed class Opts
        {
            /// <summary>"seeded_labs": labs that get a random / forced seed instead of the classic level.</summary>
            public IReadOnlyList<string> SeededLabs = Array.Empty<string>();
            /// <summary>"classic_labs": only labs starting with this default to 0 ("" = every lab).</summary>
            public string ClassicLabs = "";
        }

        /// <summary>level_seed.gd:45-50 pick (server only): rules 0-5. randomSeed is rule 5 (Seeded.random_seed in
        /// Godot; RandomSeed() here), called at most once and only when nothing else decided.</summary>
        public static long Pick(Game? game, string prefix, Context ctx, Opts? opts, Func<long> randomSeed)
        {
            long ps = SettingSeed(game);
            if (ps >= 0)
                return ps;
            long s = Resolve(prefix, ctx, opts);
            return s >= 0 ? s : randomSeed();
        }

        /// <summary>level_seed.gd:57-66 setting_seed: rule 0; -1 when the mode has no LEVEL row (or not the server).</summary>
        public static long SettingSeed(Game? game)
        {
            if (game == null || !game.IsServer || !game.LevelRow)
                return Unknown;
            long? v = game.Level;
            return v != null && v.Value >= 0 ? v.Value : Unknown;
        }

        /// <summary>level_seed.gd:70-81 resolve: rules 1-4; -1 = none decided.</summary>
        public static long Resolve(string prefix, Context ctx, Opts? opts = null)
        {
            string rl = ctx.Replay ?? "";
            if (rl.StartsWith(prefix + ":", StringComparison.Ordinal))
                return Math.Max(GdVar.Int(rl.Substring(prefix.Length + 1)), 0);
            long f = Forced(prefix, ctx);
            if (f >= 0)
                return f;
            string lab = ctx.Lab ?? "";
            string classicLabs = opts?.ClassicLabs ?? "";
            if (lab != "" && lab.StartsWith(classicLabs, StringComparison.Ordinal) && !Contains(opts?.SeededLabs, lab))
                return Classic;
            return Unknown;
        }

        static bool Contains(IReadOnlyList<string>? list, string s)
        {
            if (list == null)
                return false;
            foreach (var x in list)
                if (x == s)
                    return true;
            return false;
        }

        /// <summary>level_seed.gd:84-101 forced: rules 2-3 only; -1 if none. For each key in order (--level-seed=,
        /// env LEVEL_SEED, --&lt;prefix&gt;-seed=, env &lt;PREFIX&gt;_SEED) only the FIRST matching arg counts; a value that
        /// is not a whole number (String.is_valid_int) moves on to the next key; negatives clamp to 0.</summary>
        public static long Forced(string prefix, Context ctx)
        {
            var args = ctx.Args ?? Array.Empty<string>();
            var env = ctx.Env;
            var keys = new[] { "--level-seed=", "env:LEVEL_SEED", "--" + prefix + "-seed=", "env:" + prefix.ToUpperInvariant() + "_SEED" };
            foreach (var key in keys)
            {
                string v = "";
                if (key.StartsWith("env:", StringComparison.Ordinal))
                {
                    if (env != null && env.TryGetValue(key.Substring(4), out var ev))
                        v = ev ?? "";
                }
                else
                {
                    foreach (var a in args)
                    {
                        if (a.StartsWith(key, StringComparison.Ordinal))
                        {
                            v = a.Substring(key.Length);
                            break;
                        }
                    }
                }
                if (IsValidInt(v))
                    return Math.Max(GdVar.Int(v), 0);
            }
            return Unknown;
        }

        /// <summary>String.is_valid_int(): an optional single leading '+' or '-', then one or more digits 0-9.</summary>
        static bool IsValidInt(string s)
        {
            int i = 0;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
                i++;
            if (i >= s.Length)
                return false;
            for (; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9')
                    return false;
            return true;
        }

        /// <summary>level_seed.gd:106-117 context, with the process parts passed in: lab = Net.lab (null: no Net
        /// node, ""), args = the user command line args, env = an environment lookup (null = unset).</summary>
        public static Context ContextFor(Game? game, string prefix, string? lab, IReadOnlyList<string> args, Func<string, string?> env)
        {
            var e = new Dictionary<string, string>();
            foreach (var k in new[] { "LEVEL_SEED", prefix.ToUpperInvariant() + "_SEED" })
            {
                string? v = env(k);
                if (v != null)
                    e[k] = v;
            }
            return new Context { Replay = game?.Replay ?? "", Lab = lab ?? "", Args = new List<string>(args), Env = e };
        }

        /// <summary>level_seed.gd:122-123 level_key: "&lt;prefix&gt;:&lt;seed&gt;"; "" while unknown.</summary>
        public static string LevelKey(string prefix, long s) => s >= 0 ? GdFormat.F("%s:%d", prefix, s) : "";

        /// <summary>level_seed.gd:127-128 from_key: the seed in a level key ("fil:482913" -> 482913; String.to_int,
        /// so "fil:12x3" -> 123, negatives -> 0); -1 if the key is another prefix's.</summary>
        public static long FromKey(string prefix, string key) =>
            key.StartsWith(prefix + ":", StringComparison.Ordinal) ? Math.Max(GdVar.Int(key.Substring(prefix.Length + 1)), 0) : Unknown;

        /// <summary>level_seed.gd:138-141 label: "Tower 482913", "Classic tower" (or `classic`), "" while unknown.</summary>
        public static string Label(long s, string noun, string classic = "")
        {
            if (s < 0)
                return "";
            return s == Classic ? (classic != "" ? classic : "Classic " + noun.ToLowerInvariant()) : GdFormat.F("%s %d", noun, s);
        }

        /// <summary>round_mode.gd:411-418 level_seed_for. level = the mode's setting("level") (null: the mode has no
        /// such setting); a typed seed wins; GENERATED after the practice round's classic level ("&lt;prefix&gt;:0")
        /// rolls a new random one outside labs unless a seed is forced; else Pick. ctx.Lab is Net.lab.</summary>
        public static long SeedFor(string prefix, long? level, Game? game, Context ctx, Opts? opts, Func<long> randomSeed)
        {
            if (level != null && level.Value >= 0)
                return level.Value;
            if (level != null && (ctx.Lab ?? "") == "" && game != null && game.Replay == prefix + ":0" && Forced(prefix, ctx) < 0)
                return randomSeed();
            return Pick(game, prefix, ctx, opts, randomSeed);
        }

        /// <summary>seeded.gd:45-48 random_seed: randi_range(1, 999999) on a RandomNumberGenerator seeded with
        /// `entropy` (Godot randomizes it; the caller passes its own entropy, e.g. a clock).</summary>
        public static long RandomSeed(long entropy) => new GodotRng(entropy).RandiRange(1, 999999);

        /// <summary>RandomSeed with the clock as entropy (the host's one unseeded draw).</summary>
        public static long RandomSeed() => RandomSeed(DateTime.UtcNow.Ticks);
    }
}
