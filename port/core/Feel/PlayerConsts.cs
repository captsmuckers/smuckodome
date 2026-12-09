namespace SmuckoDome.Core.Feel
{
    /// <summary>
    /// The parkour constants of scripts/entities/player.gd that pure code reads (scripts/procgen/reach.gd).
    /// Copied by hand; tests/Feel/PlayerConstsTests.cs holds them to player.gd (golden reach/player_consts.json,
    /// read from player.gd's own const lines by tools/port_export/reach.gd). The player body port (phase 2) uses these too.
    /// </summary>
    public static class PlayerConsts
    {
        /// <summary>player.gd:87 PK_JUMP: take-off speed (JUMP 5.2 before): ~1.45 m held, the same as before.</summary>
        public const double PkJump = 7.0;
        /// <summary>player.gd:88 PK_JUMP_RUN: + up to this at full sprint speed (a running jump goes a bit higher).</summary>
        public const double PkJumpRun = 0.3;
        /// <summary>player.gd:89 PK_JUMP_CUT: let go of jump while rising: upward speed is cut to this (tap = short hop).</summary>
        public const double PkJumpCut = 2.0;
        /// <summary>player.gd:90 PK_G_UP: gravity x rising.</summary>
        public const double PkGUp = 1.7;
        /// <summary>player.gd:91 PK_G_APEX: gravity x near the top while jump is held (|vy| &lt; PK_APEX_V): a short hang.</summary>
        public const double PkGApex = 1.0;
        /// <summary>player.gd:92 PK_APEX_V.</summary>
        public const double PkApexV = 0.8;
        /// <summary>player.gd:94 PK_FALL_MAX: fall speed cap (m/s), player.gd:1046.</summary>
        public const double PkFallMax = 15.0;
        /// <summary>player.gd:93 PK_G_FALL: gravity x falling.</summary>
        public const double PkGFall = 2.4;
    }
}
