using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B1 (port/PHASE4.md P4-SEN-08): a hero on foot: the tick, the buttons (pose / blaster / punch /
    /// heavy / dive / roll / ukemi), the move number, ukemi, the dodge roll, the blaster, the heavy.</summary>
    public static partial class SentaiRules
    {
        public static void HeroTick(SentaiState s, int pid, double dt, int pr) => throw new NotImplementedException("P4-SEN-08");

        public static void HeroActs(SentaiState s, int pid, double dt, int pr) => throw new NotImplementedException("P4-SEN-08");

        public static void Mv(SentaiHero h, int kind) => throw new NotImplementedException("P4-SEN-08");

        public static void Tech(SentaiState s, int pid, SentaiHero h, SentaiBody p) => throw new NotImplementedException("P4-SEN-08");

        public static void Roll(SentaiState s, int pid, SentaiHero h, SentaiBody p) => throw new NotImplementedException("P4-SEN-08");

        public static void Blast(SentaiState s, int pid, SentaiHero h, SentaiBody p) => throw new NotImplementedException("P4-SEN-08");

        public static void Heavy(SentaiState s, int pid, SentaiHero h, SentaiBody p) => throw new NotImplementedException("P4-SEN-08");
    }
}
