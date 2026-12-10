using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group B4 (P4-CC-10): the Pen itself (the shrinking ring's clock, stink clouds, webs, slime, the balls)
    /// and Pete the Possum (the stand-in enemy when one team is alone in the Pen), plus falling off the world.</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:1871-1948 _tick_pen.</summary>
        public static void TickPen(CcCtx c, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2014-2033 _tick_pete: Pete waddles in after ALONE_T alone and leaves when a real enemy comes.</summary>
        public static void TickPete(CcCtx c, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2036-2048 _spawn_pete (ICcWorld.Spawn "pete").</summary>
        public static void SpawnPete(CcCtx c) => throw new NotImplementedException();

        /// <summary>game.gd:2051-2095 _drive_pete: the mud, the yank, walking to the far side of the nearest enemy, the
        /// shove.</summary>
        public static void DrivePete(CcCtx c, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2098-2103 on_player_fell: back into the Pen (animals in it) or onto the court.</summary>
        public static void OnPlayerFell(CcCtx c, CcBody p) => throw new NotImplementedException();
    }
}
