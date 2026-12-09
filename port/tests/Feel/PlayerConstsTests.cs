// scripts/entities/player.gd PK_ constants -> port/core/Feel/PlayerConsts.cs, against golden/reach/player_consts.json.
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Feel
{
    public class PlayerConstsTests
    {
        [Test]
        public void MatchPlayerGd() => Golden.Run("reach", "player_consts", item => new
        {
            PK_APEX_V = PlayerConsts.PkApexV,
            PK_G_APEX = PlayerConsts.PkGApex,
            PK_G_FALL = PlayerConsts.PkGFall,
            PK_G_UP = PlayerConsts.PkGUp,
            PK_JUMP = PlayerConsts.PkJump,
            PK_JUMP_CUT = PlayerConsts.PkJumpCut,
            PK_JUMP_RUN = PlayerConsts.PkJumpRun,
        }, Tol.Exact);
    }
}
