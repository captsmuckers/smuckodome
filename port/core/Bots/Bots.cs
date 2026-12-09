using System;
using System.Collections.Generic;
using System.Globalization;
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
        public static double Skill(int pid, string name, double? rosterSkill, GodotGlobalRandom g)
        {
            if (rosterSkill.HasValue)
                return GdMath.Clamp(rosterSkill.Value, 0, 1);   // :26-27, draws nothing
            if (_salt < 0)
                _salt = g.Randi() % 100000;                     // :28-29, one draw, once
            long h = Math.Abs((long)GdMath.HashString(pid.ToString(CultureInfo.InvariantCulture) + name
                + _salt.ToString(CultureInfo.InvariantCulture)));  // :30, pid and salt as plain decimal
            return 0.35 + 0.65 * (double)(h % 1000) / 999.0;    // :31
        }

        /// <summary>:35-36 reaction = lerp(0.75, 0.18, skill).</summary>
        public static double Reaction(double skill) => GdMath.Lerp(0.75, 0.18, skill);

        /// <summary>:40-42 aim_error (two global randf_range draws: x then z).</summary>
        public static Vector3 AimError(double skill, GodotGlobalRandom g, double worst = 2.0)
        {
            double e = (1.0 - skill) * worst;                   // :41
            float x = (float)g.RandfRange(-e, e);               // :42, x first
            float z = (float)g.RandfRange(-e, e);               // :42, then z
            return new Vector3(x, 0, z);
        }

        /// <summary>
        /// :68-111 steer: the move stick toward `to` with stuck handling. Returns the input (Move + Jump bit) and whether
        /// the caller must run the mode's UNSTUCK now (bot_brain.gd:97-101: the caller does mode.unstuck, this only
        /// resets the memory). now = <see cref="Clock"/>. Like mem() (bot_brain.gd:46-53, called at :69) it first sets
        /// m.Seen = now. Draws one global randf() per failed progress check (:92).
        /// </summary>
        public static (InputFrame Input, bool Unstuck) Steer(BotMemory m, IBotBody p, Vector3 to, double now, GodotGlobalRandom g,
            double arrive = 0.6, double speed = 1.0)
        {
            m.Seen = now;                                       // mem() :52
            Vector3 pos = p.Position;                           // :71
            Vector3 d = new Vector3(to.X - pos.X, 0, to.Z - pos.Z);   // :72
            float dist = d.LengthGd();                          // :73
            if (dist < arrive)                                  // :75-80
            {
                m.HasStuckCheck = true;                         // m["_st_t"] = now
                m.StT = now;
                m.StP = pos;
                m.StN = 0;
                m.StSince = now;
                return (Frame(Vector2.Zero, Buttons.None), false);
            }
            Vector3 dir = d / dist;                             // :81
            if (!m.HasStuckCheck)                               // :83-87: first call starts the progress check
            {
                m.HasStuckCheck = true;
                m.StT = now;
                m.StP = pos;
                m.StN = 0;
                m.StSince = now;
            }
            if (now - m.StT > StuckCheck)                       // :88-98: progress checks
            {
                float moved = new Vector2(pos.X - m.StP.X, pos.Z - m.StP.Z).LengthGd();   // :89
                if (moved < StuckMove && !p.Frozen && p.Knocked <= 0.0)   // :90
                {
                    m.StN += 1;                                 // :91
                    m.StSide = g.Randf() < 0.5 ? 1.0 : -1.0;    // :92, one global randf
                    m.StDodge = now + 0.7;                      // :93
                }
                else
                {
                    m.StN = 0;                                  // :95-96
                    m.StSince = now;
                }
                m.StT = now;                                    // :97-98
                m.StP = pos;
            }
            if (m.StN > 0 && now - m.StSince > StuckTp)         // :99-103: the caller runs the mode's UNSTUCK
            {
                m.StN = 0;
                m.StSince = now;
                return (Frame(Vector2.Zero, Buttons.None), true);
            }
            Buttons held = Buttons.None;
            if (m.StN > 0 && now < m.StDodge)                   // :104-107: sidestep + hop
            {
                Vector3 side = new Vector3(-dir.Z, 0, dir.X) * (float)m.StSide;   // :105
                dir = (side * 0.9f + dir * 0.3f).Normalized();  // :106
                held = m.StN >= 2 && GdMath.FMod(now, 0.6) < 0.1 ? Buttons.Jump : Buttons.None;   // :107
            }
            double s = speed * GdMath.Clamp(dist / Math.Max(arrive * 2.0, 0.01), 0.4, 1.0);   // :108
            return (Frame(new Vector2(dir.X, dir.Z) * (float)s, held), false);   // :109
        }

        /// <summary>:114-115 clock: physics frames / ticks per second (game time, not wall time).</summary>
        public static double Clock(long physicsFrames, int ticksPerSecond) => (double)physicsFrames / ticksPerSecond;

        /// <summary>:130-140 press: a rising edge only.</summary>
        public static Buttons Press(BotMemory m, Buttons bit, bool want)
        {
            int key = (int)bit;                                 // "_pr%d" % bit (:131)
            if (!want)
            {
                m.Pressed[key] = false;                         // :133
                return Buttons.None;
            }
            if (m.Pressed.Get(key, false))                      // :135
            {
                m.Pressed[key] = false;                         // :136
                return Buttons.None;
            }
            m.Pressed[key] = true;                              // :138
            return bit;                                         // :139
        }

        /// <summary>:157-159 flat_dir.</summary>
        public static Vector3 FlatDir(Vector3 a, Vector3 b)
        {
            Vector3 d = new Vector3(b.X - a.X, 0, b.Z - a.Z);   // :158
            return d.LengthGd() > 0.01 ? d.Normalized() : Vector3.Zero;   // :159
        }

        /// <summary>bots.gd:144-146 wander (also round_mode.gd:194-196 default bot_input, which differs slightly: keep both).</summary>
        public static InputFrame Wander(int pid, double t)
        {
            double a = t * 0.7 + pid;                           // :145
            int bits = 0;                                       // :146
            if (GdMath.FMod(t + pid, 2.0) < 0.1) bits |= 1;
            if (GdMath.FMod(t, 3.0) < 1.5) bits |= 2;
            if (GdMath.FMod(t + pid * 0.3, 1.7) < 0.1) bits |= 4;
            return Frame(new Vector2((float)Math.Cos(a), (float)Math.Sin(a)), (Buttons)bits);
        }

        /// <summary>round_mode.gd:194-196 default bot_input.</summary>
        public static InputFrame RoundDefault(int pid, double t)
        {
            double a = t * 0.7 + pid;                           // :195
            int bits = 0;                                       // :196
            if (GdMath.FMod(t, 2.0) < 0.1) bits |= 1;
            if (GdMath.FMod(t, 3.0) < 1.5) bits |= 2;
            if (GdMath.FMod(t, 1.7) < 0.1) bits |= 4;
            return Frame(new Vector2((float)Math.Cos(a), (float)Math.Sin(a)), (Buttons)bits);
        }

        /// <summary>bots.gd:85-86 vote_ok.</summary>
        public static bool VoteOk(int n, int lo, int hi, bool botsOn) => (n >= lo || botsOn) && n <= hi;

        /// <summary>bots.gd:107-113 how many filler bots a match wants: max(0, clampi(maxi(FILL_TO, min), 1, max) - people)
        /// (the while loop at :113 adds none when people already reach the target).</summary>
        public static int FillCount(int people, int minPlayers, int maxPlayers) =>
            Math.Max(0, (int)GdMath.ClampI(Math.Max(FillTo, minPlayers), 1, maxPlayers) - people);

        /// <summary>bots.gd:115: the k-th filler's name and colour (Color.from_hsv(fmod(0.13 + k * 0.29, 1), 0.55, 0.9)).</summary>
        public static (string Name, Rgba Color) Filler(int k) =>
            (Names[k % Names.Length], Rgba.FromHsv(GdMath.FMod(0.13 + k * 0.29, 1.0), 0.55, 0.9));

        public const int FillTo = 4;          // bots.gd:27
        public const int FirstId = 800;       // :28
        public static readonly string[] Native = { "kart", "paintball", "hottub", "lunch", "ltw", "tltw", "bucket_brigade",
            "critter_court", "driveway_hockey", "mow_your_stripes", "deadline", "sentai" };   // :30-31
        public static readonly string[] Names = { "Bot Barb", "Bot Chet", "Bot Dot", "Bot Earl", "Bot Fran", "Bot Gus",
            "Bot Hank", "Bot Ida", "Bot Jo", "Bot Kip", "Bot Lou", "Bot Mo", "Bot Ned", "Bot Opal", "Bot Pip" };   // :34-35

        /// <summary>A bot input frame: steer's {"m": .., "b": ..} / wander's dict, with Aim (0,0,-1) and CamOrigin Inf
        /// like <see cref="InputFrame.Of"/> (a bot has no camera).</summary>
        static InputFrame Frame(Vector2 move, Buttons held) => new InputFrame
        {
            Move = move,
            Held = held,
            Aim = new Vector3(0, 0, -1),
            CamOrigin = GdVec.Inf,
        };
    }
}