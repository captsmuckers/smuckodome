using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group B7 (port/PHASE4.md P4-SEN-14): the bots: the kaiju (street: wreck and swipe; giant: fight or
    /// wreck), the heroes on foot (route, punch, heavy, dive, blaster, roll out of a sweep, pose, ukemi), the pilots
    /// (legs, arms with parries, head and cannon, the sync presses).</summary>
    public static partial class SentaiRules
    {
        public static bool Pulse(double t, double period, double off) => throw new NotImplementedException("P4-SEN-14");

        public static double Jit(int pid, int n, double span) => throw new NotImplementedException("P4-SEN-14");

        public static SentaiInput? BotInput(SentaiState s, int pid, double t) => throw new NotImplementedException("P4-SEN-14");

        public static SentaiInput BotKaiju(SentaiState s, int pid, SentaiBody p, double t, double off) => throw new NotImplementedException("P4-SEN-14");

        public static bool BotKaijuFights(SentaiState s, int pid, SentaiKaiju k, int robot, double rd, double t)
            => throw new NotImplementedException("P4-SEN-14");

        public static SentaiInput BotHero(SentaiState s, int pid, SentaiBody p, double t, double off) => throw new NotImplementedException("P4-SEN-14");
    }
}
