using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.PropHunt
{
    /// <summary>
    /// games/prop_hunt/game.gd:1650-1856, the prop bots (card P4-PH-05): walk to a cluster of one kind of thing
    /// (find_slot), become one more of it, step into the gap and lock; slip away after their own taunt when no hunter is
    /// near; sloppy ones sometimes bolt from a hunter at arm's length. Brains in <see cref="PhState.Bs"/>, spots in
    /// <see cref="PhState.Slots"/>. find_slot's shape query (is this spot free?) is <c>blocked</c>.
    /// The hunter bots (1857-2101) are card P4-PH-06 (not carded yet).
    /// STUB: the gate is `Modes.PropHunt.PhBotsTests` (golden prop_hunt_rules/bots_props).
    /// </summary>
    public static class PhBots
    {
        /// <summary>game.gd:1650-1656 bot_input for a prop (_bot_prop 1783-1848 with _brain, _route, _steer,
        /// _decoy_nodes, find_slot). <paramref name="skill"/> = BotBrain.skill(pid). Null = no body.</summary>
        public static InputFrame? PropInput(PhState s, PhRoster r, int pid, Func<int, double> skill, Func<Vector3, bool> blocked,
            GodotGlobalRandom g)
        {
            throw new NotImplementedException("P4-PH-05: port game.gd:1650-1848 (bot_input prop branch, _brain, _route, _steer, _decoy_nodes, find_slot, _bot_prop)");
        }

        /// <summary>game.gd:1857-2101 the hunter bots (card P4-PH-06): bot_input for a hunter (_bot_hunter, _bot_hunt,
        /// _bot_listen, _bot_look, _bot_suspect, _bot_ball_near, _bot_sweep, _off_spot over <see cref="PhState.Layout"/>,
        /// SWEEP / HOT / WARM). <paramref name="los"/> = _bot_look's sight ray from the hunter to a prop is clear;
        /// <paramref name="aimError"/> = BotBrain.aim_error(pid, 0.8); a throw is <see cref="PhCallKind.ThrowAt"/>.
        /// Null = no body.</summary>
        public static InputFrame? HuntInput(PhState s, PhRoster r, int pid, Func<int, double> skill, Func<PhBody, PhBody, bool> los,
            Func<int, Vector3> aimError, GodotGlobalRandom g, PhEvents ev)
        {
            throw new NotImplementedException("P4-PH-06: port game.gd:1857-2101 (_bot_hunter, _bot_hunt, _bot_listen, _bot_look, _bot_suspect, _bot_ball_near, _bot_sweep, _off_spot)");
        }
    }
}
