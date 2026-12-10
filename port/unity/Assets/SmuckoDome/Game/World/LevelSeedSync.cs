using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.Game.World
{
    /// <summary>scripts/procgen/level_seed.gd's rpc (MessageIds.LevelSeed = 40): the level's seed, to the mode's handler
    /// named Method ("_c_seed" by default; deadline uses its own).</summary>
    public sealed class LevelSeedMsg : INetMessage
    {
        public long Seed;
        public string Method = LevelSeedSync.Rpc;
        public void Write(NetWriter w) { w.VarInt(Seed); w.String(Method); }
        public void Read(NetReader r) { Seed = r.VarInt(); Method = r.String(); }
    }

    /// <summary>A mode that builds its level from a seed: the client side of LevelSeed.send (a second copy must be
    /// harmless: build once).</summary>
    public interface ILevelSeedReceiver
    {
        void OnLevelSeed(string method, long seed);
    }

    /// <summary>
    /// Card S-FW-05b (engine half of scripts/procgen/level_seed.gd + round_mode.gd:411-418 level_seed_for): sending the
    /// seed (send / send_all: connected peers only, never the host, bots or labs' stand-ins), receiving it (routed to the
    /// mode as <see cref="ILevelSeedReceiver"/>), and picking it on the server (<see cref="Pick"/>, used by
    /// RoundModeBase.LevelSeedFor). The pure rules of pick / resolve / forced / label are card S-FW-05a (Core
    /// Procgen/LevelSeed.cs, VM); until it lands <see cref="Picker"/> is the engine-side stand-in below, and swapping it for
    /// the Core one is a one-line change.
    /// </summary>
    public static class LevelSeedSync
    {
        public const string Rpc = "_c_seed";
        /// <summary>level_seed.gd UNKNOWN / CLASSIC.</summary>
        public const long Unknown = -1, Classic = 0;

        /// <summary>Register the message (both sides, idempotent) and route it to the loaded mode. Dispose with the mode.</summary>
        public static IDisposable Hook(GameSession s)
        {
            s.Net.Register<LevelSeedMsg>(MessageIds.LevelSeed);
            return s.Net.OnClient<LevelSeedMsg>(m =>
            {
                if (!s.IsServer && s.Mode is ILevelSeedReceiver r)
                    r.OnLevelSeed(m.Method, m.Seed);
            });
        }

        /// <summary>level_seed.gd:124-126 send: one peer (not the host; only connected people; not an unknown seed).</summary>
        public static void Send(IGame g, int pid, long seed, string method = Rpc)
        {
            if (pid == 1 || seed < 0 || !g.Roster.Players.Has(pid))
                return;
            g.Net.ToPeer(pid, new LevelSeedMsg { Seed = seed, Method = method }, Delivery.Reliable);
        }

        /// <summary>level_seed.gd:130-134 send_all: everyone watching (players and spectators).</summary>
        public static void SendAll(IGame g, long seed, string method = Rpc)
        {
            foreach (int pid in g.Net.Audience)
                Send(g, pid, seed, method);
        }

        /// <summary>level_seed.gd:138-141 label: "House 482913", the classic name, or "" while unknown.</summary>
        public static string Label(long s, string noun, string classic = "") =>
            s < 0 ? "" : s == Classic ? (classic != "" ? classic : "Classic " + noun.ToLowerInvariant()) : GdFormat.F("%s %d", noun, s);

        /// <summary>level_seed.gd level_key.</summary>
        public static string LevelKey(string prefix, long s) => s >= 0 ? GdFormat.F("%s:%d", prefix, s) : "";

        /// <summary>The server's pick (level_seed.gd:43-48 after the LEVEL row): (game, prefix, opts) -> seed. Swap for the
        /// Core S-FW-05a LevelSeed.Pick when it lands.</summary>
        public static Func<IGame, string, GdDict<string, object?>?, string, long> Picker = StandInPick;

        /// <summary>lab: Net.lab (the roster's; tests that set a mode's lab pass it here).</summary>
        public static long Pick(IGame g, string prefix, GdDict<string, object?>? opts = null, string? lab = null) => Picker(g, prefix, opts, lab ?? g.Roster.Lab);

        /// <summary>level_seed.gd:65-110 resolve + forced (rules 1-5) as an engine-side stand-in: the replay key
        /// ("prefix:N"), --level-seed= / --prefix-seed= / LEVEL_SEED / PREFIX_SEED, a lab's classic 0 (unless the lab is in
        /// opts "seeded_labs", or outside opts "classic_labs"'s prefix), else a random seed 1..999999.</summary>
        static long StandInPick(IGame g, string prefix, GdDict<string, object?>? opts, string lab)
        {
            string rl = g.ReplayLevel ?? "";
            if (rl.StartsWith(prefix + ":", StringComparison.Ordinal) && long.TryParse(rl.Substring(prefix.Length + 1), out long rs))
                return Math.Max(rs, 0);
            long f = Forced(prefix);
            if (f >= 0)
                return f;
            string classicLabs = opts != null && opts.TryGetValue("classic_labs", out var cl) && cl is string cs ? cs : "";
            var seeded = new List<string>();
            if (opts != null && opts.TryGetValue("seeded_labs", out var sl) && sl is System.Collections.IEnumerable se)
                foreach (var o in se) seeded.Add(GdVar.Str(o));
            if (lab != "" && lab.StartsWith(classicLabs, StringComparison.Ordinal) && !seeded.Contains(lab))
                return Classic;
            return 1 + (long)(g.Rng.Randi() % 999999);
        }

        /// <summary>level_seed.gd:85-101 forced: a seed on the command line or in the environment; -1 if none.</summary>
        public static long Forced(string prefix)
        {
            var args = Environment.GetCommandLineArgs();
            foreach (var key in new[] { "--level-seed=", "env:LEVEL_SEED", "--" + prefix + "-seed=", "env:" + prefix.ToUpperInvariant() + "_SEED" })
            {
                string v = "";
                if (key.StartsWith("env:", StringComparison.Ordinal))
                    v = Environment.GetEnvironmentVariable(key.Substring(4)) ?? "";
                else
                    foreach (var a in args)
                        if (a.StartsWith(key, StringComparison.Ordinal))
                        {
                            v = a.Substring(key.Length);
                            break;
                        }
                if (long.TryParse(v, out long n))
                    return Math.Max(n, 0);
            }
            return Unknown;
        }
    }
}
