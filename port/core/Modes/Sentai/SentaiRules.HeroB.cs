using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B2 (port/PHASE4.md P4-SEN-09): the dive kick, the punch chain and juggles, the launcher, a hero
    /// connecting (team attack trigger), RAINBOW BURST, the pose.</summary>
    public static partial class SentaiRules
    {
        public static void Dive(SentaiState s, int pid, SentaiHero h, SentaiBody p) => throw new NotImplementedException("P4-SEN-09");

        public static void DiveTick(SentaiState s, int pid, SentaiHero h, SentaiBody p, double dt) => throw new NotImplementedException("P4-SEN-09");

        public static void DoPunch(SentaiState s, int pid, SentaiHero h, SentaiBody p) => throw new NotImplementedException("P4-SEN-09");

        public static bool Launch(SentaiState s, int kp, Vector3 f, int by) => throw new NotImplementedException("P4-SEN-09");

        public static void Connect(SentaiState s, int pid, int kp, bool special) => throw new NotImplementedException("P4-SEN-09");

        public static void TeamAttack(SentaiState s, int k, int kp, int by) => throw new NotImplementedException("P4-SEN-09");

        public static void Pose(SentaiState s, int pid) => throw new NotImplementedException("P4-SEN-09");
    }
}
