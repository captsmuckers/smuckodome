using System.Collections.Generic;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>line_tower_wars.gd:1600-1902, the bots (P4-TW-11 in Core): the engine half. Filled when the Core bots land.</summary>
    public sealed partial class LtwMode
    {
        void BotsSetup() { }
        void BotForget(int lane) { }
        List<(int Cell, int Kind)> BotPlan(int lane) => new List<(int, int)>();
    }
}
