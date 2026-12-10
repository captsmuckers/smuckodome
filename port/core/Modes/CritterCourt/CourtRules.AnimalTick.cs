using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B2 (P4-CC-08): everything an animal does every tick (server): the launch tube, the mud, falling
    /// off, the web yank, and each kind's attack and air move.</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:1404-1606 _tick_animal. Reads the player's raw buttons (CcState.Raw) and this tick's presses
        /// (CcState.Press).</summary>
        public static void TickAnimal(CcCtx c, CcBody p, CcPlayer st, double dt) => throw new NotImplementedException();
    }
}
