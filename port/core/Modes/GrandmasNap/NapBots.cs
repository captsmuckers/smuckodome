using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.GrandmasNap
{
    /// <summary>
    /// games/grandmas_nap/game.gd:1510-1717, the bots (card P4-GN-06): raider kids follow a route to the jar and back,
    /// queue at the counter, freeze when an awake Grandma's wedge covers them (after their reaction time, with lapses),
    /// sprint out of earshot and sidestep when stuck; bot Grandmas face the kids' ways past them, turn to pings,
    /// snort / open their eyes and swing the cane. The old lab bots (Net.lab gn_* but not gn_bots) keep their simpler
    /// rules. Brains live in <see cref="NapState.Bs"/>; skill / reaction are BotBrain.skill(pid) / reaction(pid).
    /// STUB: the gate is `Modes.GrandmasNap.NapBotsTests` (golden grandmas_nap_rules/bots).
    /// </summary>
    public static class NapBots
    {
        /// <summary>game.gd:1637-1638 where a bot Grandma (k = 0) and Grandpa (k = 1) look when nothing pings.</summary>
        public static readonly Vector3[][] Watch =
        {
            new[] { new Vector3(-4.5f, 0, -4.25f), new Vector3(4.5f, 0, -4.25f), new Vector3(0, 0, -6.5f), new Vector3(-3.0f, 0, 2.5f) },
            new[] { new Vector3(6.0f, 0, 2.5f), new Vector3(11.0f, 0, 2.5f), new Vector3(13.6f, 0, -1.5f) },
        };

        /// <summary>game.gd:1510-1516 bot_input: null when the pid has no body (GDScript {}).</summary>
        public static InputFrame? BotInput(NapState s, NapRoster r, int pid, double t, Func<int, double> skill, Func<int, double> reaction,
            GodotGlobalRandom g)
        {
            throw new NotImplementedException("P4-GN-06: port game.gd:1510-1717 (bot_input, _any_awake, _bot_raider, _old_bot_lab, _bot_watched, _bot_far_from_its, _bot_it)");
        }
    }
}
