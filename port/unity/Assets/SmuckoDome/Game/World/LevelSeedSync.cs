using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Procgen;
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
    /// mode as <see cref="ILevelSeedReceiver"/>), and picking it on the server over Core <see cref="LevelSeed"/> (card
    /// S-FW-05a: pick / resolve / forced / label / seed_for), with this session's LEVEL row, setting, replay key, Net.lab,
    /// command line and environment.
    /// </summary>
    public static class LevelSeedSync
    {
        public const string Rpc = LevelSeed.Rpc;
        public const long Unknown = LevelSeed.Unknown, Classic = LevelSeed.Classic;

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

        /// <summary>level_seed.gd:138-141 label (Core LevelSeed.Label).</summary>
        public static string Label(long s, string noun, string classic = "") => LevelSeed.Label(s, noun, classic);

        /// <summary>level_seed.gd level_key (Core LevelSeed.LevelKey).</summary>
        public static string LevelKey(string prefix, long s) => LevelSeed.LevelKey(prefix, s);

        /// <summary>Core LevelSeed.Game for this session: is_server, the pre-match LEVEL row (the store is this mode's and
        /// has the row), the mode's setting("level"), game.replay_level.</summary>
        public static LevelSeed.Game GameOf(IGame g)
        {
            bool row = false;
            if (g is GameSession gs && gs.PrematchN != null && gs.PrematchN.StoreModeId == gs.ModeId)
                foreach (var r in gs.PrematchN.Store.Rows())
                    if (r.Id == "level")
                        row = true;
            object? lv = (g as GameSession)?.Mode?.Setting("level");
            return new LevelSeed.Game { IsServer = g.IsServer, LevelRow = row, Level = lv != null ? GdVar.Int(lv) : (long?)null, Replay = g.ReplayLevel ?? "" };
        }

        /// <summary>Core LevelSeed.ContextFor with this process: lab = Net.lab (or the caller's), the command line, the
        /// environment.</summary>
        public static LevelSeed.Context ContextOf(IGame g, string prefix, string? lab) =>
            LevelSeed.ContextFor(GameOf(g), prefix, lab ?? g.Roster.Lab, Environment.GetCommandLineArgs(), Environment.GetEnvironmentVariable);

        static LevelSeed.Opts? OptsOf(GdDict<string, object?>? opts)
        {
            if (opts == null)
                return null;
            var seeded = new List<string>();
            if (opts.TryGetValue("seeded_labs", out var sl) && sl is System.Collections.IEnumerable se)
                foreach (var o in se) seeded.Add(GdVar.Str(o));
            return new LevelSeed.Opts { SeededLabs = seeded, ClassicLabs = opts.TryGetValue("classic_labs", out var cl) && cl is string cs ? cs : "" };
        }

        /// <summary>level_seed.gd:43-48 pick (Core, card S-FW-05a): rules 0-5 on the server.</summary>
        public static long Pick(IGame g, string prefix, GdDict<string, object?>? opts = null, string? lab = null) =>
            LevelSeed.Pick(GameOf(g), prefix, ContextOf(g, prefix, lab), OptsOf(opts), LevelSeed.RandomSeed);

        /// <summary>round_mode.gd:411-418 level_seed_for (Core LevelSeed.SeedFor; level = the mode's setting("level")).</summary>
        public static long SeedFor(IGame g, string prefix, GdDict<string, object?>? opts = null, string? lab = null)
        {
            var game = GameOf(g);
            return LevelSeed.SeedFor(prefix, game.Level, game, ContextOf(g, prefix, lab), OptsOf(opts), LevelSeed.RandomSeed);
        }
    }
}
