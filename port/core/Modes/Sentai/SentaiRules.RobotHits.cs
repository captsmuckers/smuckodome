using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B6 (port/PHASE4.md P4-SEN-13): a robot arm's punch landing, a limb connecting (FULL BURST), the
    /// robot taking a blow (block, parry, falling apart).</summary>
    public static partial class SentaiRules
    {
        public static void ArmLands(SentaiState s, int k, string slot, int q, int tp, bool inFront, Vector3 pos, Vector3 fwd, Vector3 chest)
            => throw new NotImplementedException("P4-SEN-13");

        public static void Act(SentaiState s, int k, string slot, int tp) => throw new NotImplementedException("P4-SEN-13");

        public static void RobotHit(SentaiState s, int k, double dmg, Vector3 fromDir, int by, bool fx = true)
            => throw new NotImplementedException("P4-SEN-13");
    }
}
