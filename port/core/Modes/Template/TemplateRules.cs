using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;

namespace SmuckoDome.Core.Modes.Template
{
    /// <summary>
    /// games/_template/game.gd: the mini-game kit's starter game (KING OF THE KIDDIE POOL), the pure parts.
    /// Engine side (phase 4, on RoundModeBase): META, build_static (Build.* calls), extra_results (empty).
    /// The round machine itself is Core/Modes/RoundMachine.cs.
    /// </summary>
    public static class TemplateRules
    {
        /// <summary>game.gd:33</summary>
        public static readonly Vector3 Pool = new Vector3(0, 0, 0);
        /// <summary>game.gd:34</summary>
        public const double PoolR = 2.2;
        /// <summary>game.gd:35</summary>
        public const double Arena = 9.0;
        /// <summary>game.gd:39 _init: round_time = 45.0 (the other _init values are camera/spawn, engine side).</summary>
        public const double RoundTime = 45.0;

        /// <summary>game.gd:58-61 round_spawn: a ring of radius 6 around the pool. <paramref name="nPlayers"/> =
        /// players().size().</summary>
        public static Vector3 RoundSpawn(int i, int nPlayers)
        {
            double a = Math.PI * 2.0 * i / Math.Max(nPlayers, 1.0);
            return Pool + (new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * 6.0f + GdVec.Up);
        }

        /// <summary>game.gd:70-75 round_tick: everyone standing in the pool (flat distance &lt; POOL_R, less than 1.5 m
        /// above it) scores dt. <paramref name="players"/> in players() order; <paramref name="addPoints"/> =
        /// round_mode add_points.</summary>
        public static void RoundTick(IReadOnlyList<(int Pid, Vector3 Pos)> players, double dt, Action<int, double> addPoints)
        {
            foreach (var p in players)
            {
                Vector3 d = p.Pos - Pool;
                if (new Vector2(d.X, d.Z).LengthGd() < PoolR && d.Y < 1.5)
                    addPoints(p.Pid, dt);
            }
        }

        /// <summary>game.gd:78-82 round_lines: "In the pool: name 12  name 3" (round_points order, "%.0f"), or none.</summary>
        public static List<string> RoundLines(GdDict<int, double> roundPoints, Func<int, string> pnameOf)
        {
            var parts = new List<string>();
            foreach (var kv in roundPoints)
                parts.Add(GdFormat.F("%s %.0f", pnameOf(kv.Key), kv.Value));
            return parts.Count > 0 ? new List<string> { "In the pool: " + string.Join("  ", parts) } : new List<string>();
        }

        /// <summary>game.gd:86-92 bot_input: head for the pool, grab a third of the time, slap now and then.
        /// <paramref name="pos"/> = the bot's body position, null when it has none (GDScript returns {}).</summary>
        public static InputFrame? BotInput(int pid, double t, Vector3? pos)
        {
            if (pos == null)
                return null;
            Vector3 to = Pool - pos.Value;
            Vector2 m = new Vector2(to.X, to.Z).LimitLength(1.0);
            int b = (GdMath.FMod(t + pid, 3.0) < 1.0 ? 2 : 0) | (GdMath.FMod(t + pid, 2.3) < 0.1 ? 4 : 0);
            return new InputFrame { Move = m, Raw = m, Aim = new Vector3(m.X, 0f, m.Y), Held = (Buttons)b };
        }
    }
}
