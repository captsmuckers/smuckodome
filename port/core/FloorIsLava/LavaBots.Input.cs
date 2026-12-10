// games/floor_is_lava/game.gd 2887-3131 bot_input (card P4-FIL-14; exporter + stubs: P4-FIL-03). See LavaBots.cs.
// Global randf / randi / randf_range go through G, in the GDScript's order.
using System;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaRules
    {
        /// <summary>game.gd:2887-3131 bot_input: {"m", "b"} (+ "a") for bot pid at clock t; null = {} (no body).
        /// A lurker in play gets LurkerBot's. Reads Inputs[pid] (last tick's output) for held buttons.</summary>
        public LavaInput? BotInput(int pid, double t) => throw new NotImplementedException();
    }
}
