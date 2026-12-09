using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Bots
{
    /// <summary>
    /// A bot's per-mode memory (bot_brain.gd:46-53 mem(): a Dictionary in the mode's meta "bot_mem"). Typed fields for
    /// the keys bot_brain.gd itself uses ("_sk", "_seen", "_st_*", "_pr&lt;bit&gt;"); a mode's own keys go in Extra
    /// until that mode's bot code is ported (then give the mode its own typed memory class).
    /// </summary>
    public sealed class BotMemory
    {
        public double Skill;          // "_sk"
        public double Seen = -9.0;    // "_seen"
        public bool HasStuckCheck;    // m.has("_st_t")
        public double StT;            // "_st_t"
        public Vector3 StP;           // "_st_p"
        public long StN;              // "_st_n"
        public double StSince;        // "_st_since"
        public double StSide = 1.0;   // "_st_side"
        public double StDodge;        // "_st_dodge"
        /// <summary>"_pr%d" edge flags of press().</summary>
        public GdDict<int, bool> Pressed = new GdDict<int, bool>();
        public GdDict<string, object?> Extra = new GdDict<string, object?>();
    }

    /// <summary>What steer() reads off a body (bot_brain.gd:68-111).</summary>
    public interface IBotBody
    {
        int PeerId { get; }
        Vector3 Position { get; }
        bool Frozen { get; }
        double Knocked { get; }
    }

    /// <summary>
    /// scripts/bot_brain.gd and the engine-free parts of scripts/bots.gd. Server only. Bots read only what a player
    /// could see (bot_brain.gd:9-11): keep it that way when porting a mode's bot_input.
    /// </summary>
    public static class BotRules
    {
        public const double StuckCheck = 1.2;   // bot_brain.gd:13
        public const double StuckMove = 0.35;   // :14
        public const double StuckTp = 9.0;      // :15

        /// <summary>bot_brain.gd:21 <c>static var _salt := -1</c>: drawn once per process by Skill.</summary>
        static long _salt = -1;

        /// <summary>Test hook (not in GDScript): forget the salt, as a new server process would (_salt = -1).</summary>
        public static void ResetSalt() => _salt = -1;

        /// <summary>The current salt (-1 = not drawn yet). Read by tests.</summary>
        public static long Salt => _salt;

        /// <summary>bot_brain.gd:24-32 skill: 0.35..1.0 from hash(str(pid) + name + str(salt)); the salt is drawn once per
        /// process from the global generator (randi() % 100000), so skills are only stable within a run. name is
        /// Net.players[pid].name or "". A roster "skill" value wins (clamped 0..1).</summary>
        public static double Skill(int pid, string name, double? rosterSkill, GodotGlobalRandom g) => throw new NotImplementedException();
        /// <summary>:35-36 reaction = lerp(0.75, 0.18, skill).</summary>
        public static double Reaction(double skill) => throw new NotImplementedException();
        /// <summary>:40-42 aim_error (two global randf_range draws: x then z).</summary>
        public static Vector3 AimError(double skill, GodotGlobalRandom g, double worst = 2.0) => throw new NotImplementedException();
        /// <summary>
        /// :68-111 steer: the move stick toward `to` with stuck handling. Returns the input (Move + Jump bit) and whether
        /// the caller must run the mode's UNSTUCK now (bot_brain.gd:97-101: the caller does mode.unstuck, this only
        /// resets the memory). now = <see cref="Clock"/>. Like mem() (bot_brain.gd:46-53, called at :69) it first sets
        /// m.Seen = now. Draws one global randf() per failed progress check (:92).
        /// </summary>
        public static (InputFrame Input, bool Unstuck) Steer(BotMemory m, IBotBody p, Vector3 to, double now, GodotGlobalRandom g,
            double arrive = 0.6, double speed = 1.0) => throw new NotImplementedException();
        /// <summary>:114-115 clock: physics frames / ticks per second (game time, not wall time).</summary>
        public static double Clock(long physicsFrames, int ticksPerSecond) => throw new NotImplementedException();
        /// <summary>:130-140 press: a rising edge only.</summary>
        public static Buttons Press(BotMemory m, Buttons bit, bool want) => throw new NotImplementedException();
        /// <summary>:157-159 flat_dir.</summary>
        public static Vector3 FlatDir(Vector3 a, Vector3 b) => throw new NotImplementedException();
        /// <summary>bots.gd:144-146 wander (also round_mode.gd:194-196 default bot_input, which differs slightly: keep both).</summary>
        public static InputFrame Wander(int pid, double t) => throw new NotImplementedException();
        /// <summary>round_mode.gd:194-196 default bot_input.</summary>
        public static InputFrame RoundDefault(int pid, double t) => throw new NotImplementedException();
        /// <summary>bots.gd:85-86 vote_ok.</summary>
        public static bool VoteOk(int n, int lo, int hi, bool botsOn) => throw new NotImplementedException();
        /// <summary>bots.gd:107-113 how many filler bots a match wants: max(0, clampi(maxi(FILL_TO, min), 1, max) - people)
        /// (the while loop at :113 adds none when people already reach the target).</summary>
        public static int FillCount(int people, int minPlayers, int maxPlayers) => throw new NotImplementedException();
        /// <summary>bots.gd:115: the k-th filler's name and colour (Color.from_hsv(fmod(0.13 + k * 0.29, 1), 0.55, 0.9)).</summary>
        public static (string Name, Rgba Color) Filler(int k) => throw new NotImplementedException();

        public const int FillTo = 4;          // bots.gd:27
        public const int FirstId = 800;       // :28
        public static readonly string[] Native = { "kart", "paintball", "hottub", "lunch", "ltw", "tltw", "bucket_brigade",
            "critter_court", "driveway_hockey", "mow_your_stripes", "deadline", "sentai" };   // :30-31
        public static readonly string[] Names = { "Bot Barb", "Bot Chet", "Bot Dot", "Bot Earl", "Bot Fran", "Bot Gus",
            "Bot Hank", "Bot Ida", "Bot Jo", "Bot Kip", "Bot Lou", "Bot Mo", "Bot Ned", "Bot Opal", "Bot Pip" };   // :34-35
    }
}
