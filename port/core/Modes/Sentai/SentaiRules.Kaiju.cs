using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>Group A3 (port/PHASE4.md P4-SEN-05): the kaiju: its tick per state, the giant's tick, the final form's
    /// sweeping beam, growing.</summary>
    public static partial class SentaiRules
    {
        public static void KaijuTick(SentaiState s, int pid, double dt, int pr) => throw new NotImplementedException("P4-SEN-05");

        public static void GiantTick(SentaiState s, int pid, SentaiKaiju k, SentaiBody p, double dt, int pr, SentaiInput? inp)
            => throw new NotImplementedException("P4-SEN-05");

        public static void BeamTick(SentaiState s, int pid, SentaiKaiju k, double dt) => throw new NotImplementedException("P4-SEN-05");

        public static void StartGrow(SentaiState s, int pid) => throw new NotImplementedException("P4-SEN-05");
    }
}
